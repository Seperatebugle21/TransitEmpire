using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;
using PImage = TransitEmpire.Procedural.Image;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The station management scene: a painted, layered side view of the selected station with
    /// parallax depth (drag to look around), trains that glide in, dwell and depart in step with
    /// the simulation, and travellers that gather on the platforms and board. Rendered in a
    /// screen-space canvas behind the HUD so it is crisp at every resolution.
    /// </summary>
    public sealed class StationSceneView : MonoBehaviour
    {
        private const float ApproachKm = 4.5f;
        private const int MaxFiguresPerPlatform = 11;
        private const float ImageHeight = 768f;
        private const float ImageWidth = 2048f;

        private sealed class Layer
        {
            public RawImage Image;
            public float Depth;
            public float NightTint;
        }

        private sealed class TrainActor
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public int Slot;
            public bool Seen;
            public readonly List<RectTransform> Cars = new List<RectTransform>();
            public RawImage Lamp, Beam;
            public float LastX = float.NaN, Speed, PuffTimer, Phase;
        }

        private sealed class Figure
        {
            public RawImage Image;
            public float X, Phase, TargetX, Wait;
            public bool Leaving, Mirrored;
        }

        public int StationId { get; private set; } = -1;
        public bool IsShown { get; private set; }

        private GameSimulation _sim;
        private SpriteFactory _sprites;
        private RectTransform _root, _stage;
        private CanvasGroup _group;
        private readonly List<Layer> _layers = new List<Layer>();
        private readonly List<Texture2D> _layerTextures = new List<Texture2D>();
        private RawImage _mist;
        private DioramaLayers _diorama;
        private readonly Dictionary<int, TrainActor> _trains = new Dictionary<int, TrainActor>();
        private readonly Stack<TrainActor> _trainPool = new Stack<TrainActor>();
        private readonly List<int> _removeScratch = new List<int>();
        private readonly List<List<Figure>> _figures = new List<List<Figure>>();
        private RectTransform[] _trackContainers = Array.Empty<RectTransform>();
        private Texture2D _locoTex, _carTex;
        private Texture2D[] _travellerTex;
        private Texture2D _vipTex;
        private float _pan, _panVelocity, _figureTimer;
        private float _stageScale = 1f;
        private int _buildToken;
        private int _builtPlatforms;
        private int _carriages = 3;
        private readonly System.Random _random = new System.Random(7);
        private StationAmbience _ambience;
        private Texture2D _lampTex, _beamTex;
        private static readonly Color HeadlampColor = Conversions.Hex("#F4D7A0");

        public float StageWidth => ImageWidth * _stageScale;
        public float StageHeight => ImageHeight * _stageScale;

        public void Initialize(GameSimulation sim, SpriteFactory sprites, RectTransform canvasRoot)
        {
            _sim = sim;
            _sprites = sprites;
            _root = UiFactory.Rect("Station Scene", canvasRoot).Stretch();
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            var bg = _root.gameObject.AddComponent<RawImage>();
            bg.color = Palette.Abyss.ToColor();
            bg.raycastTarget = false;

            CreateFleetTextures();
            _travellerTex = new Texture2D[6];
            for (int i = 0; i < _travellerTex.Length; i++) _travellerTex[i] = sprites.ToTexture(DioramaRenderer.Traveller(i, false), "scene_traveller_" + i);
            _vipTex = sprites.ToTexture(DioramaRenderer.Traveller(1, true), "scene_traveller_vip");

            _ambience = new StationAmbience(sprites);
            _lampTex = sprites.LightPool.texture;
            _beamTex = sprites.HeadlightCone.texture;
            _sim.TrainArrived += OnTrainArrived;
            _root.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ showing

        public void Show(int stationId, bool show)
        {
            IsShown = show;
            if (show)
            {
                _root.gameObject.SetActive(true);
                if (stationId != StationId || _diorama == null || _builtPlatforms != PlatformsFor(stationId)) Load(stationId);
            }
            Tweens.To(_group.alpha, show ? 1f : 0f, show ? 0.45f : 0.3f, a => _group.alpha = a, Ease.OutCubic, () =>
            {
                if (!IsShown) _root.gameObject.SetActive(false);
            }, owner: _group);
        }

        private int _fleetModel = -1;

        /// <summary>(Re)creates the side-view train art for the fleet's current train model.</summary>
        private void CreateFleetTextures()
        {
            int model = Mathf.Clamp(_sim.Research.TrainModelLevel, 0, 4);
            if (model == _fleetModel) return;
            _fleetModel = model;
            if (_locoTex != null) _sprites.Release(_locoTex);
            if (_carTex != null) _sprites.Release(_carTex);
            _locoTex = _sprites.ToTexture(DioramaRenderer.LocomotiveSide(model), "scene_loco_" + model);
            _carTex = _sprites.ToTexture(DioramaRenderer.CarriageSide(model), "scene_car_" + model);
        }

        private int PlatformsFor(int stationId) => Mathf.Clamp(_sim.Trains.Platforms(_sim.Network.Stations[stationId]), 1, 3);

        /// <summary>Re-renders the scene, e.g. after a platform upgrade.</summary>
        public void Reload() { if (StationId >= 0) Load(StationId); }

        private void Load(int stationId)
        {
            CreateFleetTextures();
            StationId = stationId;
            Station station = _sim.Network.Stations[stationId];
            int platforms = PlatformsFor(stationId);
            string theme = _sim.Data.Themes[station.ThemeIndex].id;
            int seed = MathUtil.Hash(_sim.Seed, 0x5CE7E, station.Id);
            SiteFeature features = station.Features;
            int token = ++_buildToken;
            int level = _sim.CityLevels.Level(station);
            int style = _sim.World.RegionOfContinent(station.ContinentId)?.Style ?? 0;
            StartCoroutine(Build(token, theme, features, platforms, seed, level, style));
        }

        private IEnumerator Build(int token, string theme, SiteFeature features, int platforms, int seed, int level, int style)
        {
            DioramaLayers layers = null;
            byte[][] bytes = null;
            Task task = Task.Run(() =>
            {
                layers = DioramaRenderer.Render(theme, features, platforms, seed, (int)ImageWidth, (int)ImageHeight, level, style);
                PImage[] all = { layers.Sky, layers.Far, layers.Mid, layers.City, layers.Shed, layers.Platform };
                bytes = new byte[all.Length][];
                for (int i = 0; i < all.Length; i++) bytes[i] = all[i].ToRgba32();
            });
            while (!task.IsCompleted) yield return null;
            if (token != _buildToken) yield break;
            if (task.Exception != null)
            {
                Debug.LogException(task.Exception);
                yield break;
            }
            ClearScene();
            _carriages = Mathf.Clamp(1 + Mathf.RoundToInt(2f * _sim.Trains.Capacity / Mathf.Max(1f, _sim.Data.Balance.trains.baseCapacity)), 3, 7);
            _diorama = layers;
            _builtPlatforms = platforms;
            CreateLayers(bytes);
        }

        private void ClearScene()
        {
            foreach (Layer l in _layers) Destroy(l.Image.gameObject);
            _layers.Clear();
            foreach (Texture2D t in _layerTextures) _sprites.Release(t);
            _layerTextures.Clear();
            foreach (TrainActor a in _trains.Values) Destroy(a.Root.gameObject);
            _trains.Clear();
            _trainPool.Clear();
            foreach (List<Figure> list in _figures) foreach (Figure f in list) if (f.Image != null) Destroy(f.Image.gameObject);
            _figures.Clear();
            if (_stage != null) Destroy(_stage.gameObject);
            if (_mist != null) Destroy(_mist.gameObject);
            _pan = 0f;
            _ambience.Clear();
        }

        private void CreateLayers(byte[][] bytes)
        {
            float canvasHeight = _root.rect.height > 1f ? _root.rect.height : 1080f;
            _stageScale = canvasHeight / ImageHeight;
            float[] depth = { 0.08f, 0.25f, 0.45f, 0.7f, 0.92f, 1f };
            float[] night = { 0.55f, 0.6f, 0.7f, 0.82f, 0.9f, 0.9f };
            string[] names = { "Sky", "Far", "Mid", "City", "Shed", "Platform" };
            for (int i = 0; i < bytes.Length; i++)
            {
                Texture2D tex = _sprites.ToTexture(bytes[i], (int)ImageWidth, (int)ImageHeight, "scene_" + names[i]);
                _layerTextures.Add(tex);
                RectTransform rt = UiFactory.Rect(names[i], _root);
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(StageWidth, StageHeight));
                var img = rt.gameObject.AddComponent<RawImage>();
                img.texture = tex;
                img.raycastTarget = false;
                _layers.Add(new Layer { Image = img, Depth = depth[i], NightTint = night[i] });
                if (i == 2)
                {
                    // Drifting mist band between the landscape and the city.
                    Texture2D mistTex = _sprites.ToTexture(AtmosphereTextures.MistBand(256, 96, 11), "scene_mist", FilterMode.Bilinear, TextureWrapMode.Repeat);
                    _layerTextures.Add(mistTex);
                    RectTransform mrt = UiFactory.Rect("Mist", _root);
                    mrt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -StageHeight * 0.08f), new Vector2(StageWidth, StageHeight * 0.45f));
                    _mist = mrt.gameObject.AddComponent<RawImage>();
                    _mist.texture = mistTex;
                    _mist.raycastTarget = false;
                    _mist.color = new Color(0.62f, 0.74f, 0.82f, 0.22f);
                    _mist.uvRect = new Rect(0, 0, 3.5f, 1f);
                }
            }

            // The stage holds trains and travellers in diorama image coordinates (scaled).
            _stage = UiFactory.Rect("Stage", _root);
            _stage.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(StageWidth, StageHeight));
            int tracks = _diorama.TrackHeights.Length;
            _trackContainers = new RectTransform[tracks];
            for (int t = 0; t < tracks; t++)
            {
                _trackContainers[t] = UiFactory.Rect("Track " + t, _stage).Stretch();
                _figures.Add(new List<Figure>());
            }
            Station station = _sim.Network.Stations[StationId];
            _ambience.Build(_diorama, _layers[0].Image.rectTransform, _layers[1].Image.rectTransform, _layers[3].Image.rectTransform, _layers[4].Image.rectTransform,
                _stage, _root, StageWidth, StageHeight, _stageScale, MathUtil.Hash(_sim.Seed, 0xA4B, station.Id), Application.isMobilePlatform);
            Tweens.To(0f, 1f, 0.6f, a => { foreach (Layer l in _layers) if (l.Image != null) l.Image.color = new Color(1f, 1f, 1f, a); }, Ease.OutCubic);
        }

        // ------------------------------------------------------------------ input

        public void Pan(float screenDeltaX)
        {
            if (!IsShown) return;
            float canvasPerPixel = _root.rect.width / Mathf.Max(1, Screen.width);
            _pan += screenDeltaX * canvasPerPixel;
            _panVelocity = 0f;
        }

        public void Release(float screenVelocityX)
        {
            float canvasPerPixel = _root.rect.width / Mathf.Max(1, Screen.width);
            _panVelocity = screenVelocityX * canvasPerPixel;
        }

        // ------------------------------------------------------------------ update

        private void LateUpdate()
        {
            if (!IsShown || _diorama == null || StationId < 0) return;
            float dt = Time.deltaTime;
            float maxPan = Mathf.Max(0f, (StageWidth - _root.rect.width) * 0.5f);
            _pan += _panVelocity * dt;
            _panVelocity *= Mathf.Exp(-5f * dt);
            // Soft spring back inside the limits.
            float clamped = Mathf.Clamp(_pan, -maxPan, maxPan);
            _pan = Mathf.Lerp(_pan, clamped, 1f - Mathf.Exp(-10f * dt));

            float daylight = _sim.Clock.Daylight;
            foreach (Layer l in _layers)
            {
                l.Image.rectTransform.anchoredPosition = new Vector2(_pan * l.Depth, 0f);
                float k = Mathf.Lerp(l.NightTint, 1f, daylight);
                Color c = l.Image.color;
                l.Image.color = new Color(k * 0.96f, k * 0.98f, k, c.a);
            }
            if (_mist != null)
            {
                Rect uv = _mist.uvRect;
                uv.x += dt * 0.006f;
                _mist.uvRect = uv;
                _mist.rectTransform.anchoredPosition = new Vector2(_pan * 0.55f, -StageHeight * 0.08f);
            }
            _stage.anchoredPosition = new Vector2(_pan, 0f);

            UpdateTrains();
            AnimateTrains(dt, 1f - daylight);
            UpdateFigures(dt);
            _ambience.Update(_sim, _sim.Network.Stations[StationId].Position, dt);
        }

        private void UpdateTrains()
        {
            Station station = _sim.Network.Stations[StationId];
            foreach (TrainActor a in _trains.Values) a.Seen = false;

            foreach (int routeId in station.RouteIds)
            {
                Route route = _sim.Network.Routes[routeId];
                bool stationIsB = route.B == StationId;
                foreach (int trainId in route.TrainIds)
                {
                    Train train = _sim.Trains.Trains[trainId];
                    bool headingHere = (train.Direction > 0) == stationIsB;
                    float distToHere = stationIsB ? route.Length - train.Distance : train.Distance;
                    float x;
                    bool visible;
                    if (headingHere && train.State == TrainState.Dwelling)
                    {
                        x = 0f; visible = true;
                    }
                    else if (headingHere && train.State == TrainState.Moving && train.HasPlatform && distToHere < ApproachKm)
                    {
                        float p = 1f - distToHere / ApproachKm;
                        x = Mathf.Lerp(1f, 0f, p);
                        visible = true;
                    }
                    else if (!headingHere && train.State == TrainState.Moving && distToHere < ApproachKm)
                    {
                        float p = distToHere / ApproachKm;
                        x = Mathf.Lerp(0f, -1f, p);
                        visible = true;
                    }
                    else
                    {
                        x = 0f; visible = false;
                    }
                    if (!visible) continue;

                    if (!_trains.TryGetValue(trainId, out TrainActor actor))
                    {
                        actor = Spawn(FreeSlot());
                        _trains[trainId] = actor;
                    }
                    actor.Seen = true;
                    PlaceTrain(actor, x);
                }
            }

            _removeScratch.Clear();
            foreach (KeyValuePair<int, TrainActor> kv in _trains) if (!kv.Value.Seen) _removeScratch.Add(kv.Key);
            foreach (int id in _removeScratch)
            {
                TrainActor a = _trains[id];
                a.Root.gameObject.SetActive(false);
                _trainPool.Push(a);
                _trains.Remove(id);
            }
        }

        private int FreeSlot()
        {
            int tracks = _trackContainers.Length;
            // Prefer the nearest track that no visible train is using.
            for (int t = tracks - 1; t >= 0; t--)
            {
                bool used = false;
                foreach (TrainActor a in _trains.Values) if (a.Slot == t) { used = true; break; }
                if (!used) return t;
            }
            return tracks - 1;
        }

        private TrainActor Spawn(int slot)
        {
            TrainActor actor = null;
            while (_trainPool.Count > 0 && actor == null)
            {
                TrainActor pooled = _trainPool.Pop();
                if (pooled.Slot == slot) actor = pooled;
                else Destroy(pooled.Root.gameObject);
            }
            if (actor == null)
            {
                actor = new TrainActor { Slot = slot };
                actor.Root = UiFactory.Rect("Train", _trackContainers[slot]);
                actor.Group = actor.Root.gameObject.AddComponent<CanvasGroup>();
                float scale = _diorama.TrackScales[slot] * _stageScale;
                // Trains travel right to left, so the locomotive leads on the left (mirrored art).
                float x = 0f;
                actor.Cars.Add(AddCar(actor.Root, _locoTex, scale, ref x));
                for (int i = 0; i < _carriages; i++) actor.Cars.Add(AddCar(actor.Root, _carTex, scale, ref x));
                // Headlamp on the leading nose (left end, the art is mirrored) and its beam on the rails ahead.
                Vector2 lamp = new Vector2(8f, 96f * 0.18f + 14f) * scale;
                actor.Beam = CreateLight(actor.Root, _beamTex, new Vector2(1f, 0.5f), lamp, new Vector2(520f, 150f) * scale);
                actor.Beam.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                actor.Beam.rectTransform.pivot = new Vector2(0f, 0.5f);
                actor.Lamp = CreateLight(actor.Root, _lampTex, new Vector2(0.5f, 0.5f), lamp, Vector2.one * 120f * scale);
                actor.Root.anchorMin = actor.Root.anchorMax = new Vector2(0f, 0f);
                actor.Root.pivot = new Vector2(0f, 0f);
                actor.Root.sizeDelta = new Vector2(x, 96f * scale);
            }
            actor.Root.gameObject.SetActive(true);
            actor.LastX = float.NaN;
            actor.Speed = 0f;
            actor.Phase = (float)_random.NextDouble() * 10f;
            return actor;
        }

        private static RawImage CreateLight(RectTransform parent, Texture2D tex, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            RectTransform rt = UiFactory.Rect("Light", parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            if (MaterialLibrary.UiGlow != null) img.material = MaterialLibrary.UiGlow;
            img.color = new Color(1f, 1f, 1f, 0f);
            return img;
        }

        /// <summary>
        /// Gives the trains weight: carriages rock on the rail joints in proportion to speed, the
        /// headlamp and its beam light up at dusk, and steam billows from the roof when pulling out.
        /// </summary>
        private void AnimateTrains(float dt, float night)
        {
            foreach (TrainActor a in _trains.Values)
            {
                float x = a.Root.anchoredPosition.x;
                float v = float.IsNaN(a.LastX) || dt <= 0f ? 0f : (x - a.LastX) / dt;
                a.LastX = x;
                a.Speed = Mathf.Lerp(a.Speed, v, 1f - Mathf.Exp(-dt * 8f));
                float scale = _diorama.TrackScales[a.Slot] * _stageScale;
                float pace = Mathf.Clamp01(Mathf.Abs(a.Speed) / (420f * _stageScale));
                a.Phase += dt * (2f + pace * 10f);
                for (int i = 0; i < a.Cars.Count; i++)
                {
                    RectTransform car = a.Cars[i];
                    float rock = Mathf.Sin(a.Phase + i * 1.3f) * pace * 1.6f * scale + Mathf.Sin(a.Phase * 0.37f + i) * 0.4f * scale;
                    car.anchoredPosition = new Vector2(car.anchoredPosition.x, rock);
                    car.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(a.Phase * 0.8f + i * 2.1f) * pace * 0.35f);
                }
                float lights = Mathf.Clamp01(0.25f + night * 0.9f);
                float flick = 0.95f + 0.05f * Mathf.Sin(Time.time * 17f + a.Slot);
                a.Lamp.color = HeadlampColor.WithAlpha(0.55f * lights * flick);
                // The beam reads only once it is dark; it points the way the train is heading.
                bool leftward = a.Speed <= 1f;
                a.Beam.enabled = leftward;
                a.Beam.color = HeadlampColor.WithAlpha(Mathf.Clamp01((night - 0.25f) / 0.5f) * 0.45f * flick);

                // Steam for the older engines; electric trains spark at the wire instead.
                a.PuffTimer -= dt;
                if (_fleetModel >= 2)
                {
                    if (_fleetModel <= 3 && pace > 0.05f && a.PuffTimer <= 0f)
                    {
                        a.PuffTimer = 0.6f + (float)_random.NextDouble() * 2.5f;
                        float roof = 96f * (_fleetModel == 2 ? 0.98f : 0.8f) * scale;
                        float along = a.Cars.Count > 0 ? a.Cars[0].sizeDelta.x * 0.58f : 60f * scale;
                        _ambience.EmitSpark(new Vector2(x + along, _diorama.TrackHeights[a.Slot] * StageHeight + roof));
                    }
                }
                else if (pace > 0.02f && a.PuffTimer <= 0f)
                {
                    a.PuffTimer = Mathf.Lerp(0.35f, 0.12f, pace);
                    float roof = 96f * 0.82f * scale;
                    float along = a.Cars.Count > 0 ? a.Cars[0].sizeDelta.x * 0.35f : 60f * scale;
                    _ambience.EmitPuff(new Vector2(x + along, _diorama.TrackHeights[a.Slot] * StageHeight + roof), 1f - pace * 0.4f);
                }
            }
        }

        private static RectTransform AddCar(RectTransform parent, Texture2D tex, float scale, ref float x)
        {
            RectTransform rt = UiFactory.Rect("Car", parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(tex.width * scale, tex.height * scale);
            rt.anchoredPosition = new Vector2(x, 0f);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.uvRect = new Rect(1f, 0f, -1f, 1f); // mirror: nose to the left
            img.raycastTarget = false;
            x += tex.width * scale - 6f * scale;
            return rt;
        }

        /// <summary>x = 0 docked at the platform, 1 fully off to the right, -1 fully off to the left.</summary>
        private void PlaceTrain(TrainActor actor, float x)
        {
            float length = actor.Root.sizeDelta.x;
            float dock = StageWidth * 0.5f - length * 0.5f;
            float px = x >= 0f ? Mathf.Lerp(dock, StageWidth + 200f, x) : Mathf.Lerp(dock, -length - 200f, -x);
            float railY = _diorama.TrackHeights[actor.Slot] * StageHeight - 4f * _diorama.TrackScales[actor.Slot] * _stageScale;
            actor.Root.anchoredPosition = new Vector2(px, railY);
        }

        // ------------------------------------------------------------------ travellers

        private void UpdateFigures(float dt)
        {
            Station station = _sim.Network.Stations[StationId];
            int platforms = _figures.Count;
            if (platforms == 0) return;
            int total = Mathf.Min(MaxFiguresPerPlatform * platforms, Mathf.CeilToInt(station.Waiting / 3f));

            _figureTimer -= dt;
            if (_figureTimer <= 0f)
            {
                _figureTimer = 0.25f;
                int current = 0;
                foreach (List<Figure> list in _figures) foreach (Figure f in list) if (!f.Leaving) current++;
                if (current < total) AddFigure(_random.Next(platforms), station.WaitingVip > 0 && _random.NextDouble() < 0.2);
                else if (current > total) RemoveFigure(-1, StageWidth * 0.5f);
            }

            for (int p = 0; p < platforms; p++)
            {
                float scale = _diorama.TrackScales[p] * _stageScale;
                foreach (Figure f in _figures[p])
                {
                    if (f.Image == null || f.Leaving) continue;
                    f.Phase += dt;
                    // Travellers drift along the platform now and then, and otherwise stand,
                    // shifting their weight.
                    f.Wait -= dt;
                    if (f.Wait <= 0f)
                    {
                        f.Wait = 4f + (float)_random.NextDouble() * 9f;
                        float step = (30f + (float)_random.NextDouble() * 110f) * scale * (_random.NextDouble() < 0.5 ? -1f : 1f);
                        f.TargetX = Mathf.Clamp(f.X + step, StageWidth * 0.22f, StageWidth * 0.78f);
                    }
                    float dx = f.TargetX - f.X;
                    float walkSpeed = 34f * scale;
                    float bob;
                    if (Mathf.Abs(dx) > 1f)
                    {
                        f.X += Mathf.Clamp(dx, -walkSpeed * dt, walkSpeed * dt);
                        bob = Mathf.Abs(Mathf.Sin(f.Phase * 8.5f)) * 2.4f * scale;
                        bool mirror = dx < 0f;
                        if (mirror != f.Mirrored)
                        {
                            f.Mirrored = mirror;
                            f.Image.uvRect = mirror ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
                        }
                    }
                    else
                    {
                        bob = Mathf.Sin(f.Phase * 1.7f) * 0.8f;
                    }
                    RectTransform rt = f.Image.rectTransform;
                    rt.anchoredPosition = new Vector2(f.X, PlatformY(p) + bob);
                }
            }
        }

        private float PlatformY(int platform) => _diorama.PlatformTops[platform] * StageHeight;

        private void AddFigure(int platform, bool vip)
        {
            float scale = _diorama.TrackScales[platform] * _stageScale;
            Texture2D tex = vip ? _vipTex : _travellerTex[_random.Next(_travellerTex.Length)];
            RectTransform rt = UiFactory.Rect("Traveller", _trackContainers[platform]);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(tex.width * scale * 1.1f, tex.height * scale * 1.1f);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            bool mirrored = _random.NextDouble() < 0.5;
            if (mirrored) img.uvRect = new Rect(1f, 0f, -1f, 1f);
            var f = new Figure
            {
                Image = img,
                X = StageWidth * (0.3f + (float)_random.NextDouble() * 0.4f),
                Phase = (float)_random.NextDouble() * 6f,
                Wait = 1f + (float)_random.NextDouble() * 8f,
                Mirrored = mirrored,
            };
            f.TargetX = f.X;
            img.color = new Color(1f, 1f, 1f, 0f);
            Tweens.To(0f, 1f, 0.6f, a => { if (img != null) img.color = new Color(1f, 1f, 1f, a); }, Ease.OutCubic);
            _figures[platform].Add(f);
        }

        /// <summary>Walks one figure towards targetX and fades it out (boarding or leaving).</summary>
        private void RemoveFigure(int platform, float targetX)
        {
            for (int attempt = 0; attempt < _figures.Count; attempt++)
            {
                int p = platform >= 0 ? platform : _random.Next(_figures.Count);
                List<Figure> list = _figures[p];
                for (int i = 0; i < list.Count; i++)
                {
                    Figure f = list[i];
                    if (f.Leaving || f.Image == null) continue;
                    f.Leaving = true;
                    RawImage img = f.Image;
                    float startX = f.X, y = PlatformY(p);
                    list.RemoveAt(i);
                    Tweens.To(0f, 1f, 0.9f, t =>
                    {
                        if (img == null) return;
                        img.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(startX, targetX, t), y + Mathf.Abs(Mathf.Sin(t * 14f)) * 2f);
                        img.color = new Color(1f, 1f, 1f, 1f - t * t);
                    }, Ease.InOutSine, () => { if (img != null) Destroy(img.gameObject); });
                    return;
                }
                if (platform >= 0) return;
            }
        }

        private void OnTrainArrived(TrainArrival arrival)
        {
            if (!IsShown || arrival.StationId != StationId || _diorama == null) return;
            if (!_trains.TryGetValue(arrival.TrainId, out TrainActor actor)) return;
            float doorX = actor.Root.anchoredPosition.x + actor.Root.sizeDelta.x * 0.5f;
            int boarders = Mathf.Min(6, Mathf.CeilToInt(arrival.Boarded / 4f));
            int slot = Mathf.Min(actor.Slot, _figures.Count - 1);
            for (int i = 0; i < boarders; i++) RemoveFigure(slot, doorX + (float)(_random.NextDouble() - 0.5) * actor.Root.sizeDelta.x * 0.6f);

            double total = arrival.Revenue + arrival.FreightRevenue;
            if (total > 0)
            {
                Vector2 local = new Vector2(doorX - StageWidth * 0.5f + _pan, PlatformY(slot) - StageHeight * 0.5f + 160f * _stageScale);
                Game.Ui?.Floating.SpawnCanvas(_root, local, "+" + NumberFormat.Money(total),
                    arrival.VipDelivered > 0 ? UiTheme.Accent : UiTheme.Moonlight, arrival.VipDelivered > 0);
                Game.Audio?.Play(arrival.VipDelivered > 0 ? "vip" : "coin", 0.6f);
            }
        }
    }
}
