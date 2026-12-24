using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 装备制作动态品质计算器
    /// 复刻原版 DefaultSmithingModel 的 Sigmoid 概率系统。
    /// 装备没有 WeaponDesign，用统一的“模拟难度”（物品等级 + 材料用量）对齐原版 0~300 难度量程。
    /// </summary>
    public static class EquipmentQualityCalculator
    {
        /// <summary>
        /// 原版难度满量程（WeaponDesignVM.MaxDifficulty 固定为 300）
        /// </summary>
        public const int MaxDifficulty = 300;

        /// <summary>
        /// 原版Sigmoid函数：返回0~1之间的概率值
        /// </summary>
        private static float Sigmoid(float x, float mean, float curvature)
        {
            double num = Math.Exp(curvature * (x - mean));
            return (float)(num / (1.0 + num));
        }

        /// <summary>
        /// 装备制作的统一模拟难度（难度条 / 品质概率 / 抽取共用同一口径，保证所见即所得）。
        /// = 物品等级×50（对齐原版单配件 PieceTier×50） + 材料总用量×2（材料越多越难），钳制到 0~300。
        /// </summary>
        public static int GetSimulatedDifficulty(ItemObject item)
        {
            if (item == null) return 0;
            int baseDiff = (int)item.Tier * 50;
            int materialBonus = 0;
            try
            {
                var required = EquipmentMaterialCalculator.CalculateRequiredMaterials(item);
                int totalAmount = 0;
                foreach (var kv in required)
                {
                    totalAmount += kv.Value;
                }
                materialBonus = totalAmount * 2;
            }
            catch
            {
                materialBonus = 0;
            }
            int difficulty = baseDiff + materialBonus;
            if (difficulty < 0) difficulty = 0;
            if (difficulty > MaxDifficulty) difficulty = MaxDifficulty;
            return difficulty;
        }

        /// <summary>
        /// 当前工匠的有效锻造技能（技能值 + Perk加成）
        /// </summary>
        public static int GetCraftingSkill(Hero hero)
        {
            if (hero == null || hero.CharacterObject == null) return 0;
            int skillValue = hero.CharacterObject.GetSkillValue(DefaultSkills.Crafting);
            float perkBonus = GetPerkBonus(hero);
            int result = skillValue + (int)Math.Round(perkBonus);
            if (result < 0) result = 0;
            return result;
        }

        /// <summary>
        /// Perk技能加成：反射调用 SkillHelper.AddSkillBonusForCharacter，
        /// 避免不同版本命名空间差异导致编译依赖，失败时退化为0。
        /// </summary>
        private static float GetPerkBonus(Hero hero)
        {
            try
            {
                Type skillHelperType =
                    Type.GetType("TaleWorlds.CampaignSystem.CharacterDevelopment.SkillHelper, TaleWorlds.CampaignSystem")
                    ?? Type.GetType("TaleWorlds.CampaignSystem.SkillHelper, TaleWorlds.CampaignSystem");
                if (skillHelperType != null)
                {
                    var method = skillHelperType.GetMethod("AddSkillBonusForCharacter",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (method != null)
                    {
                        ExplainedNumber tmp = new ExplainedNumber(0f);
                        object[] args = new object[] { DefaultSkillEffects.SmithingLevel, hero.CharacterObject, tmp };
                        method.Invoke(null, args);
                        return ((ExplainedNumber)args[2]).ResultNumber;
                    }
                }
            }
            catch
            {
            }
            return 0f;
        }

        /// <summary>
        /// 计算技能差值（有效技能 - 模拟难度），范围[-300,300]
        /// </summary>
        private static float CalculateSkillGap(ItemObject item, Hero hero)
        {
            int simulatedDifficulty = GetSimulatedDifficulty(item);
            int skillValue = hero.CharacterObject.GetSkillValue(DefaultSkills.Crafting);
            float perkBonus = GetPerkBonus(hero);

            float gap = skillValue + perkBonus - simulatedDifficulty;
            if (gap < -300f) gap = -300f;
            if (gap > 300f) gap = 300f;
            return gap;
        }

        /// <summary>
        /// 该物品等级下允许出现的最高品质（对齐原版 4.5/3.5 阈值，装备按整 Tier 处理）：
        /// Tier&gt;=5 可传奇；Tier=4 最高极品；Tier&lt;=3 最高精良。
        /// </summary>
        private static ItemQuality MaxQualityForTier(int tier)
        {
            if (tier >= 5) return ItemQuality.Legendary;
            if (tier == 4) return ItemQuality.Masterwork;
            return ItemQuality.Fine;
        }

        /// <summary>
        /// 计算各品质概率（归一化 + 按Tier钳制：超过上限品质的概率合并到上限品质）。
        /// 供随机抽取和悬浮面板共用，保证面板显示与实际出货完全一致。
        /// </summary>
        public static List<KeyValuePair<ItemQuality, float>> GetQualityProbabilities(ItemObject item, Hero hero)
        {
            float gap = CalculateSkillGap(item, hero);
            var list = new List<KeyValuePair<ItemQuality, float>>
            {
                new KeyValuePair<ItemQuality, float>(ItemQuality.Poor, 0.36f * (1f - Sigmoid(gap, -70f, 0.018f))),
                new KeyValuePair<ItemQuality, float>(ItemQuality.Inferior, 0.45f * (1f - Sigmoid(gap, -55f, 0.018f))),
                new KeyValuePair<ItemQuality, float>(ItemQuality.Common, Sigmoid(gap, 25f, 0.018f)),
                new KeyValuePair<ItemQuality, float>(ItemQuality.Fine, 0.36f * Sigmoid(gap, 40f, 0.018f)),
                new KeyValuePair<ItemQuality, float>(ItemQuality.Masterwork, 0.27f * Sigmoid(gap, 70f, 0.018f)),
                new KeyValuePair<ItemQuality, float>(ItemQuality.Legendary, 0.18f * Sigmoid(gap, 115f, 0.018f))
            };

            float sum = 0f;
            foreach (var p in list) sum += p.Value;
            if (sum <= 0f)
            {
                return new List<KeyValuePair<ItemQuality, float>>
                {
                    new KeyValuePair<ItemQuality, float>(ItemQuality.Common, 1f)
                };
            }

            // 归一化
            var normalized = new List<KeyValuePair<ItemQuality, float>>();
            foreach (var p in list)
                normalized.Add(new KeyValuePair<ItemQuality, float>(p.Key, p.Value / sum));

            // 按 Tier 钳制：超过上限的概率合并到上限品质（与实际抽取一致）
            int tier = (int)item.Tier;
            ItemQuality maxAllowed = MaxQualityForTier(tier);
            float moved = 0f;
            for (int i = 0; i < normalized.Count; i++)
            {
                if (normalized[i].Key > maxAllowed)
                {
                    moved += normalized[i].Value;
                    normalized[i] = new KeyValuePair<ItemQuality, float>(normalized[i].Key, 0f);
                }
            }
            if (moved > 0f)
            {
                for (int i = 0; i < normalized.Count; i++)
                {
                    if (normalized[i].Key == maxAllowed)
                    {
                        normalized[i] = new KeyValuePair<ItemQuality, float>(maxAllowed, normalized[i].Value + moved);
                        break;
                    }
                }
            }
            return normalized;
        }

        /// <summary>
        /// Tier钳制（抽取后兜底，正常情况下概率层已钳制）
        /// </summary>
        private static ItemQuality ClampByTier(ItemQuality quality, int tier)
        {
            ItemQuality maxAllowed = MaxQualityForTier(tier);
            if (quality > maxAllowed) return maxAllowed;
            return quality;
        }

        /// <summary>
        /// 随机抽取一个品质（按概率）
        /// </summary>
        public static ItemQuality RollQuality(ItemObject item, Hero hero)
        {
            var probs = GetQualityProbabilities(item, hero);
            float roll = MBRandom.RandomFloat;
            ItemQuality result = ItemQuality.Common;
            foreach (var p in probs)
            {
                if (roll <= p.Value)
                {
                    result = p.Key;
                    break;
                }
                roll -= p.Value;
            }
            return ClampByTier(result, (int)item.Tier);
        }

        /// <summary>
        /// 取物品的品质修饰符组。注意 ItemObject 本身没有 ItemModifierGroup 属性，
        /// 组挂在组件基类 ItemComponent.ItemModifierGroup 上（盔甲=ArmorComponent、
        /// 弓弩/箭矢=WeaponComponent、旗帜=BannerComponent，均继承 ItemComponent）。
        /// </summary>
        public static ItemModifierGroup GetItemModifierGroup(ItemObject item)
        {
            if (item == null) return null;
            try
            {
                return item.ItemComponent != null ? item.ItemComponent.ItemModifierGroup : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 六档通用品质中文名（装备自身无修饰符组/该档无修饰符时兜底，绝不显示“无修饰词”）
        /// </summary>
        public static string GetGenericQualityName(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Poor: return ModText.Quality_Poor;
                case ItemQuality.Inferior: return ModText.Quality_Inferior;
                case ItemQuality.Fine: return ModText.Quality_Fine;
                case ItemQuality.Masterwork: return ModText.Quality_Masterwork;
                case ItemQuality.Legendary: return ModText.Quality_Legendary;
                default: return ModText.Quality_Common;
            }
        }

        /// <summary>
        /// 从品质修饰符提取“纯品质词”：在原始模板 Value 上移除 {ITEMNAME}（保留 {=id} 本地化键），
        /// 再本地化，得到不带物品名的种类专属词（如投掷武器 fine 的“一大袋”）。异常时回退通用品质名。
        /// 注意不能用 modifier.Name.ToString()：共享实例可能已被填入物品名，事后无法剥离。
        /// </summary>
        public static string GetModifierDisplayName(ItemModifier modifier, ItemQuality quality)
        {
            string fallback = GetGenericQualityName(quality);
            try
            {
                if (modifier == null || modifier.Name == null) return fallback;
                string value = modifier.Name.Value;
                if (string.IsNullOrEmpty(value)) return fallback;

                // 只移除物品名占位，保留 {=id} 以便随后按当前语言本地化
                string stripped = value.Replace("{ITEMNAME}", " ");
                string text = new TextObject(stripped).ToString();
                if (string.IsNullOrEmpty(text)) return fallback;

                text = text.Trim();
                if (text.EndsWith("的")) text = text.Substring(0, text.Length - 1);
                if (text.StartsWith("的")) text = text.Substring(1);
                return string.IsNullOrEmpty(text) ? fallback : text;
            }
            catch
            {
                return fallback;
            }
        }

        /// <summary>
        /// 获取装备的品质修饰符（从装备组件的 ItemModifierGroup 中取）
        /// 无品质组返回null（普通品质）
        /// </summary>
        public static ItemModifier GetItemModifier(ItemObject item, ItemQuality quality)
        {
            try
            {
                ItemModifierGroup group = GetItemModifierGroup(item);
                if (group == null) return null;

                var modifiers = group.GetModifiersBasedOnQuality(quality);
                if (modifiers == null || modifiers.IsEmpty<ItemModifier>()) return null;
                if (modifiers.Count == 1) return modifiers[0];
                return modifiers[MBRandom.RandomInt(0, modifiers.Count)];
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 一步到位：随机品质并返回对应修饰符
        /// </summary>
        public static ItemModifier RollModifier(ItemObject item, Hero hero, out ItemQuality quality)
        {
            quality = RollQuality(item, hero);
            if (quality == ItemQuality.Common) return null;
            return GetItemModifier(item, quality);
        }
    }
}
