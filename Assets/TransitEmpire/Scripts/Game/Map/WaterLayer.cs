using System.Collections;
using System.Threading.Tasks;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Light moving on open water: a sea mask over the painted ocean, rendered with the additive
    /// water shader so sparse glints drift with the swell. Pale and faint by day, moonlit and
    /// brighter at night; strongest when zoomed in. Silently absent if the shader is missing.
    /// </summary>
    public sealed class WaterLayer
    {
        private readonly Transform _root;
        private readonly Material _material;
        private SpriteRenderer _renderer;

        private static readonly Color DayGlint = Conversions.Hex("#B8CCD6");
        private static readonly Color NightGlint = Conversions.Hex("#9FB9D9");
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public WaterLayer(Transform parent, SpriteFactory sprites, WorldMap world)
        {
            _root = new GameObject("Water").transform;
            _root.SetParent(parent, false);
            Texture2D noise = sprites.ToTexture(AtmosphereTextures.MistTile(128, world.Seed + 77), "water_noise",
                FilterMode.Trilinear, TextureWrapMode.Repeat, true);
            _material = MaterialLibrary.CreateWater(noise);
            if (_material != null) _material.SetFloat("_Scale", 44f);
        }

        public IEnumerator Build(SpriteFactory sprites, WorldMap world, int width)
        {
            if (_material == null) yield break;
            byte[] rgba = null;
            int height = 0;
            Task task = Task.Run(() =>
            {
                Procedural.Image img = LightSprites.SeaMask(world, width);
                height = img.Height;
                rgba = img.ToRgba32();
            });
            while (!task.IsCompleted) yield return null;
            if (task.Exception != null) { Debug.LogException(task.Exception); yield break; }

            Texture2D tex = sprites.ToTexture(rgba, width, height, "sea_mask", FilterMode.Bilinear, TextureWrapMode.Clamp);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, width, height), Vector2.zero, width / world.Width, 0, SpriteMeshType.FullRect);
            _renderer = MapUtil.CreateSprite("Glints", _root, sprite, MapSorting.Water, Color.white);
            _renderer.sharedMaterial = _material;
        }

        public void UpdateView(CameraController cam, float night)
        {
            if (_renderer == null) return;
            float zoom = Mathf.InverseLerp(0.95f, 0.35f, cam.ZoomT);
            float strength = Mathf.Lerp(0.28f, 0.85f, night) * Mathf.Lerp(0.35f, 1f, zoom);
            bool on = strength > 0.02f;
            if (_renderer.enabled != on) _renderer.enabled = on;
            _material.SetFloat(StrengthId, strength);
            _material.SetColor(ColorId, Color.Lerp(DayGlint, NightGlint, night));
        }
    }
}
