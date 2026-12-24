using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Smelting;
using TaleWorlds.Library;
using SmithMod.GUI.Mixins;
using SmithMod.Utils;

namespace SmithMod.Patches
{
    /// <summary>
    /// 拦截原生熔炼入口方法，替换为弹出批量熔炼数量面板
    /// 目标方法：SmeltingVM.TrySmeltingSelectedItems(Hero)
    /// </summary>
    [HarmonyPatch(typeof(SmeltingVM), "TrySmeltingSelectedItems")]
    internal static class SmeltingVM_TrySmelting_Patch
    {
        static bool Prefix(SmeltingVM __instance, Hero currentCraftingHero)
        {
            try
            {
                // 优先用Current静态属性（与锻造一致），fallback用字典查找
                SmeltingVMMixin mixin = SmeltingVMMixin.Current ?? SmeltingVMMixin.GetInstance(__instance);

                // 批量熔炼执行中：放行原生方法，避免递归拦截
                if (mixin != null && mixin._isBulkSmelting)
                {
                    return true;
                }

                // 快捷键检测：Shift=指定次数，Ctrl=最大数量
                if (mixin != null && SmithModSettings.Instance.EnableBatchShortcut)
                {
                    mixin.RefreshMaxSmeltQuantityPublic(currentCraftingHero);
                    int maxCount = mixin.GetMaxBulkSmeltQuantity();
                    int shortcutCount = BatchShortcutHelper.GetShortcutExecuteCount(maxCount);

                    if (shortcutCount > 0)
                    {
                        DebugLog.Info($"[SmithMod][快捷键熔炼] 检测到快捷键，执行数量: {shortcutCount}/{maxCount}");
                        mixin.ExecuteShortcutBulkSmelt(shortcutCount, currentCraftingHero);
                        return false;
                    }
                }

                // 数量面板开关检测
                if (!SmithModSettings.Instance.EnableBatchSmelting)
                {
                    return true;
                }

                // 用户正常点击：弹出数量面板，阻断原生单次熔炼
                if (mixin != null)
                {
                    mixin.ExecuteShowSmeltQuantityPanel(currentCraftingHero);
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][批量熔炼] Prefix异常，放行原生逻辑: {ex.Message}\n{ex.StackTrace}");
                return true;
            }
        }
    }
}
