using Bannerlord.UIExtenderEx.Attributes;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 重铸品质选择项VM
    /// </summary>
    internal class RecastQualityItemVM : ViewModel
    {
        private readonly RecastVMMixin _parent;

        private bool _isSelected;
        private string _qualityName;
        private int _cost;
        private bool _isAffordable;
        private ItemImageIdentifierVM _icon;
        private string _costText;
        private bool _isCurrent;

        /// <summary>
        /// 对应的品质
        /// </summary>
        public readonly ItemQuality Quality;
        /// <summary>
        /// 对应的品质修改器
        /// </summary>
        public readonly ItemModifier ItemModifier;
        /// <summary>
        /// 该品质下的预览装备，用于自动生成Tooltip
        /// </summary>
        public readonly EquipmentElement PreviewElement;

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
        /// 是否是当前装备已有的品质
        /// </summary>
        [DataSourceProperty]
        public bool IsCurrent
        {
            get => _isCurrent;
            set
            {
                if (_isCurrent != value)
                {
                    _isCurrent = value;
                    OnPropertyChanged(nameof(IsCurrent));
                    OnPropertyChanged(nameof(StatusText));
                    // 当前品质不可选
                    if (value)
                    {
                        IsAffordable = false;
                    }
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
        /// 品质名称
        /// </summary>
        [DataSourceProperty]
        public string QualityName
        {
            get => _qualityName;
            set
            {
                if (_qualityName != value)
                {
                    _qualityName = value;
                    OnPropertyChanged(nameof(QualityName));
                }
            }
        }

        /// <summary>
        /// 重铸消耗第纳尔
        /// </summary>
        [DataSourceProperty]
        public int Cost
        {
            get => _cost;
            set
            {
                if (_cost != value)
                {
                    _cost = value;
                    OnPropertyChanged(nameof(Cost));
                    CostText = string.Format(ModText.Recast_CostText, value);
                }
            }
        }

        /// <summary>
        /// 消耗文本
        /// </summary>
        [DataSourceProperty]
        public string CostText
        {
            get => _costText;
            set
            {
                if (_costText != value)
                {
                    _costText = value;
                    OnPropertyChanged(nameof(CostText));
                }
            }
        }

        /// <summary>
        /// 钱够
        /// </summary>
        [DataSourceProperty]
        public bool IsAffordable
        {
            get => _isAffordable;
            set
            {
                if (_isAffordable != value)
                {
                    _isAffordable = value;
                    OnPropertyChanged(nameof(IsAffordable));
                    OnPropertyChanged(nameof(StatusText));
                }
            }
        }

        /// <summary>
        /// 状态文本：当前/可用/没钱
        /// </summary>
        [DataSourceProperty]
        public string StatusText
        {
            get
            {
                if (_isCurrent) return ModText.Recast_StatusCurrent;
                if (_isAffordable) return ModText.Recast_StatusAvailable;
                return ModText.Recast_StatusPoor;
            }
        }

        public RecastQualityItemVM(RecastVMMixin parent, ItemQuality quality, ItemModifier modifier, ItemObject item, int baseItemValue, bool isCurrent = false)
        {
            _parent = parent;
            Quality = quality;
            ItemModifier = modifier;

            // 装备图标
            Icon = new ItemImageIdentifierVM(item);
            // 生成该品质下的预览装备
            PreviewElement = new EquipmentElement(item, modifier, null);

            // 获取品质名
            if (modifier == null || quality == ItemQuality.Common)
            {
                // 普通品质
                if (item.IsCraftedWeapon)
                {
                    QualityName = ModText.Quality_CommonPrefix;
                }
                else
                {
                    QualityName = item.Name.ToString();
                }
            }
            else if (item.IsCraftedWeapon)
            {
                // 锻造武器只显示纯品质名，不显示武器名
                // 先获取完整名，再去掉武器名部分得到纯前缀
                modifier.Name.SetTextVariable("ITEM_NAME", item.Name);
                modifier.Name.SetTextVariable("ITEM", item.Name);
                string fullName = modifier.Name.ToString();
                if (fullName.EndsWith(item.Name.ToString()))
                {
                    QualityName = fullName.Substring(0, fullName.Length - item.Name.ToString().Length).Trim();
                }
                else
                {
                    QualityName = fullName;
                }
            }
            else
            {
                // 非锻造装备显示完整 品质+装备名
                QualityName = PreviewElement.GetModifiedItemName().ToString();
            }

            // 价格倍率
            float priceMult = 1.0f;
            if (modifier != null)
            {
                priceMult = modifier.PriceMultiplier;
            }
            else if (quality == ItemQuality.Poor)
            {
                priceMult = 0.5f;
            }
            // 消耗 = 该品质下装备价值 * 1.5（整数 *3/2，向下取整）
            int qualityValue = (int)(baseItemValue * priceMult);
            Cost = qualityValue * 3 / 2;

            // 设置是否是当前品质
            IsCurrent = isCurrent;
            // 判断玩家是否有足够钱，当前品质不算
            if (!isCurrent)
            {
                IsAffordable = Hero.MainHero.Gold >= Cost;
            }
        }

        /// <summary>
        /// 点击选择该品质
        /// </summary>
        [DataSourceMethod]
        public void ExecuteSelect()
        {
            if (IsCurrent) return;
            _parent.SelectQuality(this);
        }
    }
}
