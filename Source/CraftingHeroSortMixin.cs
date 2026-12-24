using System;
using System.Collections.Generic;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.Library;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 铁匠铺角色选择弹窗排序功能Mixin
    /// 完全复刻 ProwessMod 特质下拉框实现方式
    /// 在标题左边加入排序下拉框，按锻造等级升序/降序排列角色，排序后默认选中第一个英雄
    /// </summary>
    [ViewModelMixin("RefreshValues")]
    public class CraftingHeroSortMixin : BaseViewModelMixin<CraftingHeroPopupVM>
    {
        public static CraftingHeroSortMixin Current { get; private set; }

        private CraftingHeroSortDropdownVM _heroSortDropdown;

        public CraftingHeroSortMixin(CraftingHeroPopupVM vm) : base(vm)
        {
            Current = this;
            _heroSortDropdown = new CraftingHeroSortDropdownVM();
            _heroSortDropdown.OnSortSelected = OnSortSelectionChanged;
            DebugLog.Info("[SmithMod][角色排序] CraftingHeroSortMixin 构造完成");
        }

        [DataSourceProperty]
        public CraftingHeroSortDropdownVM HeroSortDropdown
        {
            get => _heroSortDropdown;
            set
            {
                if (_heroSortDropdown != value)
                {
                    _heroSortDropdown = value;
                    OnPropertyChanged(nameof(HeroSortDropdown));
                }
            }
        }

        public override void OnRefresh()
        {
            base.OnRefresh();
            // ProwessMod 方式：构造函数已完成初始化，OnRefresh 不重复初始化
        }

        /// <summary>
        /// 排序选择变更回调
        /// </summary>
        private void OnSortSelectionChanged(int selectedIndex)
        {
            try
            {
                if (selectedIndex < 0 || selectedIndex >= 2)
                    return;

                var heroes = ViewModel?.CraftingHeroes;
                if (heroes == null || heroes.Count == 0)
                    return;

                bool isAscending = selectedIndex == 0;
                DebugLog.Info($"[SmithMod][角色排序] 执行排序: {(isAscending ? "升序" : "降序")}, 角色数: {heroes.Count}");

                // 使用 MBBindingList 原生 Sort 方法
                heroes.Sort(new HeroSkillComparer(isAscending));

                DebugLog.Info("[SmithMod][角色排序] 排序完成");
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][角色排序] 排序异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 按锻造技能等级排序的比较器
        /// </summary>
        private class HeroSkillComparer : IComparer<CraftingAvailableHeroItemVM>
        {
            private readonly bool _isAscending;

            public HeroSkillComparer(bool isAscending)
            {
                _isAscending = isAscending;
            }

            public int Compare(CraftingAvailableHeroItemVM x, CraftingAvailableHeroItemVM y)
            {
                if (x == null && y == null) return 0;
                if (x == null) return 1;
                if (y == null) return -1;

                int result = x.SmithySkillLevel.CompareTo(y.SmithySkillLevel);
                return _isAscending ? result : -result;
            }
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            Current = null;
            DebugLog.Info("[SmithMod][角色排序] CraftingHeroSortMixin 已清理");
        }
    }
}
