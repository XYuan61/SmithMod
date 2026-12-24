using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.ComponentModel;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using Helpers;
using MCM.Abstractions.Base.Global;
using SmithMod.Data;
using SmithMod.GUI.ViewModels;
using SmithMod.Managers;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
using TaleWorlds.Core;
using TaleWorlds.Library;
using HarmonyLib;
using SmithMod.GUI.Mixins;
using TaleWorlds.Localization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CraftingSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Inventory;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using SmithMod.Helpers;
using TaleWorlds.ObjectSystem;

namespace SmithMod.Patches
{
    /// <summary>
    /// 仅修改锻造成功弹窗的输入框默认名称为配方名
    /// 完整保留武器品质词条前缀，保留用户手动编辑权限
    /// </summary>
    [HarmonyPatch(typeof(WeaponDesignResultPopupVM), MethodType.Constructor, new Type[] {
        typeof(ItemObject),
        typeof(TextObject),
        typeof(Action),
        typeof(Crafting),
        typeof(CraftingOrder),
        typeof(ItemCollectionElementViewModel),
        typeof(MBBindingList<ItemFlagVM>),
        typeof(Func<CraftingSecondaryUsageItemVM, MBBindingList<WeaponDesignResultPropertyItemVM>>),
        typeof(Action<CraftingSecondaryUsageItemVM>)
    })]
    internal static class WeaponDesignResultPopupVM_Constructor_Patch
    {
        static void Postfix(WeaponDesignResultPopupVM __instance, object[] __args)
        {
            if (__instance == null) return;
            try
            {
                // 统一走命名解析器，保证“手动单次锻造弹窗”和“批量直命名”口径完全一致
                __instance.ItemName = CraftedWeaponNameResolver.Resolve(__args[1] as TextObject);
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][弹窗补丁] 命名解析失败，保留原名: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 锻造武器最终命名统一解析：有配方名用配方名、否则用原生基础名；
    /// 品质开关开启时用当前品质修饰符（ItemModifier.Name）包裹名字核，关闭时只保留名字核。
    /// 手动锻造弹窗与批量直命名共用此唯一口径，避免两处命名漂移。
    /// </summary>
    internal static class CraftedWeaponNameResolver
    {
        public static string Resolve(TextObject baseNameText)
        {
            string recipe = WeaponDesignVMMixin.CurrentLoadedRecipeName;
            bool qualityOn = true;
            try { qualityOn = SmithModSettings.Instance.EnableCraftedQualityName; } catch { qualityOn = true; }

            string baseName = baseNameText != null ? baseNameText.ToString().Trim() : string.Empty;
            string core = string.IsNullOrEmpty(recipe) ? baseName : recipe.Trim();

            // ── 传奇锻造：名字前打「特」字，**替掉**原生品质词（维护者 2026-09-22 定案）──
            //
            // ⚠️ 判定用 `AffixHookProxy.ShouldMarkName()`（= 本件有待绑定词缀），**不是** `Enabled`（只看传奇模式开关）：
            //    万一词缀生成失败（返回 null）就没打标记，名字应保持原生，不能留下一个名不副实的「特」。
            // ⚠️ 这个判定必须在**品质拼装之前**：品质名开关开着时走的是 `modifier.Name` 模板，
            //    拼出来是「精良的打造双手剑」；我们要的是「特打造双手剑」⇒ 原生品质词整个不进名字。
            //    品质本身仍由词缀属性与悬浮面板的「评分/评价」两行体现，信息没有丢。
            // ⚠️ 时点安全性（已核对执行顺序）：`CraftingVM.ExecuteMainAction` 是
            //    `GetCraftedWeaponModifier`（掷词缀，`:1171`）→ 物品生成 → `CreateCraftingResultPopup`（`:1182`）
            //    ⇒ 本方法执行时 `_pending` **一定还在**，单件弹窗与批量直命名两条路都判得准。
            if (AffixHookProxy.ShouldMarkName())
            {
                // ⚠️ 前缀由 `BuildAffixPrefix` 决定（2026-09-23 细化）：通常是「砍伤特化 / 砍速特化 / 操控特化」，
                //    没有合适强项时退回中性的「特」。这里**原样采用**，不要在调用点另拼字。
                string affixPrefix = AffixHookProxy.BuildAffixPrefix(0);
                string marked = affixPrefix + core;
                DebugLog.Info("[SmithMod][词缀] 传奇锻造命名：名字核「" + core + "」⇒「" + marked
                    + "」（前缀「" + affixPrefix + "」取代原生品质词）");
                return marked;
            }

            // 关闭品质名：只保留名字核（配方名或基础武器名）
            if (!qualityOn) return core;

            // 开启品质：复刻原生弹窗构造，用当前品质修饰符包裹 {ITEMNAME}
            try
            {
                ICraftingCampaignBehavior behavior = Campaign.Current?.GetCampaignBehavior<ICraftingCampaignBehavior>();
                ItemModifier modifier = behavior?.GetCurrentItemModifier();
                if (modifier != null && modifier.Name != null)
                {
                    TextObject qualityText = modifier.Name.CopyTextObject();
                    qualityText.SetTextVariable("ITEMNAME", core);
                    string result = qualityText.ToString().Trim();
                    if (!string.IsNullOrEmpty(result) && !result.Contains("{") && !result.Contains("}"))
                        return result;
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][命名解析] 品质拼接异常，降级纯名字核: " + ex.Message);
            }
            return core;
        }
    }

    /// <summary>
    /// 批量锻造时拦截原生“锻造结果/命名弹窗”的创建：根本不 new 弹窗 VM，
    /// 因此不触发 isOpen 事件、不弹面板、不生成属性列表、不弹“加入背包”提示，消除逐件卡顿与闪烁。
    /// 改为在此直接完成“落地命名 + ExecuteFinalizeCrafting 收尾复位”，等价于玩家瞬间点完成。
    /// 非批量（手动单次锻造）一律放行，保留原生弹窗体验。
    /// </summary>
    [HarmonyPatch(typeof(WeaponDesignVM), "CreateCraftingResultPopup")]
    internal static class WeaponDesign_CreateResultPopup_BulkSuppressPatch
    {
        private static FieldInfo _craftingField;
        private static PropertyInfo _craftingNameProp;

        /// <summary>
        /// 把最终名字直接写入物品（Authoritative：ItemObject.Name）。
        ///
        /// ⚠️ 为什么**不**用 `Crafting.SetCraftedWeaponName`（2026-09-12 实测踩坑）：
        /// 该方法内部会把 `CraftedWeaponName` 改成传入值，**并且**调用 `_craftedItemObject.SetCraftedWeaponName`
        /// 把物品名一起改掉。批量循环里若"每件写完再还原默认名"，还原那一步会把**刚写好的物品名改回裸名**
        /// （实测调用栈：ItemObject.set_Name ← SetCraftedWeaponName ← Crafting.SetCraftedWeaponName ← 反射）。
        /// 因此改为只写物品名（复刻 `ItemObject.SetCraftedWeaponName` 的两句），**完全不碰 Crafting 的状态**：
        ///   CraftedWeaponName 始终保持基础名 → 下一件 GenerateItem 用基础名 + 我们的前缀拼装，既不叠加也不需要还原。
        /// </summary>
        internal static void WriteItemName(ItemObject item, string finalName)
        {
            if (item == null || string.IsNullOrEmpty(finalName)) return;
            TextObject text = new TextObject("{=!}" + finalName);
            // ① 写物品名（ItemObject.Name 是 private setter）
            PropertyInfo nameProp = typeof(ItemObject).GetProperty("Name",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo setter = nameProp != null ? nameProp.GetSetMethod(true) : null;
            if (setter != null) setter.Invoke(item, new object[] { text });
            // ② 同步 WeaponDesign.WeaponName（与原生 ItemObject.SetCraftedWeaponName 的第二句一致）
            try { item.WeaponDesign?.SetWeaponName(text); } catch { }
        }

        static bool Prefix(WeaponDesignVM __instance)
        {
            try
            {
                CraftingBulkForgeMixin bulk = CraftingBulkForgeMixin.Current;
                if (bulk == null || !bulk._isBulkForging) return true;

                // 1. 反射取 _crafting 与其基础名（CraftedWeaponName）
                if (_craftingField == null)
                    _craftingField = typeof(WeaponDesignVM).GetField("_crafting", BindingFlags.Instance | BindingFlags.NonPublic);
                object crafting = _craftingField?.GetValue(__instance);
                TextObject baseName = null;
                if (crafting != null)
                {
                    if (_craftingNameProp == null)
                        _craftingNameProp = crafting.GetType().GetProperty("CraftedWeaponName");
                    baseName = _craftingNameProp?.GetValue(crafting) as TextObject;
                }

                // 2. 成品名固化到物品
                string finalName = CraftedWeaponNameResolver.Resolve(baseName);
                TextObject finalText = new TextObject("{=!}" + finalName);
                ItemObject craftedItem = __instance.CraftedItemObject;
                ICraftingCampaignBehavior behavior = Campaign.Current?.GetCampaignBehavior<ICraftingCampaignBehavior>();
                string nameBeforeWrite = craftedItem != null && craftedItem.Name != null ? craftedItem.Name.ToString() : "(空)";

                // 写物品名（唯一正确路径，见 WriteItemName 注释）
                WriteItemName(craftedItem, finalName);
                // 存档字典同步（原生 ExecuteFinalizeCrafting 的第②步，只更新 _craftedItemDictionary，不动物品名）
                if (craftedItem != null) behavior?.SetCraftedWeaponName(craftedItem, finalText);

                // 2.4 ⚠️ **词缀绑定**（2026-09-25 新增：解除"传奇模式不能批量"限制后，这一步必须有）
                //     批量路径自己写名字、**不经过 `ItemObject.SetCraftedWeaponName`**，而后者上的注解补丁
                //     （`AffixPatches.ItemObject_SetCraftedWeaponName_Affix` → `AffixEngine.BindPendingTo`）
                //     是锻造武器**唯一**的绑定点 ⇒ 漏掉它就等于批量产出"有名字、有 modifier、
                //     但**没有词缀记录**"的装备：面板无括号、数值不乘算、**读档后也救不回来**
                //     （2026-09-24 那把坏掉的双手斧正是这个成因，见 `内部经验记录`）。
                //     ⚠️ 判据用 `ShouldMarkName()`（= 本件有待绑定词缀）⇒ 词缀系统关着时连调用都不发生，
                //        与命名链（`CraftedWeaponNameResolver.Resolve`）用的是同一个判据，绝不会不同步。
                if (craftedItem != null && AffixHookProxy.ShouldMarkName())
                {
                    if (AffixHookProxy.BindPendingItem(craftedItem))
                    {
                        DebugLog.Info($"[SmithMod][词缀] 批量锻造：词缀已绑定（{craftedItem.StringId}）");
                    }
                    else
                    {
                        DebugLog.Warn($"[SmithMod][词缀] 批量锻造：词缀绑定失败（本件只会有名字、没有词缀记录）"
                            + $"（{craftedItem.StringId}）");
                    }
                }

                // 2.5 诊断探针：逐件记录命名链路每一环的实际取值（受开发者选项控制，默认零开销）
                try
                {
                    if (DebugLog.UiTraceEnabled)
                    {
                        bool qualitySwitchOn = true;
                        try { qualitySwitchOn = SmithModSettings.Instance.EnableCraftedQualityName; } catch { }
                        ItemModifier curModifier = behavior?.GetCurrentItemModifier();
                                                // 直接核对背包里锻造武器的实际显示名（= UI 数据源），每批只 dump 一次
                        // 登记快照：若干帧后复查这件武器的名字有没有被别处改掉
                        string nameNow = craftedItem != null && craftedItem.Name != null ? craftedItem.Name.ToString() : null;
                    }
                }
                catch { }

                // 3. 【已移除】原先此处会把 _crafting 的名字"还原为 baseName"以防前缀叠加。
                //    但 `Crafting.SetCraftedWeaponName` 是**双写**的（同时改 CraftedWeaponName 与 _craftedItemObject.Name），
                //    这个还原会把刚写好的物品名改回裸名——实测就是这么丢掉前缀的
                //    （调用栈：ItemObject.set_Name ← SetCraftedWeaponName ← Crafting.SetCraftedWeaponName ← 反射）。
                //    现在改为 WriteItemName() 只写物品名、完全不碰 Crafting 状态：
                //    CraftedWeaponName 始终是基础名，下一件生成后再拼前缀，既不叠加也无需还原。

                // 4. 性能关键：不在每件调用 ExecuteFinalizeCrafting——其自由分支会 RefreshWeaponDesignMode
                //    重建整套武器类别/订单/历史/3D界面（批量打同一设计纯属浪费，是逐件卡顿主因）。
                //    界面复位推迟到整批结束由 FinalizeBulkCraftDesign 只做一次。
                return false;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][批量锻造] 拦截命名弹窗异常，回退原生弹窗: {ex.Message}\n{ex.StackTrace}");
                return true;
            }
        }
    }
}


namespace SmithMod.GUI.Mixins
{
    [ViewModelMixin("RefreshValues")]
    public partial class WeaponDesignVMMixin : BaseViewModelMixin<WeaponDesignVM>
    {
        // 当前Mixin实例，供Tick访问
        public static WeaponDesignVMMixin Current { get; private set; }

        public static string CurrentLoadedRecipeName { get; internal set; }
        private bool _isRecipePanelOpen;
        private RecipeItemVM _selectedRecipe;
        private MBBindingList<RecipeItemVM> _recipeList;

        private void OnRecipeItemSelected(WeaponDesignSelectorVM selector)
        {
            RecipeItemVM item = selector as RecipeItemVM;
            if (item == null)
                return;

            // 切换选中高亮
            foreach (RecipeItemVM recipe in _recipeList)
            {
                recipe.IsSelected = recipe.Id == item.Id;
            }
            // 更新主选中项
            SelectedRecipe = item;
        }

        /// <summary>
        /// 获取当前选中武器模板的ID
        /// </summary>
        private string GetCurrentTemplateId()
        {
            if (ViewModel == null) return null;

            // 直接用官方公开属性，和原生UI绑定的是同一个
            string templateId = ViewModel.CurrentCraftedWeaponTemplateId;

            return templateId;
        }

        // 新增：单次豁免标记 + 哈希缓存
        private int _lastDesignHash;
        private bool _skipNextCacheClear; // 主动加载配方时，跳过本次缓存清空

        public WeaponDesignVMMixin(WeaponDesignVM vm) : base(vm)
        {
            Current = this;
            _recipeList = new MBBindingList<RecipeItemVM>();
            // ⚠️ 打开界面时复位传奇模式：不让上一次打开时的开关状态残留
            //（全局开关"切模式/重开界面后仍为真"正是此前那类跨模式泄漏缺陷的根因）
            AffixHookProxy.ResetLegendaryOnScreenOpen();
            // 移除原 PropertyChanged 事件订阅
        }

        #region 传奇锻造模式
        /// <summary>
        /// 传奇锻造模式开关状态（绑定给界面按钮的 IsSelected）。
        /// ⚠️ 纯读属性 + 由命令切换：改 setter 会让 Gauntlet 的双向绑定在刷新时回写，
        /// 反而可能把状态冲掉（项目在金币精炼开关上已踩过同类问题）。
        /// </summary>
        [DataSourceProperty]
        public bool IsLegendaryMode => AffixHookProxy.IsLegendaryActive();

        /// <summary>开关按钮文字（含勾选态描述）</summary>
        [DataSourceProperty]
        public string LegendaryToggleText =>
            AffixHookProxy.IsLegendaryEnabled() ? ModText.Legendary_On : ModText.Legendary_Off;

        /// <summary>
        /// 开关是否可见：**总闸（MCM「启用词缀系统」）关着时完全不显示** ——
        /// 避免玩家看到一个点了没反应的按钮（维护者明确要求）。
        /// </summary>
        [DataSourceProperty]
        public bool IsLegendaryToggleVisible =>
            AffixHookProxy.IsFeatureAvailable() && IsLegendaryAllowedMode;

        /// <summary>
        /// 当前模式是否**允许**传奇锻造 —— 「自由锻造」与「材料制作（装备制作）」两种模式允许。
        ///
        /// 维护者 2026-09-23 决定：**装备制作的传奇锻造重新放开**（那条分支曾被 `29d0735` 摘掉）。
        /// 恢复的前提已经具备：装备制作那条路现在会挂**我们自己的 modifier**（不再是原生品质 modifier），
        /// 并造独立实例 + 绑定词缀（见 `RecastVMMixin` 的 3.5 段）⇒ 词缀真的会生效、也不会串号。
        /// 只放开**材料路线**（`IsMaterialMode`）；"使用第纳尔定制"的金模式不产出词缀，开关仍不显示。
        ///
        /// ⚠️ 为什么必须做模式门控（维护者 2026-09-22 要求）：
        /// 传奇模式一旦开启会**禁用批量功能**并让产出带词缀，而订单锻造 / 熔炼 / 精炼 /
        /// 装备制作各有自己的产出语义 —— "开着开关却点不动或产出不受控"就是跨模式泄漏。
        /// 判据全部读**原生实时模式属性**（不用自己缓存的标志位，避免不同步）。
        ///
        /// ⚠️ 历史（2026-09-22）：这条材料制作分支曾被摘掉，`RecastVMMixin` 里那套
        /// "掷词缀 + 造独立实例 + 绑定"的代码当时**原样保留不删**（入口条件达成不了），
        /// 现在入口条件达成、代码直接启用，无需再改那一段。
        /// </summary>
        private bool IsLegendaryAllowedMode
        {
            get
            {
                try
                {
                    // 自由锻造：锻造界面 + 自由模式（`IsMainActionCrafting` 已排除装备制作 / 重铸）
                    if (ViewModel != null && ViewModel.IsInFreeMode && RecastVMMixin.IsMainActionCrafting)
                    {
                        return true;
                    }
                    // ② 材料制作（装备制作）+ 材料路线（`IsMaterialMode` = 未开"使用第纳尔定制"）
                    //    ⚠️ 维护者 2026-09-23 恢复：装备制作也会产出词缀（+ 独立实例 + 唯一 id）⇒ 开关重新显示。
                    //    金模式（第纳尔定制）不产出词缀 ⇒ 那一边仍然不显示，两者口径保持一致。
                    if (RecastVMMixin.Current != null
                        && RecastVMMixin.Current.IsInEquipmentCraftMode
                        && RecastVMMixin.Current.IsMaterialMode)
                    {
                        return true;
                    }
                }
                catch (Exception exMode)
                {
                    DebugLog.Error("[SmithMod][传奇模式] 模式可见性判定异常，按不允许处理: " + exMode.Message);
                }
                return false;
            }
        }

        /// <summary>切换传奇锻造模式（进入后批量功能禁用、产出的装备带全随机词缀）</summary>
        [DataSourceMethod]
        public void ExecuteToggleLegendaryMode()
        {
            AffixHookProxy.ToggleLegendary();
            // 状态变了要通知界面重读（否则按钮的勾选与文字不会刷新）
            OnPropertyChanged(nameof(IsLegendaryMode));
            OnPropertyChanged(nameof(LegendaryToggleText));
            DebugLog.Info($"[SmithMod][传奇模式] 界面按钮切换 → {(AffixHookProxy.IsLegendaryEnabled() ? "开" : "关")}");
        }
        #endregion


        #region 面板控制
        [DataSourceProperty]
        public bool IsRecipePanelOpen
        {
            get => _isRecipePanelOpen;
            set
            {
                if (_isRecipePanelOpen != value)
                {
                    _isRecipePanelOpen = value;
                    OnPropertyChanged(nameof(IsRecipePanelOpen));

                    if (value)
                    {
                        LoadRecipeList();
                    }
                }
            }
        }

        [DataSourceMethod]
        public void ExecuteOpenRecipePopup()
        {
            IsRecipePanelOpen = !IsRecipePanelOpen;
        }


        /// <summary>
        /// 关闭配方面板（对应右上角×按钮）
        /// </summary>
        [DataSourceMethod]
        public void ExecuteCloseRecipePopup()
        {
            IsRecipePanelOpen = false;
        }
        #endregion

        #region 列表数据
        [DataSourceProperty]
        public MBBindingList<RecipeItemVM> RecipeList
        {
            get => _recipeList;
            set
            {
                if (_recipeList != value)
                {
                    _recipeList = value;
                    OnPropertyChanged(nameof(RecipeList));
                }
            }
        }

        [DataSourceProperty]
        public RecipeItemVM SelectedRecipe
        {
            get => _selectedRecipe;
            set
            {
                if (_selectedRecipe != value)
                {
                    _selectedRecipe = value;
                    OnPropertyChanged(nameof(SelectedRecipe));
                    OnPropertyChanged(nameof(CanLoadRecipe));
                    OnPropertyChanged(nameof(CanDeleteRecipe));
                    // 新增：同步刷新按钮启用态
                    OnPropertyChanged(nameof(HasSelectedRecipe));
                }
            }
        }

        /// <summary>
        /// 是否有选中的配方，控制底部按钮启用状态
        /// </summary>
        [DataSourceProperty]
        public bool HasSelectedRecipe => SelectedRecipe != null;

        [DataSourceProperty]
        public bool CanLoadRecipe => SelectedRecipe != null && ViewModel != null;

        [DataSourceProperty]
        public bool CanDeleteRecipe => SelectedRecipe != null;

        [DataSourceProperty]
        public bool CanOpenRecipe => ViewModel != null && ViewModel.IsInFreeMode;
        #endregion

        #region 保存当前配方功能
        /// <summary>
        /// 保存当前配方按钮是否可见：自由模式 + 主按钮可用
        /// </summary>
        [DataSourceProperty]
        public bool IsSaveCurrentRecipeVisible =>
            ViewModel != null && ViewModel.IsInFreeMode && RecastVMMixin.IsMainActionCrafting;

        [DataSourceProperty]
        public bool CanSaveCurrentRecipe
        {
            get
            {
                // 仅校验是否在自由模式，放开所有部件限制，按钮始终可用
                return ViewModel != null && ViewModel.IsInFreeMode;
            }
        }

        [DataSourceMethod]
        public void ExecuteSaveCurrentRecipe()
        {
            if (ViewModel == null)
                return;

            if (!ViewModel.IsInFreeMode)
                return;

            // 读取武器模板
            FieldInfo craftingField = typeof(WeaponDesignVM).GetField("_crafting", BindingFlags.Instance | BindingFlags.NonPublic);
            Crafting crafting = craftingField?.GetValue(ViewModel) as Crafting;
            CraftingTemplate template = crafting?.CurrentCraftingTemplate;
            if (template == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    ModText.Recipe_NoTemplate, Colors.Red));
                return;
            }

            // 从原生武器设计中收集所有部件槽位
            PropertyInfo currentDesignProp = typeof(Crafting).GetProperty(
                "CurrentWeaponDesign",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            WeaponDesign currentDesign = currentDesignProp?.GetValue(crafting) as WeaponDesign;

            if (currentDesign == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    ModText.Recipe_NoDesign, Colors.Red));
                return;
            }

            List<CraftingPieceSlotData> pieceSlots = new List<CraftingPieceSlotData>();
            for (int i = 0; i < currentDesign.UsedPieces.Length; i++)
            {
                WeaponDesignElement element = currentDesign.UsedPieces[i];
                if (element == null || !element.IsValid || element.CraftingPiece == null)
                    continue;
                if (string.IsNullOrEmpty(element.CraftingPiece.StringId))
                    continue;

                pieceSlots.Add(new CraftingPieceSlotData
                {
                    PieceType = i,
                    PieceId = element.CraftingPiece.StringId,
                    Scale = element.ScalePercentage
                });
            }

            // 组装配方数据
            FieldInfo nameField = typeof(WeaponDesignVM).GetField(
                "_itemName",
                BindingFlags.Instance | BindingFlags.NonPublic);
            string weaponName = nameField?.GetValue(ViewModel) as string;

            CraftingRecipeData recipe = new CraftingRecipeData
            {
                RecipeName = string.IsNullOrWhiteSpace(weaponName)
                    ? ModText.Common_UnnamedRecipe
                    : weaponName.Trim(),
                WeaponTemplateId = template.StringId,
                WeaponName = weaponName,
                Pieces = pieceSlots,
                SchemaVersion = 2
            };

            // 执行保存
            RecipeManager.Instance.AddRecipe(recipe);
            InformationManager.DisplayMessage(new InformationMessage(
                string.Format(ModText.Recipe_Saved, recipe.RecipeName),
                Color.FromUint(0xFF00C853)));

            if (IsRecipePanelOpen)
            {
                LoadRecipeList();
            }

            OnPropertyChanged(nameof(CanSaveCurrentRecipe));
        }
        #endregion

        #region 自动完成订单
        [DataSourceProperty]
        public bool IsAutoCompleteOrderVisible =>
            SmithModSettings.Instance.EnableAutoCompleteOrder
            && ViewModel != null
            && ViewModel.IsInOrderMode
            && RecastVMMixin.IsMainActionCrafting;

        [DataSourceMethod]
        public void ExecuteAutoCompleteOrder()
        {
            if (ViewModel == null)
                return;

            if (!ViewModel.IsInOrderMode)
                return;

            if (!SmithModSettings.Instance.EnableAutoCompleteOrder)
                return;

            AutoCompleteOrderLogic.Execute(ViewModel);
        }
        #endregion

        #region 核心操作命令
        /// <summary>
        /// 将选中配方完整加载到自由锻造界面
        /// 调用原生 SetDesignManually 私有方法，自动同步所有UI状态
        /// </summary>
        [DataSourceMethod]
        public void ExecuteLoadSelectedRecipe()
        {
            if (SelectedRecipe == null || ViewModel == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_SelectFirst, Colors.Red));
                return;
            }

            CraftingRecipeData recipe = SelectedRecipe.Recipe;
            if (recipe == null || recipe.Pieces == null || recipe.Pieces.Count == 0)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_DataCorrupt, Colors.Red));
                return;
            }

            try
            {
                // 1. 校验目标模板是否存在
                CraftingTemplate targetTemplate = MBObjectManager.Instance.GetObject<CraftingTemplate>(recipe.WeaponTemplateId);
                if (targetTemplate == null)
                {
                    InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_TemplateMissing, Colors.Red));
                    return;
                }

                // 2. 校验所有部件并组装【数组】参数（严格匹配原生签名）
                ValueTuple<CraftingPiece, int>[] pieces = new ValueTuple<CraftingPiece, int>[recipe.Pieces.Count];
                for (int i = 0; i < recipe.Pieces.Count; i++)
                {
                    var slot = recipe.Pieces[i];
                    CraftingPiece piece = MBObjectManager.Instance.GetObject<CraftingPiece>(slot.PieceId);
                    if (piece == null)
                    {
                        InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Recipe_PartMissing, slot.PieceId), Colors.Red));
                        return;
                    }
                    // 缩放范围校验（兼容C#7.3，不用Math.Clamp），支持0%-1000%缩放覆盖MCM解锁范围
                    int safeScale = slot.Scale < 0 ? 0 : (slot.Scale > 1000 ? 1000 : slot.Scale);
                    pieces[i] = ValueTuple.Create(piece, safeScale);
                }

                // 3. 反射调用原生 SetDesignManually 方法
                MethodInfo setDesignMethod = typeof(WeaponDesignVM).GetMethod(
                    "SetDesignManually",
                    BindingFlags.Instance | BindingFlags.NonPublic);

                if (setDesignMethod == null)
                {
                    InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_NativeMethodMissing, Colors.Red));
                    return;
                }

                // 传入数组，类型完全匹配
                setDesignMethod.Invoke(ViewModel, new object[] { targetTemplate, pieces, true });

                // 4. 应用武器名称并缓存配方名
                FieldInfo nameField = typeof(WeaponDesignVM).GetField(
                    "_itemName",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                nameField?.SetValue(ViewModel, recipe.WeaponName ?? string.Empty);
                CurrentLoadedRecipeName = recipe.RecipeName;
                // 同步更新hash基准，避免Tick立刻判定为修改
                _lastDesignHash = GetCurrentDesignHash();
                // ===== 新增：标记下一次OnRefresh不清空缓存 =====
                _skipNextCacheClear = true;

                // 5. 关闭面板并刷新UI
                IsRecipePanelOpen = false;
                ViewModel.RefreshValues();

                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Recipe_Loaded, recipe.RecipeName),
                    Color.FromUint(0xFF00C853)));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    ModText.Recipe_LoadFailed + ex.Message + "\n" + ex.StackTrace, Colors.Red));
            }
        }

        /// <summary>
        /// 删除选中配方，点击后弹出二次确认框，确认后才执行删除
        /// </summary>
        [DataSourceMethod]
        public void ExecuteDeleteSelectedRecipe()
        {
            if (SelectedRecipe == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_SelectFirst, Colors.Red));
                return;
            }

            // 弹出原生确认对话框
            InformationManager.ShowInquiry(new InquiryData(
                ModText.Recipe_DeleteTitle,
                ModText.Recipe_DeleteConfirm,
                true,
                true,
                ModText.Common_OK,
                ModText.Common_Cancel,
                () =>
                {
                    // 点击确认后执行删除逻辑
                    bool success = RecipeManager.Instance.DeleteRecipe(SelectedRecipe.Id);
                    if (success)
                    {
                        LoadRecipeList();
                        SelectedRecipe = null;
                        InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_Deleted, Color.FromUint(0xFF00C853)));
                    }
                    else
                    {
                        InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_CannotDeletePreset, Colors.Red));
                    }
                },
                null // 点击取消不执行任何操作，直接关闭弹窗
            ));
        }
        /// <summary>
        /// 导出选中配方：生成分享码并保存到桌面文本文件
        /// </summary>
        [DataSourceMethod]
        public void ExecuteExportSelectedRecipe()
        {
            if (SelectedRecipe?.Recipe == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_SelectFirst, Colors.Red));
                return;
            }

            try
            {
                string filePath = RecipeShareCodeHelper.ExportToDesktop(SelectedRecipe.Recipe);
                if (string.IsNullOrEmpty(filePath))
                {
                    InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_ShareCodeFailed, Colors.Red));
                    return;
                }

                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Recipe_ShareCodeSaved, Path.GetFileName(filePath)),
                    Color.FromUint(0xFF00C853)));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_ExportFailed + ex.Message, Colors.Red));
                DebugLog.Error($"[SmithMod][导出分享码] 异常: {ex.Message}\n{ex.StackTrace}");
            }
        }
        /// <summary>
        /// 重命名选中配方，对应XML的ExecuteRenameSelectedRecipe
        /// 弹出原生文本输入弹窗，手动输入新名称
        /// </summary>
        [DataSourceMethod]
        public void ExecuteRenameSelectedRecipe()
        {
            if (SelectedRecipe == null) return;

            // 提前缓存当前选中项，避免弹窗期间选中态变化导致异常
            string targetId = SelectedRecipe.Id;
            string currentName = SelectedRecipe.RecipeName;

            InformationManager.ShowTextInquiry(new TextInquiryData(
                ModText.Recipe_RenameTitle,
                ModText.Recipe_RenamePrompt,
                true,
                true,
                ModText.Common_OK,
                ModText.Common_Cancel,
                newName => OnRenameConfirmed(targetId, newName),
                null,
                false,          // 9. 是否密码模式
                null,           // 10. 输入校验规则
                string.Empty,   // 11. 音效路径
                currentName     // 12. 默认输入文本：填充当前配方名
            ));
        }

        private void OnRenameConfirmed(string recipeId, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_NameEmpty, Colors.Red));
                return;
            }

            bool success = RecipeManager.Instance.UpdateRecipeName(recipeId, newName);
            if (success)
            {
                LoadRecipeList();
                // 重新高亮选中项
                RecipeItemVM matchItem = _recipeList.FirstOrDefault(r => r.Id == recipeId);
                if (matchItem != null)
                {
                    matchItem.IsSelected = true;
                    SelectedRecipe = matchItem;
                }

                InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Recipe_Renamed, newName), Color.FromUint(0xFF00C853)));
            }
            else
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_CannotRenamePreset, Colors.Red));
            }
        }

        /// <summary>
        /// 导入配方：弹出原生输入框，粘贴分享码后确认导入
        /// </summary>
        [DataSourceMethod]
        public void ExecuteImportRecipes()
        {
            InformationManager.ShowTextInquiry(new TextInquiryData(
                ModText.Recipe_ImportTitle,
                ModText.Recipe_ImportPrompt,
                true,
                true,
                ModText.Recipe_ImportConfirm,
                ModText.Common_Cancel,
                OnShareCodeImportConfirmed,
                null,
                false,
                null,
                string.Empty,
                string.Empty
            ));
        }

        /// <summary>
        /// 分享码导入确认回调
        /// </summary>
        private void OnShareCodeImportConfirmed(string shareCode)
        {
            if (string.IsNullOrWhiteSpace(shareCode))
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_ShareCodeEmpty, Colors.Red));
                return;
            }

            if (!RecipeShareCodeHelper.TryDecodeRecipe(shareCode, out CraftingRecipeData recipe, out string error))
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_ImportFailed + error, Colors.Red));
                return;
            }

            // 去重校验：同模板 + 同名视为重复
            bool exists = RecipeManager.Instance.LoadedRecipes.Any(r =>
                r.WeaponTemplateId == recipe.WeaponTemplateId &&
                r.RecipeName.Equals(recipe.RecipeName, StringComparison.Ordinal));

            if (exists)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_AlreadyExists, Colors.Yellow));
                return;
            }

            // 加入配方管理器，与原有JSON导入完全等价
            RecipeManager.Instance.AddRecipe(recipe);

            // 实时刷新列表
            if (IsRecipePanelOpen)
            {
                LoadRecipeList();
            }

            InformationManager.DisplayMessage(new InformationMessage(
                string.Format(ModText.Recipe_Imported, recipe.RecipeName),
                Color.FromUint(0xFF00C853)));
        }
        #endregion

        #region 内部辅助方法
        
        private void LoadRecipeList()
        {
            DebugLog.Info("[SmithMod][配方列表] ===== 开始加载 =====");

            // 1. 列表初始化防护
            if (_recipeList == null)
            {
                DebugLog.Info("[SmithMod][配方列表] 步骤1: _recipeList 为null，重新初始化");
                _recipeList = new MBBindingList<RecipeItemVM>();
            }
            DebugLog.Info("[SmithMod][配方列表] 步骤1: 列表实例正常");

            // 2. 管理器单例校验
            if (RecipeManager.Instance == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    "[SmithMod] " + ModText.Recipe_ManagerNotInit, Colors.Red));
                DebugLog.Info("[SmithMod][配方列表] 步骤2: 管理器为null，中止加载");
                return;
            }
            DebugLog.Info("[SmithMod][配方列表] 步骤2: 管理器单例正常");

            try
            {
                // 3. 清空列表
                _recipeList.Clear();
                DebugLog.Info("[SmithMod][配方列表] 步骤3: 列表清空完成");

                // 4. 获取全量配方数据
                IReadOnlyList<CraftingRecipeData> allRecipes = RecipeManager.Instance.LoadedRecipes;
                if (allRecipes == null)
                {
                    DebugLog.Info("[SmithMod][配方列表] 步骤4: LoadedRecipes 为null");
                    return;
                }
                DebugLog.Info($"[SmithMod][配方列表] 步骤4: 获取到配方总数 = {allRecipes.Count}");

                // 5. 获取当前武器模板
                string currentTemplateId = null;
                try
                {
                    currentTemplateId = GetCurrentTemplateId();
                    DebugLog.Info($"[SmithMod][配方列表] 步骤5: 当前模板ID = {currentTemplateId ?? "空"}");
                }
                catch (Exception ex)
                {
                    DebugLog.Error($"[SmithMod][配方列表] 步骤5: 获取模板ID异常 - {ex.Message}");
                }

                int index = 0;
                foreach (CraftingRecipeData recipe in allRecipes)
                {
                    DebugLog.Info($"[SmithMod][配方列表] 步骤6: 正在处理第 {index} 条配方");
                    index++;

                    // 基础空校验
                    if (recipe == null)
                    {
                        DebugLog.Info("[SmithMod][配方列表] 跳过null配方");
                        continue;
                    }
                    DebugLog.Info($"[SmithMod][配方列表] 配方名: {recipe.RecipeName ?? "null"}, 模板ID: {recipe.WeaponTemplateId ?? "null"}");

                    // 模板过滤
                    if (!string.IsNullOrEmpty(currentTemplateId) && recipe.WeaponTemplateId != currentTemplateId)
                        continue;

                    // 名称校验
                    if (string.IsNullOrEmpty(recipe.RecipeName))
                    {
                        DebugLog.Info("[SmithMod][配方列表] 跳过空名称配方");
                        continue;
                    }

                    // 7. 构造RecipeItemVM（最高概率崩溃点）
                    RecipeItemVM itemVM = null;
                    try
                    {
                        itemVM = new RecipeItemVM(recipe, OnRecipeItemSelected);
                        DebugLog.Info("[SmithMod][配方列表] 步骤7: VM构造成功");
                    }
                    catch (Exception ex)
                    {
                        DebugLog.Error($"[SmithMod][配方列表] 步骤7: VM构造失败 - {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                        continue;
                    }

                    // 8. 有效性校验并加入列表
                    if (itemVM == null || string.IsNullOrEmpty(itemVM.Id))
                    {
                        DebugLog.Info("[SmithMod][配方列表] 步骤8: VM无效，跳过");
                        continue;
                    }

                    _recipeList.Add(itemVM);
                    DebugLog.Info("[SmithMod][配方列表] 步骤8: 已加入列表");
                }

                DebugLog.Info($"[SmithMod][配方列表] ===== 加载完成，共 {_recipeList.Count} 条 =====");
            }
            catch (Exception ex)
            {
                string errorTitle = "[SmithMod] " + (ModText.UseEnglish ? "Recipe list load error" : "配方列表加载异常");
                string errorDetail = $"{ex.GetType().Name}: {ex.Message}";
                InformationManager.DisplayMessage(new InformationMessage($"{errorTitle} - {errorDetail}", Colors.Red));
                DebugLog.Error($"{errorTitle}\n{errorDetail}\n{ex.StackTrace}");
            }
        }
        #endregion

        public override void OnRefresh()
        {
            base.OnRefresh();

            // 传奇锻造只在「自由锻造」「材料制作」可用：切到别的模式要**自动退出**并隐藏按钮。
            // ⚠️ `LegendaryMode.Set` 内部有 `if (Enabled == value) return;` ⇒ 重复调用不会刷日志。
            try
            {
                if (!IsLegendaryAllowedMode && AffixHookProxy.IsLegendaryEnabled())
                {
                    AffixHookProxy.ResetLegendary("切换到不支持传奇锻造的模式");
                }
                // 模式可能刚变化 ⇒ 显隐、勾选态、按钮文字都要通知界面重读
                OnPropertyChanged(nameof(IsLegendaryToggleVisible));
                OnPropertyChanged(nameof(IsLegendaryMode));
                OnPropertyChanged(nameof(LegendaryToggleText));
            }
            catch (Exception exLegendaryMode)
            {
                DebugLog.Error("[SmithMod][传奇模式] 模式门控刷新异常: " + exLegendaryMode.Message);
            }

            OnPropertyChanged(nameof(CanOpenRecipe));
            OnPropertyChanged(nameof(CanSaveCurrentRecipe));
            OnPropertyChanged(nameof(IsSaveCurrentRecipeVisible));
            OnPropertyChanged(nameof(IsAutoCompleteOrderVisible));


            int currentHash = GetCurrentDesignHash();

            // 核心修正：有豁免标记时，消耗标记并跳过本次清空
            if (_skipNextCacheClear)
            {
                _skipNextCacheClear = false;
                _lastDesignHash = currentHash; // 更新哈希基准，不清理缓存
                DebugLog.Info("[SmithMod][缓存] 主动加载配方，豁免本次缓存清空");
            }
            else if (currentHash != 0 && currentHash != _lastDesignHash)
            {
                // 非主动加载的设计变更（用户手动改配件/尺寸），正常清空缓存
                string oldName = CurrentLoadedRecipeName;
                CurrentLoadedRecipeName = null;
                _lastDesignHash = currentHash;
                DebugLog.Info("[SmithMod][缓存] 武器设计已变更，清空配方名缓存");
            }

            if (IsRecipePanelOpen)
            {
                LoadRecipeList();
            }
        }

        /// <summary>
        /// 计算当前武器设计的简易哈希
        /// </summary>
        private int GetCurrentDesignHash()
        {
            try
            {
                FieldInfo craftingField = typeof(WeaponDesignVM).GetField("_crafting",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Crafting crafting = craftingField?.GetValue(ViewModel) as Crafting;
                WeaponDesign design = crafting?.CurrentWeaponDesign;

                if (design?.UsedPieces == null)
                    return 0;

                int hash = 17;
                foreach (var piece in design.UsedPieces)
                {
                    if (piece?.CraftingPiece == null)
                        continue;
                    string pieceId = piece.CraftingPiece.StringId;
                    if (pieceId != null)
                        hash = hash * 31 + pieceId.GetHashCode();
                    hash = hash * 31 + piece.ScalePercentage.GetHashCode();
                }
                return hash;
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][哈希计算] 异常: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// 每帧检查当前设计是否变化，变化则清空缓存
        /// </summary>
        public static void Tick()
        {
            if (Current == null) return;
            // 有跳过标记就不检查，留给OnRefresh处理
            if (Current._skipNextCacheClear) return;
            // 有缓存才需要检查
            if (string.IsNullOrEmpty(CurrentLoadedRecipeName)) return;

            int currentHash = Current.GetCurrentDesignHash();
            if (currentHash != 0 && currentHash != Current._lastDesignHash)
            {
                // 设计被用户修改了，清空缓存
                string oldName = CurrentLoadedRecipeName;
                CurrentLoadedRecipeName = null;
                Current._lastDesignHash = currentHash;
                DebugLog.Info("[SmithMod][缓存] 实时检测到设计变更，清空配方名缓存");
            }
        }

        public override void OnFinalize()
        {
            base.OnFinalize();

            // 退出铁匠界面时复位传奇模式（双保险：构造函数进界面时也会复位）
            AffixHookProxy.ResetLegendary("离开铁匠界面");

            _recipeList?.Clear();
            string cachedName = CurrentLoadedRecipeName;
            CurrentLoadedRecipeName = null;
            _lastDesignHash = 0;
            _skipNextCacheClear = false;
            Current = null;
            // 退出锻造界面时合并所有相同锻造武器
            SmithingIsEqualToPatch.MergeAllCraftedWeapons();
            DebugLog.Info("[SmithMod][缓存] 离开武器设计界面，已清空配方名缓存");
        }

    }
}