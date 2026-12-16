using TMPro;
using TransitEmpire.Procedural;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Typography and colour tokens for the whole UI ("Dusk Atlas"): cold ink panels, pale
    /// moonlit text and a single warm lantern accent for money and calls to action. Fonts are
    /// built at runtime from the bundled Barlow TTFs (SIL OFL) as dynamic TextMeshPro font assets,
    /// so no editor-time font baking is required.
    /// </summary>
    public static class UiTheme
    {
        public static TMP_FontAsset Regular { get; private set; }
        public static TMP_FontAsset Medium { get; private set; }
        public static TMP_FontAsset SemiBold { get; private set; }
        public static TMP_FontAsset Bold { get; private set; }
        public static TMP_FontAsset Condensed { get; private set; }
        public static TMP_FontAsset CondensedBold { get; private set; }

        public static readonly Color Panel = Palette.Panel.ToColor();
        public static readonly Color PanelRaised = Palette.PanelRaised.ToColor();
        public static readonly Color Hairline = Palette.Hairline.ToColor();
        public static readonly Color Text = Palette.TextPrimary.ToColor();
        public static readonly Color TextSecondary = Palette.TextSecondary.ToColor();
        public static readonly Color TextMuted = Palette.TextMuted.ToColor();
        public static readonly Color Accent = Palette.Lantern.ToColor();
        public static readonly Color AccentDeep = Palette.LanternDeep.ToColor();
        public static readonly Color Positive = Palette.Positive.ToColor();
        public static readonly Color Negative = Palette.Negative.ToColor();
        public static readonly Color Moonlight = Palette.Moonlight.ToColor();
        public static readonly Color Ink = Palette.Ink.ToColor();
        public static readonly Color Scrim = new Color(0.02f, 0.035f, 0.05f, 0.72f);

        public static bool Ready => Regular != null;

        public static void Initialize()
        {
            if (Ready) return;
            Regular = Load("Barlow-Regular");
            Medium = Load("Barlow-Medium") ?? Regular;
            SemiBold = Load("Barlow-SemiBold") ?? Medium;
            Bold = Load("Barlow-Bold") ?? SemiBold;
            Condensed = Load("BarlowCondensed-SemiBold") ?? SemiBold;
            CondensedBold = Load("BarlowCondensed-Bold") ?? Bold;

            // Fallback chain so any glyph missing from one weight is found in another.
            foreach (TMP_FontAsset f in new[] { Medium, SemiBold, Bold, Condensed, CondensedBold })
            {
                if (f == null || f == Regular) continue;
                if (f.fallbackFontAssetTable == null) f.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                if (!f.fallbackFontAssetTable.Contains(Regular)) f.fallbackFontAssetTable.Add(Regular);
            }
        }

        private static TMP_FontAsset Load(string name)
        {
            Font font = Resources.Load<Font>("Fonts/" + name);
            TMP_FontAsset asset = null;
            if (font != null)
            {
                try
                {
                    // Dynamic SDF atlas; needs the TMP distance-field shader (TMP Essential Resources).
                    asset = TMP_FontAsset.CreateFontAsset(font, 72, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[TransitEmpire] Could not create font asset for {name}: {e.Message}");
                }
            }
            if (asset == null || asset.material == null)
            {
                if (asset == null) Debug.LogWarning($"[TransitEmpire] Falling back to TMP default font for {name}. Run Transit Empire > Setup Project to import TMP Essentials.");
                if (asset == null || asset.material == null)
                {
                    try { asset = TMP_Settings.defaultFontAsset; }
                    catch (System.Exception) { asset = null; } // TMP Settings asset not imported yet
                }
            }
            if (asset != null) asset.name = name;
            return asset;
        }

        public static TMP_FontAsset Font(FontWeight weight)
        {
            switch (weight)
            {
                case FontWeight.Medium: return Medium;
                case FontWeight.SemiBold: return SemiBold;
                case FontWeight.Bold: return Bold;
                default: return Regular;
            }
        }
    }
}
