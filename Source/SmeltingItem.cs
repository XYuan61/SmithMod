using System;
using System.Collections.Generic;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using HarmonyLib;
using SmithMod.GUI.Mixins;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Smelting;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 熔炼界面"显示锁定武器"开关功能
    /// 注入到 SmeltingVM，提供开关属性与切换命令
    /// </summary>
    [ViewModelMixin("RefreshValues")]
    public class SmeltingShowLockedMixin : BaseViewModelMixin<SmeltingVM>
    {
        #region 静态实例映射
        private static readonly Dictionary<SmeltingVM, SmeltingShowLockedMixin> _instanceMap
            = new Dictionary<SmeltingVM, SmeltingShowLockedMixin>();

        internal static SmeltingShowLockedMixin GetInstance(SmeltingVM vm)
        {
            if (vm == null) return null;
            _instanceMap.TryGetValue(vm, out var mixin);
            return mixin;
        }
        #endregion

        private bool _showLockedWeapons;

        public SmeltingShowLockedMixin(SmeltingVM vm) : base(vm)
        {
            _instanceMap[vm] = this;
        }

        public override void OnFinalize()
        {
            _instanceMap.Remove(ViewModel);
            base.OnFinalize();
        }

        /// <summary>
        /// 是否显示锁定武器（开关状态）
        /// </summary>
        [DataSourceProperty]
        public bool ShowLockedWeapons
        {
            get => _showLockedWeapons;
            set
            {
                if (_showLockedWeapons != value)
                {
                    _showLockedWeapons = value;
                    OnPropertyChanged(nameof(ShowLockedWeapons));
                    // 切换后立即刷新熔炼列表
                    try
                    {
                        ViewModel?.RefreshList();
                    }
                    catch (Exception ex)
                    {
                        SmithModSubModule.LogError("刷新锁定武器列表失败", ex);
                    }
                }
            }
        }

        /// <summary>
        /// 按钮点击命令：切换开关
        /// </summary>
        [DataSourceMethod]
        public void ExecuteToggleShowLocked()
        {
            ShowLockedWeapons = !ShowLockedWeapons;
        }

    }
}

namespace SmithMod.Patches
{
    /// <summary>
    /// SmeltingVM.RefreshList 后置补丁
    /// 当"显示锁定武器"开关开启时，将锁定的锻造武器也加入熔炼列表
    /// </summary>
    [HarmonyPatch(typeof(SmeltingVM), "RefreshList")]
    internal static class SmeltingRefreshListPatch
    {
        private static readonly FieldInfo _playerItemRosterField;
        private static readonly FieldInfo _lockedItemIDsField;
        private static readonly MethodInfo _onItemSelectionMethod;
        private static readonly MethodInfo _processLockItemMethod;

        static SmeltingRefreshListPatch()
        {
            _playerItemRosterField = typeof(SmeltingVM).GetField("_playerItemRoster", BindingFlags.Instance | BindingFlags.NonPublic);
            _lockedItemIDsField = typeof(SmeltingVM).GetField("_lockedItemIDs", BindingFlags.Instance | BindingFlags.NonPublic);
            _onItemSelectionMethod = typeof(SmeltingVM).GetMethod("OnItemSelection", BindingFlags.Instance | BindingFlags.NonPublic);
            _processLockItemMethod = typeof(SmeltingVM).GetMethod("ProcessLockItem", BindingFlags.Instance | BindingFlags.NonPublic);
        }

        /// <summary>
        /// 一次性跳过：切「装备制作」时会先调原生 `ExecuteSwitchToSmelting`（只为隐藏 3D 预览），
        /// 熔炼列表马上不可见 ⇒ 跳过那次全量刷新（实测 160ms，遍历整个背包）。
        /// 置位后由 Prefix 消费并复位；调用方用 try/finally 保证不漏。
        /// </summary>
        internal static bool SuppressNextRefresh;

        // Prefix：接管列表构建，跳过原生填充逻辑
        static bool Prefix(SmeltingVM __instance)
        {
            // 性能：中间态熔炼刷新（切装备制作的副产物）不需要列表内容
            if (SuppressNextRefresh)
            {
                SuppressNextRefresh = false;
                return false;
            }

            var mixin = SmeltingShowLockedMixin.GetInstance(__instance);
            // 性能：「显示锁定武器」关闭时本补丁与原生 RefreshList 完全等价
            // （原生也只加 IsCraftedWeapon，并自己恢复选中项）⇒ 走原生，
            // 省掉 delegate 创建与每件物品的锁定 Id 字符串构建（实测该刷新 160ms）。
            if (mixin == null || !mixin.ShowLockedWeapons)
            {
                return true;
            }

            try
            {
                var roster = _playerItemRosterField?.GetValue(__instance) as ItemRoster;
                var lockedItemIDs = _lockedItemIDsField?.GetValue(__instance) as List<string>;
                var list = __instance.SmeltableItemList;
                if (list == null || roster == null || lockedItemIDs == null)
                    return true; // 字段获取失败，走原生逻辑兜底

                // 1. 手动清空全部列表（原生原本会Clear，我们接管）
                list.Clear();

                // 构建原生回调委托
                Action<SmeltingItemVM> onSelection = null;
                Action<SmeltingItemVM, bool> onLockChange = null;
                if (_onItemSelectionMethod != null)
                    onSelection = (Action<SmeltingItemVM>)Delegate.CreateDelegate(typeof(Action<SmeltingItemVM>), __instance, _onItemSelectionMethod);
                if (_processLockItemMethod != null)
                    onLockChange = (Action<SmeltingItemVM, bool>)Delegate.CreateDelegate(typeof(Action<SmeltingItemVM, bool>), __instance, _processLockItemMethod);

                // 记录刷新前的选中项，用于刷新后按Visual.Id重新选中（复刻原生逻辑）
                var prevSelected = __instance.CurrentSelectedItem;
                string prevVisualId = prevSelected?.Visual?.Id;

                int count = roster.Count;
                for (int i = 0; i < count; i++)
                {
                    ItemRosterElement element = roster.GetElementCopyAtIndex(i);
                    EquipmentElement equipment = element.EquipmentElement;
                    ItemObject item = equipment.Item;
                    if (item == null || !item.IsCraftedWeapon)
                        continue;

                    string lockId = CampaignUIHelper.GetItemLockStringID(equipment);
                    bool isLocked = lockedItemIDs.Contains(lockId);

                    SmeltingItemVM vm = null;

                    // 分支1：未锁定锻造武器，永远加入（和原生一致）
                    if (!isLocked)
                    {
                        vm = new SmeltingItemVM(equipment, onSelection, onLockChange, false, element.Amount);
                        list.Add(vm);
                    }
                    // 分支2：锁定锻造武器，仅开关开启时加入
                    else if (mixin != null && mixin.ShowLockedWeapons)
                    {
                        vm = new SmeltingItemVM(equipment, onSelection, onLockChange, true, element.Amount);
                        list.Add(vm);
                    }

                    // 复刻原生：刷新后按Visual.Id重新选中之前选中的物品
                    if (vm != null && prevVisualId != null && vm.Visual != null && vm.Visual.Id == prevVisualId)
                    {
                        onSelection?.Invoke(vm);
                    }
                }

                // 复刻原生：列表为空时清空选中项，防止后续OnItemSelection(null)导致NRE
                if (list.Count == 0)
                {
                    __instance.CurrentSelectedItem = null;
                }

                // 已经完整重建列表，跳过原生RefreshList内部填充逻辑
                return false;
            }
            catch (Exception ex)
            {
                SmithModSubModule.LogError("接管RefreshList Prefix异常", ex);
                return true; // 报错兜底，执行原生逻辑
            }
        }

        // 废弃原Postfix，直接删除下面整个Postfix方法
        // static void Postfix(SmeltingVM __instance) { ... }
    }
}


