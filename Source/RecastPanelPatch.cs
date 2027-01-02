using System.Collections.Generic;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using TaleWorlds.Core;
using TaleWorlds.GauntletUI.PrefabSystem;
using TaleWorlds.Library;

namespace SmithMod
{
    #region 重铸功能UI
    /// <summary>
    /// 完整替换顶部模式栏，保留三个原生按钮，新增重铸按钮，四个按钮统一布局等距
    /// </summary>
    [PrefabExtension("Crafting", "descendant::ListPanel[@Id='CategoryParent']")]
    internal sealed class RecastModeButtonPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Replace;

        [PrefabExtensionXmlDocument]
        public XmlDocument FullCategoryBar
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                // 完整复制原生三个按钮，修正笔误，父容器宽度改为1160刚好放下四个按钮
                string xml = @"
<ListPanel Id=""CategoryParent"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""1160"" SuggestedHeight=""140"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" MarginRight=""620"" MarginTop=""0"" StackLayout.LayoutMethod=""HorizontalCentered"">
  <Children>
    <!-- 装备制作按钮 -->
    <ButtonWidget Id=""EquipmentCraftCategoryButton"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""232"" SuggestedHeight=""136"" Brush=""Crafting.CraftingTab.Button"" Command.Click=""ExecuteSwitchToEquipmentCraft"" IsSelected=""@IsInEquipmentCraftMode"" UpdateChildrenStates=""true"">
      <Children>
        <ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" StackLayout.LayoutMethod=""VerticalTopToBottom"" VerticalAlignment=""Center"" MarginTop=""7"" UpdateChildrenStates=""true"" IsHidden=""@IsInEquipmentCraftMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""33"" SuggestedHeight=""29"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Craft.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""60"" Brush=""Crafting.Tabs.Text"" Text=""装备制作""/>
          </Children>
        </ListPanel>
        <ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginTop=""7"" StackLayout.LayoutMethod=""VerticalTopToBottom"" UpdateChildrenStates=""true"" IsVisible=""@IsInEquipmentCraftMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""45"" SuggestedHeight=""40"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Craft.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""45"" Brush=""Crafting.Tabs.Text.Large"" Text=""装备制作""/>
          </Children>
        </ListPanel>
      </Children>
    </ButtonWidget>

    <!-- 原生熔炼按钮 -->
    <ButtonWidget Id=""SmeltingCategoryButton"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""232"" SuggestedHeight=""136"" Brush=""Crafting.SmeltingTab.Button"" Command.Click=""ExecuteSwitchToSmelting"" IsSelected=""@IsInSmeltingMode"" UpdateChildrenStates=""true"">
      <Children>
        <ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" StackLayout.LayoutMethod=""VerticalTopToBottom"" VerticalAlignment=""Center"" MarginTop=""7"" UpdateChildrenStates=""true"" IsHidden=""@IsInSmeltingMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""33"" SuggestedHeight=""29"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Smelt.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""60"" Brush=""Crafting.Tabs.Text"" Text=""@SmeltingText""/>
          </Children>
        </ListPanel>
        <ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" StackLayout.LayoutMethod=""VerticalTopToBottom"" VerticalAlignment=""Center"" MarginTop=""7"" UpdateChildrenStates=""true"" IsVisible=""@IsInSmeltingMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""45"" SuggestedHeight=""40"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Smelt.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""45"" Brush=""Crafting.Tabs.Text.Large"" Text=""@SmeltingText""/>
          </Children>
        </ListPanel>
        <Widget DoNotAcceptEvents=""true"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""60"" SuggestedHeight=""60"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" IsVisible=""@CanSwitchTabs"">
          <Children>
            <InputKeyVisualWidget DataSource=""{PreviousTabInputKey}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" KeyID=""@KeyID"" IsVisible=""@IsVisible""/>
          </Children>
        </Widget>
      </Children>
    </ButtonWidget>

    <!-- 原生锻造按钮 -->
    <ButtonWidget Id=""CraftingCategoryButton"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""232"" SuggestedHeight=""136"" Brush=""Crafting.CraftingTab.Button"" Command.Click=""ExecuteSwitchToCrafting"" IsSelected=""@IsInCraftingMode"" UpdateChildrenStates=""true"">
      <Children>
        <ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginTop=""7"" StackLayout.LayoutMethod=""VerticalTopToBottom"" UpdateChildrenStates=""true"" IsHidden=""@IsInCraftingMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""33"" SuggestedHeight=""29"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Craft.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""60"" Brush=""Crafting.Tabs.Text"" Text=""@CraftingText"" />
          </Children>
        </ListPanel>
        <ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginTop=""7"" StackLayout.LayoutMethod=""VerticalTopToBottom"" UpdateChildrenStates=""true"" IsVisible=""@IsInCraftingMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""45"" SuggestedHeight=""40"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Craft.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""45"" Brush=""Crafting.Tabs.Text.Large"" Text=""@CraftingText"" />
          </Children>
        </ListPanel>
      </Children>
    </ButtonWidget>

    <!-- 原生精炼按钮 -->
    <ButtonWidget Id=""RefinementCategoryButton"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""232"" SuggestedHeight=""136"" Brush=""Crafting.RefinementTab.Button"" Command.Click=""ExecuteSwitchToRefinement"" IsSelected=""@IsInRefinementMode"" UpdateChildrenStates=""true"" ClipContents=""false"">
      <Children>
        <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" StackLayout.LayoutMethod=""VerticalTopToBottom"" MarginTop=""7"" UpdateChildrenStates=""true"" IsHidden=""@IsInRefinementMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""33"" SuggestedHeight=""29"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Refine.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""60"" Brush=""Crafting.Tabs.Text"" Text=""@RefinementText""/>
          </Children>
        </ListPanel>
        <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" StackLayout.LayoutMethod=""VerticalTopToBottom"" MarginTop=""7"" UpdateChildrenStates=""true"" IsVisible=""@IsInRefinementMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""45"" SuggestedHeight=""40"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Refine.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""45"" Brush=""Crafting.Tabs.Text.Large"" Text=""@RefinementText""/>
          </Children>
        </ListPanel>
        <Widget DoNotAcceptEvents=""true"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""60"" SuggestedHeight=""60"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" IsVisible=""@CanSwitchTabs"">
          <Children>
            <InputKeyVisualWidget DataSource=""{NextTabInputKey}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" KeyID=""@KeyID"" IsVisible=""@IsVisible""/>
          </Children>
        </Widget>
      </Children>
    </ButtonWidget>

    <!-- 新增重铸按钮 -->
    <ButtonWidget Id=""RecastCategoryButton"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""232"" SuggestedHeight=""136"" Brush=""Crafting.CraftingTab.Button"" Command.Click=""ExecuteSwitchToRecast"" IsSelected=""@IsInRecastMode"" UpdateChildrenStates=""true"">
      <Children>
        <ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" StackLayout.LayoutMethod=""VerticalTopToBottom"" VerticalAlignment=""Center"" MarginTop=""7"" UpdateChildrenStates=""true"" IsHidden=""@IsInRecastMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""33"" SuggestedHeight=""29"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Craft.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""60"" Brush=""Crafting.Tabs.Text"" Text=""重铸""/>
          </Children>
        </ListPanel>
        <ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginTop=""7"" StackLayout.LayoutMethod=""VerticalTopToBottom"" UpdateChildrenStates=""true"" IsVisible=""@IsInRecastMode"">
          <Children>
            <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""45"" SuggestedHeight=""40"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Brush=""Crafting.Craft.Icon"" />
            <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""60"" MarginRight=""60"" MarginBottom=""45"" Brush=""Crafting.Tabs.Text.Large"" Text=""重铸""/>
          </Children>
        </ListPanel>
      </Children>
    </ButtonWidget>
  </Children>
</ListPanel>";
                // 顶栏文本走 ModText（英文模式下也显示英文）

                doc.LoadXml(ModText.LocalizeXml(xml));
                ApplyModuleSwitches(doc);
                return doc;
            }
        }

        /// <summary>
        /// 按 MCM「模块开关」裁掉关闭模块的顶部标签，并让按钮宽度随可见数量自适应（容器宽度/边距不动）。
        /// ⚠️ 只做「删节点 + 重设宽度」，不重写整段 XML ⇒ 两项都开时输出与改造前完全一致。
        /// ⚠️ 宽度 = 1160 / 可见数：5 个 = 232（与现状相同）、4 个 = 290、3 个 = 386（≈原生 380）；
        ///    容器仍是 1160 / MarginRight 620，标签栏中心位置恒定，关模块不会让整排左右跳。
        /// </summary>
        private static void ApplyModuleSwitches(XmlDocument doc)
        {
            try
            {
                XmlElement bar = doc.SelectSingleNode("//*[@Id='CategoryParent']") as XmlElement;
                if (bar == null) return;

                XmlElement children = bar.SelectSingleNode("Children") as XmlElement;
                if (children == null) return;

                if (!SmithModuleSwitches.RecastEnabled) RemoveButtonById(children, "RecastCategoryButton");
                if (!SmithModuleSwitches.EquipmentCraftEnabled) RemoveButtonById(children, "EquipmentCraftCategoryButton");

                int count = 0;
                foreach (XmlNode node in children.ChildNodes)
                {
                    XmlElement button = node as XmlElement;
                    if (button == null || button.Name != "ButtonWidget") continue;
                    count++;
                }
                if (count <= 0) return;

                int width = 1160 / count;
                foreach (XmlNode node in children.ChildNodes)
                {
                    XmlElement button = node as XmlElement;
                    if (button == null || button.Name != "ButtonWidget") continue;
                    button.SetAttribute("SuggestedWidth", width.ToString());
                }
            }
            catch (System.Exception ex)
            {
                // 绝不能把异常抛给 UIExtenderEx（会炸进铁匠铺）：退回完整 5 标签形态，并留永久可见日志
                DebugLog.Error("[SmithMod][模块] 顶部标签栏按开关裁剪失败，回退为完整 5 标签: " + ex.Message);
            }
        }

        private static void RemoveButtonById(XmlElement children, string id)
        {
            XmlNode node = children.SelectSingleNode("*[@Id='" + id + "']");
            if (node != null) children.RemoveChild(node);
        }
    }

    /// <summary>
    /// 右侧面板添加重铸模式容器，与锻造/熔炼/精炼面板同级
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='RightPanel']/Children")]
    internal sealed class RecastPanelPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        // 插入到RightPanel子节点末尾
        public override int Index => 10;

        [PrefabExtensionXmlDocument]
        public XmlDocument RecastPanel
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" IsVisible=""@IsInRecastMode"">
  <Children>
    <Widget Id=""RecastCategoryParent"" DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"">
      <Children>
        <!-- 顶部控制横条：一键全部升满，物理位置对齐原生锻造武器种类选择按钮(CurrentCraftingDetails/FreeModeClassSelectionButton) -->
        <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" MarginLeft=""20"" StackLayout.LayoutMethod=""VerticalBottomToTop"">
          <Children>
            <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""32"" MarginTop=""30"" MarginLeft=""42"" MarginRight=""26"" MarginBottom=""4"">
              <Children>
                <ButtonWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" MinWidth=""250"" SuggestedHeight=""41"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"" MarginTop=""5"" Command.Click=""ExecuteOpenMaxAllConfirm"" IsEnabled=""@CanMaxAll"" Brush=""Crafting.Weapon.Type.Selection.Button"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
                  <Children>
                    <ListPanel WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                      <Children>
                        <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"" MarginLeft=""10"" Text=""一键全部升满"" Brush=""Crafting.WeaponType.Text"" Brush.FontSize=""24"" Brush.TextVerticalAlignment=""Center"" />
                      </Children>
                    </ListPanel>
                  </Children>
                </ButtonWidget>
              </Children>
            </Widget>
          </Children>
        </ListPanel>
        <Widget Id=""InnerPanel"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""585"" SuggestedHeight=""800"" PositionYOffset=""165"" PositionXOffset=""14"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"">
          <Children>
            <!-- 装备列表标题 -->
            <ButtonWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" SuggestedHeight=""40"" HorizontalAlignment=""Right"" VerticalAlignment=""Top"" MarginTop=""8"" MarginRight=""14"" Brush=""StdButton"">
              <Children>
                <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Brush=""Button.Text"" Text=""装备列表"" Brush.TextHorizontalAlignment=""Center"" />
              </Children>
            </ButtonWidget>

            <!-- 重铸目标与装备集：仅重铸切换用，不挂兵种/锻造其它面板；沿用现有下拉框与选择按钮画刷 -->
            <ListPanel Id=""RecastTargetBar"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""38"" VerticalAlignment=""Top"" MarginTop=""50"" MarginLeft=""12"" MarginRight=""14"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
              <Children>
                <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" VerticalAlignment=""Center"" MarginLeft=""2"" MarginRight=""6"" Text=""目标"" Brush=""Crafting.WeaponType.Text"" Brush.FontSize=""20"" Brush.TextHorizontalAlignment=""Left"" Brush.TextVerticalAlignment=""Center"" />
                <AnimatedDropdownWidget DataSource=""{RecastTargetOptions}"" Id=""RecastTargetDropdownParent"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren"" SuggestedWidth=""176"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" DropdownContainerWidget=""RecastTargetDropdownClipWidget\RecastTargetDropdownContainerWidget"" ListPanel=""RecastTargetDropdownClipWidget\RecastTargetDropdownContainerWidget\RecastTargetScrollablePanel\RecastTargetClipRect\RecastTargetSelectorList"" Button=""RecastTargetDropdownButtonContainer\RecastTargetDropdownButton"" CurrentSelectedIndex=""@SelectedIndex"" TextWidget=""RecastTargetDropdownButtonContainer\RecastTargetDropdownButton\RecastTargetSelectedTextWidget"" DropdownClipWidget=""RecastTargetDropdownClipWidget"" ScrollbarWidget=""RecastTargetDropdownClipWidget\RecastTargetDropdownContainerWidget\RecastTargetVerticalScrollbar"">
                  <Children>
                    <Widget Id=""RecastTargetDropdownButtonContainer"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""30"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"">
                      <Children>
                        <ButtonWidget Id=""RecastTargetDropdownButton"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" DoNotPassEventsToChildren=""true"" Brush=""Quest.Sorting.Dropdown.Center.Small"">
                          <Children>
                            <ScrollingRichTextWidget Id=""RecastTargetSelectedTextWidget"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginLeft=""7"" MarginRight=""7"" PositionYOffset=""1"" Brush=""SPOptions.Dropdown.Center.Text"" IsAutoScrolling=""false"" ScrollOnHoverWidget=""..\..\RecastTargetDropdownButton"" />
                          </Children>
                        </ButtonWidget>
                      </Children>
                    </Widget>
                    <Widget Id=""RecastTargetDropdownClipWidget"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" ClipContents=""true"" WidgetToCopyHeightFrom=""RecastTargetDropdownContainerWidget\RecastTargetScrollablePanel"">
                      <Children>
                        <BrushWidget Id=""RecastTargetDropdownContainerWidget"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" VerticalAlignment=""Bottom"" SuggestedWidth=""176"" SuggestedHeight=""300"" HorizontalAlignment=""Center"" Brush=""SPOptions.Dropdown.Extension"">
                          <Children>
                            <ScrollablePanel Id=""RecastTargetScrollablePanel"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" AutoHideScrollBars=""true"" ClipRect=""RecastTargetClipRect"" MarginBottom=""20"" VerticalAlignment=""Bottom"" InnerPanel=""RecastTargetClipRect\RecastTargetSelectorList"" MaxHeight=""275"" VerticalScrollbar=""..\RecastTargetVerticalScrollbar"">
                              <Children>
                                <Widget Id=""RecastTargetClipRect"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" ClipContents=""true"" MaxHeight=""275"">
                                  <Children>
                                    <ListPanel Id=""RecastTargetSelectorList"" DataSource=""{ItemList}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
                                      <ItemTemplate>
                                        <ButtonWidget Id=""RecastTargetDropdownItemButton"" DoNotUseCustomScale=""true"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""29"" MarginLeft=""10"" MarginRight=""10"" HorizontalAlignment=""Center"" VerticalAlignment=""Bottom"" ButtonType=""Radio"" UpdateChildrenStates=""true"" IsEnabled=""@CanBeSelected"" Brush=""Standard.DropdownItem.SoundBrush"">
                                          <Children>
                                            <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""5"" MarginRight=""5"" Brush=""Standard.DropdownItem"" />
                                            <ScrollingRichTextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" MarginLeft=""7"" MarginRight=""7"" VerticalAlignment=""Center"" Brush=""SPOptions.Dropdown.Item.Text"" Text=""@StringItem"" IsAutoScrolling=""false"" ScrollOnHoverWidget=""..\..\RecastTargetDropdownItemButton"" />
                                          </Children>
                                        </ButtonWidget>
                                      </ItemTemplate>
                                    </ListPanel>
                                  </Children>
                                </Widget>
                              </Children>
                            </ScrollablePanel>
                            <ScrollbarWidget Id=""RecastTargetVerticalScrollbar"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""8"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginTop=""15"" MarginBottom=""15"" AlignmentAxis=""Vertical"" Handle=""RecastTargetVerticalScrollbarHandle"" IsVisible=""false"" MaxValue=""100"" MinValue=""0"">
                              <Children>
                                <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""4"" HorizontalAlignment=""Center"" Sprite=""BlankWhiteSquare_9"" AlphaFactor=""0.2"" Color=""#5A4033FF"" />
                                <ImageWidget Id=""RecastTargetVerticalScrollbarHandle"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""8"" SuggestedHeight=""10"" HorizontalAlignment=""Center"" Brush=""FaceGen.Scrollbar.Handle"" />
                              </Children>
                            </ScrollbarWidget>
                          </Children>
                        </BrushWidget>
                      </Children>
                    </Widget>
                  </Children>
                </AnimatedDropdownWidget>
                <ButtonWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""58"" SuggestedHeight=""32"" MarginLeft=""12"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" Command.Click=""ExecuteSelectCivilianEquipmentSet"" IsSelected=""@IsCivilianEquipmentSetSelected"" Brush=""Crafting.Weapon.Type.Selection.Button"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
                  <Children>
                    <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Text=""平民"" Brush=""Crafting.WeaponType.Text"" Brush.FontSize=""18"" Brush.TextHorizontalAlignment=""Center"" Brush.TextVerticalAlignment=""Center"" />
                  </Children>
                </ButtonWidget>
                <ButtonWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""58"" SuggestedHeight=""32"" MarginLeft=""6"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" Command.Click=""ExecuteSelectBattleEquipmentSet"" IsSelected=""@IsBattleEquipmentSetSelected"" Brush=""Crafting.Weapon.Type.Selection.Button"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
                  <Children>
                    <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Text=""战斗"" Brush=""Crafting.WeaponType.Text"" Brush.FontSize=""18"" Brush.TextHorizontalAlignment=""Center"" Brush.TextVerticalAlignment=""Center"" />
                  </Children>
                </ButtonWidget>
                <ButtonWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""58"" SuggestedHeight=""32"" MarginLeft=""6"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" Command.Click=""ExecuteSelectStealthEquipmentSet"" IsEnabled=""@IsStealthEquipmentSetAvailable"" IsSelected=""@IsStealthEquipmentSetSelected"" Brush=""Crafting.Weapon.Type.Selection.Button"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
                  <Children>
                    <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Text=""潜行"" Brush=""Crafting.WeaponType.Text"" Brush.FontSize=""18"" Brush.TextHorizontalAlignment=""Center"" Brush.TextVerticalAlignment=""Center"" />
                  </Children>
                </ButtonWidget>
              </Children>
            </ListPanel>

            <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginTop=""94"" MarginBottom=""15"" MarginRight=""14"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
              <Children>
                <ScrollablePanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Left"" VerticalAlignment=""Top"" MarginLeft=""5"" MarginTop=""5"" AutoHideScrollBars=""true"" ClipRect=""ClipRect"" InnerPanel=""ClipRect\RecastItemList"" VerticalScrollbar=""..\..\VerticalScrollbar"">
                  <Children>
                    <NavigationScopeTargeter ScopeID=""RecastListScope"" ScopeParent=""..\ClipRect"" ScopeMovements=""Vertical"" />
                    <Widget Id=""ClipRect"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" ClipContents=""true"">
                      <Children>
                        <!-- 装备列表 -->
                        <NavigatableListPanel Id=""RecastItemList"" DataSource=""{EquipmentList}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
                          <ItemTemplate>
                            <ButtonWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""80"" Brush=""Smelting.Tuple"" Command.Click=""ExecuteSelect"" IsSelected=""@IsSelected"">
                              <Children>
                                <!-- 装备图标 -->
                                <Widget IsDisabled=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""122"" SuggestedHeight=""66"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" MarginLeft=""23"" Sprite=""Crafting\crafting_popup_portrait"">
                                  <Children>
                                    <ImageIdentifierWidget DataSource=""{Icon}"" DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""112"" SuggestedHeight=""51"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" MarginTop=""3"" AdditionalArgs=""@AdditionalArgs"" ImageId=""@Id"" TextureProviderName=""@TextureProviderName"" LoadingIconWidget=""LoadingIconWidget"">
                                      <Children>
                                        <Standard.CircleLoadingWidget HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Id=""LoadingIconWidget""/>
                                      </Children>
                                    </ImageIdentifierWidget>
                                  </Children>
                                </Widget>
                                <!-- 装备名称，带品质颜色 -->
                                <RichTextWidget IsDisabled=""true"" DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""380"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" MarginLeft=""180"" Brush=""Smelting.Tuple.Text"" Text=""@Name"" Brush.TextColor=""@QualityColor"" Brush.TextHorizontalAlignment=""Left""/>
                              </Children>
                            </ButtonWidget>
                          </ItemTemplate>
                        </NavigatableListPanel>
                        <!--滚动渐变完全和原生一致-->
                        <Widget DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""576"" SuggestedHeight=""57"" HorizontalAlignment=""Right"" VerticalAlignment=""Top"" Sprite=""General\CharacterCreation\character_creation_scroll_gradient"" VerticalFlip=""true""/>
                        <Widget DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""576"" SuggestedHeight=""57"" HorizontalAlignment=""Right"" VerticalAlignment=""Bottom"" Sprite=""General\CharacterCreation\character_creation_scroll_gradient"" />
                      </Children>
                    </Widget>
                  </Children>
                </ScrollablePanel>
              </Children>
            </ListPanel>
            <!--滚动条完全和原生一致-->
            <ScrollbarWidget Id=""VerticalScrollbar"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""8"" HorizontalAlignment=""Right"" VerticalAlignment=""Bottom"" MarginTop=""18"" MarginBottom=""18"" AlignmentAxis=""Vertical"" Handle=""VerticalScrollbarHandle"" MaxValue=""100"" MinValue=""0"">
              <Children>
                <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""4"" HorizontalAlignment=""Center"" Sprite=""BlankWhiteSquare_9"" AlphaFactor=""0.2"" Color=""#5a4033FF"" />
                <ImageWidget Id=""VerticalScrollbarHandle"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""8"" SuggestedHeight=""10"" HorizontalAlignment=""Center"" Brush=""FaceGen.Scrollbar.Handle"" />
              </Children>
            </ScrollbarWidget>
          </Children>
        </Widget>
      </Children>
    </Widget>
  </Children>
</Widget>";
                doc.LoadXml(ModText.LocalizeXml(xml));
                return doc;
            }
        }
    }

    /// <summary>
    /// 右侧面板添加装备制作模式容器，与锻造/熔炼/精炼/重铸面板同级
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='RightPanel']/Children")]
    internal sealed class EquipmentCraftPanelPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 11;

        [PrefabExtensionXmlDocument]
        public XmlDocument EquipmentCraftPanel
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" IsVisible=""@IsInEquipmentCraftMode"">
  <Children>
    <Widget Id=""EquipmentCraftCategoryParent"" DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"">
      <Children>
        <!--顶部控制区（仿照锻造界面，VerticalBottomToTop从底部往上排列）-->
        <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" MarginLeft=""20"" StackLayout.LayoutMethod=""VerticalBottomToTop"">
          <Children>
            <!--两个原生排序下拉框（等阶筛选靠左 + 价格排序靠右）-->
            <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""32"" VerticalAlignment=""Center"" MarginLeft=""42"" MarginRight=""26"" MarginBottom=""8"">
              <Children>
                <!--等阶筛选下拉框（靠左）-->
                <AnimatedDropdownWidget DataSource=""{EquipmentTierFilterOptions}"" Id=""TierFilterDropdownParent"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren"" SuggestedWidth=""130"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" DropdownContainerWidget=""TierFilterDropdownClipWidget\TierFilterDropdownContainerWidget""  ListPanel=""TierFilterDropdownClipWidget\TierFilterDropdownContainerWidget\TierFilterScrollablePanel\TierFilterClipRect\TierFilterSelectorList"" Button=""TierFilterDropdownButtonContainer\TierFilterDropdownButton"" CurrentSelectedIndex=""@SelectedIndex"" TextWidget=""TierFilterDropdownButtonContainer\TierFilterDropdownButton\TierFilterSelectedTextWidget"" DropdownClipWidget=""TierFilterDropdownClipWidget"" ScrollbarWidget=""TierFilterDropdownClipWidget\TierFilterDropdownContainerWidget\TierFilterVerticalScrollbar"">
                  <Children>
                    <Widget Id=""TierFilterDropdownButtonContainer"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""30"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"">
                      <Children>
                        <ButtonWidget Id=""TierFilterDropdownButton"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" DoNotPassEventsToChildren=""true"" Brush=""Quest.Sorting.Dropdown.Center.Small"">
                          <Children>
                            <ScrollingRichTextWidget Id=""TierFilterSelectedTextWidget"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginLeft=""7"" MarginRight=""7"" PositionYOffset=""1"" Brush=""SPOptions.Dropdown.Center.Text"" IsAutoScrolling=""false"" ScrollOnHoverWidget=""..\..\TierFilterDropdownButton""/>
                          </Children>
                        </ButtonWidget>
                      </Children>
                    </Widget>
                    <Widget Id=""TierFilterDropdownClipWidget"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" ClipContents=""true"" WidgetToCopyHeightFrom=""TierFilterDropdownContainerWidget\TierFilterScrollablePanel"">
                      <Children>
                        <BrushWidget Id=""TierFilterDropdownContainerWidget"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" VerticalAlignment=""Bottom"" SuggestedWidth=""130"" SuggestedHeight=""300"" HorizontalAlignment=""Center"" Brush=""SPOptions.Dropdown.Extension"">
                          <Children>
                            <ScrollablePanel Id=""TierFilterScrollablePanel"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" AutoHideScrollBars=""true"" ClipRect=""TierFilterClipRect"" MarginBottom=""20"" VerticalAlignment=""Bottom"" InnerPanel=""TierFilterClipRect\TierFilterSelectorList"" MaxHeight=""275"" VerticalScrollbar=""..\TierFilterVerticalScrollbar"">
                              <Children>
                                <Widget Id=""TierFilterClipRect"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" ClipContents=""true"" MaxHeight=""275"">
                                  <Children>
                                    <ListPanel Id=""TierFilterSelectorList"" DataSource=""{ItemList}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
                                      <ItemTemplate>
                                        <ButtonWidget Id=""TierFilterDropdownItemButton"" DoNotUseCustomScale=""true"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""29"" MarginLeft=""10"" MarginRight=""10"" HorizontalAlignment=""Center"" VerticalAlignment=""Bottom"" ButtonType=""Radio"" UpdateChildrenStates=""true"" IsEnabled=""@CanBeSelected"" Brush=""Standard.DropdownItem.SoundBrush"">
                                          <Children>
                                            <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""5"" MarginRight=""5"" Brush=""Standard.DropdownItem"" />
                                            <ScrollingRichTextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" MarginLeft=""7"" MarginRight=""7"" VerticalAlignment=""Center"" Brush=""SPOptions.Dropdown.Item.Text"" Text=""@StringItem"" IsAutoScrolling=""false"" ScrollOnHoverWidget=""..\..\TierFilterDropdownItemButton"" />
                                          </Children>
                                        </ButtonWidget>
                                      </ItemTemplate>
                                    </ListPanel>
                                  </Children>
                                </Widget>
                              </Children>
                            </ScrollablePanel>
                            <ScrollbarWidget Id=""TierFilterVerticalScrollbar"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""8"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginTop=""15"" MarginBottom=""15"" AlignmentAxis=""Vertical"" Handle=""TierFilterVerticalScrollbarHandle"" IsVisible=""false"" MaxValue=""100"" MinValue=""0"">
                              <Children>
                                <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""4"" HorizontalAlignment=""Center"" Sprite=""BlankWhiteSquare_9"" AlphaFactor=""0.2"" Color=""#5A4033FF"" />
                                <ImageWidget Id=""TierFilterVerticalScrollbarHandle"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""8"" SuggestedHeight=""10"" HorizontalAlignment=""Center"" Brush=""FaceGen.Scrollbar.Handle"" />
                              </Children>
                            </ScrollbarWidget>
                          </Children>
                        </BrushWidget>
                      </Children>
                    </Widget>
                  </Children>
                </AnimatedDropdownWidget>
                <!--价格排序下拉框（靠右）-->
                <AnimatedDropdownWidget DataSource=""{EquipmentPriceSortOptions}"" Id=""PriceSortDropdownParent"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren"" SuggestedWidth=""130"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" DropdownContainerWidget=""PriceSortDropdownClipWidget\PriceSortDropdownContainerWidget""  ListPanel=""PriceSortDropdownClipWidget\PriceSortDropdownContainerWidget\PriceSortScrollablePanel\PriceSortClipRect\PriceSortSelectorList"" Button=""PriceSortDropdownButtonContainer\PriceSortDropdownButton"" CurrentSelectedIndex=""@SelectedIndex"" TextWidget=""PriceSortDropdownButtonContainer\PriceSortDropdownButton\PriceSortSelectedTextWidget"" DropdownClipWidget=""PriceSortDropdownClipWidget"" ScrollbarWidget=""PriceSortDropdownClipWidget\PriceSortDropdownContainerWidget\PriceSortVerticalScrollbar"">
                  <Children>
                    <Widget Id=""PriceSortDropdownButtonContainer"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""30"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"">
                      <Children>
                        <ButtonWidget Id=""PriceSortDropdownButton"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" DoNotPassEventsToChildren=""true"" Brush=""Quest.Sorting.Dropdown.Center.Small"">
                          <Children>
                            <ScrollingRichTextWidget Id=""PriceSortSelectedTextWidget"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginLeft=""7"" MarginRight=""7"" PositionYOffset=""1"" Brush=""SPOptions.Dropdown.Center.Text"" IsAutoScrolling=""false"" ScrollOnHoverWidget=""..\..\PriceSortDropdownButton""/>
                          </Children>
                        </ButtonWidget>
                      </Children>
                    </Widget>
                    <Widget Id=""PriceSortDropdownClipWidget"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" ClipContents=""true"" WidgetToCopyHeightFrom=""PriceSortDropdownContainerWidget\PriceSortScrollablePanel"">
                      <Children>
                        <BrushWidget Id=""PriceSortDropdownContainerWidget"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" VerticalAlignment=""Bottom"" SuggestedWidth=""130"" SuggestedHeight=""180"" HorizontalAlignment=""Center"" Brush=""SPOptions.Dropdown.Extension"">
                          <Children>
                            <ScrollablePanel Id=""PriceSortScrollablePanel"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" AutoHideScrollBars=""true"" ClipRect=""PriceSortClipRect"" MarginBottom=""20"" VerticalAlignment=""Bottom"" InnerPanel=""PriceSortClipRect\PriceSortSelectorList"" MaxHeight=""155"" VerticalScrollbar=""..\PriceSortVerticalScrollbar"">
                              <Children>
                                <Widget Id=""PriceSortClipRect"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" ClipContents=""true"" MaxHeight=""155"">
                                  <Children>
                                    <ListPanel Id=""PriceSortSelectorList"" DataSource=""{ItemList}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
                                      <ItemTemplate>
                                        <ButtonWidget Id=""PriceSortDropdownItemButton"" DoNotUseCustomScale=""true"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""29"" MarginLeft=""10"" MarginRight=""10"" HorizontalAlignment=""Center"" VerticalAlignment=""Bottom"" ButtonType=""Radio"" UpdateChildrenStates=""true"" IsEnabled=""@CanBeSelected"" Brush=""Standard.DropdownItem.SoundBrush"">
                                          <Children>
                                            <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""5"" MarginRight=""5"" Brush=""Standard.DropdownItem"" />
                                            <ScrollingRichTextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" MarginLeft=""7"" MarginRight=""7"" VerticalAlignment=""Center"" Brush=""SPOptions.Dropdown.Item.Text"" Text=""@StringItem"" IsAutoScrolling=""false"" ScrollOnHoverWidget=""..\..\PriceSortDropdownItemButton"" />
                                          </Children>
                                        </ButtonWidget>
                                      </ItemTemplate>
                                    </ListPanel>
                                  </Children>
                                </Widget>
                              </Children>
                            </ScrollablePanel>
                            <ScrollbarWidget Id=""PriceSortVerticalScrollbar"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""8"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginTop=""15"" MarginBottom=""15"" AlignmentAxis=""Vertical"" Handle=""PriceSortVerticalScrollbarHandle"" IsVisible=""false"" MaxValue=""100"" MinValue=""0"">
                              <Children>
                                <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""4"" HorizontalAlignment=""Center"" Sprite=""BlankWhiteSquare_9"" AlphaFactor=""0.2"" Color=""#5A4033FF"" />
                                <ImageWidget Id=""PriceSortVerticalScrollbarHandle"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""8"" SuggestedHeight=""10"" HorizontalAlignment=""Center"" Brush=""FaceGen.Scrollbar.Handle"" />
                              </Children>
                            </ScrollbarWidget>
                          </Children>
                        </BrushWidget>
                      </Children>
                    </Widget>
                  </Children>
                </AnimatedDropdownWidget>
              </Children>
            </Widget>
            <!--第纳尔/材料模式开关（锁定武器同款复选框，位于装备种类选择按钮下方）-->
            <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" MarginLeft=""42"" MarginRight=""26"" MarginTop=""4"">
              <Children>
                <ButtonWidget WidthSizePolicy=""Fixed"" SuggestedWidth=""200"" HeightSizePolicy=""Fixed"" SuggestedHeight=""41"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Command.Click=""ExecuteToggleGoldCustomize"" Brush=""Crafting.Order.CraftingModeButton"" IsSelected=""@UseGoldCustomize"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
                  <Children>
                    <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                      <Children>
                        <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" MarginTop=""5"" MarginBottom=""3"" MarginLeft=""12"" Text=""使用第纳尔定制"" Brush=""Crafting.Mode.Selection.Text"" Brush.TextVerticalAlignment=""Center""/>
                        <BrushWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""20"" SuggestedHeight=""20"" VerticalAlignment=""Center"" MarginLeft=""8"" MarginRight=""12"" Brush=""Crafting.Checkbox.Empty.Button"">
                          <Children>
                            <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Brush=""Crafting.Checkbox.Full.Button"" IsVisible=""@UseGoldCustomize""/>
                          </Children>
                        </BrushWidget>
                      </Children>
                    </ListPanel>
                  </Children>
                </ButtonWidget>
              </Children>
            </Widget>
            <!--按名字检索当前种类的装备（照下方「装备种类选择按钮」同款控件；点击弹原生文本输入框）-->
            <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""32"" MarginTop=""4"" MarginLeft=""42"" MarginRight=""26"" MarginBottom=""4"">
              <Children>
                <ButtonWidget Id=""EquipmentCraftNameSearchButton"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" MinWidth=""250"" SuggestedHeight=""41"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"" MarginTop=""5"" Command.Click=""ExecuteSearchEquipmentByName"" Brush=""Crafting.Weapon.Type.Selection.Button"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
                  <Children>
                    <ListPanel WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                      <Children>
                        <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"" MarginLeft=""10"" Text=""@EquipmentNameSearchText"" Brush=""Crafting.WeaponType.Text"" Brush.FontSize=""24"" Brush.TextVerticalAlignment=""Center"" />
                      </Children>
                    </ListPanel>
                  </Children>
                </ButtonWidget>
              </Children>
            </Widget>
            <!--装备种类选择按钮（仿照FreeModeClassSelectionButton）-->
            <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""32"" MarginTop=""30"" MarginLeft=""42"" MarginRight=""26"" MarginBottom=""4"">
              <Children>
                <ButtonWidget Id=""EquipmentCraftTypeSelectionButton"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" MinWidth=""250"" SuggestedHeight=""41"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"" MarginTop=""5"" Command.Click=""ExecuteOpenEquipmentCategoryPopup"" Brush=""Crafting.Weapon.Type.Selection.Button"" DominantSelectedState=""true"" UpdateChildrenStates=""true"" DoNotPassEventsToChildren=""true"">
                  <Children>
                    <ListPanel WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""StretchToParent"" HorizontalAlignment=""Center"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                      <Children>
                        <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"" MarginLeft=""10"" Text=""@SelectedCategoryName"" Brush=""Crafting.WeaponType.Text"" Brush.FontSize=""24"" Brush.TextVerticalAlignment=""Center"" />
                      </Children>
                    </ListPanel>
                  </Children>
                </ButtonWidget>
              </Children>
            </Widget>
          </Children>
        </ListPanel>

        <!--Inner Panel（仿照锻造界面InnerPanel：573x735，Center，PositionXOffset=23）-->
        <Widget Id=""EquipmentCraftInnerPanel"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""573"" SuggestedHeight=""735"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" PositionXOffset=""23"">
          <Children>
            <!--顶部渐变阴影-->
            <Widget DoNotAcceptEvents=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""38"" Sprite=""Crafting\drop_shadow_top"" />

            <!--装备列表区域（固定5件高度=400）-->
            <ListPanel Id=""EquipmentCraftListParent"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""400"" MarginTop=""5"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
              <Children>
                <!--装备列表盒子-->
                <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"">
                  <Children>
                    <ScrollablePanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" AutoHideScrollBars=""true"" ClipRect=""EquipmentCraftClipRect"" InnerPanel=""EquipmentCraftClipRect\EquipmentCraftItemList"" VerticalScrollbar=""..\EquipmentCraftVerticalScrollbar"">
                      <Children>
                        <NavigationScopeTargeter ScopeID=""EquipmentCraftListScope"" ScopeParent=""..\EquipmentCraftClipRect"" ScopeMovements=""Vertical"" />
                        <Widget Id=""EquipmentCraftClipRect"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" ClipContents=""true"">
                          <Children>
                            <NavigatableListPanel Id=""EquipmentCraftItemList"" DataSource=""{EquipmentCraftList}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
                              <ItemTemplate>
                                <ButtonWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""80"" Brush=""Smelting.Tuple"" Command.Click=""ExecuteSelect"" IsSelected=""@IsSelected"">
                                  <Children>
                                    <Widget IsDisabled=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""122"" SuggestedHeight=""66"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" MarginLeft=""23"" Sprite=""Crafting\crafting_popup_portrait"">
                                      <Children>
                                        <ImageIdentifierWidget DataSource=""{Icon}"" DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""112"" SuggestedHeight=""51"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" MarginTop=""3"" AdditionalArgs=""@AdditionalArgs"" ImageId=""@Id"" TextureProviderName=""@TextureProviderName"" LoadingIconWidget=""EquipmentCraftLoadingIconWidget"">
                                          <Children>
                                            <Standard.CircleLoadingWidget HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Id=""EquipmentCraftLoadingIconWidget""/>
                                          </Children>
                                        </ImageIdentifierWidget>
                                      </Children>
                                    </Widget>
                                    <RichTextWidget IsDisabled=""true"" DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""280"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" MarginLeft=""180"" Brush=""Smelting.Tuple.Text"" Text=""@Name"" Brush.TextHorizontalAlignment=""Left""/>
                                    <RichTextWidget IsDisabled=""true"" DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""120"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginRight=""20"" Brush=""Smelting.Tuple.Text"" Text=""@PriceText"" Brush.TextHorizontalAlignment=""Right""/>
                                  </Children>
                                </ButtonWidget>
                              </ItemTemplate>
                            </NavigatableListPanel>
                          </Children>
                        </Widget>
                      </Children>
                    </ScrollablePanel>
                    <ScrollbarWidget Id=""EquipmentCraftVerticalScrollbar"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""8"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginTop=""0"" MarginBottom=""0"" AlignmentAxis=""Vertical"" Handle=""EquipmentCraftVerticalScrollbarHandle"" MaxValue=""100"" MinValue=""0"">
                      <Children>
                        <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""4"" HorizontalAlignment=""Center"" Sprite=""BlankWhiteSquare_9"" AlphaFactor=""0.2"" Color=""#5a4033FF"" />
                        <ImageWidget Id=""EquipmentCraftVerticalScrollbarHandle"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""8"" SuggestedHeight=""10"" HorizontalAlignment=""Center"" Brush=""FaceGen.Scrollbar.Handle"" />
                      </Children>
                    </ScrollbarWidget>
                  </Children>
                </Widget>
              </Children>
            </ListPanel>

            <!--装备属性展示区域（列表下方）-->
            <Widget Id=""EquipmentCraftDetailPanel"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""210"" HorizontalAlignment=""Center"" VerticalAlignment=""Bottom"" MarginBottom=""5"" MarginLeft=""20"" MarginRight=""20"" IsVisible=""@HasSelectedEquipment"">
              <Children>
                <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""1"" VerticalAlignment=""Top"" Sprite=""BlankWhiteSquare_9"" AlphaFactor=""0.3"" Color=""#8a7060FF"" />
                <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""26"" HorizontalAlignment=""Left"" VerticalAlignment=""Top"" MarginTop=""8"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                  <Children>
                    <RichTextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" VerticalAlignment=""Center"" Brush=""Crafting.WeaponType.Text"" Text=""@SelectedEquipmentName"" Brush.TextHorizontalAlignment=""Left"" Brush.FontSize=""20""/>
                    <RichTextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" VerticalAlignment=""Center"" MarginLeft=""12"" Brush=""Smelting.Tuple.Text"" Text=""@SelectedEquipmentTypeText"" Brush.TextHorizontalAlignment=""Left"" Brush.FontSize=""16""/>
                  </Children>
                </ListPanel>
                <ListPanel Id=""EquipmentCraftStatsList"" DataSource=""{SelectedEquipmentStats}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""130"" HorizontalAlignment=""Left"" VerticalAlignment=""Top"" MarginTop=""36"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
                  <ItemTemplate>
                    <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""20"" MarginBottom=""4"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                      <Children>
                        <RichTextWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren"" SuggestedWidth=""200"" Brush=""Crafting.Property.Name.Text"" Text=""@Name"" Brush.TextHorizontalAlignment=""Left""/>
                        <RichTextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren"" Brush=""Crafting.Property.Value.Text"" Text=""@Value"" Brush.TextHorizontalAlignment=""Right""/>
                      </Children>
                    </ListPanel>
                  </ItemTemplate>
                </ListPanel>
                <!--材料锻造模式：体力消耗（仅材料模式显示；材料需求见屏幕底部材料栏）-->
                <Widget IsVisible=""@IsMaterialMode"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""22"" HorizontalAlignment=""Left"" VerticalAlignment=""Bottom"" MarginBottom=""2"">
                  <Children>
                    <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""18"" VerticalAlignment=""Top"" Brush=""Smelting.Tuple.Text"" Text=""@EquipmentEnergyText"" Brush.TextHorizontalAlignment=""Left""/>
                  </Children>
                </Widget>
              </Children>
            </Widget>
          </Children>
        </Widget>
      </Children>
    </Widget>
  </Children>
</Widget>";
                doc.LoadXml(ModText.LocalizeXml(xml));
                return doc;
            }
        }
    }

    /// <summary>
    /// 装备制作-底部需求材料栏（位于原生PlayerCurrentMaterials材料栏正上方）。
    /// 三层卡片1:1仿照原生：上方ChangeAmountTextWidget显示消耗（负数自动红）、
    /// 中间物品图标、下方number_background持有数（不足标红）。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::CraftingScreenWidget/Children")]
    internal sealed class EquipmentMaterialBarPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 195;

        [PrefabExtensionXmlDocument]
        public XmlDocument BarXml
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget IsVisible=""@IsMaterialCraftBarVisible"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" DoNotAcceptEvents=""true"">
  <Children>
    <ListPanel DataSource=""{EquipmentMaterialList}"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" VerticalAlignment=""Bottom"" MarginRight=""675"" MarginBottom=""100"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
      <ItemTemplate>
        <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""95"" SuggestedHeight=""96"" VerticalAlignment=""Bottom"" DoNotPassEventsToChildren=""true"">
          <Children>
            <ListPanel WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" StackLayout.LayoutMethod=""VerticalTopToBottom"">
              <Children>
                <ImageIdentifierWidget DataSource=""{Icon}"" DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""90"" SuggestedHeight=""55"" HorizontalAlignment=""Center"" AdditionalArgs=""@AdditionalArgs"" ImageId=""@Id"" TextureProviderName=""@TextureProviderName""/>
                <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""90"" SuggestedHeight=""24"" VerticalAlignment=""Bottom"" Sprite=""Crafting\number_background"" Color=""#EFAB6BFF"">
                  <Children>
                    <TextWidget IsVisible=""@IsEnough"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" Brush=""Refinement.Amount.Text"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginTop=""5"" IntText=""@StockAmount""/>
                    <TextWidget IsVisible=""@IsNotEnough"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" Brush=""Crafting.Material.NegativeChange.Text"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" MarginTop=""5"" IntText=""@StockAmount""/>
                  </Children>
                </Widget>
              </Children>
            </ListPanel>
            <ChangeAmountTextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" PositionYOffset=""-20"" Brush=""Crafting.Material.Text"" Amount=""@ChangeAmount"" NegativeBrushName=""Crafting.Material.NegativeChange.Text"" PositiveBrushName=""Crafting.Material.PositiveChange.Text""/>
            <HintWidget DataSource=""{MaterialHint}"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Command.HoverBegin=""ExecuteBeginHint"" Command.HoverEnd=""ExecuteEndHint"" IsDisabled=""true""/>
          </Children>
        </Widget>
      </ItemTemplate>
    </ListPanel>
  </Children>
</Widget>";
                doc.LoadXml(ModText.LocalizeXml(xml));
                return doc;
            }
        }
    }
    /// <summary>
    /// 装备种类选择弹窗，仿照原生CraftingTemplateSelectionPopup
    /// </summary>
    [PrefabExtension("Crafting", "descendant::CraftingScreenWidget/Children")]
    internal sealed class EquipmentCategoryPopupPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 250;

        [PrefabExtensionXmlDocument]
        public XmlDocument PopupXml
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget Id=""EquipmentCategorySelectionPopup"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" IsVisible=""@IsEquipmentCategoryPopupVisible"">
  <Children>
    <!-- 黑色半透明遮罩 -->
    <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Sprite=""BlankWhiteSquare_9"" Color=""#000000FF"" AlphaFactor=""0.6"" Command.Click=""ExecuteCloseEquipmentCategoryPopup"" />
    <!-- 弹窗容器 -->
    <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""900"" SuggestedHeight=""500"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"">
      <Children>
        <!-- 背景 -->
        <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Sprite=""StdAssets\Popup\order_popup_canvas"" />
        <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Sprite=""StdAssets\Popup\canvas_gradient"" />
        <ImageWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""-20"" MarginTop=""-20"" MarginRight=""-20"" MarginBottom=""-20"" Sprite=""frame_9"" />
        <!-- 标题 -->
        <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" SuggestedHeight=""45"" HorizontalAlignment=""Center"" MarginTop=""15"" Text=""选择装备种类"" Brush=""InventoryHeaderFontBrush"" Brush.FontSize=""34"" />
        <!-- 内容区域 -->
        <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginTop=""70"" MarginBottom=""30"" MarginLeft=""40"" MarginRight=""40"" HorizontalAlignment=""Center"" Sprite=""scrollable_field_9"">
          <Children>
            <ScrollablePanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" AutoHideScrollBars=""true"" ClipRect=""EquipCatClipRect"" InnerPanel=""EquipCatClipRect\EquipCatGrid"" VerticalScrollbar=""..\EquipCatVerticalScrollbar"">
              <Children>
                <Widget Id=""EquipCatClipRect"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginTop=""10"" MarginBottom=""10"" MarginLeft=""10"" MarginRight=""10"" ClipContents=""true"">
                  <Children>
                    <!-- 装备种类网格（3列） -->
                    <NavigatableGridWidget Id=""EquipCatGrid"" DataSource=""{EquipmentCategories}"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" DefaultCellWidth=""250"" DefaultCellHeight=""120"" ColumnCount=""3"" LayoutImp=""GridLayout"">
                      <ItemTemplate>
                        <ButtonWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" DoNotPassEventsToChildren=""true"" Brush=""Crafting.Order.Card"" IsSelected=""@IsSelected"" MarginTop=""6"" MarginBottom=""6"" MarginLeft=""6"" MarginRight=""6"" Command.Click=""ExecuteSelect"" UpdateChildrenStates=""true"">
                          <Children>
                            <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginTop=""10"" MarginBottom=""10"" MarginLeft=""15"" MarginRight=""15"" UpdateChildrenStates=""true"">
                              <Children>
                                <TextWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Text=""@Name"" Brush=""Crafting.Order.Card.Header"" Brush.TextHorizontalAlignment=""Center"" Brush.TextVerticalAlignment=""Center"" Brush.FontSize=""28"" />
                              </Children>
                            </Widget>
                          </Children>
                        </ButtonWidget>
                      </ItemTemplate>
                    </NavigatableGridWidget>
                  </Children>
                </Widget>
              </Children>
            </ScrollablePanel>
            <ScrollbarWidget Id=""EquipCatVerticalScrollbar"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""8"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginRight=""8"" MarginTop=""15"" MarginBottom=""15"" AlignmentAxis=""Vertical"" Handle=""EquipCatVerticalScrollbarHandle"" MaxValue=""100"" MinValue=""0"">
              <Children>
                <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent"" SuggestedWidth=""4"" HorizontalAlignment=""Center"" Sprite=""BlankWhiteSquare_9"" AlphaFactor=""0.2"" Color=""#5a4033FF"" />
                <ImageWidget Id=""EquipCatVerticalScrollbarHandle"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""8"" SuggestedHeight=""10"" HorizontalAlignment=""Center"" Brush=""FaceGen.Scrollbar.Handle"" />
              </Children>
            </ScrollbarWidget>
          </Children>
        </Widget>
        <!-- 关闭按钮 -->
        <ButtonWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""70"" SuggestedHeight=""70"" HorizontalAlignment=""Right"" VerticalAlignment=""Top"" Brush=""Popup.CloseButton"" Command.Click=""ExecuteCloseEquipmentCategoryPopup"" />
      </Children>
    </Widget>
  </Children>
</Widget>";
                doc.LoadXml(ModText.LocalizeXml(xml));
                return doc;
            }
        }
    }

    /// <summary>
    /// 品质选择弹窗，和配方管理/批量熔炼弹窗一样，直接作为CraftingScreenWidget的子节点
    /// </summary>
    [PrefabExtension("Crafting", "descendant::CraftingScreenWidget/Children")]
    internal sealed class RecastQualityPopupPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        // 插到最末尾，Z轴最高，在所有弹窗之上
        public override int Index => 200;

        [PrefabExtensionXmlDocument]
        public XmlDocument PopupXml
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget
    Id=""RecastPopupContainer""
    WidthSizePolicy=""StretchToParent""
    HeightSizePolicy=""StretchToParent""
    IsVisible=""@IsQualitySelectPopupVisible"">
  <Children>

    <!-- 黑色半透明遮罩，点击关闭，和配方管理弹窗完全一致 -->
    <Widget
        WidthSizePolicy=""StretchToParent""
        HeightSizePolicy=""StretchToParent""
        Sprite=""BlankWhiteSquare_9""
        Color=""#000000FF""
        AlphaFactor=""0.6""
        Command.Click=""ExecuteCancelRecast""
        DoNotPassEventsToChildren=""false"" />

    <!-- 居中主面板，加宽以容纳状态文本 -->
    <Widget
        Id=""RecastMainPanel""
        WidthSizePolicy=""Fixed""
        HeightSizePolicy=""Fixed""
        SuggestedWidth=""620""
        SuggestedHeight=""660""
        VerticalAlignment=""Center""
        HorizontalAlignment=""Center"">
      <Children>

        <!-- 两层原生弹窗背景，和配方管理完全一致 -->
        <ImageWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""StretchToParent""
            Sprite=""StdAssets\Popup\canvas"" />
        <ImageWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""StretchToParent""
            Sprite=""StdAssets\Popup\canvas_gradient"" />

        <!-- 标题 -->
        <TextWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""Fixed""
            SuggestedHeight=""65""
            MarginTop=""5""
            HorizontalAlignment=""Center""
            Text=""选择重铸品质""
            Brush=""Crafting.History.Title"" />

        <!-- 分割线 -->
        <ImageWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""Fixed""
            SuggestedHeight=""26""
            MarginTop=""65""
            MarginLeft=""-10""
            MarginRight=""-10""
            Sprite=""StdAssets\Popup\divider"" />

        <!-- 滚动区域背景，和配方管理一致 -->
        <Widget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""StretchToParent""
            Sprite=""scrollable_field_9""
            MarginLeft=""20""
            MarginRight=""20""
            MarginTop=""95""
            MarginBottom=""100"">
          <Children>
            <ScrollablePanel
                WidthSizePolicy=""StretchToParent""
                HeightSizePolicy=""StretchToParent""
                MarginRight=""8""
                ClipRect=""ClipRect""
                AutoHideScrollBars=""true""
                InnerPanel=""ClipRect\QualityListContainer""
                VerticalScrollbar=""..\VerticalScrollbar"">
              <Children>
                <Widget
                    Id=""ClipRect""
                    ClipContents=""true""
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    MarginLeft=""15""
                    MarginRight=""15""
                    MarginTop=""15""
                    MarginBottom=""15"">
                  <Children>
                    <NavigatableListPanel
                        Id=""QualityListContainer""
                        DataSource=""{QualityList}""
                        WidthSizePolicy=""StretchToParent""
                        HeightSizePolicy=""CoverChildren""
                        StackLayout.LayoutMethod=""VerticalTopToBottom"">
                      <ItemTemplate>
                        <Widget
                            WidthSizePolicy=""StretchToParent""
                            HeightSizePolicy=""Fixed""
                            MarginTop=""4""
                            MarginBottom=""4""
                            SuggestedHeight=""72"">
                          <Children>
                            <ButtonWidget
                                DoNotPassEventsToChildren=""true""
                                WidthSizePolicy=""StretchToParent""
                                HeightSizePolicy=""StretchToParent""
                                Brush=""Crafting.History.Tuple""
                                Command.Click=""ExecuteSelect""
                                IsSelected=""@IsSelected""
                                IsEnabled=""@IsAffordable""
                                Tooltip=""{PreviewElement}"">
                              <Children>
                                <ListPanel
                                    WidthSizePolicy=""StretchToParent""
                                    HeightSizePolicy=""StretchToParent""
                                    StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                                  <Children>
                                    <!-- 装备图标外框，和配方管理完全一致 -->
                                    <Widget
                                        WidthSizePolicy=""Fixed""
                                        HeightSizePolicy=""Fixed""
                                        SuggestedWidth=""125""
                                        SuggestedHeight=""60""
                                        VerticalAlignment=""Center""
                                        HorizontalAlignment=""Left""
                                        MarginLeft=""10""
                                        Sprite=""SPGeneral\SPRecruitment\portrait_cart""
                                        ColorFactor=""0.45"">
                                      <Children>
                                        <ImageIdentifierWidget
                                            WidthSizePolicy=""StretchToParent""
                                            HeightSizePolicy=""StretchToParent""
                                            DataSource=""{Icon}""
                                            ImageId=""@Id""
                                            AdditionalArgs=""@AdditionalArgs""
                                            TextureProviderName=""@TextureProviderName""
                                            DoNotAcceptEvents=""true""/>
                                      </Children>
                                    </Widget>

                                    <!-- 品质名称 -->
                                    <TextWidget
                                        WidthSizePolicy=""Fixed""
                                        HeightSizePolicy=""StretchToParent""
                                        SuggestedWidth=""180""
                                        MarginLeft=""12""
                                        VerticalAlignment=""Center""
                                        Brush=""Crafting.History.Tuple.Name""
                                        Text=""@QualityName""
                                        Brush.TextHorizontalAlignment=""Left"" />

                                    <!-- 花费第纳尔 -->
                                    <TextWidget
                                        WidthSizePolicy=""StretchToParent""
                                        HeightSizePolicy=""StretchToParent""
                                        MarginRight=""72""
                                        VerticalAlignment=""Center""
                                        Brush=""Crafting.History.Tuple.Name""
                                        Text=""@CostText""
                                        Brush.TextHorizontalAlignment=""Right"" />
                                    <!-- 状态文本：当前/可用/没钱 -->
                                    <TextWidget
                                        WidthSizePolicy=""Fixed""
                                        SuggestedWidth=""60""
                                        HeightSizePolicy=""StretchToParent""
                                        MarginRight=""12""
                                        VerticalAlignment=""Center""
                                        Brush=""Crafting.History.Tuple.Name""
                                        Text=""@StatusText""
                                        Brush.TextHorizontalAlignment=""Right"" />
                                  </Children>
                                </ListPanel>
                              </Children>
                            </ButtonWidget>
                          </Children>
                        </Widget>
                      </ItemTemplate>
                    </NavigatableListPanel>
                  </Children>
                </Widget>
              </Children>
            </ScrollablePanel>

            <!-- 滚动条，和配方管理完全一致 -->
            <ScrollbarWidget
                Id=""VerticalScrollbar""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""StretchToParent""
                SuggestedWidth=""6""
                HorizontalAlignment=""Right""
                VerticalAlignment=""Center""
                MarginRight=""8""
                MarginTop=""15""
                AlignmentAxis=""Vertical""
                Handle=""VerticalScrollbarHandle""
                MaxValue=""100""
                MinValue=""0"">
              <Children>
                <Widget
                    WidthSizePolicy=""Fixed""
                    HeightSizePolicy=""StretchToParent""
                    SuggestedWidth=""3""
                    HorizontalAlignment=""Center""
                    Sprite=""BlankWhiteSquare_9""
                    AlphaFactor=""0.2""
                    Color=""#5a4033FF"" />
                <ImageWidget
                    Id=""VerticalScrollbarHandle""
                    WidthSizePolicy=""Fixed""
                    HeightSizePolicy=""Fixed""
                    SuggestedWidth=""6""
                    SuggestedHeight=""10""
                    HorizontalAlignment=""Center""
                    Brush=""FaceGen.Scrollbar.Handle"" />
              </Children>
            </ScrollbarWidget>
          </Children>
        </Widget>

        <!-- 右上角红色关闭按钮，和配方管理完全一致 -->
        <ButtonWidget
            WidthSizePolicy=""Fixed""
            HeightSizePolicy=""Fixed""
            SuggestedWidth=""64""
            SuggestedHeight=""64""
            HorizontalAlignment=""Right""
            VerticalAlignment=""Top""
            MarginRight=""12""
            MarginTop=""12""
            Brush=""Popup.CloseButton""
            Command.Click=""ExecuteCancelRecast""
            DoNotPassEventsToChildren=""true"" />

        <!-- 底部按钮栏，确认和取消 -->
        <ListPanel
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""CoverChildren""
            StackLayout.LayoutMethod=""HorizontalSpaced""
            VerticalAlignment=""Bottom""
            MarginBottom=""28""
            MarginLeft=""20""
            MarginRight=""20"">
          <Children>
            <!-- 取消按钮 -->
            <ButtonWidget
                DoNotPassEventsToChildren=""true""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""Fixed""
                SuggestedWidth=""180""
                SuggestedHeight=""40""
                Brush=""ButtonBrush3""
                Command.Click=""ExecuteCancelRecast"">
              <Children>
                <TextWidget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    Text=""取消""
                    Brush=""Crafting.History.Control.Button.Text"" />
              </Children>
            </ButtonWidget>

            <!-- 确认重铸按钮，钱不够自动置灰 -->
            <ButtonWidget
                DoNotPassEventsToChildren=""true""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""Fixed""
                SuggestedWidth=""180""
                SuggestedHeight=""40""
                Brush=""ButtonBrush1""
                Command.Click=""ExecuteConfirmRecast""
                IsEnabled=""@CanConfirmRecast"">
              <Children>
                <TextWidget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    Text=""确认重铸""
                    Brush=""Crafting.History.Control.Button.Text"" />
              </Children>
            </ButtonWidget>
          </Children>
        </ListPanel>

      </Children>
    </Widget>
  </Children>
</Widget>";
                // **长的先替换**（先替「重铸」会把「确认重铸 / 选择重铸品质」拆坏）

                doc.LoadXml(ModText.LocalizeXml(xml));
                return doc;
            }
        }
    }

    /// <summary>
    /// 装备制作-自建竖直难度柱：1:1复刻原生锻造难度柱外观（底图/边框、技能绿线、
    /// 难度指示块、技能环、顶部难度区），但控件Id全部独立、不引用原生节点、不使用原生
    /// 自定义控件，从根上避免与原生难度柱冲突。仅装备制作材料模式可见。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::CraftingScreenWidget/Children")]
    internal sealed class EquipmentDifficultyBarPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 196;

        [PrefabExtensionXmlDocument]
        public XmlDocument BarXml
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<ListPanel DoNotAcceptEvents=""true"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" MarginLeft=""100"" MarginBottom=""230"" IsVisible=""@IsEquipmentDifficultyVisible"" StackLayout.LayoutMethod=""VerticalBottomToTop"">
  <Children>
    <TextWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""100"" SuggestedHeight=""30"" HorizontalAlignment=""Left"" VerticalAlignment=""Bottom"" MarginLeft=""4"" Brush=""Crafting.Difficulty.Text"" Brush.TextHorizontalAlignment=""Center"" Brush.FontSize=""24"" Text=""难度""/>
    <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""108"" SuggestedHeight=""507"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"">
      <Children>
        <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Sprite=""Crafting\progress_bar_bed""/>
        <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"">
          <Children>
            <ListPanel WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" StackLayout.LayoutMethod=""VerticalTopToBottom"" MarginLeft=""40"" MarginRight=""40"" MarginBottom=""40"" MarginTop=""40"">
              <Children>
                <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Sprite=""crafting_difficulty_top_9""/>
                <DimensionSyncWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" DimensionToSync=""Vertical"" IsEnabled=""false"" WidgetToCopyHeightFrom=""..\..\EquipCraftingHeroBar\FillWidget""/>
              </Children>
            </ListPanel>
            <FillBarVerticalWidget Id=""EquipCraftingHeroBar"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""40"" MarginRight=""40"" MarginBottom=""40"" MarginTop=""40"" FillWidget=""FillWidget"" InitialAmount=""@EquipmentSkillValue"" IsDirectionUpward=""true"" MaxAmount=""@EquipmentMaxDifficulty"">
              <Children>
                <Widget Id=""FillWidget"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""2"" HorizontalAlignment=""Center"">
                  <Children>
                    <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Sprite=""BlankWhiteSquare_9"" Color=""#00B900FF""/>
                  </Children>
                </Widget>
              </Children>
            </FillBarVerticalWidget>
            <BrushWidget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""40"" MarginRight=""40"" MarginBottom=""40"" MarginTop=""40"" Brush=""Crafting.Difficulty.Overlay""/>
            <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" Sprite=""Crafting\progress_bar_frame""/>
            <FillBarVerticalWidget Id=""EquipDifficultyBar"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""40"" MarginRight=""40"" MarginBottom=""40"" MarginTop=""40"" FillWidget=""FillWidget"" InitialAmount=""@EquipmentDifficulty"" IsDirectionUpward=""true"" MaxAmount=""@EquipmentMaxDifficulty"">
              <Children>
                <Widget Id=""FillWidget"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""1"" HorizontalAlignment=""Center"">
                  <Children>
                    <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""92"" SuggestedHeight=""8"" HorizontalAlignment=""Center"" VerticalAlignment=""Top"" Sprite=""Crafting\progress_bar_indicator""/>
                    <TextWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren"" SuggestedWidth=""110"" HorizontalAlignment=""Right"" VerticalAlignment=""Top"" PositionXOffset=""-55"" Brush=""Crafting.Difficulty.Text"" Brush.TextHorizontalAlignment=""Right"" Brush.TextVerticalAlignment=""Top"" Text=""@EquipmentDifficultyText""/>
                  </Children>
                </Widget>
              </Children>
            </FillBarVerticalWidget>
            <FillBarVerticalWidget Id=""EquipCurrentSkillBar"" DoNotPassEventsToChildren=""true"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent"" MarginLeft=""40"" MarginRight=""40"" MarginBottom=""40"" MarginTop=""40"" FillWidget=""FillWidget"" InitialAmount=""@EquipmentSkillValue"" IsDirectionUpward=""true"" MaxAmount=""@EquipmentMaxDifficulty"">
              <Children>
                <Widget Id=""FillWidget"" WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""Fixed"" SuggestedHeight=""1"" HorizontalAlignment=""Center"">
                  <Children>
                    <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""64"" SuggestedHeight=""23"" VerticalAlignment=""Top"" HorizontalAlignment=""Center"" PositionYOffset=""-15"" Sprite=""Crafting\crafting_skill_ring"" IsHidden=""@IsEquipmentSkillMax""/>
                    <TextWidget WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren"" HorizontalAlignment=""Left"" VerticalAlignment=""Top"" PositionXOffset=""45"" Brush=""Crafting.Difficulty.Text"" Text=""@EquipmentSkillValueText""/>
                  </Children>
                </Widget>
              </Children>
            </FillBarVerticalWidget>
          </Children>
        </Widget>
      </Children>
    </Widget>
  </Children>
</ListPanel>";

                doc.LoadXml(ModText.LocalizeXml(xml));
                return doc;
            }
        }
    }
    #endregion
}
