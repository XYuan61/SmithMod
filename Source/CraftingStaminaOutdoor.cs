using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace SmithMod.Patches
{
    /// <summary>
    /// 【野外恢复锻造体力】（2026-10-20 维护者要求）
    ///
    /// ── 原生机制（反编译实证：v1.3 与 v1.4 **逐字一致**）──
    /// 体力不存在英雄身上，而是存在 `CraftingCampaignBehavior` 的私有表
    /// `_heroCraftingRecords`（`Dictionary&lt;Hero, HeroCraftingRecord&gt;`，字段 `CraftingStamina`）。
    /// 恢复只有一处：`private void HourlyTick()`，由 `CampaignEvents.HourlyTickEvent` 每**游戏小时**调一次
    /// （`Campaign.cs:777` 派发，**与玩家在不在聚落无关** —— 野外照样派发），里面唯一的门控是：
    ///     if (hero.CurrentSettlement != null)   ← 只在聚落（城镇 / 城堡 / 村庄）里才恢复
    /// 恢复量：`GetStaminaHourlyRecoveryRate(hero)` = `5 + Round(锻造技能 × 0.025)`，
    ///         点了运动系「体力」perk 再按 `PrimaryBonus` 乘算；
    /// 上限：  `GetMaxHeroCraftingStamina(hero)` = `100 + Round(锻造技能 × 0.5)`。
    ///
    /// ── 本补丁做什么 ──
    /// 挂 `HourlyTick` 的 **Postfix**：原生那一轮跑完（聚落内的英雄已按原生恢复）之后，
    /// 再补一遍**不在任何聚落里**的**队伍英雄**，用**同一个**恢复量与同一个上限
    /// ⇒ 野外与城里的速度、上限、perk 加成完全一致，不存在第二套公式。
    /// ⛔ 不接管原生循环、不改它的判断 —— 聚落内的原生行为一个字都没变。
    /// ⛔ 不碰 `EquipmentElement` 一族、不 patch 任何每帧热方法（只在小时 tick 里跑）。
    ///
    /// ── 副作用（如实记录）──
    /// 读体力走公共 API `GetHeroCraftingStamina`，它会**懒创建**体力记录（`GetRecordForCompanion`）。
    /// ⇒ 队伍里每个英雄会被建一条 `HeroCraftingRecord`（原生只有进过锻造界面的人才建）。
    /// 量级很小（每人一个 int），但要写进交接文档，别让后人以为存档变大是别的原因。
    /// </summary>
    internal static class CraftingStaminaOutdoor
    {
        private const string Tag = "[SmithMod][体力]";

        /// <summary>体力恢复到满时的提示颜色（项目统一成功绿，与 DebugLog.Summary 一致）</summary>
        private static readonly Color FullColor = Color.FromUint(0xFF00C853);

        // ───────────────────────── MCM 开关（取不到设置对象时按默认=开启） ─────────────────────────

        /// <summary>「野外恢复锻造体力」开关</summary>
        private static bool RecoveryEnabled()
        {
            try
            {
                SmithModSettings s = SmithModSettings.Instance;
                return s == null || s.FieldStaminaRecovery;
            }
            catch { return true; }
        }

        /// <summary>「体力恢复满提示」开关</summary>
        private static bool HintEnabled()
        {
            try
            {
                SmithModSettings s = SmithModSettings.Instance;
                return s == null || s.StaminaFullHint;
            }
            catch { return true; }
        }

        // ───────────────────────── 主逻辑 ─────────────────────────

        /// <summary>
        /// 原生 `HourlyTick` 跑完之后的补充一轮：处理**不在聚落里**的队伍英雄。
        /// ⚠️ 整个方法必须被 try/catch 包住 —— Postfix 抛出的异常会串回原生 tick，
        ///    那等于每小时给游戏埋一次崩溃机会。
        /// </summary>
        internal static void OnHourlyTick(CraftingCampaignBehavior behavior)
        {
            if (behavior == null) return;
            if (!RecoveryEnabled()) return;

            try
            {
                PartyBase mainParty = PartyBase.MainParty;
                if (mainParty == null || mainParty.MemberRoster == null) return;

                TroopRoster roster = mainParty.MemberRoster;
                for (int i = 0; i < roster.Count; i++)
                {
                    CharacterObject character = roster.GetCharacterAtIndex(i);
                    Hero hero = character?.HeroObject;
                    if (hero == null) continue;

                    // ⭐ 在聚落里 ⇒ 原生 HourlyTick 已经恢复了，这里**绝不重复**
                    if (hero.CurrentSettlement != null) continue;

                    int max = behavior.GetMaxHeroCraftingStamina(hero);
                    if (max <= 0) continue;

                    int current = behavior.GetHeroCraftingStamina(hero);
                    if (current >= max) continue;             // 已经满了，不用动

                    int rate = GetHourlyRecoveryRate(hero);
                    if (rate <= 0) continue;

                    int next = current + rate;
                    if (next > max) next = max;
                    behavior.SetHeroCraftingStamina(hero, next);

                    DebugLog.Trace(Tag + " 野外恢复：" + SafeName(hero)
                        + " " + current + " → " + next + "（上限 " + max + "，速率 " + rate + "/小时）");

                    // ⭐ 提示：只关心玩家自己，且只在「这一轮刚好恢复到满」时提示一次
                    //   （之后一直满就不再进这个分支 ⇒ 天然不会刷屏）
                    if (next >= max && hero == Hero.MainHero)
                    {
                        NotifyFull(next, max);
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error(Tag + " 野外恢复异常（本轮跳过）: " + ex.Message);
            }
        }

        // ───────────────────────── 恢复量（原生唯一来源，带兜底） ─────────────────────────

        private static MethodInfo _rateMethod;
        private static bool _rateResolved;

        /// <summary>
        /// 每小时恢复量。**首选反射调用原生 `GetStaminaHourlyRecoveryRate`**（private static），
        /// 这样以后游戏改公式我们自动跟上；反射失败才用复刻公式兜底，并且**只警告一次**。
        /// </summary>
        private static int GetHourlyRecoveryRate(Hero hero)
        {
            if (!_rateResolved)
            {
                _rateResolved = true;
                try
                {
                    _rateMethod = AccessTools.Method(
                        typeof(CraftingCampaignBehavior),
                        "GetStaminaHourlyRecoveryRate",
                        new[] { typeof(Hero) });
                }
                catch (Exception ex)
                {
                    DebugLog.Error(Tag + " 反射 GetStaminaHourlyRecoveryRate 失败: " + ex.Message);
                }

                if (_rateMethod == null)
                {
                    DebugLog.Warn(Tag + " 未找到原生 GetStaminaHourlyRecoveryRate，改用复刻公式"
                        + "（5 + Round(锻造技能 × 0.025)，含运动系「体力」perk）—— 功能仍可用");
                }
            }

            if (_rateMethod != null)
            {
                try
                {
                    object raw = _rateMethod.Invoke(null, new object[] { hero });
                    if (raw is int) return (int)raw;
                    if (raw is float) return (int)(float)raw;
                }
                catch (Exception ex)
                {
                    DebugLog.Error(Tag + " 调用原生 GetStaminaHourlyRecoveryRate 失败，本次改用复刻公式: " + ex.Message);
                }
            }

            return FallbackHourlyRate(hero);
        }

        /// <summary>
        /// 复刻原生公式（**只在反射失效时兜底**，正常路径永远走原生方法）。
        /// 原生：`int num = 5 + MathF.Round((float)GetSkillValue(Crafting) * 0.025f);`
        ///       `if (GetPerkValue(DefaultPerks.Athletics.Stamina)) num += MathF.Round(num * PrimaryBonus);`
        /// </summary>
        private static int FallbackHourlyRate(Hero hero)
        {
            try
            {
                int num = 5 + (int)MathF.Round(hero.GetSkillValue(DefaultSkills.Crafting) * 0.025f);
                if (hero.GetPerkValue(DefaultPerks.Athletics.Stamina))
                {
                    num += (int)MathF.Round(num * DefaultPerks.Athletics.Stamina.PrimaryBonus);
                }
                return num;
            }
            catch
            {
                return 5;   // 连技能都取不到时给原生基准值，不返回 0（返回 0 等于功能静默失效）
            }
        }

        // ───────────────────────── 满体力提示 ─────────────────────────

        /// <summary>
        /// 左下角绿色提示（走局内日志消息 `InformationManager.DisplayMessage`，**不自建 UI**）。
        /// 提示开关关闭时**不显示**，但仍然留一行运行日志 —— 便于排查时不至于一头雾水。
        /// </summary>
        private static void NotifyFull(int current, int max)
        {
            try
            {
                if (!HintEnabled())
                {
                    DebugLog.Info(Tag + " 体力已恢复满（" + current + "/" + max + "），提示开关已关闭，不显示");
                    return;
                }

                string text = string.Format(ModText.Stamina_OutdoorFull, current, max);
                InformationManager.DisplayMessage(new InformationMessage(text, FullColor));
                DebugLog.Info(Tag + " 野外体力已恢复满并已提示（" + current + "/" + max + "）");
            }
            catch (Exception ex)
            {
                DebugLog.Error(Tag + " 体力满提示异常: " + ex.Message);
            }
        }

        /// <summary>英雄名（取不到时给占位，**绝不抛**）</summary>
        private static string SafeName(Hero hero)
        {
            try { return hero?.Name?.ToString() ?? "(null)"; }
            catch { return "(?)"; }
        }

        // ───────────────────────── Harmony 挂载 ─────────────────────────

        /// <summary>
        /// 原生 `CraftingCampaignBehavior.HourlyTick`（**private void** 实例方法）的 Postfix。
        /// ⚠️ 由 `SmithModSubModule` 的 `HarmonyInstance.PatchAll(Assembly.GetExecutingAssembly())` 自动挂载，
        ///    **不需要**手动注册；也不要在这里做任何初始化（每小时都会跑）。
        /// </summary>
        [HarmonyPatch(typeof(CraftingCampaignBehavior), "HourlyTick")]
        internal static class CraftingCampaignBehavior_HourlyTick_OutdoorStamina
        {
            private static void Postfix(CraftingCampaignBehavior __instance)
            {
                CraftingStaminaOutdoor.OnHourlyTick(__instance);
            }
        }
    }
}
