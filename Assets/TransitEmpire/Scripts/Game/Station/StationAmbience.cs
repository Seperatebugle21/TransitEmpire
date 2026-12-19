using System.Collections.Generic;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Living light and air for the station diorama: flickering gas-lamp halos and the light they
    /// pour onto the platforms, a breathing moon halo and twinkling stars at night, slanted sun
    /// shafts by day, steam that billows from departing locomotives, and the local weather (rain,
    /// snow, gloom) taken from the deterministic <see cref="WeatherModel"/>.
    /// Everything is plain uGUI, additive where it is light, and is rebuilt with the diorama.
    /// </summary>
    public sealed class StationAmbience
    {
        private sealed class Lamp
        {
            public RawImage Halo, Core, Shaft;
            public float Seed;
        }

        private sealed class Star
        {
            public RawImage Image;
            public float Phase, Rate, Base;
        }

        private sealed class Ray
        {
            public RawImage Image;
            public float Phase, Base;
        }

        private sealed class Puff
        {
            public RawImage Image;
            public Vector2 Origin, Drift;
            public float Age, Life, Size;
        }

        private sealed class Window
        {
            public RawImage Image;
            public float Threshold, Warmth;
            public bool Sleeper;
            public float Alpha;
        }

        private readonly List<Window> _windows = new List<Window>();
        private RawImage _twilight;
        private static readonly Color WindowWarm = Conversions.Hex("#F3C67E");
        private static readonly Color WindowCool = Conversions.Hex("#C9D8E6");
        private static readonly Color DuskColor = Conversions.Hex("#D9875C");
        private static readonly Color DawnColor = Conversions.Hex("#E7A57A");

        /// <summary>0..1 strength of sunrise/sunset colour for an hour of the day.</summary>
        public static float Twilight(float hour, out bool dawn)
        {
            float d = Mathf.Exp(-Mathf.Pow((hour - 6.4f) / 1.1f, 2f));
            float e = Mathf.Exp(-Mathf.Pow((hour - 18.6f) / 1.2f, 2f));
            dawn = d > e;
            return Mathf.Max(d, e);
        }

        private sealed class Drop
        {
            public RawImage Image;
            public Vector2 Pos;
            public float Speed, Length, Phase;
        }

        private sealed class Hands
        {
            public RawImage Hour, Minute;
        }

        private sealed class Wisp
        {
            public RawImage Image;
            public Vector2 Origin;
            public float Age, Life, Size, Spin;
        }

        private sealed class Bird
        {
            public RawImage Image;
            public Vector2 Offset;
            public float Phase, Rate;
        }

        private sealed class Moth
        {
            public RawImage Image;
            public Vector2 Centre;
            public float Seed, Radius;
        }

        private sealed class Cloud
        {
            public RawImage Image;
            public float X, Y, Speed, Base;
        }

        private readonly List<Hands> _hands = new List<Hands>();
        private readonly List<Vector2> _chimneys = new List<Vector2>();
        private readonly List<Wisp> _wisps = new List<Wisp>();
        private readonly Stack<Wisp> _wispPool = new Stack<Wisp>();
        private readonly List<Bird> _birds = new List<Bird>();
        private readonly List<Moth> _moths = new List<Moth>();
        private readonly List<Cloud> _clouds = new List<Cloud>();
        private RectTransform _cityLayer, _birdLayer;
        private float _width, _height, _smokeTimer, _flockTimer = 12f, _flockAge = -1f, _flockLife;
        private Vector2 _flockFrom, _flockTo;
        private static readonly Color HandColor = Conversions.Hex("#070B10");
        private static readonly Color SmokeColor = Conversions.Hex("#7D8B96");

        private readonly SpriteFactory _sprites;
        private readonly List<Lamp> _lamps = new List<Lamp>();
        private readonly List<Star> _stars = new List<Star>();
        private readonly List<Ray> _rays = new List<Ray>();
        private readonly List<Puff> _puffs = new List<Puff>();
        private readonly Stack<Puff> _puffPool = new Stack<Puff>();
        private readonly List<Drop> _rain = new List<Drop>(), _snow = new List<Drop>();
        private readonly List<GameObject> _owned = new List<GameObject>();
        private RawImage _moonHalo, _gloom;
        private RectTransform _puffLayer, _weatherLayer;
        private float _scale = 1f;
        private WeatherSample _weather, _targetWeather;
        private float _weatherTimer;
        private readonly System.Random _random = new System.Random(1234);

        private static readonly Color LampColor = Conversions.Hex("#F2C987");
        private static readonly Color MoonColor = Conversions.Hex("#A9C2D6");
        private static readonly Color SunColor = Conversions.Hex("#E9D9B4");
        private static readonly Color SteamColor = Conversions.Hex("#AFBBC4");
        private static readonly Color RainColor = Conversions.Hex("#9FB2C2");
        private static readonly Color GloomColor = Conversions.Hex("#060B11");

        public StationAmbience(SpriteFactory sprites) => _sprites = sprites;

        private float Next() => (float)_random.NextDouble();

        private RawImage Image(string name, Transform parent, Sprite sprite, bool additive, Color color)
        {
            RectTransform rt = UiFactory.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = sprite != null ? sprite.texture : null;
            img.raycastTarget = false;
            if (additive && MaterialLibrary.UiGlow != null) img.material = MaterialLibrary.UiGlow;
            img.color = color;
            return img;
        }

        /// <summary>Builds the ambience for a freshly rendered diorama.</summary>
        /// <param name="sky">The sky layer (stars, moon halo).</param>
        /// <param name="far">The far landscape layer (sun shafts sit just in front of it).</param>
        /// <param name="shed">The shed layer (lamp halos ride with its parallax).</param>
        /// <param name="stage">The stage holding trains (steam lives here, in front of them).</param>
        /// <param name="screen">The scene root (weather is screen-attached).</param>
        public void Build(DioramaLayers diorama, RectTransform sky, RectTransform far, RectTransform city, RectTransform shed,
            RectTransform stage, RectTransform screen, float width, float height, float scale, int seed, bool lowPower)
        {
            Clear();
            _scale = scale;
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();

            // Moon halo and stars, on the sky plane.
            Vector2 moon = new Vector2(diorama.Moon.x * width, diorama.Moon.y * height);
            _moonHalo = Image("Moon Halo", sky, _sprites.LightPool, true, MoonColor.WithAlpha(0f));
            _moonHalo.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _moonHalo.rectTransform.anchoredPosition = moon;
            _moonHalo.rectTransform.sizeDelta = Vector2.one * 520f * scale;
            int starCount = lowPower ? 22 : 36;
            for (int i = 0; i < starCount; i++)
            {
                var star = new Star
                {
                    Image = Image("Star", sky, _sprites.Twinkle, true, Color.white.WithAlpha(0f)),
                    Phase = R() * 10f,
                    Rate = 0.6f + R() * 2.2f,
                    Base = 0.25f + R() * 0.75f,
                };
                RectTransform rt = star.Image.rectTransform;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(R() * width, height * (0.55f + R() * 0.42f));
                rt.sizeDelta = Vector2.one * (8f + R() * 16f) * scale;
                _stars.Add(star);
            }

            // Sunrise and sunset: a warm glow rising from the horizon of the sky plane.
            _twilight = Image("Twilight", sky, _sprites.GradientUp, false, DuskColor.WithAlpha(0f));
            _twilight.rectTransform.anchorMin = Vector2.zero;
            _twilight.rectTransform.anchorMax = Vector2.one;
            _twilight.rectTransform.offsetMin = _twilight.rectTransform.offsetMax = Vector2.zero;
            _twilight.uvRect = new Rect(0f, 1f, 1f, -1f); // bright at the bottom
            _twilight.transform.SetSiblingIndex(0);

            // Windows that light up one by one as evening falls.
            float ww = 5f * width / 2048f * 1.15f, wh = 7f * height / 768f * 1.15f;
            foreach (Vec2 w in diorama.Windows)
            {
                var win = new Window
                {
                    Image = Image("Window", city, null, true, WindowWarm.WithAlpha(0f)),
                    Threshold = 0.12f + R() * 0.6f,
                    Warmth = R(),
                    Sleeper = R() < 0.4f,
                };
                win.Image.texture = null;
                RectTransform rt = win.Image.rectTransform;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(w.x * width, w.y * height);
                rt.sizeDelta = new Vector2(ww, wh);
                win.Image.enabled = false;
                _windows.Add(win);
            }

            // Sun shafts slanting down through the haze.
            for (int i = 0; i < 4; i++)
            {
                var ray = new Ray
                {
                    Image = Image("Sun Shaft", far, _sprites.LightShaft, true, SunColor.WithAlpha(0f)),
                    Phase = R() * 6f,
                    Base = 0.5f + R() * 0.5f,
                };
                RectTransform rt = ray.Image.rectTransform;
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(width * (0.15f + i * 0.22f + R() * 0.08f), height * 1.05f);
                rt.sizeDelta = new Vector2((160f + R() * 220f) * scale, height * 1.25f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 18f + R() * 8f);
                _rays.Add(ray);
            }

            // Lamps: a wide halo, a hot core and the cone of light falling to the platform.
            foreach (Vec2 l in diorama.Lamps)
            {
                Vector2 pos = new Vector2(l.x * width, l.y * height);
                var lamp = new Lamp
                {
                    Shaft = Image("Lamp Light", shed, _sprites.LightShaft, true, LampColor.WithAlpha(0f)),
                    Halo = Image("Lamp Halo", shed, _sprites.LightPool, true, LampColor.WithAlpha(0f)),
                    Core = Image("Lamp Core", shed, _sprites.LightPool, true, Color.white.WithAlpha(0f)),
                    Seed = R() * 20f,
                };
                lamp.Halo.rectTransform.pivot = lamp.Core.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                lamp.Halo.rectTransform.anchoredPosition = lamp.Core.rectTransform.anchoredPosition = pos;
                lamp.Halo.rectTransform.sizeDelta = Vector2.one * 300f * scale;
                lamp.Core.rectTransform.sizeDelta = Vector2.one * 46f * scale;
                lamp.Shaft.rectTransform.pivot = new Vector2(0.5f, 1f);
                lamp.Shaft.rectTransform.anchoredPosition = pos;
                lamp.Shaft.rectTransform.sizeDelta = new Vector2(210f * scale, pos.y * 0.95f);
                _lamps.Add(lamp);
            }

            _puffLayer = UiFactory.Rect("Steam", stage).Stretch();
            _owned.Add(_puffLayer.gameObject);

            _width = width;
            _height = height;
            _cityLayer = city;

            // Live hands on every station clock face (the painting leaves them off).
            foreach (Dial d in diorama.Clocks)
            {
                Vector2 c = new Vector2(d.X * width, d.Y * height);
                float r = d.R * height;
                var hands = new Hands
                {
                    Hour = Image("Hour Hand", shed, null, false, HandColor),
                    Minute = Image("Minute Hand", shed, null, false, HandColor),
                };
                foreach ((RawImage img, float len, float w) in new[] { (hands.Hour, r * 0.52f, Mathf.Max(2f, r * 0.13f)), (hands.Minute, r * 0.8f, Mathf.Max(1.5f, r * 0.085f)) })
                {
                    RectTransform rt = img.rectTransform;
                    rt.pivot = new Vector2(0.5f, 0.12f);
                    rt.anchoredPosition = c;
                    rt.sizeDelta = new Vector2(w, len / 0.88f);
                }
                _hands.Add(hands);
            }

            // Chimneys in the town behind the station.
            foreach (Vec2 sm in diorama.Smoke) _chimneys.Add(new Vector2(sm.x * width, sm.y * height));

            // Slow cloud wisps across the sky.
            int clouds = lowPower ? 3 : 5;
            for (int i = 0; i < clouds; i++)
            {
                var cloud = new Cloud
                {
                    Image = Image("Cloud", sky, _sprites.Puff(i % 3), false, Color.white.WithAlpha(0f)),
                    X = R() * width,
                    Y = height * (0.62f + R() * 0.3f),
                    Speed = (3f + R() * 5f) * scale,
                    Base = 0.05f + R() * 0.06f,
                };
                RectTransform rt = cloud.Image.rectTransform;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2((380f + R() * 420f) * scale, (46f + R() * 40f) * scale);
                _clouds.Add(cloud);
            }

            // Birds cross between the far hills and the town now and then.
            _birdLayer = UiFactory.Rect("Birds", far).Stretch();
            int flock = lowPower ? 5 : 8;
            for (int i = 0; i < flock; i++)
            {
                var bird = new Bird
                {
                    Image = Image("Bird", _birdLayer, _sprites.Bird(0), false, Color.white.WithAlpha(0f)),
                    Offset = new Vector2(-i * (26f + R() * 18f), (i % 2 == 0 ? 1f : -1f) * i * (7f + R() * 6f) + R() * 10f) * scale,
                    Phase = R() * 10f,
                    Rate = 5.5f + R() * 2.5f,
                };
                bird.Image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                bird.Image.rectTransform.sizeDelta = Vector2.one * (16f + R() * 6f) * scale;
                bird.Image.enabled = false;
                _birds.Add(bird);
            }
            _flockTimer = 6f + R() * 14f;
            _flockAge = -1f;

            // Moths wheeling round the lamps on summer nights.
            int moths = 0;
            foreach (Vec2 l in diorama.Lamps)
            {
                for (int k = 0; k < 2 && moths < (lowPower ? 8 : 16); k++, moths++)
                {
                    var moth = new Moth
                    {
                        Image = Image("Moth", shed, _sprites.Mote, true, LampColor.WithAlpha(0f)),
                        Centre = new Vector2(l.x * width, l.y * height),
                        Seed = R() * 50f,
                        Radius = (12f + R() * 22f) * scale,
                    };
                    moth.Image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    moth.Image.rectTransform.sizeDelta = Vector2.one * (5f + R() * 4f) * scale;
                    _moths.Add(moth);
                }
            }

            // Weather, attached to the screen.
            _weatherLayer = UiFactory.Rect("Weather", screen).Stretch();
            _owned.Add(_weatherLayer.gameObject);
            var gloomRt = UiFactory.Rect("Gloom", _weatherLayer).Stretch();
            _gloom = gloomRt.gameObject.AddComponent<RawImage>();
            _gloom.raycastTarget = false;
            _gloom.color = GloomColor.WithAlpha(0f);
            int rain = lowPower ? 45 : 80, snow = lowPower ? 35 : 60;
            for (int i = 0; i < rain; i++)
            {
                var d = new Drop { Image = Image("Rain", _weatherLayer, _sprites.RainStreak, false, RainColor.WithAlpha(0f)), Pos = new Vector2(Next(), Next()), Speed = 1.1f + Next() * 0.6f, Length = 26f + Next() * 26f };
                d.Image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                d.Image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 12f);
                d.Image.enabled = false;
                _rain.Add(d);
            }
            for (int i = 0; i < snow; i++)
            {
                var d = new Drop { Image = Image("Snow", _weatherLayer, _sprites.Flake, false, Color.white.WithAlpha(0f)), Pos = new Vector2(Next(), Next()), Speed = 0.04f + Next() * 0.05f, Length = 6f + Next() * 9f, Phase = Next() * 10f };
                d.Image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                d.Image.enabled = false;
                _snow.Add(d);
            }
        }

        /// <summary>Releases everything that is not parented to a diorama layer.</summary>
        public void Clear()
        {
            foreach (GameObject go in _owned) if (go != null) Object.Destroy(go);
            _owned.Clear();
            _lamps.Clear();
            _stars.Clear();
            _rays.Clear();
            _windows.Clear();
            _twilight = null;
            _puffs.Clear();
            _puffPool.Clear();
            _sparks.Clear();
            _rain.Clear();
            _snow.Clear();
            _moonHalo = null;
            _gloom = null;
            _hands.Clear();
            _chimneys.Clear();
            _wisps.Clear();
            _wispPool.Clear();
            _birds.Clear();
            _moths.Clear();
            _clouds.Clear();
            _cityLayer = _birdLayer = null;
        }

        private readonly List<(RawImage image, float age)> _sparks = new List<(RawImage, float)>();
        private static readonly Color SparkColor = Conversions.Hex("#BFDCFF");

        /// <summary>A brief blue-white flash where the pantograph meets the wire.</summary>
        public void EmitSpark(Vector2 stagePos)
        {
            if (_puffLayer == null) return;
            RawImage img = null;
            for (int i = 0; i < _sparks.Count; i++)
                if (_sparks[i].age >= 0.35f) { img = _sparks[i].image; _sparks.RemoveAt(i); break; }
            if (img == null)
            {
                if (_sparks.Count >= 8) return;
                img = Image("Spark", _puffLayer, _sprites.Twinkle, true, SparkColor);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            img.gameObject.SetActive(true);
            img.rectTransform.anchoredPosition = stagePos;
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Next() * 90f);
            _sparks.Add((img, 0f));
        }

        /// <summary>Releases a soft steam puff at a stage position (y up, in stage units).</summary>
        public void EmitPuff(Vector2 stagePos, float strength)
        {
            if (_puffLayer == null) return;
            Puff p;
            if (_puffPool.Count > 0) p = _puffPool.Pop();
            else
            {
                if (_puffs.Count >= 40) return;
                p = new Puff { Image = Image("Puff", _puffLayer, _sprites.Puff(_puffs.Count % 3), false, SteamColor.WithAlpha(0f)) };
                p.Image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            p.Image.gameObject.SetActive(true);
            p.Origin = stagePos;
            p.Drift = new Vector2(18f + Next() * 24f, 46f + Next() * 30f) * _scale;
            p.Age = 0f;
            p.Life = 2.2f + Next() * 1.4f;
            p.Size = (52f + Next() * 30f) * _scale * Mathf.Lerp(0.6f, 1f, strength);
            p.Image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Next() * 360f);
            _puffs.Add(p);
        }

        public void Update(GameSimulation sim, Vec2 stationPos, float dt)
        {
            float daylight = sim.Clock.Daylight, night = 1f - daylight;
            float t = Time.time;

            _weatherTimer -= dt;
            if (_weatherTimer <= 0f)
            {
                _weatherTimer = 1f;
                _targetWeather = sim.Weather.Sample(stationPos, sim.Clock);
            }
            float k = 1f - Mathf.Exp(-dt * 0.5f);
            _weather.Cloud = Mathf.Lerp(_weather.Cloud, _targetWeather.Cloud, k);
            _weather.Rain = Mathf.Lerp(_weather.Rain, _targetWeather.Rain, k);
            _weather.Snow = Mathf.Lerp(_weather.Snow, _targetWeather.Snow, k);
            _weather.Fog = Mathf.Lerp(_weather.Fog, _targetWeather.Fog, k);
            float clear = 1f - _weather.Cloud * 0.85f;

            float tw = Twilight(sim.Clock.Hour, out bool dawn);
            if (_twilight != null) _twilight.color = (dawn ? DawnColor : DuskColor).WithAlpha(tw * 0.42f * (1f - _weather.Cloud * 0.6f));

            // Windows: each has its own moment to switch on; some go dark again deep in the night.
            float hour = sim.Clock.Hour;
            bool sleeping = hour > 0.5f && hour < 5f;
            foreach (Window w in _windows)
            {
                float target = Mathf.Clamp01((night - w.Threshold) / 0.06f);
                if (sleeping && w.Sleeper) target = 0f;
                w.Alpha = Mathf.MoveTowards(w.Alpha, target, dt * 1.5f);
                bool on = w.Alpha > 0.01f;
                if (w.Image.enabled != on) w.Image.enabled = on;
                if (on) w.Image.color = Color.Lerp(WindowWarm, WindowCool, w.Warmth < 0.15f ? 1f : 0f).WithAlpha(w.Alpha * 0.85f);
            }

            if (_moonHalo != null)
                _moonHalo.color = MoonColor.WithAlpha((0.08f + night * 0.3f) * clear * (0.9f + 0.1f * Mathf.Sin(t * 0.4f)));
            foreach (Star s in _stars)
            {
                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * s.Rate + s.Phase);
                s.Image.color = Color.white.WithAlpha(Mathf.Clamp01(night * 1.4f - 0.3f) * s.Base * twinkle * clear);
            }
            float sun = Mathf.Clamp01((daylight - 0.45f) / 0.4f) * clear;
            foreach (Ray r in _rays)
                r.Image.color = SunColor.WithAlpha(sun * r.Base * 0.16f * (0.65f + 0.35f * Mathf.Sin(t * 0.21f + r.Phase)));

            foreach (Lamp l in _lamps)
            {
                float ft = t + l.Seed;
                float flicker = 0.9f + 0.05f * Mathf.Sin(ft * 2.1f) + 0.03f * Mathf.Sin(ft * 5.7f) + 0.02f * Mathf.Sin(ft * 13f);
                // A rare gutter: the flame dips for a moment.
                if (Mathf.Sin(ft * 0.37f) > 0.995f) flicker *= 0.6f;
                float on = 0.3f + night * 0.7f;
                l.Halo.color = LampColor.WithAlpha(0.32f * on * flicker);
                l.Core.color = Color.white.WithAlpha(0.55f * on * flicker);
                l.Shaft.color = LampColor.WithAlpha((0.05f + night * 0.14f) * flicker);
            }

            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                Puff p = _puffs[i];
                p.Age += dt;
                float u = p.Age / p.Life;
                if (u >= 1f)
                {
                    p.Image.gameObject.SetActive(false);
                    _puffs.RemoveAt(i);
                    _puffPool.Push(p);
                    continue;
                }
                // Rises fast at first, then slows and spreads like real steam.
                float rise = 1f - (1f - u) * (1f - u);
                RectTransform rt = p.Image.rectTransform;
                rt.anchoredPosition = p.Origin + p.Drift * (rise * p.Life);
                rt.sizeDelta = Vector2.one * p.Size * (0.6f + rise * 2.2f);
                rt.localRotation *= Quaternion.Euler(0f, 0f, dt * 12f);
                float a = Mathf.Sin(u * Mathf.PI) * (u < 0.15f ? u / 0.15f : 1f);
                p.Image.color = Color.Lerp(SteamColor, LampColor, night * 0.15f).WithAlpha(a * 0.32f);
            }

            for (int i = 0; i < _sparks.Count; i++)
            {
                (RawImage img, float age) = _sparks[i];
                age += dt;
                _sparks[i] = (img, age);
                if (img == null) continue;
                bool on = age < 0.35f;
                if (img.gameObject.activeSelf != on) img.gameObject.SetActive(on);
                if (!on) continue;
                // Flicker twice, then gone.
                float a = age < 0.08f ? 1f : (age < 0.14f ? 0.2f : Mathf.Max(0f, 1f - (age - 0.14f) / 0.2f));
                img.color = SparkColor.WithAlpha(a);
                img.rectTransform.sizeDelta = Vector2.one * (40f + 50f * a) * _scale;
            }

            UpdateLife(sim, dt, t, night);
            UpdateWeather(dt, night);
        }

        /// <summary>Clock hands, chimney smoke, clouds, birds and lamp moths.</summary>
        private void UpdateLife(GameSimulation sim, float dt, float t, float night)
        {
            bool calm = Tweens.ReduceMotion;
            float hour = sim.Clock.Hour;
            float minuteAngle = -(hour - Mathf.Floor(hour)) * 360f, hourAngle = -(hour % 12f) * 30f;
            foreach (Hands h in _hands)
            {
                h.Hour.rectTransform.localRotation = Quaternion.Euler(0f, 0f, hourAngle);
                h.Minute.rectTransform.localRotation = Quaternion.Euler(0f, 0f, minuteAngle);
            }

            float wet = Mathf.Max(_weather.Rain, _weather.Snow);
            foreach (Cloud c in _clouds)
            {
                c.X += c.Speed * dt * (calm ? 0.3f : 1f);
                float half = c.Image.rectTransform.sizeDelta.x * 0.5f;
                if (c.X - half > _width) c.X = -half;
                c.Image.rectTransform.anchoredPosition = new Vector2(c.X, c.Y);
                Color tint = Color.Lerp(SunColor, MoonColor, night);
                c.Image.color = tint.WithAlpha(c.Base * (0.6f + _weather.Cloud * 1.4f) * (1f - night * 0.45f));
            }

            // Smoke curls from the town's chimneys, leaning with the wind; thicker on cold nights.
            if (_cityLayer != null && _chimneys.Count > 0)
            {
                _smokeTimer -= dt;
                if (_smokeTimer <= 0f)
                {
                    _smokeTimer = (calm ? 2.4f : 0.9f) + Next() * 0.8f;
                    EmitWisp(_chimneys[_random.Next(_chimneys.Count)]);
                }
            }
            for (int i = _wisps.Count - 1; i >= 0; i--)
            {
                Wisp w = _wisps[i];
                w.Age += dt;
                float u = w.Age / w.Life;
                if (u >= 1f)
                {
                    w.Image.gameObject.SetActive(false);
                    _wisps.RemoveAt(i);
                    _wispPool.Push(w);
                    continue;
                }
                float rise = 1f - (1f - u) * (1f - u);
                RectTransform rt = w.Image.rectTransform;
                rt.anchoredPosition = w.Origin + new Vector2(rise * 46f + u * u * 30f, rise * 70f) * _scale;
                rt.sizeDelta = Vector2.one * w.Size * (0.5f + rise * 2.2f);
                rt.localRotation *= Quaternion.Euler(0f, 0f, dt * w.Spin);
                float a = Mathf.Sin(u * Mathf.PI) * (u < 0.2f ? u / 0.2f : 1f);
                w.Image.color = Color.Lerp(SmokeColor, LampColor, night * 0.1f).WithAlpha(a * (0.16f + night * 0.06f));
            }

            // A flock now and then by day (not in rain).
            if (!calm && _birds.Count > 0)
            {
                if (_flockAge < 0f)
                {
                    _flockTimer -= dt;
                    if (_flockTimer <= 0f && night < 0.6f && wet < 0.3f)
                    {
                        bool leftToRight = Next() < 0.5f;
                        float y = _height * (0.52f + Next() * 0.25f);
                        _flockFrom = new Vector2(leftToRight ? -_width * 0.05f : _width * 1.05f, y);
                        _flockTo = new Vector2(leftToRight ? _width * 1.05f : -_width * 0.05f, y + _height * (Next() - 0.4f) * 0.15f);
                        _flockLife = 26f + Next() * 12f;
                        _flockAge = 0f;
                        foreach (Bird b in _birds) b.Image.enabled = true;
                    }
                    else if (_flockTimer <= 0f) _flockTimer = 8f;
                }
                else
                {
                    _flockAge += dt;
                    float u = _flockAge / _flockLife;
                    if (u >= 1f)
                    {
                        _flockAge = -1f;
                        _flockTimer = 25f + Next() * 50f;
                        foreach (Bird b in _birds) b.Image.enabled = false;
                    }
                    else
                    {
                        Vector2 head = Vector2.Lerp(_flockFrom, _flockTo, u) + new Vector2(0f, Mathf.Sin(u * 7f) * 10f * _scale);
                        float dir = Mathf.Sign(_flockTo.x - _flockFrom.x);
                        foreach (Bird b in _birds)
                        {
                            // Each bird flaps in bursts and glides between them, its place in the
                            // loose V wandering a little.
                            float bt = t + b.Phase;
                            bool glide = Mathf.Sin(bt * 0.7f) > 0.35f;
                            int frame = glide ? 1 : ((int)(bt * b.Rate) & 1);
                            b.Image.texture = _sprites.Bird(frame).texture;
                            Vector2 wander = new Vector2(Mathf.Sin(bt * 0.53f) * 8f, Mathf.Sin(bt * 0.71f + 1f) * 6f) * _scale;
                            RectTransform rt = b.Image.rectTransform;
                            rt.anchoredPosition = head + new Vector2(b.Offset.x * dir, b.Offset.y) + wander;
                            rt.localScale = new Vector3(dir, 1f, 1f);
                            b.Image.color = Color.white.WithAlpha(0.8f * Mathf.Clamp01(Mathf.Min(u, 1f - u) * 12f));
                        }
                    }
                }
            }

            // Moths: only when it is dark, warm enough and dry.
            float mothsOn = calm ? 0f : Mathf.Clamp01((night - 0.55f) / 0.25f) * (1f - _weather.Snow) * (1f - _weather.Rain);
            foreach (Moth m in _moths)
            {
                if (m.Image.enabled != (mothsOn > 0.01f)) m.Image.enabled = mothsOn > 0.01f;
                if (mothsOn <= 0.01f) continue;
                float mt = t * 1.6f + m.Seed;
                Vector2 off = new Vector2(Mathf.Sin(mt * 1.3f) + 0.5f * Mathf.Sin(mt * 3.1f + 2f), Mathf.Cos(mt * 1.7f) * 0.7f + 0.4f * Mathf.Sin(mt * 2.3f)) * m.Radius;
                m.Image.rectTransform.anchoredPosition = m.Centre + off;
                m.Image.color = LampColor.WithAlpha(mothsOn * (0.45f + 0.35f * Mathf.Sin(mt * 9f)));
            }
        }

        private void EmitWisp(Vector2 origin)
        {
            Wisp w;
            if (_wispPool.Count > 0) w = _wispPool.Pop();
            else
            {
                if (_wisps.Count >= 24) return;
                w = new Wisp { Image = Image("Smoke", _cityLayer, _sprites.Puff(_wisps.Count % 3), false, SmokeColor.WithAlpha(0f)) };
                w.Image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            w.Image.gameObject.SetActive(true);
            w.Origin = origin;
            w.Age = 0f;
            w.Life = 5f + Next() * 3f;
            w.Size = (14f + Next() * 10f) * _scale;
            w.Spin = (Next() - 0.5f) * 30f;
            w.Image.rectTransform.anchoredPosition = origin;
            w.Image.color = SmokeColor.WithAlpha(0f);
            _wisps.Add(w);
        }

        private void UpdateWeather(float dt, float night)
        {
            if (_weatherLayer == null) return;
            Rect r = _weatherLayer.rect;
            _gloom.color = GloomColor.WithAlpha(_weather.Cloud * 0.12f + Mathf.Max(_weather.Rain, _weather.Snow) * 0.16f + _weather.Fog * 0.06f);

            int rainOn = Mathf.RoundToInt(_rain.Count * Mathf.Clamp01(_weather.Rain * 1.4f));
            for (int i = 0; i < _rain.Count; i++)
            {
                Drop d = _rain[i];
                bool on = i < rainOn;
                if (d.Image.enabled != on) d.Image.enabled = on;
                if (!on) continue;
                d.Pos.y -= d.Speed * dt;
                d.Pos.x -= d.Speed * 0.21f * dt * (r.height / Mathf.Max(1f, r.width));
                if (d.Pos.y < -0.05f) { d.Pos.y = 1.05f; d.Pos.x = Next() * 1.15f; }
                if (d.Pos.x < -0.05f) d.Pos.x += 1.1f;
                RectTransform rt = d.Image.rectTransform;
                rt.anchoredPosition = new Vector2(d.Pos.x * r.width, d.Pos.y * r.height);
                rt.sizeDelta = new Vector2(2.2f, d.Length) * _scale * 1.4f;
                d.Image.color = RainColor.WithAlpha(0.18f + 0.22f * _weather.Rain);
            }
            int snowOn = Mathf.RoundToInt(_snow.Count * Mathf.Clamp01(_weather.Snow * 1.4f));
            for (int i = 0; i < _snow.Count; i++)
            {
                Drop d = _snow[i];
                bool on = i < snowOn;
                if (d.Image.enabled != on) d.Image.enabled = on;
                if (!on) continue;
                d.Phase += dt;
                d.Pos.y -= d.Speed * dt;
                d.Pos.x += Mathf.Sin(d.Phase * 0.8f + i) * 0.015f * dt;
                if (d.Pos.y < -0.05f) { d.Pos.y = 1.05f; d.Pos.x = Next(); }
                RectTransform rt = d.Image.rectTransform;
                rt.anchoredPosition = new Vector2(d.Pos.x * r.width, d.Pos.y * r.height);
                rt.sizeDelta = Vector2.one * d.Length * _scale * 1.6f;
                d.Image.color = Color.white.WithAlpha(0.55f + 0.3f * _weather.Snow - night * 0.15f);
            }
        }
    }
}
