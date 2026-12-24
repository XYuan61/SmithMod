using System;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ViewModelCollection.Inventory;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 在物品栏扩展面板（点击物品后弹出的按钮区）的预览按钮左侧添加"重命名"按钮。
    /// 点击后检测当前物品是否为锻造武器，是则弹出文本输入框修改名称，否则提示"当前不是锻造武器"。
    /// </summary>
    [ViewModelMixin("RefreshValues")]
    public class SPItemRenameMixin : BaseViewModelMixin<SPItemVM>
    {
        // ItemObject.SetCraftedWeaponName 是 internal 方法，外部程序集需反射调用
        private static readonly MethodInfo _setCraftedWeaponNameMethod = typeof(ItemObject)
            .GetMethod("SetCraftedWeaponName", BindingFlags.Instance | BindingFlags.NonPublic);

        // CraftingCampaignBehavior._craftedItemDictionary 字段（private），用于安全更新存档字典中的武器名
        private static readonly FieldInfo _craftedItemDictField = typeof(CraftingCampaignBehavior)
            .GetField("_craftedItemDictionary", BindingFlags.Instance | BindingFlags.NonPublic);

        // CraftedItemInitializationData.ItemName 字段（public），直接修改已有条目的名称
        private static readonly FieldInfo _craftedItemNameField = typeof(CraftingCampaignBehavior)
            .GetNestedType("CraftedItemInitializationData", BindingFlags.NonPublic)
            ?.GetField("ItemName", BindingFlags.Instance | BindingFlags.Public);

        private HintViewModel _renameHint;

        /// <summary>
        /// 「重命名」功能是否开启（MCM →「锻造辅助」→「物品重命名按钮」，默认开启）。
        ///
        /// ⚠️ 读设置失败时**按"开启"处理**（fail-open）：这是纯 UI 功能的门控，
        ///    读不到设置就让按钮消失，玩家只会觉得"功能莫名不见了"，排查成本更高。
        ///    失败留一行日志（不静默），与项目里 `EnableCraftedQualityName` 的读法保持一致。
        /// </summary>
        private static bool RenameEnabledInternal()
        {
            try { return SmithModSettings.Instance.EnableItemRename; }
            catch (Exception ex)
            {
                DebugLog.Warn("[SmithMod][重命名] 读取「物品重命名按钮」开关失败，本次按开启处理: " + ex.Message);
                return true;
            }
        }

        /// <summary>供 Prefab 扩展与本类的操作门控共用（单一真源，避免两处判据漂移）。</summary>
        internal static bool IsRenameEnabled()
        {
            return RenameEnabledInternal();
        }

        public SPItemRenameMixin(SPItemVM vm) : base(vm)
        {
            RenameHint = new HintViewModel(new TextObject("{=!}" + ModText.Rename_Title));
        }

        [DataSourceProperty]
        public HintViewModel RenameHint
        {
            get => _renameHint;
            set
            {
                if (_renameHint != value)
                {
                    _renameHint = value;
                    OnPropertyChanged(nameof(RenameHint));
                }
            }
        }

        /// <summary>
        /// 点击"重命名"按钮：检测是否锻造武器，是则弹出文本输入框，否则提示
        /// </summary>
        [DataSourceMethod]
        public void ExecuteRenameItem()
        {
            try
            {
                // ⚠️ 门控（2026-09-26 新增 MCM 开关）：关掉时不弹输入框，并**明确告诉玩家为什么**（失败路径不静默）
                if (!IsRenameEnabled())
                {
                    InformationManager.DisplayMessage(new InformationMessage(
                        ModText.Rename_DisabledByMcm, Colors.Yellow));
                    return;
                }

                if (ViewModel.ItemRosterElement.IsEmpty)
                    return;

                ItemObject item = ViewModel.ItemRosterElement.EquipmentElement.Item;
                // 双重检查：IsCraftedWeapon（WeaponDesign!=null）+ IsCraftedByPlayer（玩家锻造）
                if (item == null || !item.IsCraftedWeapon || !item.IsCraftedByPlayer || item.WeaponDesign == null)
                {
                    InformationManager.DisplayMessage(new InformationMessage(ModText.Rename_NotCrafted, Colors.Red));
                    return;
                }

                string currentName = item.WeaponDesign.WeaponName?.ToString() ?? item.Name?.ToString() ?? "";

                InformationManager.ShowTextInquiry(new TextInquiryData(
                    titleText: ModText.Rename_Title,
                    text: ModText.Rename_Prompt,
                    isAffirmativeOptionShown: true,
                    isNegativeOptionShown: true,
                    affirmativeText: ModText.Common_OK,
                    negativeText: ModText.Common_Cancel,
                    affirmativeAction: new Action<string>(newName => ApplyRename(item, newName)),
                    negativeAction: null,
                    shouldInputBeObfuscated: false,
                    textCondition: new Func<string, Tuple<bool, string>>(s => string.IsNullOrWhiteSpace(s) ? new Tuple<bool, string>(false, ModText.Rename_NameEmpty) : new Tuple<bool, string>(true, null)),
                    soundEventPath: "",
                    defaultInputText: currentName
                ), false, false);
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重命名] 弹出输入框异常: {ex.Message}");
                InformationManager.DisplayMessage(new InformationMessage(ModText.Rename_Failed + ex.Message, Colors.Red));
            }
        }

        private void ApplyRename(ItemObject item, string newName)
        {
            try
            {
                newName = newName?.Trim();
                if (string.IsNullOrEmpty(newName))
                    return;

                // 复刻原生 WeaponDesignResultPopupVM.ExecuteFinalizeCrafting 的命名逻辑
                TextObject nameText = new TextObject("{=!}" + newName, null);

                // 1. 调用 ItemObject.SetCraftedWeaponName（internal，需反射）
                //    该方法同时设置 ItemObject.Name 和 WeaponDesign.WeaponName
                if (_setCraftedWeaponNameMethod != null)
                {
                    _setCraftedWeaponNameMethod.Invoke(item, new object[] { nameText });
                }
                else
                {
                    // 兜底：直接设 WeaponDesign.WeaponName（public）
                    if (item.WeaponDesign != null)
                        item.WeaponDesign.SetWeaponName(nameText);
                }

                // 2. 安全更新存档字典：只修改已有条目的 ItemName 字段，不创建新对象、不替换字典条目
                //    原生 SetCraftedWeaponName 会 new 一个新的 CraftedItemInitializationData 替换旧条目，
                //    外部程序集创建可能不完整导致存档损坏。这里直接改已有对象的字段，零结构变更。
                try
                {
                    if (_craftedItemDictField != null && _craftedItemNameField != null && Campaign.Current != null)
                    {
                        var behavior = Campaign.Current.GetCampaignBehavior<CraftingCampaignBehavior>();
                        if (behavior != null)
                        {
                            var dict = _craftedItemDictField.GetValue(behavior) as System.Collections.IDictionary;
                            if (dict != null && dict.Contains(item))
                            {
                                var entry = dict[item];
                                _craftedItemNameField.SetValue(entry, nameText);
                                DebugLog.Info($"[SmithMod][重命名] 存档字典已更新武器名: {newName}");
                            }
                            else
                            {
                                DebugLog.Info($"[SmithMod][重命名] 警告：字典中未找到该武器条目，名称可能不会持久化");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    DebugLog.Error($"[SmithMod][重命名] 更新存档字典失败（不影响当前名称）: {ex.Message}");
                }

                // 3. 刷新物品栏显示
                ViewModel.RefreshValues();

                InformationManager.DisplayMessage(new InformationMessage(
                    string.Format(ModText.Rename_Done, newName), new Color(0.33f, 0.85f, 0.33f)));
            }
            catch (Exception ex)
            {
                DebugLog.Error($"[SmithMod][重命名] 应用重命名异常: {ex.Message}");
                InformationManager.DisplayMessage(new InformationMessage(ModText.Rename_Failed + ex.Message, Colors.Red));
            }
        }
    }

    /// <summary>
    /// 在 InventoryItemTuple.xml 的 ButtonCarrier 中，PreviewButton 之前插入"重命名"按钮。
    /// Children顺序：0=SliderTransferButton, 1=EquipButton, 2=SlaughterButton, 3=PreviewButton
    /// 插入到Index=3，PreviewButton自动后移到4。
    /// </summary>
    [PrefabExtension("InventoryItemTuple",
        "descendant::Widget[@Id='ButtonCarrier']/Children")]
    internal class RenameButtonExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 3;

        [PrefabExtensionXmlDocument]
        public XmlDocument RenameButtonContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                // ⚠️ 关掉「物品重命名按钮」时**绝不能返回 null**（UIExtenderEx 与前置 mod 会报错）⇒
                //    按项目铁律返回一个**隐藏 + 零尺寸的空 Widget**（不占位、不参与布局、不带任何 Command）。
                //    ⚠️ 这里只在**预制体构建时**求值 ⇒ 改开关后**重开背包**生效；
                //       万一被缓存住导致按钮还在，`ExecuteRenameItem` 那道门控也会拦住操作并给一句明确提示。
                string xml = SPItemRenameMixin.IsRenameEnabled() ? @"
<ButtonWidget
    Id=""RenameButton""
    DoNotPassEventsToChildren=""true""
    WidthSizePolicy=""Fixed""
    HeightSizePolicy=""Fixed""
    SuggestedWidth=""60""
    SuggestedHeight=""!Inventory.Tuple.Extension.SpecialButton.Height""
    HorizontalAlignment=""Right""
    VerticalAlignment=""Center""
    MarginRight=""68""
    Command.Click=""ExecuteRenameItem""
    Brush=""Inventory.Tuple.Extension.SpecialButton""
    GamepadNavigationIndex=""4"">
  <Children>
    <TextWidget
        DoNotAcceptEvents=""true""
        WidthSizePolicy=""StretchToParent""
        HeightSizePolicy=""StretchToParent""
        Text=""重命名""
        Brush=""InventoryDefaultFontBrush""
        Brush.FontSize=""16""
        Brush.TextHorizontalAlignment=""Center""
        Brush.TextVerticalAlignment=""Center""/>
    <HintWidget
        DoNotAcceptEvents=""true""
        DataSource=""{RenameHint}""
        Command.HoverBegin=""ExecuteBeginHint""
        Command.HoverEnd=""ExecuteEndHint""
        WidthSizePolicy=""StretchToParent""
        HeightSizePolicy=""StretchToParent""/>
  </Children>
</ButtonWidget>" : @"
<Widget
    Id=""RenameButtonDisabled""
    IsHidden=""true""
    WidthSizePolicy=""Fixed""
    HeightSizePolicy=""Fixed""
    SuggestedWidth=""0""
    SuggestedHeight=""0"" />";
                // 按钮文本走 ModText（裸中文会在英文模式下泄漏）

                doc.LoadXml(ModText.LocalizeXml(xml));
                return doc;
            }
        }
    }
}
