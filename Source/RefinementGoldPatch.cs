using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Refinement;
using TaleWorlds.Core;
using TaleWorlds.Library;
using SmithMod.GUI.Mixins;

namespace SmithMod.Patches
{
    /// <summary>
    /// 金币精炼：视为在铁匠铺“购买”精炼产物——不消耗输入原材料、不扣体力，
    /// 改为扣除第纳尔（精炼产出材料总价值 × 1.5）。产出与精炼经验仍完全走原生 DoRefinement。
    /// </summary>
    internal static class RefinementGoldPatch
    {

        [HarmonyPatch(typeof(CraftingCampaignBehavior), "DoRefinement")]
        internal static class CraftingBehavior_DoRefinement_Gold
        {
            // 精炼前体力、两种输入材料的操作前数量，Postfix 精确还原（金币购买，净变化为0）
            private static int _beforeStamina = -1;
            private static int _beforeInput1 = -1;
            private static int _beforeInput2 = -1;
            // 本次调用的两种输入材料操作前数量是否已记录（记录过就一定还原，与"是否垫付过"无关）
            private static bool _restore = false;

            // 原生 DoRefinement 会无条件按 -InputCount 扣材料且不校验库存，库存不足会把
            // ItemRoster 数量扣成负数直接抛异常（MBUnderFlowException: ItemRosterElement::Amount）。
            // 因此：金币模式与免材料作弊模式下，Prefix 先把不足的输入补到"刚好够扣"，Postfix 再精确还原。
            static void Prefix(Hero hero, Crafting.RefiningFormula refineFormula)
            {
                _beforeStamina = -1;
                _beforeInput1 = -1;
                _beforeInput2 = -1;
                _restore = false;
                if (refineFormula == null) return;
                try
                {
                    bool gold = RefinementVMMixin.IsGoldRefineActive;
                    bool supply = gold || RefinementVMMixin.NeedSupplyBeforeNativeDeduct;
                    if (gold)
                    {
                        ICraftingCampaignBehavior behavior = Campaign.Current?.GetCampaignBehavior<ICraftingCampaignBehavior>();
                        _beforeStamina = behavior != null ? behavior.GetHeroCraftingStamina(hero) : -1;
                    }
                    if (!supply) return;

                    ItemRoster roster = MobileParty.MainParty.ItemRoster;
                    SmithingModel sm = Campaign.Current.Models.SmithingModel;
                    if (refineFormula.Input1Count > 0)
                    {
                        ItemObject inItem = sm.GetCraftingMaterialItem(refineFormula.Input1);
                        if (inItem != null)
                        {
                            _beforeInput1 = roster.GetItemNumber(inItem);
                            _restore = true;
                            int lack = refineFormula.Input1Count - _beforeInput1;
                            if (lack > 0)
                            {
                                roster.AddToCounts(inItem, lack);
                                // 免材料/金币模式下的补料是"垫付"，必须留痕便于排查
                                DebugLog.Warn("[SmithMod][免材料/金币精炼] 材料1库存不足，已垫付 " + lack
                                    + "（原库存 " + _beforeInput1 + "，单次消耗 " + refineFormula.Input1Count + "）");
                            }
                        }
                    }
                    if (refineFormula.Input2Count > 0)
                    {
                        ItemObject inItem2 = sm.GetCraftingMaterialItem(refineFormula.Input2);
                        if (inItem2 != null)
                        {
                            _beforeInput2 = roster.GetItemNumber(inItem2);
                            _restore = true;
                            int lack = refineFormula.Input2Count - _beforeInput2;
                            if (lack > 0)
                            {
                                roster.AddToCounts(inItem2, lack);
                                DebugLog.Warn("[SmithMod][免材料/金币精炼] 材料2库存不足，已垫付 " + lack
                                    + "（原库存 " + _beforeInput2 + "，单次消耗 " + refineFormula.Input2Count + "）");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // 异常时清标记：Postfix 什么都不碰。⚠️ 必须在任何还原动作之前清，避免"改了一部分又抛"的半途状态
                    _beforeStamina = -1; _beforeInput1 = -1; _beforeInput2 = -1;
                    _restore = false;
                    DebugLog.Error("[SmithMod][金币精炼] Prefix兜底异常: " + ex.Message);
                }
            }

            static void Postfix(Hero hero, Crafting.RefiningFormula refineFormula)
            {
                if (refineFormula == null) return;
                try
                {
                    bool gold = RefinementVMMixin.IsGoldRefineActive;
                    SmithingModel sm = Campaign.Current.Models.SmithingModel;
                    ItemRoster roster = MobileParty.MainParty.ItemRoster;

                    // 1. 输入材料还原到操作前数量。
                    //    ⚠️ 必须无条件还原（只要 Prefix 记录过前值）：原生 DoRefinement 是无条件真扣，
                    //    "玩家本来就有料"时同样要还原，否则会变成"数据被扣、界面显示消耗 0"（金币/免材料双扣）。
                    //    只有 Prefix 异常（未记录）时才跳过。
                    if (_restore && refineFormula.Input1Count > 0 && _beforeInput1 >= 0)
                    {
                        ItemObject inItem = sm.GetCraftingMaterialItem(refineFormula.Input1);
                        if (inItem != null) roster.AddToCounts(inItem, _beforeInput1 - roster.GetItemNumber(inItem));
                    }
                    if (_restore && refineFormula.Input2Count > 0 && _beforeInput2 >= 0)
                    {
                        ItemObject inItem2 = sm.GetCraftingMaterialItem(refineFormula.Input2);
                        if (inItem2 != null) roster.AddToCounts(inItem2, _beforeInput2 - roster.GetItemNumber(inItem2));
                    }

                    // 2. 金币模式额外还原体力并扣第纳尔；免材料作弊模式不碰体力（那由作弊开关自己负责）
                    if (gold)
                    {
                        if (_beforeStamina >= 0)
                        {
                            ICraftingCampaignBehavior behavior = Campaign.Current?.GetCampaignBehavior<ICraftingCampaignBehavior>();
                            behavior?.SetHeroCraftingStamina(hero, _beforeStamina);
                        }

                        int cost = RefinementVMMixin.GetGoldRefineCost(refineFormula);
                        Hero.MainHero?.ChangeHeroGold(-cost);

                        // 同步玩家金额显示
                        WeaponDesignValueMixin.RefreshPlayerGold();
                    }
                }
                catch (Exception ex)
                {
                    DebugLog.Error("[SmithMod][金币精炼] 结算异常: " + ex.Message);
                }
                finally
                {
                    _beforeStamina = -1; _beforeInput1 = -1; _beforeInput2 = -1;
                    _restore = false;
                }
            }
        }

        /// <summary>
        /// 金币模式下精炼配方可用态：忽略输入材料库存，改为“玩家金币是否够该配方单次成本”。
        /// 钱不够则该配方不可选、主按钮同步置灰，体验与原生“材料不足”一致。
        /// </summary>
        [HarmonyPatch(typeof(RefinementActionItemVM), "RefreshDynamicProperties")]
        internal static class RefinementAction_RefreshDynamic_Gold
        {
            static void Postfix(RefinementActionItemVM __instance)
            {
                try
                {
                    if (!RefinementVMMixin.IsGoldRefineActive) return;
                    int cost = RefinementVMMixin.GetGoldRefineCost(__instance.RefineFormula);
                    int gold = Hero.MainHero?.Gold ?? 0;
                    __instance.IsEnabled = gold >= cost;
                }
                catch (Exception ex)
                {
                    DebugLog.Error("[SmithMod][金币精炼] 配方可用态异常: " + ex.Message);
                }
            }
        }

        /// <summary>
        /// 金币精炼视为购买，不看输入材料库存：放行原生 HaveMaterialsNeeded，
        /// 否则 RefreshEnableMainAction 会以“材料不足”把主按钮置灰并弹材料提示。
        /// </summary>
        [HarmonyPatch(typeof(CraftingVM), "HaveMaterialsNeeded")]
        internal static class CraftingVM_HaveMaterialsNeeded_Gold
        {
            static void Postfix(ref bool __result)
            {
                try
                {
                    if (RefinementVMMixin.IsGoldRefineActive) __result = true;
                }
                catch (Exception ex)
                {
                    // 兜底：判定异常时保留原生结果，绝不把豁免泄漏到其它模式
                    DebugLog.Error("[SmithMod][金币精炼] HaveMaterialsNeeded 判定异常: " + ex.Message);
                }
            }
        }

        /// <summary>金币精炼视为购买，不看体力：放行原生 HaveEnergy（体力不足也可购买）。</summary>
        [HarmonyPatch(typeof(CraftingVM), "HaveEnergy")]
        internal static class CraftingVM_HaveEnergy_Gold
        {
            static void Postfix(ref bool __result)
            {
                try
                {
                    if (RefinementVMMixin.IsGoldRefineActive) __result = true;
                }
                catch (Exception ex)
                {
                    // 兜底：判定异常时保留原生结果，绝不把豁免泄漏到其它模式
                    DebugLog.Error("[SmithMod][金币精炼] HaveEnergy 判定异常: " + ex.Message);
                }
            }
        }

        /// <summary>
        /// 金币精炼不耗原材料：原生 UpdateCurrentMaterialCosts 算完下一排材料消耗后，
        /// 把 ResourceChangeAmount 清零（等同作弊“不消耗材料”的视觉效果），并用实时库存刷新持有数。
        /// </summary>
        [HarmonyPatch(typeof(CraftingVM), "UpdateCurrentMaterialCosts")]
        internal static class CraftingVM_MaterialCost_Gold
        {
            static void Postfix(CraftingVM __instance)
            {
                try
                {
                    if (!RefinementVMMixin.IsGoldRefineActive || __instance.PlayerCurrentMaterials == null) return;
                    ItemRoster roster = MobileParty.MainParty != null ? MobileParty.MainParty.ItemRoster : null;
                    foreach (var res in __instance.PlayerCurrentMaterials)
                    {
                        // 只清零“投入”（负数消耗）；产出为正数(+N)必须保留显示
                        if (res.ResourceChangeAmount < 0) res.ResourceChangeAmount = 0;
                        if (res.ResourceItem != null && roster != null)
                            res.ResourceAmount = roster.GetItemNumber(res.ResourceItem);
                    }
                    // 切换精炼配方时原生会重算材料，借此同步刷新“购买消耗”（成本随选中配方变化）
                    SmithMod.WeaponDesignValueMixin.RefreshPlayerGold();
                }
                catch (Exception ex)
                {
                    DebugLog.Error("[SmithMod][金币精炼] 材料栏清零异常: " + ex.Message);
                }
            }
        }

        /// <summary>
        /// 金币精炼不给经验：从源头让精炼经验量返回0（DoRefinement 内 AddSkillXp 拿到0即不增加）。
        /// CustomSmithingModel 未重写本方法、继承 DefaultSmithingModel 实现，故 patch 基类即可全覆盖。
        /// </summary>
        [HarmonyPatch(typeof(DefaultSmithingModel), "GetSkillXpForRefining")]
        internal static class Smithing_GetRefineXp_Gold
        {
            static void Postfix(ref int __result)
            {
                try
                {
                    if (RefinementVMMixin.IsGoldRefineActive) __result = 0;
                }
                catch (Exception ex)
                {
                    DebugLog.Error("[SmithMod][金币精炼] 精炼经验判定异常: " + ex.Message);
                }
            }
        }
    }
}
