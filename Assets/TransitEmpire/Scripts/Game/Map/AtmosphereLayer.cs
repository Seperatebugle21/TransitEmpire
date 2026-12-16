using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The mood of the map: an abyssal backdrop beyond the coasts, drifting clouds on a higher
    /// parallax plane (the subtle 2.5D depth), slow lantern motes near the ground when zoomed in,
    /// a cold night tint driven by the game clock, and a vignette that frames the screen.
    /// </summary>
    public sealed class AtmosphereLayer
    {
        private sealed class Cloud
        {
            public SpriteRenderer Renderer;
            public Vector2 Anchor;
            public float Speed, Depth, Alpha;
        }

        private sealed class Mote
        {
            public SpriteRenderer Renderer;
            public Vector2 Viewport;
            public Vector2 Drift;
            public float Phase, Size;
        }

        private readonly Transform _root;
        private readonly WorldMap _world;
        private readonly Cloud[] _clouds;
        private readonly Mote[] _motes;
        private readonly SpriteRenderer _grain, _night, _vignette, _backdrop;
        private readonly System.Random _random;

        private static readonly Color NightColor = Conversions.Hex("#03070D");

        public AtmosphereLayer(Transform parent, SpriteFactory sprites, WorldMap world, bool lowPower)
        {
            _root = new GameObject("Atmosphere").transform;
            _root.SetParent(parent, false);
            _world = world;
            _random = new System.Random(world.Seed);

            Sprite backdrop = sprites.Get("map_backdrop", () => AtmosphereTextures.Backdrop(256, world.Seed), 100f);
            _backdrop = MapUtil.CreateSprite("Backdrop", _root, backdrop, MapSorting.Backdrop, Color.white);
            _backdrop.transform.position = new Vector3(world.Width * 0.5f, world.Height * 0.5f, 0f);
            _backdrop.transform.localScale = new Vector3(world.Width * 3f / 2.56f, world.Height * 3f / 2.56f, 1f);

            Sprite grain = sprites.Get("map_grain", () => SpriteLibrary.Grain(256, world.Seed), 100f, default, FilterMode.Bilinear, TextureWrapMode.Repeat);
            _grain = MapUtil.CreateSprite("Grain", _root, grain, MapSorting.Grain, new Color(1f, 1f, 1f, 0f));
            _grain.drawMode = SpriteDrawMode.Tiled;
            _grain.tileMode = SpriteTileMode.Continuous;
            // Each tile covers 64 km so the grain adds texture when the terrain is magnified.
            _grain.transform.localScale = Vector3.one * (64f / 2.56f);
            _grain.size = new Vector2(world.Width, world.Height) / (64f / 2.56f);
            _grain.transform.position = new Vector3(world.Width * 0.5f, world.Height * 0.5f, 0f);

            int cloudCount = lowPower ? 5 : 9;
            _clouds = new Cloud[cloudCount];
            for (int i = 0; i < cloudCount; i++)
            {
                Sprite cs = sprites.Get("map_cloud_" + (i % 4), () => AtmosphereTextures.Cloud(512, 256, world.Seed + i % 4), 100f);
                var c = new Cloud
                {
                    Renderer = MapUtil.CreateSprite("Cloud", _root, cs, MapSorting.Clouds, new Color(1f, 1f, 1f, 0f)),
                    Anchor = new Vector2((float)_random.NextDouble() * world.Width, (float)_random.NextDouble() * world.Height),
                    Speed = 6f + (float)_random.NextDouble() * 8f,
                    Depth = 0.12f + (float)_random.NextDouble() * 0.18f,
                    Alpha = 0.18f + (float)_random.NextDouble() * 0.2f,
                };
                float scale = (900f + (float)_random.NextDouble() * 900f) / 5.12f;
                c.Renderer.transform.localScale = new Vector3(scale, scale * 0.8f, 1f);
                _clouds[i] = c;
            }

            int moteCount = lowPower ? 12 : 26;
            _motes = new Mote[moteCount];
            for (int i = 0; i < moteCount; i++)
            {
                _motes[i] = new Mote
                {
                    Renderer = MapUtil.CreateSprite("Mote", _root, sprites.Mote, MapSorting.Motes, Palette.Lantern.ToColor().WithAlpha(0f)),
                    Viewport = new Vector2((float)_random.NextDouble(), (float)_random.NextDouble()),
                    Drift = new Vector2((float)_random.NextDouble() - 0.5f, (float)_random.NextDouble() * 0.6f + 0.2f) * 0.012f,
                    Phase = (float)_random.NextDouble() * 10f,
                    Size = 3f + (float)_random.NextDouble() * 5f,
                };
            }

            _night = MapUtil.CreateSprite("Night", _root, sprites.Get("fx_white", () => new Procedural.Image(4, 4, Rgba.White), 4f), MapSorting.NightTint, NightColor.WithAlpha(0f));
            _vignette = MapUtil.CreateSprite("Vignette", _root, sprites.Vignette, MapSorting.Vignette, new Color(1f, 1f, 1f, 0.85f));
        }

        public void UpdateView(CameraController cam, float night, float dt)
        {
            Vector2 camPos = cam.Position;
            float h = cam.Size * 2f, w = h * cam.Cam.aspect;
            float zoomT = cam.ZoomT;

            // Screen-attached overlays.
            _night.transform.position = new Vector3(camPos.x, camPos.y, 0f);
            _night.transform.localScale = new Vector3(w * 1.1f, h * 1.1f, 1f); // fx_white is 1 unit at ppu 4
            _night.color = NightColor.WithAlpha(night * 0.38f);
            _vignette.transform.position = _night.transform.position;
            _vignette.transform.localScale = new Vector3(w / 2.56f, h / 2.56f, 1f);

            _grain.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.22f, 0f, zoomT * 1.6f));

            // Clouds live on a plane above the map: they shift against the camera (parallax),
            // drift with the wind and fade out as you zoom in through them.
            float cloudAlpha = Mathf.InverseLerp(0.25f, 0.65f, zoomT);
            Vector2 center = new Vector2(_world.Width, _world.Height) * 0.5f;
            foreach (Cloud c in _clouds)
            {
                c.Anchor.x += c.Speed * dt;
                if (c.Anchor.x > _world.Width + 900f) c.Anchor.x = -900f;
                Vector2 p = c.Anchor - (camPos - center) * c.Depth;
                c.Renderer.transform.position = new Vector3(p.x, p.y, 0f);
                c.Renderer.color = new Color(0.78f, 0.86f, 0.92f, c.Alpha * cloudAlpha * (1f - night * 0.4f));
            }

            // Motes: viewport-anchored, only near the ground.
            float moteAlpha = Mathf.InverseLerp(0.45f, 0.1f, zoomT) * (0.35f + night * 0.65f);
            float upp = h / Mathf.Max(1, Screen.height);
            for (int i = 0; i < _motes.Length; i++)
            {
                Mote m = _motes[i];
                m.Viewport += m.Drift * dt;
                if (m.Viewport.y > 1.05f) { m.Viewport.y = -0.05f; m.Viewport.x = (float)_random.NextDouble(); }
                if (m.Viewport.x < -0.05f) m.Viewport.x = 1.05f;
                if (m.Viewport.x > 1.05f) m.Viewport.x = -0.05f;
                m.Phase += dt;
                float flicker = 0.5f + 0.5f * Mathf.Sin(m.Phase * 1.3f + i);
                bool on = moteAlpha > 0.01f;
                if (m.Renderer.enabled != on) m.Renderer.enabled = on;
                if (!on) continue;
                m.Renderer.transform.position = new Vector3(camPos.x + (m.Viewport.x - 0.5f) * w, camPos.y + (m.Viewport.y - 0.5f) * h, 0f);
                m.Renderer.transform.localScale = Vector3.one * (upp * m.Size * MapUtil.ScreenScale / 0.32f);
                m.Renderer.color = Palette.Lantern.ToColor().WithAlpha(moteAlpha * flicker * 0.7f);
            }
        }

        public void SetVisible(bool visible) => _root.gameObject.SetActive(visible);
    }
}
