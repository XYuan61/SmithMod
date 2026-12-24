using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 装备制作材料消耗项VM，对应底部材料栏一个三层卡片：
    /// 上方 ChangeAmount（消耗负数，ChangeAmountTextWidget 自动显红）、
    /// 中间物品图标、下方 StockAmount（持有数，不足时标红）。
    /// </summary>
    internal class EquipmentMaterialItemVM : ViewModel
    {
        private string _name;
        private string _amountText;
        private bool _isEnough;
        private int _stockAmount;
        private ItemImageIdentifierVM _icon;

        /// <summary>对应的材料物品</summary>
        public ItemObject Item { get; }

        /// <summary>需要数量</summary>
        public int RequiredAmount { get; }

        /// <summary>库存数量（绑定到卡片下方持有数）</summary>
        [DataSourceProperty]
        public int StockAmount
        {
            get => _stockAmount;
            set
            {
                if (_stockAmount != value)
                {
                    _stockAmount = value;
                    OnPropertyChanged(nameof(StockAmount));
                }
            }
        }

        /// <summary>
        /// 本次变化量：消耗为负数，供原生 ChangeAmountTextWidget 自动按正负着色（消耗红色）。
        /// </summary>
        [DataSourceProperty]
        public int ChangeAmount => -RequiredAmount;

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

        /// <summary>悬浮提示（1:1复刻原生 CraftingResourceItemVM.ResourceHint，配合XML的HintWidget显示材料名）</summary>
        [DataSourceProperty]
        public HintViewModel MaterialHint { get; private set; }

        /// <summary>
        /// 需求量/库存量 文本（备用，右侧面板已移除，保留兼容）
        /// </summary>
        [DataSourceProperty]
        public string AmountText
        {
            get => _amountText;
            set
            {
                if (_amountText != value)
                {
                    _amountText = value;
                    OnPropertyChanged(nameof(AmountText));
                }
            }
        }

        [DataSourceProperty]
        public bool IsEnough
        {
            get => _isEnough;
            set
            {
                if (_isEnough != value)
                {
                    _isEnough = value;
                    OnPropertyChanged(nameof(IsEnough));
                    OnPropertyChanged(nameof(IsNotEnough));
                }
            }
        }

        /// <summary>持有不足（用于下方持有数切红色画刷）</summary>
        [DataSourceProperty]
        public bool IsNotEnough => !_isEnough;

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

        public EquipmentMaterialItemVM(EquipmentMaterialRequirement req)
        {
            Item = req.Item;
            RequiredAmount = req.RequiredAmount;
            _stockAmount = req.StockAmount;
            _name = req.Item?.Name?.ToString() ?? req.Item?.StringId ?? "?";
            MaterialHint = new HintViewModel(new TextObject("{=!}" + _name));
            _isEnough = req.IsEnough;
            _amountText = $"{req.RequiredAmount} / {req.StockAmount}";
            if (req.Item != null)
            {
                _icon = new ItemImageIdentifierVM(req.Item);
            }
        }

        /// <summary>
        /// 直接按物品/需求量/库存量构造（用于底部固定材料栏：无需求时 required 传 0）。
        /// </summary>
        public EquipmentMaterialItemVM(ItemObject item, int required, int stock)
        {
            Item = item;
            RequiredAmount = required;
            _stockAmount = stock;
            _name = item?.Name?.ToString() ?? item?.StringId ?? "?";
            MaterialHint = new HintViewModel(new TextObject("{=!}" + _name));
            _isEnough = stock >= required;
            _amountText = $"{required} / {stock}";
            if (item != null)
            {
                _icon = new ItemImageIdentifierVM(item);
            }
        }
        /// <summary>
        /// 刷新库存数量（材料变化后调用）
        /// </summary>
        public void RefreshStock(int newStock)
        {
            StockAmount = newStock;
            IsEnough = newStock >= RequiredAmount;
            AmountText = $"{RequiredAmount} / {newStock}";
        }
    }
}
