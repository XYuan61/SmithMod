using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 装备制作「底部材料栏」诊断探针（仅写运行日志，零行为改变）。
    ///
    /// 背景：玩家反馈四样新增材料（毛皮 fur / 皮革 leather / 亚麻布 linen / 天鹅绒 velvet）
    /// 的持有数**有概率显示 0**，而不是背包里的真实数量。
    ///
    /// 本探针在每次材料栏刷新时，把链路每一环的实际取值打出来，用于区分下面几种根因：
    ///   ① 材料物品本身没查到（GetTradeGood 返回 null）
    ///   ② 物品查到了但 roster.GetItemNumber 返回 0（物品身份不匹配 / roster 不对）
    ///   ③ 库存数值正确，但界面显示 0（绑定或刷新时机问题）
    ///   ④ 探针根本没触发（材料栏从未重刷，显示的是上一次的旧数字）
    ///
    /// 门控：开发者选项 →「调试日志总开关」+「界面交互交互诊断输出」（DebugLog.UiTraceEnabled）；默认零开销。
    /// </summary>
    internal static class MaterialBarProbe
    {
        /// <summary>连续相同输出的抑制计数（避免同一状态刷屏）。</summary>
        private static string _lastSignature;

        /// <summary>
        /// 记录一次材料栏刷新。
        /// </summary>
        /// <param name="entry">触发来源描述（如"选中装备"/"切换模式"/"锻造完成"/"进入装备制作模式"）</param>
        /// <param name="selectedItem">当前选中的装备（可为 null）</param>
        /// <param name="isGoldMode">是否第纳尔定制模式</param>
        public static void LogRefresh(string entry, ItemObject selectedItem, bool isGoldMode)
        {
            try
            {
                if (!DebugLog.UiTraceEnabled) return;

                ItemRoster roster = null;
                try { roster = MobileParty.MainParty?.ItemRoster; } catch { }
                int totalItems = roster != null ? roster.Count : -1;

                var sb = new StringBuilder();
                sb.Append("[SmithMod][材料栏] 刷新(").Append(entry).Append(")")
                  .Append(" | 选中=").Append(selectedItem != null ? selectedItem.StringId : "(无)")
                  .Append(" | 模式=").Append(isGoldMode ? "金币定制" : "材料锻造")
                  .Append(" | roster物品条目=").Append(totalItems);

                // 四样新增材料逐项核对
                foreach (ItemObject mat in EquipmentMaterialCalculator.GetAddedCraftMaterials())
                {
                    if (mat == null) continue;
                    int stock = 0;
                    try { stock = roster != null ? roster.GetItemNumber(mat) : -1; } catch { stock = -2; }
                    sb.Append("\n     ").Append(mat.StringId).Append(": 库存=").Append(stock);
                }

                // 逐一列出"没查到"的材料（若某样为 null，GetAddedCraftMaterials 会剔除它，故单独再查一次）
                try
                {
                    sb.Append("\n     对象查询: fur=").Append(FindOrNull("fur") != null ? "OK" : "null")
                      .Append(", leather=").Append(FindOrNull("leather") != null ? "OK" : "null")
                      .Append(", linen=").Append(FindOrNull("linen") != null ? "OK" : "null")
                      .Append(", velvet=").Append(FindOrNull("velvet") != null ? "OK" : "null");
                }
                catch { }

                string text = sb.ToString();

                // 抑制连续相同输出（同一状态只打一条，避免每帧刷屏）
                if (text == _lastSignature) return;
                _lastSignature = text;

                DebugLog.Info(text);
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][材料栏] 探针输出异常: " + ex.Message);
            }
        }

        /// <summary>直接向对象管理器查一次（不经过缓存），用于确认"到底是缓存问题还是根本没注册"。</summary>
        private static ItemObject FindOrNull(string id)
        {
            try { return MBObjectManager.Instance?.GetObject<ItemObject>(id); }
            catch { return null; }
        }
    }
}
