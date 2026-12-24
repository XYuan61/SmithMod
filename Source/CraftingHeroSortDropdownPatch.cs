using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using TaleWorlds.Library;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 在铁匠铺角色选择弹窗的标题左边插入排序下拉框
    /// 完全复刻 ProwessMod 特质下拉框的 AnimatedDropdownWidget 实现
    /// 注入点：弹窗容器（标题 TextWidget 的父元素的父元素），用固定定位放置在标题左侧
    /// </summary>
    [PrefabExtension("CraftingHeroPopup",
        "descendant::TextWidget[@Text='@SelectHeroText']/../../..")]
    internal sealed class CraftingHeroSortDropdownPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        // 弹窗容器的 Children：内容容器(0)、关闭按钮(1)，插入到末尾确保在最上层
        public override int Index => 2;

        [PrefabExtensionXmlDocument]
        public XmlDocument SortDropdownContent
        {
            get
            {
                DebugLog.Info("[SmithMod][角色排序] PrefabExtension 被调用，注入 AnimatedDropdownWidget 到弹窗容器");
                XmlDocument doc = new XmlDocument();
                // 完全复刻 ProwessMod TraitXpDropdownExtension 的 XML 结构
                // 位置：弹窗容器内，固定定位在标题左侧
                // 标题位置估算：内容容器 MarginTop=35 + 标题 MarginTop=10 = 45，水平居中
                string xml = @"
<AnimatedDropdownWidget
    DataSource=""{HeroSortDropdown}""
    Id=""HeroSortDropdownWidget""
    WidthSizePolicy=""Fixed""
    HeightSizePolicy=""CoverChildren""
    SuggestedWidth=""200""
    HorizontalAlignment=""Center""
    VerticalAlignment=""Top""
    PositionXOffset=""-300""
    PositionYOffset=""45""
    DropdownContainerWidget=""DropdownClipWidget\DropdownContainerWidget""
    ListPanel=""DropdownClipWidget\DropdownContainerWidget\ScrollablePanel\ClipRect\PrimaryUsageSelectorList""
    Button=""DropdownButtonContainer\DropdownButton""
    CurrentSelectedIndex=""@SelectedIndex""
    TextWidget=""DropdownButtonContainer\DropdownButton\SelectedTextWidget""
    DropdownClipWidget=""DropdownClipWidget""
    ScrollbarWidget=""DropdownClipWidget\DropdownContainerWidget\VerticalScrollbar"">
  <Children>

    <!--触发按钮（完全复刻 ProwessMod）-->
    <Widget Id=""DropdownButtonContainer"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""30"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"">
      <Children>
        <ButtonWidget Id=""DropdownButton"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" DoNotPassEventsToChildren=""true"" Brush=""Quest.Sorting.Dropdown.Center.Small"">
          <Children>
            <ScrollingRichTextWidget Id=""SelectedTextWidget"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginLeft=""7"" MarginRight=""7"" PositionYOffset=""1"" Brush=""SPOptions.Dropdown.Center.Text"" IsAutoScrolling=""false"" ScrollOnHoverWidget=""..\..\DropdownButton""/>
          </Children>
        </ButtonWidget>
      </Children>
    </Widget>

    <!--下拉面板（完全复刻 ProwessMod）-->
    <Widget Id=""DropdownClipWidget"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" ClipContents=""true"" WidgetToCopyHeightFrom=""DropdownContainerWidget\ScrollablePanel"">
      <Children>
        <BrushWidget Id=""DropdownContainerWidget"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" VerticalAlignment=""Bottom"" SuggestedWidth=""200"" SuggestedHeight=""120"" HorizontalAlignment=""Center"" Brush=""SPOptions.Dropdown.Extension"">
          <Children>

            <ScrollablePanel Id=""ScrollablePanel"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" AutoHideScrollBars=""true"" ClipRect=""ClipRect"" MarginBottom=""20"" VerticalAlignment=""Bottom"" InnerPanel=""ClipRect\PrimaryUsageSelectorList"" MaxHeight=""100"" VerticalScrollbar=""..\VerticalScrollbar"">
              <Children>
                <Widget Id=""ClipRect"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" ClipContents=""true"" MaxHeight=""100"">
                  <Children>
                    <ListPanel Id=""PrimaryUsageSelectorList"" DataSource=""{ItemList}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
                      <ItemTemplate>
                        <ButtonWidget Id=""DropdownItemButton"" DoNotUseCustomScale=""true"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""29"" MarginLeft=""10"" MarginRight=""10"" HorizontalAlignment=""Center"" VerticalAlignment=""Bottom"" ButtonType=""Radio"" UpdateChildrenStates=""true"" IsEnabled=""@CanBeSelected"" Brush=""Standard.DropdownItem.SoundBrush"">
                          <Children>
                            <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""5"" MarginRight=""5"" Brush=""Standard.DropdownItem"" />
                            <ScrollingRichTextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" MarginLeft=""7"" MarginRight=""7"" VerticalAlignment=""Center"" Brush=""SPOptions.Dropdown.Item.Text"" Text=""@StringItem"" IsAutoScrolling=""false"" ScrollOnHoverWidget=""..\..\DropdownItemButton"" />
                          </Children>
                        </ButtonWidget>
                      </ItemTemplate>
                    </ListPanel>
                  </Children>
                </Widget>
              </Children>
            </ScrollablePanel>

            <ScrollbarWidget Id=""VerticalScrollbar"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""8"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginTop=""15"" MarginBottom=""15"" AlignmentAxis=""Vertical"" Handle=""VerticalScrollbarHandle"" IsVisible=""false"" MaxValue=""100"" MinValue=""0"">
              <Children>
                <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""4"" HorizontalAlignment=""Center"" Sprite=""BlankWhiteSquare_9"" AlphaFactor=""0.2"" Color=""#5A4033FF"" />
                <ImageWidget Id=""VerticalScrollbarHandle"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""8"" SuggestedHeight=""10"" HorizontalAlignment=""Center"" Brush=""FaceGen.Scrollbar.Handle"" />
              </Children>
            </ScrollbarWidget>

          </Children>
        </BrushWidget>
      </Children>
    </Widget>

  </Children>
</AnimatedDropdownWidget>";
                doc.LoadXml(xml);
                return doc;
            }
        }
    }
}
