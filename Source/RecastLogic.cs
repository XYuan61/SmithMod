using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Library;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.Core.ViewModelCollection.Information;
using SmithMod.GUI.Mixins;

namespace SmithMod
{
    /// <summary>
    /// 切换到锻造模式前自动关闭重铸
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "ExecuteSwitchToCrafting")]
    internal static class RecastSwitchCraftingPatch
    {
        static bool Prefix()
        {
            try
            {
                if (RecastVMMixin.Current != null)
                {
                    RecastVMMixin.Current.OnOtherModeSwitched();
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 切换锻造模式Prefix异常: {ex.Message}");
            }
            return true; // 继续执行原生方法
        }

        static void Postfix()
        {
            try
            {
                if (RecastVMMixin.Current != null)
                {
                    // 原生方法执行后IsInCraftingMode已更新，再刷新一次WeaponDesignVM
                    RecastVMMixin.Current.RefreshWeaponDesign();
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 切换锻造模式Postfix异常: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 切换到熔炼模式前自动关闭重铸
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "ExecuteSwitchToSmelting")]
    internal static class RecastSwitchSmeltingPatch
    {
        static bool Prefix()
        {
            try
            {
                if (RecastVMMixin.Current != null)
                {
                    RecastVMMixin.Current.OnOtherModeSwitched();
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 切换熔炼模式Prefix异常: {ex.Message}");
            }
            return true;
        }

        static void Postfix()
        {
            try
            {
                if (RecastVMMixin.Current != null)
                {
                    RecastVMMixin.Current.RefreshWeaponDesign();
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 切换熔炼模式Postfix异常: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 切换到精炼模式前自动关闭重铸
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "ExecuteSwitchToRefinement")]
    internal static class RecastSwitchRefinementPatch
    {
        static bool Prefix()
        {
            try
            {
                if (RecastVMMixin.Current != null)
                {
                    RecastVMMixin.Current.OnOtherModeSwitched();
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 切换精炼模式Prefix异常: {ex.Message}");
            }
            return true;
        }

        static void Postfix()
        {
            try
            {
                if (RecastVMMixin.Current != null)
                {
                    RecastVMMixin.Current.RefreshWeaponDesign();
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 切换精炼模式Postfix异常: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 重铸模式下主按钮文字改为"重铸"
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "get_MainActionText")]
    internal static class RecastMainActionTextPatch
    {
        static bool Prefix(ref string __result)
        {
            try
            {
                // 金币精炼（铁匠铺购买）：主按钮显示“购买”。
                // ⚠️ 必须判「金币精炼是否真正生效」而不是只判开关：开关只在精炼界面打开、切模式后仍残留
                //（铁匠铺三种模式共用同一个 CraftingVM，Mixin 实例不销毁）⇒ 只判开关会让锻造/熔炼的主按钮也显示“购买”。
                if (RefinementVMMixin.IsGoldRefineActive)
                {
                    __result = ModText.UI_Buy;
                    return false; // 跳过原生getter
                }
                // 模块总闸：重铸关闭时这条分支不接管（下面的金币精炼分支不受影响）
                if (SmithModuleSwitches.RecastEnabled && RecastVMMixin.Current != null && RecastVMMixin.Current.IsInRecastMode)
                {
                    __result = RecastVMMixin.Current.RecastMainActionText;
                    return false; // 跳过原生getter
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 主按钮文字Prefix异常: {ex.Message}");
            }
            return true; // 执行原生逻辑
        }
    }

    /// <summary>
    /// 重铸模式下主按钮可用状态绑定我们的CanExecuteRecast
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "get_IsMainActionEnabled")]
    internal static class RecastMainActionEnabledPatch
    {
        static bool Prefix(ref bool __result)
        {
            try
            {
                if (SmithModuleSwitches.RecastEnabled && RecastVMMixin.Current != null && RecastVMMixin.Current.IsInRecastMode)
                {
                    __result = RecastVMMixin.Current.IsRecastMainActionEnabled;
                    return false;
                }
                if (SmithModuleSwitches.EquipmentCraftEnabled && RecastVMMixin.Current != null && RecastVMMixin.Current.IsInEquipmentCraftMode)
                {
                    __result = RecastVMMixin.Current.CanCraftEquipment;
                    return false;
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 主按钮状态Prefix异常: {ex.Message}");
            }
            return true;
        }
    }

    /// <summary>
    /// 装备制作模式下，拦截武器3D预览的getter，返回装备预览数据
    /// </summary>
    /// <summary>
    /// 重铸/装备制作模式下点击主按钮执行我们的逻辑
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "ExecuteMainAction")]
    internal static class RecastMainActionExecutePatch
    {
        static bool Prefix()
        {
            try
            {
                if (SmithModuleSwitches.RecastEnabled && RecastVMMixin.Current != null && RecastVMMixin.Current.IsInRecastMode)
                {
                    RecastVMMixin.Current.ExecuteRecast();
                    return false; // 跳过原生执行
                }

                // 装备制作模式：执行制作逻辑
                if (SmithModuleSwitches.EquipmentCraftEnabled && RecastVMMixin.Current != null && RecastVMMixin.Current.IsInEquipmentCraftMode)
                {
                    RecastVMMixin.Current.ExecuteCraftEquipment();
                    return false; // 跳过原生执行
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 执行主按钮Prefix异常: {ex.Message}\n{ex.StackTrace}");
            }
            return true;
        }
    }

    /// <summary>
    /// 重铸功能核心逻辑实现
    /// 处理武器重铸、属性重置、材料消耗等核心逻辑
    /// </summary>
    public static class RecastLogic
    {
        // 反射缓存当前工匠字段
        private static readonly FieldInfo _activeCraftingHeroField;

        static RecastLogic()
        {
            // 缓存CraftingCampaignBehavior._activeCraftingHero私有字段
            var craftingBehaviorType = typeof(CraftingCampaignBehavior);
            _activeCraftingHeroField = craftingBehaviorType.GetField("_activeCraftingHero", BindingFlags.Instance | BindingFlags.NonPublic);
            DebugLog.Info($"[SmithMod][Recast] 重铸逻辑反射缓存: _activeCraftingHero={_activeCraftingHeroField != null}");
        }

        /// <summary>
        /// 获取当前选择的工匠英雄（和锻造/熔炼界面用的同一个）
        /// </summary>
        public static Hero GetCurrentCraftingHero()
        {
            var campaign = Campaign.Current;
            if (campaign == null) return null;

            var craftingBehavior = campaign.GetCampaignBehavior<CraftingCampaignBehavior>();
            if (craftingBehavior == null || _activeCraftingHeroField == null) return null;

            return _activeCraftingHeroField.GetValue(craftingBehavior) as Hero;
        }

        /// <summary>
        /// 按指定顺序获取英雄的装备列表：头甲→肩甲→胸甲→手甲→腿甲→马铠→武器1-4
        /// </summary>
        /// <param name="hero">要读取装备的英雄</param>
        /// <returns>按顺序排列的非空装备，包含装备槽位索引</returns>
        public static List<(EquipmentIndex slot, EquipmentElement element)> GetOrderedEquipment(Hero hero)
        {
            var result = new List<(EquipmentIndex, EquipmentElement)>();
            if (hero?.BattleEquipment == null) return result;

            var equipment = hero.BattleEquipment;

            // 按顺序添加装备槽，同时记录槽位索引
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Head);      // 头甲
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Cape);      // 肩甲/披风
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Body);      // 胸甲
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Gloves);    // 手甲
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Leg);       // 腿甲
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.HorseHarness); // 马铠
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Weapon0);   // 武器1
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Weapon1);   // 武器2
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Weapon2);   // 武器3
            AddEquipmentIfNotEmpty(result, equipment, EquipmentIndex.Weapon3);   // 武器4

            return result;
        }

        /// <summary>
        /// 辅助方法：槽位有装备才添加到列表，同时记录槽位
        /// </summary>
        private static void AddEquipmentIfNotEmpty(List<(EquipmentIndex slot, EquipmentElement element)> list, Equipment equipment, EquipmentIndex slot)
        {
            var element = equipment[slot];
            if (element.Item != null)
            {
                list.Add((slot, element));
            }
        }

        /// <summary>
        /// 执行重铸操作
        /// </summary>
        /// <param name="targetItem">要重铸的锻造武器</param>
        /// <param name="craftingHero">执行重铸的工匠</param>
        /// <returns>重铸是否成功</returns>
        public static bool ExecuteRecast(EquipmentElement targetItem, Hero craftingHero)
        {
            // TODO: 实现重铸核心逻辑
            DebugLog.Info($"[SmithMod][Recast] 重铸逻辑执行，目标物品：{targetItem.Item?.Name}，工匠：{craftingHero?.Name}");
            return false;
        }

        /// <summary>
        /// 计算重铸需要消耗的材料
        /// </summary>
        public static int CalculateRecastCost(EquipmentElement targetItem, Hero craftingHero)
        {
            // TODO: 实现材料消耗计算
            return 0;
        }

        /// <summary>
        /// 检查是否可以重铸指定物品
        /// </summary>
        public static bool CanRecast(EquipmentElement targetItem, Hero craftingHero)
        {
            // TODO: 实现重铸条件检查，暂时只允许重铸锻造武器
            return targetItem.Item != null && targetItem.Item.IsCraftedWeapon && craftingHero != null;
        }
    }

    /// <summary>
    /// 装备制作材料模式下，原生每次重算材料栏后，把装备制作的金属/木/炭消耗负数同步到原生底部材料栏。
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "UpdateCurrentMaterialCosts")]
    internal static class CraftingMaterialCostsPatch
    {
        static void Postfix()
        {
            try
            {
                // 模块总闸：装备制作关闭后原生材料栏不需要我们同步
                if (!SmithModuleSwitches.EquipmentCraftEnabled) return;
                RecastVMMixin.Current?.SyncNativeMaterialCosts();
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][装备制作] 原生材料栏消耗同步Postfix异常: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 装备制作模式下覆盖原生主按钮可用性与悬浮提示：未选物品/材料不足/第纳尔不足/体力不足给出准确文案，
    /// 不再误显示原生的“未选择物品”。非装备制作模式不干预。
    /// </summary>
    [HarmonyPatch(typeof(CraftingVM), "RefreshEnableMainAction")]
    internal static class CraftingMainActionPatch
    {
        static void Postfix(CraftingVM __instance)
        {
            try
            {
                // 模块总闸：装备制作关闭时主按钮交给原生逻辑
                if (!SmithModuleSwitches.EquipmentCraftEnabled) return;
                RecastVMMixin mixin = RecastVMMixin.Current;
                if (mixin == null) return;
                bool handled;
                bool enabled;
                string reason;
                mixin.GetEquipmentActionState(out handled, out enabled, out reason);
                if (!handled) return;
                __instance.IsMainActionEnabled = enabled;
                if (__instance.MainActionHint != null)
                {
                    if (enabled || string.IsNullOrEmpty(reason))
                    {
                        __instance.MainActionHint = new BasicTooltipViewModel();
                    }
                    else
                    {
                        string captured = reason;
                        __instance.MainActionHint = new BasicTooltipViewModel(() => captured);
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][装备制作] 主按钮状态Postfix异常: {ex.Message}");
            }
        }
    }
}
