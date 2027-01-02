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
        private bool _showCraftedWeapons = true;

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
                        ViewModel?.RefreshValues();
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

        /// <summary>
        /// 是否显示玩家亲手打造的武器（IsCraftedByPlayer；默认显示，关闭后从熔炼列表隐藏）
        /// </summary>
        [DataSourceProperty]
        public bool ShowCraftedWeapons
        {
            get => _showCraftedWeapons;
            set
            {
                if (_showCraftedWeapons != value)
                {
                    _showCraftedWeapons = value;
                    OnPropertyChanged(nameof(ShowCraftedWeapons));
                    try
                    {
                        ViewModel?.RefreshList();
                        ViewModel?.RefreshValues();
                    }
                    catch (Exception ex)
                    {
                        SmithModSubModule.LogError("刷新打造武器列表失败", ex);
                    }
                }
            }
        }

        /// <summary>按钮点击命令：切换显示/隐藏玩家打造武器</summary>
        [DataSourceMethod]
        public void ExecuteToggleShowCrafted()
        {
            ShowCraftedWeapons = !ShowCraftedWeapons;
        }

    }
}

namespace SmithMod.Patches
{
    /// <summary>
    /// SmeltingVM.RefreshList 接管补丁：原生 RefreshList 始终包含锁定件，
    /// 这里按「显示锁定武器」开关过滤（开=保留锁定件，关=只建未锁列表），并保持排序/选中/锁定图标；
    /// 同时按「显示锻造武器」开关过滤 IsCraftedByPlayer 的玩家亲手打造武器。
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
        internal static bool IsRebuilding;

        // Prefix：接管列表构建。原生 SmeltingVM.RefreshList 不看锁定状态、始终显示锁定件，
        // 所以不能在 ShowLockedWeapons=false 时 return true 放行原生；这里统一按开关过滤：
        // 开=保留锁定件（isLocked 原样传 VM，锁定图标/回调照旧），关=只建未锁列表。
        // 同时保持 SortController 绑定与当前排序状态，并按 Visual.Id 恢复选中；原选中项被过滤掉时
        // 回落首个可见项/清空，避免悬空选中隐藏锁定件被后续熔炼路径误用。
        static bool Prefix(SmeltingVM __instance)
        {
            // 性能：中间态熔炼刷新（切装备制作的副产物）不需要列表内容
            if (SuppressNextRefresh)
            {
                SuppressNextRefresh = false;
                return false;
            }

            try
            {
                var roster = _playerItemRosterField?.GetValue(__instance) as ItemRoster;
                var lockedItemIDs = _lockedItemIDsField?.GetValue(__instance) as List<string>;
                if (roster == null || lockedItemIDs == null)
                    return true; // 字段获取失败，走原生逻辑兜底

                var list = new MBBindingList<SmeltingItemVM>();

                var mixin = SmeltingShowLockedMixin.GetInstance(__instance);
                bool showLockedWeapons = mixin != null && mixin.ShowLockedWeapons;
                bool showCraftedWeapons = mixin == null || mixin.ShowCraftedWeapons;

                // 构建原生回调委托
                Action<SmeltingItemVM> onSelection = null;
                Action<SmeltingItemVM, bool> onLockChange = null;
                if (_onItemSelectionMethod != null)
                    onSelection = (Action<SmeltingItemVM>)Delegate.CreateDelegate(typeof(Action<SmeltingItemVM>), __instance, _onItemSelectionMethod);
                if (_processLockItemMethod != null)
                {
                    onLockChange = (SmeltingItemVM item, bool isLocked) =>
                    {
                        if (IsRebuilding) return;
                        try
                        {
                            _processLockItemMethod.Invoke(__instance, new object[] { item, isLocked });
                            __instance.RefreshList();
                            __instance.RefreshValues();
                        }
                        catch (Exception lex)
                        {
                            SmithModSubModule.LogError("刷新锁定武器按钮失败", lex);
                        }
                    };
                }

                var prevSelected = __instance.CurrentSelectedItem;
                string prevVisualId = prevSelected?.Visual?.Id;

                IsRebuilding = true;
                list.Clear();
                int count = roster.Count;
                for (int i = 0; i < count; i++)
                {
                    ItemRosterElement element = roster.GetElementCopyAtIndex(i);
                    EquipmentElement equipment = element.EquipmentElement;
                    ItemObject item = equipment.Item;
                    if (item == null || !item.IsCraftedWeapon)
                        continue;
                    // 「打造武器」= 玩家亲手打造（IsCraftedByPlayer）；默认显示，关闭开关后隐藏。
                    if (item.IsCraftedByPlayer && !showCraftedWeapons)
                        continue;

                    string lockId = CampaignUIHelper.GetItemLockStringID(equipment);
                    bool isLocked = lockedItemIDs.Contains(lockId);
                    if (isLocked && !showLockedWeapons)
                        continue;

                    SmeltingItemVM vm = new SmeltingItemVM(equipment, onSelection, onLockChange, isLocked, element.Amount);
                    list.Add(vm);
                }
                IsRebuilding = false;
                __instance.SmeltableItemList = list;

                // 保持排序控制器绑定与当前排序状态（原生 RefreshList 会重建列表并重绑）
                try
                {
                    SmeltingSortControllerVM sort = __instance.SortController;
                    if (sort != null)
                    {
                        sort.SetListToControl(list);
                        sort.SortByCurrentState();
                    }
                }
                catch (Exception sex)
                {
                    SmithModSubModule.LogError("接管RefreshList Prefix排序异常", sex);
                }

                // 恢复选中：先按 Visual.Id 找原选中项；被过滤或已不存在则回落当前列表首个可见项。
                SmeltingItemVM selected = null;
                if (prevVisualId != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        SmeltingItemVM candidate = list[i];
                        if (candidate != null && candidate.Visual != null && candidate.Visual.Id == prevVisualId)
                        {
                            selected = candidate;
                            break;
                        }
                    }
                }
                if (selected == null && prevSelected != null && list.Count > 0)
                    selected = list[0];

                if (list.Count == 0)
                {
                    __instance.CurrentSelectedItem = null;
                }
                else if (selected != null)
                {
                    if (onSelection != null)
                        onSelection(selected);
                    else
                        __instance.CurrentSelectedItem = selected;
                }

                // 已经完整重建列表，跳过原生 RefreshList 内部填充逻辑
                return false;
            }
            catch (Exception ex)
            {
                IsRebuilding = false;
                SmithModSubModule.LogError("接管RefreshList Prefix异常", ex);
                return true; // 报错兜底，执行原生逻辑
            }
        }

        // 废弃原Postfix，直接删除下面整个Postfix方法
        // static void Postfix(SmeltingVM __instance) { ... }
    }
}


