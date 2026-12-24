using System.Collections.Generic;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace SmithMod
{
    // ========================================================================
    // 恢复文件：此前把零散 Prefab 扩展合并进 CraftingVMPrefabExtension 时，
    // 漏掉了“自动完成订单按钮 / 保存当前配方按钮 / 配方管理全局弹窗”三个 UI，
    // 现按稳定版实现补回。绑定的属性与方法均在 WeaponDesignVMMixin / RecipeItemVM。
    // ========================================================================

    /// <summary>
    /// 自动完成订单按钮：挂主按钮区 MainActionParent，仅订单模式（IsAutoCompleteOrderVisible）显示。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='MainActionParent']")]
    internal sealed class AutoCompleteOrderButtonPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Prepend;
        public override int Index => 7;

        [PrefabExtensionXmlDocument(false)]
        public XmlDocument ButtonContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget
    WidthSizePolicy=""StretchToParent""
    HeightSizePolicy=""Fixed""
    SuggestedHeight=""38""
    MarginBottom=""8""
    DataSource=""{WeaponDesign}""
    IsVisible=""@IsAutoCompleteOrderVisible"">
  <Children>
    <ButtonWidget
        Id=""AutoCompleteOrderButton""
        WidthSizePolicy=""StretchToParent""
        HeightSizePolicy=""StretchToParent""
        Brush=""ButtonBrush1""
        Command.Click=""ExecuteAutoCompleteOrder""
        IsEnabled=""true""
        DoNotPassEventsToChildren=""true""
        UpdateChildrenStates=""true"">
      <Children>
        <TextWidget
          WidthSizePolicy=""StretchToParent""
          HeightSizePolicy=""StretchToParent""
          Text=""AUTOORDER_BTN""
          Brush=""Crafting.History.Control.Button.Text""
          Brush.TextHorizontalAlignment=""Center""
          Brush.TextVerticalAlignment=""Center""/>
      </Children>
    </ButtonWidget>
  </Children>
</Widget>";
                xml = xml.Replace("AUTOORDER_BTN", ModText.UI_AutoCompleteOrder);
                doc.LoadXml(xml);
                return doc;
            }
        }
    }

    /// <summary>
    /// 保存当前配方按钮：挂 MainActionParent，仅自由锻造模式（IsSaveCurrentRecipeVisible）显示。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='MainActionParent']")]
    internal sealed class SaveCurrentRecipeButtonPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Prepend;
        public override int Index => 8;

        [PrefabExtensionXmlDocument(false)]
        public XmlDocument ButtonContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget
    WidthSizePolicy=""StretchToParent""
    HeightSizePolicy=""Fixed""
    SuggestedHeight=""38""
    MarginBottom=""8""
    DataSource=""{WeaponDesign}""
    IsVisible=""@IsSaveCurrentRecipeVisible"">
  <Children>
    <ButtonWidget
        Id=""SaveCurrentRecipeButton""
        WidthSizePolicy=""StretchToParent""
        HeightSizePolicy=""StretchToParent""
        Brush=""ButtonBrush1""
        Command.Click=""ExecuteSaveCurrentRecipe""
        IsEnabled=""true""
        DoNotPassEventsToChildren=""true""
        UpdateChildrenStates=""true"">
      <Children>
        <TextWidget
          WidthSizePolicy=""StretchToParent""
          HeightSizePolicy=""StretchToParent""
          Text=""SAVERECIPE_BTN""
          Brush=""Crafting.History.Control.Button.Text""
          Brush.TextHorizontalAlignment=""Center""
          Brush.TextVerticalAlignment=""Center""/>
      </Children>
    </ButtonWidget>
  </Children>
</Widget>";
                xml = xml.Replace("SAVERECIPE_BTN", ModText.UI_SaveCurrentRecipe);
                doc.LoadXml(xml);
                return doc;
            }
        }
    }

    /// <summary>
    /// 配方管理全局弹窗：作为 CraftingScreenWidget 全屏子节点，IsRecipePanelOpen 控制显隐，
    /// 内部列表绑定 {RecipeList}（RecipeItemVM，继承原生 WeaponDesignSelectorVM）。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::CraftingScreenWidget/Children")]
    internal sealed class RecipeGlobalPanelExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 9;

        [PrefabExtensionXmlDocument(false)]
        public XmlDocument PanelContent
        {
            get
            {
                XmlDocument doc = new XmlDocument();
                string xml = @"
<Widget
    Id=""RecipePopupContainer""
    DataSource=""{WeaponDesign}""
    WidthSizePolicy=""StretchToParent""
    HeightSizePolicy=""StretchToParent""
    IsVisible=""@IsRecipePanelOpen"">
  <Children>

    <!-- 全屏遮罩层：原生黑色半透明，点击关闭 -->
    <Widget
        WidthSizePolicy=""StretchToParent""
        HeightSizePolicy=""StretchToParent""
        Sprite=""BlankWhiteSquare_9""
        Color=""#000000FF""
        AlphaFactor=""0.6""
        Command.Click=""ExecuteCloseRecipePopup""
        DoNotPassEventsToChildren=""false"" />

    <!-- 弹窗主面板：居中固定尺寸，复刻原生弹窗比例 -->
    <Widget
        Id=""RecipeMainPanel""
        WidthSizePolicy=""Fixed""
        HeightSizePolicy=""Fixed""
        SuggestedWidth=""520""
        SuggestedHeight=""660""
        VerticalAlignment=""Center""
        HorizontalAlignment=""Center"">
      <Children>

        <!-- 两层原生纹理背景 -->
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
            Text=""PANEL_TITLE""
            Brush=""Crafting.History.Title"" />

        <!-- 分隔线 -->
        <ImageWidget
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""Fixed""
            SuggestedHeight=""26""
            MarginTop=""65""
            MarginLeft=""-10""
            MarginRight=""-10""
            Sprite=""StdAssets\Popup\divider"" />

        <!-- 列表滚动区域 -->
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
                InnerPanel=""ClipRect\RecipeListContainer""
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
                        Id=""RecipeListContainer""
                        DataSource=""{RecipeList}""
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
                                IsSelected=""@IsSelected"">
                              <Children>
                                <ListPanel
                                    WidthSizePolicy=""StretchToParent""
                                    HeightSizePolicy=""StretchToParent""
                                    StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                                  <Children>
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
                                           TextureProviderName=""@TextureProviderName""
                                           DataSource=""{Visual}""
                                           ImageId=""@Id""
                                           AdditionalArgs=""@AdditionalArgs""
                                           DoNotAcceptEvents=""true""/>
                                     </Children>
                                   </Widget>

                                    <TextWidget
                                        WidthSizePolicy=""StretchToParent""
                                        HeightSizePolicy=""CoverChildren""
                                        MaxHeight=""60""
                                        MarginLeft=""12""
                                        MarginRight=""12""
                                        VerticalAlignment=""Center""
                                        Brush=""Crafting.History.Tuple.Name""
                                        Text=""@Name""
                                        Brush.TextHorizontalAlignment=""Left"" />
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

            <!-- 垂直滚动条 -->
            <ScrollbarWidget
                Id=""VerticalScrollbar""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""StretchToParent""
                SuggestedWidth=""6""
                HorizontalAlignment=""Right""
                VerticalAlignment=""Center""
                MarginRight=""8""
                MarginTop=""15""
                MarginBottom=""15""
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

        <!-- 左上角删除按钮 -->
        <ButtonWidget
            WidthSizePolicy=""Fixed""
            HeightSizePolicy=""Fixed""
            SuggestedWidth=""80""
            SuggestedHeight=""36""
            HorizontalAlignment=""Left""
            VerticalAlignment=""Top""
            MarginLeft=""20""
            MarginTop=""18""
            Brush=""ButtonBrush3""
            Command.Click=""ExecuteDeleteSelectedRecipe""
            IsEnabled=""@HasSelectedRecipe""
            DoNotPassEventsToChildren=""true"">
          <Children>
            <TextWidget
                WidthSizePolicy=""StretchToParent""
                HeightSizePolicy=""StretchToParent""
                Text=""BTN_DELETE""
                Brush=""Crafting.History.Control.Button.Text"" />
          </Children>
        </ButtonWidget>

        <!-- 右上角关闭按钮 -->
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
            Command.Click=""ExecuteCloseRecipePopup""
            DoNotPassEventsToChildren=""true"" />

        <!-- 底部操作按钮栏 -->
        <ListPanel
            WidthSizePolicy=""StretchToParent""
            HeightSizePolicy=""CoverChildren""
            StackLayout.LayoutMethod=""HorizontalSpaced""
            VerticalAlignment=""Bottom""
            MarginBottom=""28""
            MarginLeft=""20""
            MarginRight=""20"">
          <Children>
            <ButtonWidget
                DoNotPassEventsToChildren=""true""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""Fixed""
                SuggestedWidth=""110""
                SuggestedHeight=""40""
                Brush=""ButtonBrush1""
                Command.Click=""ExecuteLoadSelectedRecipe""
                IsEnabled=""@HasSelectedRecipe"">
              <Children>
                <TextWidget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    Text=""BTN_LOAD""
                    Brush=""Crafting.History.Control.Button.Text"" />
              </Children>
            </ButtonWidget>

            <ButtonWidget
                DoNotPassEventsToChildren=""true""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""Fixed""
                SuggestedWidth=""110""
                SuggestedHeight=""40""
                Brush=""ButtonBrush2""
                Command.Click=""ExecuteRenameSelectedRecipe""
                IsEnabled=""@HasSelectedRecipe"">
              <Children>
                <TextWidget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    Text=""BTN_RENAME""
                    Brush=""Crafting.History.Control.Button.Text"" />
              </Children>
            </ButtonWidget>

            <ButtonWidget
                DoNotPassEventsToChildren=""true""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""Fixed""
                SuggestedWidth=""110""
                SuggestedHeight=""40""
                Brush=""ButtonBrush2""
                Command.Click=""ExecuteImportRecipes"">
              <Children>
                <TextWidget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    Text=""BTN_IMPORT""
                    Brush=""Crafting.History.Control.Button.Text"" />
              </Children>
            </ButtonWidget>

            <ButtonWidget
                DoNotPassEventsToChildren=""true""
                WidthSizePolicy=""Fixed""
                HeightSizePolicy=""Fixed""
                SuggestedWidth=""110""
                SuggestedHeight=""40""
                Brush=""ButtonBrush3""
                Command.Click=""ExecuteExportSelectedRecipe""
                IsEnabled=""@HasSelectedRecipe"">
              <Children>
                <TextWidget
                    WidthSizePolicy=""StretchToParent""
                    HeightSizePolicy=""StretchToParent""
                    Text=""BTN_EXPORT""
                    Brush=""Crafting.History.Control.Button.Text"" />
              </Children>
            </ButtonWidget>
          </Children>
        </ListPanel>

        <!-- 木质边框 -->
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
                xml = xml.Replace("PANEL_TITLE", ModText.UI_RecipePanelTitle);
                xml = xml.Replace("BTN_DELETE", ModText.Common_Delete);
                xml = xml.Replace("BTN_LOAD", ModText.Common_Load);
                xml = xml.Replace("BTN_RENAME", ModText.Common_Rename);
                xml = xml.Replace("BTN_IMPORT", ModText.Common_Import);
                xml = xml.Replace("BTN_EXPORT", ModText.Common_Export);
                doc.LoadXml(xml);
                return doc;
            }
        }
    }

    /// <summary>
    /// 主按钮区改为垂直从上到下布局：让插入的“自动完成订单 / 保存当前配方”按钮与原生主按钮竖直排列，
    /// 避免横向挤压（稳定版配套补丁，合并重构时丢失，本次恢复）。
    /// </summary>
    [PrefabExtension("Crafting", "descendant::Widget[@Id='MainActionParent']")]
    internal sealed class MainActionParentVerticalPatch : PrefabExtensionSetAttributePatch
    {
        public override List<Attribute> Attributes => new List<Attribute>
        {
            new Attribute("StackLayout.LayoutMethod", "VerticalTopToBottom")
        };
    }
}