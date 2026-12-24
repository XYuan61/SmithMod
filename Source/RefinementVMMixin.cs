using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SmithMod;
using System.ComponentModel;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Refinement;
using TaleWorlds.Library;
using TaleWorlds.Core;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.ObjectSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 精炼界面批量精炼功能扩展
    /// 注入到 RefinementVM 中，提供数量选择面板与批量执行能力
    /// </summary>
    [ViewModelMixin("RefreshValues")]
    public class RefinementVMMixin : BaseViewModelMixin<RefinementVM>
    {
        #region 静态实例映射
        /// <summary>
        /// VM 与 Mixin 实例的映射表，供 Harmony 补丁获取对应实例
        /// </summary>
        private static readonly Dictionary<RefinementVM, RefinementVMMixin> _instanceMap
            = new Dictionary<RefinementVM, RefinementVMMixin>();

        /// <summary>
        /// 根据 VM 实例获取对应的 Mixin 实例
        /// </summary>
        internal static RefinementVMMixin GetInstance(RefinementVM vm)
        {
            if (vm == null) return null;
            _instanceMap.TryGetValue(vm, out var mixin);
            return mixin;
        }
        #endregion

        #region 字段与缓存
        private bool _isBulkRefinePanelVisible;
        // 内部存储始终使用 int，保证业务逻辑精度
        private int _bulkRefineQuantity;
        private int _maxBulkRefineQuantity;
        private string _bulkRefineQuantityText;
        private Hero _currentCraftingHero;
        private bool _isBulkRefineFeatureEnabled;

        /// <summary>
        /// 「使用第纳尔」精炼开关的**跨实例保留值**（2026-09-23 维护者要求）。
        ///
        /// ⚠️ 为什么需要它：这个开关原来是纯**实例字段**，而 mixin 的生命周期跟随 `RefinementVM`
        ///    ⇒ 离开铁匠铺 / 换场景再进来时 VM 重建 ⇒ 新 mixin 的字段回到默认 `false`
        ///    ⇒ **每次回来都被刷回「材料精炼」**（实测缺陷）。
        /// ⚠️ 语义（维护者明确）：**进入后仍默认「材料精炼」（`false`）**；
        ///    之后在界面之间切换、关掉再打开**都保留上次的选择**；重启游戏回到默认。
        /// ⚠️ 安全性：跨模式污染仍由 `IsGoldRefineActive` 的"必须处于精炼模式"判定挡住
        ///    （见 `:333-346` 的说明）⇒ 保留这个值**不会**让锻造 / 熔炼误走金币路线。
        /// </summary>
        private static bool _useGoldRefineCarry;

        // 金币精炼开关：开启后不耗原材料/体力，改扣第纳尔（视为铁匠铺购买）
        // ⚠️ 构造时继承静态值 ⇒ 界面重建后保留上次选择（默认仍是 false = 材料精炼）
        private bool _useGoldRefine = _useGoldRefineCarry;

        private bool _wasRefinementActive; // 上一帧是否处于精炼模式，用于检测模式切换沿

        /// <summary>
        /// 批量精炼执行标志位，防止循环调用时递归弹出面板
        /// </summary>
        internal bool _isBulkRefining;

        // 快捷键防抖标记
        private bool _enterPressedLastFrame;
        private bool _escPressedLastFrame;

        /// <summary>
        /// 当前精炼VM实例，供每帧Tick调用
        /// </summary>
        public static RefinementVMMixin Current { get; private set; }

        // 反射缓存：原生锻造行为字段、当前英雄获取委托
        private static readonly FieldInfo _craftingBehaviorField;
        private static readonly FieldInfo _getCurrentHeroField; // 用于刷新体力UI

        // ========== 消耗品（配方输入材料）计算配置 ==========
        // 精炼消耗品为配方自带的输入材料，动态从当前选中配方读取，无需硬编码物品ID
        // ==========================================

        // 静态构造：初始化反射缓存并打印结果
        static RefinementVMMixin()
        {
            BindingFlags instanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

            _craftingBehaviorField = typeof(RefinementVM).GetField("_craftingBehavior", instanceNonPublic);
            _getCurrentHeroField = typeof(RefinementVM).GetField("_getCurrentHero", instanceNonPublic);

            DebugLog.Info($"[SmithMod][Mixin] 精炼反射缓存初始化: " +
                $"_craftingBehavior={(_craftingBehaviorField != null ? "成功" : "失败")}, " +
                $"_getCurrentHero={(_getCurrentHeroField != null ? "成功" : "失败")}");
        }
        #endregion

        public RefinementVMMixin(RefinementVM vm) : base(vm)
        {
            IsBulkRefineFeatureEnabled = SmithModSettings.Instance.EnableBatchRefining;
            SmithModSettings.Instance.PropertyChanged += OnSettingsChanged;

            _bulkRefineQuantity = 1;
            _bulkRefineQuantityText = "1";
            _instanceMap[vm] = this;
            Current = this;

            DebugLog.Info("[SmithMod][Mixin] RefinementVMMixin 实例化成功，已加入映射表");
        }

        #region UI 绑定属性（已重命名，避免与原生属性冲突）
        /// <summary>
        /// 批量精炼功能总开关（UI按钮可见性绑定）
        /// </summary>
        [DataSourceProperty]
        public bool IsBulkRefineFeatureEnabled
        {
            get => _isBulkRefineFeatureEnabled;
            private set
            {
                if (_isBulkRefineFeatureEnabled != value)
                {
                    _isBulkRefineFeatureEnabled = value;
                    OnPropertyChanged(nameof(IsBulkRefineFeatureEnabled));
                }
            }
        }

        [DataSourceProperty]
        public bool IsBulkRefinePanelVisible
        {
            get => _isBulkRefinePanelVisible;
            set
            {
                if (_isBulkRefinePanelVisible != value)
                {
                    _isBulkRefinePanelVisible = value;
                    OnPropertyChanged(nameof(IsBulkRefinePanelVisible));
                    DebugLog.Info($"[SmithMod][Mixin] 精炼面板可见性变更: {value}");
                }
            }
        }

        /// <summary>
        /// 当前选中批量精炼数量，对外暴露 float 兼容 UI 数值控件双向绑定
        /// 内部存储与计算始终使用 int，避免精度问题
        /// </summary>
        [DataSourceProperty]
        public float BulkRefineQuantity
        {
            get => _bulkRefineQuantity;
            set
            {
                // 浮点转整数，四舍五入保证数值稳定
                int intValue = (int)Math.Round(value);
                // 整数钳位
                int safeValue = intValue < 1 ? 1 : (intValue > _maxBulkRefineQuantity ? _maxBulkRefineQuantity : intValue);

                if (_bulkRefineQuantity != safeValue)
                {
                    _bulkRefineQuantity = safeValue;
                    _bulkRefineQuantityText = safeValue.ToString();
                    OnPropertyChanged(nameof(BulkRefineQuantity));
                    OnPropertyChanged(nameof(BulkRefineQuantityText));
                }
            }
        }

        /// <summary>
        /// 最大可精炼数量，对外暴露 float 兼容 UI 绑定
        /// </summary>
        [DataSourceProperty]
        public float MaxBulkRefineQuantity
        {
            get => _maxBulkRefineQuantity;
            set
            {
                int intValue = (int)Math.Round(value);
                if (_maxBulkRefineQuantity != intValue)
                {
                    _maxBulkRefineQuantity = intValue;
                    OnPropertyChanged(nameof(MaxBulkRefineQuantity));
                    // 当前数量超过上限时自动修正
                    if (_bulkRefineQuantity > intValue)
                        BulkRefineQuantity = intValue;
                }
            }
        }

        [DataSourceProperty]
        public string BulkRefineQuantityText
        {
            get => _bulkRefineQuantityText;
            set
            {
                if (_bulkRefineQuantityText != value)
                {
                    _bulkRefineQuantityText = value;
                    if (int.TryParse(value, out int num))
                    {
                        BulkRefineQuantity = num;
                    }
                    OnPropertyChanged(nameof(BulkRefineQuantityText));
                }
            }
        }

        /// <summary>当前是否处于精炼界面（供玩家金额显示等跨VM判断，每帧由Tick刷新）</summary>
        public static bool IsRefinementModeActive { get; private set; }

        private bool _isGoldToggleVisible;
        /// <summary>金币精炼开关是否可见（仅精炼模式；挂RightPanel需自行判模式，每帧Tick刷新）</summary>
        [DataSourceProperty]
        public bool IsGoldToggleVisible
        {
            get => _isGoldToggleVisible;
            private set
            {
                if (_isGoldToggleVisible != value)
                {
                    _isGoldToggleVisible = value;
                    OnPropertyChanged(nameof(IsGoldToggleVisible));
                }
            }
        }

        /// <summary>金币精炼开关（UI绑定）</summary>
        [DataSourceProperty]
        public bool UseGoldRefine
        {
            get => _useGoldRefine;
            set
            {
                if (_useGoldRefine != value)
                {
                    _useGoldRefine = value;
                    // ⚠️ 同步到静态值 ⇒ 界面重建（离开铁匠铺再进来）后仍保留上次选择
                    //    （默认值不受影响：首次进入时两边都是 false = 材料精炼）
                    _useGoldRefineCarry = value;
                    OnPropertyChanged(nameof(UseGoldRefine));
                    OnPropertyChanged(nameof(GoldRefineToggleText));
                    // 切换成本来源后，重算各配方可用态（材料模式看输入库存/金币模式看钱）
                    try { ViewModel.RefreshRefinementActionsList(_currentCraftingHero ?? Hero.MainHero); }
                    catch (Exception ex) { DebugLog.Error("[SmithMod][金币精炼] 刷新配方异常: " + ex.Message); }
                    RefreshMaxRefineQuantity();
                    RefreshCraftingParentUI();
                    // 直接写回上层主按钮文本（MainActionText 是被赋值属性，仅靠getter补丁不会自动刷新）
                    CraftingVM cvm = GetCraftingVM();
                    if (cvm != null) cvm.MainActionText = value ? ModText.UI_Buy : cvm.RefinementText;
                    WeaponDesignValueMixin.RefreshPlayerGold();
                }
            }
        }

        /// <summary>金币精炼开关按钮文字</summary>
        [DataSourceProperty]
        public string GoldRefineToggleText => _useGoldRefine ? ModText.Refine_GoldToggleOn : ModText.Refine_GoldToggleOff;

        [DataSourceMethod]
        public void ExecuteToggleGoldRefine()
        {
            UseGoldRefine = !UseGoldRefine;
        }

        /// <summary>
        /// 金币精炼单次成本 = 精炼后产出材料总价值 × 1.5（整数*3/2）。两种产出合并计价。
        /// 显示与实扣共用此方法，保证同源。
        /// </summary>
        /// <summary>
        /// 金币精炼单次成本 = 产出材料总价值 × 1.5。
        /// ⚠️ 保底 1：原实现真返回 0（产出物查不到 / 抛异常）时，配方可用性判定 `gold &gt;= cost` 会**恒真**
        /// ⇒ 变成"无限免费精炼"。现在最低按 1 第纳尔计，宁可多收 1 也不白送。
        /// </summary>
        private const int MinGoldRefineCost = 1;

        internal static int GetGoldRefineCost(Crafting.RefiningFormula formula)
        {
            if (formula == null) return MinGoldRefineCost;
            try
            {
                var sm = Campaign.Current.Models.SmithingModel;
                long valueSum = 0;
                if (formula.OutputCount > 0)
                {
                    ItemObject outItem = sm.GetCraftingMaterialItem(formula.Output);
                    if (outItem != null) valueSum += (long)outItem.Value * formula.OutputCount;
                }
                if (formula.Output2Count > 0)
                {
                    ItemObject outItem2 = sm.GetCraftingMaterialItem(formula.Output2);
                    if (outItem2 != null) valueSum += (long)outItem2.Value * formula.Output2Count;
                }
                long cost = valueSum * 3 / 2;
                if (cost < MinGoldRefineCost)
                {
                    DebugLog.Warn($"[SmithMod][金币精炼] 成本算出 {cost}（产出价值 {valueSum}），按保底 {MinGoldRefineCost} 计，避免免费精炼");
                    return MinGoldRefineCost;
                }
                return (int)cost;
            }
            catch (Exception ex)
            {
                // 失败路径绝不静默：记录后按保底成本处理
                DebugLog.Error("[SmithMod][金币精炼] 成本计算异常，按保底成本处理: " + ex.Message);
                return MinGoldRefineCost;
            }
        }

        /// <summary>当前选中配方的金币精炼单次成本</summary>
        private int GetCurrentGoldCost()
        {
            return ViewModel.CurrentSelectedAction?.RefineFormula != null
                ? GetGoldRefineCost(ViewModel.CurrentSelectedAction.RefineFormula) : 0;
        }

        /// <summary>对外暴露当前选中配方单次购买成本（供金额显示拼接）</summary>
        internal int CurrentGoldCost => GetCurrentGoldCost();

        /// <summary>经 _getCurrentHero 委托 Target 取上层 CraftingVM（精炼VM的父视图模型）</summary>
        private CraftingVM GetCraftingVM()
        {
            try
            {
                if (_getCurrentHeroField == null) return null;
                Delegate d = _getCurrentHeroField.GetValue(ViewModel) as Delegate;
                return d != null ? d.Target as CraftingVM : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// 对外暴露父级 CraftingVM（供「金币精炼是否生效」做**实时**模式判定）。
        /// ⚠️ 精炼界面开启金币开关后切到锻造/熔炼时，本 Mixin 实例不会销毁，
        /// 只查开关会把豁免泄漏到别的模式（曾导致无消耗锻造）；
        /// 判定方必须实时读父 VM 的 IsInRefinementMode，取不到时返回 null 由调用方容错。
        /// </summary>
        internal CraftingVM ParentCraftingVM => GetCraftingVM();

        /// <summary>
        /// ⭐ 金币精炼是否**真正生效**：必须是「当前处于精炼模式」+「开关已开」。
        /// ⚠️ 不能只看 `UseGoldRefine`：铁匠铺三种模式共用同一个 CraftingVM，切模式不会销毁
        /// 本 Mixin 实例（`OnFinalize` 不触发）⇒ 开关值会残留，导致
        /// 「免材料 / 免体力 / 材料清零 / 主按钮显示"购买"」泄漏到锻造与熔炼模式
        /// （实测缺陷：精炼开第纳尔后切锻造 = 无消耗锻造，2026-09 修复）。
        /// 模式判定优先实时读父 VM，取不到再退回每帧刷新的静态标志。
        /// </summary>
        internal static bool IsGoldRefineActive
        {
            get
            {
                try
                {
                    RefinementVMMixin mixin = Current;
                    if (mixin == null || !mixin.UseGoldRefine) return false;
                    CraftingVM cvm = mixin.ParentCraftingVM;
                    if (cvm != null) return cvm.IsInRefinementMode;
                    return IsRefinementModeActive;
                }
                catch
                {
                    // 判定本身失败时保守返回 false：宁可走原生，也不要把豁免泄漏到别的模式
                    return false;
                }
            }
        }

        /// <summary>
        /// 当前是否处在「原生会真扣材料、但我们不打算真扣」的模式：金币精炼 或 玩家开了免材料消耗作弊。
        /// 这两种模式下原生 `DoRefinement` 仍会无条件扣材料（不校验库存）⇒ Prefix 必须把不足的垫到刚好够扣。
        /// </summary>
        internal static bool NeedSupplyBeforeNativeDeduct
        {
            get
            {
                if (IsGoldRefineActive) return true;
                try { return SmithModSettings.Instance != null && SmithModSettings.Instance.CheatNoMaterialCost; }
                catch { return false; }
            }
        }

        /// <summary>每帧更新“当前是否精炼界面”静态标志（经委托Target取上层CraftingVM）</summary>
        private void UpdateRefinementModeFlag()
        {
            bool active = false;
            try
            {
                if (_getCurrentHeroField != null)
                {
                    Delegate d = _getCurrentHeroField.GetValue(ViewModel) as Delegate;
                    CraftingVM cvm = d != null ? d.Target as CraftingVM : null;
                    active = cvm != null && cvm.IsInRefinementMode;
                }
            }
            catch { active = false; }
            IsRefinementModeActive = active;
            IsGoldToggleVisible = active;
            // 精炼模式进入/离开的瞬间主动刷新金额文本与可见性
            if (active != _wasRefinementActive)
            {
                _wasRefinementActive = active;
                WeaponDesignValueMixin.RefreshPlayerGold();
            }
        }
        #endregion

        #region 命令方法
        /// <summary>
        /// 打开批量精炼数量选择面板
        /// 由 Harmony 补丁拦截原生按钮后调用
        /// </summary>
        internal void ExecuteShowRefineQuantityPanel(Hero currentHero)
        {
            if (!SmithModSettings.Instance.EnableBatchRefining)
                return;

            // ⚠️ 2026-09-25 变更（维护者要求「解除传奇锻造不能批量的限制，开启批量功能」）：
            //    原先这里有一道「传奇模式 ⇒ 批量精炼面板禁用」的堵点，是照锻造那份"口径一致"复制的。
            //    精炼**不产出带词缀的物品** ⇒ 这道堵点没有存在理由，与锻造那处一并撤掉。
            DebugLog.Info("[SmithMod][Mixin] ExecuteShowRefineQuantityPanel 被调用");
            DebugLog.Info($"[SmithMod][体力调试] 传入英雄名称: {currentHero?.Name.ToString() ?? "空"}, 是否为null: {currentHero == null}");

            _currentCraftingHero = currentHero;

            var _selAction = ViewModel.CurrentSelectedAction;
            bool _actionUsable = UseGoldRefine ? _selAction != null : (_selAction != null && _selAction.IsEnabled);
            if (!_actionUsable)
            {
                DebugLog.Info("[SmithMod][Mixin] 选中配方为空或不可用，终止弹窗");
                InformationManager.DisplayMessage(new InformationMessage(ModText.Refine_SelectRecipe, Colors.Red));
                return;
            }
            DebugLog.Info($"[SmithMod][Mixin] 选中配方有效");

            RefreshMaxRefineQuantity();
            DebugLog.Info($"[SmithMod][Mixin] 计算后最大可精炼数量: {_maxBulkRefineQuantity}");

            // 异常兜底：最大数量为1时直接走原版单次精炼
            if (_maxBulkRefineQuantity <= 1)
            {
                DebugLog.Info("[SmithMod][Mixin] 最大数量<=1，直接执行单次精炼");
                try
                {
                    _isBulkRefining = true;
                    ViewModel.ExecuteSelectedRefinement(currentHero);
                }
                catch (Exception ex)
                {
                    DebugLog.Error($"[SmithMod][Mixin] 单次精炼异常: {ex.Message}\n{ex.StackTrace}");
                }
                finally
                {
                    _isBulkRefining = false;
                }
                RefreshCraftingParentUI(); // 兜底刷新体力UI
                WeaponDesignValueMixin.RefreshPlayerGold(); // 金币精炼后同步金额
                return;
            }

            // 默认选中最大可精炼数量
            BulkRefineQuantity = _maxBulkRefineQuantity;
            IsBulkRefinePanelVisible = true;
            DebugLog.Info("[SmithMod][Mixin] 数量选择面板已设置为显示状态");

            DebugLog.Info($"[SmithMod][面板调试] 打开精炼面板");
            DebugLog.Info($"  体力值: {GetCurrentCraftingStamina()}");
            DebugLog.Info($"  单体消耗: {GetRefiningEnergyCost()}");
            DebugLog.Info($"  最大数量: {_maxBulkRefineQuantity}");
            DebugLog.Info($"  当前数量: {_bulkRefineQuantity}");
            DebugLog.Info($"  面板可见: {IsBulkRefinePanelVisible}");
        }

        /// <summary>
        /// 确认批量精炼
        /// 循环调用原生精炼方法，完成后同步刷新英雄体力UI
        /// </summary>
        [DataSourceMethod]
        public void ExecuteConfirmBulkRefine()
        {
            if (!SmithModSettings.Instance.EnableBatchRefining)
            {
                IsBulkRefinePanelVisible = false;
                return;
            }

            DebugLog.Info("[SmithMod][Mixin] ExecuteConfirmBulkRefine 确认精炼命令触发");

            if (ViewModel.CurrentSelectedAction == null || _bulkRefineQuantity <= 0 || _currentCraftingHero == null)
            {
                DebugLog.Info("[SmithMod][Mixin] 确认精炼参数无效，关闭面板");
                IsBulkRefinePanelVisible = false;
                return;
            }

            int successCount = 0;
            int targetCount = _bulkRefineQuantity;
            DebugLog.Info($"[SmithMod][Mixin] 目标精炼数量: {targetCount}");

            try
            {
                _isBulkRefining = true;

                bool cheatNoMaterial = SmithModSettings.Instance?.CheatNoMaterialCost == true;
                bool cheatNoStamina = SmithModSettings.Instance?.CheatNoStaminaCost == true;

                for (int i = 0; i < targetCount; i++)
                {
                    if (UseGoldRefine)
                    {
                        // 金币精炼：只看剩余金币（材料/体力由 DoRefinement 金币补丁豁免）
                        if ((Hero.MainHero?.Gold ?? 0) < GetCurrentGoldCost())
                        {
                            DebugLog.Info($"[SmithMod][金币精炼] 金币不足，提前终止，成功精炼: {successCount}");
                            break;
                        }
                    }
                    else
                    {
                        if (!cheatNoMaterial && GetMaterialMaxRefineCount() < 1)
                        {
                            DebugLog.Info($"[SmithMod][Mixin] 输入材料已耗尽，提前终止，成功精炼: {successCount}");
                            break;
                        }
                        int currentStamina = GetCurrentCraftingStamina();
                        int costPerItem = GetRefiningEnergyCost();
                        if (!cheatNoStamina && currentStamina < costPerItem)
                        {
                            DebugLog.Info($"[SmithMod][Mixin] 体力不足，提前终止，成功精炼: {successCount}");
                            break;
                        }
                    }

                    // 调用原生单次精炼方法，复用全部官方结算逻辑
                    ViewModel.ExecuteSelectedRefinement(_currentCraftingHero);
                    successCount++;
                }

                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Refine_Success, successCount),
                    Color.FromUint(0xFF00C853)));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Refine_Failed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][批量精炼] 异常: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                _isBulkRefining = false;
                IsBulkRefinePanelVisible = false;
                ViewModel.RefreshValues();
                RefreshCraftingParentUI(); // 批量执行完刷新体力UI，对齐熔炼效果
                WeaponDesignValueMixin.RefreshPlayerGold(); // 金币精炼后同步金额
            }
        }

        /// <summary>
        /// 取消精炼，关闭面板
        /// </summary>
        [DataSourceMethod]
        public void ExecuteCancelBulkRefine()
        {
            DebugLog.Info("[SmithMod][Mixin] ExecuteCancelBulkRefine 取消命令触发");
            IsBulkRefinePanelVisible = false;
            _currentCraftingHero = null;
        }

        /// <summary>
        /// 快捷键直接执行批量精炼（不检查数量面板开关，复用核心执行逻辑）
        /// </summary>
        internal void ExecuteShortcutBulkRefine(int count, Hero hero)
        {
            if (count <= 0 || hero == null || ViewModel.CurrentSelectedAction == null)
            {
                DebugLog.Info($"[SmithMod][快捷键精炼] 参数无效: count={count}, hero={hero != null}, action={ViewModel.CurrentSelectedAction != null}");
                return;
            }

            _currentCraftingHero = hero;
            int successCount = 0;
            DebugLog.Info($"[SmithMod][快捷键精炼] 目标数量: {count}");

            try
            {
                _isBulkRefining = true;

                bool cheatNoMaterial = SmithModSettings.Instance?.CheatNoMaterialCost == true;
                bool cheatNoStamina = SmithModSettings.Instance?.CheatNoStaminaCost == true;

                for (int i = 0; i < count; i++)
                {
                    if (UseGoldRefine)
                    {
                        if ((Hero.MainHero?.Gold ?? 0) < GetCurrentGoldCost())
                        {
                            DebugLog.Info($"[SmithMod][金币精炼] 金币不足，提前终止，成功: {successCount}");
                            break;
                        }
                    }
                    else
                    {
                        if (!cheatNoMaterial && GetMaterialMaxRefineCount() < 1)
                        {
                            DebugLog.Info($"[SmithMod][快捷键精炼] 输入材料已耗尽，提前终止，成功: {successCount}");
                            break;
                        }
                        int currentStamina = GetCurrentCraftingStamina();
                        int costPerItem = GetRefiningEnergyCost();
                        if (!cheatNoStamina && currentStamina < costPerItem)
                        {
                            DebugLog.Info($"[SmithMod][快捷键精炼] 体力不足，提前终止，成功: {successCount}");
                            break;
                        }
                    }

                    ViewModel.ExecuteSelectedRefinement(hero);
                    successCount++;
                }

                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Refine_Success, successCount),
                    Color.FromUint(0xFF00C853)));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Refine_Failed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][快捷键精炼] 异常: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                _isBulkRefining = false;
                IsBulkRefinePanelVisible = false;
                ViewModel.RefreshValues();
                RefreshCraftingParentUI();
                WeaponDesignValueMixin.RefreshPlayerGold();
            }
        }
        #endregion

        #region 内部辅助方法
        private void OnSettingsChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SmithModSettings.EnableBatchRefining))
            {
                IsBulkRefineFeatureEnabled = SmithModSettings.Instance.EnableBatchRefining;
                if (!IsBulkRefineFeatureEnabled && IsBulkRefinePanelVisible)
                {
                    IsBulkRefinePanelVisible = false;
                    _currentCraftingHero = null;
                }
            }
        }

        /// <summary>
        /// 触发父层 CraftingVM 完整状态刷新，完全复现原生精炼按钮的后续逻辑
        /// 调用原生 UpdateAll() 而非 RefreshValues()，同步体力、材料、按钮状态
        /// </summary>
        private void RefreshCraftingParentUI()
        {
            try
            {
                if (_getCurrentHeroField == null) return;

                Delegate getHeroDelegate = _getCurrentHeroField.GetValue(ViewModel) as Delegate;
                if (getHeroDelegate == null) return;

                // 委托的宿主对象就是上层 CraftingVM 实例
                object craftingVM = getHeroDelegate.Target;
                if (craftingVM == null) return;

                // 关键：调用 UpdateAll() 而非 RefreshValues()
                // UpdateAll 包含 UpdateCraftingStamina，是原生精炼后真正执行的刷新方法
                MethodInfo updateAllMethod = craftingVM.GetType().GetMethod("UpdateAll",
                    BindingFlags.Instance | BindingFlags.NonPublic);

                if (updateAllMethod != null)
                {
                    updateAllMethod.Invoke(craftingVM, null);
                    DebugLog.Info("[SmithMod][体力UI] 已触发CraftingVM.UpdateAll()，体力与材料已同步");
                }

                // 顺带通知主按钮文本重取（金币精炼开关切换时“精炼”↔“购买”即时变化）
                try
                {
                    MethodInfo onProp = craftingVM.GetType().GetMethod("OnPropertyChanged",
                        BindingFlags.Instance | BindingFlags.NonPublic, null, new Type[] { typeof(string) }, null);
                    onProp?.Invoke(craftingVM, new object[] { "MainActionText" });
                }
                catch (Exception ex) { DebugLog.Error("[SmithMod][金币精炼] 主按钮文本刷新异常: " + ex.Message); }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][体力UI] 父层刷新异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 计算最大可精炼数量
        /// 取「当前体力允许次数」与「配方输入材料库存允许数」的最小值
        /// <summary>
        /// 公开方法：设置当前英雄并刷新最大可精炼数量（供快捷键补丁调用）
        /// </summary>
        internal void RefreshMaxRefineQuantityPublic(Hero hero)
        {
            _currentCraftingHero = hero;
            RefreshMaxRefineQuantity();
        }

        /// <summary>
        /// 公开方法：获取当前最大可精炼数量（供快捷键补丁调用）
        /// </summary>
        internal int GetMaxBulkRefineQuantity()
        {
            return _maxBulkRefineQuantity;
        }

        /// <summary>
        /// 计算最大可精炼数量
        /// 体力限制为主，材料限制由原生IsEnabled在执行时自动兜底
        /// </summary>
        private void RefreshMaxRefineQuantity()
        {
            if (ViewModel.CurrentSelectedAction == null || _currentCraftingHero == null)
            {
                _maxBulkRefineQuantity = 0;
                OnPropertyChanged(nameof(MaxBulkRefineQuantity));
                return;
            }

            // 金币精炼：不耗材料与体力，仅受金币可支持次数限制
            if (UseGoldRefine)
            {
                int goldUnit = GetCurrentGoldCost();
                int goldNow = Hero.MainHero?.Gold ?? 0;
                _maxBulkRefineQuantity = goldUnit > 0 ? goldNow / goldUnit : 0;
                if (_maxBulkRefineQuantity < 0) _maxBulkRefineQuantity = 0;
                OnPropertyChanged(nameof(MaxBulkRefineQuantity));
                DebugLog.Info($"[SmithMod][金币精炼] 单次成本:{goldUnit}, 金币:{goldNow}, 最大次数:{_maxBulkRefineQuantity}");
                return;
            }

            int energyPerItem = GetRefiningEnergyCost();
            int currentEnergy = GetCurrentCraftingStamina();

            DebugLog.Info($"[SmithMod][Mixin] 数量计算明细: 单个体力消耗={energyPerItem}, 当前体力={currentEnergy}");

            // 计算体力上限
            int energyMaxCount = 1;
            if (energyPerItem > 0 && currentEnergy > 0)
            {
                energyMaxCount = currentEnergy / energyPerItem;
                DebugLog.Info($"[SmithMod][Mixin] 体力允许精炼数量: {energyMaxCount}");
            }
            else
            {
                DebugLog.Info("[SmithMod][Mixin] 体力计算异常，暂按1个兜底");
            }

            // ========== 消耗品（配方输入材料）数量计算 ==========
            int materialMaxCount = GetMaterialMaxRefineCount();
            // ================================================================

            bool noStaminaRefine = false, noMaterialRefine = false;
            try { noStaminaRefine = SmithModSettings.Instance.CheatNoStaminaCost; } catch { }
            try { noMaterialRefine = SmithModSettings.Instance.CheatNoMaterialCost; } catch { }

            // 免体力时体力维度不限制
            if (noStaminaRefine)
            {
                energyMaxCount = int.MaxValue;
            }

            // 体力与材料各自独立受限，取最小值
            int calcRefine = Math.Min(energyMaxCount, materialMaxCount);
            // 开启任一作弊仅用100作为批量天花板，不绕过另一维度
            if (noStaminaRefine || noMaterialRefine)
            {
                calcRefine = Math.Min(calcRefine, CustomSmithingModel.CheatMaxCount);
            }
            _maxBulkRefineQuantity = calcRefine;

            // 最终兜底：保证最小为0，不出现负数
            if (_maxBulkRefineQuantity < 0)
                _maxBulkRefineQuantity = 0;

            OnPropertyChanged(nameof(MaxBulkRefineQuantity));
            DebugLog.Info($"[SmithMod][Mixin] 最终最大可精炼数量: {_maxBulkRefineQuantity}");
        }

        /// <summary>
        /// 获取当前英雄的锻造剩余体力
        /// 通过 ICraftingCampaignBehavior 官方接口直接调用，与原生UI数值完全一致
        /// </summary>
        private int GetCurrentCraftingStamina()
        {
            if (_currentCraftingHero == null)
            {
                DebugLog.Info("[SmithMod][体力] 失败：_currentCraftingHero 为空对象");
                return 0;
            }

            try
            {
                ICraftingCampaignBehavior craftingBehavior = _craftingBehaviorField.GetValue(ViewModel) as ICraftingCampaignBehavior;
                if (craftingBehavior == null)
                {
                    DebugLog.Info("[SmithMod][体力] 失败：锻造行为接口获取为空");
                    return 0;
                }

                int currentStamina = craftingBehavior.GetHeroCraftingStamina(_currentCraftingHero);
                DebugLog.Info($"[SmithMod][体力] 获取成功，当前体力: {currentStamina}");
                return currentStamina;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][体力] 获取异常: {ex.Message}\n{ex.StackTrace}");
                return 0;
            }
        }

        /// <summary>
        /// 获取单次精炼的体力消耗
        /// </summary>
        private int GetRefiningEnergyCost()
        {
            if (ViewModel.CurrentSelectedAction?.RefineFormula == null) return 0;
            try
            {
                Crafting.RefiningFormula formula = ViewModel.CurrentSelectedAction.RefineFormula;
                int result = Campaign.Current.Models.SmithingModel.GetEnergyCostForRefining(ref formula, _currentCraftingHero);
                return result;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][Mixin] 获取精炼消耗异常: {ex.Message}");
                return 0;
            }
        }

        // ========== 消耗品（配方输入材料）相关方法 ==========
        /// <summary>
        /// 根据当前选中配方的输入材料，计算材料库存允许的最大精炼次数
        /// 取所有输入材料可支持次数的最小值，异常或无材料时返回 int.MaxValue（不施加限制）
        /// </summary>
        private int GetMaterialMaxRefineCount()
        {
            if (ViewModel.CurrentSelectedAction?.RefineFormula == null)
            {
                return int.MaxValue;
            }

            try
            {
                var formula = ViewModel.CurrentSelectedAction.RefineFormula;
                int minCount = int.MaxValue;
                var smithingModel = Campaign.Current.Models.SmithingModel;

                // 处理第一个输入材料
                if (formula.Input1Count > 0)
                {
                    CraftingMaterials materialType = formula.Input1;
                    int amountPerRefine = formula.Input1Count;

                    ItemObject materialItem = smithingModel.GetCraftingMaterialItem(materialType);
                    if (materialItem == null)
                    {
                        DebugLog.Info($"[SmithMod][消耗品] 未找到材料 {materialType} 对应的物品，跳过限制");
                    }
                    else
                    {
                        int stockCount = MobileParty.MainParty.ItemRoster.GetItemNumber(materialItem);
                        int availableCount = stockCount / amountPerRefine;

                        DebugLog.Info($"[SmithMod][消耗品] 材料1 [{materialItem.Name}] 库存: {stockCount}, 单次消耗: {amountPerRefine}, 可支持: {availableCount} 次");

                        if (availableCount < minCount)
                        {
                            minCount = availableCount;
                        }
                    }
                }

                // 处理第二个输入材料
                if (formula.Input2Count > 0)
                {
                    CraftingMaterials materialType = formula.Input2;
                    int amountPerRefine = formula.Input2Count;

                    ItemObject materialItem = smithingModel.GetCraftingMaterialItem(materialType);
                    if (materialItem == null)
                    {
                        DebugLog.Info($"[SmithMod][消耗品] 未找到材料 {materialType} 对应的物品，跳过限制");
                    }
                    else
                    {
                        int stockCount = MobileParty.MainParty.ItemRoster.GetItemNumber(materialItem);
                        int availableCount = stockCount / amountPerRefine;

                        DebugLog.Info($"[SmithMod][消耗品] 材料2 [{materialItem.Name}] 库存: {stockCount}, 单次消耗: {amountPerRefine}, 可支持: {availableCount} 次");

                        if (availableCount < minCount)
                        {
                            minCount = availableCount;
                        }
                    }
                }

                if (minCount == int.MaxValue)
                {
                    DebugLog.Info("[SmithMod][消耗品] 当前配方无有效输入材料，不施加材料数量限制");
                }
                else
                {
                    DebugLog.Info($"[SmithMod][消耗品] 材料综合允许最大精炼次数: {minCount}");
                }

                return minCount;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][消耗品] 计算材料最大次数异常: {ex.Message}\n{ex.StackTrace}");
                return int.MaxValue;
            }
        }
        // ==================================================
        #endregion

        #region 生命周期
        public override void OnRefresh()
        {
            base.OnRefresh();

            if (IsBulkRefinePanelVisible)
            {
                RefreshMaxRefineQuantity();
            }
            if (UseGoldRefine)
            {
                WeaponDesignValueMixin.RefreshPlayerGold();
            }
        }

        /// <summary>
        /// 每帧由SubModule调用，检测快捷键
        /// </summary>
        public static void TickShortcuts()
        {
            if (Current != null) Current.UpdateRefinementModeFlag();
            if (Current == null || !Current.IsBulkRefinePanelVisible)
            {
                // 面板关闭时重置按键状态
                if (Current != null)
                {
                    Current._enterPressedLastFrame = false;
                    Current._escPressedLastFrame = false;
                }
                return;
            }

            // 快捷键检测：回车/空格确认，ESC取消
            bool enterDown = KeyboardInput.IsEnterPressed() || KeyboardInput.IsSpacePressed();
            bool escDown = KeyboardInput.IsEscPressed();

            // 调试日志：输出按键状态

            // 只在按下的第一帧触发，防止长按重复
            if (enterDown && !Current._enterPressedLastFrame)
            {
                DebugLog.Info("[SmithMod][快捷键调试] 触发批量精炼确认！");
                Current.ExecuteConfirmBulkRefine();
            }
            if (escDown && !Current._escPressedLastFrame)
            {
                DebugLog.Info("[SmithMod][快捷键调试] 触发批量精炼取消！");
                Current.ExecuteCancelBulkRefine();
            }

            Current._enterPressedLastFrame = enterDown;
            Current._escPressedLastFrame = escDown;
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            _isBulkRefining = false;
            _currentCraftingHero = null;
            if (ViewModel != null)
            {
                SmithModSettings.Instance.PropertyChanged -= OnSettingsChanged;
                _instanceMap.Remove(ViewModel);
                DebugLog.Info("[SmithMod][Mixin] RefinementVMMixin 已销毁，从映射表移除");
            }
            if (Current == this)
            {
                Current = null;
                IsRefinementModeActive = false;
            }
        }
        #endregion
    }
}