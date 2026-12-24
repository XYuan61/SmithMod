using System;
using TaleWorlds.Library;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 铁匠铺角色排序下拉框VM
    /// 完全适配 AnimatedDropdownWidget 原生控件（复刻 ProwessMod TraitXpDropdownVM）
    /// 选项：锻造等级升序、锻造等级降序
    /// </summary>
    public class CraftingHeroSortDropdownVM : ViewModel
    {
        private MBBindingList<CraftingHeroSortItemVM> _itemList;
        private int _selectedIndex;

        /// <summary>
        /// 排序变更回调，参数为选中索引（0=升序，1=降序）
        /// </summary>
        public Action<int> OnSortSelected;

        [DataSourceProperty]
        public MBBindingList<CraftingHeroSortItemVM> ItemList
        {
            get => _itemList;
            set
            {
                if (_itemList != value)
                {
                    _itemList = value;
                    OnPropertyChanged(nameof(ItemList));
                }
            }
        }

        [DataSourceProperty]
        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                if (_selectedIndex != value)
                {
                    _selectedIndex = value;
                    OnPropertyChanged(nameof(SelectedIndex));
                    DebugLog.Info($"[SmithMod][角色排序] SelectedIndex 变更: {value}");
                    OnSortSelected?.Invoke(value);
                }
            }
        }

        public CraftingHeroSortDropdownVM()
        {
            _itemList = new MBBindingList<CraftingHeroSortItemVM>();
            _selectedIndex = 1; // 默认降序

            // 初始化两个选项
            _itemList.Add(new CraftingHeroSortItemVM(ModText.HeroSort_Asc));
            _itemList.Add(new CraftingHeroSortItemVM(ModText.HeroSort_Desc));

            DebugLog.Info("[SmithMod][角色排序] CraftingHeroSortDropdownVM 构造完成，2个选项");
        }
    }
}
