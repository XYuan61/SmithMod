using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Refinement;
using TaleWorlds.Library;
using SmithMod.GUI.Mixins;
using SmithMod.Utils;

namespace SmithMod.Patches
{
    /// <summary>
    /// 拦截原生精炼入口方法，替换为弹出批量精炼数量面板
    /// 目标方法：RefinementVM.ExecuteSelectedRefinement(Hero)
    /// </summary>
    [HarmonyPatch(typeof(RefinementVM), "ExecuteSelectedRefinement")]
    internal static class RefinementVM_ExecuteSelectedRefinement_Patch
    {
        static bool Prefix(RefinementVM __instance, Hero currentCraftingHero)
        {
            try
            {
                // 优先用Current静态属性（与锻造一致），fallback用字典查找
                RefinementVMMixin mixin = RefinementVMMixin.Current ?? RefinementVMMixin.GetInstance(__instance);

                // 批量精炼执行中：放行原生方法，避免递归拦截
                if (mixin != null && mixin._isBulkRefining)
                {
                    return true;
                }

                // 快捷键检测：Shift=指定次数，Ctrl=最大数量
                if (mixin != null && SmithModSettings.Instance.EnableBatchShortcut)
                {
                    mixin.RefreshMaxRefineQuantityPublic(currentCraftingHero);
                    int maxCount = mixin.GetMaxBulkRefineQuantity();
                    int shortcutCount = BatchShortcutHelper.GetShortcutExecuteCount(maxCount);

                    if (shortcutCount > 0)
                    {
                        DebugLog.Info($"[SmithMod][快捷键精炼] 检测到快捷键，执行数量: {shortcutCount}/{maxCount}");
                        mixin.ExecuteShortcutBulkRefine(shortcutCount, currentCraftingHero);
                        return false;
                    }
                }

                // 数量面板开关检测
                if (!SmithModSettings.Instance.EnableBatchRefining)
                {
                    return true;
                }

                // 用户正常点击：弹出数量面板，阻断原生单次精炼
                if (mixin != null)
                {
                    mixin.ExecuteShowRefineQuantityPanel(currentCraftingHero);
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][批量精炼] Prefix异常，放行原生逻辑: {ex.Message}\n{ex.StackTrace}");
                return true;
            }
        }
    }
}
