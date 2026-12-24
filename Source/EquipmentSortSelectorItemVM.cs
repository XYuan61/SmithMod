using TaleWorlds.Core.ViewModelCollection.Selector;
using TaleWorlds.Localization;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 装备制作排序选项VM，继承自原生SelectorItemVM
    /// </summary>
    internal class EquipmentSortSelectorItemVM : SelectorItemVM
    {
        /// <summary>
        /// 排序类型："tier" 或 "price"
        /// </summary>
        public string SortType { get; }

        /// <summary>
        /// 排序值：tier时为-1~5，price时为0~2
        /// </summary>
        public int SortValue { get; }

        public EquipmentSortSelectorItemVM(string name, string sortType, int sortValue)
            : base(name)
        {
            SortType = sortType;
            SortValue = sortValue;
        }
    }
}
