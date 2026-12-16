using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Local weather over the part of the world the camera looks at: slanted rain, drifting snow,
    /// dawn fog, a darker sky under heavy cloud and the odd lightning flash in a night storm.
    /// Driven by the deterministic <see cref="WeatherModel"/> at the camera centre, eased so a
    /// front rolls in rather than switching on. Precipitation shows only near the ground.
    /// </summary>
    public sealed class WeatherLayer
    {
        private struct Drop
        {
            public SpriteRenderer Renderer;
            public Vector2 Viewport;
            public float Speed, Length, Phase, Size;
        }

        private readonly Transform _root;
        private readonly Drop[] _rain, _snow;
        private readonly SpriteRenderer _fog, _gloom, _flash;
        private readonly System.Random _random = new System.Random(4711);

        private WeatherSample _current, _target;
        private float _sampleTimer, _flashAlpha, _flashTimer = 6f;
        private Vector2 _lastSampled = new Vector2(float.MinValue, 0f);

        /// <summary>Weather at the camera centre as currently displayed (eased).</summary>
        public WeatherSample Current => _current;

        private static readonly Color RainColor = Conversions.Hex("#A9BCCB");
        private static readonly Color FogColor = Conversions.Hex("#8A99A6");
        private static readonly Color GloomColor = Conversions.Hex("#0A1119");

        public WeatherLayer(Transform parent, SpriteFactory sprites, bool lowPower)
        {
            _root = new GameObject("Weather").transform;
            _root.SetParent(parent, false);
            Sprite white = sprites.Get("fx_white", () => new Procedural.Image(4, 4, Procedural.Rgba.White), 4f);
            _gloom = MapUtil.CreateSprite("Gloom", _root, white, MapSorting.Weather - 1, GloomColor.WithAlpha(0f));
            _fog = MapUtil.CreateSprite("Fog", _root, sprites.Glow, MapSorting.Weather, FogColor.WithAlpha(0f));
            _flash = MapUtil.CreateSprite("Flash", _root, white, MapSorting.Weather + 2, new Color(0.85f, 0.9f, 1f, 0f));
            _flash.sharedMaterial = MaterialLibrary.Glow;

            _rain = new Drop[lowPower ? 70 : 120];
            for (int i = 0; i < _rain.Length; i++)
            {
                _rain[i] = new Drop
                {
                    Renderer = MapUtil.CreateSprite("Rain", _root, sprites.RainStreak, MapSorting.Weather + 1, RainColor.WithAlpha(0f)),
                    Viewport = new Vector2(Next(), Next()),
                    Speed = 1.3f + Next() * 0.7f,
                    Length = 18f + Next() * 16f,
                };
                _rain[i].Renderer.enabled = false;
            }
            _snow = new Drop[lowPower ? 50 : 80];
            for (int i = 0; i < _snow.Length; i++)
            {
                _snow[i] = new Drop
                {
                    Renderer = MapUtil.CreateSprite("Snow", _root, sprites.Flake, MapSorting.Weather + 1, Color.white.WithAlpha(0f)),
                    Viewport = new Vector2(Next(), Next()),
                    Speed = 0.05f + Next() * 0.06f,
                    Phase = Next() * 10f,
                    Size = 3f + Next() * 5f,
                };
                _snow[i].Renderer.enabled = false;
            }
        }

        private float Next() => (float)_random.NextDouble();

        public void UpdateView(CameraController cam, GameSimulation sim, float night, float dt)
        {
            Vector2 camPos = cam.Position;
            float h = cam.Size * 2f, w = h * cam.Cam.aspect;
            float upp = h / Mathf.Max(1, Screen.height);
            float s = MapUtil.ScreenScale;

            // Resample a few times a second, or at once after a long pan.
            _sampleTimer -= dt;
            if (_sampleTimer <= 0f || (camPos - _lastSampled).sqrMagnitude > 250f * 250f)
            {
                _sampleTimer = 0.5f;
                _lastSampled = camPos;
                _target = sim.Weather.Sample(new Vec2(camPos.x, camPos.y), sim.Clock);
            }
            float k = 1f - Mathf.Exp(-dt * 0.6f);
            _current.Cloud = Mathf.Lerp(_current.Cloud, _target.Cloud, k);
            _current.Rain = Mathf.Lerp(_current.Rain, _target.Rain, k);
            _current.Snow = Mathf.Lerp(_current.Snow, _target.Snow, k);
            _current.Fog = Mathf.Lerp(_current.Fog, _target.Fog, k);

            Vector3 center = new Vector3(camPos.x, camPos.y, 0f);
            float near = Mathf.InverseLerp(0.6f, 0.25f, cam.ZoomT);

            _gloom.transform.position = center;
            _gloom.transform.localScale = new Vector3(w * 1.1f, h * 1.1f, 1f);
            _gloom.color = GloomColor.WithAlpha(_current.Cloud * 0.16f + _current.Precipitation * 0.12f);

            // Fog: one huge soft glow that breathes slowly, so the screen edges stay readable.
            float fogA = _current.Fog * Mathf.Lerp(0.25f, 0.55f, near) * (1f - night * 0.5f);
            _fog.enabled = fogA > 0.01f;
            if (_fog.enabled)
            {
                _fog.transform.position = center;
                _fog.transform.localScale = new Vector3(w * 1.6f / 1.28f, h * 1.6f / 1.28f, 1f);
                _fog.color = FogColor.WithAlpha(fogA * (0.85f + 0.15f * Mathf.Sin(Time.time * 0.3f)));
            }

            UpdateRain(center, w, h, upp * s, near, dt);
            UpdateSnow(center, w, h, upp * s, near, dt);
            UpdateLightning(center, w, h, night, dt);
        }

        private void UpdateRain(Vector3 c, float w, float h, float px, float near, float dt)
        {
            float intensity = _current.Rain * near;
            int active = Mathf.RoundToInt(_rain.Length * Mathf.Clamp01(intensity * 1.4f));
            const float slant = 0.22f;
            Quaternion rot = Quaternion.Euler(0f, 0f, Mathf.Atan(slant) * Mathf.Rad2Deg);
            for (int i = 0; i < _rain.Length; i++)
            {
                ref Drop d = ref _rain[i];
                bool on = i < active;
                if (d.Renderer.enabled != on) d.Renderer.enabled = on;
                if (!on) continue;
                d.Viewport.y -= d.Speed * dt;
                d.Viewport.x -= d.Speed * slant * dt * (h / Mathf.Max(1f, w));
                if (d.Viewport.y < -0.05f) { d.Viewport.y = 1.05f; d.Viewport.x = Next() * 1.2f; }
                if (d.Viewport.x < -0.05f) d.Viewport.x += 1.1f;
                d.Renderer.transform.position = new Vector3(c.x + (d.Viewport.x - 0.5f) * w, c.y + (d.Viewport.y - 0.5f) * h, 0f);
                d.Renderer.transform.rotation = rot;
                d.Renderer.transform.localScale = new Vector3(px * 1.4f / 0.04f, px * d.Length / 0.48f, 1f);
                d.Renderer.color = RainColor.WithAlpha(0.22f + 0.2f * intensity);
            }
        }

        private void UpdateSnow(Vector3 c, float w, float h, float px, float near, float dt)
        {
            float intensity = _current.Snow * near;
            int active = Mathf.RoundToInt(_snow.Length * Mathf.Clamp01(intensity * 1.4f));
            for (int i = 0; i < _snow.Length; i++)
            {
                ref Drop d = ref _snow[i];
                bool on = i < active;
                if (d.Renderer.enabled != on) d.Renderer.enabled = on;
                if (!on) continue;
                d.Phase += dt;
                d.Viewport.y -= d.Speed * dt;
                d.Viewport.x += Mathf.Sin(d.Phase * 0.9f + i) * 0.02f * dt;
                if (d.Viewport.y < -0.05f) { d.Viewport.y = 1.05f; d.Viewport.x = Next(); }
                d.Renderer.transform.position = new Vector3(c.x + (d.Viewport.x - 0.5f) * w, c.y + (d.Viewport.y - 0.5f) * h, 0f);
                d.Renderer.transform.localScale = Vector3.one * (px * d.Size / 0.16f);
                d.Renderer.color = Color.white.WithAlpha(0.5f + 0.3f * intensity);
            }
        }

        private void UpdateLightning(Vector3 c, float w, float h, float night, float dt)
        {
            bool storm = _current.Rain > 0.6f && night > 0.4f;
            if (storm)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f)
                {
                    _flashTimer = 5f + Next() * 12f;
                    _flashAlpha = 0.22f + Next() * 0.12f;
                }
            }
            // A double-blink decay reads as lightning rather than a fade.
            _flashAlpha = Mathf.Max(0f, _flashAlpha - dt * 0.9f);
            float blink = _flashAlpha > 0.12f && _flashAlpha < 0.16f ? 0.3f : 1f;
            _flash.enabled = _flashAlpha > 0.005f;
            if (!_flash.enabled) return;
            _flash.transform.position = c;
            _flash.transform.localScale = new Vector3(w * 1.1f, h * 1.1f, 1f);
            _flash.color = new Color(0.85f, 0.9f, 1f, _flashAlpha * blink);
        }

        public void SetVisible(bool visible) => _root.gameObject.SetActive(visible);
    }
}
