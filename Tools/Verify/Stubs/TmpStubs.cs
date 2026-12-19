// Signature stubs for TextMeshPro (in com.unity.ugui 2.x), restricted to the members used.
#pragma warning disable
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace TMPro
{
    public enum TextAlignmentOptions
    {
        TopLeft = 257, Top = 258, TopRight = 260, Left = 513, Center = 514, Right = 516,
        BottomLeft = 1025, Bottom = 1026, BottomRight = 1028,
    }
    public enum TextWrappingModes { NoWrap = 0, Normal = 1, PreserveWhitespace = 2, PreserveWhitespaceNoWrap = 3 }
    public enum TextOverflowModes { Overflow = 0, Ellipsis = 1, Masking = 2, Truncate = 3, ScrollRect = 4, Page = 5, Linked = 6 }
    [System.Flags] public enum FontStyles { Normal = 0, Bold = 1, Italic = 2, Underline = 4, LowerCase = 8, UpperCase = 16, SmallCaps = 32 }
    public enum AtlasPopulationMode { Static = 0, Dynamic = 1, DynamicOS = 2 }

    public abstract class TMP_Asset : ScriptableObject
    {
        public Material material;
    }
    public class TMP_FontAsset : TMP_Asset
    {
        public List<TMP_FontAsset> fallbackFontAssetTable { get; set; }
        public static TMP_FontAsset CreateFontAsset(Font font) => null;
        public static TMP_FontAsset CreateFontAsset(Font font, int samplingPointSize, int atlasPadding, GlyphRenderMode renderMode, int atlasWidth, int atlasHeight,
            AtlasPopulationMode atlasPopulationMode = AtlasPopulationMode.Dynamic, bool enableMultiAtlasSupport = true) => null;
    }
    public class TMP_Settings : ScriptableObject
    {
        public static TMP_FontAsset defaultFontAsset => null;
    }
    public static class ShaderUtilities
    {
        public static readonly int ID_FaceDilate = 0;
        public static readonly int ID_OutlineWidth = 0;
        public static readonly int ID_OutlineColor = 0;
        public static readonly string Keyword_Outline = "OUTLINE_ON";
    }

    public abstract class TMP_Text : UnityEngine.UI.MaskableGraphic
    {
        public virtual string text { get; set; }
        public TMP_FontAsset font { get; set; }
        public virtual Material fontSharedMaterial { get; set; }
        public float fontSize { get; set; }
        public float fontSizeMin { get; set; }
        public float fontSizeMax { get; set; }
        public bool enableAutoSizing { get; set; }
        public FontStyles fontStyle { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public float characterSpacing { get; set; }
        public float lineSpacing { get; set; }
        public int maxVisibleCharacters { get; set; }
        public TextWrappingModes textWrappingMode { get; set; }
        public TextOverflowModes overflowMode { get; set; }
        public float alpha { get; set; }
        public Color32 outlineColor { get; set; }
        public float outlineWidth { get; set; }
    }
    public class TextMeshProUGUI : TMP_Text { }
    public class TextMeshPro : TMP_Text
    {
        public int sortingOrder { get; set; }
        public int sortingLayerID { get; set; }
    }
}
