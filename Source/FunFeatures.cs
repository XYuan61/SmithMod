using System;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using MCM.Abstractions.Base.Global;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
using TaleWorlds.Core;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using SmithMod.GUI.Mixins;

namespace SmithMod
{
    /// <summary>
    /// 趣味/实用小功能集合类，后续独立小功能都在此添加
    /// </summary>
    internal static class FunFeatures
    {
        /// <summary>
        /// 解锁所有锻造配件
        /// </summary>
        public static void UnlockAllCraftingParts()
        {
            if (Campaign.Current == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Unlock_EnterCampaign, Colors.Yellow));
                return;
            }

            // 获取具体类实例
            CraftingCampaignBehavior crafting = Campaign.Current.GetCampaignBehavior<CraftingCampaignBehavior>();
            if (crafting == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Unlock_NotSupported, Colors.Red));
                return;
            }

            // 反射原生私有方法OpenPart，签名完全和反编译一致
            MethodInfo openPartMethod = typeof(CraftingCampaignBehavior).GetMethod("OpenPart",
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new Type[] { typeof(CraftingPiece), typeof(CraftingTemplate), typeof(bool) },
                null);

            if (openPartMethod == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Unlock_MethodMissing, Colors.Red));
                return;
            }

            int count = 0;
            try
            {
                // 遍历所有锻造模板，每个模板下的配件单独解锁
                foreach (CraftingTemplate template in CraftingTemplate.All)
                {
                    foreach (CraftingPiece piece in template.Pieces)
                    {
                        if (!piece.IsHiddenOnDesigner)
                        {
                            // 第三个参数false，不弹每个配件的解锁提示
                            openPartMethod.Invoke(crafting, new object[] { piece, template, false });
                            count++;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Unlock_Error, count) + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod] 解锁配件异常: {ex.Message}\n{ex.StackTrace}");
                return;
            }

            InformationManager.DisplayMessage(new InformationMessage(
                string.Format(ModText.Unlock_Done, count),
                Colors.Green));
        }
    }

    /// <summary>
    /// 独立的武器价值显示Mixin，功能隔离在FunFeatures中
    /// </summary>
    [ViewModelMixin("RefreshValues")]
    public class WeaponDesignValueMixin : BaseViewModelMixin<WeaponDesignVM>
    {
        // 当前实例，供Tick调用
        public static WeaponDesignValueMixin Current { get; private set; }
        // 缓存_crafting字段信息，只反射一次
        private static readonly FieldInfo _craftingField = typeof(WeaponDesignVM).GetField("_crafting",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private int _currentWeaponValue;
        private string _currentWeaponValueText = "0";
        private int _lastDesignHash;
        private string _playerGoldText = "0";

        public WeaponDesignValueMixin(WeaponDesignVM vm) : base(vm)
        {
            Current = this;
            _currentWeaponValue = 0;
            _currentWeaponValueText = "0";
            _lastDesignHash = 0;
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            Current = null;
        }

        [DataSourceProperty]
        public int CurrentWeaponValue
        {
            get => _currentWeaponValue;
            set
            {
                if (_currentWeaponValue != value)
                {
                    _currentWeaponValue = value;
                    CurrentWeaponValueText = value.ToString();
                    OnPropertyChanged(nameof(CurrentWeaponValue));
                }
            }
        }

        [DataSourceProperty]
        public string CurrentWeaponValueText
        {
            get => _currentWeaponValueText;
            set
            {
                if (_currentWeaponValueText != value)
                {
                    _currentWeaponValueText = value;
                    OnPropertyChanged(nameof(CurrentWeaponValueText));
                }
            }
        }

        /// <summary>
        /// 武器价值条显隐性：仅锻造模式显示
        /// </summary>
        [DataSourceProperty]
        public bool IsWeaponValueVisible =>
            GlobalSettings<SmithModSettings>.Instance.ShowWeaponValueStat
            && RecastVMMixin.IsMainActionCrafting;

        /// <summary>
        /// 玩家当前金币文本
        /// </summary>
        [DataSourceProperty]
        public string PlayerGoldText
        {
            get => _playerGoldText;
            set
            {
                if (_playerGoldText != value)
                {
                    _playerGoldText = value;
                    OnPropertyChanged(nameof(PlayerGoldText));
                }
            }
        }

        /// <summary>
        /// 金额显示是否可见：开关开启且处于重铸或装备制作模式
        /// </summary>
        [DataSourceProperty]
        public bool IsPlayerGoldVisible =>
            GlobalSettings<SmithModSettings>.Instance.ShowPlayerGoldInRecast
            && (RecastVMMixin.Current?.IsInRecastMode == true
                || RecastVMMixin.Current?.IsInEquipmentCraftMode == true
                || RefinementVMMixin.IsRefinementModeActive);

        /// <summary>
        /// 主动刷新玩家金额显示（主按钮点击扣除金币后调用）
        /// </summary>
        /// <summary>
        /// 统一构建金额文本：金币精炼时前置“购买消耗”，其余模式统一带“玩家的金额：”前缀。
        /// （XML 不再写死“玩家的金额：”label，全部由此处控制，避免前缀顺序错乱）
        /// </summary>
        private static string BuildGoldText()
        {
            int goldNow = Hero.MainHero?.Gold ?? 0;
            RefinementVMMixin refineMixin = RefinementVMMixin.Current;
            if (refineMixin != null && refineMixin.UseGoldRefine && RefinementVMMixin.IsRefinementModeActive)
            {
                return string.Format(ModText.Gold_BuyCost, refineMixin.CurrentGoldCost, goldNow);
            }
            return string.Format(ModText.Gold_PlayerPrefix, goldNow);
        }

        public static void RefreshPlayerGold()
        {
            if (Current == null)
                return;
            Current.PlayerGoldText = BuildGoldText();
            Current.OnPropertyChanged(nameof(IsPlayerGoldVisible));
        }
        // 每帧由SubModule调用，检测设计变化（包括拖滑块改尺寸）
        public static void Tick()
        {
            if (Current == null)
                return;
            if (!GlobalSettings<SmithModSettings>.Instance.ShowWeaponValueStat)
                return;
            int currentHash = Current.CalculateDesignHash();
            if (currentHash != 0 && currentHash != Current._lastDesignHash)
            {
                Current._lastDesignHash = currentHash;
                Current.RefreshWeaponValue();
            }
        }

        public override void OnRefresh()
        {
            base.OnRefresh();
            // 刷新时也更新hash，避免重复计算
            _lastDesignHash = CalculateDesignHash();
            RefreshWeaponValue();
            PlayerGoldText = BuildGoldText();
            OnPropertyChanged(nameof(IsWeaponValueVisible));
            OnPropertyChanged(nameof(IsPlayerGoldVisible));
        }

        // 计算当前设计hash，和配方保存用的逻辑一致，包含配件和尺寸
        private int CalculateDesignHash()
        {
            try
            {
                Crafting crafting = _craftingField?.GetValue(ViewModel) as Crafting;
                WeaponDesign design = crafting?.CurrentWeaponDesign;
                if (design?.UsedPieces == null)
                    return 0;
                int hash = 17;
                foreach (var piece in design.UsedPieces)
                {
                    // 和原生保持一致，只计算有效配件
                    if (piece == null || !piece.IsValid || piece.CraftingPiece == null)
                        continue;
                    hash = hash * 31 + piece.CraftingPiece.StringId.GetHashCode();
                    hash = hash * 31 + piece.ScalePercentage.GetHashCode();
                }
                return hash;
            }
            catch
            {
                return 0;
            }
        }

        // 实际计算武器价值
        private void RefreshWeaponValue()
        {
            if (!GlobalSettings<SmithModSettings>.Instance.ShowWeaponValueStat)
            {
                CurrentWeaponValue = 0;
                return;
            }
            try
            {
                Crafting crafting = _craftingField?.GetValue(ViewModel) as Crafting;
                WeaponDesign design = crafting?.CurrentWeaponDesign;
                if (design == null)
                {
                    CurrentWeaponValue = 0;
                    return;
                }
                // 每次用唯一ID，避免固定ID导致的物品缓存复用问题
                ItemObject tempItem = null;
                string tempId = "smithmod_temp_" + Guid.NewGuid().ToString("N");
                Crafting.GenerateItem(
                    design,
                    new TextObject("SmithModTempItem"),
                    Hero.MainHero.Culture,
                    design.Template.ItemModifierGroup,
                    ref tempItem,
                    tempId);
                CurrentWeaponValue = tempItem?.Value ?? 0;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod] 计算武器价值失败: {ex.Message}");
                CurrentWeaponValue = 0;
            }
        }
    }

    /// <summary>
    /// 在底部按钮上方固定显示武器价值
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='RightPanel']/Children")]
    internal class WeaponValueStatExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        // 插在按钮上方
        public override int Index => 10;

        [PrefabExtensionXmlDocument]
        public XmlDocument StatContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                if (!GlobalSettings<SmithModSettings>.Instance.ShowWeaponValueStat)
                {
                    // 开关关闭时返回不可见的空Widget，不能返回null，否则UIExtenderEx/前置mod读取插入信息会报错
                    doc.LoadXml(@"<Widget IsHidden=""true"" WidthSizePolicy=""Fixed"" SuggestedWidth=""0"" HeightSizePolicy=""Fixed"" SuggestedHeight=""0""/>");
                    return doc;
                }
                // 固定在底部按钮上方，右对齐，原生样式
                string xml = $@"
<Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren"" SuggestedWidth=""250"" VerticalAlignment=""Bottom"" HorizontalAlignment=""Right"" MarginBottom=""70"" MarginRight=""30"" DataSource=""{{WeaponDesign}}"" IsVisible=""@IsWeaponValueVisible"">
  <Children>
    <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
      <Children>
        <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" Text=""{ModText.UI_Value}"" Brush=""Crafting.Property.Name.Text"" Brush.TextHorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginRight=""10""/>
        <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" Text=""@CurrentWeaponValueText"" Brush=""Crafting.Property.Value.Text"" Brush.FontSize=""20"" VerticalAlignment=""Center""/>
      </Children>
    </ListPanel>
  </Children>
</Widget>";
                doc.LoadXml(xml);
                return doc;
            }
        }
    }
}
