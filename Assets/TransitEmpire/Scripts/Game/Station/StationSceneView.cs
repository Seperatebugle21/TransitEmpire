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
            public int ClassId = -1;
            public int Generation;
            /// <summary>Chimney or pantograph position as a fraction of the (mirrored) leading car.</summary>
            public float StackU = 0.35f;
            public bool Seen;
            public readonly List<RectTransform> Cars = new List<RectTransform>();
            public RawImage Lamp, Beam;
            public float LastX = float.NaN, Speed, PuffTimer, Phase;
        }

        private sealed class Figure
        {
            public RawImage Image;
            public int Platform;
            /// <summary>Depth on the platform slab: 0 at the back edge, 1 at the front.</summary>
            public float Lane;
            public float X, TargetX, Wait, Stride, Idle, Speed, Height, Delay;
            public float Appear, Fade = 1f;
            public bool Mirrored;
            public int Frame = -1;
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
        private RectTransform[] _figureContainers = Array.Empty<RectTransform>();
        /// <summary>Side views per train class (engine, carriage), made when a class first appears here.</summary>
        private readonly Dictionary<int, Texture2D[]> _classTex = new Dictionary<int, Texture2D[]>();
        /// <summary>Traveller sheets (walk and idle frames), painted on a worker thread at start-up.</summary>
        private const int FigurePixels = 96;
        private readonly Texture2D[] _figureTex = new Texture2D[FigureArt.Variants];
        private Texture2D _vipFigureTex;
        private byte[][] _figureBytes;
        private byte[] _vipFigureBytes;
        private volatile bool _figuresPainted;
        /// <summary>Travellers walking to a train door or an exit; they fade out when they get there.</summary>
        private readonly List<Figure> _leaving = new List<Figure>();
        private bool _initialFill;
        private static readonly int[] IdlePattern = { 0, 1, 0, 1, 0, 0, 2, 2, 2, 0, 1, 0, 3, 3, 0, 1 };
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

            Task.Run(() =>
            {
                try
                {
                    var all = new byte[FigureArt.Variants][];
                    for (int v = 0; v < all.Length; v++) all[v] = FigureArt.Sheet(v, false, FigurePixels).ToRgba32();
                    _vipFigureBytes = FigureArt.Sheet(5, true, FigurePixels).ToRgba32();
                    _figureBytes = all;
                    _figuresPainted = true;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });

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

        private Texture2D[] TexturesFor(TrainClass c)
        {
            if (_classTex.TryGetValue(c.Id, out Texture2D[] tex)) return tex;
            tex = new[]
            {
                _sprites.ToTexture(TrainArt.Locomotive(c), "scene_loco_" + c.Id),
                _sprites.ToTexture(TrainArt.Carriage(c), "scene_car_" + c.Id),
            };
            _classTex[c.Id] = tex;
            return tex;
        }

        private void ReleaseClassTextures()
        {
            foreach (Texture2D[] pair in _classTex.Values) foreach (Texture2D t in pair) _sprites.Release(t);
            _classTex.Clear();
        }

        private int PlatformsFor(int stationId) => Mathf.Clamp(_sim.Trains.Platforms(_sim.Network.Stations[stationId]), 1, 3);

        /// <summary>Re-renders the scene, e.g. after a platform upgrade.</summary>
        public void Reload() { if (StationId >= 0) Load(StationId); }

        private void Load(int stationId)
        {
            StationId = stationId;
            Station station = _sim.Network.Stations[stationId];
            int platforms = PlatformsFor(stationId);
            string theme = _sim.Data.Themes[station.ThemeIndex].id;
            int seed = MathUtil.Hash(_sim.Seed, 0x5CE7E, station.Id);
            SiteFeature features = station.Features;
            int token = ++_buildToken;
            int level = _sim.CityLevels.Level(station);
            int style = _sim.World.RegionOfContinent(station.ContinentId)?.Style ?? 0;
            StationType type = _sim.StationTypeOf(station);
            _builtType = type != null ? type.Id : -1;
            // The classes now serving this station are painted with the scene, off the main thread.
            var classes = new List<TrainClass>();
            foreach (int routeId in station.RouteIds)
                foreach (int trainId in _sim.Network.Routes[routeId].TrainIds)
                {
                    TrainClass c = _sim.ClassOf(_sim.Trains.Trains[trainId]);
                    if (c != null && !classes.Contains(c) && classes.Count < 12) classes.Add(c);
                }
            StartCoroutine(Build(token, theme, features, platforms, seed, level, style, type, classes));
        }

        /// <summary>The station building shown (it is rebuilt grander when the city grows a grade).</summary>
        private int _builtType = -1;

        /// <summary>Reloads the scene if the shown station's building changed (its city reached a new grade).</summary>
        public void RefreshBuilding()
        {
            if (StationId < 0 || StationId >= _sim.Network.Stations.Count) return;
            StationType type = _sim.StationTypeOf(_sim.Network.Stations[StationId]);
            if (type != null && type.Id != _builtType) Load(StationId);
        }

        private IEnumerator Build(int token, string theme, SiteFeature features, int platforms, int seed, int level, int style, StationType type,
            List<TrainClass> classes)
        {
            DioramaLayers layers = null;
            byte[][] bytes = null;
            var painted = new List<(TrainClass cls, PImage loco, PImage car)>();
            Task task = Task.Run(() =>
            {
                layers = DioramaRenderer.Render(theme, features, platforms, seed, (int)ImageWidth, (int)ImageHeight, level, style, -1, type);
                PImage[] all = { layers.Sky, layers.Far, layers.Mid, layers.City, layers.Shed, layers.Platform };
                bytes = new byte[all.Length][];
                for (int i = 0; i < all.Length; i++) bytes[i] = all[i].ToRgba32();
                foreach (TrainClass c in classes) painted.Add((c, TrainArt.Locomotive(c), TrainArt.Carriage(c)));
            });
            while (!task.IsCompleted) yield return null;
            if (token != _buildToken) yield break;
            if (task.Exception != null)
            {
                Debug.LogException(task.Exception);
                yield break;
            }
            ClearScene();
            foreach ((TrainClass cls, PImage loco, PImage car) in painted)
                _classTex[cls.Id] = new[] { _sprites.ToTexture(loco, "scene_loco_" + cls.Id), _sprites.ToTexture(car, "scene_car_" + cls.Id) };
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
            foreach (TrainActor a in _trainPool) if (a.Root != null) Destroy(a.Root.gameObject);
            _trainPool.Clear();
            ReleaseClassTextures();
            foreach (List<Figure> list in _figures) foreach (Figure f in list) if (f.Image != null) Destroy(f.Image.gameObject);
            _figures.Clear();
            foreach (Figure f in _leaving) if (f.Image != null) Destroy(f.Image.gameObject);
            _leaving.Clear();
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
            _figureContainers = new RectTransform[tracks];
            for (int t = 0; t < tracks; t++)
            {
                // Trains first, then the travellers standing on the platform in front of them.
                RectTransform track = UiFactory.Rect("Track " + t, _stage).Stretch();
                _trackContainers[t] = UiFactory.Rect("Trains", track).Stretch();
                _figureContainers[t] = UiFactory.Rect("Travellers", track).Stretch();
                _figures.Add(new List<Figure>());
            }
            _initialFill = true;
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

                    TrainClass cls = _sim.ClassOf(train);
                    if (_trains.TryGetValue(trainId, out TrainActor actor) && cls != null && actor.ClassId != cls.Id)
                    {
                        // The fleet moved on a generation while this train was in view: repaint it.
                        Destroy(actor.Root.gameObject);
                        _trains.Remove(trainId);
                        actor = null;
                    }
                    if (actor == null)
                    {
                        actor = Spawn(FreeSlot(), cls);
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

        private TrainActor Spawn(int slot, TrainClass cls)
        {
            TrainActor actor = null;
            int classId = cls != null ? cls.Id : -1;
            while (_trainPool.Count > 0 && actor == null)
            {
                TrainActor pooled = _trainPool.Pop();
                if (pooled.Slot == slot && pooled.ClassId == classId) actor = pooled;
                else Destroy(pooled.Root.gameObject);
            }
            if (actor == null)
            {
                actor = new TrainActor { Slot = slot, ClassId = classId, Generation = cls != null ? cls.Generation : 0 };
                actor.Root = UiFactory.Rect("Train", _trackContainers[slot]);
                actor.Group = actor.Root.gameObject.AddComponent<CanvasGroup>();
                float scale = _diorama.TrackScales[slot] * _stageScale;
                // Trains travel right to left, so the locomotive leads on the left (mirrored art).
                float x = 0f;
                Texture2D[] tex = cls != null ? TexturesFor(cls) : TexturesFor(_sim.TrainClasses.OfRegion(0)[0]);
                actor.Cars.Add(AddCar(actor.Root, tex[0], scale, ref x));
                for (int i = 0; i < _carriages; i++) actor.Cars.Add(AddCar(actor.Root, tex[1], scale, ref x));
                // Where smoke or sparks leave the leading car (the art is mirrored, nose on the left).
                float len = Mathf.Max(1f, tex[0].width);
                actor.StackU = actor.Generation == 0 ? 24f / len : actor.Generation == 1 ? 0.45f : actor.Generation == 2 ? 0.25f : 0.5f;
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

                // Steam engines puff from the chimney (harder when working), diesels breathe a thin
                // exhaust, electrics spark at the wire; streamliners and maglevs pass silently.
                a.PuffTimer -= dt;
                float along = a.Cars.Count > 0 ? a.Cars[0].sizeDelta.x * a.StackU : 60f * scale;
                float trackY = _diorama.TrackHeights[a.Slot] * StageHeight;
                switch (a.Generation)
                {
                    case 0:
                        if ((pace > 0.02f || _random.NextDouble() < dt * 0.4) && a.PuffTimer <= 0f)
                        {
                            a.PuffTimer = pace > 0.02f ? Mathf.Lerp(0.35f, 0.12f, pace) : 1.6f;
                            _ambience.EmitPuff(new Vector2(x + along, trackY + 92f * scale), pace > 0.02f ? 1f - pace * 0.4f : 0.45f);
                        }
                        break;
                    case 1:
                        if (pace > 0.02f && a.PuffTimer <= 0f)
                        {
                            a.PuffTimer = Mathf.Lerp(0.9f, 0.4f, pace);
                            _ambience.EmitPuff(new Vector2(x + along, trackY + 84f * scale), 0.35f);
                        }
                        break;
                    case 2:
                        if (pace > 0.05f && a.PuffTimer <= 0f)
                        {
                            a.PuffTimer = 0.6f + (float)_random.NextDouble() * 2.5f;
                            _ambience.EmitSpark(new Vector2(x + along, trackY + 94f * scale));
                        }
                        break;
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

        private Texture2D FigureTexture(int variant, bool vip)
        {
            if (!_figuresPainted) return null;
            int w = FigureArt.FrameWidth(FigurePixels) * FigureArt.Frames;
            if (vip)
            {
                if (_vipFigureTex == null && _vipFigureBytes != null)
                {
                    _vipFigureTex = _sprites.ToTexture(_vipFigureBytes, w, FigurePixels, "scene_traveller_vip");
                    _vipFigureBytes = null;
                }
                return _vipFigureTex;
            }
            if (_figureTex[variant] == null && _figureBytes[variant] != null)
            {
                _figureTex[variant] = _sprites.ToTexture(_figureBytes[variant], w, FigurePixels, "scene_traveller_" + variant);
                _figureBytes[variant] = null;
            }
            return _figureTex[variant];
        }

        private float FigureScale(int platform) => _diorama.TrackScales[platform] * _stageScale;

        /// <summary>The two ends of the platform where travellers come and go (just beyond the view at rest).</summary>
        private float ExitX(float fromX) => fromX < StageWidth * 0.5f ? StageWidth * 0.1f : StageWidth * 0.9f;

        private void UpdateFigures(float dt)
        {
            Station station = _sim.Network.Stations[StationId];
            int platforms = _figures.Count;
            if (platforms == 0 || !_figuresPainted) return;
            int total = Mathf.Min(MaxFiguresPerPlatform * platforms, Mathf.CeilToInt(station.Waiting / 3f));

            _figureTimer -= dt;
            if (_figureTimer <= 0f)
            {
                int current = 0;
                foreach (List<Figure> list in _figures) current += list.Count;
                // The first crowd is simply there when the scene opens; later travellers walk in.
                _figureTimer = _initialFill ? 0.04f : 0.6f + (float)_random.NextDouble() * 0.9f;
                if (current < total) AddFigure(_random.Next(platforms), station.WaitingVip > 0 && _random.NextDouble() < 0.2, !_initialFill);
                else
                {
                    _initialFill = false;
                    if (current > total) RemoveFigure(-1, float.NaN, 0f);
                }
            }

            for (int p = 0; p < platforms; p++)
            {
                float scale = FigureScale(p);
                foreach (Figure f in _figures[p])
                {
                    if (f.Image == null) continue;
                    // Now and then a traveller strolls a little way along the platform.
                    f.Wait -= dt;
                    if (f.Wait <= 0f)
                    {
                        f.Wait = 5f + (float)_random.NextDouble() * 12f;
                        float step = (30f + (float)_random.NextDouble() * 120f) * scale * (_random.NextDouble() < 0.5 ? -1f : 1f);
                        f.TargetX = Mathf.Clamp(f.X + step, StageWidth * 0.22f, StageWidth * 0.78f);
                    }
                    StepFigure(f, dt, 1f);
                    f.Appear = Mathf.Min(1f, f.Appear + dt / 0.5f);
                    PlaceFigure(f);
                }
            }

            for (int i = _leaving.Count - 1; i >= 0; i--)
            {
                Figure f = _leaving[i];
                if (f.Image == null) { _leaving.RemoveAt(i); continue; }
                if (f.Delay > 0f)
                {
                    f.Delay -= dt;
                    continue;
                }
                bool arrived = StepFigure(f, dt, 1.25f);
                f.Appear = Mathf.Min(1f, f.Appear + dt / 0.3f);
                if (arrived) f.Fade -= dt / 0.35f;
                if (f.Fade <= 0f)
                {
                    Destroy(f.Image.gameObject);
                    _leaving.RemoveAt(i);
                    continue;
                }
                PlaceFigure(f);
            }
        }

        /// <summary>
        /// Moves a traveller towards its target. Walk frames follow the distance covered (one gait
        /// cycle per 0.8 body heights), so the feet are planted rather than sliding; standing
        /// travellers breathe, shift their weight and glance about. True once standing at the target.
        /// </summary>
        private bool StepFigure(Figure f, float dt, float hurry)
        {
            float dx = f.TargetX - f.X;
            if (Mathf.Abs(dx) > 0.5f)
            {
                float move = Mathf.Clamp(dx, -f.Speed * hurry * dt, f.Speed * hurry * dt);
                f.X += move;
                f.Stride += Mathf.Abs(move);
                int frame = (int)(f.Stride / (f.Height * 0.8f) * FigureArt.WalkFrames) % FigureArt.WalkFrames;
                SetFrame(f, frame, dx < 0f);
                return false;
            }
            f.Idle += dt;
            int idle = IdlePattern[(int)(f.Idle / 0.6f) % IdlePattern.Length];
            SetFrame(f, FigureArt.WalkFrames + idle, f.Mirrored);
            return true;
        }

        private static void SetFrame(Figure f, int frame, bool mirrored)
        {
            if (frame == f.Frame && mirrored == f.Mirrored) return;
            f.Frame = frame;
            f.Mirrored = mirrored;
            const float w = 1f / FigureArt.Frames;
            f.Image.uvRect = mirrored ? new Rect((frame + 1) * w, 0f, -w, 1f) : new Rect(frame * w, 0f, w, 1f);
        }

        private void PlaceFigure(Figure f)
        {
            float y = PlatformY(f.Platform) - f.Lane * 7f * FigureScale(f.Platform);
            f.Image.rectTransform.anchoredPosition = new Vector2(f.X, y);
            float a = Mathf.Min(f.Appear, f.Fade);
            f.Image.color = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
        }

        private float PlatformY(int platform) => _diorama.PlatformTops[platform] * StageHeight;

        /// <summary>A new traveller on <paramref name="platform"/>: standing there already, or walking in from an end.</summary>
        private Figure CreateFigure(int platform, bool vip, float x)
        {
            Texture2D tex = FigureTexture(vip ? 0 : _random.Next(FigureArt.Variants), vip);
            if (tex == null) return null;
            float scale = FigureScale(platform);
            float lane = (float)_random.NextDouble();
            float height = 64f * scale * 1.1f * (0.96f + lane * 0.08f);
            RectTransform rt = UiFactory.Rect("Traveller", _figureContainers[platform]);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(height * FigureArt.FrameWidth(FigurePixels) / FigurePixels, height);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            var f = new Figure
            {
                Image = img,
                Platform = platform,
                Lane = lane,
                X = x,
                TargetX = x,
                Height = height,
                Speed = height * (0.7f + (float)_random.NextDouble() * 0.2f),
                Idle = (float)_random.NextDouble() * 10f,
                Wait = 1f + (float)_random.NextDouble() * 8f,
            };
            SetFrame(f, FigureArt.WalkFrames, _random.NextDouble() < 0.5);
            return f;
        }

        private void AddFigure(int platform, bool vip, bool walkIn)
        {
            float spot = StageWidth * (0.28f + (float)_random.NextDouble() * 0.44f);
            float x = walkIn ? (_random.NextDouble() < 0.5 ? StageWidth * 0.1f : StageWidth * 0.9f) : spot;
            Figure f = CreateFigure(platform, vip, x);
            if (f == null) return;
            f.TargetX = spot;
            f.Wait = 8f + (float)_random.NextDouble() * 8f;
            if (walkIn) f.Appear = 0.6f;
            List<Figure> list = _figures[platform];
            list.Add(f);
            // Draw the back of the platform first so nearer travellers overlap farther ones.
            list.Sort((a, b) => a.Lane.CompareTo(b.Lane));
            foreach (Figure g in list) if (g.Image != null) g.Image.transform.SetAsLastSibling();
        }

        /// <summary>
        /// Sends one waiting traveller off: to <paramref name="targetX"/> (a train door), or to the
        /// nearer end of the platform when it is NaN. They fade out when they get there.
        /// </summary>
        private void RemoveFigure(int platform, float targetX, float delay)
        {
            for (int attempt = 0; attempt < _figures.Count; attempt++)
            {
                int p = platform >= 0 ? platform : _random.Next(_figures.Count);
                List<Figure> list = _figures[p];
                if (list.Count > 0)
                {
                    // The traveller nearest the door goes first.
                    int best = 0;
                    if (!float.IsNaN(targetX))
                        for (int i = 1; i < list.Count; i++)
                            if (Mathf.Abs(list[i].X - targetX) < Mathf.Abs(list[best].X - targetX)) best = i;
                    Figure f = list[best];
                    list.RemoveAt(best);
                    f.TargetX = float.IsNaN(targetX) ? ExitX(f.X) : targetX;
                    f.Delay = delay;
                    _leaving.Add(f);
                    return;
                }
                if (platform >= 0) return;
            }
        }

        /// <summary>Travellers stepping off an arriving train and walking to the platform ends.</summary>
        private void AddAlighting(int platform, float trainX, float trainWidth, int count, bool vip)
        {
            for (int i = 0; i < count && _leaving.Count < 30; i++)
            {
                float door = trainX + trainWidth * (0.2f + (float)_random.NextDouble() * 0.7f);
                Figure f = CreateFigure(platform, vip && i == 0, door);
                if (f == null) return;
                f.TargetX = ExitX(door);
                f.Delay = 0.35f + i * 0.3f + (float)_random.NextDouble() * 0.25f;
                f.Lane = Mathf.Min(f.Lane, 0.35f); // they step down at the platform edge, by the train
                _leaving.Add(f);
            }
        }

        private void OnTrainArrived(TrainArrival arrival)
        {
            if (!IsShown || arrival.StationId != StationId || _diorama == null || _figures.Count == 0) return;
            if (!_trains.TryGetValue(arrival.TrainId, out TrainActor actor)) return;
            float trainX = actor.Root.anchoredPosition.x, trainWidth = actor.Root.sizeDelta.x;
            float doorX = trainX + trainWidth * 0.5f;
            int slot = Mathf.Min(actor.Slot, _figures.Count - 1);
            // First those arriving step down, then the waiting crowd boards.
            int alighting = Mathf.Min(5, Mathf.CeilToInt((arrival.Delivered + arrival.Transferred) / 5f));
            AddAlighting(slot, trainX, trainWidth, alighting, arrival.VipDelivered > 0);
            int boarders = Mathf.Min(6, Mathf.CeilToInt(arrival.Boarded / 4f));
            for (int i = 0; i < boarders; i++)
                RemoveFigure(slot, trainX + trainWidth * (0.2f + (float)_random.NextDouble() * 0.7f), 1.1f + i * 0.35f);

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
