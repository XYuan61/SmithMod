using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CraftingSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace SmithMod
{
    /// <summary>
    /// 一键完成订单入口：收集订单参考属性/有效槽位，构建阶段1候选（空件 + 已解锁件），交给 AutoCompleteOrderSolver。
    /// 求解器用一阶边际模型 + 真值验证；仅阶段1模型搜索在预算内跑完且未找到真值满足解、并显式允许锁件时，阶段2才追加订单原参考件再搜。
    /// 模型为近似筛选，不承诺全局真值最优；最终只应用一次设计并给屏幕结果提示。
    /// </summary>
    public static class AutoCompleteOrderLogic
    {
        // ==================== 数据结构 ====================
        internal struct StatRequirement
        {
            public float RequiredValue;
            public DamageTypes DamageType;
        }


        // ==================== 反射缓存 ====================
        private static readonly FieldInfo _craftingField;
        private static readonly FieldInfo _craftingBehaviorField;
        private static readonly FieldInfo _getCurrentHeroField;
        private static readonly MethodInfo _setDesignManuallyMethod;
        private static readonly MethodInfo _generateItemMethod;
        private static readonly MethodInfo _getStatDataForItemMethod;

        private static readonly Color DebugColor = Colors.Yellow;



        static AutoCompleteOrderLogic()
        {
            _craftingField = typeof(WeaponDesignVM).GetField("_crafting", BindingFlags.Instance | BindingFlags.NonPublic);
            _craftingBehaviorField = typeof(WeaponDesignVM).GetField("_craftingBehavior", BindingFlags.Instance | BindingFlags.NonPublic);
            _getCurrentHeroField = typeof(WeaponDesignVM).GetField("_getCurrentCraftingHero", BindingFlags.Instance | BindingFlags.NonPublic);
            _setDesignManuallyMethod = typeof(WeaponDesignVM).GetMethod("SetDesignManually", BindingFlags.Instance | BindingFlags.NonPublic);
            _generateItemMethod = typeof(Crafting).GetMethod("GenerateItem", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            _getStatDataForItemMethod = typeof(CraftingOrder).GetMethod("GetStatDataForItem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }

        // ==================== 入口 ====================
        public static bool Execute(WeaponDesignVM vm)
        {
            ShowDebug("===== 一键订单开始 =====");


            if (vm == null || !vm.IsInOrderMode || vm.ActiveCraftingOrder == null)
            {
                ShowError(ModText.Order_SelectOrder);
                return false;
            }

            CraftingOrder order = vm.ActiveCraftingOrder.CraftingOrder;
            if (order == null) { ShowError(ModText.Order_NoOrderData); return false; }
            ShowDebug($"订单难度: {order.OrderDifficulty}, 奖励: {order.BaseGoldReward}金");

            Dictionary<int, StatRequirement> requirements = GetReferenceRequirements(order);
            if (requirements.Count == 0)
            {
                ShowError(ModText.Order_NoOrderData);
                return false;
            }
            ShowDebug($"订单参考武器要求属性数: {requirements.Count}");

            Crafting crafting = _craftingField?.GetValue(vm) as Crafting;
            if (crafting == null) { ShowError(ModText.Order_NoCrafting); return false; }

            ICraftingCampaignBehavior behavior = _craftingBehaviorField?.GetValue(vm) as ICraftingCampaignBehavior;
            if (behavior == null) { ShowError(ModText.Order_NoBehavior); return false; }

            Hero currentHero = GetCurrentHero(vm);
            if (currentHero == null) { ShowError(ModText.Order_NoHero); return false; }
            ShowDebug($"锻造英雄: {currentHero.Name}");

            CraftingTemplate template = crafting.CurrentCraftingTemplate;
            if (template == null) { ShowError(ModText.Order_NoTemplate); return false; }
            ShowDebug($"武器模板: {template.StringId}");

            WeaponDesign orderDesign = order.WeaponDesignTemplate;
            if (orderDesign == null || orderDesign.UsedPieces == null || orderDesign.UsedPieces.Length == 0)
            {
                ShowError(ModText.Order_TemplateInvalid);
                return false;
            }

            List<int> validSlots = new List<int>();
            for (int i = 0; i < orderDesign.UsedPieces.Length; i++)
            {
                CraftingPiece cp = orderDesign.UsedPieces[i].CraftingPiece;
                if (cp != null && cp.IsValid)
                    validSlots.Add(i);
            }
            int slotCount = validSlots.Count;
            ShowDebug($"有效槽位: {slotCount}/{orderDesign.UsedPieces.Length}");
            if (slotCount == 0) { ShowError(ModText.Order_NoValidSlots); return false; }

            // 计算订单模板总Tier
            int initialTotalTier = 0;
            for (int i = 0; i < validSlots.Count; i++)
            {
                CraftingPiece op = orderDesign.UsedPieces[validSlots[i]].CraftingPiece;
                if (!op.IsEmptyPiece) initialTotalTier += op.PieceTier;
            }

            // 构建阶段1候选：空配件 + 已解锁配件，按有效 Tier 稳定升序；订单原参考件由求解器阶段2按需追加
            List<CraftingPiece>[] unlockedCandidates = BuildUnlockedCandidates(template, behavior, orderDesign, validSlots);

            ShowDebug("===== 自动订单：边际模型求解 =====");
            InformationManager.DisplayMessage(new InformationMessage(ModText.Order_Calculating, Colors.Yellow));

            // 求解器（边际模型 + 真值验证 + 两阶段锁件策略）：候选/应用只由 Solver 一处落地
            return AutoCompleteOrderSolver.Solve(vm, template, crafting, orderDesign, order, validSlots,
                unlockedCandidates, requirements);
        }

        // ==================== 辅助方法 ====================

        /// <summary>读取物品在订单视角下的属性列表（包一层反射调用，供求解器复用）。</summary>
        internal static IList GetStatListForItem(CraftingOrder order, ItemObject item)
        {
            if (order == null || item == null) return null;
            try
            {
                WeaponComponentData matchedWeapon = null;
                object[] args = new object[] { item, matchedWeapon };
                return _getStatDataForItemMethod != null ? _getStatDataForItemMethod.Invoke(order, args) as IList : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>真值满足候选 / 未确认近似结果的屏幕提示（求解器与旧路径共用）。</summary>
        internal static void ShowResultMessage(int finalTotalTier, bool meets, int emptyCount)
        {
            if (meets)
            {
                string msg = string.Format(ModText.Order_Complete, finalTotalTier);
                if (emptyCount > 0) msg += string.Format(ModText.Order_EmptySlots, emptyCount);
                InformationManager.DisplayMessage(new InformationMessage(msg, Color.FromUint(0xFF00C853)));
            }
            else
            {
                string msg = string.Format(ModText.Order_ClosestMatch, finalTotalTier);
                if (emptyCount > 0) msg += string.Format(ModText.Order_EmptySlots, emptyCount);
                InformationManager.DisplayMessage(new InformationMessage(msg, Color.FromUint(0xFFFF9800)));
            }
        }
        private static Hero GetCurrentHero(WeaponDesignVM vm)
        {
            if (_getCurrentHeroField?.GetValue(vm) is Delegate getHeroDel)
            {
                object result = getHeroDel.DynamicInvoke();
                if (result != null)
                {
                    PropertyInfo heroProp = result.GetType().GetProperty("Hero");
                    if (heroProp != null)
                        return heroProp.GetValue(result) as Hero;
                }
            }
            return null;
        }

        private static CraftingPiece FindEmptyPiece(CraftingTemplate template, CraftingPiece.PieceTypes pieceType)
        {
            foreach (CraftingPiece piece in template.Pieces)
            {
                if (piece.PieceType == pieceType && piece.IsEmptyPiece)
                    return piece;
            }
            return null;
        }

        private static List<CraftingPiece> GetUnlockedPiecesForSlot(
            CraftingTemplate template, ICraftingCampaignBehavior behavior, CraftingPiece.PieceTypes pieceType)
        {
            List<CraftingPiece> result = new List<CraftingPiece>();
            foreach (CraftingPiece piece in template.Pieces)
            {
                if (piece.PieceType != pieceType) continue;
                if (piece.IsEmptyPiece) continue;
                if (piece.IsHiddenOnDesigner) continue;
                if (!behavior.IsOpened(piece, template)) continue;
                result.Add(piece);
            }
            StableSortPiecesByTier(result);
            return result;
        }

        private static int GetEffectivePieceTier(CraftingPiece piece)
        {
            if (piece == null) return 0;
            return piece.IsEmptyPiece ? 0 : piece.PieceTier;
        }

        /// <summary>按有效 Tier（空件=0）稳定升序排序：同 Tier 保持原顺序，保证候选下标可复现。</summary>
        private static void StableSortPiecesByTier(List<CraftingPiece> pieces)
        {
            for (int i = 1; i < pieces.Count; i++)
            {
                CraftingPiece item = pieces[i];
                int itemTier = GetEffectivePieceTier(item);
                int j = i - 1;
                while (j >= 0 && GetEffectivePieceTier(pieces[j]) > itemTier)
                {
                    pieces[j + 1] = pieces[j];
                    j--;
                }
                pieces[j + 1] = item;
            }
        }

        /// <summary>
        /// 构建阶段1候选列表：空配件 + 已解锁配件，按有效 Tier（空件=0）稳定升序。
        /// 第一阶段不加入锁定参考件；订单原参考件由求解器在允许锁件的第二阶段按需补入。
        /// </summary>
        private static List<CraftingPiece>[] BuildUnlockedCandidates(
            CraftingTemplate template, ICraftingCampaignBehavior behavior,
            WeaponDesign orderDesign, List<int> validSlots)
        {
            int slotCount = validSlots.Count;
            List<CraftingPiece>[] candidates = new List<CraftingPiece>[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                int origIdx = validSlots[i];
                CraftingPiece orderPiece = orderDesign.UsedPieces[origIdx].CraftingPiece;
                CraftingPiece.PieceTypes pieceType = orderPiece.PieceType;

                candidates[i] = new List<CraftingPiece>();

                CraftingPiece emptyPiece = FindEmptyPiece(template, pieceType);
                if (emptyPiece != null)
                    candidates[i].Add(emptyPiece);

                foreach (CraftingPiece piece in GetUnlockedPiecesForSlot(template, behavior, pieceType))
                    candidates[i].Add(piece);

                StableSortPiecesByTier(candidates[i]);
            }
            return candidates;
        }

        /// <summary>
        /// 构造完整长度的WeaponDesignElement数组，有效槽位用选中配件，无效槽位用订单原配件。
        /// </summary>
        internal static ItemObject GenerateTempItem(
            CraftingTemplate template, Crafting crafting,
            WeaponDesign orderDesign, List<int> validSlots,
            CraftingPiece[] pieces, int[] scales)
        {
            try
            {
                int totalSlots = orderDesign.UsedPieces.Length;
                WeaponDesignElement[] elements = new WeaponDesignElement[totalSlots];

                // 先全部用订单模板原配件填充（保证数组长度和CalculatePivotDistances一致）
                for (int i = 0; i < totalSlots; i++)
                    elements[i] = orderDesign.UsedPieces[i];

                // 有效槽位替换为选中的配件
                for (int i = 0; i < validSlots.Count; i++)
                    elements[validSlots[i]] = WeaponDesignElement.CreateUsablePiece(pieces[i], scales[i]);

                string tempId = "smithmod_autocomplete_" + Guid.NewGuid().ToString("N");
                WeaponDesign tempDesign = new WeaponDesign(template, new TextObject(""), elements, tempId);

                object[] args = new object[]
                {
                    tempDesign, new TextObject(""), crafting.CurrentCulture,
                    template.ItemModifierGroup, null, tempId
                };
                _generateItemMethod.Invoke(null, args);
                return args[4] as ItemObject;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][自动订单] GenerateTempItem异常: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 获取订单参考武器(PreCraftedWeaponDesignItem)的属性要求。
        /// 原生订单系统通过CheckForBonusesAndPenalties将玩家武器与参考武器的CurValue逐一对比，
        /// 而非与模板XML的max_value对比。max_value只是UI显示用的量程上限（如200/500）。
        /// </summary>
        private static Dictionary<int, StatRequirement> GetReferenceRequirements(CraftingOrder order)
        {
            var requirements = new Dictionary<int, StatRequirement>();
            try
            {
                ItemObject refItem = order.PreCraftedWeaponDesignItem;
                if (refItem == null)
                {
                    ShowDebug("参考武器为null");
                    return requirements;
                }

                WeaponComponentData matchedWeapon = null;
                object[] args = new object[] { refItem, matchedWeapon };
                IList stats = _getStatDataForItemMethod.Invoke(order, args) as IList;
                if (stats == null) return requirements;

                foreach (object statObj in stats)
                {
                    Type statType = statObj.GetType();
                    bool isValid = (bool)statType.GetProperty("IsValid").GetValue(statObj);
                    if (!isValid) continue;

                    object typeObj = statType.GetField("Type").GetValue(statObj);
                    int statTypeInt = (int)typeObj;
                    float curValue = (float)statType.GetField("CurValue").GetValue(statObj);
                    DamageTypes damageType = (DamageTypes)statType.GetField("DamageType").GetValue(statObj);
                    TextObject descText = statType.GetField("DescriptionText").GetValue(statObj) as TextObject;
                    requirements[statTypeInt] = new StatRequirement { RequiredValue = curValue, DamageType = damageType };

                    string statName = descText != null ? descText.ToString() : typeObj.ToString();
                    ShowDebug($"  要求 {statName}: {curValue:F1} (伤害类型:{damageType})");
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][自动订单] GetReferenceRequirements异常: {ex.Message}");
            }
            return requirements;
        }

        /// <summary>
        /// 用原生GetStatDataForItem检查物品是否满足订单要求。
        /// 订单要求是参考武器(PreCraftedWeaponDesignItem)的实际属性值，不是模板XML的max_value。
        /// 重量：CurValue <= 参考值；其他属性：CurValue >= 参考值。
        /// </summary>
        internal static bool CheckItemMeetsOrder(CraftingOrder order, ItemObject item, Dictionary<int, StatRequirement> requirements, bool debugLog)
        {
            try
            {
                WeaponComponentData matchedWeapon = null;
                object[] args = new object[] { item, matchedWeapon };
                IList stats = _getStatDataForItemMethod.Invoke(order, args) as IList;
                if (stats == null || stats.Count == 0) return false;

                bool allMet = true;
                HashSet<int> checkedTypes = new HashSet<int>();
                foreach (object statObj in stats)
                {
                    Type statType = statObj.GetType();

                    float curValue = (float)statType.GetField("CurValue").GetValue(statObj);
                    object typeObj = statType.GetField("Type").GetValue(statObj);
                    int statTypeInt = (int)typeObj;
                    DamageTypes curDamageType = (DamageTypes)statType.GetField("DamageType").GetValue(statObj);
                    TextObject descText = statType.GetField("DescriptionText").GetValue(statObj) as TextObject;
                    bool isValid = (bool)statType.GetProperty("IsValid").GetValue(statObj);

                    if (!isValid) continue;

                    if (!requirements.ContainsKey(statTypeInt)) continue;

                    StatRequirement req = requirements[statTypeInt];

                    // 伤害类属性必须匹配伤害类型（钝伤/刺伤/劈砍）
                    bool isDamageStat = (statTypeInt == 4 || statTypeInt == 5);
                    if (isDamageStat && curDamageType != req.DamageType)
                    {
                        allMet = false;
                        checkedTypes.Add(statTypeInt);
                        if (debugLog)
                        {
                            string statName = descText != null ? descText.ToString() : typeObj.ToString();
                            ShowDebug($"  [XX] {statName}: 伤害类型不匹配 (成品:{curDamageType} 要求:{req.DamageType})");
                        }
                        continue;
                    }

                    checkedTypes.Add(statTypeInt);

                    bool isLowerBetter = (statTypeInt == 0); // Weight
                    bool met = isLowerBetter ? (curValue <= req.RequiredValue) : (curValue >= req.RequiredValue);
                    if (!met) allMet = false;

                    if (debugLog)
                    {
                        string statName = descText != null ? descText.ToString() : typeObj.ToString();
                        string mark = met ? "OK" : "XX";
                        string compare = isLowerBetter
                            ? $"{curValue:F1}/{req.RequiredValue:F1} (越低越好)"
                            : $"{curValue:F1}/{req.RequiredValue:F1}";
                        // 伤害类属性把「成品类型 / 要求类型」一起打出来（钝伤 vs 刺伤一眼可对）
                        if (isDamageStat)
                            compare += $" [类型 {curDamageType}/{req.DamageType}]";
                        ShowDebug($"  [{mark}] {statName}: {compare}");
                    }
                }

                // 参考武器有但玩家武器缺少的属性，判定不满足
                foreach (int reqType in requirements.Keys)
                {
                    if (!checkedTypes.Contains(reqType))
                    {
                        allMet = false;
                        if (debugLog)
                            ShowDebug($"  [XX] 缺少属性类型: {reqType}");
                    }
                }

                return allMet;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][自动订单] CheckItemMeetsOrder异常: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// 构造完整长度的ValueTuple数组，有效槽位传选中配件，无效槽位传null（SetDesignManually跳过）。
        /// </summary>
        internal static void ApplyDesign(
            WeaponDesignVM vm, CraftingTemplate template, int totalSlots,
            List<int> validSlots, CraftingPiece[] pieces, int[] scales)
        {
            try
            {
                ValueTuple<CraftingPiece, int>[] piecesTuple = new ValueTuple<CraftingPiece, int>[totalSlots];
                for (int i = 0; i < totalSlots; i++)
                    piecesTuple[i] = ValueTuple.Create((CraftingPiece)null, 100);

                for (int i = 0; i < validSlots.Count; i++)
                    piecesTuple[validSlots[i]] = ValueTuple.Create(pieces[i], scales[i]);

                _setDesignManuallyMethod.Invoke(vm, new object[] { template, piecesTuple, false });
            }
            catch (Exception ex)
            {
                ShowError(ModText.Order_ApplyFailed + ex.Message);
                DebugLog.Error($"[SmithMod][自动订单] ApplyDesign异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 显示最终成品属性与订单要求的对比。
        /// </summary>
        internal static void ShowOrderStatComparison(
            CraftingTemplate template, Crafting crafting, CraftingOrder order,
            WeaponDesign orderDesign, List<int> validSlots,
            CraftingPiece[] pieces, int[] scales,
            Dictionary<int, StatRequirement> requirements)
        {
            try
            {
                ItemObject tempItem = GenerateTempItem(template, crafting, orderDesign, validSlots, pieces, scales);
                if (tempItem == null) { ShowDebug("属性对比：无法生成临时物品"); return; }

                ShowDebug("--- 成品属性 vs 订单要求 ---");
                bool met = CheckItemMeetsOrder(order, tempItem, requirements, true);
                ShowDebug(met ? "--- 全部满足 ---" : "--- 存在未满足项 ---");
            }
            catch (Exception ex)
            {
                ShowDebug($"属性对比异常: {ex.Message}");
                DebugLog.Error($"[SmithMod] 属性对比异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        internal static void ShowDebug(string msg)
        {
            DebugLog.Info($"[SmithMod][自动订单] {msg}");
        }

        internal static void ShowError(string msg)
        {
            InformationManager.DisplayMessage(new InformationMessage(msg, Colors.Red));
            DebugLog.Info($"[SmithMod] 一键订单失败: {msg}");
        }
    }
}
