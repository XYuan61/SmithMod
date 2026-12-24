using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.Inventory;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace SmithMod.Patches
{
    /// <summary>
    /// 装备/商店物品 Tooltip：悬停物面板与对比面板各加一行「文化: X」。
    ///
    /// ⚠️ 为什么不用 prefab 扩展（实测教训）：
    ///   InventoryTooltip.xml 的 TargetItemTooltip / ComparedItemTooltip 是**绝对定位** Widget
    ///   （子节点靠 MarginTop 定位，不是 StackLayout）。扩展节点没有 MarginTop ⇒ 落在 (0,0)
    ///   压住物品名，且两行互相重叠。
    ///   ⇒ 改为在 ItemMenuVM.RefreshItemTooltips 之后，把文化行作为**原生属性行**追加进
    ///     TargetItemProperties / ComparedItemProperties（MBBindingList<ItemMenuTooltipPropertyVM>）；
    ///     属性列表本身是 VerticalTopToBottom 流式，位置天然正确；两个列表各自独立 ⇒ 两面板各显各的。
    /// </summary>
    [HarmonyPatch(typeof(ItemMenuVM), "RefreshItemTooltips")]
    internal static class ItemMenuCulturePostfix
    {
        // 与原「文化 / 熔炼产物」行一致的橙色
        private static readonly Color CultureColor = Color.FromUint(0xFFFFB74D);

        private static void Postfix(ItemMenuVM __instance, ItemVM item, ItemVM comparedItem)
        {
            try
            {
                if (__instance == null || item == null)
                    return;
                if (!SmithModSettings.Instance.ShowItemCultureTooltip)
                    return;

                AddCultureLine(__instance.TargetItemProperties, item);
                if (__instance.IsComparing && comparedItem != null)
                    AddCultureLine(__instance.ComparedItemProperties, comparedItem);
            }
            catch (Exception ex)
            {
                DebugLog.Warn("[SmithMod][文化显示] 追加物品文化行时出错（已放行原生 tooltip）：" + ex.Message);
            }
        }

        private static void AddCultureLine(MBBindingList<ItemMenuTooltipPropertyVM> list, ItemVM itemVm)
        {
            if (list == null || itemVm == null)
                return;
            ItemObject item = itemVm.ItemRosterElement.EquipmentElement.Item;
            if (item == null)
                return;
            list.Add(new ItemMenuTooltipPropertyVM(ModText.Tip_ItemCulture, NameOf(item.Culture), 0, CultureColor));
        }

        private static string NameOf(BasicCultureObject culture)
        {
            string name = (culture != null && culture.Name != null) ? culture.Name.ToString() : string.Empty;
            return string.IsNullOrEmpty(name) ? ModText.Culture_None : name;
        }
    }

    /// <summary>
    /// 配件悬浮介绍追加一行**配件所属文化**（CraftingPiece.Culture）。
    /// 照 HybridForgeMod 的「原本用于」经验：原生 RefreshCraftingPartTooltip 填完后 Postfix 追一行。
    /// </summary>
    [HarmonyPatch(typeof(TooltipRefresherCollection), "RefreshCraftingPartTooltip")]
    internal static class PartCulturePatch
    {
        private static void Postfix(PropertyBasedTooltipVM propertyBasedTooltipVM, object[] args)
        {
            try
            {
                if (propertyBasedTooltipVM == null || args == null || args.Length == 0)
                    return;

                WeaponDesignElement element = args[0] as WeaponDesignElement;
                if (element == null)
                    return;

                CraftingPiece piece = element.CraftingPiece;
                if (piece == null)
                    return;

                if (!SmithModSettings.Instance.ShowPartCultureTooltip)
                    return;

                BasicCultureObject culture = piece.Culture;
                // 无 culture 的配件也显示「无文化」——原生多数匕首/投掷配件没有 culture 字段
                string name = (culture != null && culture.Name != null) ? culture.Name.ToString() : string.Empty;
                if (string.IsNullOrEmpty(name))
                    name = ModText.Culture_None;

                propertyBasedTooltipVM.AddProperty(ModText.Tip_PartCulture, name);
            }
            catch (Exception ex)
            {
                DebugLog.Warn("[SmithMod][文化显示] 追加配件文化行时出错（已放行原生 tooltip）：" + ex.Message);
            }
        }
    }
}
