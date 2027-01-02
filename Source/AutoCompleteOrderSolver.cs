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
    /// 自动订单求解器：**一阶边际模型 + 真值验证**。
    ///
    /// 【边界】
    ///   1. 订单要求取自参考武器；求解器以参考组合为模型基准，基准属性必须能真值读出，否则报错返回且不改设计。
    ///   2. 单槽替换的 Δ 用于近似筛选：组合属性 ≈ 基准 + ΣΔ。模型只做剪枝/排序，不穷尽真值空间。
    ///   3. 搜索只对模型可达且预测满足的叶子做真值验证（GenerateItem + CheckItemMeetsOrder）；
    ///      通过者才称为「真值满足候选」。模型漏剪或预算截断都可能漏掉其他可行解。
    ///   4. 主目标 = 总 Tier 最小（固定有效槽数下等价于有效槽均值最小）；同总 Tier 时按各槽有效 Tier
    ///      降序排列后的向量做字典序最小（先压低最高件，再压低次高件……）。这是搜索目标，不构成数学全局最优证明。
    ///
    /// 【两阶段锁件】阶段1 仅空件+已解锁；只有阶段1模型搜索在预算内跑完且未找到真值满足解、
    ///   且 AutoOrderAllowLockedParts 显式为开时，阶段2才把每槽订单原参考件（未解锁且未重复）追加进候选副本再搜。
    ///   禁锁模式只用阶段1候选，绝不回退到锁定参考件；预算截断或近似结果均不宣称全局最优。
    ///
    /// 【伤害类型】模型里带「类型不匹配」预筛：某槽替换后挥击/戳击的伤害类型偏离订单要求 ⇒ 该候选该槽不可用。
    ///
    /// 【成本】预计算 = 阶段1每槽每候选 1 次 GenerateItem；搜索是模型运算；每阶段验证上限 MaxVerify=200、
    ///   节点上限 500000。同步执行，不分帧。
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

        /// <summary>单个候选配件的预计算结果（按槽缓存，两个阶段共享，避免重复 GenerateItem）。</summary>
        private sealed class CandidateStats
        {
            public int Tier;
            public bool DeltaReady;                 // false = 真值预计算失败；true + 空 Delta = 与基准同件（Δ=0）
            public Dictionary<int, float> Delta;    // DeltaReady=true 时非 null
            public HashSet<int> TypeBad;            // 伤害类型预筛命中的属性键；null = 未命中
        }

        /// <summary>单个搜索阶段（阶段1 已解锁候选 / 阶段2 追加订单原参考件）的返回结果。</summary>
        private sealed class PassResult
        {
            public int[] Best;              // 本阶段找到并通过真值验证的候选下标向量；null = 模型搜索未找到真值满足解（非全局最优证明）
            public int BestTier;
            public float BestGap = float.MaxValue;
            public int[] BestGapCombo;      // 搜索可达叶中模型 gap 最小组合（仅近似兜底，非真值最接近证明）
            public int Nodes;
            public int VerifyCount;
            public bool Truncated;
            public string StopReason;
        }

        private sealed class CraftingPieceReferenceComparer : IEqualityComparer<CraftingPiece>
        {
            public static readonly CraftingPieceReferenceComparer Instance = new CraftingPieceReferenceComparer();
            public bool Equals(CraftingPiece x, CraftingPiece y) { return ReferenceEquals(x, y); }
            public int GetHashCode(CraftingPiece obj) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj); }
        }

        /// <summary>求解并应用。返回 false = 未应用设计（基准读取失败、无可用候选、候选校验失败或成品生成失败），调用方已收到错误提示。</summary>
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

            // 锁件许可必须在任何应用之前读取；读取失败按关闭处理（fail-closed）。
            bool allowLocked = false;
            try
            {
                SmithModSettings settings = SmithModSettings.Instance;
                allowLocked = settings != null && settings.AutoOrderAllowLockedParts;
            }
            catch { allowLocked = false; }

            ItemObject baseItem = AutoCompleteOrderLogic.GenerateTempItem(template, crafting, orderDesign, validSlots, basePieces, baseScales);
            StatBag baseBag = ReadStats(order, baseItem);
            if (baseBag == null)
            {
                AutoCompleteOrderLogic.ShowDebug("[求解] 基准组合属性读取失败，未应用任何设计");
                AutoCompleteOrderLogic.ShowError(ModText.Order_NoCombination);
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

            // ---------- 2) 两阶段搜索：阶段1 只用空件+已解锁；阶段2 仅在阶段1模型搜索未找到且允许锁件时追加订单原参考件 ----------
            // 禁锁模式任一槽无候选即无法生成有效组合：提示并保持当前 VM 不变。
            if (!allowLocked)
            {
                for (int i = 0; i < slotCount; i++)
                {
                    if (candidates == null || candidates[i] == null || candidates[i].Count == 0)
                    {
                        AutoCompleteOrderLogic.ShowDebug(string.Format("[求解] 禁锁模式下槽{0}无已解锁候选，未应用任何设计", i));
                        AutoCompleteOrderLogic.ShowError(ModText.Order_NoCombination);
                        return false;
                    }
                }
            }

            var statsCache = new Dictionary<CraftingPiece, CandidateStats>[slotCount];
            for (int i = 0; i < slotCount; i++)
                statsCache[i] = new Dictionary<CraftingPiece, CandidateStats>(CraftingPieceReferenceComparer.Instance);
            int precomputeTotal = 0;

            PassResult pass1 = RunSearchPass(1, template, crafting, orderDesign, order,
                validSlots, candidates, requirements, reqTypes, basePieces, baseScales, baseBag, statsCache, ref precomputeTotal);
            AutoCompleteOrderLogic.ShowDebug(string.Format(
                "[求解] 阶段1结果: 节点={0} 验证={1} 有真值解={2} 预算截断={3} 原因={4}",
                pass1.Nodes, pass1.VerifyCount, pass1.Best != null, pass1.Truncated, pass1.StopReason ?? "无"));

            PassResult chosenPass = pass1;
            List<CraftingPiece>[] chosenCandidates = candidates;
            List<CraftingPiece>[] phase2Candidates = null;
            bool skippedStage2ByTruncation = false;
            bool stage2Attempted = false;

            if (pass1.Best == null)
            {
                if (pass1.Truncated)
                {
                    // 阶段1 因节点/验证预算截断：不能断言“已解锁件无法满足”，因此不进入第二阶段（锁件候选）；
                    // 允许锁件时仍可回退参考组合；禁锁模式只走下方已解锁候选兜底/失败，并保留预算截断原因。
                    skippedStage2ByTruncation = true;
                }
                else if (allowLocked)
                {
                    stage2Attempted = true;
                    phase2Candidates = BuildLockedFallbackCandidates(candidates, basePieces);
                    PassResult pass2 = RunSearchPass(2, template, crafting, orderDesign, order,
                        validSlots, phase2Candidates, requirements, reqTypes, basePieces, baseScales, baseBag, statsCache, ref precomputeTotal);
                    AutoCompleteOrderLogic.ShowDebug(string.Format(
                        "[求解] 阶段2结果: 节点={0} 验证={1} 有真值解={2} 预算截断={3} 原因={4}",
                        pass2.Nodes, pass2.VerifyCount, pass2.Best != null, pass2.Truncated, pass2.StopReason ?? "无"));
                    chosenPass = pass2;
                    chosenCandidates = phase2Candidates;
                }
            }

            // ---------- 3) 结果：真值验证候选 / 兜底：只在最终应用一次，两个 pass 均无 VM/提示副作用 ----------
            CraftingPiece[] finalPieces = null;
            List<CraftingPiece>[] applyAllowedCandidates = chosenCandidates;
            bool fromVerifiedCandidate = false;
            if (chosenPass.Best != null)
            {
                fromVerifiedCandidate = true;
                finalPieces = new CraftingPiece[slotCount];
                for (int i = 0; i < slotCount; i++)
                    finalPieces[i] = chosenCandidates[i][chosenPass.Best[i]];
            }
            else if (allowLocked)
            {
                finalPieces = basePieces;          // 允许含未解锁 ⇒ 参考组合兜底
                if (!stage2Attempted)
                {
                    // 阶段1预算截断未跑阶段2：参考件可能不在阶段1池中；允许锁件时它属于允许的参考兜底候选池。
                    applyAllowedCandidates = BuildLockedFallbackCandidates(candidates, basePieces);
                }
            }
            else if (chosenPass.BestGapCombo != null)
            {
                finalPieces = new CraftingPiece[slotCount];   // 禁锁模式只允许阶段1候选：近似模型 gap 候选（非真值最接近证明）
                for (int i = 0; i < slotCount; i++)
                    finalPieces[i] = chosenCandidates[i][chosenPass.BestGapCombo[i]];
            }
            else
            {
                // 禁锁模式任一空候选/无 bestGap：绝不回退到 basePieces（可能含锁件）。
                AutoCompleteOrderLogic.ShowDebug("[求解] 禁锁模式下模型搜索无可应用候选，未应用任何设计");
                AutoCompleteOrderLogic.ShowError(ModText.Order_NoCombination);
                return false;
            }

            int finalTier = 0;
            for (int i = 0; i < slotCount; i++)
                if (finalPieces[i] != null && !finalPieces[i].IsEmptyPiece) finalTier += finalPieces[i].PieceTier;

            // 任何 ApplyDesign 之前：逐槽以 ReferenceEquals 校验最终件确实来自允许候选池（禁锁时只能是阶段1候选）。
            for (int i = 0; i < slotCount; i++)
            {
                if (!IsPieceInCandidatePool(finalPieces[i], applyAllowedCandidates, i))
                {
                    AutoCompleteOrderLogic.ShowDebug(string.Format("[求解] 最终候选校验失败：槽{0}的配件不属于允许候选池，未应用任何设计", i));
                    AutoCompleteOrderLogic.ShowError(ModText.Order_NoCombination);
                    return false;
                }
            }

            ItemObject finalItem = AutoCompleteOrderLogic.GenerateTempItem(template, crafting, orderDesign, validSlots, finalPieces, baseScales);
            if (finalItem == null)
            {
                AutoCompleteOrderLogic.ShowDebug("[求解] 最终成品生成失败，未应用任何设计");
                AutoCompleteOrderLogic.ShowError(ModText.Order_NoCombination);
                return false;
            }
            bool meets = AutoCompleteOrderLogic.CheckItemMeetsOrder(order, finalItem, requirements, false);

            string phaseState;
            if (skippedStage2ByTruncation)
            {
                phaseState = "阶段1预算截断(跳过阶段2)";
            }
            else if (stage2Attempted)
            {
                phaseState = chosenPass.Best != null
                    ? (chosenPass.Truncated ? "阶段1模型搜索未找到→阶段2找到解(预算截断)" : "阶段1模型搜索未找到→阶段2找到解")
                    : (chosenPass.Truncated ? "阶段1模型搜索未找到→阶段2预算截断" : "阶段1模型搜索未找到→阶段2无真值满足解");
            }
            else if (chosenPass.Best != null)
            {
                phaseState = chosenPass.Truncated ? "阶段1找到解(预算截断)" : "阶段1找到解";
            }
            else if (!allowLocked)
            {
                phaseState = "阶段1模型搜索未找到(未允许锁件)";
            }
            else
            {
                phaseState = "阶段1模型搜索未找到";
            }
            string stopText = chosenPass.Truncated
                ? (chosenPass.StopReason ?? "预算截断（模型搜索未完成，未证明最优）")
                : "模型预算未截断";
            string resultKind = fromVerifiedCandidate ? "真值验证候选" : (allowLocked ? "参考组合兜底" : "近似模型gap候选");

            float averageTier = slotCount > 0 ? (float)finalTier / slotCount : 0f;
            AutoCompleteOrderLogic.ShowDebug(string.Format(
                "[求解] 模板={0} 槽={1} 预计算={2} 节点={3} 验证={4} 总Tier={5} 平均Tier={6:F2} 阶段={7} 停止原因={8} 耗时={9}ms 满足={10} 结果={11}",
                template.StringId, slotCount, precomputeTotal, chosenPass.Nodes, chosenPass.VerifyCount,
                finalTier, averageTier, phaseState, stopText, sw.ElapsedMilliseconds, meets, resultKind));

            AutoCompleteOrderLogic.ShowOrderStatComparison(template, crafting, order, orderDesign, validSlots, finalPieces, baseScales, requirements);
            AutoCompleteOrderLogic.ApplyDesign(vm, template, orderDesign.UsedPieces.Length, validSlots, finalPieces, baseScales);
            AutoCompleteOrderLogic.ShowResultMessage(finalTier, meets, CountEmpty(finalPieces));
            return true;
        }

        /// <summary>
        /// 执行一个阶段的边际预计算 + 模型 DFS + 真值验证；无 VM/消息/应用副作用。
        /// 阶段1 candidates 仅空件+已解锁；阶段2 调用方传入追加订单原参考件后的候选副本。
        /// 每个阶段各自受 MaxVerify / MaxSearchNodes 限制；任一超限置 Truncated/StopReason。
        /// </summary>
        private static PassResult RunSearchPass(
            int phase,
            CraftingTemplate template, Crafting crafting, WeaponDesign orderDesign, CraftingOrder order,
            List<int> validSlots, List<CraftingPiece>[] candidates,
            Dictionary<int, AutoCompleteOrderLogic.StatRequirement> requirements, int[] reqTypes,
            CraftingPiece[] basePieces, int[] baseScales, StatBag baseBag,
            Dictionary<CraftingPiece, CandidateStats>[] statsCache, ref int precomputeTotal)
        {
            int slotCount = validSlots.Count;

            // 候选预计算（按槽缓存；阶段2复用的已解锁候选不会重复 GenerateItem）
            CandidateStats[][] stats = new CandidateStats[slotCount][];
            int[][] slotTiers = new int[slotCount][];
            for (int i = 0; i < slotCount; i++)
            {
                int n = candidates[i].Count;
                stats[i] = new CandidateStats[n];
                slotTiers[i] = new int[n];
                for (int j = 0; j < n; j++)
                {
                    CraftingPiece cand = candidates[i][j];
                    CandidateStats cs = GetOrComputeCandidateStats(i, cand, template, crafting, orderDesign, order,
                        validSlots, basePieces, baseScales, baseBag, reqTypes, requirements, statsCache, ref precomputeTotal);
                    stats[i][j] = cs;
                    slotTiers[i][j] = cs != null ? cs.Tier : 0;
                }
            }

            int[] cur = new int[slotCount];
            int[] best = null;
            int tierUpper = 0;
            for (int i = 0; i < slotCount; i++)
            {
                int maxT = 0;
                for (int j = 0; j < slotTiers[i].Length; j++)
                    if (slotTiers[i][j] > maxT) maxT = slotTiers[i][j];
                tierUpper += maxT;
            }
            int bestTier = tierUpper + 1;
            float bestGap = float.MaxValue;
            int[] bestGapCombo = null;
            int verifyCount = 0;
            int nodes = 0;
            bool stopped = false;
            string stopReason = null;

            // 每个槽位的「对每个要求属性的最大正向改善 / 最小负向改善」（剩余上界剪枝）
            float[][] bestRemain = new float[slotCount][];
            for (int i = 0; i < slotCount; i++)
            {
                bestRemain[i] = new float[reqTypes.Length];
                for (int t = 0; t < reqTypes.Length; t++)
                {
                    int type = reqTypes[t];
                    bool lowerBetter = (type == 0);
                    // Δ=0（基准件）始终是一个可选改变量，必须并入乐观上界；
                    // 生成失败的候选由 DeltaReady=false 排除，不能假装成零改变量。
                    float bestVal = 0f;
                    for (int j = 0; j < stats[i].Length; j++)
                    {
                        CandidateStats cs = stats[i][j];
                        if (cs == null || !cs.DeltaReady || cs.Delta == null) continue;
                        float v;
                        if (!cs.Delta.TryGetValue(type, out v)) continue;
                        if (lowerBetter ? v < bestVal : v > bestVal)
                            bestVal = v;
                    }
                    bestRemain[i][t] = bestVal;
                }
            }

            Action<int, int, float[]> dfs = null;
            dfs = (slot, totalTier, model) =>
            {
                if (stopped) return;
                nodes++;
                if (nodes > MaxSearchNodes)
                {
                    stopReason = "阶段" + phase + "节点预算截断（模型搜索未完成，未证明最优）";
                    stopped = true;
                    return;
                }
                if (totalTier > bestTier) return;      // 已更差（同 tier 还要比降序 tier profile，不能提前剪）

                if (slot == slotCount)
                {
                    // 伤害类型预筛：任一槽的候选破坏了订单要求的伤害类型 ⇒ 不满足
                    for (int i = 0; i < slotCount; i++)
                    {
                        CandidateStats chosen = stats[i][cur[i]];
                        if (chosen != null && chosen.TypeBad != null) return;
                    }

                    // 总 Tier 固定时，按每件从高到低的 Tier 向量做次级字典序；
                    // 先压低最高件，再压低第二高件……避免偏袒某个物理槽位。空槽 Tier=0。
                    float gap = ModelGap(model, reqTypes, requirements);
                    if (gap < bestGap)
                    {
                        bestGap = gap;
                        bestGapCombo = (int[])cur.Clone();
                    }
                    bool better = totalTier < bestTier || (totalTier == bestTier && IsLowerDescendingTierProfile(cur, best, slotTiers));
                    if (!better) return;
                    if (!ModelMeets(model, reqTypes, requirements)) return;
                    if (verifyCount >= MaxVerify)
                    {
                        stopReason = "阶段" + phase + "验证预算截断（模型搜索未完成，未证明最优）";
                        stopped = true;
                        return;
                    }
                    verifyCount++;

                    CraftingPiece[] pieces = new CraftingPiece[slotCount];
                    for (int i = 0; i < slotCount; i++)
                        pieces[i] = candidates[i][cur[i]];
                    ItemObject item = AutoCompleteOrderLogic.GenerateTempItem(template, crafting, orderDesign, validSlots, pieces, baseScales);
                    if (item != null && AutoCompleteOrderLogic.CheckItemMeetsOrder(order, item, requirements, false))
                    {
                        best = (int[])cur.Clone();
                        bestTier = totalTier;
                        // 只有真值验证通过才更新 best/bestTier；降序 tier profile 也只从该 best 读取比较。
                    }
                    return;
                }

                for (int j = 0; j < candidates[slot].Count; j++)
                {
                    CandidateStats cs = stats[slot][j];
                    int t = cs != null ? cs.Tier : 0;
                    int nt = totalTier + t;
                    if (nt > bestTier) continue;

                    if (cs == null || !cs.DeltaReady) continue; // 真值预计算失败的候选不能当 Δ=0 参与搜索
                    float[] next = (float[])model.Clone();
                    if (cs.Delta != null)
                    {
                        for (int k = 0; k < reqTypes.Length; k++)
                        {
                            float v;
                            if (cs.Delta.TryGetValue(reqTypes[k], out v))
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

            PassResult result = new PassResult();
            result.Best = best;
            result.BestTier = bestTier;
            result.BestGap = bestGap;
            result.BestGapCombo = bestGapCombo;
            result.Nodes = nodes;
            result.VerifyCount = verifyCount;
            result.Truncated = stopped;
            result.StopReason = stopReason;
            return result;
        }

        /// <summary>取或计算某槽候选的边际预计算（按 CraftingPiece 引用共享到两阶段缓存）。</summary>
        private static CandidateStats GetOrComputeCandidateStats(
            int slot, CraftingPiece cand,
            CraftingTemplate template, Crafting crafting, WeaponDesign orderDesign, CraftingOrder order,
            List<int> validSlots, CraftingPiece[] basePieces, int[] baseScales, StatBag baseBag,
            int[] reqTypes, Dictionary<int, AutoCompleteOrderLogic.StatRequirement> requirements,
            Dictionary<CraftingPiece, CandidateStats>[] statsCache, ref int precomputeTotal)
        {
            if (cand == null) return new CandidateStats { Tier = 0, DeltaReady = false, Delta = null, TypeBad = null };
            CandidateStats cached;
            if (statsCache[slot].TryGetValue(cand, out cached)) return cached;

            CandidateStats stats = new CandidateStats();
            stats.Tier = cand.IsEmptyPiece ? 0 : cand.PieceTier;
            stats.DeltaReady = false;
            stats.Delta = null;
            stats.TypeBad = null;
            statsCache[slot][cand] = stats;

            if (ReferenceEquals(cand, basePieces[slot]))
            {
                stats.Delta = new Dictionary<int, float>(); // 已知 Δ=0；与“生成/属性读取失败”分开
                stats.DeltaReady = true;
                return stats;
            }

            int slotCount = validSlots.Count;
            CraftingPiece[] trial = new CraftingPiece[slotCount];
            for (int k = 0; k < slotCount; k++)
                trial[k] = basePieces[k];
            trial[slot] = cand;

            ItemObject item = AutoCompleteOrderLogic.GenerateTempItem(template, crafting, orderDesign, validSlots, trial, baseScales);
            StatBag bag = ReadStats(order, item);
            precomputeTotal++;
            if (bag == null)
                return stats; // DeltaReady=false：失败候选保持不可用，不能当 Δ=0

            Dictionary<int, float> d = new Dictionary<int, float>();
            for (int t = 0; t < reqTypes.Length; t++)
            {
                int type = reqTypes[t];
                float b, c;
                baseBag.Vals.TryGetValue(type, out b);
                bag.Vals.TryGetValue(type, out c);
                d[type] = c - b;
            }
            stats.Delta = d;
            stats.DeltaReady = true;

            // 伤害类型预筛：替换后挥击/戳击的类型偏离订单要求 ⇒ 该候选用 typeBad 记录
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
            stats.TypeBad = bad;
            return stats;
        }

        /// <summary>
        /// 阶段2候选副本：复制阶段1候选列表，逐槽补入订单原参考件（按 ReferenceEquals 去重，缺省/未解锁才追加），
        /// 并按有效 Tier（空件=0）稳定排序（同 Tier 保持原顺序，新增参考件排在原同 Tier 之后）。
        /// </summary>
        private static List<CraftingPiece>[] BuildLockedFallbackCandidates(List<CraftingPiece>[] phase1Candidates, CraftingPiece[] basePieces)
        {
            int slotCount = phase1Candidates.Length;
            List<CraftingPiece>[] result = new List<CraftingPiece>[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                List<CraftingPiece> list = new List<CraftingPiece>(phase1Candidates[i]);
                CraftingPiece refPiece = basePieces[i];
                if (refPiece != null)
                {
                    bool exists = false;
                    for (int k = 0; k < list.Count; k++)
                    {
                        if (ReferenceEquals(list[k], refPiece))
                        {
                            exists = true;
                            break;
                        }
                    }
                    if (!exists) list.Add(refPiece);
                }
                StableSortCandidatesByTier(list);
                result[i] = list;
            }
            return result;
        }

        private static int EffectiveCandidateTier(CraftingPiece piece)
        {
            if (piece == null) return 0;
            return piece.IsEmptyPiece ? 0 : piece.PieceTier;
        }

        private static void StableSortCandidatesByTier(List<CraftingPiece> list)
        {
            for (int i = 1; i < list.Count; i++)
            {
                CraftingPiece item = list[i];
                int itemTier = EffectiveCandidateTier(item);
                int j = i - 1;
                while (j >= 0 && EffectiveCandidateTier(list[j]) > itemTier)
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = item;
            }
        }
        /// <summary>以引用相等校验：piece 必须属于该槽允许候选池。</summary>
        private static bool IsPieceInCandidatePool(CraftingPiece piece, List<CraftingPiece>[] pools, int slot)
        {
            if (piece == null || pools == null || slot < 0 || slot >= pools.Length || pools[slot] == null) return false;
            List<CraftingPiece> pool = pools[slot];
            for (int k = 0; k < pool.Count; k++)
                if (ReferenceEquals(pool[k], piece)) return true;
            return false;
        }

        private static int CountEmpty(CraftingPiece[] pieces)
        {
            int c = 0;
            for (int i = 0; i < pieces.Length; i++)
                if (pieces[i] != null && pieces[i].IsEmptyPiece) c++;
            return c;
        }

        /// <summary>
        /// 同总 Tier 下的次级比较：把 cur 与 best 各槽的有效 Tier（空槽 0）分别降序排列后做字典序比较。
        /// 首个不同位置更小者为 true；best==null（尚无真值验证通过的解）一律 true；完全相同返回 false。
        /// </summary>
        private static bool IsLowerDescendingTierProfile(int[] cur, int[] best, int[][] slotTiers)
        {
            if (best == null) return true;
            if (cur == null) return false;
            int n = slotTiers.Length;
            int[] curTiers = new int[n];
            int[] bestTiers = new int[n];
            for (int i = 0; i < n; i++)
            {
                curTiers[i] = (cur[i] >= 0 && cur[i] < slotTiers[i].Length) ? slotTiers[i][cur[i]] : 0;
                bestTiers[i] = (best[i] >= 0 && best[i] < slotTiers[i].Length) ? slotTiers[i][best[i]] : 0;
            }
            Array.Sort(curTiers);
            Array.Sort(bestTiers);
            for (int i = n - 1; i >= 0; i--)
            {
                if (curTiers[i] != bestTiers[i]) return curTiers[i] < bestTiers[i];
            }
            return false;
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
