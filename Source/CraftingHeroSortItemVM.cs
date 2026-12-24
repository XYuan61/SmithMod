using TaleWorlds.Library;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 铁匠铺角色排序下拉框选项VM
    /// 完全适配 AnimatedDropdownWidget 原生控件（复刻 ProwessMod TraitXpItemVM）
    /// </summary>
    public class CraftingHeroSortItemVM : ViewModel
    {
        private string _stringItem;
        private bool _canBeSelected;

        [DataSourceProperty]
        public string StringItem
        {
            get => _stringItem;
            set
            {
                if (_stringItem != value)
                {
                    _stringItem = value;
                    OnPropertyChanged(nameof(StringItem));
                }
            }
        }

        [DataSourceProperty]
        public bool CanBeSelected
        {
            get => _canBeSelected;
            set
            {
                if (_canBeSelected != value)
                {
                    _canBeSelected = value;
                    OnPropertyChanged(nameof(CanBeSelected));
                }
            }
        }

        public CraftingHeroSortItemVM(string text)
        {
            _stringItem = text;
            _canBeSelected = true;
        }
    }
}
