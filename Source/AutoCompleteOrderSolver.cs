using System;
using System.Collections.Generic;
using System.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CraftingSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace SmithMod
{
    /// <summary>
    /// 自动订单求解器：**边际模型 + 真值验证**（替代原来的「分帧穷举 + 贪心降级」两套）。
    ///
    /// 【为什么这样设计】
    ///   1. 订单的「参考武器属性」就是订单模板原配件组合的属性 ⇒ **参考组合一定满足订单**
    ///      ⇒ 解一定存在，算法的下限就是「回到参考组合」，不需要靠全量枚举来保证不漏。
    ///   2. 订单要求只看若干属性（重量/长度/挥速/戳速/挥伤/戳伤），以参考组合为基准，
    ///      **单槽替换一个配件带来的属性变化（Δ）** 可以用真值算出来；组合属性 ≈ 参考属性 + ΣΔ
    ///      （一阶近似）⇒ 用这个模型筛选，避免每个组合都调一次 GenerateItem。
    ///   3. 模型筛出的候选再用真值（GenerateItem + CheckItemMeetsOrder）验证 ⇒ 结果一定真满足。
    ///   4. 搜索上界 = 「每槽已解锁候选的最高 tier 之和」（不能用参考组合 tier：它可能含未解锁配件）。
    ///
    /// 【目标（字典序）】① 总 tier 最小；② 总 tier 相同时，各槽 tier 与其平均值之差的绝对值之和最小
    ///   （配件等级更均衡）；③ 搜不到时回退：允许未解锁 ⇒ 参考组合，否则模型 gap 最小的已解锁组合。
    ///
    /// 【伤害类型】模型里带「类型不匹配」预筛：某槽替换后挥击/戳击的伤害类型偏离订单要求 ⇒ 该候选该槽不可用，
    ///   避免模型推荐"砍伤"blade 去交"钝伤"订单。
    ///
    /// 【成本】预计算 = 每槽每候选 1 次 GenerateItem（4 槽剑类约 700 次，实测 ~65µs/次 ⇒ 约 45ms）；
    ///   搜索是模型运算（微秒级）；验证最多 200 次。一单约 50ms 量级，同步完成、不分帧。
    /// </summary>
    internal static class AutoCompleteOrderSolver
    {
        private const int MaxVerify = 200;         // 模型解最多真值验证次数
        private const int MaxSearchNodes = 500000; // 搜索节点上限（防卡死）

        /// <summary>一次属性读取：数值 + 伤害类型（只收 IsValid 的项）。</summary>
        private sealed class StatBag
        {
            public Dictionary<int, float> Vals = new Dictionary<int, float>();
            public Dictionary<int, DamageTypes> Types = new Dictionary<int, DamageTypes>();
        }

        /// <summary>求解并应用。返回 false = 连参考组合都拿不到（异常路径），调用方报错即可。</summary>
        internal static bool Solve(WeaponDesignVM vm, CraftingTemplate template, Crafting crafting,
            WeaponDesign orderDesign, CraftingOrder order, List<int> validSlots,
            List<CraftingPiece>[] candidates, Dictionary<int, AutoCompleteOrderLogic.StatRequirement> requirements)
        {
            Stopwatch sw = Stopwatch.StartNew();
            int slotCount = validSlots.Count;
            // ⚠️ 缩放必须取参考组合自己的（WeaponDesignElement.ScalePercentage）：
            //    订单要求来自参考武器，参考武器的属性包含了它的缩放；基准若用 100 生成，
            //    "参考组合"就变成另一个物品（实测攻击范围 39 vs 41），基准不再满足订单。
            int[] baseScales = new int[slotCount];
            for (int i = 0; i < slotCount; i++)
                baseScales[i] = orderDesign.UsedPieces[validSlots[i]].ScalePercentage;

            // ---------- 1) 基准组合（订单原配件）----------
            CraftingPiece[] basePieces = new CraftingPiece[slotCount];
            for (int i = 0; i < slotCount; i++)
                basePieces[i] = orderDesign.UsedPieces[validSlots[i]].CraftingPiece;

            ItemObject baseItem = AutoCompleteOrderLogic.GenerateTempItem(template, crafting, orderDesign, validSlots, basePieces, baseScales);
            StatBag baseBag = ReadStats(order, baseItem);
            if (baseBag == null)
            {
                AutoCompleteOrderLogic.ShowDebug("[求解] 基准组合属性读取失败，直接应用参考组合");
                AutoCompleteOrderLogic.ApplyDesign(vm, template, orderDesign.UsedPieces.Length, validSlots, basePieces, baseScales);
                return false;
            }

            int baseTier = 0;
            for (int i = 0; i < slotCount; i++)
                if (!basePieces[i].IsEmptyPiece) baseTier += basePieces[i].PieceTier;

            // 基准（参考组合 = 参考武器）是否真满足：排查用的硬证据
            bool baseMeets = AutoCompleteOrderLogic.CheckItemMeetsOrder(order, baseItem, requirements, false);
            AutoCompleteOrderLogic.ShowDebug("[求解] 基准满足=" + baseMeets + "（参考组合 tier=" + baseTier + "）");

            int[] reqTypes = new int[requirements.Count];
            requirements.Keys.CopyTo(reqTypes, 0);

            // ---------- 2) 边际预计算：每槽每候选替换后的 Δ + 伤害类型是否被破坏 ----------
            Dictionary<int, float>[][] deltas = new Dictionary<int, float>[slotCount][];
            HashSet<int>[][] typeBad = new HashSet<int>[slotCount][];
            int[][] slotTiers = new int[slotCount][];
            int precompute = 0;
            for (int i = 0; i < slotCount; i++)
            {
                int n = candidates[i].Count;
                deltas[i] = new Dictionary<int, float>[n];
                typeBad[i] = new HashSet<int>[n];
                slotTiers[i] = new int[n];
                for (int j = 0; j < n; j++)
                {
                    CraftingPiece cand = candidates[i][j];
                    slotTiers[i][j] = cand.IsEmptyPiece ? 0 : cand.PieceTier;
                    if (ReferenceEquals(cand, basePieces[i]))
                        continue;   // 与基准相同：Δ = 0（null 约定）、类型不变

                    CraftingPiece[] trial = new CraftingPiece[slotCount];
                    for (int k = 0; k < slotCount; k++)
                        trial[k] = basePieces[k];
                    trial[i] = cand;

                    ItemObject item = AutoCompleteOrderLogic.GenerateTempItem(template, crafting, orderDesign, validSlots, trial, baseScales);
                    StatBag bag = ReadStats(order, item);
                    precompute++;
                    if (bag == null)
                        continue;

                    Dictionary<int, float> d = new Dictionary<int, float>();
                    for (int t = 0; t < reqTypes.Length; t++)
                    {
                        int type = reqTypes[t];
                        float b, c;
                        baseBag.Vals.TryGetValue(type, out b);
                        bag.Vals.TryGetValue(type, out c);
                        d[type] = c - b;
                    }
                    deltas[i][j] = d;

                    // 伤害类型预筛：替换后挥击/戳击的类型偏离订单要求 ⇒ 该候选不可用
                    HashSet<int> bad = null;
                    for (int t = 0; t < reqTypes.Length; t++)
                    {
                        int type = reqTypes[t];
                        if (type != 4 && type != 5) continue;
                        DamageTypes reqDamage = requirements[type].DamageType;
                        DamageTypes curDamage;
                        if (!bag.Types.TryGetValue(type, out curDamage) || curDamage != reqDamage)
                        {
                            if (bad == null) bad = new HashSet<int>();
                            bad.Add(type);
                        }
                    }
                    typeBad[i][j] = bad;
                }
            }

            // ---------- 3) 模型搜索（DFS；字典序：总 tier → 均衡偏差）----------
            int[] cur = new int[slotCount];
            int[] best = null;
            // 上界：每槽已解锁候选的最高 tier 之和
            int tierUpper = 0;
            for (int i = 0; i < slotCount; i++)
            {
                int maxT = 0;
                for (int j = 0; j < slotTiers[i].Length; j++)
                    if (slotTiers[i][j] > maxT) maxT = slotTiers[i][j];
                tierUpper += maxT;
            }
            int bestTier = tierUpper + 1;
            double bestDev = double.MaxValue;
            float bestGap = float.MaxValue;
            int[] bestGapCombo = null;
            int verifyCount = 0;
            int nodes = 0;
            bool stopped = false;

            // 每个槽位的「对每个要求属性的最大正向改善 / 最小负向改善」（剩余上界剪枝）
            float[][] bestRemain = new float[slotCount][];
            for (int i = 0; i < slotCount; i++)
            {
                bestRemain[i] = new float[reqTypes.Length];
                for (int t = 0; t < reqTypes.Length; t++)
                {
                    int type = reqTypes[t];
                    bool lowerBetter = (type == 0);
                    float bestVal = lowerBetter ? float.MaxValue : float.MinValue;
                    for (int j = 0; j < deltas[i].Length; j++)
                    {
                        Dictionary<int, float> d = deltas[i][j];
                        if (d == null) continue;
                        float v;
                        if (!d.TryGetValue(type, out v)) continue;
                        if (lowerBetter ? v < bestVal : v > bestVal)
                            bestVal = v;
                    }
                    bestRemain[i][t] = (bestVal == float.MaxValue || bestVal == float.MinValue) ? 0f : bestVal;
                }
            }

            Action<int, int, float[]> dfs = null;
            dfs = (slot, totalTier, model) =>
            {
                if (stopped) return;
                nodes++;
                if (nodes > MaxSearchNodes) { stopped = true; return; }
                if (totalTier > bestTier) return;      // 已更差（同 tier 还要比均衡，不能提前剪）

                if (slot == slotCount)
                {
                    // 伤害类型预筛：任一槽的候选破坏了订单要求的伤害类型 ⇒ 不满足
                    for (int i = 0; i < slotCount; i++)
                    {
                        if (typeBad[i][cur[i]] != null) return;
                    }

                    // 均衡度：各槽 tier 与平均值之差的绝对值之和
                    float avg = slotCount > 0 ? (float)totalTier / slotCount : 0f;
                    double dev = 0;
                    for (int i = 0; i < slotCount; i++)
                        dev += Math.Abs(slotTiers[i][cur[i]] - avg);

                    float gap = ModelGap(model, reqTypes, requirements);
                    if (gap < bestGap)
                    {
                        bestGap = gap;
                        bestGapCombo = (int[])cur.Clone();
                    }
                    bool better = totalTier < bestTier || (totalTier == bestTier && dev < bestDev - 0.0001);
                    if (!better) return;
                    if (!ModelMeets(model, reqTypes, requirements)) return;
                    if (verifyCount >= MaxVerify) { stopped = true; return; }
                    verifyCount++;

                    CraftingPiece[] pieces = new CraftingPiece[slotCount];
                    for (int i = 0; i < slotCount; i++)
                        pieces[i] = candidates[i][cur[i]];
                    ItemObject item = AutoCompleteOrderLogic.GenerateTempItem(template, crafting, orderDesign, validSlots, pieces, baseScales);
                    if (item != null && AutoCompleteOrderLogic.CheckItemMeetsOrder(order, item, requirements, false))
                    {
                        best = (int[])cur.Clone();
                        bestTier = totalTier;
                        bestDev = dev;
                    }
                    return;
                }

                for (int j = 0; j < candidates[slot].Count; j++)
                {
                    int t = slotTiers[slot][j];
                    int nt = totalTier + t;
                    if (nt > bestTier) continue;

                    Dictionary<int, float> d = deltas[slot][j];
                    float[] next = (float[])model.Clone();
                    if (d != null)
                    {
                        for (int k = 0; k < reqTypes.Length; k++)
                        {
                            float v;
                            if (d.TryGetValue(reqTypes[k], out v))
                                next[k] += v;
                        }
                    }

                    if (!RemainCanReach(next, slot + 1, reqTypes, requirements, bestRemain))
                        continue;

                    cur[slot] = j;
                    dfs(slot + 1, nt, next);
                    if (stopped) return;
                }
            };

            float[] model0 = new float[reqTypes.Length];
            for (int k = 0; k < reqTypes.Length; k++)
            {
                float v;
                baseBag.Vals.TryGetValue(reqTypes[k], out v);
                model0[k] = v;
            }
            dfs(0, 0, model0);

            // ---------- 4) 结果：最优解 / 兜底 ----------
            CraftingPiece[] finalPieces;
            if (best != null)
            {
                finalPieces = new CraftingPiece[slotCount];
                for (int i = 0; i < slotCount; i++)
                    finalPieces[i] = candidates[i][best[i]];
            }
            else
            {
                bool allowLocked = true;
                try { allowLocked = SmithModSettings.Instance.AutoOrderAllowLockedParts; } catch { }
                if (allowLocked)
                {
                    finalPieces = basePieces;          // 允许含未解锁 ⇒ 回到参考组合（一定满足）
                }
                else if (bestGapCombo != null)
                {
                    finalPieces = new CraftingPiece[slotCount];   // 只允许已解锁 ⇒ 模型 gap 最小的组合
                    for (int i = 0; i < slotCount; i++)
                        finalPieces[i] = candidates[i][bestGapCombo[i]];
                }
                else
                {
                    finalPieces = basePieces;
                }
            }

            int finalTier = 0;
            for (int i = 0; i < slotCount; i++)
                if (finalPieces[i] != null && !finalPieces[i].IsEmptyPiece) finalTier += finalPieces[i].PieceTier;

            ItemObject finalItem = AutoCompleteOrderLogic.GenerateTempItem(template, crafting, orderDesign, validSlots, finalPieces, baseScales);
            bool meets = finalItem != null && AutoCompleteOrderLogic.CheckItemMeetsOrder(order, finalItem, requirements, false);

            AutoCompleteOrderLogic.ShowDebug(string.Format(
                "[求解] 模板={0} 槽={1} 预计算={2} 节点={3} 验证={4} 最优={5} 基准={6} 偏差={7:F2} 耗时={8}ms 满足={9}",
                template.StringId, slotCount, precompute, nodes, verifyCount,
                finalTier, baseTier, bestDev == double.MaxValue ? -1 : bestDev, sw.ElapsedMilliseconds, meets));

            AutoCompleteOrderLogic.ShowOrderStatComparison(template, crafting, order, orderDesign, validSlots, finalPieces, baseScales, requirements);
            AutoCompleteOrderLogic.ApplyDesign(vm, template, orderDesign.UsedPieces.Length, validSlots, finalPieces, baseScales);
            AutoCompleteOrderLogic.ShowResultMessage(finalTier, meets, CountEmpty(finalPieces));
            return true;
        }

        private static int CountEmpty(CraftingPiece[] pieces)
        {
            int c = 0;
            for (int i = 0; i < pieces.Length; i++)
                if (pieces[i] != null && pieces[i].IsEmptyPiece) c++;
            return c;
        }

        /// <summary>读出一件物品的「订单要求属性」当前值 + 伤害类型（只收 IsValid 的项）。</summary>
        private static StatBag ReadStats(CraftingOrder order, ItemObject item)
        {
            if (item == null) return null;
            try
            {
                var stats = AutoCompleteOrderLogic.GetStatListForItem(order, item);
                if (stats == null || stats.Count == 0) return null;
                StatBag bag = new StatBag();
                for (int i = 0; i < stats.Count; i++)
                {
                    object statObj = stats[i];
                    Type statType = statObj.GetType();
                    if (!(bool)statType.GetProperty("IsValid").GetValue(statObj)) continue;
                    int type = (int)statType.GetField("Type").GetValue(statObj);
                    float cur = (float)statType.GetField("CurValue").GetValue(statObj);
                    DamageTypes damage = (DamageTypes)statType.GetField("DamageType").GetValue(statObj);
                    bag.Vals[type] = cur;
                    bag.Types[type] = damage;
                }
                return bag.Vals.Count == 0 ? null : bag;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>模型判定：模型属性是否满足订单要求（伤害类型由调用方另查）。</summary>
        private static bool ModelMeets(float[] model, int[] reqTypes, Dictionary<int, AutoCompleteOrderLogic.StatRequirement> requirements)
        {
            for (int k = 0; k < reqTypes.Length; k++)
            {
                AutoCompleteOrderLogic.StatRequirement req = requirements[reqTypes[k]];
                bool lowerBetter = (reqTypes[k] == 0);   // Weight
                if (lowerBetter)
                {
                    if (model[k] > req.RequiredValue) return false;
                }
                else
                {
                    if (model[k] < req.RequiredValue) return false;
                }
            }
            return true;
        }

        /// <summary>模型属性相对订单要求的归一化缺口（0 = 满足；越小越接近）。</summary>
        private static float ModelGap(float[] model, int[] reqTypes, Dictionary<int, AutoCompleteOrderLogic.StatRequirement> requirements)
        {
            float gap = 0f;
            for (int k = 0; k < reqTypes.Length; k++)
            {
                AutoCompleteOrderLogic.StatRequirement req = requirements[reqTypes[k]];
                float denom = req.RequiredValue > 0f ? req.RequiredValue : 1f;
                bool lowerBetter = (reqTypes[k] == 0);
                if (lowerBetter)
                {
                    if (model[k] > req.RequiredValue) gap += (model[k] - req.RequiredValue) / denom;
                }
                else
                {
                    if (model[k] < req.RequiredValue) gap += (req.RequiredValue - model[k]) / denom;
                }
            }
            return gap;
        }

        /// <summary>剩余槽位（from..end）在模型上的最大改善能否补足缺口；不能则剪枝。</summary>
        private static bool RemainCanReach(float[] model, int from, int[] reqTypes,
            Dictionary<int, AutoCompleteOrderLogic.StatRequirement> requirements, float[][] bestRemain)
        {
            for (int k = 0; k < reqTypes.Length; k++)
            {
                int type = reqTypes[k];
                AutoCompleteOrderLogic.StatRequirement req = requirements[type];
                bool lowerBetter = (type == 0);
                float remain = 0f;
                for (int i = from; i < bestRemain.GetLength(0); i++)
                    remain += bestRemain[i][k];

                if (lowerBetter)
                {
                    if (model[k] + remain > req.RequiredValue + 0.001f) return false;
                }
                else
                {
                    if (model[k] + remain < req.RequiredValue - 0.001f) return false;
                }
            }
            return true;
        }
    }
}
