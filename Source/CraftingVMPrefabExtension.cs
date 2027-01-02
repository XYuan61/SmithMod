using System.Collections.Generic;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using TaleWorlds.GauntletUI.PrefabSystem;

namespace SmithMod
{
    #region 顶部模式按钮区
    /// <summary>
    /// 完整替换 ModeSelection 容器为 ListPanel+HorizontalCentered，三按钮等距排列
    /// 参考重铸按钮方案：完整替换父容器，统一宽度，HorizontalCentered自动等距
    /// </summary>
    [PrefabExtension("CraftingCategory", "descendant::Widget[@Id='ModeSelection']")]
    internal sealed class WeaponDesignRecipeButtonExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Replace;

        [PrefabExtensionXmlDocument]
        public XmlDocument ButtonContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string buttonXml = @"
<ListPanel Id=""ModeSelection"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" MarginTop=""10"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
  <Children>
    <!-- 原生订单按钮 -->
    <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" VerticalAlignment=""Center"">
      <Children>
        <HintWidget DataSource=""{OrderDisabledReasonHint}"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren"" Command.HoverBegin=""ExecuteBeginHint"" Command.HoverEnd=""ExecuteEndHint""/>
        <ButtonWidget Id=""CraftingOrdersButton"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"" Command.Click=""ExecuteOpenOrdersTab"" Brush=""Crafting.Order.CraftingModeButton"" IsSelected=""@IsInOrderMode"" IsEnabled=""@IsOrderButtonActive"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"" GamepadNavigationIndex=""0"">
          <Children>
            <ListPanel WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
              <Children>
                <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" MarginTop=""5"" MarginBottom=""3"" MarginLeft=""3"" MarginRight=""3"" Text=""@ChooseOrderText"" Brush=""Crafting.Mode.Selection.Text"" />
                <Widget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" VerticalAlignment=""Center"" IsHidden=""@IsInOrderMode"">
                  <Children>
                    <QuestMarkerBrushWidget DataSource=""{CraftingOrderPopup}"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedHeight=""27"" QuestMarkerType=""@QuestType"" Brush=""GameMenu.QuestMarker"" />
                  </Children>
                </Widget>
              </Children>
            </ListPanel>
          </Children>
        </ButtonWidget>
      </Children>
    </Widget>
    <!-- 配方管理按钮 -->
    <ButtonWidget Id=""RecipeModeButton"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" VerticalAlignment=""Center"" Brush=""Crafting.Order.CraftingModeButton"" Command.Click=""ExecuteOpenRecipePopup"" IsEnabled=""@CanOpenRecipe"" IsSelected=""@IsRecipePanelOpen"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"" GamepadNavigationIndex=""1"">
      <Children>
        <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginTop=""5"" MarginBottom=""3"" MarginLeft=""3"" MarginRight=""3"" Text=""配方管理"" Brush=""Crafting.Mode.Selection.Text"" Brush.TextHorizontalAlignment=""Center"" Brush.TextVerticalAlignment=""Center""/>
      </Children>
    </ButtonWidget>
    <!-- 原生自由锻造按钮 -->
    <ButtonWidget Id=""CraftingFreeModeButton"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" VerticalAlignment=""Center"" Command.Click=""ExecuteOpenFreeBuildTab"" Brush=""Crafting.Order.CraftingModeButton"" IsSelected=""@IsInFreeMode"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"" GamepadNavigationIndex=""2"">
      <Children>
        <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginTop=""5"" MarginBottom=""3"" MarginLeft=""3"" MarginRight=""3"" Text=""@ChooseWeaponTypeText"" Brush=""Crafting.Mode.Selection.Text"" />
      </Children>
    </ButtonWidget>
  </Children>
</ListPanel>";
                buttonXml = buttonXml.Replace("配方管理", ModText.UI_RecipeManagement);
                doc.LoadXml(buttonXml);
                return doc;
            }
        }
    }
    #endregion

    #region 熔炼界面开关：显示锁定武器（「按种类批量」已改为 MCM 项，见文件末尾注释）
    // 统一结构：外层固定尺寸横向容器 = [纯文字按钮(150) + 外侧独立勾选框(20)]，勾选框在按钮外部
    /// <summary>
    /// "显示锁定武器"开关，挂载到 SmeltingCategoryParent 的 Children，Index=2
    /// </summary>
    [PrefabExtension("SmeltingCategory", "descendant::Widget[@Id='SmeltingCategoryParent']/Children")]
    internal sealed class SmeltingShowLockedButtonExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 2;

        [PrefabExtensionXmlDocument]
        public XmlDocument ButtonContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string buttonXml = @"
<ListPanel
    Id=""ShowLockedWeaponsRow""
    WidthSizePolicy=""Fixed""
    SuggestedWidth=""402""
    HeightSizePolicy=""Fixed""
    SuggestedHeight=""41""
    VerticalAlignment=""top""
    HorizontalAlignment=""Center""
    MarginTop=""80""
    StackLayout.LayoutMethod=""HorizontalLeftToRight"">
  <Children>
    <ButtonWidget
        Id=""ShowLockedWeaponsButton""
        WidthSizePolicy=""Fixed""
        SuggestedWidth=""150""
        HeightSizePolicy=""Fixed""
        SuggestedHeight=""41""
        Brush=""Crafting.Order.CraftingModeButton""
        Command.Click=""ExecuteToggleShowLocked""
        IsSelected=""@ShowLockedWeapons""
        DominantSelectedState=""true""
        UpdateChildrenStates=""true""
        DoNotPassEventsToChildren=""true"">
      <Children>
        <TextWidget
          WidthSizePolicy=""StretchToParent""
          HeightSizePolicy=""StretchToParent""
          MarginTop=""5""
          MarginBottom=""3""
          Text=""显示锁定武器""
          Brush=""Crafting.Mode.Selection.Text""
          Brush.TextHorizontalAlignment=""Center""
          Brush.TextVerticalAlignment=""Center""/>
      </Children>
    </ButtonWidget>
    <BrushWidget
        WidthSizePolicy=""Fixed""
        SuggestedWidth=""20""
        HeightSizePolicy=""Fixed""
        SuggestedHeight=""20""
        VerticalAlignment=""Center""
        MarginLeft=""6""
        Brush=""Crafting.Checkbox.Empty.Button"">
      <Children>
        <ImageWidget WidthSizePolicy=""StretchToParent""
                     HeightSizePolicy=""StretchToParent""
                     Brush=""Crafting.Checkbox.Full.Button""
                     IsVisible=""@ShowLockedWeapons""/>
      </Children>
    </BrushWidget>
    <ButtonWidget
        Id=""ShowCraftedWeaponsButton""
        WidthSizePolicy=""Fixed""
        SuggestedWidth=""190""
        HeightSizePolicy=""Fixed""
        SuggestedHeight=""41""
        MarginLeft=""10""
        Brush=""Crafting.Order.CraftingModeButton""
        Command.Click=""ExecuteToggleShowCrafted""
        IsSelected=""@ShowCraftedWeapons""
        DominantSelectedState=""true""
        UpdateChildrenStates=""true""
        DoNotPassEventsToChildren=""true"">
      <Children>
        <TextWidget
          WidthSizePolicy=""StretchToParent""
          HeightSizePolicy=""StretchToParent""
          MarginTop=""5""
          MarginBottom=""3""
          Text=""显示锻造武器""
          Brush=""Crafting.Mode.Selection.Text""
          Brush.TextHorizontalAlignment=""Center""
          Brush.TextVerticalAlignment=""Center""/>
      </Children>
    </ButtonWidget>
    <BrushWidget
        WidthSizePolicy=""Fixed""
        SuggestedWidth=""20""
        HeightSizePolicy=""Fixed""
        SuggestedHeight=""20""
        VerticalAlignment=""Center""
        MarginLeft=""6""
        Brush=""Crafting.Checkbox.Empty.Button"">
      <Children>
        <ImageWidget WidthSizePolicy=""StretchToParent""
                     HeightSizePolicy=""StretchToParent""
                     Brush=""Crafting.Checkbox.Full.Button""
                     IsVisible=""@ShowCraftedWeapons""/>
      </Children>
    </BrushWidget>
  </Children>
</ListPanel>";
                buttonXml = buttonXml.Replace("显示锁定武器", ModText.UI_ShowLockedWeapons);
                buttonXml = buttonXml.Replace("显示锻造武器", ModText.UI_ShowCraftedWeapons);
                doc.LoadXml(buttonXml);
                return doc;
            }
        }
    }

    // 「按种类批量」界面开关已于 2026-09-23 移除：
    // 按要求改为 MCM 设置项「按种类批量熔炼」（设置组「批量操作」，默认关闭），
    // 读取点在 `SmeltingVMMixin.GetBatchByType()`。
    #endregion

    #region 重铸/制作界面显示玩家金额
    /// <summary>
    /// 在重铸和装备制作模式显示玩家当前金币，和武器价值显示同位置
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='RightPanel']/Children")]
    internal sealed class PlayerGoldDisplayExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 11;

        [PrefabExtensionXmlDocument]
        public XmlDocument GoldContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                if (!SmithModSettings.Instance.ShowPlayerGoldInRecast)
                {
                    doc.LoadXml(@"<Widget IsHidden=""true"" WidthSizePolicy=""Fixed"" SuggestedWidth=""0"" HeightSizePolicy=""Fixed"" SuggestedHeight=""0""/>");
                    return doc;
                }
                string xml = @"
<Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren"" SuggestedWidth=""560"" VerticalAlignment=""Bottom"" HorizontalAlignment=""Center"" MarginBottom=""70"" DataSource=""{WeaponDesign}"" IsVisible=""@IsPlayerGoldVisible"">
  <Children>
    <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
      <Children>
        <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" Text=""@PlayerGoldText"" Brush=""Crafting.Property.Value.Text"" Brush.FontSize=""20"" VerticalAlignment=""Center""/>
      </Children>
    </ListPanel>
  </Children>
</Widget>";
                doc.LoadXml(xml);
                return doc;
            }
        }
    }
    /// <summary>
    /// 精炼界面“使用第纳尔”开关：挂 RightPanel（精炼父Widget无Id、且Gauntlet XPath不支持子元素谓词），
    /// 用 IsGoldToggleVisible 仅在精炼模式显示；数据源绑定 {Refinement}（开关属性由 RefinementVMMixin 注入）。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='RightPanel']/Children")]
    internal sealed class RefinementGoldToggleExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 12;

        [PrefabExtensionXmlDocument]
        public XmlDocument ToggleContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" VerticalAlignment=""Top"" HorizontalAlignment=""Center"" MarginTop=""12"" DataSource=""{Refinement}"" IsVisible=""@IsGoldToggleVisible"">
  <Children>
    <ButtonWidget WidthSizePolicy=""Fixed"" SuggestedWidth=""200"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Command.Click=""ExecuteToggleGoldRefine"" Brush=""Crafting.Order.CraftingModeButton"" IsSelected=""@UseGoldRefine"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
      <Children>
        <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
          <Children>
            <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" MarginTop=""5"" MarginBottom=""3"" MarginLeft=""12"" Text=""@GoldRefineToggleText"" Brush=""Crafting.Mode.Selection.Text"" Brush.TextVerticalAlignment=""Center""/>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""20"" SuggestedHeight=""20"" VerticalAlignment=""Center"" MarginLeft=""8"" MarginRight=""12"" Brush=""Crafting.Checkbox.Empty.Button"">
              <Children>
                <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Brush=""Crafting.Checkbox.Full.Button"" IsVisible=""@UseGoldRefine""/>
              </Children>
            </BrushWidget>
          </Children>
        </ListPanel>
      </Children>
    </ButtonWidget>
  </Children>
</Widget>";
                doc.LoadXml(xml);
                return doc;
            }
        }
    }
    /// <summary>
    /// 传奇锻造模式开关：挂在 RightPanel（与"使用第纳尔"开关同挂载点，结构照抄它）。
    /// 数据源绑定 {WeaponDesign}（属性由 WeaponDesignVMMixin 注入）。
    /// ⚠️ 总闸（MCM「启用词缀系统」）关着时 `IsLegendaryToggleVisible=false` ⇒ 开关**不显示**，
    /// 避免玩家看到点了没反应的按钮。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='RightPanel']/Children")]
    internal sealed class LegendaryModeToggleExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        // ⚠️ Index 取 14：13 已被"使用第纳尔"开关占用（同挂在 RightPanel/Children），
        // 重号会让两个扩展争同一个插入位（表现为位置错乱/互相覆盖）。
        public override int Index => 14;

        [PrefabExtensionXmlDocument]
        public XmlDocument ToggleContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                // ⚠️ 位置：**主按钮上方、右侧面板下方**（维护者指定）。
                // 原生 `RightPanel` 的 `MainActionListPanel` 是 `VerticalAlignment="Bottom"`（主按钮高 50），
                // 而 `MissingPropertyWarningText` 占着 MarginBottom=65；这里用 Bottom + MarginBottom=118，
                // 正好落在主按钮上方那条空带里，不会压住配方/订单/自由锻造那排模式按钮。
                string xml = @"
<Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" VerticalAlignment=""Bottom"" HorizontalAlignment=""Center"" MarginBottom=""118"" DataSource=""{WeaponDesign}"" IsVisible=""@IsLegendaryToggleVisible"">
  <Children>
    <ButtonWidget WidthSizePolicy=""Fixed"" SuggestedWidth=""200"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Command.Click=""ExecuteToggleLegendaryMode"" Brush=""Crafting.Order.CraftingModeButton"" IsSelected=""@IsLegendaryMode"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
      <Children>
        <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
          <Children>
            <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" MarginTop=""5"" MarginBottom=""3"" MarginLeft=""12"" Text=""@LegendaryToggleText"" Brush=""Crafting.Mode.Selection.Text"" Brush.TextVerticalAlignment=""Center""/>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""20"" SuggestedHeight=""20"" VerticalAlignment=""Center"" MarginLeft=""8"" MarginRight=""12"" Brush=""Crafting.Checkbox.Empty.Button"">
              <Children>
                <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Brush=""Crafting.Checkbox.Full.Button"" IsVisible=""@IsLegendaryMode""/>
              </Children>
            </BrushWidget>
          </Children>
        </ListPanel>
      </Children>
    </ButtonWidget>
  </Children>
</Widget>";
                doc.LoadXml(xml);
                return doc;
            }
        }
    }
    /// <summary>
    /// 主按钮悬浮：品质概率面板。数据源为 WeaponDesignVM 上 mixin 的 CraftButtonHint，
    /// 其内部按模式分流真锻造（原生概率）与装备制作材料模式（装备概率）。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::ButtonWidget[@Id='MainActionButtonWidget']/Children")]
    internal sealed class CraftButtonHintWidgetPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;

        [PrefabExtensionXmlDocument(false)]
        public XmlDocument HintContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<HintWidget DataSource=""{WeaponDesign\CraftButtonHint}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Command.HoverBegin=""ExecuteBeginHint"" Command.HoverEnd=""ExecuteEndHint""/>";
                doc.LoadXml(xml);
                return doc;
            }
        }
    }
    #endregion
}
