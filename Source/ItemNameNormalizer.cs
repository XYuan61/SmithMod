using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace SmithMod
{
    /// <summary>
    /// 物品名「品质词层叠」归一化器（2026-09-26 新增）。
    ///
    /// 【修的是什么】玩家实测：重铸会把名字叠成「**传奇的传奇的传奇的**XXXX」。
    ///
    /// 【根因（两个叠加源，都已在代码里钉死）】
    ///   ① **`RecastVMMixin.SyncCraftedItemNameWithQuality`**：它拿 **`item.Name`（当前名字）当"名字核"**，
    ///      再用品质 modifier 的模板套一层 ⇒ 原生的「传奇的{ITEMNAME}」（`item_modifiers.xml:7`）
    ///      每重铸一次就多套一层。单件重铸与"一键全升满"（逐件跑）各是一个调用点。
    ///   ② **`SmithModAffix` 的存档字典对齐补丁**把**带前缀的最终名**写进原生 `CraftedItemInitializationData.ItemName`
    ///      ⇒ 读档时 `InitializePreCraftedWeaponOnLoad(…, itemName)` 把那一层「传奇的」当成**基础名**复原
    ///      ⇒ 于是"读档 → 再叠一层"也能累积。
    ///   ⇒ 两个源的共同点是：**写名字时把"已经带前缀的名字"当成核**。所以修法就是——
    ///     **写名前先把已知的品质词前缀剥干净（幂等）**，再套且只套一层。
    ///
    /// 【为什么只剥「品质词」，不剥我们自己的词缀前缀（「特」/「砍伤特化」）】
    ///   · 词缀前缀**只在锻造那一刻写一次**（`CraftedWeaponNameResolver` 里它**取代**品质词），重铸不会再加它
    ///     ⇒ 它不在"会累积"的名单里；
    ///   · 而且「特」只有一个字，剥除规则无法与"玩家自己起名叫特XX"区分开
    ///     （既有 `AffixEngine.StripAffixPrefix` 的注释里就是这么定的口径）。
    ///   ⇒ 剥完之后那一层词缀前缀**原样保留**，重建出来的形态是「传奇的砍伤特化打造双手剑」（一层品质词 + 词缀前缀）。
    ///
    /// 【前缀表怎么来 —— 不猜、可枚举】
    ///   遍历 `MBObjectManager` 里**所有已注册的 `ItemModifier`**，把它的 `Name` 模板用哨兵串填进 `{ITEMNAME}`
    ///   再 `ToString()`，**取哨兵之前的字面量**当前缀候选（如「传奇的」「Rusty 」）。
    ///   ⚠️ 必须在 `CopyTextObject()` 的**副本**上 `SetTextVariable` —— `ItemModifier.Name` 是**共享模板**，
    ///      就地改会把物品名串到所有用该 modifier 的物品上（项目里记过这个坑）。
    ///   ⚠️ 实测原生模板**全部是「前缀 + {ITEMNAME}」形态**（`item_modifiers.xml` 102 条，无一条把占位符放中间或带后缀）
    ///      ⇒ 只处理前缀即可；万一将来出现后缀形态，`StripAll` 只会少剥一层（不会误伤中间的字）。
    /// </summary>
    internal static class ItemNameNormalizer
    {
        /// <summary>填进 `{ITEMNAME}` 的哨兵串（用不可见控制字符，绝不与真实物品名撞车）。</summary>
        private const string Sentinel = "\u0001ITEM\u0001";

        private static List<string> _prefixes;   // 已按长度倒序（最长优先）
        private static bool _logged;

        /// <summary>清空前缀表缓存（换档 / 新战役时调用，保证把新注册的 modifier 也算进去）。</summary>
        public static void ResetCache()
        {
            _prefixes = null;
            _logged = false;
        }

        private static void EnsurePrefixes()
        {
            if (_prefixes != null) return;

            var set = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                MBObjectManager om = MBObjectManager.Instance;
                if (om != null)
                {
                    var all = om.GetObjectTypeList<ItemModifier>();
                    foreach (ItemModifier m in all)
                    {
                        if (m == null || m.Name == null) continue;
                        try
                        {
                            // ⚠️ 副本上设变量（共享模板绝不能就地改）
                            TextObject t = m.Name.CopyTextObject();
                            t.SetTextVariable("ITEMNAME", Sentinel);
                            string pattern = t.ToString();
                            if (string.IsNullOrEmpty(pattern)) continue;
                            int idx = pattern.IndexOf(Sentinel, StringComparison.Ordinal);
                            if (idx <= 0) continue;               // 前缀为空（我们自己造的 "{ITEMNAME}"）⇒ 跳过
                            string prefix = pattern.Substring(0, idx);
                            if (!string.IsNullOrEmpty(prefix)) set.Add(prefix);
                        }
                        catch { /* 单条模板取不到不影响其余 */ }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.Warn("[SmithMod][命名] 品质词前缀表建立失败（本次不做归一化）: " + ex.Message);
            }

            var list = new List<string>(set);
            // 最长优先：保证「传奇的」这类更长的词先被匹配到
            list.Sort((a, b) => b.Length.CompareTo(a.Length));
            _prefixes = list;

            if (!_logged)
            {
                _logged = true;
                string sample = list.Count > 0 ? list[0] : "(空)";
                DebugLog.Info($"[SmithMod][命名] 品质词前缀表已建立：共 {list.Count} 条（最长一条「{sample}」）");
            }
        }

        /// <summary>
        /// **反复剥离**已知品质词前缀，返回裸核（幂等：干净的名字原样返回）。
        /// `layers` = 实际剥掉的层数。
        /// </summary>
        public static string StripAll(string name, out int layers)
        {
            layers = 0;
            if (string.IsNullOrEmpty(name)) return name;

            EnsurePrefixes();
            string s = name.Trim();
            if (_prefixes == null || _prefixes.Count == 0) return s;

            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < _prefixes.Count; i++)
                {
                    string p = _prefixes[i];
                    if (string.IsNullOrEmpty(p)) continue;
                    // ⚠️ 必须留至少 1 个字符：否则"名字就是一个前缀"时会被剥空
                    if (s.Length <= p.Length) continue;
                    if (s.StartsWith(p, StringComparison.Ordinal))
                    {
                        s = s.Substring(p.Length);
                        layers++;
                        changed = true;
                        break;   // 重新从头扫（表已最长优先）
                    }
                }
            }
            return s;
        }

        /// <summary>
        /// **只保留一层品质词**（读档清洗 / 修老档用）。
        /// 例：「传奇的传奇的传奇的砍伤特化打造双手剑」→「传奇的砍伤特化打造双手剑」。
        ///
        /// ⚠️ 保留的是**最内层**那一层（离名字核最近的那层）—— 那是原生读档复原出来的、
        ///    与物品实际品质最接近的一层；外层都是重铸时套上去的重复层。
        /// 干净的名字（0 或 1 层）**原样返回**（幂等）。`removed` = 剥掉的层数。
        /// </summary>
        public static string ReduceToOneLayer(string name, out int removed)
        {
            removed = 0;
            if (string.IsNullOrEmpty(name)) return name;

            int layers;
            string core = StripAll(name, out layers);
            if (layers <= 1) return name;                    // 0/1 层 ⇒ 不用动
            if (string.IsNullOrEmpty(core)) return name;     // 异常形态 ⇒ 不动

            EnsurePrefixes();
            string trimmed = name.Trim();
            int idx = trimmed.LastIndexOf(core, StringComparison.Ordinal);
            if (idx <= 0) return core;                       // 定位不到（名字里 core 出现多次）⇒ 退回裸核

            string before = trimmed.Substring(0, idx);
            string inner = "";
            for (int i = 0; i < _prefixes.Count; i++)
            {
                string p = _prefixes[i];
                if (!string.IsNullOrEmpty(p) && before.EndsWith(p, StringComparison.Ordinal))
                {
                    inner = p;
                    break;
                }
            }
            removed = layers - 1;
            return inner + core;
        }

        /// <summary>
        /// **用目标品质重建名字**（重铸 / 升品质用）：先把当前名字里的品质词剥到裸核，再套**一层**目标模板。
        /// `removed` = 剥掉了几层（用于日志与自证）。
        /// </summary>
        public static string Rebuild(string currentName, ItemModifier target, out int removed)
        {
            int layers;
            string core = StripAll(currentName, out layers);
            removed = layers;
            if (string.IsNullOrEmpty(core)) return currentName;   // 剥空了 ⇒ 保守不动
            if (target == null || target.Name == null) return core;

            try
            {
                TextObject t = target.Name.CopyTextObject();
                t.SetTextVariable("ITEMNAME", core);
                string built = t.ToString().Trim();
                if (!string.IsNullOrEmpty(built) && !built.Contains("{") && !built.Contains("}"))
                    return built;
            }
            catch (Exception ex)
            {
                DebugLog.Warn("[SmithMod][命名] 品质模板套用失败，退回裸核: " + ex.Message);
            }
            return core;
        }
    }

    /// <summary>
    /// 装备名层叠**修复服务**（2026-09-26 新增）：扫描玩家背包 + 全队英雄装备，
    /// 把已经叠了多层的锻造武器名字归一成「一层品质词 + 裸核」。
    ///
    /// 【为什么必须有它】光改"以后不再叠"的逻辑救不了**已经叠坏的存档** ——
    ///   那些名字已经写进存档字典（`CraftedItemInitializedData.ItemName`），读档会原样复原。
    ///   ⇒ 两处调用：① **读档后自动静默跑一次**（`SmithModSubModule` 的 `OnGameLoadedEvent`）；
    ///     ② **MCM 按钮「修复装备名层叠」**手动跑（带局内提示与明细日志）。
    ///
    /// 【只碰锻造武器】`EquipmentElement.GetModifiedItemName()` 对**非锻造**装备走的是 `modifier.Name` 模板
    ///   （模板里的品质词不会写进 `Item.Name`）⇒ **非锻造装备的 `Item.Name` 里本来就没有品质词**，
    ///   碰它只会误伤别的 mod / 玩家自命名 ⇒ 这里用 `IsCraftedByPlayer` 严格门控。
    ///
    /// 【写回两处，缺一不可】
    ///   ① `ItemObject.Name`（+ `WeaponDesign.WeaponName`）—— 显示用，走 `WeaponDesignVMMixin.WriteItemName` 同款两步；
    ///   ② `ICraftingCampaignBehavior.SetCraftedWeaponName(item, TextObject)` —— **存档字典**，
    ///      不写它的话下次读档会把旧的多层名复原回来（本次就是这个字典在"记住"坏名字）。
    /// </summary>
    internal static class ItemNameRepairService
    {
        /// <summary>扫描并修复。`verbose=false` 时只打汇总（读档自动跑用）。</summary>
        public static void Run(bool verbose)
        {
            int scanned = 0, fixedCount = 0, maxRemoved = 0;
            try
            {
                Campaign cam = Campaign.Current;
                MobileParty party = MobileParty.MainParty;
                if (cam == null || party == null)
                {
                    if (verbose)
                        InformationManager.DisplayMessage(new InformationMessage(
                            ModText.NameFix_EnterCampaign, Colors.Red));
                    return;
                }

                var seen = new HashSet<ItemObject>();

                // ① 玩家背包
                ItemRoster roster = party.ItemRoster;
                if (roster != null)
                {
                    for (int i = 0; i < roster.Count; i++)
                    {
                        ItemRosterElement e = roster.GetElementCopyAtIndex(i);
                        if (e.EquipmentElement.Item == null) continue;
                        scanned++;
                        TryFix(e.EquipmentElement.Item, seen, ref fixedCount, ref maxRemoved);
                    }
                }

                // ② 全队英雄的三套装备（重铸面板就是按"当前工匠英雄"的装备改的，NPC 身上那件也在这条线上）
                TroopRoster memberRoster = party.MemberRoster;
                if (memberRoster != null)
                {
                    var troops = memberRoster.GetTroopRoster();
                    for (int i = 0; i < troops.Count; i++)
                    {
                        CharacterObject ch = troops[i].Character;
                        Hero h = (ch != null && ch.IsHero) ? ch.HeroObject : null;
                        if (h == null) continue;
                        FixEquipment(h.BattleEquipment, seen, ref scanned, ref fixedCount, ref maxRemoved);
                        FixEquipment(h.CivilianEquipment, seen, ref scanned, ref fixedCount, ref maxRemoved);
                        FixEquipment(h.StealthEquipment, seen, ref scanned, ref fixedCount, ref maxRemoved);
                    }
                }

                // 汇总（成功路径也留一行：否则"没坏"与"没跑"同形）
                DebugLog.Info($"[SmithMod][命名] 装备名层叠检查：扫描 {scanned} 件，修复 {fixedCount} 件"
                    + (maxRemoved > 0 ? $"（最多剥掉 {maxRemoved} 层）" : ""));

                if (verbose)
                {
                    string msg = fixedCount > 0
                        ? string.Format(ModText.NameFix_Done, fixedCount, scanned)
                        : string.Format(ModText.NameFix_None, scanned);
                    InformationManager.DisplayMessage(new InformationMessage(msg,
                        fixedCount > 0 ? Colors.Green : Colors.Yellow));
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][命名] 装备名层叠修复异常: " + ex.Message + "\n" + ex.StackTrace);
                if (verbose)
                    InformationManager.DisplayMessage(new InformationMessage(
                        ModText.NameFix_Failed + ex.Message, Colors.Red));
            }
        }

        private static void FixEquipment(Equipment equipment, HashSet<ItemObject> seen,
            ref int scanned, ref int fixedCount, ref int maxRemoved)
        {
            if (equipment == null) return;
            int slots = (int)EquipmentIndex.NumEquipmentSetSlots;
            for (int i = 0; i < slots; i++)
            {
                EquipmentElement el = equipment[(EquipmentIndex)i];
                if (el.Item == null) continue;
                scanned++;
                TryFix(el.Item, seen, ref fixedCount, ref maxRemoved);
            }
        }

        private static void TryFix(ItemObject item, HashSet<ItemObject> seen, ref int fixedCount, ref int maxRemoved)
        {
            try
            {
                if (item == null) return;
                if (!seen.Add(item)) return;                       // 同一件物品可能在背包与装备里各出现一次
                if (!item.IsCraftedByPlayer) return;               // 只有锻造武器把品质词写进了 Item.Name
                if (item.Name == null) return;

                string name = item.Name.ToString();
                int removed;
                string reduced = ItemNameNormalizer.ReduceToOneLayer(name, out removed);
                if (removed <= 0 || string.IsNullOrEmpty(reduced) || string.Equals(reduced, name, StringComparison.Ordinal))
                    return;

                SmithMod.Patches.WeaponDesign_CreateResultPopup_BulkSuppressPatch.WriteItemName(item, reduced);
                SyncSaveDictionary(item, reduced);

                fixedCount++;
                if (removed > maxRemoved) maxRemoved = removed;
                DebugLog.Info($"[SmithMod][命名] 名字层叠已修复：「{name}」→「{reduced}」"
                    + $"（剥 {removed} 层，{item.StringId}）");
            }
            catch (Exception ex)
            {
                DebugLog.Warn("[SmithMod][命名] 单件修复失败（跳过该件）: " + ex.Message);
            }
        }

        /// <summary>
        /// 同步**原生存档字典**里的名字 —— 不写它，下次读档会把旧的多层名复原回来。
        /// ⚠️ 原生签名是 `SetCraftedWeaponName(ItemObject, TextObject)`（第二个参数不是 string）。
        /// ⚠️ 只更新 `_craftedItemDictionary`，**不动物品名**（物品名我们在上面已经写好了）。
        /// </summary>
        private static void SyncSaveDictionary(ItemObject item, string name)
        {
            try
            {
                ICraftingCampaignBehavior behavior = Campaign.Current?.GetCampaignBehavior<ICraftingCampaignBehavior>();
                if (behavior == null) return;
                behavior.SetCraftedWeaponName(item, new TextObject("{=!}" + name));
            }
            catch (Exception ex)
            {
                // 失败不静默：显示名已修好，但下次读档可能回退
                DebugLog.Warn("[SmithMod][命名] 存档字典同步失败（显示名已修复，下次读档可能回退）: " + ex.Message);
            }
        }
    }
}
