using System.Linq;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using System.Collections.Generic;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.Core.ViewModelCollection.Information;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 重铸界面装备项VM，对应英雄装备栏的一件装备
    /// </summary>
    internal class RecastItemVM : ViewModel
    {
        private readonly RecastVMMixin _parent;
        private readonly EquipmentElement _equipmentElement;
        /// <summary>
        /// 该装备所在的装备槽位，重铸时用于替换
        /// </summary>
        public readonly EquipmentIndex EquipmentSlot;
        /// <summary>本列表项所属的唯一 Resolver 结果（owner + set + Equipment）；写入前用于一致性核验。</summary>
        public readonly RecastTarget Target;

        private bool _isSelected;
        private ItemImageIdentifierVM _icon;
        private string _name;
        private string _qualityColor;

        /// <summary>
        /// 对应的装备元素
        /// </summary>
        public EquipmentElement EquipmentElement => _equipmentElement;

        /// <summary>
        /// 是否选中
        /// </summary>
        [DataSourceProperty]
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged(nameof(IsSelected));
                }
            }
        }

        /// <summary>
        /// 装备图标
        /// </summary>
        [DataSourceProperty]
        public ItemImageIdentifierVM Icon
        {
            get => _icon;
            set
            {
                if (_icon != value)
                {
                    _icon = value;
                    OnPropertyChanged(nameof(Icon));
                }
            }
        }

        /// <summary>
        /// 装备名称，带原生品质后缀
        /// </summary>
        [DataSourceProperty]
        public string Name
        {
            get => _name;
            set
            {
                if (_name != value)
                {
                    _name = value;
                    OnPropertyChanged(nameof(Name));
                }
            }
        }

        /// <summary>
        /// 品质颜色
        /// </summary>
        [DataSourceProperty]
        public string QualityColor
        {
            get => _qualityColor;
            set
            {
                if (_qualityColor != value)
                {
                    _qualityColor = value;
                    OnPropertyChanged(nameof(QualityColor));
                }
            }
        }

        public RecastItemVM(RecastVMMixin parent, EquipmentIndex slot, EquipmentElement equipmentElement, RecastTarget target)
        {
            _parent = parent;
            EquipmentSlot = slot;
            _equipmentElement = equipmentElement;
            Target = target;
            IsSelected = false;

            ItemObject item = equipmentElement.Item;
            if (item == null) return;

            Icon = new ItemImageIdentifierVM(item);

            // 直接使用原生方法获取带品质的完整名称，和游戏内显示完全一致，避免手动拼接出错
            Name = equipmentElement.GetModifiedItemName().ToString();

            // 获取品质枚举用于设置颜色，ItemQuality是公开属性直接访问
            ItemQuality quality = ItemQuality.Common;
            if (equipmentElement.ItemModifier != null)
            {
                quality = equipmentElement.ItemModifier.ItemQuality;
            }

            QualityColor = GetQualityColor(quality);
        }

        /// <summary>是否属于同一份唯一 Resolver 结果（owner/set/Equipment 引用均一致）。</summary>
        public bool MatchesTarget(RecastTarget target)
        {
            return Target.Owner != null
                && ReferenceEquals(Target.Owner, target.Owner)
                && Target.Set == target.Set
                && ReferenceEquals(Target.Equipment, target.Equipment);
        }

        /// <summary>列表快照是否仍指向目标 Equipment 的该槽位：装备 Item 与品质 ItemModifier 引用都未变。</summary>
        public bool MatchesEquipmentSlot(RecastTarget target)
        {
            if (!MatchesTarget(target) || target.Equipment == null) return false;
            EquipmentElement current = target.Equipment[EquipmentSlot];
            return ReferenceEquals(current.Item, _equipmentElement.Item)
                && ReferenceEquals(current.ItemModifier, _equipmentElement.ItemModifier);
        }

        /// <summary>
        /// 点击选中装备
        /// </summary>
        [DataSourceMethod]
        public void ExecuteSelect()
        {
            _parent.SelectedItem = this;
            // 选中时调试提示装备信息
            InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Recast_Selected, Name), Colors.Blue));
        }

        /// <summary>
        /// 获取品质对应颜色，和原生一致
        /// </summary>
        private string GetQualityColor(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Poor: return "#B34D4D"; // 破损红
                case ItemQuality.Common: return "#FFFFFF"; // 普通白
                case ItemQuality.Fine: return "#3399E6"; // 精良蓝
                case ItemQuality.Masterwork: return "#61BA0A"; // 极品绿
                case ItemQuality.Legendary: return "#DDAA4F"; // 传奇金
                default: return "#FFFFFF";
            }
        }
    }
}
