using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Library;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.Core.ViewModelCollection.Information;
using SmithMod.GUI.Mixins;

namespace SmithMod
{
    /// <summary>重铸目标装备集（默认 Battle）</summary>
    public enum RecastEquipmentSet
    {
        Battle = 0,
        Civilian = 1,
        Stealth = 2,
    }

    /// <summary>唯一 Resolver 解析出的重铸目标：owner + equipment set + 真实可写 Equipment。</summary>
    public struct RecastTarget
    {
        public Hero Owner;
        public RecastEquipmentSet Set;
        public Equipment Equipment;
    }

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
        // 旧版可能没有潜行装备集：只用反射探测/读取，缺失时禁用，不对缺失 API 做编译期硬引用。
        private static readonly PropertyInfo _stealthEquipmentProperty;
        private static readonly PropertyInfo _defaultStealthEquipmentProperty;

        static RecastLogic()
        {
            // 缓存CraftingCampaignBehavior._activeCraftingHero私有字段
            var craftingBehaviorType = typeof(CraftingCampaignBehavior);
            _activeCraftingHeroField = craftingBehaviorType.GetField("_activeCraftingHero", BindingFlags.Instance | BindingFlags.NonPublic);
            try
            {
                PropertyInfo heroStealth = typeof(Hero).GetProperty("StealthEquipment", BindingFlags.Instance | BindingFlags.Public);
                PropertyInfo campaignDefaultStealth = typeof(Campaign).GetProperty("DefaultStealthEquipment", BindingFlags.Instance | BindingFlags.Public);
                if (heroStealth != null && heroStealth.CanRead && heroStealth.GetIndexParameters().Length == 0 && heroStealth.PropertyType == typeof(Equipment))
                    _stealthEquipmentProperty = heroStealth;
                if (campaignDefaultStealth != null && campaignDefaultStealth.CanRead && campaignDefaultStealth.GetIndexParameters().Length == 0 && campaignDefaultStealth.PropertyType == typeof(Equipment))
                    _defaultStealthEquipmentProperty = campaignDefaultStealth;
            }
            catch (Exception ex)
            {
                DebugLog.Warn($"[SmithMod][重铸] 探测潜行装备集API失败，按旧版安全禁用：{ex.Message}");
            }
            DebugLog.Info($"[SmithMod][Recast] 重铸逻辑反射缓存: _activeCraftingHero={_activeCraftingHeroField != null}, Stealth={IsEquipmentSetSupported(RecastEquipmentSet.Stealth)}");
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

        /// <summary>装备集在当前游戏版本是否可安全读写；旧版缺少 Stealth API 时潜行集禁用。</summary>
        public static bool IsEquipmentSetSupported(RecastEquipmentSet set)
        {
            switch (set)
            {
                case RecastEquipmentSet.Battle:
                case RecastEquipmentSet.Civilian:
                    return true;
                case RecastEquipmentSet.Stealth:
                    return _stealthEquipmentProperty != null && _defaultStealthEquipmentProperty != null;
                default:
                    return false;
            }
        }

        /// <summary>玩家主队现有英雄候选（含主角/同伴）：按当前装备集经唯一 Resolver 过滤。</summary>
        public static List<Hero> GetRecastTargetCandidates(RecastEquipmentSet set)
        {
            var result = new List<Hero>();
            try
            {
                AddRecastTargetCandidate(result, Hero.MainHero, set);
                MobileParty mainParty = MobileParty.MainParty;
                if (mainParty != null && mainParty.MemberRoster != null)
                {
                    var troops = mainParty.MemberRoster.GetTroopRoster();
                    for (int i = 0; i < troops.Count; i++)
                    {
                        CharacterObject ch = troops[i].Character;
                        Hero h = (ch != null && ch.IsHero) ? ch.HeroObject : null;
                        AddRecastTargetCandidate(result, h, set);
                    }
                }
            }
            catch (Exception ex) { DebugLog.Error($"[SmithMod][重铸] 枚举目标英雄异常: {ex.Message}"); }
            return result;
        }

        private static void AddRecastTargetCandidate(List<Hero> list, Hero hero, RecastEquipmentSet set)
        {
            if (list == null || hero == null) return;
            for (int i = 0; i < list.Count; i++) if (ReferenceEquals(list[i], hero)) return;
            RecastTarget target;
            if (TryResolveRecastTarget(hero, set, out target)) list.Add(hero);
        }

        /// <summary>
        /// 唯一 Resolver：同时决定并校验 owner + 装备集 + 真实可写 Equipment。
        /// 范围：玩家主队现有、存活英雄（含主角/同伴）；拒绝 dead/null 或 Hero.*Equipment 回退到 Campaign 共享装备的对象。
        /// </summary>
        public static bool TryResolveRecastTarget(Hero requestedOwner, RecastEquipmentSet set, out RecastTarget target)
        {
            target = default(RecastTarget);
            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null) return false;
                if (requestedOwner == null || !requestedOwner.IsAlive) return false;
                if (!IsEquipmentSetSupported(set)) return false;
                if (!IsEligibleMainPartyHero(requestedOwner)) return false;

                Equipment equipment;
                switch (set)
                {
                    case RecastEquipmentSet.Civilian:
                        equipment = requestedOwner.CivilianEquipment;
                        break;
                    case RecastEquipmentSet.Stealth:
                        // 旧版没有该属性时已由 IsEquipmentSetSupported 拦截；此处只用反射读取。
                        if (_stealthEquipmentProperty == null) return false;
                        equipment = _stealthEquipmentProperty.GetValue(requestedOwner, null) as Equipment;
                        break;
                    case RecastEquipmentSet.Battle:
                        equipment = requestedOwner.BattleEquipment;
                        break;
                    default:
                        return false;
                }
                if (equipment == null) return false;
                // Hero 属性在 backing 装备为 null 时会回退到 Campaign 共享装备；不能把共享对象当目标写入。
                if (ReferenceEquals(equipment, campaign.DeadBattleEquipment)
                    || ReferenceEquals(equipment, campaign.DeadCivilianEquipment))
                    return false;
                if (set == RecastEquipmentSet.Stealth)
                {
                    if (_defaultStealthEquipmentProperty == null) return false;
                    Equipment sharedStealth = _defaultStealthEquipmentProperty.GetValue(campaign, null) as Equipment;
                    if (sharedStealth != null && ReferenceEquals(equipment, sharedStealth)) return false;
                }
                target.Owner = requestedOwner;
                target.Set = set;
                target.Equipment = equipment;
                return true;
            }
            catch
            {
                target = default(RecastTarget);
                return false;
            }
        }

        private static bool IsEligibleMainPartyHero(Hero hero)
        {
            if (hero == null || !hero.IsAlive) return false;
            MobileParty mainParty = MobileParty.MainParty;
            if (mainParty == null) return false;
            if (!ReferenceEquals(hero.PartyBelongedTo, mainParty)) return false;
            if (ReferenceEquals(hero, Hero.MainHero)) return true;
            CharacterObject character = hero.CharacterObject;
            TroopRoster roster = mainParty.MemberRoster;
            if (character == null || roster == null) return false;
            var troops = roster.GetTroopRoster();
            for (int i = 0; i < troops.Count; i++)
            {
                TroopRosterElement entry = troops[i];
                if (ReferenceEquals(entry.Character, character) && entry.Number > 0) return true;
            }
            return false;
        }

        /// <summary>按已解析目标的 Equipment 读取装备列表；不直接读 Hero.*Equipment 属性。</summary>
        public static List<(EquipmentIndex slot, EquipmentElement element)> GetOrderedEquipment(Equipment equipment)
        {
            var result = new List<(EquipmentIndex, EquipmentElement)>();
            if (equipment == null) return result;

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

        /// <summary>兼容旧调用：仅经 Resolver 解析 Battle 集，不直接暴露 Hero.BattleEquipment。</summary>
        public static List<(EquipmentIndex slot, EquipmentElement element)> GetOrderedEquipment(Hero hero)
        {
            RecastTarget target;
            if (!TryResolveRecastTarget(hero, RecastEquipmentSet.Battle, out target)) return new List<(EquipmentIndex, EquipmentElement)>();
            return GetOrderedEquipment(target.Equipment);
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
