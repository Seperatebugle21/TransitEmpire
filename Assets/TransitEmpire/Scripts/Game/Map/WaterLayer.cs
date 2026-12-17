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
        private readonly System.Collections.Generic.Dictionary<int, SpriteRenderer> _renderers = new System.Collections.Generic.Dictionary<int, SpriteRenderer>();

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

        /// <summary>Builds the glints for one country of the atlas (no-op when already built).</summary>
        public IEnumerator Build(SpriteFactory sprites, WorldMap world, int width, int regionId = 0)
        {
            if (_material == null || regionId < 0 || regionId >= world.Regions.Count || _renderers.ContainsKey(regionId)) yield break;
            _renderers[regionId] = null;
            Region r = world.Regions[regionId];
            float w = r.MaxX - r.MinX, h = r.MaxY - r.MinY;
            byte[] rgba = null;
            int height = 0;
            Task task = Task.Run(() =>
            {
                Procedural.Image img = LightSprites.SeaMask(world, r.MinX, r.MinY, w, h, width);
                height = img.Height;
                rgba = img.ToRgba32();
            });
            while (!task.IsCompleted) yield return null;
            if (task.Exception != null) { Debug.LogException(task.Exception); yield break; }

            Texture2D tex = sprites.ToTexture(rgba, width, height, "sea_mask_" + regionId, FilterMode.Bilinear, TextureWrapMode.Clamp);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, width, height), Vector2.zero, width / w, 0, SpriteMeshType.FullRect);
            SpriteRenderer sr = MapUtil.CreateSprite("Glints " + r.Name, _root, sprite, MapSorting.Water, Color.white);
            sr.transform.position = new Vector3(r.MinX, r.MinY, 0f);
            sr.sharedMaterial = _material;
            _renderers[regionId] = sr;
        }

        public void UpdateView(CameraController cam, float night)
        {
            if (_material == null || _renderers.Count == 0) return;
            float zoom = Mathf.InverseLerp(0.95f, 0.35f, cam.ZoomT);
            // Glints are painted at country scale: let them fade away in the deepest zoom.
            float strength = Mathf.Lerp(0.28f, 0.85f, night) * Mathf.Lerp(0.35f, 1f, zoom) * (1f - cam.DeepZoomT * 0.7f);
            bool on = strength > 0.02f;
            foreach (SpriteRenderer r in _renderers.Values)
                if (r != null && r.enabled != on) r.enabled = on;
            _material.SetFloat(StrengthId, strength);
            _material.SetColor(ColorId, Color.Lerp(DayGlint, NightGlint, night));
        }
    }
}
