using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Core.ViewModelCollection.Selector;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 重铸功能Mixin，注入到CraftingVM，和项目其他Mixin结构完全一致
    /// </summary>
    [ViewModelMixin]
    internal class RecastVMMixin : BaseViewModelMixin<CraftingVM>
    {
        /// <summary>重铸目标 NPC 下拉项：名称沿用原生 SelectorItemVM 绑定，Hero 供回调定位。</summary>
        public sealed class RecastTargetSelectorItemVM : SelectorItemVM
        {
            public Hero Hero { get; private set; }
            public RecastTargetSelectorItemVM(string name, Hero hero) : base(name) { Hero = hero; }
        }

        #region 静态实例
        /// <summary>
        /// 当前重铸Mixin实例，供Harmony补丁调用
        /// </summary>
        public static RecastVMMixin Current { get; private set; }

        /// <summary>
        /// 当前是否处于锻造模式，供其他VM读取以控制按钮显隐性
        /// </summary>
        public static bool IsInCraftingMode =>
            Current != null && Current.ViewModel != null && Current.ViewModel.IsInCraftingMode;

        /// <summary>
        /// 当前是否处于装备制作模式，供其他VM读取以控制按钮显隐性
        /// </summary>
        public static bool IsInEquipmentCraftModeStatic =>
            Current != null && Current.IsInEquipmentCraftMode;

        /// <summary>
        /// 当前是否为真正的锻造模式（非装备制作/重铸），用于控制仅锻造模式下显示的按钮
        /// 直接用模式属性判断，不依赖主按钮文字
        /// </summary>
        public static bool IsMainActionCrafting =>
            Current != null && Current.ViewModel != null
            && Current.ViewModel.IsInCraftingMode
            && !Current.IsInEquipmentCraftMode
            && !Current.IsInRecastMode;

        #endregion

        #region 反射缓存
        // 原生三个模式属性的setter，切换重铸模式时关闭其他模式
        private static readonly MethodInfo _setIsInCraftingMode;
        private static readonly MethodInfo _setIsInSmeltingMode;
        private static readonly MethodInfo _setIsInRefinementMode;
        // 原生私有方法：重算主按钮可用性与悬浮提示（懒加载）
        private static MethodInfo _refreshEnableMainActionMethod;
        private static MethodInfo _updateAllMethod; // 原生 CraftingVM.UpdateAll，刷新铁匠体力条
        #endregion

        #region UI属性
        private bool _isInRecastMode;
        private bool _isInEquipmentCraftMode;
        private RecastItemVM _selectedItem;
        // 重铸目标（独立于原生铁匠 GetCurrentCraftingHero）：默认主角 + Battle 装备集；写入前统一经 RecastLogic.TryResolveRecastTarget 校验。
        private Hero _recastTargetHero;
        private RecastEquipmentSet _recastEquipmentSet = RecastEquipmentSet.Battle;
        private readonly List<Hero> _recastTargetCandidates = new List<Hero>();
        private SelectorVM<RecastTargetSelectorItemVM> _recastTargetOptions;
        private bool _isRebuildingRecastTargetOptions;
        private bool _recastResolveWasValid;
        // 装备制作：是否使用第纳尔定制（true=金币购买，false=材料锻造）
        private bool _useGoldCustomize = false; // 默认材料锻造模式（第纳尔定制需手动开启）
        // 装备制作：材料需求列表
        private MBBindingList<EquipmentMaterialItemVM> _equipmentMaterialList = new MBBindingList<EquipmentMaterialItemVM>();
        // 装备制作：体力消耗文本
        private string _equipmentEnergyText = string.Empty;
        // 装备制作：难度条数据（统一模拟难度 / 工匠有效技能 / 文本）
        private int _equipmentDifficulty;
        private int _equipmentSkillValue;
        private string _equipmentDifficultyText = string.Empty;
        // 装备制作：当前材料需求缓存（制作时扣除）
        private System.Collections.Generic.List<EquipmentMaterialRequirement> _currentMaterialReqs;

        /// <summary>
        /// 是否处于重铸模式
        /// </summary>
        [DataSourceProperty]
        public bool IsInRecastMode
        {
            get => _isInRecastMode;
            set
            {
                if (_isInRecastMode != value)
                {
                    _isInRecastMode = value;
                    OnPropertyChanged(nameof(IsInRecastMode));
                    // 模式切换时刷新主按钮状态
                    ViewModel.OnPropertyChanged(nameof(CraftingVM.MainActionText));
                    RefreshMainAction();
                }
            }
        }

        /// <summary>
        /// 是否处于装备制作模式（铁匠铺第五个功能，基于锻造面板）
        /// </summary>
        [DataSourceProperty]
        public bool IsInEquipmentCraftMode
        {
            get => _isInEquipmentCraftMode;
            set
            {
                if (_isInEquipmentCraftMode != value)
                {
                    _isInEquipmentCraftMode = value;
                    OnPropertyChanged(nameof(IsInEquipmentCraftMode));
                    OnPropertyChanged(nameof(IsMaterialCraftBarVisible));
                    // 难度柱显隐由模式控制（与是否选中装备无关）；进入模式即初始化技能值与提示
                    OnPropertyChanged(nameof(IsEquipmentDifficultyVisible));
                    if (value)
                    {
                        Hero heroForBar = RecastLogic.GetCurrentCraftingHero() ?? Hero.MainHero;
                        _equipmentSkillValue = EquipmentQualityCalculator.GetCraftingSkill(heroForBar);
                        _equipmentDifficulty = 0;
                        _equipmentDifficultyText = ModText.Equip_NoSelection;
                        OnPropertyChanged(nameof(EquipmentSkillValue));
                        OnPropertyChanged(nameof(EquipmentSkillValueText));
                        OnPropertyChanged(nameof(IsEquipmentSkillMax));
                        OnPropertyChanged(nameof(EquipmentDifficulty));
                        OnPropertyChanged(nameof(EquipmentDifficultyText));
                    }
                    ViewModel.OnPropertyChanged(nameof(CraftingVM.MainActionText));
                    RefreshMainAction();
                }
            }
        }

        #region 装备制作功能
        private MBBindingList<EquipmentCraftItemVM> _equipmentCraftList;
        private EquipmentCraftItemVM _selectedEquipmentCraftItem;

        // 装备制作列表静态投影缓存：物品定义在一个存档内不变，名称/价格/主属性只反射计算一次；
        // 换存档/读档时 Campaign.Current 变为新对象，缓存自动失效重建。
        private static List<EquipmentCraftInfo> _equipmentInfoCache;
        private static Campaign _equipmentInfoCachedCampaign;

        /// <summary>
        /// 可制作装备列表
        /// </summary>
        [DataSourceProperty]
        public MBBindingList<EquipmentCraftItemVM> EquipmentCraftList
        {
            get => _equipmentCraftList;
            set
            {
                if (_equipmentCraftList != value)
                {
                    _equipmentCraftList = value;
                    OnPropertyChanged(nameof(EquipmentCraftList));
                }
            }
        }

        #region 装备种类选择弹窗
        private MBBindingList<EquipmentCategoryVM> _equipmentCategories;
        private EquipmentCategoryVM _selectedEquipmentCategory;
        private bool _isEquipmentCategoryPopupVisible;

        /// <summary>
        /// **当前选中种类的 id**（唯一真源，2026-09-23 修复"选中项跳回第一个头盔"时引入）。
        ///
        /// ⚠️ 为什么不能只靠 `_selectedEquipmentCategory` 这个 VM 引用：
        /// `InitializeEquipmentCategories()` 每次都会 `Clear()` 并**新建** VM
        /// ⇒ 旧 VM 永远不在新列表里 ⇒ 用对象身份判断必然判定为"已失效"⇒ 回落默认头盔。
        /// 字符串 id 跨重建稳定，所以用它记账；VM 只当"当前展示用的那个对象"。
        /// </summary>
        private string _selectedCategoryId = "HeadArmor";

        /// <summary>
        /// 装备种类列表（供弹窗网格绑定）
        /// </summary>
        [DataSourceProperty]
        public MBBindingList<EquipmentCategoryVM> EquipmentCategories
        {
            get => _equipmentCategories;
            set
            {
                if (_equipmentCategories != value)
                {
                    _equipmentCategories = value;
                    OnPropertyChanged(nameof(EquipmentCategories));
                }
            }
        }

        /// <summary>
        /// 当前选中的装备种类
        /// </summary>
        [DataSourceProperty]
        public EquipmentCategoryVM SelectedEquipmentCategoryVM
        {
            get => _selectedEquipmentCategory;
            set
            {
                if (_selectedEquipmentCategory != value)
                {
                    _selectedEquipmentCategory = value;
                    // ⚠️ 同步记下 id：种类列表会被整体重建（VM 换新），id 才是跨重建稳定的那一个
                    if (value != null) _selectedCategoryId = value.CategoryId;
                    OnPropertyChanged(nameof(SelectedEquipmentCategoryVM));
                    OnPropertyChanged(nameof(SelectedCategoryName));
                    RefreshEquipmentCraftList();
                }
            }
        }

        /// <summary>
        /// 当前选中种类名称（供面板按钮显示）
        /// </summary>
        [DataSourceProperty]
        public string SelectedCategoryName =>
            _selectedEquipmentCategory != null ? _selectedEquipmentCategory.Name : ModText.Equip_AllCategories;

        /// <summary>
        /// 装备种类选择弹窗显隐性
        /// </summary>
        [DataSourceProperty]
        public bool IsEquipmentCategoryPopupVisible
        {
            get => _isEquipmentCategoryPopupVisible;
            set
            {
                if (_isEquipmentCategoryPopupVisible != value)
                {
                    _isEquipmentCategoryPopupVisible = value;
                    OnPropertyChanged(nameof(IsEquipmentCategoryPopupVisible));
                }
            }
        }

        /// <summary>
        /// 打开装备种类选择弹窗
        /// </summary>
        [DataSourceMethod]
        public void ExecuteOpenEquipmentCategoryPopup()
        {
            InitializeEquipmentCategories();
            IsEquipmentCategoryPopupVisible = true;
        }

        /// <summary>
        /// 关闭装备种类选择弹窗
        /// </summary>
        [DataSourceMethod]
        public void ExecuteCloseEquipmentCategoryPopup()
        {
            IsEquipmentCategoryPopupVisible = false;
        }

        /// <summary>
        /// 选择装备种类（由弹窗中的卡片调用）
        /// </summary>
        public void SelectEquipmentCategory(EquipmentCategoryVM category)
        {
            if (category == null) return;
            // 更新所有卡片的选中状态
            if (_equipmentCategories != null)
            {
                foreach (var cat in _equipmentCategories)
                {
                    cat.IsSelected = (cat == category);
                }
            }
            SelectedEquipmentCategoryVM = category;
            IsEquipmentCategoryPopupVisible = false;
            DebugLog.Info($"[SmithMod][装备制作] 选择种类: {category.Name}");
        }

        /// <summary>
        /// 装备制作是否显示「旗帜」与「杂项」两个种类
        /// （MCM →「锻造辅助」→「装备制作·旗帜与杂项种类」，**默认关闭 = 默认隐藏**）。
        ///
        /// ⚠️ 读设置失败时**按"隐藏"处理**（= 跟随默认值）：这里不是"功能莫名消失"的场景
        ///    （隐藏本来就是默认形态），保守地退回默认比"意外多出两个种类"更稳；失败留一行日志（不静默）。
        /// </summary>
        private static bool IsBannerAndMiscCategoryShown()
        {
            try { return SmithModuleSwitches.EquipmentCraftEnabled && SmithModSettings.Instance.ShowBannerAndMiscCategories; }
            catch (Exception ex)
            {
                DebugLog.Warn("[SmithMod][装备制作] 读取「旗帜与杂项种类」开关失败，本次按默认（隐藏）处理: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 初始化装备种类列表（**默认 9 个种类**：5 部位盔甲 + 弓弩 + 箭矢弩矢 + 盾牌 + 马铠；
        /// MCM「装备制作·旗帜与杂项种类」开启后为 **11 个**，多出「旗帜」与「杂项」）
        /// </summary>
        private void InitializeEquipmentCategories()
        {
            if (_equipmentCategories == null)
                _equipmentCategories = new MBBindingList<EquipmentCategoryVM>();
            else
                _equipmentCategories.Clear();

            // 5个部位盔甲
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_HeadArmor, "HeadArmor", ""));
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_BodyArmor, "BodyArmor", ""));
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_LegArmor, "LegArmor", ""));
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_HandArmor, "HandArmor", ""));
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_Cape, "Cape", ""));
            // 弓弩
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_Bow, "Bow", ""));
            // 箭矢弩矢
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_Ammo, "Ammo", ""));
            // 盾牌
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_Shield, "Shield", ""));
            // 马铠
            _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_HorseHarness, "HorseHarness", ""));
            // ── 旗帜 / 杂项（**默认隐藏**，由 MCM「装备制作·旗帜与杂项种类」控制，2026-09-26）──────
            // ⚠️ 这两项在 2026-09 曾被摘掉过一轮；现在的语义是"**默认隐藏、开关可开**"：
            //    开关关闭（默认）⇒ 只显示 9 项；打开 ⇒ 11 项。
            // ⚠️ 列表每次打开种类弹窗都会重建（`ExecuteOpenEquipmentCategoryPopup` → 本方法）
            //    ⇒ **改开关后重开一次弹窗即生效**，不需要重启游戏。
            if (IsBannerAndMiscCategoryShown())
            {
                // 旗帜：材料 = 硬木 + 布 + 皮（`EquipmentMaterialCalculator` 的 Banner 分支）；
                //       主属性显示「旗帜等级」（`EquipmentCraftItemVM`）。
                _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_Banner, "Banner", ""));
                // 杂项：**不在以上任何种类**里的可装备物 —— 近战武器（单手/双手/长杆）、投掷武器、坐骑。
                //   ⚠️ 这一类**不支持材料制作**（`IsMaterialCraftable` 对它们返回 false）⇒ 只能第纳尔购买。
                _equipmentCategories.Add(new EquipmentCategoryVM(this, ModText.Cat_Misc, "Misc", ""));
            }

            // ── 恢复"当前选中种类"（⚠️ 2026-09-23 修复）─────────────────────────────
            // ⚠️ 旧写法用**对象身份**判断（`_equipmentCategories.Contains(_selectedEquipmentCategory)`），
            //    可本方法每次都会 `Clear()` 并**新建** VM ⇒ 旧 VM 永远不在新列表里
            //    ⇒ 每次打开种类弹窗都会"回落默认头盔"
            //    （维护者实测：选好别的种类后一去改排序/再开弹窗，选中项就跳到第一个头盔上）。
            // ⇒ 改成按 **CategoryId 字符串**记账（跨重建稳定），并把它当唯一真源。
            if (string.IsNullOrEmpty(_selectedCategoryId)) _selectedCategoryId = _equipmentCategories[0].CategoryId;

            EquipmentCategoryVM match = null;
            for (int i = 0; i < _equipmentCategories.Count; i++)
            {
                EquipmentCategoryVM cat = _equipmentCategories[i];
                bool sel = cat.CategoryId == _selectedCategoryId;
                cat.IsSelected = sel;
                if (sel) match = cat;
            }
            if (match == null)
            {
                // 原选种类已不存在（例如该种类被移除/改名、或读到的旧记账值失效）⇒ 回落默认头盔
                match = _equipmentCategories[0];
                _selectedCategoryId = match.CategoryId;
                match.IsSelected = true;
            }

            bool categoryChanged = !ReferenceEquals(_selectedEquipmentCategory, match);
            _selectedEquipmentCategory = match;
            if (categoryChanged) OnPropertyChanged(nameof(SelectedEquipmentCategoryVM));
            OnPropertyChanged(nameof(SelectedCategoryName));

            // 通知UI重新绑定列表
            OnPropertyChanged(nameof(EquipmentCategories));
        }

        /// <summary>
        /// 判断物品是否属于当前选中的装备种类
        /// </summary>
        private bool IsInSelectedCategory(ItemObject item)
        {
            if (_selectedEquipmentCategory == null) return true;
            var itemType = item.ItemType;
            switch (_selectedEquipmentCategory.CategoryId)
            {
                case "HeadArmor":
                    return itemType == ItemObject.ItemTypeEnum.HeadArmor;
                case "BodyArmor":
                    return itemType == ItemObject.ItemTypeEnum.BodyArmor;
                case "LegArmor":
                    return itemType == ItemObject.ItemTypeEnum.LegArmor;
                case "HandArmor":
                    return itemType == ItemObject.ItemTypeEnum.HandArmor;
                case "Cape":
                    return itemType == ItemObject.ItemTypeEnum.Cape;
                case "Bow":
                    return itemType == ItemObject.ItemTypeEnum.Bow
                        || itemType == ItemObject.ItemTypeEnum.Crossbow;
                case "Ammo":
                    return itemType == ItemObject.ItemTypeEnum.Arrows
                        || itemType == ItemObject.ItemTypeEnum.Bolts;
                case "Shield":
                    return itemType == ItemObject.ItemTypeEnum.Shield;
                case "HorseHarness":
                    return itemType == ItemObject.ItemTypeEnum.HorseHarness;
                case "Banner":
                    return itemType == ItemObject.ItemTypeEnum.Banner;
                case "Misc":
                    // 杂项：不在以上任何种类中的物品
                    return itemType != ItemObject.ItemTypeEnum.HeadArmor
                        && itemType != ItemObject.ItemTypeEnum.BodyArmor
                        && itemType != ItemObject.ItemTypeEnum.LegArmor
                        && itemType != ItemObject.ItemTypeEnum.HandArmor
                        && itemType != ItemObject.ItemTypeEnum.Cape
                        && itemType != ItemObject.ItemTypeEnum.Bow
                        && itemType != ItemObject.ItemTypeEnum.Crossbow
                        && itemType != ItemObject.ItemTypeEnum.Arrows
                        && itemType != ItemObject.ItemTypeEnum.Bolts
                        && itemType != ItemObject.ItemTypeEnum.Shield
                        && itemType != ItemObject.ItemTypeEnum.HorseHarness
                        && itemType != ItemObject.ItemTypeEnum.Banner;
                default:
                    return true;
            }
        }
        #endregion

        #region 排序筛选
        private int _tierFilter = -1;
        private int _priceSortMode = 0;
        /// <summary>按名字检索的关键词（空 = 不检索）。只作用于**当前种类**里已经筛出来的那一批。</summary>
        private string _equipmentNameFilter = string.Empty;
        // 初始化排序下拉框期间为true，抑制设置SelectedIndex间接触发的列表重复刷新
        private bool _isInitializingSortOptions;
        [DataSourceProperty]
        public string TierFilterText
        {
            get
            {
                if (_tierFilter == -1) return ModText.Sort_TierAll;
                return string.Format(ModText.Sort_TierValue, "T" + (_tierFilter + 1));
            }
        }
        [DataSourceProperty]
        public string PriceSortText
        {
            get
            {
                switch (_priceSortMode)
                {
                    case 1: return ModText.Sort_PriceAsc;
                    case 2: return ModText.Sort_PriceDesc;
                    case 3: return ModText.Sort_StatDesc;
                    default: return ModText.Sort_PriceDefault;
                }
            }
        }
        [DataSourceMethod]
        public void ExecuteToggleTierFilter()
        {
            InitializeEquipmentSortOptions();
        }
        [DataSourceMethod]
        public void ExecuteTogglePriceSort()
        {
            InitializeEquipmentSortOptions();
        }

        /// <summary>「按名字检索」按钮上的文字：没在检索时是提示语，检索中显示关键词。</summary>
        [DataSourceProperty]
        public string EquipmentNameSearchText
        {
            get
            {
                if (string.IsNullOrEmpty(_equipmentNameFilter)) return ModText.Equip_SearchButton;
                string shown = _equipmentNameFilter.Length > 8
                    ? _equipmentNameFilter.Substring(0, 8) + "…"
                    : _equipmentNameFilter;
                return string.Format(ModText.Equip_SearchButtonActive, shown);
            }
        }

        /// <summary>
        /// 「按名字检索」按钮入口：弹**原生文本输入弹窗**（与"改武器名 / 改家族名"同一个，不自建输入控件）。
        /// ⚠️ 输入框会**预填当前关键词** ⇒ **清空再确定 = 取消检索**，所以不需要额外的"清除"按钮。
        /// 检索只在**当前种类**里进行（与等阶筛选是叠加关系）。
        /// </summary>
        [DataSourceMethod]
        public void ExecuteSearchEquipmentByName()
        {
            try
            {
                InformationManager.ShowTextInquiry(new TextInquiryData(
                    titleText: ModText.Search_Title,
                    text: string.Format(ModText.Search_Prompt, SelectedCategoryName),
                    isAffirmativeOptionShown: true,
                    isNegativeOptionShown: true,
                    affirmativeText: ModText.Common_OK,
                    negativeText: ModText.Common_Cancel,
                    affirmativeAction: new Action<string>(ApplyEquipmentNameFilter),
                    negativeAction: null,
                    shouldInputBeObfuscated: false,
                    textCondition: new Func<string, Tuple<bool, string>>(s => new Tuple<bool, string>(true, null)),
                    soundEventPath: "",
                    defaultInputText: _equipmentNameFilter ?? string.Empty
                ), false, false);
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][装备制作] 弹出名字检索框异常: {ex.Message}\n{ex.StackTrace}");
                InformationManager.DisplayMessage(new InformationMessage(ModText.Search_OpenFailed + ex.Message, Colors.Red));
            }
        }

        /// <summary>应用名字检索关键词并刷新列表（空串 = 取消检索）。</summary>
        private void ApplyEquipmentNameFilter(string keyword)
        {
            try
            {
                string next = keyword == null ? string.Empty : keyword.Trim();
                if (next == _equipmentNameFilter) return;

                _equipmentNameFilter = next;
                OnPropertyChanged(nameof(EquipmentNameSearchText));
                RefreshEquipmentCraftList();

                int count = _equipmentCraftList == null ? 0 : _equipmentCraftList.Count;

                // 局内给一行反馈（用原生消息，不自建 UI 控件）
                if (string.IsNullOrEmpty(next))
                {
                    InformationManager.DisplayMessage(
                        new InformationMessage(string.Format(ModText.Search_Cancelled, count), Colors.Green));
                }
                else if (count == 0)
                {
                    InformationManager.DisplayMessage(
                        new InformationMessage(string.Format(ModText.Search_NoMatch, SelectedCategoryName, next), Colors.Yellow));
                }
                else
                {
                    InformationManager.DisplayMessage(
                        new InformationMessage(string.Format(ModText.Search_Applied, next, count), Colors.Green));
                }

                DebugLog.Info($"[SmithMod][装备制作] 名字检索已应用: 「{next}」⇒ 列表 {count} 件");
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][装备制作] 应用名字检索异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>物品名是否含关键词（不区分大小写；用缓存投影里的本地化名字，不做重复反射）。</summary>
        private static bool MatchesEquipmentName(EquipmentCraftInfo info, string keyword)
        {
            try
            {
                if (info == null || string.IsNullOrEmpty(info.Name)) return false;
                return info.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch
            {
                return false;
            }
        }
        #endregion

        #region 原生排序下拉框
        private SelectorVM<EquipmentSortSelectorItemVM> _equipmentTierFilterOptions;
        private SelectorVM<EquipmentSortSelectorItemVM> _equipmentPriceSortOptions;

        [DataSourceProperty]
        public SelectorVM<EquipmentSortSelectorItemVM> EquipmentTierFilterOptions
        {
            get => _equipmentTierFilterOptions;
            set
            {
                if (_equipmentTierFilterOptions != value)
                {
                    _equipmentTierFilterOptions = value;
                    OnPropertyChanged(nameof(EquipmentTierFilterOptions));
                }
            }
        }

        [DataSourceProperty]
        public SelectorVM<EquipmentSortSelectorItemVM> EquipmentPriceSortOptions
        {
            get => _equipmentPriceSortOptions;
            set
            {
                if (_equipmentPriceSortOptions != value)
                {
                    _equipmentPriceSortOptions = value;
                    OnPropertyChanged(nameof(EquipmentPriceSortOptions));
                }
            }
        }

        private void InitializeEquipmentSortOptions()
        {
            _isInitializingSortOptions = true;
            // 等阶筛选下拉框
            var tierOptions = new System.Collections.Generic.List<EquipmentSortSelectorItemVM>();
            tierOptions.Add(new EquipmentSortSelectorItemVM(ModText.Sort_AllTiersOption, "tier", -1));
            for (int i = 0; i <= 5; i++)
            {
                tierOptions.Add(new EquipmentSortSelectorItemVM("T" + (i + 1), "tier", i));
            }
            int tierDefaultIndex = 0;
            for (int i = 0; i < tierOptions.Count; i++)
            {
                if (tierOptions[i].SortValue == _tierFilter)
                {
                    tierDefaultIndex = i;
                    break;
                }
            }
            _equipmentTierFilterOptions = new SelectorVM<EquipmentSortSelectorItemVM>(
                tierDefaultIndex,
                (selector) =>
                {
                    if (_isInitializingSortOptions) return;
                    if (selector == null || selector.SelectedItem == null) return;
                    _tierFilter = selector.SelectedItem.SortValue;
                    OnPropertyChanged(nameof(TierFilterText));
                    RefreshEquipmentCraftList();
                });
            foreach (var option in tierOptions)
            {
                _equipmentTierFilterOptions.ItemList.Add(option);
            }
            // 添加完选项后重新设置选中索引，触发SelectedItem更新
            _equipmentTierFilterOptions.SelectedIndex = tierDefaultIndex;

            // 价格排序下拉框
            var priceOptions = new System.Collections.Generic.List<EquipmentSortSelectorItemVM>();
            priceOptions.Add(new EquipmentSortSelectorItemVM(ModText.Sort_DefaultOption, "price", 0));
            priceOptions.Add(new EquipmentSortSelectorItemVM(ModText.Sort_StatDescOption, "price", 3));
            priceOptions.Add(new EquipmentSortSelectorItemVM(ModText.Sort_PriceAscOption, "price", 1));
            priceOptions.Add(new EquipmentSortSelectorItemVM(ModText.Sort_PriceDescOption, "price", 2));
            int priceDefaultIndex = 0;
            for (int i = 0; i < priceOptions.Count; i++)
            {
                if (priceOptions[i].SortValue == _priceSortMode)
                {
                    priceDefaultIndex = i;
                    break;
                }
            }
            _equipmentPriceSortOptions = new SelectorVM<EquipmentSortSelectorItemVM>(
                priceDefaultIndex,
                (selector) =>
                {
                    if (_isInitializingSortOptions) return;
                    if (selector == null || selector.SelectedItem == null) return;
                    _priceSortMode = selector.SelectedItem.SortValue;
                    OnPropertyChanged(nameof(PriceSortText));
                    RefreshEquipmentCraftList();
                });
            foreach (var option in priceOptions)
            {
                _equipmentPriceSortOptions.ItemList.Add(option);
            }
            // 添加完选项后重新设置选中索引，触发SelectedItem更新
            _equipmentPriceSortOptions.SelectedIndex = priceDefaultIndex;

            OnPropertyChanged(nameof(EquipmentTierFilterOptions));
            OnPropertyChanged(nameof(EquipmentPriceSortOptions));
            _isInitializingSortOptions = false;
        }

        #endregion

        /// <summary>
        /// 当前选中的装备
        /// </summary>
        [DataSourceProperty]
        public EquipmentCraftItemVM SelectedEquipmentCraftItem
        {
            get => _selectedEquipmentCraftItem;
            set
            {
                if (_selectedEquipmentCraftItem != value)
                {
                    DebugLog.Info($"[SmithMod][装备预览] SelectedEquipmentCraftItem setter被调用, value={(value == null ? "null" : value.Name)}, item={(value?.Item == null ? "null" : value.Item.StringId)}");
                    if (_selectedEquipmentCraftItem != null) _selectedEquipmentCraftItem.IsSelected = false;
                    _selectedEquipmentCraftItem = value;
                    if (_selectedEquipmentCraftItem != null) _selectedEquipmentCraftItem.IsSelected = true;
                    OnPropertyChanged(nameof(SelectedEquipmentCraftItem));
                    OnPropertyChanged(nameof(CanCraftEquipment));
                    OnPropertyChanged(nameof(HasSelectedEquipment));
                    OnPropertyChanged(nameof(SelectedEquipmentName));
                    OnPropertyChanged(nameof(SelectedEquipmentTypeText));
                    OnPropertyChanged(nameof(SelectedEquipmentPriceText));
                    OnPropertyChanged(nameof(SelectedEquipmentWeightText));
                    OnPropertyChanged(nameof(SelectedEquipmentIcon));
                    BuildEquipmentStats(value?.Item);
                    RefreshEquipmentMaterials("select");
                    RefreshMainAction();
                }
            }
        }

        /// <summary>
        /// 是否使用第纳尔定制（true=金币购买普通品质，false=消耗材料+体力锻造随机品质）
        /// </summary>
        [DataSourceProperty]
        public bool UseGoldCustomize
        {
            get => _useGoldCustomize;
            set
            {
                if (_useGoldCustomize != value)
                {
                    _useGoldCustomize = value;
                    OnPropertyChanged(nameof(UseGoldCustomize));
                    OnPropertyChanged(nameof(GoldCustomizeToggleText));
                    // 切换模式后刷新材料列表、主按钮状态、按钮文字
                    RefreshEquipmentMaterials("mode");
                    OnPropertyChanged(nameof(CanCraftEquipment));
                    OnPropertyChanged(nameof(EquipmentMainActionText));
                    OnPropertyChanged(nameof(IsMaterialMode));
                    OnPropertyChanged(nameof(IsMaterialCraftBarVisible));
                    OnPropertyChanged(nameof(IsEquipmentDifficultyVisible));
                    ViewModel.MainActionText = EquipmentMainActionText;
                    ViewModel.OnPropertyChanged(nameof(CraftingVM.MainActionText));
                    RefreshMainAction();
                }
            }
        }

        /// <summary>
        /// 切换第纳尔/材料模式（供UI开关命令绑定）
        /// </summary>
        [DataSourceMethod]
        public void ExecuteToggleGoldCustomize()
        {
            UseGoldCustomize = !UseGoldCustomize;
        }

        /// <summary>
        /// 是否为材料锻造模式
        /// </summary>
        [DataSourceProperty]
        public bool IsMaterialMode => !_useGoldCustomize;

        /// <summary>
        /// 底部需求材料栏是否可见：处于装备制作模式 且 为材料模式（非第纳尔定制）
        /// </summary>
        [DataSourceProperty]
        public bool IsMaterialCraftBarVisible => IsInEquipmentCraftMode;

        /// <summary>
        /// 装备制作材料需求列表
        /// </summary>
        [DataSourceProperty]
        public MBBindingList<EquipmentMaterialItemVM> EquipmentMaterialList => _equipmentMaterialList;

        /// <summary>
        /// 装备制作体力消耗文本
        /// </summary>
        [DataSourceProperty]
        public string EquipmentEnergyText
        {
            get => _equipmentEnergyText;
            set
            {
                if (_equipmentEnergyText != value)
                {
                    _equipmentEnergyText = value;
                    OnPropertyChanged(nameof(EquipmentEnergyText));
                }
            }
        }

        /// <summary>装备制作模拟难度（0~300，含物品等级与材料用量）</summary>
        [DataSourceProperty]
        public int EquipmentDifficulty => _equipmentDifficulty;

        /// <summary>难度条满量程（固定300，对齐原生）</summary>
        [DataSourceProperty]
        public int EquipmentMaxDifficulty => EquipmentQualityCalculator.MaxDifficulty;

        /// <summary>当前工匠有效锻造技能（含Perk），作为难度对照条</summary>
        [DataSourceProperty]
        public int EquipmentSkillValue => _equipmentSkillValue;

        /// <summary>难度条上方说明文本</summary>
        [DataSourceProperty]
        public string EquipmentDifficultyText => _equipmentDifficultyText;

        /// <summary>技能环旁文本（当前工匠有效锻造技能）</summary>
        [DataSourceProperty]
        public string EquipmentSkillValueText => string.Format(ModText.Equip_SkillText, _equipmentSkillValue);

        /// <summary>技能是否已满（满级隐藏技能环）</summary>
        [DataSourceProperty]
        public bool IsEquipmentSkillMax => _equipmentSkillValue >= EquipmentQualityCalculator.MaxDifficulty;

        /// <summary>自建装备难度柱可见性：处于装备制作且为材料锻造模式</summary>
        [DataSourceProperty]
        public bool IsEquipmentDifficultyVisible => IsInEquipmentCraftMode && IsMaterialMode;

        /// <summary>
        /// 装备制作主按钮文字：金币模式=制作，材料模式=锻造
        /// </summary>
        [DataSourceProperty]
        public string EquipmentMainActionText => _useGoldCustomize ? ModText.Equip_MainActionGold : ModText.Equip_MainActionMaterial;

        /// <summary>
        /// 第纳尔定制开关按钮文字
        /// </summary>
        [DataSourceProperty]
        public string GoldCustomizeToggleText => _useGoldCustomize ? ModText.Equip_GoldToggleOn : ModText.Equip_GoldToggleOff;

        /// <summary>
        /// 当前装备制作需要的体力（材料模式）
        /// </summary>
        private int GetEquipmentEnergyCost(ItemObject item)
        {
            if (item == null) return 0;
            try
            {
                var hero = RecastLogic.GetCurrentCraftingHero() ?? Hero.MainHero;
                return Campaign.Current.Models.SmithingModel.GetEnergyCostForSmithing(item, hero);
            }
            catch
            {
                return 10 + 5 * (int)item.Tier;
            }
        }

        /// <summary>
        /// 玩家当前剩余锻造体力
        /// </summary>
        private int GetCurrentEnergy()
        {
            try
            {
                var behavior = Campaign.Current.GetCampaignBehavior<ICraftingCampaignBehavior>();
                var hero = RecastLogic.GetCurrentCraftingHero() ?? Hero.MainHero;
                return behavior?.GetHeroCraftingStamina(hero) ?? 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// 刷新选中装备的材料需求列表与体力文本
        /// </summary>
        /// <param name="source">触发来源标记（仅用于诊断日志）：select/mode/crafted/enter/tick</param>
        public void RefreshEquipmentMaterials(string source = "other")
        {
            _equipmentMaterialList.Clear();
            _currentMaterialReqs = null;
            EquipmentEnergyText = "";

            var selected = SelectedEquipmentCraftItem?.Item;
            var roster = MobileParty.MainParty?.ItemRoster;

            // 材料模式且选中装备：计算全部需求（含金属，保留用于扣材料与可用性判定）
            List<EquipmentMaterialRequirement> fullReqs = null;
            if (selected != null && !_useGoldCustomize)
            {
                fullReqs = EquipmentMaterialCalculator.CalculateRequirementsWithStock(selected);
                _currentMaterialReqs = fullReqs;
            }

            // 底部材料栏：固定显示我们新增的贸易品材料（原生金属/木/炭复用原生材料栏，不重复）
            foreach (var mat in EquipmentMaterialCalculator.GetAddedCraftMaterials())
            {
                int required = 0;
                if (fullReqs != null)
                {
                    foreach (var r in fullReqs)
                    {
                        if (r.Item != null && r.Item.StringId == mat.StringId)
                        {
                            required += r.RequiredAmount;
                        }
                    }
                }
                int stock = roster?.GetItemNumber(mat) ?? 0;
                _equipmentMaterialList.Add(new EquipmentMaterialItemVM(mat, required, stock));
            }

            // 诊断探针：记录本次刷新的四样材料库存快照（受「界面交互诊断输出」控制，默认零开销）
            MaterialBarProbe.LogRefresh(source, selected, _useGoldCustomize);

            // 同步原生底部金属材料栏的本次消耗负数（内部已处理空选/金币模式清零）
            SyncNativeMaterialCosts();

            if (selected == null || _useGoldCustomize)
            {
                return;
            }

            // 体力需求
            int energyCost = GetEquipmentEnergyCost(selected);
            int currentEnergy = GetCurrentEnergy();
            EquipmentEnergyText = string.Format(ModText.Equip_EnergyText, currentEnergy, energyCost);

            // 难度条：统一模拟难度（物品等级+材料用量）与当前工匠有效锻造技能
            Hero craftHeroForDiff = RecastLogic.GetCurrentCraftingHero() ?? Hero.MainHero;
            _equipmentDifficulty = EquipmentQualityCalculator.GetSimulatedDifficulty(selected);
            _equipmentSkillValue = EquipmentQualityCalculator.GetCraftingSkill(craftHeroForDiff);
            _equipmentDifficultyText = string.Format(ModText.Equip_DifficultyText, _equipmentDifficulty, EquipmentQualityCalculator.MaxDifficulty, _equipmentSkillValue);
            OnPropertyChanged(nameof(EquipmentDifficulty));
            OnPropertyChanged(nameof(EquipmentSkillValue));
            OnPropertyChanged(nameof(EquipmentDifficultyText));
            OnPropertyChanged(nameof(EquipmentSkillValueText));
            OnPropertyChanged(nameof(IsEquipmentSkillMax));
            OnPropertyChanged(nameof(IsEquipmentDifficultyVisible));

            OnPropertyChanged(nameof(CanCraftEquipment));
            RefreshMainAction();
        }

        /// <summary>
        /// 把当前装备制作的材料消耗（金属/硬木/木炭等原生材料）同步到原生底部材料栏
        /// PlayerCurrentMaterials，使其上方实时显示本次消耗负数；新增贸易品由自定义材料栏显示。
        /// </summary>
        public void SyncNativeMaterialCosts()
        {
            try
            {
                // 非装备制作模式：完全不干预原生材料栏（保留锻造/熔炼/精炼原生消耗显示）
                if (!IsInEquipmentCraftMode) return;

                var mats = ViewModel?.PlayerCurrentMaterials;
                if (mats == null) return;

                // 装备制作模式下先清零原生按武器设计算出的变化量（此模式下无意义）
                // 同时用背包实时库存刷新持有数 ResourceAmount，保证制作消耗后下方数量跟随更新
                var stockRoster = MobileParty.MainParty != null ? MobileParty.MainParty.ItemRoster : null;
                foreach (var m in mats)
                {
                    m.ResourceChangeAmount = 0;
                    if (m.ResourceItem != null && stockRoster != null)
                    {
                        m.ResourceAmount = stockRoster.GetItemNumber(m.ResourceItem);
                    }
                }

                if (UseGoldCustomize) return;

                var selected = SelectedEquipmentCraftItem?.Item;
                if (selected == null) return;

                var reqs = EquipmentMaterialCalculator.CalculateRequirementsWithStock(selected);
                foreach (var req in reqs)
                {
                    if (req.Item == null) continue;
                    foreach (var m in mats)
                    {
                        if (m.ResourceItem != null && m.ResourceItem.StringId == req.Item.StringId)
                        {
                            m.ResourceChangeAmount -= req.RequiredAmount;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // 同步失败不影响主流程
            }
        }

        /// <summary>
        /// 重算主按钮可用性与悬浮提示。
        /// 重铸/装备制作模式：可用性由我方权威决定，直接写入并通知，不调用原生 RefreshEnableMainAction——
        /// 切到我方模式时是用反射 setter 关闭原生模式标志的，原生方法内部能量/材料/WeaponDesign
        /// 状态可能仍停留在上一个“不可用模式”，调用它反而会把我方按钮错误压成不可用。
        /// 原生锻造/熔炼/精炼模式：照常调用原生重算。
        /// </summary>
        private void RefreshMainAction()
        {
            try
            {
                if (IsInRecastMode)
                {
                    ViewModel.IsMainActionEnabled = IsRecastMainActionEnabled;
                    return;
                }
                if (IsInEquipmentCraftMode)
                {
                    bool handled;
                    bool enabled;
                    string reason;
                    GetEquipmentActionState(out handled, out enabled, out reason);
                    ViewModel.IsMainActionEnabled = enabled;
                    if (ViewModel.MainActionHint != null)
                    {
                        if (enabled || string.IsNullOrEmpty(reason))
                        {
                            ViewModel.MainActionHint = new BasicTooltipViewModel();
                        }
                        else
                        {
                            string captured = reason;
                            ViewModel.MainActionHint = new BasicTooltipViewModel(() => captured);
                        }
                    }
                    return;
                }
            }
            catch
            {
                try { ViewModel.OnPropertyChanged(nameof(CraftingVM.IsMainActionEnabled)); } catch { }
                return;
            }
            // 原生模式：调用原生私有方法完整重算
            try
            {
                if (_refreshEnableMainActionMethod == null)
                {
                    _refreshEnableMainActionMethod = typeof(CraftingVM).GetMethod("RefreshEnableMainAction",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                }
                if (_refreshEnableMainActionMethod != null)
                {
                    _refreshEnableMainActionMethod.Invoke(ViewModel, null);
                    return;
                }
            }
            catch
            {
            }
            ViewModel.OnPropertyChanged(nameof(CraftingVM.IsMainActionEnabled));
        }

        /// <summary>
        /// 计算装备制作主按钮状态与不可用原因。handled=false 表示非装备制作模式，交由原生处理。
        /// </summary>
        public void GetEquipmentActionState(out bool handled, out bool enabled, out string reason)
        {
            handled = false;
            enabled = false;
            reason = null;
            if (!IsInEquipmentCraftMode)
            {
                return;
            }
            handled = true;
            if (SelectedEquipmentCraftItem == null || Hero.MainHero == null)
            {
                enabled = false;
                reason = ModText.UI_EquipNoItem;
                return;
            }
            if (_useGoldCustomize)
            {
                if (Hero.MainHero.Gold >= SelectedEquipmentCraftItem.Price)
                {
                    enabled = true;
                }
                else
                {
                    enabled = false;
                    reason = ModText.UI_EquipNotEnoughGold;
                }
                return;
            }
            ItemObject craftItem = SelectedEquipmentCraftItem.Item;
            if (!EquipmentMaterialCalculator.IsMaterialCraftable(craftItem))
            {
                enabled = false;
                reason = ModText.UI_EquipGoldOnly;
                return;
            }
            bool cheatNoMaterial = false;
            bool cheatNoEnergy = false;
            try { cheatNoMaterial = SmithModSettings.Instance != null && SmithModSettings.Instance.CheatNoMaterialCost; } catch { }
            try { cheatNoEnergy = SmithModSettings.Instance != null && SmithModSettings.Instance.CheatNoStaminaCost; } catch { }
            if (!cheatNoMaterial && (_currentMaterialReqs == null || !EquipmentMaterialCalculator.HasAllMaterials(_currentMaterialReqs)))
            {
                enabled = false;
                reason = ModText.UI_EquipNotEnoughMaterial;
                return;
            }
            if (!cheatNoEnergy && GetCurrentEnergy() < GetEquipmentEnergyCost(craftItem))
            {
                enabled = false;
                reason = ModText.UI_EquipNotEnoughEnergy;
                return;
            }
            enabled = true;
            reason = null;
        }

        /// <summary>
        /// 是否可以制作：金币模式看金币，材料模式看材料+体力
        /// </summary>
        [DataSourceProperty]
        public bool CanCraftEquipment
        {
            get
            {
                if (SelectedEquipmentCraftItem == null || Hero.MainHero == null) return false;
                if (_useGoldCustomize)
                {
                    return Hero.MainHero.Gold >= SelectedEquipmentCraftItem.Price;
                }
                // 杂项等不可材料制作的类型，材料模式下禁止（只能第纳尔购买）
                if (!EquipmentMaterialCalculator.IsMaterialCraftable(SelectedEquipmentCraftItem.Item)) return false;

                // 材料模式：材料齐全 + 体力足够（作弊开关开启时跳过对应检查）
                bool cheatNoMaterial = false;
                bool cheatNoEnergy = false;
                try { cheatNoMaterial = SmithModSettings.Instance?.CheatNoMaterialCost == true; } catch { }
                try { cheatNoEnergy = SmithModSettings.Instance?.CheatNoStaminaCost == true; } catch { }
                if (!cheatNoMaterial)
                {
                    if (_currentMaterialReqs == null || !EquipmentMaterialCalculator.HasAllMaterials(_currentMaterialReqs))
                        return false;
                }
                if (!cheatNoEnergy)
                {
                    var item = SelectedEquipmentCraftItem.Item;
                    if (GetCurrentEnergy() < GetEquipmentEnergyCost(item)) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// 选中装备的图标（用于装备预览图）
        /// </summary>
        [DataSourceProperty]
        public ItemImageIdentifierVM SelectedEquipmentIcon =>
            SelectedEquipmentCraftItem?.Icon;

        #region 装备属性展示
        private MBBindingList<EquipmentStatVM> _selectedEquipmentStats = new MBBindingList<EquipmentStatVM>();
        [DataSourceProperty]
        public MBBindingList<EquipmentStatVM> SelectedEquipmentStats => _selectedEquipmentStats;

        private void BuildEquipmentStats(ItemObject item)
        {
            _selectedEquipmentStats.Clear();
            if (item == null) return;
            try
            {
                // 通用属性
                _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Price, GetItemPrice(item) + " " + ModText.Common_Denars));
                _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Weight, item.Weight.ToString("F1")));
                _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Tier, item.Tier.ToString()));

                var itemType = item.ItemType;

                // 武器属性（单手/双手/长杆）
                if (item.WeaponComponent != null && item.WeaponComponent.Weapons.Count > 0 &&
                    (itemType == ItemObject.ItemTypeEnum.OneHandedWeapon ||
                     itemType == ItemObject.ItemTypeEnum.TwoHandedWeapon ||
                     itemType == ItemObject.ItemTypeEnum.Polearm))
                {
                    var w = item.WeaponComponent.Weapons[0];
                    // 伤害（含类型）
                    var dmgProp = w.GetType().GetProperty("Damage");
                    var dmgTypeProp = w.GetType().GetProperty("DamageType");
                    if (dmgProp != null)
                    {
                        string dmgText = dmgProp.GetValue(w).ToString();
                        if (dmgTypeProp != null) dmgText += " (" + dmgTypeProp.GetValue(w) + ")";
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Damage, dmgText));
                    }
                    // 挥击速度
                    var swingSpeedProp = w.GetType().GetProperty("SwingSpeed");
                    if (swingSpeedProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_SwingSpeed, swingSpeedProp.GetValue(w).ToString()));
                    // 戳击速度
                    var thrustSpeedProp = w.GetType().GetProperty("ThrustSpeed");
                    if (thrustSpeedProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_ThrustSpeed, thrustSpeedProp.GetValue(w).ToString()));
                    // 长度
                    var lenProp = w.GetType().GetProperty("WeaponLength");
                    if (lenProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_WeaponLength, lenProp.GetValue(w).ToString()));
                    // 操控性
                    var handlingProp = w.GetType().GetProperty("Handling");
                    if (handlingProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Handling, handlingProp.GetValue(w).ToString()));
                }

                // 弓弩属性
                if (item.WeaponComponent != null && item.WeaponComponent.Weapons.Count > 0 &&
                    (itemType == ItemObject.ItemTypeEnum.Bow || itemType == ItemObject.ItemTypeEnum.Crossbow))
                {
                    var w = item.WeaponComponent.Weapons[0];
                    var dmgProp = w.GetType().GetProperty("MissileDamage");
                    if (dmgProp == null) dmgProp = w.GetType().GetProperty("Damage");
                    if (dmgProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_MissileDamage, dmgProp.GetValue(w).ToString()));
                    var speedProp = w.GetType().GetProperty("MissileSpeed");
                    if (speedProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_MissileSpeed, speedProp.GetValue(w).ToString()));
                    var accuracyProp = w.GetType().GetProperty("Accuracy");
                    if (accuracyProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Accuracy, accuracyProp.GetValue(w).ToString()));
                    var ammoProp = w.GetType().GetProperty("MaxDataValue");
                    if (ammoProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Ammo, ammoProp.GetValue(w).ToString()));
                }

                // 箭矢/弩矢属性
                if (itemType == ItemObject.ItemTypeEnum.Arrows || itemType == ItemObject.ItemTypeEnum.Bolts)
                {
                    if (item.WeaponComponent != null && item.WeaponComponent.Weapons.Count > 0)
                    {
                        var w = item.WeaponComponent.Weapons[0];
                        var dmgProp = w.GetType().GetProperty("MissileDamage");
                        if (dmgProp != null)
                            _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Damage, dmgProp.GetValue(w).ToString()));
                    }
                    var stackProp = item.GetType().GetProperty("StackCount");
                    if (stackProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_StackCount, stackProp.GetValue(item).ToString()));
                }

                // 护甲属性
                if (item.ArmorComponent != null)
                {
                    var armor = item.ArmorComponent;
                    var headProp = armor.GetType().GetProperty("HeadArmor");
                    if (headProp != null && (int)headProp.GetValue(armor) > 0)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_HeadArmor, headProp.GetValue(armor).ToString()));
                    var bodyProp = armor.GetType().GetProperty("BodyArmor");
                    if (bodyProp != null && (int)bodyProp.GetValue(armor) > 0)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_BodyArmor, bodyProp.GetValue(armor).ToString()));
                    var legProp = armor.GetType().GetProperty("LegArmor");
                    if (legProp != null && (int)legProp.GetValue(armor) > 0)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_LegArmor, legProp.GetValue(armor).ToString()));
                    var armProp = armor.GetType().GetProperty("ArmArmor");
                    if (armProp != null && (int)armProp.GetValue(armor) > 0)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_ArmArmor, armProp.GetValue(armor).ToString()));
                    // 移动速度惩罚
                    var speedPenaltyProp = armor.GetType().GetProperty("SpeedPenalty");
                    if (speedPenaltyProp != null)
                        _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_SpeedPenalty, speedPenaltyProp.GetValue(armor).ToString()));
                }

                // 盾牌属性
                if (itemType == ItemObject.ItemTypeEnum.Shield)
                {
                    if (item.WeaponComponent != null && item.WeaponComponent.Weapons.Count > 0)
                    {
                        var w = item.WeaponComponent.Weapons[0];
                        // 盾牌生命值（耐久）
                        var hpProp = w.GetType().GetProperty("MaxDataValue");
                        if (hpProp != null)
                            _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_HitPoints, hpProp.GetValue(w).ToString()));
                        // 盾牌护甲值
                        var armorProp = w.GetType().GetProperty("BodyArmor");
                        if (armorProp != null)
                            _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_ArmorValue, armorProp.GetValue(w).ToString()));
                        // 抗击打（操控性）
                        var handlingProp = w.GetType().GetProperty("Handling");
                        if (handlingProp != null)
                            _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_Resistance, handlingProp.GetValue(w).ToString()));
                    }
                }

                // 旗帜特殊效果
                if (item.HasBannerComponent && item.BannerComponent != null)
                {
                    var banner = item.BannerComponent;
                    _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_BannerLevel, banner.BannerLevel.ToString()));
                    if (banner.BannerEffect != null)
                    {
                        if (banner.BannerEffect.Name != null)
                            _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_BannerEffect, banner.BannerEffect.Name.ToString()));
                        if (banner.BannerEffect.Description != null)
                            _selectedEquipmentStats.Add(new EquipmentStatVM(ModText.Stat_EffectDesc, banner.BannerEffect.Description.ToString()));
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][装备制作] 构建属性异常: " + ex.Message);
            }
        }

        private int GetItemPrice(ItemObject item)
        {
            try
            {
                var prop = typeof(ItemObject).GetProperty("Price");
                if (prop != null) return (int)prop.GetValue(item);
                return item.Value;
            }
            catch { return item.Value; }
        }
        #endregion

        #region 选中装备详情面板属性
        [DataSourceProperty]
        public bool HasSelectedEquipment => SelectedEquipmentCraftItem != null;

        [DataSourceProperty]
        public string SelectedEquipmentName =>
            SelectedEquipmentCraftItem != null ? SelectedEquipmentCraftItem.Name : "";

        [DataSourceProperty]
        public string SelectedEquipmentTypeText
        {
            get
            {
                if (SelectedEquipmentCraftItem == null) return "";
                var itemType = SelectedEquipmentCraftItem.Item.ItemType;
                switch (itemType)
                {
                    case ItemObject.ItemTypeEnum.OneHandedWeapon: return ModText.Type_OneHanded;
                    case ItemObject.ItemTypeEnum.TwoHandedWeapon: return ModText.Type_TwoHanded;
                    case ItemObject.ItemTypeEnum.Polearm: return ModText.Type_Polearm;
                    case ItemObject.ItemTypeEnum.Bow: return ModText.Type_Bow;
                    case ItemObject.ItemTypeEnum.Crossbow: return ModText.Type_Crossbow;
                    case ItemObject.ItemTypeEnum.Arrows: return ModText.Type_Arrows;
                    case ItemObject.ItemTypeEnum.Bolts: return ModText.Type_Bolts;
                    case ItemObject.ItemTypeEnum.Shield: return ModText.Cat_Shield;
                    case ItemObject.ItemTypeEnum.HeadArmor: return ModText.Cat_HeadArmor;
                    case ItemObject.ItemTypeEnum.BodyArmor: return ModText.Cat_BodyArmor;
                    case ItemObject.ItemTypeEnum.LegArmor: return ModText.Cat_LegArmor;
                    case ItemObject.ItemTypeEnum.HandArmor: return ModText.Cat_HandArmor;
                    case ItemObject.ItemTypeEnum.Cape: return ModText.Cat_Cape;
                    case ItemObject.ItemTypeEnum.Horse: return ModText.Type_Horse;
                    case ItemObject.ItemTypeEnum.HorseHarness: return ModText.Type_HorseHarness;
                    case ItemObject.ItemTypeEnum.Banner: return ModText.Cat_Banner;
                    case ItemObject.ItemTypeEnum.Thrown: return ModText.Type_Thrown;
                    default: return itemType.ToString();
                }
            }
        }

        [DataSourceProperty]
        public string SelectedEquipmentPriceText =>
            SelectedEquipmentCraftItem != null ? string.Format(ModText.Recast_CostText, SelectedEquipmentCraftItem.Price) : "";

        [DataSourceProperty]
        public string SelectedEquipmentWeightText
        {
            get
            {
                if (SelectedEquipmentCraftItem == null) return "";
                try
                {
                    var weightProp = SelectedEquipmentCraftItem.Item.GetType().GetProperty("Weight");
                    if (weightProp != null)
                    {
                        var weight = weightProp.GetValue(SelectedEquipmentCraftItem.Item);
                        return string.Format(ModText.Equip_WeightText, weight);
                    }
                }
                catch { }
                return "";
            }
        }
        #endregion

        /// <summary>
        /// 选中装备
        /// </summary>
        public void SelectEquipmentCraftItem(EquipmentCraftItemVM item)
        {
            SelectedEquipmentCraftItem = item;
        }

        /// <summary>
        /// 刷新装备列表，遍历游戏中所有可装备物品
        /// </summary>
        /// <summary>
        /// 确保装备投影缓存已按当前存档构建。物品定义在一个存档内不变，
        /// 反射读取主属性/价格、本地化名称等重活只做一次；换存档/读档时
        /// Campaign.Current 变为新对象，缓存自动失效重建，避免引用旧档物品。
        /// </summary>
        private static List<EquipmentCraftInfo> EnsureEquipmentInfoCache()
        {
            Campaign cam = Campaign.Current;
            if (_equipmentInfoCache != null && ReferenceEquals(cam, _equipmentInfoCachedCampaign))
                return _equipmentInfoCache;

            var cache = new List<EquipmentCraftInfo>();
            if (cam != null && MBObjectManager.Instance != null)
            {
                var all = MBObjectManager.Instance.GetObjectTypeList<ItemObject>();
                foreach (var item in all)
                {
                    if (item == null) continue;
                    if (!IsEquippableItem(item)) continue;
                    if (item.IsCraftedWeapon) continue; // 排除玩家锻造武器
                    // ⚠️ **排除"我们自己造的独立实例"**（维护者 2026-09-23 实测：池子被污染成
                    //    一堆"同名同模板、不同 id、没有词条"的重复项）。原因见
                    //    `AffixIndependentItemFactory.IsOurRuntimeItem` 的说明：
                    //    它们为了读档存活必须注册进 `MBObjectManager`，于是会被这里的全量枚举看到。
                    if (AffixHookProxy.IsOurRuntimeItem(item)) continue;
                    cache.Add(EquipmentCraftItemVM.BuildInfo(item));
                }
            }
            _equipmentInfoCache = cache;
            _equipmentInfoCachedCampaign = cam;
            DebugLog.Info($"[SmithMod][装备制作] 构建装备投影缓存，共 {cache.Count} 件");
            return cache;
        }

        public void RefreshEquipmentCraftList()
        {
            if (_equipmentCraftList == null)
                _equipmentCraftList = new MBBindingList<EquipmentCraftItemVM>();
            else
                _equipmentCraftList.Clear();

            SelectedEquipmentCraftItem = null;

            try
            {
                // 缓存投影：进入/切分类/切排序都复用，不再对每件装备反射、本地化
                List<EquipmentCraftInfo> cache = EnsureEquipmentInfoCache();

                // 1) 在轻量投影层做等阶/分类筛选（仅枚举比较，开销极小）
                IEnumerable<EquipmentCraftInfo> query = cache;
                if (_tierFilter >= 0)
                    query = query.Where(info => info.Tier == _tierFilter);
                query = query.Where(info => IsInSelectedCategory(info.Item));
                // 名字检索（与「种类」「等阶」是叠加关系；关键词为空时这条不生效 ⇒ 零开销）
                if (!string.IsNullOrEmpty(_equipmentNameFilter))
                    query = query.Where(info => MatchesEquipmentName(info, _equipmentNameFilter));

                // 2) 排序也在投影层完成
                switch (_priceSortMode)
                {
                    case 1:
                        query = query.OrderBy(x => x.Price);
                        break;
                    case 2:
                        query = query.OrderByDescending(x => x.Price);
                        break;
                    case 3:
                        query = query.OrderByDescending(x => x.MainStat).ThenByDescending(x => x.Price);
                        break;
                }

                // 3) 按最终顺序一次性用快速构造填充，去掉原先排序后 Clear+再 Add 的二次遍历
                foreach (var info in query)
                    _equipmentCraftList.Add(new EquipmentCraftItemVM(this, info));

                DebugLog.Info($"[SmithMod][装备制作] 刷新装备列表，共 {_equipmentCraftList.Count} 件装备（走缓存投影）");
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][装备制作] 刷新装备列表异常: {ex.Message}\n{ex.StackTrace}");
            }

            // 通知UI重新绑定列表（直接改字段不会触发setter）
            OnPropertyChanged(nameof(EquipmentCraftList));
        }

        /// <summary>
        /// 判断物品是否可装备（武器、盔甲、弓弩、箭矢等）
        /// </summary>
        private static bool IsEquippableItem(ItemObject item)
        {
            try
            {
                var itemType = item.ItemType;
                // 可装备类型：武器、盔甲、弓弩、箭矢、盾牌、坐骑等
                return itemType == ItemObject.ItemTypeEnum.OneHandedWeapon
                    || itemType == ItemObject.ItemTypeEnum.TwoHandedWeapon
                    || itemType == ItemObject.ItemTypeEnum.Polearm
                    || itemType == ItemObject.ItemTypeEnum.Bow
                    || itemType == ItemObject.ItemTypeEnum.Crossbow
                    || itemType == ItemObject.ItemTypeEnum.Arrows
                    || itemType == ItemObject.ItemTypeEnum.Bolts
                    || itemType == ItemObject.ItemTypeEnum.Shield
                    || itemType == ItemObject.ItemTypeEnum.HeadArmor
                    || itemType == ItemObject.ItemTypeEnum.BodyArmor
                    || itemType == ItemObject.ItemTypeEnum.LegArmor
                    || itemType == ItemObject.ItemTypeEnum.HandArmor
                    || itemType == ItemObject.ItemTypeEnum.Cape
                    || itemType == ItemObject.ItemTypeEnum.Horse
                    || itemType == ItemObject.ItemTypeEnum.HorseHarness
                    || itemType == ItemObject.ItemTypeEnum.Banner
                    || itemType == ItemObject.ItemTypeEnum.Thrown;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 执行制作：消耗第纳尔，添加物品到背包
        /// </summary>
        [DataSourceMethod]
        public void ExecuteCraftEquipment()
        {
            // 未选中时主按钮本就置灰，这里仅做空保护
            if (SelectedEquipmentCraftItem == null) return;

            // ⚠️ 与 UI 同源再校验一次：原实现完全依赖按钮置灰（CanCraftEquipment），
            // 一旦门控失配（材料/金币在界面停留期间被外部改动、门控前缀异常回退原生等）就会"白送"。
            // 判定异常时保守放行（宁可放行原生既有行为，也不要把制作卡死）。
            try
            {
                if (!CanCraftEquipment)
                {
                    DebugLog.Warn("[SmithMod][装备制作] 主按钮可用性校验未通过，已阻止制作（门控与入口判定不一致）");
                    return;
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][装备制作] 主按钮可用性判定异常，放行: " + ex.Message);
            }

            var item = SelectedEquipmentCraftItem.Item;

            // ============ 模式一：第纳尔定制（金币购买，普通品质） ============
            if (_useGoldCustomize)
            {
                ExecuteCraftByGold(item);
                return;
            }

            // ============ 模式二：材料锻造（消耗材料+体力，随机品质） ============
            ExecuteCraftByMaterial(item);
        }

        /// <summary>
        /// 第纳尔定制模式：扣金币，产出普通品质装备
        /// </summary>
        private void ExecuteCraftByGold(ItemObject item)
        {
            int price = SelectedEquipmentCraftItem.Price;
            if (Hero.MainHero == null) return;

            // ⚠️ 钱不够直接拦住：原实现只判 MainHero==null 就扣钱给装备，
            // 而 Hero.Gold 的 setter 会把负数钳到 0（Hero.cs）⇒ 门控失配时会变成"金币扣光、装备照给"。
            if (Hero.MainHero.Gold < price)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Equip_GoldNotEnough, price, Hero.MainHero.Gold), Colors.Red));
                DebugLog.Warn($"[SmithMod][装备制作] 金币制作被拦截：需要 {price}，当前 {Hero.MainHero.Gold}");
                return;
            }
            try
            {
                Hero.MainHero.ChangeHeroGold(-price);
                WeaponDesignValueMixin.RefreshPlayerGold();
                // 扣费后金币可能已不足，立即重算主按钮可用状态与悬浮提示，避免钱不够按钮仍可点
                OnPropertyChanged(nameof(CanCraftEquipment));
                RefreshMainAction();

                var party = Hero.MainHero.PartyBelongedTo;
                if (party != null && party.ItemRoster != null)
                {
                    party.ItemRoster.Add(new ItemRosterElement(item, 1));
                }

                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Equip_CraftedWithGold, item.Name, price),
                    Color.FromUint(0xFF00C853)));
                DebugLog.Info($"[SmithMod][装备制作] 金币制作成功：{item.Name}，{price}金");
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Equip_CraftFailed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][装备制作] 金币制作异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 材料锻造模式：扣材料+体力，产出随机品质装备。
        /// 材料/体力是否足够由 CanCraftEquipment 控制主按钮置灰（与原生一致，不足时按钮不可点），
        /// 此处不再弹文本拦截；扣除动作尊重"不消耗材料/体力"作弊开关。
        /// </summary>
        private void ExecuteCraftByMaterial(ItemObject item)
        {
            try
            {
                // 需求（用于扣材料）
                var reqs = EquipmentMaterialCalculator.CalculateRequirementsWithStock(item);

                Hero hero = RecastLogic.GetCurrentCraftingHero() ?? Hero.MainHero;
                int energyCost = GetEquipmentEnergyCost(item);
                bool cheatNoEnergy = false;
                bool cheatNoMaterial = false;
                try { cheatNoEnergy = SmithModSettings.Instance?.CheatNoStaminaCost == true; } catch { }
                try { cheatNoMaterial = SmithModSettings.Instance?.CheatNoMaterialCost == true; } catch { }

                var behavior = Campaign.Current.GetCampaignBehavior<ICraftingCampaignBehavior>();
                int currentEnergy = behavior?.GetHeroCraftingStamina(hero) ?? 0;

                // 1. 扣除材料（作弊模式跳过）
                //    ⚠️ 必须"先扣料、再扣体力"：ConsumeAll 现在带全量预检，预检失败会返回 false 且**不扣任何材料**，
                //    此时若先扣了体力就会出现"体力没了、材料没扣、装备没出"。预检失败直接中止。
                if (!cheatNoMaterial)
                {
                    if (!EquipmentMaterialCalculator.ConsumeAll(reqs))
                    {
                        InformationManager.DisplayMessage(new InformationMessage(
                            ModText.Equip_MaterialShort, Colors.Red));
                        DebugLog.Warn("[SmithMod][装备制作] 材料预检未通过，制作中止（未扣体力/未产出）");
                        return;
                    }
                }

                // 2. 扣除体力（作弊模式跳过）
                if (!cheatNoEnergy && behavior != null)
                {
                    behavior.SetHeroCraftingStamina(hero, currentEnergy - energyCost);
                }

                // 3. 随机原生品质修饰符
                // ⚠️ 维护者 2026-09-23 定案「**原生品质词彻底不要**」⇒ 这个 modifier **不再挂到装备上**，
                //    只留着出提示语；真正挂上去的是我们的词缀 modifier（见 3.5）。
                ItemModifier modifier = EquipmentQualityCalculator.RollModifier(item, hero, out ItemQuality quality);

                // 3.5 词缀系统（**已剥离到附属 mod `SmithModAffix`**）：装备制作同样产出词缀。
                //   ⚠️ 整串（掷词缀 → 造独立实例 → 绑定 → 写特化前缀 → 取评分档位）现在由附属 mod 的
                //      **复合钩子**一次性完成 —— 那条链依赖的入口全是那边的 internal 成员
                //      （其中 `AffixBaseStats` 本工程根本造不出来）。见 `AffixCraftBridge`。
                //   ⚠️ 为什么必须**接住**返回的 modifier：它返回的正是我们注册好的 `smithmod_affix_*`；
                //      以前丢掉返回值 ⇒ 元素挂的是原生品质 modifier ⇒ `AffixWeaponStatPatch` 那 8 个 Postfix
                //      只认我们的 id，**一个都不会触发**，表现为"装备制作的护甲/弓弩/弹药只有括号、数值完全不涨"。
                //   ⭐ 附属 mod 不在位 ⇒ `TryApply` 返回 null ⇒ 本件按无词缀产出、装备照常给，
                //      SmithMod 本体功能不受影响（验收项之一）。
                ItemModifier affixModifier = null;
                int affixScoreForMessage = 0;
                AffixCraftBridge.CraftOutcome affixOutcome = AffixCraftBridge.TryApply(item, hero);
                if (affixOutcome != null && affixOutcome.Handled)
                {
                    // 用**独立实例**替换模板引用（词缀与名字都挂在它身上，原生模板一个字都不碰）
                    if (affixOutcome.FinalItem != null) item = affixOutcome.FinalItem;
                    affixModifier = affixOutcome.Modifier;
                    affixScoreForMessage = affixOutcome.Score;
                    DebugLog.Info($"[SmithMod][词缀桥] 装备制作：词缀已绑定到独立实例（{item.StringId}），"
                        + $"评分 {affixScoreForMessage}（{affixOutcome.GradeText}）");
                }
                else if (affixOutcome != null && affixOutcome.IndependentFailed)
                {
                    // ⚠️ **丙案（维护者 2026-09-23 定案）**：装备照常给，但**放弃本件词缀**。
                    //    绝不退回模板再挂词缀 —— 模板是所有同名装备共用的，那样会让词缀串号、
                    //    名字互相覆盖、背包里堆叠成一件（比"没词缀"糟得多）。
                    affixModifier = null;
                    InformationManager.DisplayMessage(new InformationMessage(
                        ModText.Equip_NoAffixInstance, Colors.Red));
                }

                // 4. 加入背包
                // ⚠️ 元素挂哪个 modifier 是"数值生不生效"的分水岭（见 3.5 的说明）：
                //    有词缀 ⇒ 挂我们的；没有（未开词缀 / 本件放弃）⇒ 退回原生品质 modifier。
                var roster = MobileParty.MainParty?.ItemRoster;
                if (roster != null)
                {
                    ItemModifier elementModifier = affixModifier != null ? affixModifier : modifier;
                    var element = new EquipmentElement(item, elementModifier);
                    roster.AddToCounts(element, 1);
                }

                // 5. 给予锻造经验：取原生自由锻造公式(0.02*物品价值)的一半，与原生同源、兼容其它Mod对SmithingModel的重写
                try
                {
                    int rawXp = Campaign.Current.Models.SmithingModel.GetSkillXpForSmithingInFreeBuildMode(item);
                    hero.AddSkillXp(DefaultSkills.Crafting, rawXp * 0.5f);
                }
                catch (Exception xpEx)
                {
                    DebugLog.Info($"[SmithMod][装备制作] 锻造经验异常: {xpEx.Message}");
                }

                // 6. 刷新材料列表/体力/金额
                RefreshEquipmentMaterials("crafted");
                WeaponDesignValueMixin.RefreshPlayerGold();
                ViewModel.RefreshValues();
                RefreshCraftingStaminaUI(); // RefreshValues 不含体力条，需 UpdateAll 同步原生铁匠体力

                // 提示语：有词缀就报评分（维护者定案"原生品质词彻底不要"，所以不再报原生品质名）
                string qualityName = affixModifier != null
                    ? string.Format(ModText.Equip_AffixQualityText, affixScoreForMessage)
                    : (modifier != null ? modifier.Name?.ToString() : ModText.Quality_Common);
                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Equip_CraftedWithMaterial, item.Name, qualityName, energyCost),
                    Color.FromUint(0xFF00C853)));
                DebugLog.Info($"[SmithMod][装备制作] 材料锻造成功：{item.Name}，"
                    + (affixModifier != null ? $"词缀评分={affixScoreForMessage}" : $"原生品质={quality}")
                    + $"，体力-{energyCost}");
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Forge_Failed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][装备制作] 材料锻造异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 反射调用原生 CraftingVM.UpdateAll()（含 UpdateCraftingStamina），
        /// 同步“选择铁匠”弹窗/界面上的原生体力条；RefreshValues 不刷新体力。
        /// </summary>
        private void RefreshCraftingStaminaUI()
        {
            try
            {
                if (_updateAllMethod == null)
                {
                    _updateAllMethod = typeof(CraftingVM).GetMethod("UpdateAll",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                }
                _updateAllMethod?.Invoke(ViewModel, null);
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][装备制作] 体力UI刷新异常: {ex.Message}");
            }
        }
        #endregion

        #region 重铸目标（NPC + 装备集）与唯一 Resolver

        /// <summary>可选重铸目标（玩家主队现有、存活且当前装备集可安全写入的 Hero）；默认主角。</summary>
        [DataSourceProperty]
        public SelectorVM<RecastTargetSelectorItemVM> RecastTargetOptions
        {
            get => _recastTargetOptions;
            set
            {
                if (_recastTargetOptions != value)
                {
                    _recastTargetOptions = value;
                    OnPropertyChanged(nameof(RecastTargetOptions));
                }
            }
        }

        [DataSourceProperty]
        public string RecastTargetName => _recastTargetHero != null && _recastTargetHero.Name != null
            ? _recastTargetHero.Name.ToString() : string.Empty;

        [DataSourceProperty]
        public bool IsBattleEquipmentSetSelected => _recastEquipmentSet == RecastEquipmentSet.Battle;

        [DataSourceProperty]
        public bool IsCivilianEquipmentSetSelected => _recastEquipmentSet == RecastEquipmentSet.Civilian;

        [DataSourceProperty]
        public bool IsStealthEquipmentSetSelected => _recastEquipmentSet == RecastEquipmentSet.Stealth;

        /// <summary>当前游戏版本是否支持潜行装备集；旧版无 Stealth API 时按钮禁用且命令拒绝。</summary>
        [DataSourceProperty]
        public bool IsStealthEquipmentSetAvailable => RecastLogic.IsEquipmentSetSupported(RecastEquipmentSet.Stealth);

        [DataSourceMethod]
        public void ExecuteSelectBattleEquipmentSet() { SelectRecastEquipmentSet(RecastEquipmentSet.Battle); }

        [DataSourceMethod]
        public void ExecuteSelectCivilianEquipmentSet() { SelectRecastEquipmentSet(RecastEquipmentSet.Civilian); }

        [DataSourceMethod]
        public void ExecuteSelectStealthEquipmentSet() { SelectRecastEquipmentSet(RecastEquipmentSet.Stealth); }

        private void SelectRecastEquipmentSet(RecastEquipmentSet set)
        {
            if (!RecastLogic.IsEquipmentSetSupported(set))
            {
                DebugLog.Warn($"[SmithMod][重铸] 当前游戏版本不支持装备集 {set}，已忽略切换（保持 {_recastEquipmentSet}）");
                NotifyRecastTargetProperties();
                return;
            }
            if (_recastEquipmentSet == set) return;
            _recastEquipmentSet = set;
            ClearRecastTransientState();
            RefreshRecastTargetOptions();
            RefreshEquipmentList();
            NotifyRecastTargetProperties();
            DebugLog.Info($"[SmithMod][重铸] 切换目标装备集: {set}");
        }

        private void NotifyRecastTargetProperties()
        {
            OnPropertyChanged(nameof(RecastTargetName));
            OnPropertyChanged(nameof(IsBattleEquipmentSetSelected));
            OnPropertyChanged(nameof(IsCivilianEquipmentSetSelected));
            OnPropertyChanged(nameof(IsStealthEquipmentSetSelected));
            OnPropertyChanged(nameof(IsStealthEquipmentSetAvailable));
        }

        private void OnRecastTargetSelected(Hero picked)
        {
            if (picked == null || ReferenceEquals(picked, _recastTargetHero)) return;

            // 下拉索引可能来自旧选项表：只接受当前候选表中仍存在、且此刻仍能通过唯一 Resolver 的英雄。
            bool inCurrentCandidates = false;
            for (int i = 0; i < _recastTargetCandidates.Count; i++)
            {
                if (ReferenceEquals(_recastTargetCandidates[i], picked)) { inCurrentCandidates = true; break; }
            }
            if (!inCurrentCandidates)
            {
                RefreshRecastTargetOptions();
                return;
            }

            RecastTarget resolved;
            if (!RecastLogic.TryResolveRecastTarget(picked, _recastEquipmentSet, out resolved))
            {
                DebugLog.Warn("[SmithMod][重铸] 所选目标已失效（离队/死亡/共享装备回退），保留当前有效目标并重建候选");
                RefreshRecastTargetOptions();
                return;
            }

            _recastTargetHero = resolved.Owner;
            ClearRecastTransientState();
            RefreshEquipmentList();
            NotifyRecastTargetProperties();
            DebugLog.Info($"[SmithMod][重铸] 切换重铸目标: {(picked.Name != null ? picked.Name.ToString() : "<null>")}");
        }

        private void RefreshRecastTargetOptions()
        {
            _isRebuildingRecastTargetOptions = true;
            try
            {
                _recastTargetCandidates.Clear();
                List<Hero> candidates = RecastLogic.GetRecastTargetCandidates(_recastEquipmentSet);
                if (candidates != null)
                    for (int i = 0; i < candidates.Count; i++) _recastTargetCandidates.Add(candidates[i]);

                int selectedIndex = -1;
                if (_recastTargetHero != null)
                {
                    for (int i = 0; i < _recastTargetCandidates.Count; i++)
                    {
                        if (ReferenceEquals(_recastTargetCandidates[i], _recastTargetHero))
                        {
                            selectedIndex = i;
                            break;
                        }
                    }
                }
                if (selectedIndex < 0 && _recastTargetCandidates.Count > 0)
                {
                    Hero mainHero = Hero.MainHero;
                    if (mainHero != null)
                    {
                        for (int i = 0; i < _recastTargetCandidates.Count; i++)
                        {
                            if (ReferenceEquals(_recastTargetCandidates[i], mainHero))
                            {
                                selectedIndex = i;
                                break;
                            }
                        }
                    }
                    if (selectedIndex < 0) selectedIndex = 0;
                    _recastTargetHero = _recastTargetCandidates[selectedIndex];
                }
                else if (_recastTargetCandidates.Count == 0)
                {
                    _recastTargetHero = null;
                }

                int initialIndex = selectedIndex < 0 ? 0 : selectedIndex;
                var options = new SelectorVM<RecastTargetSelectorItemVM>(initialIndex, selector =>
                {
                    if (_isRebuildingRecastTargetOptions) return;
                    if (selector == null || !ReferenceEquals(selector, _recastTargetOptions)) return;
                    RecastTargetSelectorItemVM pickedItem = selector.SelectedItem as RecastTargetSelectorItemVM;
                    if (pickedItem == null || pickedItem.Hero == null) return;
                    OnRecastTargetSelected(pickedItem.Hero);
                });
                for (int i = 0; i < _recastTargetCandidates.Count; i++)
                {
                    Hero h = _recastTargetCandidates[i];
                    string label = h != null && h.Name != null ? h.Name.ToString() : string.Empty;
                    options.ItemList.Add(new RecastTargetSelectorItemVM(label, h));
                }
                options.HasSingleItem = options.ItemList.Count <= 1;
                options.SelectedIndex = initialIndex;
                RecastTargetOptions = options;
                NotifyRecastTargetProperties();
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重铸] 刷新目标列表异常: {ex.Message}\n{ex.StackTrace}");
                _recastTargetCandidates.Clear();
                _recastTargetHero = null;
                RecastTargetOptions = null;
                NotifyRecastTargetProperties();
            }
            finally
            {
                _isRebuildingRecastTargetOptions = false;
            }
        }

        /// <summary>切换目标/装备集或离开模式时清理：SelectedItem、品质弹窗、待确认 MaxAll 计划。</summary>
        private void ClearRecastTransientState()
        {
            IsQualitySelectPopupVisible = false;
            QualityList.Clear();
            SelectedQualityItem = null;
            _pendingMaxAllPlan = null;
            _pendingMaxAllCost = 0;
            _pendingMaxAllTarget = default(RecastTarget);
            SelectedItem = null;
        }
        #endregion

        /// <summary>
        /// 当前选中的装备
        /// </summary>
        [DataSourceProperty]
        public RecastItemVM SelectedItem
        {
            get => _selectedItem;
            set
            {
                if (_selectedItem != value)
                {
                    if (_selectedItem != null) _selectedItem.IsSelected = false;
                    _selectedItem = value;
                    if (_selectedItem != null) _selectedItem.IsSelected = true;
                    OnPropertyChanged(nameof(SelectedItem));
                    RefreshMainAction();
                }
            }
        }

        /// <summary>
        /// 可重铸装备列表，使用原生MBBindingList，和SmeltingVM.SmeltableItemList类型完全一致
        /// </summary>
        [DataSourceProperty]
        public MBBindingList<RecastItemVM> EquipmentList { get; }

        /// <summary>
        /// 品质选择弹窗是否显示
        /// </summary>
        private bool _isQualitySelectPopupVisible;
        [DataSourceProperty]
        public bool IsQualitySelectPopupVisible
        {
            get => _isQualitySelectPopupVisible;
            set
            {
                if (_isQualitySelectPopupVisible != value)
                {
                    _isQualitySelectPopupVisible = value;
                    OnPropertyChanged(nameof(IsQualitySelectPopupVisible));
                }
            }
        }

        /// <summary>
        /// 可选品质列表
        /// </summary>
        [DataSourceProperty]
        public MBBindingList<RecastQualityItemVM> QualityList { get; }

        private RecastQualityItemVM _selectedQualityItem;
        /// <summary>
        /// 当前选中的品质
        /// </summary>
        [DataSourceProperty]
        public RecastQualityItemVM SelectedQualityItem
        {
            get => _selectedQualityItem;
            set
            {
                if (_selectedQualityItem != value)
                {
                    if (_selectedQualityItem != null) _selectedQualityItem.IsSelected = false;
                    _selectedQualityItem = value;
                    if (_selectedQualityItem != null) _selectedQualityItem.IsSelected = true;
                    OnPropertyChanged(nameof(SelectedQualityItem));
                    // 选中变化时同时刷新确认按钮可用状态
                    OnPropertyChanged(nameof(CanConfirmRecast));
                }
            }
        }

        /// <summary>
        /// 是否可以确认重铸：选中了品质且钱够
        /// </summary>
        [DataSourceProperty]
        public bool CanConfirmRecast => SelectedQualityItem != null && SelectedQualityItem.IsAffordable;

        /// <summary>
        /// 重铸模式主按钮文字
        /// </summary>
        [DataSourceProperty]
        public string RecastMainActionText => ModText.UI_Recast;

        /// <summary>
        /// 重铸模式主按钮是否可用，选中装备即可，重铸不消耗体力
        /// </summary>
        [DataSourceProperty]
        public bool IsRecastMainActionEnabled => SelectedItem != null;

        /// <summary>
        /// 玩家当前金币文本
        /// </summary>
        [DataSourceProperty]
        public string PlayerGoldText => Hero.MainHero?.Gold.ToString() ?? "0";

        /// <summary>
        /// 金额显示是否可见：开关开启且处于重铸或装备制作模式
        /// </summary>
        [DataSourceProperty]
        public bool IsPlayerGoldVisible =>
            SmithModSettings.Instance.ShowPlayerGoldInRecast
            && (IsInRecastMode || IsInEquipmentCraftMode);

        #endregion

        static RecastVMMixin()
        {
            // 缓存原生三个模式属性的setter
            _setIsInCraftingMode = typeof(CraftingVM).GetProperty(nameof(CraftingVM.IsInCraftingMode))?.GetSetMethod(true);
            _setIsInSmeltingMode = typeof(CraftingVM).GetProperty(nameof(CraftingVM.IsInSmeltingMode))?.GetSetMethod(true);
            _setIsInRefinementMode = typeof(CraftingVM).GetProperty(nameof(CraftingVM.IsInRefinementMode))?.GetSetMethod(true);

            // 自动查找ItemObject的ItemModifierGroup成员（v1.4.6可能不公开）
            _itemModifierGroupProp = typeof(ItemObject).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(p => p.PropertyType == typeof(ItemModifierGroup));
            if (_itemModifierGroupProp == null)
            {
                _itemModifierGroupField = typeof(ItemObject).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(f => f.FieldType == typeof(ItemModifierGroup));
            }

            DebugLog.Info("[SmithMod][Mixin] RecastVMMixin 反射缓存完成");
        }

        // ItemModifierGroup反射缓存
        private static readonly PropertyInfo _itemModifierGroupProp;
        private static readonly FieldInfo _itemModifierGroupField;

        public RecastVMMixin(CraftingVM vm) : base(vm)
        {
            Current = this;
            EquipmentList = new MBBindingList<RecastItemVM>();
            QualityList = new MBBindingList<RecastQualityItemVM>();
            _recastEquipmentSet = RecastEquipmentSet.Battle;
            _recastTargetHero = Hero.MainHero;
            RefreshRecastTargetOptions();
            // 显式初始化默认关闭重铸模式，避免第一次进入按钮状态错误
            IsInRecastMode = false;
            DebugLog.Info("[SmithMod][Mixin] RecastVMMixin 实例化成功，装备列表已初始化");
        }

        /// <summary>
        /// 切换到重铸模式，供顶部按钮调用
        /// </summary>
        [DataSourceMethod]
        public void ExecuteSwitchToRecast()
        {
            try
            {
                // 模块总闸：关闭时顶部入口本就不生成；这里兜住任何残留调用，
                // 避免「按钮没了但模式还进得去」（界面缓存 / 别的 mod 反射调用）。
                if (!SmithModuleSwitches.RecastEnabled)
                {
                    DebugLog.Warn("[SmithMod][模块] 重铸已关闭，忽略切入重铸模式的调用（改 MCM 后需重启游戏）");
                    return;
                }
                // 关闭其他三个模式
                _setIsInCraftingMode?.Invoke(ViewModel, new object[] { false });
                _setIsInSmeltingMode?.Invoke(ViewModel, new object[] { false });
                _setIsInRefinementMode?.Invoke(ViewModel, new object[] { false });

                // 关闭装备制作模式
                IsInEquipmentCraftMode = false;

                // 默认目标：主角 + Battle 装备集；不调用 CraftingVM.SetActiveCraftingHero，也不改原生铁匠
                _recastEquipmentSet = RecastEquipmentSet.Battle;
                _recastTargetHero = Hero.MainHero;
                ClearRecastTransientState();
                IsInRecastMode = true;
                RefreshRecastTargetOptions();
                RefreshEquipmentList();

                // 刷新WeaponDesignVM，更新自动完成订单/保存配方按钮显隐性
                ViewModel.WeaponDesign?.RefreshValues();
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_SwitchFailed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][重铸] ExecuteSwitchToRecast异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 切换到装备制作模式，供顶部按钮调用（独立面板，和重铸模式一样）
        /// </summary>
        [DataSourceMethod]
        public void ExecuteSwitchToEquipmentCraft()
        {
            try
            {
                // 模块总闸：关闭时顶部入口本就不生成；这里兜住任何残留调用。
                if (!SmithModuleSwitches.EquipmentCraftEnabled)
                {
                    DebugLog.Warn("[SmithMod][模块] 装备制作已关闭，忽略切入装备制作模式的调用（改 MCM 后需重启游戏）");
                    return;
                }
                // 先调用原生熔炼模式切换，正确隐藏原生武器3D预览
                // 性能：这一步只为隐藏预览，熔炼列表马上不可见 ⇒ 跳过这次全量刷新（实测 160ms）
                SmithMod.Patches.SmeltingRefreshListPatch.SuppressNextRefresh = true;
                try { ViewModel.ExecuteSwitchToSmelting(); }
                finally { SmithMod.Patches.SmeltingRefreshListPatch.SuppressNextRefresh = false; }
                // 立即关闭熔炼模式，隐藏熔炼界面（测试武器预览是否保持隐藏）
                _setIsInSmeltingMode?.Invoke(ViewModel, new object[] { false });

                // 关闭重铸模式并清掉重铸的选中/品质弹窗/待确认计划
                IsInRecastMode = false;
                ClearRecastTransientState();
                _recastResolveWasValid = false;

                // 开启装备制作模式
                IsInEquipmentCraftMode = true;

                // ⚠️ 维护者 2026-09-22：装备制作的传奇锻造**暂时取消** ⇒
                //    从自由锻造开着开关切过来时，这里主动退出一次（双保险）。
                //    正常路径由 `WeaponDesignVMMixin.OnRefresh` 的模式门控负责，但那条依赖
                //    `WeaponDesignVM` 的刷新时机，这里补一发更稳。
                //    `LegendaryMode.Set` 内部按值去重 ⇒ 本来就没开时不会产生日志。
                try
                {
                    AffixHookProxy.ResetLegendary("装备制作：暂不支持传奇锻造");
                }
                catch (Exception exLegendaryReset)
                {
                    DebugLog.Error("[SmithMod][传奇模式] 装备制作复位异常: " + exLegendaryReset.Message);
                }

                // 设置主按钮文字
                ViewModel.MainActionText = EquipmentMainActionText;
                ViewModel.OnPropertyChanged(nameof(CraftingVM.MainActionText));

                // 先初始化装备种类（确保默认头盔），再刷新列表
                InitializeEquipmentCategories();
                // 初始化排序下拉框
                InitializeEquipmentSortOptions();
                // 刷新装备列表
                RefreshEquipmentCraftList();

                // 每次进入默认材料锻造模式，并立即刷新材料栏（未选中装备也显示新增材料）
                UseGoldCustomize = false;
                RefreshEquipmentMaterials("enter");

                // 刷新WeaponDesignVM，更新自动完成订单/保存配方按钮显隐性
                ViewModel.WeaponDesign?.RefreshValues();

                DebugLog.Info($"[SmithMod][调试] 切到装备制作: IsInCraftingMode={ViewModel.IsInCraftingMode}, IsInEquipmentCraftMode={IsInEquipmentCraftMode}, IsInRecastMode={IsInRecastMode}, IsMainActionCrafting={IsMainActionCrafting}");
                if (ViewModel.WeaponDesign != null)
                {
                }

                DebugLog.Info("[SmithMod][装备制作] 切换到装备制作模式");
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Equip_SwitchFailed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][装备制作] ExecuteSwitchToEquipmentCraft异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 切换到其他模式时调用，退出重铸模式
        /// </summary>
        public void OnOtherModeSwitched()
        {
            if (IsInRecastMode)
            {
                IsInRecastMode = false;
                EquipmentList.Clear();
                ClearRecastTransientState();
                _recastResolveWasValid = false;
                // 主动通知原生主按钮刷新，解决时序问题导致的文字/状态不更新
                var onPropChanged = typeof(TaleWorlds.Library.ViewModel).GetMethod("OnPropertyChanged", BindingFlags.Instance | BindingFlags.NonPublic);
                onPropChanged?.Invoke(ViewModel, new object[] { nameof(CraftingVM.MainActionText) });
                onPropChanged?.Invoke(ViewModel, new object[] { nameof(CraftingVM.IsMainActionEnabled) });
            }
            if (IsInEquipmentCraftMode)
            {
                IsInEquipmentCraftMode = false;
            }

            // 刷新WeaponDesignVM，更新自动完成订单/保存配方按钮显隐性
            ViewModel.WeaponDesign?.RefreshValues();

        }

        /// <summary>
        /// 公共方法：刷新WeaponDesignVM，供Harmony Postfix调用（解决ViewModel受保护级别限制）
        /// </summary>
        public void RefreshWeaponDesign()
        {
            ViewModel.WeaponDesign?.RefreshValues();
        }

        /// <summary>
        /// 每帧检测，重铸模式下校验当前目标/候选是否仍可写（独立于原生铁匠，失效即清理并刷新）
        /// </summary>
        public static void Tick()
        {
            // 模块总闸：关闭时整段跳过；重铸目标独立于原生铁匠，只检查当前目标/装备集是否仍可写
            if (!SmithModuleSwitches.RecastEnabled) return;
            if (Current == null || !Current.IsInRecastMode) return;
            Current.CheckRecastTargetValidity();
        }

        private void CheckRecastTargetValidity()
        {
            RecastTarget target;
            bool valid = RecastLogic.TryResolveRecastTarget(_recastTargetHero, _recastEquipmentSet, out target);
            if (valid)
            {
                _recastResolveWasValid = true;
                // 当前目标仍有效时，若候选中有同伴已离队/死亡，只重建候选，不清当前选择。
                if (HasStaleRecastTargetCandidate()) RefreshRecastTargetOptions();
                return;
            }
            if (!_recastResolveWasValid) return;
            _recastResolveWasValid = false;
            ClearRecastTransientState();
            RefreshRecastTargetOptions();
            RefreshEquipmentList();
        }

        /// <summary>候选缓存中是否已有英雄不再满足 Resolver（离队/死亡/失去真实装备引用）。</summary>
        private bool HasStaleRecastTargetCandidate()
        {
            for (int i = 0; i < _recastTargetCandidates.Count; i++)
            {
                RecastTarget ignored;
                if (!RecastLogic.TryResolveRecastTarget(_recastTargetCandidates[i], _recastEquipmentSet, out ignored)) return true;
            }
            return false;
        }

        /// <summary>
        /// 按当前重铸目标（owner + 装备集）经唯一 Resolver 刷新装备列表
        /// </summary>
        public void RefreshEquipmentList()
        {
            EquipmentList.Clear();
            SelectedItem = null;

            // 列表只认唯一 Resolver 的结果（owner + set + 真实可写 Equipment），不直接读 Hero.*Equipment
            RecastTarget target;
            if (!RecastLogic.TryResolveRecastTarget(_recastTargetHero, _recastEquipmentSet, out target))
            {
                _recastResolveWasValid = false;
                ClearRecastTransientState();
                OnPropertyChanged(nameof(EquipmentList));
                OnPropertyChanged(nameof(CanMaxAll));
                OnPropertyChanged(nameof(CanConfirmRecast));
                OnPropertyChanged(nameof(IsRecastMainActionEnabled));
                return;
            }

            _recastTargetHero = target.Owner;
            _recastResolveWasValid = true;
            var equipment = RecastLogic.GetOrderedEquipment(target.Equipment);
            foreach (var (slot, element) in equipment)
            {
                if (element.Item != null)
                {
                    EquipmentList.Add(new RecastItemVM(this, slot, element, target));
                }
            }

            OnPropertyChanged(nameof(EquipmentList));
            OnPropertyChanged(nameof(CanMaxAll));
            OnPropertyChanged(nameof(IsRecastMainActionEnabled));
        }

        /// <summary>
        /// 销毁时清理静态实例，避免下次进入铁匠铺状态残留
        /// </summary>
        public override void OnFinalize()
        {
            base.OnFinalize();
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>
        /// 从物品组件反射获取存储的品质修改器组，递归遍历整个继承链，包括父类私有字段
        /// </summary>
        private static ItemModifierGroup GetModifierGroupFromComponent(ItemComponent component)
        {
            if (component == null) return null;
            Type currentType = component.GetType();
            // 遍历整个继承链直到object，找所有属性和字段
            while (currentType != null && currentType != typeof(object))
            {
                // 找当前类型声明的属性
                var props = currentType.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                foreach (var prop in props)
                {
                    if (prop.PropertyType == typeof(ItemModifierGroup) && prop.CanRead)
                    {
                        return prop.GetValue(component) as ItemModifierGroup;
                    }
                }
                // 找当前类型声明的字段
                var fields = currentType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                foreach (var field in fields)
                {
                    if (field.FieldType == typeof(ItemModifierGroup))
                    {
                        return field.GetValue(component) as ItemModifierGroup;
                    }
                }
                currentType = currentType.BaseType;
            }
            return null;
        }

        /// <summary>
        /// 点击重铸按钮，打开品质选择弹窗
        /// </summary>
        [DataSourceMethod]
        public void ExecuteRecast()
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_ButtonClicked, Colors.Yellow));
                if (SelectedItem == null)
                {
                    InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_NoEquipment, Colors.Red));
                    return;
                }

                // 列表项必须属于当前 Resolver 解析出的同一 owner + 装备集 + Equipment 引用；
                // 目标死亡/离队/回退共享装备或切换后残留项一律拒绝并刷新。
                RecastTarget target;
                if (!RecastLogic.TryResolveRecastTarget(_recastTargetHero, _recastEquipmentSet, out target)
                    || !SelectedItem.MatchesEquipmentSlot(target))
                {
                    ClearRecastTransientState();
                    RefreshEquipmentList();
                    InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_NoEquipment, Colors.Red));
                    return;
                }

            QualityList.Clear();
            SelectedQualityItem = null;

            ItemObject item = SelectedItem.EquipmentElement.Item;
            if (item == null)
            {
                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_NoItemData, Colors.Red));
                return;
            }
            int baseValue = item.Value;
            InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Recast_ItemInfo, item.Name, item.ItemType), Colors.Blue));

            // 遍历所有品质生成选项
            ItemQuality[] allQualities = { ItemQuality.Poor, ItemQuality.Common, ItemQuality.Fine, ItemQuality.Masterwork, ItemQuality.Legendary };
            // 获取该物品对应的品质修改器组
            ItemModifierGroup group = null;
            // 玩家锻造武器优先用锻造模板的品质组，和品质概率Tooltip逻辑完全一致
            if (item.IsCraftedWeapon && item.WeaponDesign != null && item.WeaponDesign.Template != null)
            {
                group = item.WeaponDesign.Template.ItemModifierGroup;
            }
            else if (item.WeaponComponent != null)
            {
                group = GetModifierGroupFromComponent(item.WeaponComponent);
            }
            else if (item.ArmorComponent != null)
            {
                group = GetModifierGroupFromComponent(item.ArmorComponent);
            }

            // 马铠没有自己的品质组，复用身体护甲的品质组，开启马具重铸
            if (group == null && item.ItemType == ItemObject.ItemTypeEnum.HorseHarness)
            {
                foreach (ItemObject armorItem in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (armorItem.ItemType == ItemObject.ItemTypeEnum.BodyArmor && armorItem.ArmorComponent != null)
                    {
                        group = GetModifierGroupFromComponent(armorItem.ArmorComponent);
                        if (group != null) break;
                    }
                }
            }

            if (group == null)
            {
                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_UnsupportedType, Colors.Red));
                IsQualitySelectPopupVisible = false;
                return;
            }

            // 只有玩家锻造的武器应用配件等级钳制，和原生锻造逻辑完全一致
            ItemQuality maxAllowedQuality = ItemQuality.Legendary;
            if (item.IsCraftedWeapon && item.WeaponDesign != null && item.WeaponDesign.UsedPieces != null)
            {
                // 计算有效配件平均等级，和原生AdjustQualityRegardingDesignTier逻辑完全一致
                int partCount = 0;
                float totalTier = 0f;
                foreach (WeaponDesignElement part in item.WeaponDesign.UsedPieces)
                {
                    if (part != null && part.IsValid && part.CraftingPiece != null)
                    {
                        totalTier += (float)part.CraftingPiece.PieceTier;
                        partCount++;
                    }
                }
                float avgTier = partCount > 0 ? totalTier / partCount : 0f;

                if (avgTier >= 4.5f)
                {
                    maxAllowedQuality = ItemQuality.Legendary; // 4.5阶以上可出传奇
                }
                else if (avgTier >= 3.5f)
                {
                    maxAllowedQuality = ItemQuality.Masterwork; // 3.5-4.5阶最高极品
                }
                else
                {
                    maxAllowedQuality = ItemQuality.Fine; // 3.5阶以下最高精良
                }
                InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Recast_TierInfo, avgTier, maxAllowedQuality), Colors.Blue));
            }

            // 获取当前装备已有的品质，标记为当前不可选
            ItemQuality currentQuality = ItemQuality.Common;
            ItemModifier existingModifier = SelectedItem.EquipmentElement.ItemModifier;
            if (existingModifier != null)
            {
                currentQuality = existingModifier.ItemQuality;
            }

            foreach (var quality in allQualities)
            {
                // 超过当前武器允许最高品质的选项跳过
                if (quality > maxAllowedQuality)
                {
                    continue;
                }
                // v1.4.6该方法返回列表，取第一个对应品质的修改器
                var modifiers = group.GetModifiersBasedOnQuality(quality);
                ItemModifier modifier = modifiers?.FirstOrDefault();
                // 判断是否是当前已有的品质
                bool isCurrent = (quality == currentQuality);
                // 普通品质没有修改器，modifier为null，代表移除品质回到白装，也添加进去
                QualityList.Add(new RecastQualityItemVM(this, quality, modifier, item, baseValue, isCurrent));
            }

            // 默认选中装备当前品质
            ItemModifier currentModifier = SelectedItem.EquipmentElement.ItemModifier;
            foreach (var q in QualityList)
            {
                if (q.ItemModifier == currentModifier)
                {
                    SelectedQualityItem = q;
                    break;
                }
            }

            if (QualityList.Count == 0)
            {
                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_NoQuality, Colors.Red));
                IsQualitySelectPopupVisible = false;
                return;
            }

            IsQualitySelectPopupVisible = true;
            InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_PopupOpened, Colors.Green));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_OpenPanelFailed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][重铸] ExecuteRecast异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 点击选择品质
        /// </summary>
        public void SelectQuality(RecastQualityItemVM quality)
        {
            SelectedQualityItem = quality;
        }

        /// <summary>
        /// 确认重铸：先校验目标与槽位原 Item/ItemModifier 身份，再扣费、写入、消费选择状态
        /// </summary>
        [DataSourceMethod]
        public void ExecuteConfirmRecast()
        {
            RecastQualityItemVM quality = SelectedQualityItem;
            if (quality == null) return;

            try
            {
                // 直接判断玩家金币，不依赖VM属性，100%拦截
                if (Hero.MainHero == null || Hero.MainHero.Gold < quality.Cost)
                {
                    InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_NotEnoughGold, Colors.Red));
                    return;
                }
                // 当前品质不能重铸
                if (quality.IsCurrent)
                {
                    InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_AlreadyQuality, Colors.Yellow));
                    return;
                }

                RecastItemVM selected = SelectedItem;
                if (selected == null) return;

                // 写入前用同一唯一 Resolver 重新解析：owner/装备集/Equipment 引用必须与列表项快照一致。
                RecastTarget target;
                if (!RecastLogic.TryResolveRecastTarget(_recastTargetHero, _recastEquipmentSet, out target)
                    || !ReferenceEquals(target.Owner, _recastTargetHero)
                    || !selected.MatchesTarget(target))
                {
                    RejectStaleRecastSelection("目标/装备集/Equipment 已变化");
                    return;
                }

                // 防陈旧/重复扣费：原槽位的 Item 与 ItemModifier 身份都必须仍是列表项快照里的那两个；
                // 品质选项也必须属于同一件装备，否则扣费前拒绝并刷新，不写入、不扣钱。
                EquipmentElement original = selected.EquipmentElement;
                if (!selected.MatchesEquipmentSlot(target)
                    || !ReferenceEquals(quality.PreviewElement.Item, original.Item))
                {
                    RejectStaleRecastSelection("原装备 Item/ItemModifier 已变化或品质选项不属于该装备");
                    return;
                }

                int cost = quality.Cost;
                EquipmentIndex slot = selected.EquipmentSlot;
                EquipmentElement newElement = new EquipmentElement(original.Item, quality.ItemModifier, null);

                // 校验全部通过后先消费选择与品质弹窗：任何重入或重复回调都拿不到可扣费的状态。
                ClearRecastTransientState();

                // 扣除第纳尔（统一走 ChangeHeroGold，带溢出保护；直接写 Gold 属性会绕过钳位逻辑）；付款人始终是主角
                Hero.MainHero.ChangeHeroGold(-cost);
                // 主动刷新金额显示
                WeaponDesignValueMixin.RefreshPlayerGold();

                // 替换装备品质，v1.4.6无耐久设定，第三个参数为额外物品
                target.Equipment[slot] = newElement;
                // 玩家锻造武器在背包/装备栏显示的**就是 ItemObject.Name 本身**
                //（EquipmentElement.GetModifiedItemName 对 IsCraftedByPlayer 直接 return Item.Name），
                // 只换 modifier 不重写物品名 ⇒ 升品质后名字仍显示旧品质，与属性不符。
                SyncCraftedItemNameWithQuality(newElement);

                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + string.Format(ModText.Recast_Success, cost), Colors.Green));

                // 弹窗与选择已在上方清空，这里刷新列表即可
                RefreshEquipmentList();
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recast_Failed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][重铸] ExecuteConfirmRecast异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>确认前发现目标或槽位快照已陈旧：清理选择/品质弹窗/待确认计划并刷新，不扣费。</summary>
        private void RejectStaleRecastSelection(string reason)
        {
            DebugLog.Warn($"[SmithMod][重铸] 已拒绝陈旧重铸确认（未扣费）：{reason}");
            ClearRecastTransientState();
            RefreshEquipmentList();
        }

        /// <summary>
        /// 取消重铸
        /// </summary>
        [DataSourceMethod]
        public void ExecuteCancelRecast()
        {
            IsQualitySelectPopupVisible = false;
            QualityList.Clear();
            SelectedQualityItem = null;
        }

        #region 一键全部升满
        private List<(EquipmentIndex slot, ItemObject item, ItemModifier originalModifier, ItemModifier modifier, int cost)> _pendingMaxAllPlan;
        private int _pendingMaxAllCost;
        private RecastTarget _pendingMaxAllTarget;

        /// <summary>是否存在可升至更高品质的装备（控制一键升满按钮可用状态）</summary>
        [DataSourceProperty]
        public bool CanMaxAll
        {
            get
            {
                RecastTarget target;
                if (!RecastLogic.TryResolveRecastTarget(_recastTargetHero, _recastEquipmentSet, out target)) return false;
                foreach (RecastItemVM r in EquipmentList)
                {
                    if (r == null || r.EquipmentElement.Item == null) continue;
                    if (!r.MatchesEquipmentSlot(target)) return false;
                    ItemQuality cur = r.EquipmentElement.ItemModifier != null
                        ? r.EquipmentElement.ItemModifier.ItemQuality : ItemQuality.Common;
                    if (TryGetTopUpgrade(r.EquipmentElement.Item, out _, out ItemQuality maxQ, out _) && cur < maxQ)
                        return true;
                }
                return false;
            }
        }

        /// <summary>
        /// 与单件重铸 ExecuteRecast 同源的“最高可升品质”计算：取品质组、按锻造配件平均tier钳制最高品质、取对应修改器。
        /// 规则若调整，需与 ExecuteRecast 同步。
        /// </summary>
        private bool TryGetTopUpgrade(ItemObject item, out ItemModifierGroup group, out ItemQuality maxQuality, out ItemModifier topModifier)
        {
            group = null;
            maxQuality = ItemQuality.Legendary;
            topModifier = null;
            if (item == null) return false;

            if (item.IsCraftedWeapon && item.WeaponDesign != null && item.WeaponDesign.Template != null)
                group = item.WeaponDesign.Template.ItemModifierGroup;
            else if (item.WeaponComponent != null)
                group = GetModifierGroupFromComponent(item.WeaponComponent);
            else if (item.ArmorComponent != null)
                group = GetModifierGroupFromComponent(item.ArmorComponent);

            // 马铠无自身品质组，复用身体护甲组
            if (group == null && item.ItemType == ItemObject.ItemTypeEnum.HorseHarness)
            {
                foreach (ItemObject armorItem in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (armorItem.ItemType == ItemObject.ItemTypeEnum.BodyArmor && armorItem.ArmorComponent != null)
                    {
                        group = GetModifierGroupFromComponent(armorItem.ArmorComponent);
                        if (group != null) break;
                    }
                }
            }
            if (group == null) return false;

            maxQuality = ItemQuality.Legendary;
            if (item.IsCraftedWeapon && item.WeaponDesign != null && item.WeaponDesign.UsedPieces != null)
            {
                int partCount = 0;
                float totalTier = 0f;
                foreach (WeaponDesignElement part in item.WeaponDesign.UsedPieces)
                {
                    if (part != null && part.IsValid && part.CraftingPiece != null)
                    {
                        totalTier += (float)part.CraftingPiece.PieceTier;
                        partCount++;
                    }
                }
                float avgTier = partCount > 0 ? totalTier / partCount : 0f;
                if (avgTier >= 4.5f) maxQuality = ItemQuality.Legendary;
                else if (avgTier >= 3.5f) maxQuality = ItemQuality.Masterwork;
                else maxQuality = ItemQuality.Fine;
            }

            topModifier = group.GetModifiersBasedOnQuality(maxQuality)?.FirstOrDefault();
            return true;
        }

        /// <summary>单件升到目标品质的花费，与 RecastQualityItemVM 完全一致：目标品质价值*3/2（1.5倍，向下取整）</summary>
        private static int CalcUpgradeCost(ItemObject item, ItemModifier targetModifier)
        {
            float mult = targetModifier != null ? targetModifier.PriceMultiplier : 1f;
            int qualityValue = (int)(item.Value * mult);
            return qualityValue * 3 / 2;
        }

        /// <summary>遍历当前重铸目标的装备列表，构建“非最高品质→升到最高”的计划并汇总总价；已满级/不可重铸的跳过</summary>
        private List<(EquipmentIndex slot, ItemObject item, ItemModifier originalModifier, ItemModifier modifier, int cost)> BuildMaxAllPlan(out int totalCost)
        {
            var plan = new List<(EquipmentIndex, ItemObject, ItemModifier, ItemModifier, int)>();
            totalCost = 0;
            foreach (RecastItemVM r in EquipmentList)
            {
                ItemObject it = r == null ? null : r.EquipmentElement.Item;
                if (it == null) continue;
                ItemQuality cur = r.EquipmentElement.ItemModifier != null
                    ? r.EquipmentElement.ItemModifier.ItemQuality : ItemQuality.Common;
                if (!TryGetTopUpgrade(it, out _, out ItemQuality maxQ, out ItemModifier topMod)) continue;
                if (cur >= maxQ) continue; // 已是最高等级（或更高）的除外
                int cost = CalcUpgradeCost(it, topMod);
                plan.Add((r.EquipmentSlot, it, r.EquipmentElement.ItemModifier, topMod, cost));
                totalCost += cost;
            }
            return plan;
        }

        /// <summary>点击“一键全部升满”：计算总价并弹出原生是/否确认面板</summary>
        [DataSourceMethod]
        public void ExecuteOpenMaxAllConfirm()
        {
            try
            {
                RecastTarget target;
                if (!RecastLogic.TryResolveRecastTarget(_recastTargetHero, _recastEquipmentSet, out target))
                {
                    ClearRecastTransientState();
                    RefreshEquipmentList();
                    return;
                }
                // 列表项必须属于同一份 Resolver 结果，且快照 Item/ItemModifier 仍与目标 Equipment 槽位一致
                foreach (RecastItemVM r in EquipmentList)
                {
                    if (r == null) continue;
                    if (!r.MatchesEquipmentSlot(target))
                    {
                        ClearRecastTransientState();
                        RefreshEquipmentList();
                        return;
                    }
                }
                int total;
                var plan = BuildMaxAllPlan(out total);
                if (plan.Count == 0)
                {
                    InformationManager.DisplayMessage(new InformationMessage(ModText.Recast_AllMaxQuality, Colors.Yellow));
                    return;
                }
                _pendingMaxAllPlan = plan;
                _pendingMaxAllCost = total;
                _pendingMaxAllTarget = target;
                int n = plan.Count;
                InformationManager.ShowInquiry(new InquiryData(
                    ModText.Recast_MaxAllTitle,
                    string.Format(ModText.Recast_MaxAllConfirm, n, total),
                    true, true,
                    ModText.Common_OK, ModText.Common_Cancel,
                    ExecuteConfirmMaxAll,
                    ExecuteCancelMaxAll));
            }
            catch (Exception ex)
            {
                _pendingMaxAllPlan = null;
                _pendingMaxAllCost = 0;
                _pendingMaxAllTarget = default(RecastTarget);
                DebugLog.Error("[SmithMod][重铸] 一键升满打开确认面板异常: " + ex.Message + "\n" + ex.StackTrace);
            }
        }

        /// <summary>取消一键升满确认：作废待确认计划，旧回调之后无法扣费。</summary>
        private void ExecuteCancelMaxAll()
        {
            _pendingMaxAllPlan = null;
            _pendingMaxAllCost = 0;
            _pendingMaxAllTarget = default(RecastTarget);
        }

        /// <summary>确认一键升满：消费计划→校验金币/目标/每槽原 Item 与 ItemModifier→扣总价→逐槽替换→刷新列表与金额</summary>
        private void ExecuteConfirmMaxAll()
        {
            var plan = _pendingMaxAllPlan;
            int totalCost = _pendingMaxAllCost;
            RecastTarget pendingTarget = _pendingMaxAllTarget;
            // 先消费待确认计划：确认回调即使重入/重复触发，第二次也拿不到计划，不会再次扣费。
            _pendingMaxAllPlan = null;
            _pendingMaxAllCost = 0;
            _pendingMaxAllTarget = default(RecastTarget);
            if (plan == null || plan.Count == 0) return;
            try
            {
                if (Hero.MainHero == null || Hero.MainHero.Gold < totalCost)
                {
                    InformationManager.DisplayMessage(new InformationMessage(ModText.Recast_MaxAllNoGold, Colors.Red));
                    return;
                }
                // 写入前重新 Resolver：待确认计划的 owner/set/Equipment 必须与当前解析结果完全一致（拒绝 dead/shared 回退）
                RecastTarget target;
                if (!RecastLogic.TryResolveRecastTarget(pendingTarget.Owner, pendingTarget.Set, out target)
                    || !ReferenceEquals(target.Owner, pendingTarget.Owner)
                    || target.Set != pendingTarget.Set
                    || !ReferenceEquals(target.Equipment, pendingTarget.Equipment)
                    || !ReferenceEquals(_recastTargetHero, target.Owner)
                    || _recastEquipmentSet != target.Set)
                {
                    ClearRecastTransientState();
                    RefreshEquipmentList();
                    return;
                }
                // 防陈旧/重复扣费：每个计划槽位的 Item 与 ItemModifier 必须仍是下单时的原对象；任一不符整单作废、不扣费。
                foreach (var p in plan)
                {
                    if (p.item == null)
                    {
                        ClearRecastTransientState();
                        RefreshEquipmentList();
                        return;
                    }
                    EquipmentElement current = target.Equipment[p.slot];
                    if (!ReferenceEquals(current.Item, p.item)
                        || !ReferenceEquals(current.ItemModifier, p.originalModifier))
                    {
                        DebugLog.Warn($"[SmithMod][重铸] 一键升满已取消：槽位 {p.slot} 的原装备或品质已变化（未扣费）");
                        ClearRecastTransientState();
                        RefreshEquipmentList();
                        return;
                    }
                }

                Hero.MainHero.ChangeHeroGold(-totalCost);
                int n = 0;
                foreach (var p in plan)
                {
                    var upgraded = new EquipmentElement(p.item, p.modifier, null);
                    target.Equipment[p.slot] = upgraded;
                    // 同 OnConfirmRecast：锻造武器必须同步物品名，否则品质与显示名不一致
                    SyncCraftedItemNameWithQuality(upgraded);
                    n++;
                }
                WeaponDesignValueMixin.RefreshPlayerGold();
                ClearRecastTransientState();
                RefreshEquipmentList();
                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Recast_MaxAllDone, n, totalCost), Colors.Green));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recast_MaxAllFailed + ex.Message, Colors.Red));
                DebugLog.Error("[SmithMod][重铸] 一键升满执行异常: " + ex.Message + "\n" + ex.StackTrace);
            }
        }
        /// <summary>
        /// 品质变更后同步**玩家锻造武器**的显示名。
        ///
        /// ⚠️ 为什么必须做：`EquipmentElement.GetModifiedItemName()`（EquipmentElement.cs:252-257）对
        /// `IsCraftedByPlayer` 直接 `return Item.Name` ⇒ 锻造武器在背包/装备栏显示的**就是 `ItemObject.Name` 本身**，
        /// 而 `ItemObject.Name` 又会被持久化进 `_craftedItemDictionary`（读档时用它还原物品）。
        /// 所以只替换 modifier 而不重写物品名，会出现"属性变了、显示名还是旧品质"的不一致。
        /// 这里按 `WeaponDesignVMMixin.WriteItemName` 的范式处理：只写物品名 + 同步 WeaponDesign，
        /// **不碰 `Crafting` 状态**（那会误伤其它物品），并额外把新名写回锻造字典以免读档回退。
        /// </summary>
        private static void SyncCraftedItemNameWithQuality(EquipmentElement upgraded)
        {
            try
            {
                ItemObject item = upgraded.Item;
                if (item == null || !item.IsCraftedByPlayer) return;

                ItemModifier modifier = upgraded.ItemModifier;
                if (modifier == null || modifier.Name == null) return;

                // ⚠️⚠️ 2026-09-26 修玩家实测的「**传奇的传奇的传奇的**XXXX」：
                //    旧写法是 `模板(ITEMNAME = item.Name)` —— 拿**当前名字**当"名字核"，而当前名字里
                //    已经含有上一次套上去的品质词（原生模板 `item_modifiers.xml:7` = 「Legendary {ITEMNAME}」）
                //    ⇒ **每重铸一次就多一层**（单件重铸与"一键全升满"两个调用点都会叠）。
                //    现在改为：**先用 `ItemNameNormalizer` 把已知品质词前缀剥干净（幂等）**，再套且只套一层目标品质。
                string oldName = item.Name != null ? item.Name.ToString() : null;
                int strippedLayers;
                string newName = ItemNameNormalizer.Rebuild(oldName, modifier, out strippedLayers);
                if (string.IsNullOrEmpty(newName) || newName.Contains("{") || newName.Contains("}")) return;

                // 幂等：名字形态已经正确就什么都不写（避免无谓写入，也避免任何二次触发）
                if (string.Equals(newName, oldName, StringComparison.Ordinal))
                {
                    DebugLog.Info($"[SmithMod][重铸] 名字已是最新形态，无需改写：「{oldName}」");
                    return;
                }

                SmithMod.Patches.WeaponDesign_CreateResultPopup_BulkSuppressPatch.WriteItemName(item, newName);

                // 同步锻造字典（存档用）：失败不影响显示，只记日志。
                // ⚠️ 原生签名是 `SetCraftedWeaponName(ItemObject, TextObject)`（ICraftingCampaignBehavior.cs:21 实证），
                //    第二个参数不是 string，必须传 TextObject。
                // ⚠️ 2026-09-26 起传**最终名**（旧版传的是模板对象）：字典里存的东西就是读档时的"基础名"
                //    （`InitializePreCraftedWeaponOnLoad(…, itemName)`），存错的形态会在读档后被再套一层。
                try
                {
                    ICraftingCampaignBehavior behavior = Campaign.Current?.GetCampaignBehavior<ICraftingCampaignBehavior>();
                    behavior?.SetCraftedWeaponName(item, new TextObject("{=!}" + newName));
                }
                catch (Exception exDict)
                {
                    DebugLog.Warn("[SmithMod][重铸] 锻造字典写回失败（显示名已更新）: " + exDict.Message);
                }

                DebugLog.Info($"[SmithMod][重铸] 品质变更后已同步锻造武器显示名：「{oldName}」→「{newName}」"
                    + (strippedLayers > 0 ? $"（先剥掉 {strippedLayers} 层重复品质词）" : ""));
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][重铸] 同步锻造武器显示名异常: " + ex.Message);
            }
        }
        #endregion
    }
}
