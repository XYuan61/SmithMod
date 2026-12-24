using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace SmithMod
{
    /// <summary>
    /// **装备制作（材料制作）那条线的词缀桥**：反射调用附属 mod 的复合钩子
    /// `SmithModAffix.Api.AffixCraftHook.TryApplyToEquipmentCraft`。
    ///
    /// ⚠️⚠️ 为什么装备制作必须用"复合钩子"而不是逐个细粒度调用：
    ///    那一整串（掷词缀 → 造独立实例 → 绑定 → 写特化前缀 → 取评分档位）依赖的入口
    ///    （`AffixEngine.Generate` 4 参重载 / `HasPending` / `BindPendingTo` /
    ///      `AffixIndependentItemFactory.TryCreateIndependentItem` / `AbandonPending` /
    ///      `NameHasAffixPrefix` / `AffixStore.Get` / `AffixRoller.GetScoreGrade` /
    ///      `AffixBaseStats.Capture`）**全部是附属 mod 里的 internal 成员**，本工程一个都够不着；
    ///    其中 `AffixBaseStats` 更是"本工程根本造不出来的参数"。
    ///    ⇒ 所以整串包成一次调用，返回值只含公开类型。
    ///
    /// ⭐ 不可用时的降级：附属 mod 不在位 ⇒ `TryApply` 返回 `null` 或 `Handled=false`
    ///    ⇒ 调用方按"本件不产出词缀"处理，装备照常给（SmithMod 本体功能不受影响）。
    /// </summary>
    internal static class AffixCraftBridge
    {
        /// <summary>约定类型的全名（**双方契约**）</summary>
        private const string HookTypeName = "SmithModAffix.Api.AffixCraftHook";

        private static bool _resolved;
        private static bool _loggedMissing;
        private static MethodInfo _mTryApply;

        /// <summary>装备制作词缀流程的结果（本工程侧的镜像，字段与附属 mod 的 `Result` 一一对应）</summary>
        internal sealed class CraftOutcome
        {
            public bool Handled;
            public ItemObject FinalItem;
            public ItemModifier Modifier;
            public int Score;
            public string GradeText = "";
            /// <summary>丙案：独立实例创建失败 ⇒ 装备照给、放弃本件词缀（调用方给玩家红字提示）</summary>
            public bool IndependentFailed;
        }

        private static void Resolve()
        {
            if (_resolved) return;
            try
            {
                // ⚠️ 遍历所有程序集找类型（附属 mod 的实现 dll 名带版本号，不能硬编码程序集名）
                Type t = AccessTools.TypeByName(HookTypeName);
                if (t == null)
                {
                    if (!_loggedMissing)
                    {
                        _loggedMissing = true;
                        DebugLog.Warn($"[SmithMod][词缀桥] 未找到 {HookTypeName}"
                            + " ⇒ 装备制作不产出词缀（SmithMod 本体功能不受影响）");
                    }
                    return;
                }
                _mTryApply = t.GetMethod("TryApplyToEquipmentCraft", BindingFlags.Static | BindingFlags.Public);
                if (_mTryApply == null)
                {
                    if (!_loggedMissing)
                    {
                        _loggedMissing = true;
                        DebugLog.Warn($"[SmithMod][词缀桥] {HookTypeName} 缺少 TryApplyToEquipmentCraft"
                            + " ⇒ 装备制作不产出词缀（多半是版本不匹配）");
                    }
                    return;
                }
                _resolved = true;
                DebugLog.Info("[SmithMod][词缀桥] 装备制作词缀桥已就绪");
            }
            catch (Exception ex)
            {
                if (!_loggedMissing)
                {
                    _loggedMissing = true;
                    DebugLog.Error("[SmithMod][词缀桥] 解析装备制作钩子异常", ex);
                }
            }
        }

        /// <summary>
        /// 对一件装备制作的产出应用词缀。**任何情况下都不抛异常**：
        /// 附属 mod 不在位 / 调用失败 ⇒ 返回 `null`，调用方按"本件无词缀"继续。
        /// </summary>
        public static CraftOutcome TryApply(ItemObject templateItem, Hero hero)
        {
            Resolve();
            if (_mTryApply == null || templateItem == null) return null;

            try
            {
                object raw = _mTryApply.Invoke(null, new object[] { templateItem, hero });
                if (raw == null) return null;

                // ⚠️ 用反射读结果对象的字段（两边类型不同程序集，不能强转）
                Type rt = raw.GetType();
                var outcome = new CraftOutcome
                {
                    Handled = ReadBool(raw, rt, "Handled"),
                    FinalItem = ReadField(raw, rt, "FinalItem") as ItemObject,
                    Modifier = ReadField(raw, rt, "Modifier") as ItemModifier,
                    Score = ReadInt(raw, rt, "Score"),
                    GradeText = ReadString(raw, rt, "ScoreGradeText"),
                    IndependentFailed = ReadBool(raw, rt, "IndependentFailed")
                };
                return outcome;
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][词缀桥] 装备制作应用词缀失败（本件按无词缀处理）", ex);
                return null;
            }
        }

        private static object ReadField(object o, Type t, string name)
        {
            FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public);
            return f != null ? f.GetValue(o) : null;
        }

        private static bool ReadBool(object o, Type t, string name)
        {
            object v = ReadField(o, t, name);
            return v is bool && (bool)v;
        }

        private static int ReadInt(object o, Type t, string name)
        {
            object v = ReadField(o, t, name);
            return v is int ? (int)v : 0;
        }

        private static string ReadString(object o, Type t, string name)
        {
            object v = ReadField(o, t, name);
            return v as string ?? "";
        }
    }
}
