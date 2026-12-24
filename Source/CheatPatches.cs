using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace SmithMod.Patches
{
    /// <summary>
    /// 作弊功能相关的 Harmony 补丁
    /// </summary>
    internal static class CheatPatches
    {
        /// <summary>
        /// 对 CraftingVM.HaveEnergy() 打 Prefix 补丁
        /// 开启"不消耗体力"作弊时，直接返回 true，跳过原生体力检查
        /// 修复：开启不消耗体力后，体力不足时主按钮仍为灰色的问题
        /// </summary>
        [HarmonyPatch(typeof(CraftingVM), "HaveEnergy")]
        internal static class CraftingVM_HaveEnergy_Patch
        {
            static bool Prefix(ref bool __result)
            {
                if (SmithModSettings.Instance.CheatNoStaminaCost)
                {
                    __result = true;
                    return false; // 跳过原生方法
                }
                return true; // 放行原生方法
            }
        }

        /// <summary>
        /// 对 CraftingVM.HaveMaterialsNeeded() 打 Postfix 补丁
        /// 开启“不消耗材料”作弊时直接视为材料充足：原生判定为“任一材料 变化量+持有量&lt;0 即置灰”，
        /// 熔炼木炭只在行为层还原、材料栏变化量仍为 -1，不补这一处会在木炭不足时把熔炼主按钮置灰。
        /// </summary>
        [HarmonyPatch(typeof(CraftingVM), "HaveMaterialsNeeded")]
        internal static class CraftingVM_HaveMaterialsNeeded_Cheat
        {
            static void Postfix(ref bool __result)
            {
                if (NoMaterialCheat()) __result = true;
            }
        }

        /// <summary>
        /// 对 CraftingVM.UpdateCurrentMaterialCosts() 打 Postfix 补丁
        /// 原生该方法在 UpdateAll/切模式/选物品等大量时机被反复调用，其末尾会用"当前武器设计"的锻造
        /// 消耗覆盖9个原生材料栏的 ResourceChangeAmount；装备制作模式没有武器设计，会把我们写入的装备
        /// 材料消耗冲成0，表现为下一排原生材料不跟随选中装备刷新。
        /// 这里在原生每次重算"之后"，若处于装备制作模式，用装备材料消耗再同步一次作为兜底，
        /// 保证无论原生何时刷新，最终显示的始终是装备制作的材料消耗。
        /// </summary>
        [HarmonyPatch(typeof(CraftingVM), "UpdateCurrentMaterialCosts")]
        internal static class CraftingVM_UpdateCurrentMaterialCosts_Patch
        {
            static void Postfix()
            {
                try
                {
                    var mixin = SmithMod.GUI.Mixins.RecastVMMixin.Current;
                    if (mixin != null && mixin.IsInEquipmentCraftMode)
                    {
                        mixin.SyncNativeMaterialCosts();
                    }
                }
                catch (Exception ex)
                {
                    DebugLog.Error("[SmithMod][装备制作] 原生材料栏刷新兜底异常: " + ex.Message);
                }
            }
        }

        // ================== 不消耗体力：行为层兜底还原 ==================
        // 说明：CustomSmithingModel 重写 GetEnergyCostXxx 返回0依赖"模型被成功替换"，
        // 一旦替换未命中或被其它锻造Mod换回原生模型，仍会照扣体力。
        // 这里直接在行为类三个结算方法上做 Prefix 记前值 / Postfix 还原，不依赖模型注入，最稳。

        private static bool _modelTypeLogged = false;

        private static bool NoStaminaCheat()
        {
            try { return SmithModSettings.Instance.CheatNoStaminaCost; }
            catch { return false; }
        }

        private static int GetStamina(Hero hero)
        {
            try
            {
                var b = Campaign.Current?.GetCampaignBehavior<ICraftingCampaignBehavior>();
                return b != null ? b.GetHeroCraftingStamina(hero) : 0;
            }
            catch { return 0; }
        }

        private static void RestoreStamina(Hero hero, int before)
        {
            try
            {
                var b = Campaign.Current?.GetCampaignBehavior<ICraftingCampaignBehavior>();
                b?.SetHeroCraftingStamina(hero, before);
                if (!_modelTypeLogged)
                {
                    _modelTypeLogged = true;
                    DebugLog.Info("[SmithMod][Cheat] 运行时SmithingModel类型: "
                        + (Campaign.Current?.Models?.SmithingModel?.GetType().Name ?? "null")
                        + "，免体力走行为层还原");
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][Cheat] 还原体力异常: " + ex.Message);
            }
        }

        // ================== 不消耗材料：熔炼木炭行为层还原 ==================
        // 原生熔炼经 AddSmeltingReductions 让木炭产出为 -1，DoSmelting 据此每件扣 1 木炭；
        // 免材料时模型层未重写熔炼产出，这里和免体力同构：Prefix 记前值、Postfix 精确还原，
        // 只回补木炭净减少，金属等返还不受影响，且不依赖 SmithingModel 是否被成功替换。
        private static bool NoMaterialCheat()
        {
            try { return SmithModSettings.Instance.CheatNoMaterialCost; }
            catch { return false; }
        }

        private static ItemObject GetCharcoalItem()
        {
            try { return Campaign.Current?.Models?.SmithingModel?.GetCraftingMaterialItem(CraftingMaterials.Charcoal); }
            catch { return null; }
        }

        private static int GetCharcoalNum()
        {
            try
            {
                ItemObject charcoal = GetCharcoalItem();
                var roster = MobileParty.MainParty?.ItemRoster;
                if (charcoal == null || roster == null) return 0;
                return roster.GetItemNumber(charcoal);
            }
            catch { return 0; }
        }

        private static void RestoreCharcoal(int before)
        {
            try
            {
                ItemObject charcoal = GetCharcoalItem();
                var roster = MobileParty.MainParty?.ItemRoster;
                if (charcoal == null || roster == null) return;
                int delta = before - roster.GetItemNumber(charcoal);
                if (delta != 0) roster.AddToCounts(charcoal, delta);
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][Cheat] 熔炼还原木炭异常: " + ex.Message);
            }
        }

        /// <summary>精炼结算：免体力时还原操作前体力</summary>
        [HarmonyPatch(typeof(CraftingCampaignBehavior), "DoRefinement")]
        internal static class CraftingBehavior_DoRefinement_NoStamina
        {
            private static int _before;
            static void Prefix(Hero hero) { if (NoStaminaCheat()) _before = GetStamina(hero); }
            static void Postfix(Hero hero) { if (NoStaminaCheat()) RestoreStamina(hero, _before); }
        }

        /// <summary>熔炼结算：免体力时还原操作前体力</summary>
        [HarmonyPatch(typeof(CraftingCampaignBehavior), "DoSmelting")]
        internal static class CraftingBehavior_DoSmelting_NoStamina
        {
            private static int _before;
            private static int _beforeCharcoal;
            static void Prefix(Hero currentCraftingHero)
            {
                if (NoStaminaCheat()) _before = GetStamina(currentCraftingHero);
                if (NoMaterialCheat())
                {
                    _beforeCharcoal = GetCharcoalNum();
                    // ⚠️ 木炭为 0 时先垫付 1：原生 DoSmelting 会无条件 AddToCounts(charcoal, -1)，
                    // 库存 0 时找不到元素 → ItemRoster.cs:205 的 Debug.FailedAssert 噪声（不抛异常，
                    // 但正式版若把断言升级成崩溃框就是事故）。垫付后 Postfix 的差额还原会把它抹平（净变化 0）。
                    if (_beforeCharcoal < 1)
                    {
                        try
                        {
                            ItemObject charcoal = GetCharcoalItem();
                            var roster = MobileParty.MainParty?.ItemRoster;
                            if (charcoal != null && roster != null)
                            {
                                roster.AddToCounts(charcoal, 1);
                                DebugLog.Warn("[SmithMod][作弊] 免材料熔炼：木炭库存为 0，已垫付 1（结算后归还）");
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugLog.Error("[SmithMod][作弊] 免材料熔炼垫付木炭异常: " + ex.Message);
                        }
                    }
                }
            }
            static void Postfix(Hero currentCraftingHero)
            {
                if (NoStaminaCheat()) RestoreStamina(currentCraftingHero, _before);
                if (NoMaterialCheat()) RestoreCharcoal(_beforeCharcoal);
            }
        }

        /// <summary>锻造结算（私有方法，英雄参数名为 crafterHero）：免体力时还原操作前体力</summary>
        [HarmonyPatch(typeof(CraftingCampaignBehavior), "CreateCraftedWeaponInternal")]
        internal static class CraftingBehavior_CreateCraftedWeaponInternal_NoStamina
        {
            private static int _before;
            static void Prefix(Hero crafterHero) { if (NoStaminaCheat()) _before = GetStamina(crafterHero); }
            static void Postfix(Hero crafterHero) { if (NoStaminaCheat()) RestoreStamina(crafterHero, _before); }
        }

        /// <summary>
        /// 锻造扣料（私有静态方法 SpendMaterials）：免材料作弊的行为层兜底。
        /// ⚠️ 为什么必须有这一层：免材料作弊原来只在**模型层**生效——`CustomSmithingModel.GetSmithingCostsForWeaponDesign`
        /// 把成本数组 Array.Clear 归零；而预检 `HaveMaterialsNeeded` 又被 Postfix 无条件强制 true。
        /// 一旦 `GameModels.SmithingModel` 不是 `CustomSmithingModel`（注入失败，或被其它锻造 Mod 在其后覆盖 —— 本项目注释承认该场景存在），
        /// 就会变成"预检说够、原生照扣"：材料不足时 `AddToCounts(材料, -N)` 扣成负数 ⇒
        /// MBUnderFlowException("ItemRosterElement::Amount")。
        /// `SpendMaterials` 是 private static 且**只被锻造链** `CreateCraftedWeaponInternal` 调用（反编译 :888），
        /// 精炼/熔炼走不到它，故此处跳过只影响锻造，无误伤。
        /// </summary>
        [HarmonyPatch(typeof(CraftingCampaignBehavior), "SpendMaterials")]
        internal static class CraftingBehavior_SpendMaterials_NoMaterial
        {
            static bool Prefix()
            {
                try
                {
                    if (NoMaterialCheat()) return false; // 免材料：跳过原生扣料
                }
                catch (Exception ex)
                {
                    // 判定异常：宁可少扣（免材料语义），也绝不扣成负数
                    DebugLog.Error("[SmithMod][作弊] 免材料判定异常，按不扣料处理: " + ex.Message);
                    return false;
                }
                return true; // 未开作弊：正常执行原生扣料
            }
        }
    }
}
