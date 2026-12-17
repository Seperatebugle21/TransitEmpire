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
            public SpriteRenderer Renderer, Shadow;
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
        private readonly Bird[] _birds;
        private readonly Sprite[] _birdFrames;
        private Vector2 _flockPos, _flockVel;
        private float _flockAlpha, _flockCooldown = 4f;

        private sealed class Bird
        {
            public SpriteRenderer Renderer;
            public Vector2 Offset;
            public float Phase, Rate;
        }
        private readonly SpriteRenderer _grain, _night, _vignette, _backdrop;
        /// <summary>The opened part of the atlas: clouds and birds roam here.</summary>
        public Rect Area;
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
            _backdrop.transform.position = new Vector3(world.MinX + world.Width * 0.5f, world.MinY + world.Height * 0.5f, 0f);
            _backdrop.transform.localScale = new Vector3(world.Width * 1.8f / 2.56f, world.Height * 2.2f / 2.56f, 1f);
            Area = new Rect(0f, 0f, world.Regions.Count > 0 ? world.Regions[0].MaxX : world.Width, world.Regions.Count > 0 ? world.Regions[0].MaxY : world.Height);

            Sprite grain = sprites.Get("map_grain", () => SpriteLibrary.Grain(256, world.Seed), 100f, default, FilterMode.Bilinear, TextureWrapMode.Repeat);
            _grain = MapUtil.CreateSprite("Grain", _root, grain, MapSorting.Grain, new Color(1f, 1f, 1f, 0f));
            _grain.drawMode = SpriteDrawMode.Tiled;
            _grain.tileMode = SpriteTileMode.Continuous;
            // Each tile covers 64 km so the grain adds texture when the terrain is magnified.
            _grain.transform.localScale = Vector3.one * (64f / 2.56f);
            _grain.size = new Vector2(2.56f * 4f, 2.56f * 4f);

            int cloudCount = lowPower ? 5 : 9;
            _clouds = new Cloud[cloudCount];
            for (int i = 0; i < cloudCount; i++)
            {
                Sprite cs = sprites.Get("map_cloud_" + (i % 4), () => AtmosphereTextures.Cloud(512, 256, world.Seed + i % 4), 100f);
                var c = new Cloud
                {
                    Renderer = MapUtil.CreateSprite("Cloud", _root, cs, MapSorting.Clouds, new Color(1f, 1f, 1f, 0f)),
                    Anchor = new Vector2(Area.xMin + (float)_random.NextDouble() * Area.width, Area.yMin + (float)_random.NextDouble() * Area.height),
                    Speed = 6f + (float)_random.NextDouble() * 8f,
                    Depth = 0.12f + (float)_random.NextDouble() * 0.18f,
                    Alpha = 0.18f + (float)_random.NextDouble() * 0.2f,
                };
                float scale = (900f + (float)_random.NextDouble() * 900f) / 5.12f;
                c.Renderer.transform.localScale = new Vector3(scale, scale * 0.8f, 1f);
                // The cloud's shadow lies on the ground plane: no parallax, offset by the sun.
                c.Shadow = MapUtil.CreateSprite("Cloud Shadow", _root, cs, MapSorting.CloudShadows, new Color(0f, 0f, 0f, 0f));
                c.Shadow.transform.localScale = new Vector3(scale * 0.9f, scale * 0.72f, 1f);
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

            _birdFrames = new[] { sprites.Bird(0), sprites.Bird(1) };
            _birds = new Bird[lowPower ? 5 : 7];
            for (int i = 0; i < _birds.Length; i++)
            {
                // A loose V: each bird trails the leader, alternating sides.
                int rank = (i + 1) / 2;
                float side = i == 0 ? 0f : (i % 2 == 0 ? 1f : -1f);
                _birds[i] = new Bird
                {
                    Renderer = MapUtil.CreateSprite("Bird", _root, _birdFrames[0], MapSorting.Birds, new Color(1f, 1f, 1f, 0f)),
                    Offset = new Vector2(-rank * 1.1f + (float)_random.NextDouble() * 0.3f, side * rank * 0.9f),
                    Phase = (float)_random.NextDouble() * 2f,
                    Rate = 5.5f + (float)_random.NextDouble() * 1.5f,
                };
                _birds[i].Renderer.enabled = false;
            }

            _night = MapUtil.CreateSprite("Night", _root, sprites.Get("fx_white", () => new Procedural.Image(4, 4, Rgba.White), 4f), MapSorting.NightTint, NightColor.WithAlpha(0f));
            _vignette = MapUtil.CreateSprite("Vignette", _root, sprites.Vignette, MapSorting.Vignette, new Color(1f, 1f, 1f, 0.85f));
        }

        private static readonly Color DuskTint = Conversions.Hex("#40200F");

        public void UpdateView(CameraController cam, float night, float dt, float hour = 12f)
        {
            Vector2 camPos = cam.Position;
            float h = cam.Size * 2f, w = h * cam.Cam.aspect;
            float zoomT = cam.ZoomT;

            // Paper grain follows the camera, snapped to its 64 km tiles so it stays fixed to the ground.
            int tilesX = Mathf.Min(64, Mathf.CeilToInt(w / 64f) + 2), tilesY = Mathf.Min(64, Mathf.CeilToInt(h / 64f) + 2);
            var grainSize = new Vector2(tilesX * 2.56f, tilesY * 2.56f);
            if (_grain.size != grainSize) _grain.size = grainSize;
            _grain.transform.position = new Vector3(Mathf.Round(camPos.x / 64f) * 64f + (tilesX % 2) * 32f, Mathf.Round(camPos.y / 64f) * 64f + (tilesY % 2) * 32f, 0f);
            _grain.enabled = zoomT < 0.62f && cam.DeepZoomT < 0.98f && tilesX < 64;

            // Screen-attached overlays.
            _night.transform.position = new Vector3(camPos.x, camPos.y, 0f);
            _night.transform.localScale = new Vector3(w * 1.1f, h * 1.1f, 1f); // fx_white is 1 unit at ppu 4
            // Night is cold blue; sunrise and sunset warm the whole map for a while.
            float tw = StationAmbience.Twilight(hour, out _);
            _night.color = Color.Lerp(NightColor.WithAlpha(night * 0.38f), DuskTint.WithAlpha(0.22f), tw * 0.8f);
            _vignette.transform.position = _night.transform.position;
            _vignette.transform.localScale = new Vector3(w / 2.56f, h / 2.56f, 1f);

            _grain.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.22f, 0f, zoomT * 1.6f) * (1f - cam.DeepZoomT));

            // Clouds live on a plane above the map: they shift against the camera (parallax),
            // drift with the wind and fade out as you zoom in through them.
            float cloudAlpha = Mathf.InverseLerp(0.25f, 0.65f, zoomT);
            Vector2 center = Area.center;
            foreach (Cloud c in _clouds)
            {
                c.Anchor.x += c.Speed * dt;
                if (c.Anchor.x > Area.xMax + 900f) c.Anchor.x = Area.xMin - 900f;
                if (c.Anchor.y < Area.yMin - 900f || c.Anchor.y > Area.yMax + 900f)
                    c.Anchor.y = Area.yMin + (float)_random.NextDouble() * Area.height;
                Vector2 p = c.Anchor - (camPos - center) * c.Depth;
                c.Renderer.transform.position = new Vector3(p.x, p.y, 0f);
                c.Renderer.color = new Color(0.78f, 0.86f, 0.92f, c.Alpha * cloudAlpha * (1f - night * 0.4f));
                // Shadows read best close to the ground and vanish at night.
                float shadowA = c.Alpha * 0.55f * (1f - night) * Mathf.InverseLerp(0.02f, 0.25f, zoomT);
                c.Shadow.enabled = shadowA > 0.01f;
                if (c.Shadow.enabled)
                {
                    c.Shadow.transform.position = new Vector3(c.Anchor.x + 120f, c.Anchor.y - 160f, 0f);
                    c.Shadow.color = new Color(0.01f, 0.02f, 0.04f, shadowA);
                }
            }
            UpdateBirds(camPos, w, h, zoomT, night, dt);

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

        /// <summary>
        /// Now and then by day a small flock crosses the view near the ground, wings beating
        /// out of step, gliding between beats.
        /// </summary>
        private void UpdateBirds(Vector2 camPos, float w, float h, float zoomT, float night, float dt)
        {
            float upp = h / Mathf.Max(1, Screen.height);
            float px = upp * MapUtil.ScreenScale;
            bool allowed = zoomT < 0.4f && night < 0.55f;
            Rect view = new Rect(camPos.x - w * 0.5f, camPos.y - h * 0.5f, w, h);
            bool inView = view.Overlaps(new Rect(_flockPos.x - w * 0.1f, _flockPos.y - h * 0.1f, w * 0.2f, h * 0.2f));

            if (_flockAlpha <= 0f || !inView)
            {
                _flockAlpha = 0f;
                _flockCooldown -= dt;
                if (_flockCooldown <= 0f && allowed)
                {
                    _flockCooldown = 14f + (float)_random.NextDouble() * 20f;
                    // Enter from the left or right edge, heading across with a slight drift.
                    float dir = _random.NextDouble() < 0.5 ? 1f : -1f;
                    _flockPos = new Vector2(camPos.x - dir * w * 0.55f, camPos.y + ((float)_random.NextDouble() - 0.5f) * h * 0.6f);
                    _flockVel = new Vector2(dir, ((float)_random.NextDouble() - 0.5f) * 0.35f).normalized;
                    _flockAlpha = 0.01f;
                }
            }
            bool show = _flockAlpha > 0f && allowed;
            if (show)
            {
                _flockAlpha = Mathf.Min(1f, _flockAlpha + dt * 0.8f);
                _flockPos += _flockVel * (px * 70f * dt);
            }
            float spacing = px * 16f;
            float angle = MapUtil.Angle(_flockVel);
            Quaternion rot = Quaternion.Euler(0f, 0f, _flockVel.x < 0f ? angle - 180f : angle);
            Vector2 fwd = _flockVel, right = new Vector2(-_flockVel.y, _flockVel.x);
            float alpha = _flockAlpha * (1f - night * 1.6f) * Mathf.InverseLerp(0.4f, 0.3f, zoomT);
            foreach (Bird b in _birds)
            {
                bool on = show && alpha > 0.01f;
                if (b.Renderer.enabled != on) b.Renderer.enabled = on;
                if (!on) continue;
                b.Phase += dt;
                // Beat for a while, then glide: the cycle is a beat burst followed by a hold.
                float cycle = Mathf.Repeat(b.Phase, 3f);
                bool up = cycle < 1.6f ? Mathf.Sin(b.Phase * b.Rate * Mathf.PI) > 0f : true;
                b.Renderer.sprite = _birdFrames[up ? 0 : 1];
                Vector2 p = _flockPos + (fwd * b.Offset.x + right * b.Offset.y) * spacing;
                p.y += Mathf.Sin(b.Phase * 1.3f) * spacing * 0.15f;
                b.Renderer.transform.position = new Vector3(p.x, p.y, 0f);
                b.Renderer.transform.rotation = rot;
                b.Renderer.transform.localScale = new Vector3(_flockVel.x < 0f ? -1f : 1f, 1f, 1f) * (px * 15f / 0.32f);
                b.Renderer.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        public void SetVisible(bool visible) => _root.gameObject.SetActive(visible);
    }
}
