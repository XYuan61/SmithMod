using System;
using System.Collections.Generic;
using System.Reflection;
using SmithMod;
using System.ComponentModel;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Smelting;
using TaleWorlds.Library;
using TaleWorlds.Core;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using Helpers;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 熔炼界面批量熔炼功能扩展
    /// 注入到 SmeltingVM 中，提供数量选择面板与批量执行能力
    /// </summary>
    [ViewModelMixin("RefreshValues")]
    public class SmeltingVMMixin : BaseViewModelMixin<SmeltingVM>
    {
        #region 静态实例映射
        /// <summary>
        /// VM 与 Mixin 实例的映射表，供 Harmony 补丁获取对应实例
        /// </summary>
        private static readonly Dictionary<SmeltingVM, SmeltingVMMixin> _instanceMap
            = new Dictionary<SmeltingVM, SmeltingVMMixin>();

        /// <summary>
        /// 根据 VM 实例获取对应的 Mixin 实例
        /// </summary>
        internal static SmeltingVMMixin GetInstance(SmeltingVM vm)
        {
            if (vm == null) return null;
            _instanceMap.TryGetValue(vm, out var mixin);
            return mixin;
        }
        #endregion

        #region 字段与缓存
        private bool _isBulkSmeltPanelVisible;
        // 内部存储始终使用 int，保证业务逻辑精度
        private int _bulkSmeltQuantity;
        private int _maxBulkSmeltQuantity;
        private string _bulkSmeltQuantityText;
        private Hero _currentCraftingHero;
        private bool _isBulkSmeltFeatureEnabled;


        /// <summary>
        /// 批量熔炼执行标志位，防止循环调用时递归弹出面板
        /// </summary>
        internal bool _isBulkSmelting;

        // 反射缓存：原生内部熔炼方法、锻造行为字段
        private static readonly MethodInfo _smeltInternalMethod;
        private static readonly FieldInfo _smithingBehaviorField;
        // 原生选中熔炼项方法（跨种类批量时主动选中下一项）
        private static readonly MethodInfo _onItemSelectionMethod;
        // 原生“熔炼后更新值”委托（CraftingVM传入，更新材料/体力/主按钮），批量收尾时只调一次
        private static readonly FieldInfo _updateValuesOnSmeltActionField;
        // 快捷键防抖标记
        private bool _enterPressedLastFrame;
        private bool _escPressedLastFrame;

        /// <summary>
        /// 当前熔炼VM实例，供每帧Tick调用
        /// </summary>
        public static SmeltingVMMixin Current { get; private set; }

        // ========== 新增：消耗品限制配置 ==========
        /// <summary>
        /// 单次熔炼消耗的消耗品数量
        /// </summary>
        private const int ConsumableCostPerSmelt = 1;

        /// <summary>
        /// 熔炼消耗品的物品字符串ID，默认为木炭
        /// </summary>
        private const string SmeltConsumableItemId = "charcoal";
        // ==========================================

        // 静态构造：初始化反射缓存并打印结果
        static SmeltingVMMixin()
        {
            _smeltInternalMethod = typeof(SmeltingVM)
                .GetMethod("SmeltSelectedItems", BindingFlags.Instance | BindingFlags.NonPublic);
            _smithingBehaviorField = typeof(SmeltingVM)
                .GetField("_smithingBehavior", BindingFlags.Instance | BindingFlags.NonPublic);
            _onItemSelectionMethod = typeof(SmeltingVM)
                .GetMethod("OnItemSelection", BindingFlags.Instance | BindingFlags.NonPublic);
            _updateValuesOnSmeltActionField = typeof(SmeltingVM)
                .GetField("_updateValuesOnSmeltItemAction", BindingFlags.Instance | BindingFlags.NonPublic);

            DebugLog.Info($"[SmithMod][Mixin] 反射缓存初始化: SmeltSelectedItems={(_smeltInternalMethod != null ? "成功" : "失败")}, _smithingBehavior={(_smithingBehaviorField != null ? "成功" : "失败")}");
        }
        #endregion

        public SmeltingVMMixin(SmeltingVM vm) : base(vm)
        {
            // 初始化MCM配置状态
            IsBulkSmeltFeatureEnabled = SmithModSettings.Instance.EnableBatchSmelting;
            // 监听配置变更，开关切换即时生效
            SmithModSettings.Instance.PropertyChanged += OnSettingsChanged;

            _bulkSmeltQuantity = 1;
            _bulkSmeltQuantityText = "1";
            _instanceMap[vm] = this;
            Current = this;

            DebugLog.Info("[SmithMod][Mixin] SmeltingVMMixin 实例化成功，已加入映射表");
        }

        #region UI 绑定属性（已重命名，避免与原生属性冲突）
        [DataSourceProperty]
        public bool IsBulkSmeltPanelVisible
        {
            get => _isBulkSmeltPanelVisible;
            set
            {
                if (_isBulkSmeltPanelVisible != value)
                {
                    _isBulkSmeltPanelVisible = value;
                    OnPropertyChanged(nameof(IsBulkSmeltPanelVisible));
                    DebugLog.Info($"[SmithMod][Mixin] 面板可见性变更: {value}");
                }
            }
        }

        /// <summary>
        /// 批量熔炼功能总开关（UI按钮可见性绑定）
        /// </summary>
        [DataSourceProperty]
        public bool IsBulkSmeltFeatureEnabled
        {
            get => _isBulkSmeltFeatureEnabled;
            private set
            {
                if (_isBulkSmeltFeatureEnabled != value)
                {
                    _isBulkSmeltFeatureEnabled = value;
                    OnPropertyChanged(nameof(IsBulkSmeltFeatureEnabled));
                }
            }
        }


        /// <summary>
        /// 当前选中批量熔炼数量，对外暴露 float 兼容 UI 数值控件双向绑定
        /// 内部存储与计算始终使用 int，避免精度问题
        /// </summary>
        [DataSourceProperty]
        public float BulkSmeltQuantity
        {
            get => _bulkSmeltQuantity;
            set
            {
                // 浮点转整数，四舍五入保证数值稳定
                int intValue = (int)Math.Round(value);
                // 整数钳位
                int safeValue = intValue < 1 ? 1 : (intValue > _maxBulkSmeltQuantity ? _maxBulkSmeltQuantity : intValue);

                if (_bulkSmeltQuantity != safeValue)
                {
                    _bulkSmeltQuantity = safeValue;
                    _bulkSmeltQuantityText = safeValue.ToString();
                    OnPropertyChanged(nameof(BulkSmeltQuantity));
                    OnPropertyChanged(nameof(BulkSmeltQuantityText));
                }
            }
        }

        /// <summary>
        /// 最大可熔炼数量，对外暴露 float 兼容 UI 绑定
        /// </summary>
        [DataSourceProperty]
        public float MaxBulkSmeltQuantity
        {
            get => _maxBulkSmeltQuantity;
            set
            {
                int intValue = (int)Math.Round(value);
                if (_maxBulkSmeltQuantity != intValue)
                {
                    _maxBulkSmeltQuantity = intValue;
                    OnPropertyChanged(nameof(MaxBulkSmeltQuantity));
                    // 当前数量超过上限时自动修正
                    if (_bulkSmeltQuantity > intValue)
                        BulkSmeltQuantity = intValue;
                }
            }
        }

        [DataSourceProperty]
        public string BulkSmeltQuantityText
        {
            get => _bulkSmeltQuantityText;
            set
            {
                if (_bulkSmeltQuantityText != value)
                {
                    _bulkSmeltQuantityText = value;
                    if (int.TryParse(value, out int num))
                    {
                        BulkSmeltQuantity = num;
                    }
                    OnPropertyChanged(nameof(BulkSmeltQuantityText));
                }
            }
        }
        #endregion

        #region 命令方法
        /// <summary>
        /// 打开批量熔炼数量选择面板
        /// 由 Harmony 补丁拦截原生按钮后调用
        /// </summary>
        internal void ExecuteShowSmeltQuantityPanel(Hero currentHero)
        {
            if (!SmithModSettings.Instance.EnableBatchSmelting)
                return;

            // ⚠️ 2026-09-25 变更（维护者要求「解除传奇锻造不能批量的限制，开启批量功能」）：
            //    原先这里有一道「传奇模式 ⇒ 批量熔炼面板禁用」的堵点，是照锻造那份"口径一致"复制的。
            //    熔炼**不产出带词缀的物品**（词缀只作用于锻造武器与装备制作成品）⇒ 这道堵点没有存在理由，
            //    与锻造那处一并撤掉。
            DebugLog.Info("[SmithMod][Mixin] ExecuteShowSmeltQuantityPanel 被调用");
            DebugLog.Info($"[SmithMod][体力调试] 传入英雄名称: {currentHero?.Name.ToString() ?? "空"}, 是否为null: {currentHero == null}");

            _currentCraftingHero = currentHero;

            if (ViewModel.CurrentSelectedItem == null || ViewModel.CurrentSelectedItem.NumOfItems <= 0)
            {
                DebugLog.Info("[SmithMod][Mixin] 选中物品为空或数量为0，终止弹窗");
                InformationManager.DisplayMessage(new InformationMessage(ModText.Smelt_SelectItem, Colors.Red));
                return;
            }
            DebugLog.Info($"[SmithMod][Mixin] 选中物品有效，堆叠数量: {ViewModel.CurrentSelectedItem.NumOfItems}");

            // 原生 TrySmeltingSelectedItems 对锁定件会弹确认框；批量入口拦截了原生调用，
            // 这里必须保持「锁定即保护」：当前选中为锁定件时拒绝批量（尤其不能落入下方 max<=1 直接熔炼路径）。
            if (ViewModel.CurrentSelectedItem.IsLocked)
            {
                int lockedCount = ViewModel.CurrentSelectedItem.NumOfItems;
                DebugLog.Info($"[SmithMod][Mixin] 当前选中为锁定件，跳过并拒绝批量熔炼；堆叠数量: {lockedCount}");
                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Smelt_SkippedLocked, lockedCount), Colors.Red));
                _currentCraftingHero = null;
                IsBulkSmeltPanelVisible = false;
                return;
            }

            RefreshMaxSmeltQuantity();
            DebugLog.Info($"[SmithMod][Mixin] 计算后最大可熔炼数量: {_maxBulkSmeltQuantity}");

            // 异常兜底：最大数量为1时直接走原版单次熔炼
            if (_maxBulkSmeltQuantity <= 1)
            {
                DebugLog.Info("[SmithMod][Mixin] 最大数量<=1，直接执行单次熔炼");
                // 防御性兜底：上方已拦锁定选中；此处再确认一次，避免锁定件经反射 SmeltSelectedItems 无确认熔掉。
                if (ViewModel.CurrentSelectedItem == null || ViewModel.CurrentSelectedItem.IsLocked)
                {
                    DebugLog.Info("[SmithMod][Mixin] 最大数量<=1 但选中为空或锁定，拒绝直接熔炼");
                    return;
                }
                try
                {
                    _isBulkSmelting = true;
                    if (_smeltInternalMethod != null)
                    {
                        _smeltInternalMethod.Invoke(ViewModel, new object[] { currentHero });
                    }
                }
                catch (Exception ex)
                {
                    DebugLog.Error($"[SmithMod][Mixin] 单次熔炼异常: {ex.Message}\n{ex.StackTrace}");
                }
                finally
                {
                    _isBulkSmelting = false;
                }
                return;
            }

            // 默认选中最大可熔炼数量
            BulkSmeltQuantity = _maxBulkSmeltQuantity;
            IsBulkSmeltPanelVisible = true;
            DebugLog.Info("[SmithMod][Mixin] 数量选择面板已设置为显示状态");

            DebugLog.Info($"[SmithMod][面板调试] 打开面板");
            DebugLog.Info($"  堆叠数: {ViewModel.CurrentSelectedItem?.NumOfItems ?? 0}");
            DebugLog.Info($"  体力值: {GetCurrentCraftingStamina()}");
            DebugLog.Info($"  单体消耗: {GetSmeltingEnergyCost()}");
            DebugLog.Info($"  最大数量: {_maxBulkSmeltQuantity}");
            DebugLog.Info($"  当前数量: {_bulkSmeltQuantity}");
            DebugLog.Info($"  面板可见: {IsBulkSmeltPanelVisible}");
        }

        /// <summary>
        /// 确认批量熔炼
        /// 循环调用原生内部熔炼方法，完全复用官方逻辑
        /// </summary>
        [DataSourceMethod]
        public void ExecuteConfirmBulkSmelt()
        {
            if (!SmithModSettings.Instance.EnableBatchSmelting)
            {
                IsBulkSmeltPanelVisible = false;
                return;
            }

            DebugLog.Info("[SmithMod][Mixin] ExecuteConfirmBulkSmelt 确认熔炼命令触发");

            if (_bulkSmeltQuantity <= 0 || _currentCraftingHero == null)
            {
                DebugLog.Info("[SmithMod][Mixin] 确认熔炼参数无效，关闭面板");
                IsBulkSmeltPanelVisible = false;
                return;
            }

            int targetCount = _bulkSmeltQuantity;
            DebugLog.Info($"[SmithMod][Mixin] 目标熔炼数量: {targetCount}");
            int successCount = RunBulkSmelt(targetCount, _currentCraftingHero);

            InformationManager.DisplayMessage(new InformationMessage(
                string.Format(ModText.Smelt_Success, successCount),
                Color.FromUint(0xFF00C853)));
        }

        /// <summary>
        /// 取消熔炼，关闭面板
        /// </summary>
        [DataSourceMethod]
        public void ExecuteCancelBulkSmelt()
        {
            DebugLog.Info("[SmithMod][Mixin] ExecuteCancelBulkSmelt 取消命令触发");
            IsBulkSmeltPanelVisible = false;
            _currentCraftingHero = null;
        }

        /// <summary>
        /// 快捷键直接执行批量熔炼（不检查数量面板开关，复用核心执行逻辑）
        /// </summary>
        internal void ExecuteShortcutBulkSmelt(int count, Hero hero)
        {
            if (count <= 0 || hero == null)
            {
                DebugLog.Info($"[SmithMod][快捷键熔炼] 参数无效: count={count}, hero={hero != null}");
                return;
            }

            _currentCraftingHero = hero;
            DebugLog.Info($"[SmithMod][快捷键熔炼] 目标数量: {count}");
            int successCount = RunBulkSmelt(count, hero);

            InformationManager.DisplayMessage(new InformationMessage(
                string.Format(ModText.Smelt_Success, successCount),
                Color.FromUint(0xFF00C853)));
        }

        /// <summary>
        /// 读取「按种类批量熔炼」开关状态。
        ///
        /// ⚠️ 2026-09-23 按要求改成 **MCM 设置项**（`SmithModSettings.BatchSmeltByType`，「批量操作」组）——
        ///    原来的熔炼界面按钮（`SmeltBatchByTypeButtonExtension`）与该 mixin 属性 `BatchByType` 已一并删除。
        /// ⚠️ 默认值 `false` = 跨种类按列表顺序连续熔炼 —— 这是原界面开关 `_batchByType` 的**实际初值**
        ///    （原注释写"默认true"与代码不符，这里以代码事实为准）。
        /// </summary>
        private bool GetBatchByType()
        {
            try { return SmithModSettings.Instance.BatchSmeltByType; }
            catch { return false; }
        }

        /// <summary>
        /// 批量熔炼统一核心：面板确认与快捷键都走这里。
        /// 注意两种模式的**实际**行为（历史上注释与代码不一致，已按代码事实修正）：
        /// - 「按种类批量」开启：只熔当前选中种类（熔完/换种类即停），且锁定武器会被跳过并提示；
        /// - 「按种类批量」关闭（**默认值 false**）：跨种类按列表顺序连续熔炼，自动跳过锁定武器。
        /// </summary>
        private int RunBulkSmelt(int targetCount, Hero hero)
        {
            bool batchByType = GetBatchByType();
            bool cheatNoStamina = false;
            try { cheatNoStamina = SmithModSettings.Instance.CheatNoStaminaCost; } catch { }

            // 批量开始前一次性快照“待熔元素队列”。循环中直接调用底层 DoSmelting，
            // 不再调用会逐件重建整个背包列表的原生 SmeltSelectedItems，从根上消除每件一次的全量刷新。
            var queue = new List<EquipmentElement>();
            int skippedLocked = 0; // 因"锁定"被跳过的件数（用于给玩家明确提示，避免"点了没反应"）
            try
            {
                if (batchByType && ViewModel.CurrentSelectedItem != null)
                {
                    // 按种类批量：同样要跳过锁定武器。
                    // ⚠️ 原实现漏了这层判断，而本 Prefix 恒 return false 会吃掉原生
                    // `TrySmeltingSelectedItems` 的锁定确认框（SmeltingVM.cs:235-242）⇒ 锁定武器会被**无确认熔毁**。
                    // 锁定语义是"保护"，故与跨种类分支保持一致：静默跳过并明确提示玩家。
                    SmeltingItemVM sel = ViewModel.CurrentSelectedItem;
                    if (sel.IsLocked)
                    {
                        skippedLocked = sel.NumOfItems;
                    }
                    else
                    {
                        for (int k = 0; k < sel.NumOfItems && queue.Count < targetCount; k++)
                            queue.Add(sel.EquipmentElement);
                    }
                }
                else
                {
                    // 跨种类：按列表顺序，跳过锁定武器，展开各堆叠到"件"，累计到目标数量
                    foreach (SmeltingItemVM si in ViewModel.SmeltableItemList)
                    {
                        if (si == null) continue;
                        if (si.IsLocked)
                        {
                            skippedLocked += si.NumOfItems;
                            continue;
                        }
                        for (int k = 0; k < si.NumOfItems && queue.Count < targetCount; k++)
                            queue.Add(si.EquipmentElement);
                        if (queue.Count >= targetCount) break;
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][批量熔炼] 快照待熔队列异常: {ex.Message}\n{ex.StackTrace}");
            }

            if (skippedLocked > 0)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Smelt_SkippedLocked, skippedLocked), Colors.Red));
                DebugLog.Info($"[SmithMod][批量熔炼] 已跳过锁定武器 {skippedLocked} 件（锁定即保护，不参与批量熔炼）");
            }

            ICraftingCampaignBehavior behavior = _smithingBehaviorField?.GetValue(ViewModel) as ICraftingCampaignBehavior;
            int costPerItem = GetSmeltingEnergyCost();
            int successCount = 0;
            try
            {
                _isBulkSmelting = true;
                foreach (EquipmentElement element in queue)
                {
                    // 体力检查（免体力作弊时跳过）
                    if (!cheatNoStamina && GetCurrentCraftingStamina() < costPerItem)
                    {
                        DebugLog.Info($"[SmithMod][批量熔炼] 体力不足，提前终止，成功{successCount}");
                        break;
                    }
                    if (behavior == null)
                    {
                        DebugLog.Info("[SmithMod][批量熔炼] 锻造行为接口为空，终止");
                        break;
                    }
                    // 只做底层熔炼（扣武器、返材料、解锁部件），不触碰UI列表
                    behavior.DoSmelting(hero, element);
                    successCount++;
                }
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Smelt_Failed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][批量熔炼] 异常: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                _isBulkSmelting = false;
                IsBulkSmeltPanelVisible = false;
                // 整批只重建/刷新一次
                FinalizeSmeltBatch();
            }
            return successCount;
        }

        /// <summary>
        /// 熔炼（单件或整批）结束后统一收尾：原生原本每熔一件都 RefreshList 遍历整个背包重建VM，
        /// 这里改为整批结束后只重建一次列表、排序、恢复选中并同步材料/体力/主按钮。
        /// </summary>
        private void FinalizeSmeltBatch()
        {
            try
            {
                ViewModel.RefreshList();
                try { ViewModel.SortController?.SortByCurrentState(); } catch { }

                // 重建后恢复选中（原生 SmeltSelectedItems 末尾会重新选中，这里等价补一次）
                if (ViewModel.CurrentSelectedItem == null
                    && ViewModel.SmeltableItemList != null
                    && ViewModel.SmeltableItemList.Count > 0
                    && _onItemSelectionMethod != null)
                {
                    _onItemSelectionMethod.Invoke(ViewModel, new object[] { ViewModel.SmeltableItemList[0] });
                }

                ViewModel.RefreshValues();

                // 触发 CraftingVM 传入的“熔炼后更新值”委托，同步材料/体力/主按钮（原本每件触发，现整批一次）
                if (_updateValuesOnSmeltActionField != null)
                {
                    Action updateAction = _updateValuesOnSmeltActionField.GetValue(ViewModel) as Action;
                    updateAction?.Invoke();
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][批量熔炼] 收尾刷新异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 跨种类模式：确保当前选中项是一个可熔炼的非锁定项；
        /// 若不是则在列表中按顺序找第一个非锁定且有数量的项并选中，找到返回true。
        /// </summary>
        private bool EnsureNextSmeltable(SmeltingItemVM cur)
        {
            if (cur != null && !cur.IsLocked && cur.NumOfItems > 0)
                return true;

            if (ViewModel.SmeltableItemList == null)
                return false;

            foreach (SmeltingItemVM si in ViewModel.SmeltableItemList)
            {
                if (si != null && !si.IsLocked && si.NumOfItems > 0)
                {
                    SelectSmeltItem(si);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 主动选中一个熔炼项（反射调用原生 OnItemSelection，保证选中状态与原生一致）
        /// </summary>
        private void SelectSmeltItem(SmeltingItemVM item)
        {
            try
            {
                if (_onItemSelectionMethod != null)
                {
                    _onItemSelectionMethod.Invoke(ViewModel, new object[] { item });
                }
                else
                {
                    ViewModel.CurrentSelectedItem = item;
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][跨种类] 选中下一项异常: " + ex.Message);
            }
        }
        #endregion

        #region 内部辅助方法
        private void OnSettingsChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SmithModSettings.EnableBatchSmelting))
            {
                IsBulkSmeltFeatureEnabled = SmithModSettings.Instance.EnableBatchSmelting;
                // 功能关闭时强制关闭已打开的数量面板
                if (!IsBulkSmeltFeatureEnabled && IsBulkSmeltPanelVisible)
                {
                    IsBulkSmeltPanelVisible = false;
                    _currentCraftingHero = null;
                }
            }
        }

        /// <summary>
        /// 公开方法：设置当前英雄并刷新最大可熔炼数量（供快捷键补丁调用）
        /// </summary>
        internal void RefreshMaxSmeltQuantityPublic(Hero hero)
        {
            _currentCraftingHero = hero;
            RefreshMaxSmeltQuantity();
        }

        /// <summary>
        /// 公开方法：获取当前最大可熔炼数量（供快捷键补丁调用）
        /// </summary>
        internal int GetMaxBulkSmeltQuantity()
        {
            return _maxBulkSmeltQuantity;
        }

        /// <summary>
        /// 计算最大可熔炼数量
        /// 取「背包物品堆叠数」「当前体力允许熔炼数」「消耗品库存允许数」的最小值
        /// </summary>
        private void RefreshMaxSmeltQuantity()
        {
            if (_currentCraftingHero == null)
            {
                _maxBulkSmeltQuantity = 0;
                OnPropertyChanged(nameof(MaxBulkSmeltQuantity));
                return;
            }

            bool batchByTypeForMax = GetBatchByType();

            int stackCount;
            if (batchByTypeForMax)
            {
                // 按种类：只看当前选中种类的堆叠数
                if (ViewModel.CurrentSelectedItem == null)
                {
                    _maxBulkSmeltQuantity = 0;
                    OnPropertyChanged(nameof(MaxBulkSmeltQuantity));
                    return;
                }
                stackCount = ViewModel.CurrentSelectedItem.NumOfItems;
            }
            else
            {
                // 跨种类：统计列表中全部非锁定物品件数之和
                stackCount = 0;
                if (ViewModel.SmeltableItemList != null)
                {
                    foreach (SmeltingItemVM si in ViewModel.SmeltableItemList)
                    {
                        if (si != null && !si.IsLocked) stackCount += si.NumOfItems;
                    }
                }
                DebugLog.Info($"[SmithMod][跨种类] 列表非锁定物品总件数={stackCount}");
            }
            int energyPerItem = GetSmeltingEnergyCost();
            int currentEnergy = GetCurrentCraftingStamina();

            DebugLog.Info($"[SmithMod][Mixin] 数量计算明细: 堆叠数={stackCount}, 单个体力消耗={energyPerItem}, 当前体力={currentEnergy}");

            // 先计算体力上限，异常时暂记兜底值，后续受其他限制修正
            int energyMaxCount = 1;
            if (energyPerItem > 0 && currentEnergy > 0)
            {
                energyMaxCount = currentEnergy / energyPerItem;
                DebugLog.Info($"[SmithMod][Mixin] 体力允许熔炼数量: {energyMaxCount}");
            }
            else
            {
                DebugLog.Info("[SmithMod][Mixin] 体力计算异常，暂按1个兜底，后续受其他限制修正");
            }

            // 计算消耗品上限：动态读取单次消耗，与原生界面保持一致
            int consumableCount = GetSmeltingConsumableCount();
            int singleConsumableCost = GetSingleSmeltConsumableCost();
            int consumableMaxCount = singleConsumableCost > 0 ? consumableCount / singleConsumableCost : int.MaxValue;
            DebugLog.Info($"[SmithMod][消耗品] 库存数量: {consumableCount}, 单次消耗: {singleConsumableCost}, 允许熔炼数量: {consumableMaxCount}");

            bool noStaminaSmelt = false, noMaterialSmelt = false;
            try { noStaminaSmelt = SmithModSettings.Instance.CheatNoStaminaCost; } catch { }
            try { noMaterialSmelt = SmithModSettings.Instance.CheatNoMaterialCost; } catch { }

            // 免体力时体力维度不限制（否则消耗为0会被兜底成1）
            if (noStaminaSmelt)
            {
                energyMaxCount = int.MaxValue;
            }
            // 免素材时材料维度不限制
            if (noMaterialSmelt)
            {
                consumableMaxCount = int.MaxValue;
            }

            // 堆叠、体力、材料三个维度各自独立受限，取最小值
            int calcSmelt = Math.Min(Math.Min(stackCount, energyMaxCount), consumableMaxCount);

            // 开启任一作弊时仅用100作为批量天花板，不再绕过其余维度限制
            if (noStaminaSmelt || noMaterialSmelt)
            {
                calcSmelt = Math.Min(calcSmelt, CustomSmithingModel.CheatMaxCount);
                DebugLog.Info("[SmithMod][作弊] 熔炼作弊批量天花板: " + CustomSmithingModel.CheatMaxCount);
            }
            _maxBulkSmeltQuantity = calcSmelt;

            // 最终兜底：保证最小为0，不出现负数
            if (_maxBulkSmeltQuantity < 0)
                _maxBulkSmeltQuantity = 0;

            OnPropertyChanged(nameof(MaxBulkSmeltQuantity));
            DebugLog.Info($"[SmithMod][Mixin] 最终最大可熔炼数量: {_maxBulkSmeltQuantity}");
        }

        /// <summary>
        /// 获取当前英雄的锻造剩余体力
        /// 通过 ICraftingCampaignBehavior 官方接口直接调用，零反射，与原生UI数值完全一致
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
                // 复用已反射的字段，强转为官方接口直接调用
                ICraftingCampaignBehavior craftingBehavior = _smithingBehaviorField.GetValue(ViewModel) as ICraftingCampaignBehavior;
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
        /// 获取单个物品的熔炼体力消耗
        /// </summary>
        private int GetSmeltingEnergyCost()
        {
            if (ViewModel.CurrentSelectedItem == null) return 0;
            try
            {
                ItemObject item = ViewModel.CurrentSelectedItem.EquipmentElement.Item;
                int result = Campaign.Current.Models.SmithingModel.GetEnergyCostForSmelting(item, _currentCraftingHero);
                return result;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][Mixin] 获取熔炼消耗异常: {ex.Message}");
                return 0;
            }
        }

        // ========== 新增：获取熔炼消耗品库存数量 ==========
        /// <summary>
        /// 获取玩家队伍中熔炼消耗品的总数量
        /// 异常或物品不存在时返回 int.MaxValue，即不施加限制，保证基础功能可用
        /// </summary>
        private int GetSmeltingConsumableCount()
        {
            try
            {
                // 官方标准API：通过全局对象管理器根据字符串ID获取物品，修复编译错误
                ItemObject consumableItem = Game.Current.ObjectManager.GetObject<ItemObject>(SmeltConsumableItemId);
                if (consumableItem == null)
                {
                    DebugLog.Info($"[SmithMod][消耗品] 未找到ID为{SmeltConsumableItemId}的物品，跳过消耗品限制");
                    return int.MaxValue;
                }

                int totalCount = 0;
                foreach (ItemRosterElement element in MobileParty.MainParty.ItemRoster)
                {
                    if (element.EquipmentElement.Item == consumableItem)
                    {
                        totalCount += element.Amount;
                    }
                }

                DebugLog.Info($"[SmithMod][消耗品] 背包木炭总数量: {totalCount}");
                return totalCount;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][消耗品] 获取数量异常: {ex.Message}\n{ex.StackTrace}");
                return int.MaxValue;
            }
        }

        /// <summary>
        /// 从当前选中物品的输入材料中，读取单次熔炼的木炭消耗量
        /// 复用原生 InputMaterials 的 ResourceChangeAmount 字段，与游戏界面显示的消耗完全一致
        /// 读取失败时 fallback 到常量默认值
        /// </summary>
        private int GetSingleSmeltConsumableCost()
        {
            // 仅"不消耗素材"时免除木炭；只开"不消耗体力"仍须受木炭库存限制
            if (SmithModSettings.Instance.CheatNoMaterialCost)
            {
                DebugLog.Info("[SmithMod][作弊] 熔炼开启不消耗素材，木炭消耗设为0");
                return 0;
            }

            try
            {
                if (ViewModel.CurrentSelectedItem?.InputMaterials == null)
                {
                    DebugLog.Info("[SmithMod][消耗品] 选中物品或输入材料列表为空，单次消耗兜底为常量值");
                    return ConsumableCostPerSmelt;
                }

                foreach (var material in ViewModel.CurrentSelectedItem.InputMaterials)
                {
                    if (material.ResourceMaterialTypeAsStr.Equals("Charcoal", StringComparison.OrdinalIgnoreCase))
                    {
                        // 浮点转整数先四舍五入，避免精度损失
                        int cost = Math.Abs((int)Math.Round((double)material.ResourceChangeAmount));
                        DebugLog.Info($"[SmithMod][消耗品] 读取单次熔炼木炭消耗: {cost}");
                        return cost > 0 ? cost : ConsumableCostPerSmelt;
                    }
                }

                DebugLog.Info("[SmithMod][消耗品] 未在输入材料中找到木炭，单次消耗兜底为常量值");
                return ConsumableCostPerSmelt;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][消耗品] 读取单次消耗异常: {ex.Message}\n{ex.StackTrace}");
                return ConsumableCostPerSmelt;
            }
        }
        // ==================================================
        #endregion

        #region 生命周期
        public override void OnRefresh()
        {
            base.OnRefresh();

            if (IsBulkSmeltPanelVisible)
            {
                RefreshMaxSmeltQuantity();
            }
        }

        /// <summary>
        /// 每帧由SubModule调用，检测快捷键
        /// </summary>
        public static void TickShortcuts()
        {
            if (Current == null || !Current.IsBulkSmeltPanelVisible)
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
                DebugLog.Info("[SmithMod][快捷键调试] 触发批量熔炼确认！");
                Current.ExecuteConfirmBulkSmelt();
            }
            if (escDown && !Current._escPressedLastFrame)
            {
                DebugLog.Info("[SmithMod][快捷键调试] 触发批量熔炼取消！");
                Current.ExecuteCancelBulkSmelt();
            }

            Current._enterPressedLastFrame = enterDown;
            Current._escPressedLastFrame = escDown;
        }

        /// <summary>
        /// 主动刷新熔炼列表，合并背包后调用，显示最新数据
        /// </summary>
        public void RefreshSmeltingList()
        {
            ViewModel.RefreshList();
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            _isBulkSmelting = false;
            _currentCraftingHero = null;
            if (ViewModel != null)
            {
                SmithModSettings.Instance.PropertyChanged -= OnSettingsChanged;
                _instanceMap.Remove(ViewModel);
                DebugLog.Info("[SmithMod][Mixin] SmeltingVMMixin 已销毁，从映射表移除");
            }
            if (Current == this)
            {
                Current = null;
            }
        }
        #endregion
    }
}