using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using MCM.Abstractions.Base.Global;

namespace SmithMod
{
    /// <summary>
    /// 恢复文件：合并 Prefab 扩展时漏掉的“配件尺寸滑块范围扩展”。
    /// Replace 锻造配件网格的原生 SliderWidget，按 MCM 设置放大/放开尺寸范围，
    /// 绑定路径 *SizeBinding 沿用原生（Replace 后仍由原生 WeaponDesignVM 驱动）。
    /// </summary>
    [PrefabExtension("CraftingPieceGrid", "descendant::SliderWidget")]
    internal sealed class UnlockPartScaleSliderPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Replace;

        [PrefabExtensionXmlDocument(false)]
        public XmlDocument SliderContent
        {
            get
            {
                int min = -10;
                int max = 10;
                SmithModSettings settings = GlobalSettings<SmithModSettings>.Instance;
                if (settings != null && settings.UnlockPartScaleLimit && settings.PartScaleMultiplier > 1)
                {
                    max = (settings.PartScaleMultiplier - 1) * 100;
                    min = settings.AllowShrinkToZero ? -100 : -10;
                }

                XmlDocument doc = new XmlDocument();
                string xml = $@"
<SliderWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""338"" SuggestedHeight=""42"" VerticalAlignment=""Center"" HorizontalAlignment=""Center"" Filler=""Filler"" Handle=""SliderHandle"" MaxValueInt=""{max}"" MinValueInt=""{min}"" ValueInt=""*SizeBinding"">
  <Children>
    <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""362"" SuggestedHeight=""38"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Sprite=""SPGeneral\SPOptions\standart_slider_canvas"" IsEnabled=""false"" />
    <Widget Id=""Filler"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""345"" SuggestedHeight=""35"" VerticalAlignment=""Center"" Sprite=""SPGeneral\SPOptions\standart_slider_fill"" ClipContents=""true"">
      <Children>
        <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""345"" SuggestedHeight=""35"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" Sprite=""SPGeneral\SPOptions\standart_slider_fill"" />
      </Children>
    </Widget>
    <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""400"" SuggestedHeight=""65"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Sprite=""SPGeneral\SPOptions\standart_slider_frame"" IsEnabled=""false"" />
    <ImageWidget Id=""SliderHandle"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""14"" SuggestedHeight=""38"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" Brush=""SPOptions.Slider.Handle"" DoNotAcceptEvents=""true"" GamepadNavigationIndex=""0""/>
  </Children>
</SliderWidget>";
                doc.LoadXml(xml);
                return doc;
            }
        }
    }
}
