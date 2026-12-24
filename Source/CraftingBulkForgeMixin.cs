using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SmithMod;
using System.ComponentModel;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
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
    /// 锻造界面批量锻造功能扩展
    /// 注入到 WeaponDesignVM 中，提供数量选择面板与批量执行能力
    /// 每次锻造后自动关闭结果弹窗，完成后自动合并相同武器
    /// </summary>
    [ViewModelMixin("RefreshValues")]
    public class CraftingBulkForgeMixin : BaseViewModelMixin<WeaponDesignVM>
    {
        #region 静态实例映射
        /// <summary>
        /// VM 与 Mixin 实例的映射表，供 Harmony 补丁获取对应实例
        /// </summary>
        private static readonly Dictionary<WeaponDesignVM, CraftingBulkForgeMixin> _instanceMap
            = new Dictionary<WeaponDesignVM, CraftingBulkForgeMixin>();

        /// <summary>
        /// 根据 VM 实例获取对应的 Mixin 实例
        /// </summary>
        internal static CraftingBulkForgeMixin GetInstance(WeaponDesignVM vm)
        {
            if (vm == null) return null;
            _instanceMap.TryGetValue(vm, out var mixin);
            return mixin;
        }
        #endregion

        #region 字段与缓存
        private bool _isBulkForgePanelVisible;
        // 内部存储始终使用 int，保证业务逻辑精度
        private int _bulkForgeQuantity;
        private int _maxBulkForgeQuantity;
        private string _bulkForgeQuantityText;
        private Hero _currentCraftingHero;
        private bool _isBulkForgeFeatureEnabled;

        /// <summary>
        /// 批量锻造执行标志位，防止循环调用时递归弹出面板
        /// </summary>
        internal bool _isBulkForging;

        // 快捷键防抖标记
        private bool _enterPressedLastFrame;
        private bool _escPressedLastFrame;

        /// <summary>
        /// 当前锻造VM实例，供每帧Tick调用
        /// </summary>
        public static CraftingBulkForgeMixin Current { get; private set; }

        /// <summary>
        /// 公开暴露当前注入的WeaponDesignVM实例，供补丁访问
        /// </summary>
        public WeaponDesignVM VM => ViewModel;

        // 反射缓存：原生锻造行为字段、当前英雄获取委托、结果弹窗属性
        private static readonly FieldInfo _craftingBehaviorField;
        private static readonly FieldInfo _getCurrentHeroField;
        private static readonly PropertyInfo _craftingResultPopupProperty;

        // ========== 消耗品（武器配件材料）计算配置 ==========
        // 锻造消耗品为当前武器设计所有配件的材料总和，动态从UsedPieces读取，无需硬编码
        // ==========================================

        // 静态构造：初始化反射缓存并打印结果
        static CraftingBulkForgeMixin()
        {
            BindingFlags instanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

            _craftingBehaviorField = typeof(WeaponDesignVM).GetField("_craftingBehavior", instanceNonPublic);
            _getCurrentHeroField = typeof(WeaponDesignVM).GetField("_getCurrentCraftingHero", instanceNonPublic);
            _craftingResultPopupProperty = typeof(WeaponDesignVM).GetProperty("CraftingResultPopup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            DebugLog.Info($"[SmithMod][Mixin] 锻造反射缓存初始化: " +
                $"_craftingBehavior={(_craftingBehaviorField != null ? "成功" : "失败")}, " +
                $"_getCurrentHero={(_getCurrentHeroField != null ? "成功" : "失败")}, " +
                $"CraftingResultPopup={(_craftingResultPopupProperty != null ? "成功" : "失败")}");
        }
        #endregion

        public CraftingBulkForgeMixin(WeaponDesignVM vm) : base(vm)
        {
            IsBulkForgeFeatureEnabled = SmithModSettings.Instance.EnableBulkForging;
            SmithModSettings.Instance.PropertyChanged += OnSettingsChanged;

            _bulkForgeQuantity = 1;
            _bulkForgeQuantityText = "1";
            _instanceMap[vm] = this;
            Current = this;

            DebugLog.Info("[SmithMod][Mixin] CraftingBulkForgeMixin 实例化成功，已加入映射表");
        }

        #region UI 绑定属性（已重命名，避免与原生属性冲突）
        /// <summary>
        /// 批量锻造功能总开关（UI按钮可见性绑定）
        /// </summary>
        [DataSourceProperty]
        public bool IsBulkForgeFeatureEnabled
        {
            get => _isBulkForgeFeatureEnabled;
            private set
            {
                if (_isBulkForgeFeatureEnabled != value)
                {
                    _isBulkForgeFeatureEnabled = value;
                    OnPropertyChanged(nameof(IsBulkForgeFeatureEnabled));
                }
            }
        }

        [DataSourceProperty]
        public bool IsBulkForgePanelVisible
        {
            get => _isBulkForgePanelVisible;
            set
            {
                if (_isBulkForgePanelVisible != value)
                {
                    _isBulkForgePanelVisible = value;
                    OnPropertyChanged(nameof(IsBulkForgePanelVisible));
                    DebugLog.Info($"[SmithMod][Mixin] 锻造面板可见性变更: {value}");
                }
            }
        }

        /// <summary>
        /// 当前选中批量锻造数量，对外暴露 float 兼容 UI 数值控件双向绑定
        /// 内部存储与计算始终使用 int，避免精度问题
        /// </summary>
        [DataSourceProperty]
        public float BulkForgeQuantity
        {
            get => _bulkForgeQuantity;
            set
            {
                // 浮点转整数，四舍五入保证数值稳定
                int intValue = (int)Math.Round(value);
                // 整数钳位
                int safeValue = intValue < 1 ? 1 : (intValue > _maxBulkForgeQuantity ? _maxBulkForgeQuantity : intValue);

                if (_bulkForgeQuantity != safeValue)
                {
                    _bulkForgeQuantity = safeValue;
                    _bulkForgeQuantityText = safeValue.ToString();
                    OnPropertyChanged(nameof(BulkForgeQuantity));
                    OnPropertyChanged(nameof(BulkForgeQuantityText));
                }
            }
        }

        /// <summary>
        /// 最大可锻造数量，对外暴露 float 兼容 UI 绑定
        /// </summary>
        [DataSourceProperty]
        public float MaxBulkForgeQuantity
        {
            get => _maxBulkForgeQuantity;
            set
            {
                int intValue = (int)Math.Round(value);
                if (_maxBulkForgeQuantity != intValue)
                {
                    _maxBulkForgeQuantity = intValue;
                    OnPropertyChanged(nameof(MaxBulkForgeQuantity));
                    // 当前数量超过上限时自动修正
                    if (_bulkForgeQuantity > intValue)
                        BulkForgeQuantity = intValue;
                }
            }
        }

        [DataSourceProperty]
        public string BulkForgeQuantityText
        {
            get => _bulkForgeQuantityText;
            set
            {
                if (_bulkForgeQuantityText != value)
                {
                    _bulkForgeQuantityText = value;
                    if (int.TryParse(value, out int num))
                    {
                        BulkForgeQuantity = num;
                    }
                    OnPropertyChanged(nameof(BulkForgeQuantityText));
                }
            }
        }
        #endregion

        #region 命令方法
        /// <summary>
        /// 打开批量锻造数量选择面板
        /// 由 Harmony 补丁拦截原生按钮后调用
        /// </summary>
        internal void ExecuteShowForgeQuantityPanel(Hero currentHero)
        {
            if (!SmithModSettings.Instance.EnableBulkForging)
            {
                return;
            }

            // ⚠️ 2026-09-25 变更（维护者要求：「解除传奇锻造不能批量的限制，开启批量功能」）：
            //    原先这里有一道「传奇模式 ⇒ 不弹批量面板 + 红字提示」的堵点（与 `BatchShortcutHelper`
            //    的快捷键堵点成对），理由是传奇模式下走批量会"有名字、没词缀记录"。
            //    现在批量路径自己补了词缀绑定（`WeaponDesignVMMixin` 的
            //    `WeaponDesign_CreateResultPopup_BulkSuppressPatch` 里调 `AffixHookProxy.BindPendingItem`）
            //    ⇒ 堵点撤掉，**传奇模式下批量锻造直接可用**（每件各自掷词缀、各自绑定、各自有括号）。
            //    ⚠️⚠️ 若将来再改批量路径，务必确认那一刀还在（不在 ⇒ 重演 2026-09-24 的事故）。
            //    `ModText.Legendary_BatchBlocked` 因此暂时没有调用点了（保留文案，别再拿来堵批量）。

            DebugLog.Info("[SmithMod][Mixin] ExecuteShowForgeQuantityPanel 被调用");
            DebugLog.Info($"[SmithMod][体力调试] 传入英雄名称: {currentHero?.Name.ToString() ?? "空"}, 是否为null: {currentHero == null}");

            _currentCraftingHero = currentHero;

            // 检查是否有有效武器设计
            if (!HasValidWeaponDesign())
            {
                DebugLog.Info("[SmithMod][Mixin] 无有效武器设计，终止弹窗");
                InformationManager.DisplayMessage(new InformationMessage(ModText.Forge_CompleteDesign, Colors.Red));
                return;
            }
            DebugLog.Info($"[SmithMod][Mixin] 武器设计有效");

            RefreshMaxForgeQuantity();
            DebugLog.Info($"[SmithMod][Mixin] 计算后最大可锻造数量: {_maxBulkForgeQuantity}");

            // 异常兜底：最大数量为1时直接走原版单次锻造
            if (_maxBulkForgeQuantity <= 1)
            {
                DebugLog.Info("[SmithMod][Mixin] 最大数量<=1，直接执行单次锻造");
                try
                {
                    _isBulkForging = true;
                    CraftingVM parentVM = GetParentCraftingVM();
                    if (parentVM != null)
                    {
                        parentVM.ExecuteMainAction();
                    }
                    else
                    {
                        DebugLog.Info("[SmithMod][Mixin] 获取父VM失败！");
                    }
                }
                catch (Exception ex)
                {
                    DebugLog.Error($"[SmithMod][Mixin] 单次锻造异常: {ex.Message}\n{ex.StackTrace}");
                }
                finally
                {
                    _isBulkForging = false;
                }
                FinalizeBulkCraftDesign(); // 单次也补一次原生界面复位
                RefreshCraftingParentUI(); // 兜底刷新体力UI
                return;
            }

            // 默认选中最大可锻造数量
            BulkForgeQuantity = _maxBulkForgeQuantity;
            IsBulkForgePanelVisible = true;
            DebugLog.Info("[SmithMod][Mixin] 数量选择面板已设置为显示状态");

            DebugLog.Info($"[SmithMod][面板调试] 打开锻造面板");
            DebugLog.Info($"  体力值: {GetCurrentCraftingStamina()}");
            DebugLog.Info($"  单体消耗: {GetForgingEnergyCost()}");
            DebugLog.Info($"  最大数量: {_maxBulkForgeQuantity}");
            DebugLog.Info($"  当前数量: {_bulkForgeQuantity}");
            DebugLog.Info($"  面板可见: {IsBulkForgePanelVisible}");
        }

        /// <summary>
        /// 确认批量锻造
        /// 循环调用原生锻造方法，每次自动关闭结果弹窗，完成后合并相同武器
        /// </summary>
        [DataSourceMethod]
        public void ExecuteConfirmBulkForge()
        {
            if (!SmithModSettings.Instance.EnableBulkForging)
            {
                IsBulkForgePanelVisible = false;
                return;
            }

            DebugLog.Info("[SmithMod][Mixin] ExecuteConfirmBulkForge 确认锻造命令触发");

            bool validDesign = HasValidWeaponDesign();
            if (!validDesign || _bulkForgeQuantity <= 0 || _currentCraftingHero == null)
            {
                DebugLog.Info("[SmithMod][Mixin] 确认锻造参数无效，关闭面板");
                IsBulkForgePanelVisible = false;
                return;
            }

            int successCount = 0;
            int targetCount = _bulkForgeQuantity;
            DebugLog.Info($"[SmithMod][Mixin] 目标锻造数量: {targetCount}");

            try
            {
                _isBulkForging = true;
                // 命名链路诊断：本批件序清零

                for (int i = 0; i < targetCount; i++)
                {
                    // 二次检查体力，材料由原生自动扣除和检查
                    int currentStamina = GetCurrentCraftingStamina();
                    int costPerItem = GetForgingEnergyCost();
                    if (currentStamina < costPerItem)
                    {
                        DebugLog.Info($"[SmithMod][Mixin] 体力不足，提前终止，成功锻造: {successCount}");
                        break;
                    }

                    // ⚠️ 每轮用实时库存重算材料上限并据此截断：
                    // 批量期 CraftingVM.UpdateAll 被屏蔽 ⇒ UpdateCurrentMaterialCosts 不跑 ⇒ PlayerCurrentMaterials 冻结，
                    // 而原生 HaveMaterialsNeeded() 恒真（CraftingVM.cs:1043），自己又不查库存 ⇒
                    // 单件实扣 > 余量时原生会把材料扣成负数并抛 MBUnderFlowException（被 catch 显示"锻造失败"，
                    // 而此前已扣的材料不会归还）。这里主动兜住：材料不够就停，绝不让原生去扣负数。
                    bool cheatNoMaterialForge = false;
                    try { cheatNoMaterialForge = SmithModSettings.Instance?.CheatNoMaterialCost == true; } catch { }
                    if (!cheatNoMaterialForge && GetMaterialMaxForgeCount() < 1)
                    {
                        DebugLog.Info($"[SmithMod][Mixin] 材料不足，提前终止，成功锻造: {successCount}");
                        break;
                    }

                    // 调用原生单次锻造方法，复用全部官方结算逻辑（父类ExecuteMainAction才是真正执行锻造的方法）
                    CraftingVM parentVM = GetParentCraftingVM();
                    if (parentVM == null)
                    {
                        DebugLog.Info("[SmithMod][Mixin] 获取父VM失败，终止循环");
                        break;
                    }
                    parentVM.ExecuteMainAction();
                    successCount++;
                }

                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Forge_Success, successCount),
                    Color.FromUint(0xFF00C853)));

                // 锻造特有：自动合并相同的锻造武器
                if (successCount > 0)
                {
                    SmithingIsEqualToPatch.MergeAllCraftedWeapons();
                }
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Forge_Failed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][批量锻造] 异常: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                _isBulkForging = false;
                IsBulkForgePanelVisible = false;
                FinalizeBulkCraftDesign(); // 整批只重建一次设计界面（逐件重建已被拦截）
                VM.RefreshValues();
                RefreshCraftingParentUI(); // 批量执行完刷新体力UI，对齐精炼效果
            }
        }

        /// <summary>
        /// 取消锻造，关闭面板
        /// </summary>
        [DataSourceMethod]
        public void ExecuteCancelBulkForge()
        {
            DebugLog.Info("[SmithMod][Mixin] ExecuteCancelBulkForge 取消命令触发");
            IsBulkForgePanelVisible = false;
            _currentCraftingHero = null;
        }

        /// <summary>
        /// 快捷键直接执行批量锻造（不检查数量面板开关，复用核心执行逻辑）
        /// </summary>
        internal void ExecuteShortcutBulkForge(int count, Hero hero)
        {
            if (count <= 0 || hero == null || !HasValidWeaponDesign())
            {
                DebugLog.Info($"[SmithMod][快捷键锻造] 参数无效: count={count}, hero={hero != null}, validDesign={HasValidWeaponDesign()}");
                return;
            }

            _currentCraftingHero = hero;
            int successCount = 0;
            DebugLog.Info($"[SmithMod][快捷键锻造] 目标数量: {count}");

            try
            {
                _isBulkForging = true;
                // 命名链路诊断：本批件序清零（快捷键路径同样要标记，否则日志分母为 0）

                for (int i = 0; i < count; i++)
                {
                    int currentStamina = GetCurrentCraftingStamina();
                    int costPerItem = GetForgingEnergyCost();
                    if (currentStamina < costPerItem)
                    {
                        DebugLog.Info($"[SmithMod][快捷键锻造] 体力不足，提前终止，成功: {successCount}");
                        break;
                    }

                    CraftingVM parentVM = GetParentCraftingVM();
                    if (parentVM == null)
                    {
                        DebugLog.Info("[SmithMod][快捷键锻造] 获取父VM失败，终止循环");
                        break;
                    }
                    parentVM.ExecuteMainAction();
                    successCount++;
                }

                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Forge_Success, successCount),
                    Color.FromUint(0xFF00C853)));

                if (successCount > 0)
                {
                    SmithingIsEqualToPatch.MergeAllCraftedWeapons();
                }
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Forge_Failed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][快捷键锻造] 异常: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                _isBulkForging = false;
                IsBulkForgePanelVisible = false;
                FinalizeBulkCraftDesign(); // 整批只重建一次设计界面（逐件重建已被拦截）
                VM.RefreshValues();
                RefreshCraftingParentUI();
            }
        }
        #endregion

        #region 内部辅助方法
        private void OnSettingsChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SmithModSettings.EnableBulkForging))
            {
                IsBulkForgeFeatureEnabled = SmithModSettings.Instance.EnableBulkForging;
                if (!IsBulkForgeFeatureEnabled && IsBulkForgePanelVisible)
                {
                    IsBulkForgePanelVisible = false;
                    _currentCraftingHero = null;
                }
            }
        }

        /// <summary>
        /// 关闭锻造成功结果弹窗，避免批量过程中弹窗打断流程
        /// </summary>
        private void CloseResultPopup()
        {
            if (_craftingResultPopupProperty != null)
            {
                _craftingResultPopupProperty.SetValue(VM, null);
            }
        }

        /// <summary>
        /// 检查当前是否有有效武器设计
        /// </summary>
        private bool HasValidWeaponDesign()
        {
            FieldInfo craftingField = typeof(WeaponDesignVM).GetField("_crafting", BindingFlags.Instance | BindingFlags.NonPublic);
            return craftingField?.GetValue(VM) is Crafting crafting && crafting.CurrentWeaponDesign != null;
        }

        /// <summary>
        /// 获取父类CraftingVM实例（主界面VM，真正执行锻造逻辑的地方）
        /// </summary>
        private CraftingVM GetParentCraftingVM()
        {
            if (_getCurrentHeroField == null) return null;
            Delegate getHeroDelegate = _getCurrentHeroField.GetValue(VM) as Delegate;
            return getHeroDelegate?.Target as CraftingVM;
        }

        /// <summary>
        /// 触发父层 CraftingVM 完整状态刷新，完全复现原生锻造按钮的后续逻辑
        /// 调用原生 UpdateAll() 而非 RefreshValues()，同步体力、材料、按钮状态
        /// </summary>
        /// <summary>
        /// 整批锻造结束后统一做一次原生界面复位（等价原命名弹窗的 _onFinalize：
        /// 复位最终阶段、RefreshWeaponDesignMode 重建一次设计界面、恢复可编辑状态）。
        /// 批量过程中逐件重建被拦截，故只在这里重建一次。
        /// </summary>
        private void FinalizeBulkCraftDesign()
        {
            try
            {
                VM?.ExecuteFinalizeCrafting();
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][批量锻造] 整批界面复位异常: {ex.Message}\n{ex.StackTrace}");
            }
        }
        private void RefreshCraftingParentUI()
        {
            try
            {
                if (_getCurrentHeroField == null) return;

                Delegate getHeroDelegate = _getCurrentHeroField.GetValue(VM) as Delegate;
                if (getHeroDelegate == null) return;

                // 委托的宿主对象就是上层 CraftingVM 实例
                object craftingVM = getHeroDelegate.Target;
                if (craftingVM == null) return;

                // 关键：调用 UpdateAll() 而非 RefreshValues()
                // UpdateAll 包含 UpdateCraftingStamina，是原生锻造后真正执行的刷新方法
                MethodInfo updateAllMethod = craftingVM.GetType().GetMethod("UpdateAll",
                    BindingFlags.Instance | BindingFlags.NonPublic);

                if (updateAllMethod != null)
                {
                    updateAllMethod.Invoke(craftingVM, null);
                    DebugLog.Info("[SmithMod][体力UI] 已触发CraftingVM.UpdateAll()，体力与材料已同步");
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][体力UI] 父层刷新异常: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 公开方法：设置当前英雄并刷新最大可锻造数量（供快捷键补丁调用）
        /// </summary>
        internal void RefreshMaxForgeQuantityPublic(Hero hero)
        {
            _currentCraftingHero = hero;
            RefreshMaxForgeQuantity();
        }

        /// <summary>
        /// 公开方法：获取当前最大可锻造数量（供快捷键补丁调用）
        /// </summary>
        internal int GetMaxBulkForgeQuantity()
        {
            return _maxBulkForgeQuantity;
        }

        /// <summary>
        /// 计算最大可锻造数量
        /// 取「当前体力允许次数」与「武器配件材料库存允许数」的最小值
        /// 材料限制由原生在执行时自动兜底
        /// </summary>
        private void RefreshMaxForgeQuantity()
        {
            if (!HasValidWeaponDesign() || _currentCraftingHero == null)
            {
                _maxBulkForgeQuantity = 0;
                OnPropertyChanged(nameof(MaxBulkForgeQuantity));
                return;
            }

            int energyPerItem = GetForgingEnergyCost();
            int currentEnergy = GetCurrentCraftingStamina();

            DebugLog.Info($"[SmithMod][Mixin] 数量计算明细: 单个体力消耗={energyPerItem}, 当前体力={currentEnergy}");

            // 计算体力上限
            int energyMaxCount = 1;
            if (energyPerItem > 0 && currentEnergy > 0)
            {
                energyMaxCount = currentEnergy / energyPerItem;
                DebugLog.Info($"[SmithMod][Mixin] 体力允许锻造数量: {energyMaxCount}");
            }
            else
            {
                DebugLog.Info("[SmithMod][Mixin] 体力计算异常，暂按1个兜底");
            }

            // ========== 消耗品（武器配件材料）数量计算 ==========
            int materialMaxCount = GetMaterialMaxForgeCount();
            // ================================================================

            bool noStaminaForge = false, noMaterialForge = false;
            try { noStaminaForge = SmithModSettings.Instance.CheatNoStaminaCost; } catch { }
            try { noMaterialForge = SmithModSettings.Instance.CheatNoMaterialCost; } catch { }

            // 免体力时体力维度不限制；免素材时模型实际消耗为0，材料维度同样不限制。
            // 注意 GetMaterialMaxForgeCount 读的是配件静态 MaterialsUsed、不走模型，
            // 必须在此显式豁免，否则免材料时它仍按真实库存算出0，Ctrl=最大数量会被判为0而不触发。
            if (noStaminaForge)
            {
                energyMaxCount = int.MaxValue;
            }
            if (noMaterialForge)
            {
                materialMaxCount = int.MaxValue;
            }

            int calcForge = Math.Min(energyMaxCount, materialMaxCount);
            // 开启任一作弊仅用100作为批量天花板，不绕过另一维度
            if (noStaminaForge || noMaterialForge)
            {
                calcForge = Math.Min(calcForge, CustomSmithingModel.CheatMaxCount);
            }
            _maxBulkForgeQuantity = calcForge;

            // 最终兜底：保证最小为0，不出现负数
            if (_maxBulkForgeQuantity < 0)
                _maxBulkForgeQuantity = 0;

            OnPropertyChanged(nameof(MaxBulkForgeQuantity));
            DebugLog.Info($"[SmithMod][Mixin] 最终最大可锻造数量: {_maxBulkForgeQuantity}");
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
                ICraftingCampaignBehavior craftingBehavior = _craftingBehaviorField.GetValue(VM) as ICraftingCampaignBehavior;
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
        /// 获取单次锻造的体力消耗
        /// </summary>
        private int GetForgingEnergyCost()
        {
            try
            {
                FieldInfo craftingField = typeof(WeaponDesignVM).GetField("_crafting", BindingFlags.Instance | BindingFlags.NonPublic);
                if (craftingField?.GetValue(VM) is Crafting crafting)
                {
                    FieldInfo craftedItemField = typeof(Crafting).GetField("_craftedItemObject", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (craftedItemField?.GetValue(crafting) is ItemObject item)
                    {
                        int result = Campaign.Current.Models.SmithingModel.GetEnergyCostForSmithing(item, _currentCraftingHero);
                        return result;
                    }
                }
                DebugLog.Info("[SmithMod][Mixin] 获取锻造消耗：未找到已设计物品，返回0");
                return 0;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][Mixin] 获取锻造消耗异常: {ex.Message}");
                return 0;
            }
        }

        // ========== 消耗品（武器配件材料）相关方法 ==========
        /// <summary>
        /// 根据当前武器设计所有配件的材料需求，计算材料库存允许的最大锻造次数
        /// 取所有材料可支持次数的最小值，异常或无材料时返回 int.MaxValue（不施加限制）
        /// </summary>
        private int GetMaterialMaxForgeCount()
        {
            if (!HasValidWeaponDesign())
            {
                return int.MaxValue;
            }

            try
            {
                FieldInfo craftingField = typeof(WeaponDesignVM).GetField("_crafting", BindingFlags.Instance | BindingFlags.NonPublic);
                Crafting crafting = craftingField.GetValue(VM) as Crafting;

                // 汇总单把武器所有材料需求
                Dictionary<CraftingMaterials, int> totalCost = new Dictionary<CraftingMaterials, int>();
                foreach (WeaponDesignElement piece in crafting.CurrentWeaponDesign.UsedPieces)
                {
                    if (piece?.CraftingPiece?.MaterialsUsed == null) continue;
                    foreach (var mat in piece.CraftingPiece.MaterialsUsed)
                    {
                        if (totalCost.ContainsKey(mat.Item1))
                            totalCost[mat.Item1] += mat.Item2;
                        else
                            totalCost[mat.Item1] = mat.Item2;
                    }
                }

                int minCount = int.MaxValue;
                var smithingModel = Campaign.Current.Models.SmithingModel;

                // ⚠️ 补齐模型层的实际消耗：配件表 MaterialsUsed 只列"配件自身材料"，
                // 而原生 DefaultSmithingModel.GetSmithingCostsForWeaponDesign 除累加配件材料外还有一句固定
                // `array[(int)CraftingMaterials.Charcoal]--`（每把 1 木炭，反编译 :390 实证），该返回值是**负数消耗**。
                // 漏算这一维度会出现"木炭提前耗尽后每件白省 1 木炭"（木炭归零被移出 roster 后，
                // 原生 AddToCounts(charcoal,-1) 只触发 FailedAssert 不抛异常，武器照样产出）。
                try
                {
                    int[] designCosts = smithingModel.GetSmithingCostsForWeaponDesign(crafting.CurrentWeaponDesign);
                    if (designCosts != null)
                    {
                        for (int i = 0; i < designCosts.Length && i <= (int)CraftingMaterials.Charcoal; i++)
                        {
                            int need = -designCosts[i]; // 负数消耗 → 取反成正数
                            if (need <= 0) continue;
                            CraftingMaterials mt = (CraftingMaterials)i;
                            if (totalCost.ContainsKey(mt))
                                totalCost[mt] = Math.Max(totalCost[mt], need);
                            else
                                totalCost[mt] = need;
                        }
                    }
                }
                catch (Exception exModel)
                {
                    DebugLog.Error("[SmithMod][消耗品] 模型消耗表读取失败，退回仅用配件表: " + exModel.Message);
                }

                int materialIndex = 1;

                // 逐个处理每种材料，写法和精炼Input1/Input2完全一致
                foreach (var pair in totalCost)
                {
                    if (pair.Value <= 0) continue;
                    CraftingMaterials materialType = pair.Key;
                    int amountPerForge = pair.Value;

                    ItemObject materialItem = smithingModel.GetCraftingMaterialItem(materialType);
                    if (materialItem == null)
                    {
                        DebugLog.Info($"[SmithMod][消耗品] 未找到材料 {materialType} 对应的物品，跳过限制");
                    }
                    else
                    {
                        int stockCount = MobileParty.MainParty.ItemRoster.GetItemNumber(materialItem);
                        int availableCount = stockCount / amountPerForge;

                        DebugLog.Info($"[SmithMod][消耗品] 材料{materialIndex} [{materialItem.Name}] 库存: {stockCount}, 单次消耗: {amountPerForge}, 可支持: {availableCount} 次");

                        if (availableCount < minCount)
                        {
                            minCount = availableCount;
                        }
                    }
                    materialIndex++;
                }

                if (minCount == int.MaxValue)
                {
                    DebugLog.Info("[SmithMod][消耗品] 当前武器设计无有效输入材料，不施加材料数量限制");
                }
                else
                {
                    DebugLog.Info($"[SmithMod][消耗品] 材料综合允许最大锻造次数: {minCount}");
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

            if (IsBulkForgePanelVisible)
            {
                RefreshMaxForgeQuantity();
            }
        }

        /// <summary>
        /// 每帧由SubModule调用，检测快捷键
        /// </summary>
        public static void TickShortcuts()
        {
            if (Current == null || !Current.IsBulkForgePanelVisible)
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
                DebugLog.Info("[SmithMod][快捷键调试] 触发批量锻造确认！");
                Current.ExecuteConfirmBulkForge();
            }
            if (escDown && !Current._escPressedLastFrame)
            {
                DebugLog.Info("[SmithMod][快捷键调试] 触发批量锻造取消！");
                Current.ExecuteCancelBulkForge();
            }

            Current._enterPressedLastFrame = enterDown;
            Current._escPressedLastFrame = escDown;
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            _isBulkForging = false;
            _currentCraftingHero = null;
            if (VM != null)
            {
                SmithModSettings.Instance.PropertyChanged -= OnSettingsChanged;
                _instanceMap.Remove(VM);
                DebugLog.Info("[SmithMod][Mixin] CraftingBulkForgeMixin 已销毁，从映射表移除");
            }
            if (Current == this)
            {
                Current = null;
            }
        }
        #endregion
    }
}
