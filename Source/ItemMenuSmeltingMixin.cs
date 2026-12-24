using System;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.ViewModelCollection.Inventory;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Library;

namespace SmithMod.Patches
{
    /// <summary>
    /// 装备/商店物品 Tooltip：可熔炼的锻造武器追加一行「熔炼产物: …」。
    ///
    /// 同文化行：作为**原生属性行**追加进 TargetItemProperties（只悬停物面板；对比面板不加）。
    ///
    /// ⚠️ 为什么不插 prefab：TargetItemTooltip 是绝对定位 Widget，扩展节点会落在 (0,0)
    ///   压住物品名并与文化行重叠（实测）。属性列表是 Original 流式布局，
    ///   追加属性行天然排在属性列表末尾。
    /// </summary>
    [HarmonyPatch(typeof(ItemMenuVM), "RefreshItemTooltips")]
    internal static class SmeltingYieldPostfix
    {
        private static readonly Color SmeltingColor = Color.FromUint(0xFFFFB74D);

        private static void Postfix(ItemMenuVM __instance, ItemVM item)
        {
            try
            {
                if (__instance == null || item == null)
                    return;
                if (!SmithModSettings.Instance.EnableSmeltingYieldTooltip)
                    return;

                string yield = BuildYieldText(item);
                if (string.IsNullOrEmpty(yield))
                    return;

                __instance.TargetItemProperties.Add(
                    new ItemMenuTooltipPropertyVM(ModText.Tip_SmeltingYield, yield, 0, SmeltingColor));
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][Tooltip熔炼产物] 追加熔炼产物行异常: {ex.Message}");
            }
        }

        /// <summary>可熔炼武器（玩家锻造、单手/双手/长杆/投掷）→ 「材料 xN …」；否则 null。</summary>
        private static string BuildYieldText(ItemVM itemVm)
        {
            if (itemVm == null)
                return null;

            // ItemVM 有 public ItemRosterElement 字段
            ItemRosterElement roster = itemVm.ItemRosterElement;
            if (roster.IsEmpty)
                return null;

            ItemObject item = roster.EquipmentElement.Item;
            if (item == null || !item.IsCraftedWeapon)
                return null;

            // 可熔炼武器：单手、双手、长杆、投掷
            if (item.ItemType != ItemObject.ItemTypeEnum.OneHandedWeapon &&
                item.ItemType != ItemObject.ItemTypeEnum.TwoHandedWeapon &&
                item.ItemType != ItemObject.ItemTypeEnum.Polearm &&
                item.ItemType != ItemObject.ItemTypeEnum.Thrown)
                return null;

            if (Campaign.Current == null)
                return null;

            SmithingModel smithingModel = Campaign.Current.Models.SmithingModel;
            int[] output = smithingModel.GetSmeltingOutputForItem(item);
            if (output == null)
                return null;

            StringBuilder sb = new StringBuilder();
            bool hasOutput = false;
            for (int i = 0; i < output.Length; i++)
            {
                if (output[i] <= 0)
                    continue;
                ItemObject materialItem = smithingModel.GetCraftingMaterialItem((CraftingMaterials)i);
                if (materialItem == null)
                    continue;
                if (hasOutput)
                    sb.Append("    ");
                sb.Append(materialItem.Name.ToString());
                sb.Append(" x");
                sb.Append(output[i]);
                hasOutput = true;
            }

            return hasOutput ? sb.ToString() : null;
        }
    }
}
