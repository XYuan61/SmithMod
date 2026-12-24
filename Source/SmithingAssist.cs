using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SmithMod.GUI.Mixins;
using SmithMod.Utils;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Smelting;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace SmithMod
{
    /// <summary>
    /// 核心补丁：修改相等判断
    /// 原生是比较Item引用，我们对玩家锻造武器改为比较名称、品质、武器类型、配件和尺寸
    /// 其他物品完全走原生引用比较逻辑
    /// </summary>
    [HarmonyPatch(typeof(EquipmentElement), nameof(EquipmentElement.IsEqualTo))]
    internal static class SmithingIsEqualToPatch
    {
        // 合并过程中临时启用精确引用比较，避免AddToCounts内部找错物品
        public static bool _useExactCompare = false;

        static bool Prefix(EquipmentElement __instance, EquipmentElement other, ref bool __result)
        {
            try
            {
                // 开关关闭或者正在执行合并操作，直接走原生引用比较
                if (!SmithModSettings.Instance.StackSameCraftedWeapons || _useExactCompare)
                {
                    return true;
                }

                // 两个都是玩家锻造武器才用我们的比较逻辑
                if (__instance.Item != null && other.Item != null && __instance.Item.IsCraftedByPlayer && other.Item.IsCraftedByPlayer)
                {
                    // 防御：WeaponDesign或UsedPieces为null时走原生引用比较，避免空引用崩溃
                    if (__instance.Item.WeaponDesign == null || other.Item.WeaponDesign == null
                        || __instance.Item.WeaponDesign.UsedPieces == null || other.Item.WeaponDesign.UsedPieces == null
                        || __instance.Item.WeaponDesign.Template == null || other.Item.WeaponDesign.Template == null)
                    {
                        return true;
                    }

                    // 武器类型（模板）相同
                    bool sameType = __instance.Item.WeaponDesign.Template == other.Item.WeaponDesign.Template;
                    // 品质相同
                    bool sameQuality = __instance.ItemModifier == other.ItemModifier;
                    // 名称相同
                    bool sameName = __instance.Item.Name != null && other.Item.Name != null
                        && __instance.Item.Name.ToString() == other.Item.Name.ToString();

                    // 配件数量相同
                    WeaponDesignElement[] pieces1 = __instance.Item.WeaponDesign.UsedPieces;
                    WeaponDesignElement[] pieces2 = other.Item.WeaponDesign.UsedPieces;
                    bool samePieces = pieces1.Length == pieces2.Length;
                    if (samePieces)
                    {
                        // 逐个比较配件和缩放百分比
                        for (int i = 0; i < pieces1.Length; i++)
                        {
                            WeaponDesignElement p1 = pieces1[i];
                            WeaponDesignElement p2 = pieces2[i];
                            // 防御：数组元素为null时视为不同
                            if (p1 == null || p2 == null)
                            {
                                if (p1 != p2) samePieces = false;
                                if (!samePieces) break;
                                continue;
                            }
                            // 配件相同，并且缩放百分比完全相同
                            if (p1.CraftingPiece != p2.CraftingPiece || p1.ScalePercentage != p2.ScalePercentage)
                            {
                                samePieces = false;
                                break;
                            }
                        }
                    }

                    // 用法清单一致（混锻武器可能同配件不同用法 ⇒ 那是两件不同的武器，不是同一件）
                    bool sameUsages = AreSameUsages(__instance.Item, other.Item);

                    __result = sameType && sameQuality && sameName && samePieces && sameUsages;
                    return false; // 跳过原生引用比较
                }

                // 非锻造物品完全走原生引用比较
                return true;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][堆叠] IsEqualTo Prefix异常，放行原生比较: {ex.Message}");
                return true;
            }
        }

        /// <summary>
        /// 合并玩家背包中所有相同的锻造武器，循环校验直到没有重复为止
        /// </summary>
        public static void MergeAllCraftedWeapons()
        {
            if (!SmithModSettings.Instance.StackSameCraftedWeapons)
                return;
            if (PartyBase.MainParty == null)
                return;

            ItemRoster roster = PartyBase.MainParty.ItemRoster;
            _useExactCompare = true;

            try
            {
                bool mergedAny;
                int totalMerged = 0;
                do
                {
                    mergedAny = false;
                    // 从后往前遍历，合并后删除后面的重复项，避免索引错乱
                    for (int i = roster.Count - 1; i >= 0; i--)
                    {
                        ItemRosterElement current = roster.GetElementCopyAtIndex(i);
                        if (current.EquipmentElement.Item == null || !current.EquipmentElement.Item.IsCraftedByPlayer)
                            continue;

                        // 找前面有没有相同的武器
                        for (int j = 0; j < i; j++)
                        {
                            ItemRosterElement earlier = roster.GetElementCopyAtIndex(j);
                            if (earlier.EquipmentElement.Item == null || !earlier.EquipmentElement.Item.IsCraftedByPlayer)
                                continue;

                            if (AreSameCraftedWeapon(current.EquipmentElement, earlier.EquipmentElement))
                            {
                                // 把当前武器数量加到前面的上面，当前的清零
                                roster.AddToCounts(earlier.EquipmentElement, current.Amount);
                                roster.AddToCounts(current.EquipmentElement, -current.Amount);
                                mergedAny = true;
                                totalMerged += current.Amount;
                                break;
                            }
                        }
                    }
                    // 只要本次循环有合并，就再遍历一次，确保没有链式重复漏合并
                } while (mergedAny);

                if (totalMerged > 0)
                {
                    DebugLog.Info($"[SmithMod] 自动堆叠完成，共合并 {totalMerged} 件锻造武器");
                    // 合并完成后如果当前在熔炼界面，主动刷新熔炼列表，避免显示旧数据
                    if (SmeltingVMMixin.Current != null)
                    {
                        SmeltingVMMixin.Current.RefreshSmeltingList();
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][堆叠] 合并过程异常: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                _useExactCompare = false;
            }

            // 终极保底：循环校验结束后再完整执行一次合并，确保万无一失
            try
            {
                _useExactCompare = true;
                for (int i = roster.Count - 1; i >= 0; i--)
                {
                    // ⚠️ 元素可能在合并过程中被移除（roster 变小）⇒ 索引会越界，
                    // 越界时 GetElementCopyAtIndex 只触发 Debug.FailedAssert 并返回 Invalid（不抛异常但噪音大且逻辑失真）
                    if (i >= roster.Count) continue;
                    ItemRosterElement current = roster.GetElementCopyAtIndex(i);
                    if (current.EquipmentElement.Item == null || !current.EquipmentElement.Item.IsCraftedByPlayer)
                        continue;
                    for (int j = 0; j < i; j++)
                    {
                        ItemRosterElement earlier = roster.GetElementCopyAtIndex(j);
                        if (earlier.EquipmentElement.Item == null || !earlier.EquipmentElement.Item.IsCraftedByPlayer)
                            continue;
                        if (AreSameCraftedWeapon(current.EquipmentElement, earlier.EquipmentElement))
                        {
                            roster.AddToCounts(earlier.EquipmentElement, current.Amount);
                            roster.AddToCounts(current.EquipmentElement, -current.Amount);
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][堆叠] 终极保底合并异常: {ex.Message}");
            }
            finally
            {
                _useExactCompare = false;
            }
        }

        /// <summary>
        /// 判断两把锻造武器是否完全相同（模板、品质、名称、配件、尺寸）
        /// </summary>
        private static bool AreSameCraftedWeapon(EquipmentElement a, EquipmentElement b)
        {
            // 防御：Item或WeaponDesign为null时不参与合并
            if (a.Item == null || b.Item == null
                || a.Item.WeaponDesign == null || b.Item.WeaponDesign == null
                || a.Item.WeaponDesign.Template == null || b.Item.WeaponDesign.Template == null
                || a.Item.WeaponDesign.UsedPieces == null || b.Item.WeaponDesign.UsedPieces == null)
                return false;

            if (a.Item.WeaponDesign.Template != b.Item.WeaponDesign.Template)
                return false;
            if (a.ItemModifier != b.ItemModifier)
                return false;
            if (a.Item.Name == null || b.Item.Name == null
                || a.Item.Name.ToString() != b.Item.Name.ToString())
                return false;

            WeaponDesignElement[] pieces1 = a.Item.WeaponDesign.UsedPieces;
            WeaponDesignElement[] pieces2 = b.Item.WeaponDesign.UsedPieces;
            if (pieces1.Length != pieces2.Length)
                return false;

            for (int k = 0; k < pieces1.Length; k++)
            {
                if (pieces1[k] == null || pieces2[k] == null)
                {
                    if (pieces1[k] != pieces2[k]) return false;
                    continue;
                }
                if (pieces1[k].CraftingPiece != pieces2[k].CraftingPiece || pieces1[k].ScalePercentage != pieces2[k].ScalePercentage)
                    return false;
            }

            // 用法清单也必须一致（混锻武器可以同配件不同用法 ⇒ 不合并）
            return AreSameUsages(a.Item, b.Item);
        }

        /// <summary>
        /// 用法清单是否一致。混锻武器的「用法」是 ItemObject.Weapons（实例级描述符序列），
        /// 不在 WeaponDesign 里 ⇒ 同配件不同用法是两件不同的武器。
        /// 顺序敏感：两把的用法顺序不同也判不同，宁可少合并，不错合并。
        /// </summary>
        private static bool AreSameUsages(ItemObject item1, ItemObject item2)
        {
            MBReadOnlyList<WeaponComponentData> usages1 = item1.Weapons;
            MBReadOnlyList<WeaponComponentData> usages2 = item2.Weapons;

            // 防御：Weapons 可能还没填（读档重建中）⇒ 两边都空才算相同（保守）
            if (usages1 == null || usages2 == null)
                return usages1 == null && usages2 == null;
            if (usages1.Count != usages2.Count)
                return false;

            for (int i = 0; i < usages1.Count; i++)
            {
                WeaponComponentData w1 = usages1[i];
                WeaponComponentData w2 = usages2[i];
                if (w1 == null || w2 == null)
                {
                    if (w1 != w2) return false;
                    continue;
                }
                if (w1.WeaponDescriptionId != w2.WeaponDescriptionId)
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// 补丁：拦截锻造主按钮（CraftingVM.ExecuteMainAction），批量锻造开关打开时弹出数量面板
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), nameof(CraftingVM.ExecuteMainAction))]
    internal static class SmithingCraftMainActionPatch
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix(CraftingVM __instance)
        {
            try
            {
                // 防御性检查：原生熔炼/精炼分支没有CurrentCraftingHero的null检查，
                // 锻造完成后英雄选择可能被重置，此时点熔炼会NRE崩溃，直接阻断
                if (__instance.CurrentCraftingHero == null)
                {
                    DebugLog.Info("[SmithMod][防御] CurrentCraftingHero为null，阻断ExecuteMainAction避免崩溃");
                    return false;
                }

                // 批量锻造执行中，直接放行
                if (CraftingBulkForgeMixin.Current != null && CraftingBulkForgeMixin.Current._isBulkForging)
                    return true;

                // 只在锻造模式下拦截，熔炼/精炼/重铸模式一律放行（和批量熔炼/精炼补丁只拦截各自模式方法对齐）
                if (!__instance.IsInCraftingMode)
                    return true;

                // 订单模式放行：订单武器交付NPC不能批量锻造，只在自由锻造模式生效
                if (__instance.WeaponDesign != null && __instance.WeaponDesign.IsInOrderMode)
                    return true;

                // 反射获取当前锻造英雄（快捷键和数量面板都需要）
                Hero currentHero = null;
                if (CraftingBulkForgeMixin.Current != null)
                {
                    FieldInfo getHeroField = typeof(WeaponDesignVM).GetField("_getCurrentCraftingHero", BindingFlags.Instance | BindingFlags.NonPublic);
                    WeaponDesignVM weaponDesignVM = CraftingBulkForgeMixin.Current.VM;
                    if (getHeroField?.GetValue(weaponDesignVM) is Delegate getHeroDel)
                    {
                        object result = getHeroDel.DynamicInvoke();
                        if (result != null)
                        {
                            PropertyInfo heroProp = result.GetType().GetProperty("Hero");
                            if (heroProp != null)
                                currentHero = heroProp.GetValue(result) as Hero;
                        }
                    }
                }

                // 快捷键检测：Shift=10次，Ctrl=最大数量
                if (SmithModSettings.Instance.EnableBatchShortcut && CraftingBulkForgeMixin.Current != null && currentHero != null)
                {
                    CraftingBulkForgeMixin.Current.RefreshMaxForgeQuantityPublic(currentHero);
                    int maxCount = CraftingBulkForgeMixin.Current.GetMaxBulkForgeQuantity();
                    int shortcutCount = BatchShortcutHelper.GetShortcutExecuteCount(maxCount);

                    if (shortcutCount > 0)
                    {
                        DebugLog.Info($"[SmithMod][快捷键锻造] 检测到快捷键，执行数量: {shortcutCount}/{maxCount}");
                        CraftingBulkForgeMixin.Current.ExecuteShortcutBulkForge(shortcutCount, currentHero);
                        return false;
                    }
                }

                // 自由锻造模式且开关打开时，弹出数量面板
                if (SmithModSettings.Instance.EnableBulkForging && CraftingBulkForgeMixin.Current != null)
                {
                    CraftingBulkForgeMixin.Current.ExecuteShowForgeQuantityPanel(currentHero);
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                // Prefix本身异常时，放行原生方法并记录日志，避免阻断玩家操作
                DebugLog.Error($"[SmithMod][批量锻造] Prefix异常，放行原生逻辑: {ex.Message}\n{ex.StackTrace}");
                return true;
            }
        }

        // 批量锻造时，原生执行完创建弹窗后自动点完成，走原生完整命名流程（构造函数补丁已设置带品质前缀的配方名）
        static void Postfix(CraftingVM __instance)
        {
            try
            {
                if (CraftingBulkForgeMixin.Current != null && CraftingBulkForgeMixin.Current._isBulkForging)
                {
                    WeaponDesignVM weaponDesignVM = CraftingBulkForgeMixin.Current.VM;
                    WeaponDesignResultPopupVM popup = weaponDesignVM.CraftingResultPopup;
                    if (popup == null) return;

                    // 命名已由 WeaponDesignResultPopupVM_Constructor_Patch 处理，这里直接完成
                    DebugLog.Info($"[SmithMod][批量锻造] 自动完成弹窗，当前武器名: {popup.ItemName}");

                    // 调用弹窗自己的完成方法，走原生完整流程：设置武器名、弹入背包提示、执行回调
                    popup.ExecuteFinalizeCrafting();
                    // 确保弹窗关闭，玩家看不到结果窗口
                    weaponDesignVM.CraftingResultPopup = null;
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][批量锻造] Postfix异常: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }

    /// <summary>
    /// 批量锻造期间抑制 CraftingVM.UpdateAll 的“逐件全量刷新”（材料需求/库存、
    /// 全体英雄体力与技能、主按钮可用性重算）。数据层每件照常结算，UI 刷新推迟到整批
    /// 结束后由 RefreshCraftingParentUI 统一补一次，从根上消除“锻一件卡一下”。
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "UpdateAll")]
    internal static class SmithingCraftUpdateAllSuppressPatch
    {
        static bool Prefix()
        {
            try
            {
                if (CraftingBulkForgeMixin.Current != null && CraftingBulkForgeMixin.Current._isBulkForging)
                    return false;

            }
            catch { }
            return true;
        }
    }
    /// <summary>
    /// 补丁：锻造完成后自动合并相同武器
    /// </summary>
    [HarmonyPatch(typeof(WeaponDesignVM), nameof(WeaponDesignVM.ExecuteFinalizeCrafting))]
    internal static class SmithingCraftCompletePatch
    {
        static void Postfix()
        {
            try
            {
                SmithingIsEqualToPatch.MergeAllCraftedWeapons();
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][堆叠] 锻造完成合并异常: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
}
