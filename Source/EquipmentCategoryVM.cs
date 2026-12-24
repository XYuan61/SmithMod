using TaleWorlds.Library;
using Bannerlord.UIExtenderEx.Attributes;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 装备种类选择项VM，用于装备制作的种类选择弹窗
    /// </summary>
    internal class EquipmentCategoryVM : ViewModel
    {
        private readonly RecastVMMixin _owner;
        private bool _isSelected;

        /// <summary>
        /// 种类名称（显示用）
        /// </summary>
        [DataSourceProperty]
        public string Name { get; }

        /// <summary>
        /// 种类标识（内部用，对应物品种类枚举组合）
        /// </summary>
        public string CategoryId { get; }

        /// <summary>
        /// 图标路径
        /// </summary>
        [DataSourceProperty]
        public string IconPath { get; }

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

        public EquipmentCategoryVM(RecastVMMixin owner, string name, string categoryId, string iconPath)
        {
            _owner = owner;
            Name = name;
            CategoryId = categoryId;
            IconPath = iconPath;
        }

        /// <summary>
        /// 点击选择该种类
        /// </summary>
        [DataSourceMethod]
        public void ExecuteSelect()
        {
            _owner.SelectEquipmentCategory(this);
        }
    }
}
