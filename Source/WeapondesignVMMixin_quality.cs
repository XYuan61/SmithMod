using System;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using SmithMod;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 锻造主按钮悬浮提示模块
    /// 独立拆分，不侵入原有配方管理、批量熔炼等逻辑
    /// </summary>
    [ViewModelMixin]
    public class WeaponDesignTooltipMixin : BaseViewModelMixin<WeaponDesignVM>
    {
        private BasicTooltipViewModel _craftButtonHint;
        private static FieldInfo _activeCraftingHeroField;
        private static FieldInfo _craftingField;
        private static MethodInfo _getQualityProbMethod;
        private static bool _hasPrintedFields = false;

        [DataSourceProperty]
        public BasicTooltipViewModel CraftButtonHint
        {
            get
            {
                if (_craftButtonHint == null)
                {
                    _craftButtonHint = new BasicTooltipViewModel(BuildQualityTooltip);
                }
                return _craftButtonHint;
            }
        }

        public WeaponDesignTooltipMixin(WeaponDesignVM vm) : base(vm)
        {
            // 仅首次构造时执行反射，缓存字段与方法
            if (_craftingField == null)
            {
                _craftingField = typeof(WeaponDesignVM).GetField(
                    "_crafting",
                    BindingFlags.NonPublic | BindingFlags.Instance
                );
            }

            // ========== 枚举所有私有字段并输出到日志（只执行一次） ==========
            if (!_hasPrintedFields)
            {
                _hasPrintedFields = true;
                FieldInfo[] allPrivateFields = typeof(WeaponDesignVM).GetFields(
                    BindingFlags.NonPublic | BindingFlags.Instance
                );

                DebugLog.Info("=== WeaponDesignVM 私有字段列表 ===");
                foreach (FieldInfo field in allPrivateFields)
                {
                    DebugLog.Info($"字段名: {field.Name}  |  类型: {field.FieldType.Name}");
                }
                DebugLog.Info("=== 字段列表结束 ===");
            }

            if (_activeCraftingHeroField == null)
            {
                _activeCraftingHeroField = typeof(CraftingCampaignBehavior).GetField(
                    "_activeCraftingHero",
                    BindingFlags.NonPublic | BindingFlags.Instance
                );
            }

            if (_getQualityProbMethod == null)
            {
                // 反射获取私有方法：精准匹配参数签名 - 获取品质权重
                _getQualityProbMethod = typeof(DefaultSmithingModel).GetMethod(
                    "GetModifierQualityProbabilities",
                    BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new Type[] { typeof(WeaponDesign), typeof(Hero) },
                    null
                );
            }
        }

        private List<TooltipProperty> BuildQualityTooltip()
        {
            List<TooltipProperty> tooltipList = new List<TooltipProperty>();

            // MCM开关关闭时不显示任何内容
            if (!SmithModSettings.Instance.EnableQualityProbabilityTooltip)
            {
                return tooltipList;
            }

            // 装备制作-材料锻造模式：走装备品质概率分支（复用同一面板与MCM开关）
            if (RecastVMMixin.IsInEquipmentCraftModeStatic)
            {
                return BuildEquipmentQualityTooltip();
            }

            // 非锻造模式不显示品质概率提示
            if (!RecastVMMixin.IsMainActionCrafting)
            {
                return tooltipList;
            }

            // 标题行
            tooltipList.Add(new TooltipProperty(
                ModText.Tip_QualityProbability,
                "",
                0,
                false,
                TooltipProperty.TooltipPropertyFlags.Title
            ));

            // ========== 调试行：仅异常时显示 ==========
            Crafting crafting = null;
            WeaponDesign weaponDesign = null;
            CraftingCampaignBehavior craftingBehavior = null;
            Hero craftsman = null;
            SmithingModel smithingModel = null;

            // 调试1：反射字段
            if (_craftingField == null)
            {
                tooltipList.Add(new TooltipProperty(ModText.Tip_DebugField, ModText.Tip_NotFound, 1, new Color(1f, 0f, 0f)));
            }
            else
            {
                crafting = _craftingField.GetValue(ViewModel) as Crafting;
                if (crafting == null)
                {
                    tooltipList.Add(new TooltipProperty(ModText.Tip_DebugCrafting, ModText.Tip_Empty, 1, new Color(1f, 0f, 0f)));
                }
                else
                {
                    weaponDesign = crafting.CurrentWeaponDesign;
                    if (weaponDesign == null)
                    {
                        tooltipList.Add(new TooltipProperty(ModText.Tip_DebugDesign, ModText.Tip_Empty, 1, new Color(1f, 0f, 0f)));
                    }
                }
            }

            // 调试：锻造行为与工匠
            craftingBehavior = Campaign.Current?.GetCampaignBehavior<CraftingCampaignBehavior>();
            if (craftingBehavior == null)
            {
                tooltipList.Add(new TooltipProperty(ModText.Tip_CraftingBehavior, ModText.Tip_Empty, 1, new Color(1f, 0f, 0f)));
            }
            else
            {
                craftsman = _activeCraftingHeroField?.GetValue(craftingBehavior) as Hero;
                if (craftsman == null)
                {
                    tooltipList.Add(new TooltipProperty(ModText.Tip_Craftsman, ModText.Tip_Empty, 1, new Color(1f, 0f, 0f)));
                }
            }

            // 调试：方法与模型
            if (_getQualityProbMethod == null)
            {
                tooltipList.Add(new TooltipProperty(ModText.Tip_ProbMethod, ModText.Tip_Empty, 1, new Color(1f, 0f, 0f)));
            }
            smithingModel = Campaign.Current?.Models.SmithingModel;
            if (smithingModel == null)
            {
                tooltipList.Add(new TooltipProperty(ModText.Tip_SmithingModel, ModText.Tip_Empty, 1, new Color(1f, 0f, 0f)));
            }

            // 数据未就绪时直接返回
            if (weaponDesign == null || craftsman == null || _getQualityProbMethod == null || smithingModel == null)
            {
                tooltipList.Add(new TooltipProperty(ModText.Tip_DataNotReady, "", 1));
                return tooltipList;
            }

            // 反射调用原生私有方法
            object resultObj;
            try
            {
                resultObj = _getQualityProbMethod.Invoke(
                    smithingModel,
                    new object[] { weaponDesign, craftsman }
                );
            }
            catch (Exception ex)
            {
                tooltipList.Add(new TooltipProperty(ModText.Tip_CalcError, ex.Message, 1, new Color(1f, 0f, 0f)));
                return tooltipList;
            }

            List<ValueTuple<ItemQuality, float>> qualityProbs =
                resultObj as List<ValueTuple<ItemQuality, float>>;

            if (qualityProbs == null)
            {
                tooltipList.Add(new TooltipProperty(ModText.Tip_CalcFailed, "", 1, new Color(1f, 0f, 0f)));
                return tooltipList;
            }

            // ========== 1:1复刻原生配件等级品质钳制逻辑 ==========
            // 计算有效配件平均等级，和原生AdjustQualityRegardingDesignTier逻辑完全一致
            int partCount = 0;
            float totalTier = 0f;
            foreach (WeaponDesignElement part in weaponDesign.UsedPieces)
            {
                if (part != null && part.IsValid && part.CraftingPiece != null)
                {
                    totalTier += (float)part.CraftingPiece.PieceTier;
                    partCount++;
                }
            }
            float avgTier = partCount > 0 ? totalTier / partCount : 0f;

            // 确定当前配件等级下最高可出品质
            ItemQuality maxAllowedQuality;
            if (avgTier >= 4.5f)
            {
                maxAllowedQuality = ItemQuality.Legendary; // 4.5阶以上可出传奇
            }
            else if (avgTier >= 3.5f)
            {
                maxAllowedQuality = ItemQuality.Masterwork; // 3.5-4.5阶最高极品，传奇概率转移到极品
            }
            else
            {
                maxAllowedQuality = ItemQuality.Fine; // 3.5阶以下最高精良，传奇+极品概率转移到精良
            }

            // 调整概率：将超过最高品质的概率全部累加到最高可出品质上
            if (maxAllowedQuality < ItemQuality.Legendary)
            {
                float movedProb = 0f;
                // 收集所有超过最高品质的概率
                for (int i = 0; i < qualityProbs.Count; i++)
                {
                    if (qualityProbs[i].Item1 > maxAllowedQuality)
                    {
                        movedProb += qualityProbs[i].Item2;
                        qualityProbs[i] = new ValueTuple<ItemQuality, float>(qualityProbs[i].Item1, 0f);
                    }
                }
                // 将概率加到最高可出品质上
                for (int i = 0; i < qualityProbs.Count; i++)
                {
                    if (qualityProbs[i].Item1 == maxAllowedQuality)
                    {
                        qualityProbs[i] = new ValueTuple<ItemQuality, float>(maxAllowedQuality, qualityProbs[i].Item2 + movedProb);
                        break;
                    }
                }
            }

            // 原生返回概率已经归一化，直接使用即可
            // 生成品质概率行
            foreach (ValueTuple<ItemQuality, float> pair in qualityProbs)
            {
                ItemQuality quality = pair.Item1;
                float weight = pair.Item2;

                // 过滤权重为0的品质
                if (weight <= 0f)
                    continue;

                // 原生返回概率已归一化，直接计算百分比
                float realProb = weight * 100f;
                string probText = $"{realProb:F1}%";

                // 该武器种类的真实品质词（如标枪 fine 为“一大袋”），剥离物品名
                string qualityName;
                if (quality == ItemQuality.Common)
                {
                    qualityName = EquipmentQualityCalculator.GetGenericQualityName(quality);
                }
                else
                {
                    ItemModifier qmod = null;
                    try
                    {
                        var qmods = weaponDesign.Template.ItemModifierGroup.GetModifiersBasedOnQuality(quality);
                        if (qmods != null && qmods.Count > 0) qmod = qmods[0];
                    }
                    catch { qmod = null; }
                    qualityName = EquipmentQualityCalculator.GetModifierDisplayName(qmod, quality);
                }

                Color textColor = GetQualityColor(quality);

                tooltipList.Add(new TooltipProperty(
                    qualityName,
                    probText,
                    1,
                    textColor
                ));
            }

            return tooltipList;
        }

        /// <summary>
        /// 装备制作（材料模式）品质概率悬浮：数据源 EquipmentQualityCalculator，
        /// 与实际出货 RollModifier 共用同一概率口径，外观/配色与锻造概率面板一致。
        /// 金币购买模式无随机品质，不显示。
        /// </summary>
        private List<TooltipProperty> BuildEquipmentQualityTooltip()
        {
            var list = new List<TooltipProperty>();
            RecastVMMixin mixin = RecastVMMixin.Current;
            if (mixin == null || !mixin.IsMaterialMode) return list;
            ItemObject item = mixin.SelectedEquipmentCraftItem != null ? mixin.SelectedEquipmentCraftItem.Item : null;
            if (item == null) return list;
            Hero hero = RecastLogic.GetCurrentCraftingHero() ?? Hero.MainHero;
            if (hero == null) return list;

            list.Add(new TooltipProperty(
                ModText.Tip_QualityProbability,
                "",
                0,
                false,
                TooltipProperty.TooltipPropertyFlags.Title
            ));

            var probs = EquipmentQualityCalculator.GetQualityProbabilities(item, hero);
            foreach (var pair in probs)
            {
                ItemQuality quality = pair.Key;
                float weight = pair.Value;
                if (weight <= 0f) continue;

                ItemModifier emod = null;
                try
                {
                    ItemModifierGroup egrp = EquipmentQualityCalculator.GetItemModifierGroup(item);
                    if (egrp != null)
                    {
                        var emods = egrp.GetModifiersBasedOnQuality(quality);
                        if (emods != null && emods.Count > 0) emod = emods[0];
                    }
                }
                catch { emod = null; }
                string qualityName = EquipmentQualityCalculator.GetModifierDisplayName(emod, quality);

                list.Add(new TooltipProperty(qualityName, $"{weight * 100f:F1}%", 1, GetQualityColor(quality)));
            }
            return list;
        }

        // 品质对应官方标准配色
        private Color GetQualityColor(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Legendary:
                    return new Color(0.87f, 0.66f, 0.31f); // 传奇金
                case ItemQuality.Masterwork:
                    return new Color(0.38f, 0.73f, 0.04f); // 极品绿
                case ItemQuality.Fine:
                    return new Color(0.2f, 0.6f, 0.9f);   // 精良蓝
                case ItemQuality.Common:
                    return Color.White;                    // 普通白
                case ItemQuality.Inferior:
                    return new Color(0.7f, 0.7f, 0.7f);   // 劣质灰
                case ItemQuality.Poor:
                    return new Color(0.7f, 0.3f, 0.3f);   // 破损红
                default:
                    return Color.White;
            }
        }
    }
}