using TMPro;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>Small helpers shared by the world-map layers.</summary>
    public static class MapUtil
    {
        /// <summary>Scale factor that makes UI-like elements keep a constant on-screen size.</summary>
        public static float ScreenScale => Mathf.Max(0.5f, Screen.height / 1080f);

        public static SpriteRenderer CreateSprite(string name, Transform parent, Sprite sprite, int order, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = MaterialLibrary.Sprite;
            sr.sortingOrder = order;
            sr.color = color;
            return sr;
        }

        public static TextMeshPro CreateLabel(string name, Transform parent, TMP_FontAsset font, int order, float fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshPro>();
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            tmp.sortingOrder = order;
            tmp.rectTransform.sizeDelta = new Vector2(40f, 4f);
            return tmp;
        }

        private static readonly System.Collections.Generic.Dictionary<TMP_FontAsset, Material> Outlined =
            new System.Collections.Generic.Dictionary<TMP_FontAsset, Material>();

        /// <summary>
        /// One shared outlined material per font for world labels. Setting outline properties on
        /// each label would silently create a material instance per label and break batching.
        /// </summary>
        public static Material OutlinedMaterial(TMP_FontAsset font)
        {
            if (font == null || font.material == null) return null;
            if (Outlined.TryGetValue(font, out Material m)) return m;
            m = new Material(font.material) { name = font.name + " Outlined" };
            if (m.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                m.EnableKeyword(ShaderUtilities.Keyword_Outline);
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                m.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.02f, 0.035f, 0.06f, 0.85f));
                m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);
            }
            Outlined[font] = m;
            return m;
        }

        public static float Angle(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
    }
}
