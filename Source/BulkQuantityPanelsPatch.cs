using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace SmithMod
{
    // ========================================================================
    // 恢复文件：批量加工“数量选择面板”（锻造/精炼/熔炼）三个 Prefab 扩展类，
    // 此前合并零散 Prefab 扩展时被漏掉——VM 的显隐/数量/确认/取消成员都在，
    // 唯独缺这三段把面板 XML 注入 CraftingScreenWidget 的扩展，导致：
    // 最大数量>1 时 IsBulkXxxPanelVisible 被置 true 却没有任何面板可显示，
    // OnRefresh 每帧检测到 visible=true 持续重算（金币精炼不耗材料/体力、
    // 最大数可达数千，必然走面板分支），表现为“没有面板且明显卡顿”；
    // 快捷键路径不依赖面板故正常。现按稳定版补回。
    // ========================================================================

    /// <summary>批量精炼数量面板：DataSource 绑定 {Refinement}（RefinementVMMixin）</summary>
    [PrefabExtension("Crafting", "descendant::CraftingScreenWidget/Children")]
    internal sealed class RefineQuantityPanelExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 11;

        [PrefabExtensionXmlDocument(false)]
        public XmlDocument PanelContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = BulkPanelXmlBuilder.BuildPanel(
                    containerId: "RefineQuantityPopupContainer",
                    dataSource: "{Refinement}",
                    mainId: "RefineQuantityMainPanel",
                    visible: "@IsBulkRefinePanelVisible",
                    textBinding: "@BulkRefineQuantityText",
                    maxBinding: "@MaxBulkRefineQuantity",
                    valueBinding: "@BulkRefineQuantity",
                    cancelCmd: "ExecuteCancelBulkRefine",
                    confirmCmd: "ExecuteConfirmBulkRefine",
                    title: "T_BATCH",
                    hint: "T_HINT",
                    start: "T_START");
                xml = xml.Replace("T_BATCH", ModText.UI_BatchRefine);
                xml = xml.Replace("T_HINT", ModText.UI_RefineHint);
                xml = xml.Replace("T_START", ModText.UI_StartRefining);
                doc.LoadXml(xml);
                return doc;
            }
        }
    }

    /// <summary>批量熔炼数量面板：DataSource 绑定 {Smelting}（SmeltingVMMixin）</summary>
    [PrefabExtension("Crafting", "descendant::CraftingScreenWidget/Children")]
    internal sealed class SmeltQuantityPanelExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 11;

        [PrefabExtensionXmlDocument(false)]
        public XmlDocument PanelContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = BulkPanelXmlBuilder.BuildPanel(
                    containerId: "SmeltQuantityPopupContainer",
                    dataSource: "{Smelting}",
                    mainId: "SmeltQuantityMainPanel",
                    visible: "@IsBulkSmeltPanelVisible",
                    textBinding: "@BulkSmeltQuantityText",
                    maxBinding: "@MaxBulkSmeltQuantity",
                    valueBinding: "@BulkSmeltQuantity",
                    cancelCmd: "ExecuteCancelBulkSmelt",
                    confirmCmd: "ExecuteConfirmBulkSmelt",
                    title: "T_BATCH",
                    hint: "T_HINT",
                    start: "T_START");
                xml = xml.Replace("T_BATCH", ModText.UI_BatchSmelt);
                xml = xml.Replace("T_HINT", ModText.UI_SmeltHint);
                xml = xml.Replace("T_START", ModText.UI_StartSmelting);
                doc.LoadXml(xml);
                return doc;
            }
        }
    }

    /// <summary>批量锻造数量面板：DataSource 绑定 {WeaponDesign}（CraftingBulkForgeMixin）</summary>
    [PrefabExtension("Crafting", "descendant::CraftingScreenWidget/Children")]
    internal sealed class ForgeQuantityPanelExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 12;

        [PrefabExtensionXmlDocument(false)]
        public XmlDocument PanelContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = BulkPanelXmlBuilder.BuildPanel(
                    containerId: "ForgeQuantityPopupContainer",
                    dataSource: "{WeaponDesign}",
                    mainId: "ForgeQuantityMainPanel",
                    visible: "@IsBulkForgePanelVisible",
                    textBinding: "@BulkForgeQuantityText",
                    maxBinding: "@MaxBulkForgeQuantity",
                    valueBinding: "@BulkForgeQuantity",
                    cancelCmd: "ExecuteCancelBulkForge",
                    confirmCmd: "ExecuteConfirmBulkForge",
                    title: "T_BATCH",
                    hint: "T_HINT",
                    start: "T_START");
                xml = xml.Replace("T_BATCH", ModText.UI_BatchForge);
                xml = xml.Replace("T_HINT", ModText.UI_ForgeHint);
                xml = xml.Replace("T_START", ModText.UI_StartForging);
                doc.LoadXml(xml);
                return doc;
            }
        }

    }

    internal static class BulkPanelXmlBuilder
    {
        /// <summary>三个面板共用同一套布局，仅绑定与文案不同（与稳定版样式一致）。</summary>
        internal static string BuildPanel(
        string containerId, string dataSource, string mainId, string visible,
        string textBinding, string maxBinding, string valueBinding,
        string cancelCmd, string confirmCmd, string title, string hint, string start)
    {
        return $@"
<Widget
    Id=""{containerId}""
    DataSource=""{dataSource}""
    WidthSizePolicy=""StretchToParent""
    HeightSizePolicy=""StretchToParent""
    IsVisible=""{visible}"">
  <Children>
    <!-- 全屏遮罩 点击取消 -->
    <Widget
        WidthSizePolicy=""StretchToParent""
        HeightSizePolicy=""StretchToParent""
        Sprite=""BlankWhiteSquare_9""
        Color=""#000000FF""
        AlphaFactor=""0.6""
        Command.Click=""{cancelCmd}""
        DoNotPassEventsToChildren=""true"" />

    <!-- 弹窗主体 -->
    <Widget
        Id=""{mainId}""
        WidthSizePolicy=""Fixed""
        HeightSizePolicy=""Fixed""
        SuggestedWidth=""420""
        SuggestedHeight=""260""
        VerticalAlignment=""Center""
        HorizontalAlignment=""Center"">
      <Children>
        <ImageWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""StretchToParent""
            Sprite=""StdAssets\Popup\canvas"" />
        <ImageWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""StretchToParent""
            Sprite=""StdAssets\Popup\canvas_gradient"" />

        <TextWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""Fixed""
            SuggestedHeight=""55""
            MarginTop=""5""
            HorizontalAlignment=""Center""
            Text=""{title}""
            Brush=""Crafting.History.Title"" />

        <ImageWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""Fixed""
            SuggestedHeight=""26""
            MarginTop=""55""
            MarginLeft=""-10""
            MarginRight=""-10""
            Sprite=""StdAssets\Popup\divider"" />

        <!-- 滑块区域 -->
        <Widget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""Fixed""
            SuggestedHeight=""90""
            MarginLeft=""30""
            MarginRight=""30""
            MarginTop=""90"">
          <Children>
            <TextWidget
                WidthSizePolicy=""StretchToParent""
                HeightSizePolicy=""Fixed""
                SuggestedHeight=""30""
                HorizontalAlignment=""Center""
                Text=""{textBinding}""
                Brush=""Crafting.History.Title""
                Brush.TextHorizontalAlignment=""Center"" />

            <SliderWidget
                WidthSizePolicy=""StretchToParent""
                HeightSizePolicy=""Fixed""
                SuggestedHeight=""42""
                MarginTop=""40""
                VerticalAlignment=""Center""
                Filler=""Filler""
                Handle=""SliderHandle""
                MinValueFloat=""1""
                MaxValueFloat=""{maxBinding}""
                ValueFloat=""{valueBinding}""
                IsDiscrete=""true""
                DiscreteIncrementInterval=""1""
                DoNotUpdateHandleSize=""true"">
              <Children>
                <Widget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""Fixed""
                    SuggestedHeight=""38""
                    HorizontalAlignment=""Center""
                    VerticalAlignment=""Center""
                    Sprite=""SPGeneral\SPOptions\standart_slider_canvas""
                    IsEnabled=""false"" />
                <Widget Id=""Filler""
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""Fixed""
                    SuggestedHeight=""35""
                    VerticalAlignment=""Center""
                    Sprite=""SPGeneral\SPOptions\standart_slider_fill""
                    ClipContents=""true"">
                  <Children>
                    <Widget
                        WidthSizePolicy=""StretchToParent""
                        HeightSizePolicy=""StretchToParent""
                        HorizontalAlignment=""Left""
                        VerticalAlignment=""Center""
                        Sprite=""SPGeneral\SPOptions\standart_slider_fill"" />
                  </Children>
                </Widget>
                <Widget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""Fixed""
                    SuggestedHeight=""65""
                    HorizontalAlignment=""Center""
                    VerticalAlignment=""Center""
                    Sprite=""SPGeneral\SPOptions\standart_slider_frame""
                    IsEnabled=""false"" />
                <ImageWidget Id=""SliderHandle""
                    WidthSizePolicy=""Fixed""
                    HeightSizePolicy=""Fixed""
                    SuggestedWidth=""14""
                    SuggestedHeight=""38""
                    HorizontalAlignment=""Left""
                    VerticalAlignment=""Center""
                    Brush=""SPOptions.Slider.Handle""
                    DoNotAcceptEvents=""true"" />
              </Children>
            </SliderWidget>
          </Children>
        </Widget>

        <!-- 提示文本 -->
        <TextWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""Fixed""
            SuggestedHeight=""20""
            MarginTop=""175""
            HorizontalAlignment=""Center""
            Text=""{hint}""
            Brush=""Crafting.History.Tuple.Name""
            Brush.TextHorizontalAlignment=""Center""
            Brush.FontSize=""14""
            AlphaFactor=""0.7""/>

        <!-- 底部按钮 -->
        <ListPanel
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""CoverChildren""
            StackLayout.LayoutMethod=""HorizontalSpaced""
            VerticalAlignment=""Bottom""
            MarginBottom=""18""
            MarginLeft=""30""
            MarginRight=""30"">
          <Children>
            <ButtonWidget
                DoNotPassEventsToChildren=""true""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""Fixed""
                SuggestedWidth=""120""
                SuggestedHeight=""40""
                Brush=""ButtonBrush2""
                Command.Click=""{cancelCmd}"">
              <Children>
                <TextWidget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    Text=""{ModText.Common_Cancel}""
                    Brush=""Crafting.History.Control.Button.Text"" />
              </Children>
            </ButtonWidget>

            <ButtonWidget
                DoNotPassEventsToChildren=""true""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""Fixed""
                SuggestedWidth=""120""
                SuggestedHeight=""40""
                Brush=""ButtonBrush1""
                Command.Click=""{confirmCmd}"">
              <Children>
                <TextWidget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    Text=""{start}""
                    Brush=""Crafting.History.Control.Button.Text"" />
              </Children>
            </ButtonWidget>
          </Children>
        </ListPanel>

        <ImageWidget
            DoNotAcceptEvents=""true""
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""StretchToParent""
            MarginLeft=""-20""
            MarginTop=""-20""
            MarginRight=""-20""
            MarginBottom=""-20""
            Sprite=""frame_9"" />
      </Children>
    </Widget>
  </Children>
</Widget>";
        }
    }
}
