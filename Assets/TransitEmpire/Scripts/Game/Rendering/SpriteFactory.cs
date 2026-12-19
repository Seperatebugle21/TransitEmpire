using System;
using System.Collections.Generic;
using TransitEmpire.Procedural;
using UnityEngine;
using Image = TransitEmpire.Procedural.Image;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Turns procedural <see cref="Image"/>s into cached Unity textures and sprites.
    /// Every sprite is requested by a key; if a texture with the same key exists in
    /// Resources/ArtOverrides (for example a hand-painted "icon_coin.png"), it is used instead of
    /// the generated one. That is the drop-in path for replacing procedural art with commissioned art.
    /// </summary>
    public sealed class SpriteFactory
    {
        public const string OverrideFolder = "ArtOverrides/";

        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private readonly List<Texture2D> _owned = new List<Texture2D>();

        /// <summary>Pixels per unit for UI sprites; UI sprites are authored at 2x for retina screens.</summary>
        public const float UiPixelsPerUnit = 200f;

        public Sprite Get(string key, Func<Image> generate, float pixelsPerUnit = 100f, Vector4 border = default,
            FilterMode filter = FilterMode.Bilinear, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            if (_sprites.TryGetValue(key, out Sprite cached)) return cached;
            Texture2D tex = Resources.Load<Texture2D>(OverrideFolder + key);
            if (tex == null)
            {
                tex = ToTexture(generate(), key, filter, wrap);
            }
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0,
                SpriteMeshType.FullRect, border);
            sprite.name = key;
            _sprites[key] = sprite;
            return sprite;
        }

        public Texture2D ToTexture(Image img, string name, FilterMode filter = FilterMode.Bilinear, TextureWrapMode wrap = TextureWrapMode.Clamp, bool mipmaps = false)
        {
            var tex = new Texture2D(img.Width, img.Height, TextureFormat.RGBA32, mipmaps, false)
            {
                name = name,
                filterMode = filter,
                wrapMode = wrap,
                anisoLevel = 0,
            };
            tex.SetPixelData(img.ToRgba32(), 0);
            // Upload and drop the CPU copy to save memory.
            tex.Apply(mipmaps, true);
            _owned.Add(tex);
            return tex;
        }

        /// <summary>Uploads pre-encoded RGBA32 bytes (prepared on a worker thread) to a new texture.</summary>
        public Texture2D ToTexture(byte[] rgba, int width, int height, string name, FilterMode filter = FilterMode.Bilinear,
            TextureWrapMode wrap = TextureWrapMode.Clamp, bool mipmaps = false)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps, false)
            {
                name = name,
                filterMode = filter,
                wrapMode = wrap,
            };
            tex.SetPixelData(rgba, 0);
            tex.Apply(mipmaps, true);
            _owned.Add(tex);
            return tex;
        }

        /// <summary>Uploads RGB24 bytes (opaque terrain). Keep it readable to refill pooled tiles later.</summary>
        public Texture2D ToTextureRgb24(byte[] rgb, int width, int height, string name, FilterMode filter = FilterMode.Bilinear,
            bool mipmaps = false, bool keepReadable = false)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGB24, mipmaps, false)
            {
                name = name,
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
            };
            tex.SetPixelData(rgb, 0);
            tex.Apply(mipmaps, !keepReadable);
            _owned.Add(tex);
            return tex;
        }

        public void Release(Texture2D tex)
        {
            if (tex == null) return;
            _owned.Remove(tex);
            UnityEngine.Object.Destroy(tex);
        }

        /// <summary>Destroys every texture and sprite this factory created (used by "New World").</summary>
        public void ReleaseAll()
        {
            foreach (Sprite s in _sprites.Values) if (s != null) UnityEngine.Object.Destroy(s);
            foreach (Texture2D t in _owned) if (t != null) UnityEngine.Object.Destroy(t);
            _sprites.Clear();
            _owned.Clear();
        }

        // ------------------------------------------------------------------ common sprites

        public Sprite Icon(string id) => Get("icon_" + id, () => SpriteLibrary.Icon(id, 96), UiPixelsPerUnit);

        public Sprite Rounded => Get("ui_rounded", () => SpriteLibrary.RoundedFill(96, 30f), UiPixelsPerUnit, new Vector4(32, 32, 32, 32));
        public Sprite RoundedSmall => Get("ui_rounded_small", () => SpriteLibrary.RoundedFill(48, 14f), UiPixelsPerUnit, new Vector4(16, 16, 16, 16));
        public Sprite Outline => Get("ui_outline", () => SpriteLibrary.RoundedOutline(96, 30f, 2f), UiPixelsPerUnit, new Vector4(32, 32, 32, 32));
        public Sprite OutlineSmall => Get("ui_outline_small", () => SpriteLibrary.RoundedOutline(48, 14f, 2f), UiPixelsPerUnit, new Vector4(16, 16, 16, 16));
        public Sprite Shadow => Get("ui_shadow", () => SpriteLibrary.SoftShadow(160, 30f, 40), UiPixelsPerUnit, new Vector4(72, 72, 72, 72));
        public Sprite Sheen => Get("ui_sheen", () => SpriteLibrary.Sheen(96, 30f), UiPixelsPerUnit, new Vector4(32, 32, 32, 32));
        public Sprite Pill => Get("ui_pill", () => SpriteLibrary.Circle(96), UiPixelsPerUnit, new Vector4(47, 47, 47, 47));
        public Sprite PillOutline => Get("ui_pill_outline", () => SpriteLibrary.RingSprite(96, 2f), UiPixelsPerUnit, new Vector4(47, 47, 47, 47));
        public Sprite Circle => Get("ui_circle", () => SpriteLibrary.Circle(128), UiPixelsPerUnit);
        public Sprite Ring => Get("ui_ring", () => SpriteLibrary.RingSprite(128, 3f), UiPixelsPerUnit);
        public Sprite GradientUp => Get("ui_gradient", () => SpriteLibrary.GradientVertical(128), UiPixelsPerUnit);
        public Sprite LineFade => Get("ui_linefade", () => SpriteLibrary.LineFade(256), UiPixelsPerUnit);
        public Sprite Glow => Get("fx_glow", () => AtmosphereTextures.SoftGlow(128), 100f);
        public Sprite Vignette => Get("fx_vignette", () => AtmosphereTextures.Vignette(256), 100f);
        public Sprite Mote => Get("fx_mote", () => AtmosphereTextures.Mote(32), 100f);
        public Sprite TrainDot => Get("map_train_dot", () => SpriteLibrary.TrainDot(48), 100f);
        public Sprite Locomotive => Get("map_locomotive", () => SpriteLibrary.Locomotive(96, 32), 100f);
        public Sprite Carriage => Get("map_carriage", () => SpriteLibrary.CarriageTop(80, 32), 100f);
        public Sprite SelectionRing => Get("map_selection", () => SpriteLibrary.SelectionRing(256), 100f);
        public Sprite PulseRing => Get("map_pulse", () => SpriteLibrary.PulseRing(256), 100f);

        // Light and life (additive light shapes are white; tint them).
        public Sprite HeadlightCone => Get("fx_headlight", () => LightSprites.HeadlightCone(256, 128), 100f);
        public Sprite LightPool => Get("fx_lightpool", () => LightSprites.LightPool(128), 100f);
        public Sprite LightShaft => Get("fx_lightshaft", () => LightSprites.LightShaft(128, 512), 100f);
        public Sprite Ferry => Get("map_ferry", () => LightSprites.Ferry(96, 40), 100f);
        public Sprite Boat(int variant) => Get("map_boat_" + variant, () => LightSprites.Boat(variant, 64, 24), 100f);
        public Sprite Wake => Get("map_wake", () => LightSprites.Wake(128, 48), 100f);
        public Sprite Bird(int frame) => Get("fx_bird_" + frame, () => LightSprites.Bird(32, frame), 100f);
        public Sprite RainStreak => Get("fx_rain", () => LightSprites.RainStreak(4, 48), 100f);
        public Sprite Flake => Get("fx_flake", () => LightSprites.Flake(16), 100f);
        public Sprite Puff(int variant) => Get("fx_puff_" + variant, () => LightSprites.Puff(64, 31 + variant), 100f);
        public Sprite CityLights(int variant) => Get("fx_citylights_" + variant, () => LightSprites.CityLights(128, 71 + variant), 100f);
        public Sprite Twinkle => Get("fx_twinkle", () => LightSprites.Twinkle(32), 100f);

        public Sprite StationMarker(string glyph, string color) =>
            Get("map_station_" + glyph + "_" + color.TrimStart('#'), () => SpriteLibrary.StationMarker(glyph, Rgba.Hex(color), 160), 100f);
    }
}
