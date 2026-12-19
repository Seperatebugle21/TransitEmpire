using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The world map: painted terrain, fog of war, routes, trains, stations and atmosphere.
    /// Owns no game rules; it only mirrors <see cref="GameSimulation"/> state and reports taps.
    /// The expensive terrain painting runs on a worker thread during the loading screen.
    /// </summary>
    public sealed class WorldMapView : MonoBehaviour
    {
        public event Action<int> StationTapped;
        public event Action EmptyTapped;

        public bool IsBuilt { get; private set; }
        public bool IsShown { get; private set; }

        private GameSimulation _sim;
        private SpriteFactory _sprites;
        private CameraController _cam;
        private Transform _content;

        private TerrainLayer _terrain;
        private FogLayer _fog;
        private RouteLayer _routes;
        private StationLayer _stations;
        private TrainLayer _trains;
        private AtmosphereLayer _atmosphere;
        private WaterLayer _water;
        private SeaLifeLayer _seaLife;
        private WeatherLayer _weather;

        /// <summary>The weather currently shown over the map (for the HUD).</summary>
        public WeatherSample CurrentWeather => _weather != null ? _weather.Current : default;
        private readonly List<TextMeshPro> _continentLabels = new List<TextMeshPro>();
        private readonly List<TextMeshPro> _regionLabels = new List<TextMeshPro>();
        private int _openRegionCount = -1;
        private float _townCheck;
        private readonly List<int> _townLevels = new List<int>();

        /// <summary>The deepest zoom: a few km across, enough to see streets and individual rails.</summary>
        public const float DeepestZoom = 1.3f;

        private int _syncedVersion = -1;
        private bool _viewDirty = true;
        private float _lastUpp;

        public void Initialize(GameSimulation sim, SpriteFactory sprites, CameraController cam)
        {
            _sim = sim;
            _sprites = sprites;
            _cam = cam;
            _content = new GameObject("World Map").transform;
            _content.SetParent(transform, false);
            ConfigureCamera();
            _cam.MinSize = DeepestZoom;
            _cam.Moved += () => _viewDirty = true;
            _sim.WorldExtended += OnWorldExtended;
        }

        /// <summary>Countries were added to the atlas in the background: labels, previews and mist follow.</summary>
        private void OnWorldExtended()
        {
            if (!IsBuilt) return;
            _terrain.OnWorldExtended();
            BuildContinentLabels();
            PaintVisibleCountries();
            RefreshFog();
        }

        /// <summary>Paints opened countries properly and their closed neighbours as soft previews.</summary>
        private void PaintVisibleCountries()
        {
            WorldMap world = _sim.World;
            foreach (Region r in world.Regions)
            {
                if (!r.Generated) continue;
                if (_sim.Exploration.IsRegionUnlocked(r.Id))
                {
                    if (!_terrain.IsRegionPainted(r.Id)) StartCoroutine(_terrain.PaintRegion(r.Id));
                    continue;
                }
                if (_terrain.IsRegionPreviewed(r.Id)) continue;
                foreach (int open in _sim.Exploration.UnlockedRegions)
                {
                    Region o = world.Regions[open];
                    if (Mathf.Abs(o.Column - r.Column) > 1 || Mathf.Abs(o.Row - r.Row) > 1) continue;
                    StartCoroutine(_terrain.PaintRegion(r.Id, null, true));
                    break;
                }
            }
        }

        /// <summary>Builds all map visuals; reports progress 0..1 for the loading screen.</summary>
        public IEnumerator Build(Action<float> progress)
        {
            WorldMap world = _sim.World;
            bool lowPower = Application.isMobilePlatform;
            int terrainWidth = lowPower ? 2048 : 2560;

            progress?.Invoke(0.05f);
            _terrain = new TerrainLayer(_content, _sprites, world, lowPower);
            _terrain.SetOpenTest(_sim.Exploration.IsPointInUnlockedRegion);
            var open = new List<int>(_sim.Exploration.UnlockedRegions);
            open.Sort();
            for (int i = 0; i < open.Count; i++)
            {
                int index = i;
                yield return _terrain.PaintRegion(open[i], f => progress?.Invoke(0.05f + 0.7f * (index + f) / open.Count));
            }
            progress?.Invoke(0.75f);
            yield return null;

            _atmosphere = new AtmosphereLayer(_content, _sprites, world, lowPower);
            _water = new WaterLayer(_content, _sprites, world);
            foreach (int r in open) yield return _water.Build(_sprites, world, lowPower ? 512 : 768, r);
            _seaLife = new SeaLifeLayer(_content, _sprites, world, _sim.Exploration.IsPointInUnlockedRegion, lowPower);
            _weather = new WeatherLayer(_content, _sprites, lowPower);
            _routes = new RouteLayer(_content, _sprites);
            _stations = new StationLayer(_content, _sprites, _sim.Data);
            _trains = new TrainLayer(_content, _sprites);
            _fog = new FogLayer(_content, _sprites, world, lowPower ? 1280 : 1792);
            progress?.Invoke(0.8f);
            yield return _fog.Build(_sim.Network.Stations, _sim.Exploration.IsUnlocked, _sim.Exploration.IsRegionUnlocked);
            progress?.Invoke(0.95f);

            BuildContinentLabels();
            BuildRegionLabels();
            _openRegionCount = _sim.Exploration.UnlockedRegionCount;
            _atmosphere.Area = _cam.Bounds;
            UpdateTowns(true);
            Sync();
            IsBuilt = true;
            PaintVisibleCountries();
            progress?.Invoke(1f);
        }

        /// <summary>Adds labels for continents that have none yet (more appear as the atlas grows).</summary>
        private void BuildContinentLabels()
        {
            for (int i = _continentLabels.Count; i < _sim.World.Continents.Count; i++)
            {
                Continent c = _sim.World.Continents[i];
                TextMeshPro label = MapUtil.CreateLabel("Continent " + c.Name, _content, UiTheme.Condensed, MapSorting.ContinentLabels, 60f, UiTheme.Moonlight);
                label.text = c.Name.ToUpperInvariant();
                label.characterSpacing = 40f;
                label.transform.position = new Vector3(c.Center.x, c.Center.y, 0f);
                label.rectTransform.sizeDelta = new Vector2(1200f, 100f);
                Material outlined = MapUtil.OutlinedMaterial(label.font);
                if (outlined != null) label.fontSharedMaterial = outlined;
                _continentLabels.Add(label);
            }
        }

        private void BuildRegionLabels()
        {
            foreach (Region r in _sim.World.Regions)
            {
                TextMeshPro label = MapUtil.CreateLabel("Country " + r.Name, _content, UiTheme.Condensed, MapSorting.RegionLabels, 60f, UiTheme.Moonlight);
                label.text = r.Name.ToUpperInvariant();
                label.characterSpacing = 70f;
                label.transform.position = new Vector3(r.Center.x, r.MaxY - (r.MaxY - r.MinY) * 0.08f, 0f);
                label.rectTransform.sizeDelta = new Vector2(1800f, 100f);
                Material outlined = MapUtil.OutlinedMaterial(label.font);
                if (outlined != null) label.fontSharedMaterial = outlined;
                label.enabled = false;
                _regionLabels.Add(label);
            }
        }

        /// <summary>Limits the camera to the opened countries.</summary>
        private void ConfigureCamera()
        {
            var rects = new List<Rect>();
            foreach (Region r in _sim.World.Regions)
                if (_sim.Exploration.IsRegionUnlocked(r.Id)) rects.Add(Rect.MinMaxRect(r.MinX, r.MinY, r.MaxX, r.MaxY));
            if (rects.Count == 0) rects.Add(new Rect(0, 0, _sim.World.Width, _sim.World.Height));
            _cam.ConfigureRegions(rects);
        }

        /// <summary>Cities painted into the close-up terrain (rebuilt when cities appear or grow).</summary>
        private void UpdateTowns(bool force)
        {
            List<Station> stations = _sim.Network.Stations;
            bool changed = force || _townLevels.Count != stations.Count;
            if (!changed)
                for (int i = 0; i < stations.Count; i++)
                    if (_townLevels[i] != _sim.CityLevels.Level(stations[i])) { changed = true; break; }
            if (!changed) return;
            _townLevels.Clear();
            var towns = new TownSpot[stations.Count];
            for (int i = 0; i < stations.Count; i++)
            {
                int level = _sim.CityLevels.Level(stations[i]);
                _townLevels.Add(level);
                towns[i] = new TownSpot
                {
                    Position = stations[i].Position,
                    Level = level,
                    Seed = MathUtil.Hash(_sim.Seed, stations[i].Id, 0x70),
                    Angle = MainLineAngle(stations[i]),
                    Style = _sim.World.RegionOfContinent(stations[i].ContinentId)?.Style ?? 0,
                };
            }
            _terrain.SetTowns(towns);
        }

        /// <summary>Direction of the station's first line where it leaves town (the yard is laid along it).</summary>
        private float MainLineAngle(Station s)
        {
            if (s.RouteIds.Count == 0) return (MathUtil.Hash(_sim.Seed, s.Id) & 1023) / 1023f * Mathf.PI;
            Route r = _sim.Network.Routes[s.RouteIds[0]];
            if (r.Path.Count < 2) return 0f;
            int k = Mathf.Min(2, r.Path.Count - 1);
            Vec2 a = r.A == s.Id ? r.Path[0] : r.Path[r.Path.Count - 1];
            Vec2 b = r.A == s.Id ? r.Path[k] : r.Path[r.Path.Count - 1 - k];
            return Mathf.Atan2(b.y - a.y, b.x - a.x);
        }

        /// <summary>A new country opened: paint it, open the camera and lift the mist.</summary>
        private void OnRegionsChanged()
        {
            _openRegionCount = _sim.Exploration.UnlockedRegionCount;
            ConfigureCamera();
            _atmosphere.Area = _cam.Bounds;
            foreach (int r in _sim.Exploration.UnlockedRegions)
                StartCoroutine(_water.Build(_sprites, _sim.World, Application.isMobilePlatform ? 512 : 768, r));
            PaintVisibleCountries();
            RefreshFog();
        }

        public void Show(bool show)
        {
            IsShown = show;
            _content.gameObject.SetActive(show);
            if (show) _viewDirty = true;
        }

        /// <summary>Creates visuals for stations and routes added since the last sync.</summary>
        public void Sync()
        {
            if (_routes == null) return;
            _routes.Sync(_sim.Network);
            _stations.Sync(_sim.Network);
            _syncedVersion = _sim.Network.Version;
            _viewDirty = true;
        }

        private void LateUpdate()
        {
            if (!IsBuilt || !IsShown) return;
            if (_syncedVersion != _sim.Network.Version) Sync();
            if (_openRegionCount != _sim.Exploration.UnlockedRegionCount) OnRegionsChanged();
            _townCheck -= Time.unscaledDeltaTime;
            if (_townCheck <= 0f)
            {
                _townCheck = 1f;
                UpdateTowns(false);
            }
            _terrain.UpdateView(_cam);

            float upp = _cam.Size * 2f / Mathf.Max(1, Screen.height);
            if (_viewDirty || !Mathf.Approximately(upp, _lastUpp))
            {
                _routes.UpdateWidths(upp, _cam.DeepZoomT, _cam.VisibleRect());
                UpdateContinentLabels();
                UpdateRegionLabels();
                _lastUpp = upp;
            }
            float night = 1f - _sim.Clock.Daylight;
            _stations.UpdateView(_cam, _sim.Network.Stations, night, _sim.CityLevels);
            _stations.Spin(Time.unscaledDeltaTime);
            _trains.UpdateView(_cam, _sim, night);
            _atmosphere.UpdateView(_cam, night, Time.deltaTime, _sim.Clock.Hour);
            _water.UpdateView(_cam, night);
            _seaLife.UpdateView(_cam, _sim.Network.Stations, night, Time.deltaTime);
            _weather.UpdateView(_cam, _sim, night, Time.deltaTime);
            _viewDirty = false;
        }

        private void UpdateContinentLabels()
        {
            float zoomT = _cam.ZoomT;
            float alpha = Mathf.InverseLerp(0.55f, 0.85f, zoomT) * 0.55f;
            int next = _sim.NextContinent;
            for (int i = 0; i < _continentLabels.Count; i++)
            {
                TextMeshPro label = _continentLabels[i];
                bool known = (_sim.Exploration.IsUnlocked(i) || i == next) && _sim.Exploration.IsRegionUnlocked(_sim.World.Continents[i].RegionId);
                float a = known ? alpha : 0f;
                label.enabled = a > 0.01f;
                if (!label.enabled) continue;
                label.alpha = _sim.Exploration.IsUnlocked(i) ? a : a * 0.55f;
                // World-unit font sizing: keep the label a constant fraction of the screen.
                float upp = _cam.Size * 2f / Mathf.Max(1, Screen.height);
                label.transform.localScale = Vector3.one * (upp * 34f * MapUtil.ScreenScale / 6f);
            }
        }

        private void UpdateRegionLabels()
        {
            // Country names appear when the camera rises above the continents.
            float alpha = Mathf.InverseLerp(0.82f, 1f, _cam.ZoomT) * 0.7f + Mathf.InverseLerp(2600f, 5000f, _cam.Size) * 0.3f;
            int next = _sim.NextRegion;
            float upp = _cam.Size * 2f / Mathf.Max(1, Screen.height);
            for (int i = 0; i < _regionLabels.Count; i++)
            {
                TextMeshPro label = _regionLabels[i];
                bool open = _sim.Exploration.IsRegionUnlocked(i);
                float a = open ? alpha : (i == next ? alpha * 0.5f : 0f);
                label.enabled = a > 0.01f && _sim.World.Regions.Count > 1;
                if (!label.enabled) continue;
                label.alpha = a;
                label.text = open || i != next ? _sim.World.Regions[i].Name.ToUpperInvariant() : "? " + _sim.World.Regions[i].Name.ToUpperInvariant() + " ?";
                label.transform.localScale = Vector3.one * (upp * 44f * MapUtil.ScreenScale / 6f);
            }
        }

        // ------------------------------------------------------------------ interaction

        public void HandleTap(Vector2 screen)
        {
            if (!IsBuilt || !IsShown) return;
            int id = _stations.Pick(_cam, screen);
            if (id >= 0) StationTapped?.Invoke(id);
            else EmptyTapped?.Invoke();
        }

        public void Select(int stationId) => _stations?.Select(stationId);

        public Vector2 StationPosition(int stationId) => _sim.Network.Stations[stationId].Position.ToWorld();

        /// <summary>
        /// Discovery sequence on the map: the camera glides to frame both cities, the new line
        /// inks itself outwards, the city medallion pops in with pulses and the mist lifts.
        /// </summary>
        /// <summary>Creates the new city's visuals hidden, so nothing pops before the reveal.</summary>
        public void PrepareDiscovery(DiscoveryResult result)
        {
            Sync();
            _stations.SetHidden(result.StationId, true);
            _routes.SetRouteVisible(result.RouteId, false);
        }

        public void PlayDiscovery(DiscoveryResult result, Action done)
        {
            PrepareDiscovery(result);
            Station station = _sim.Network.Stations[result.StationId];
            Vector2 target = station.Position.ToWorld();
            Vector2 from = result.ConnectedToStationId >= 0 ? StationPosition(result.ConnectedToStationId) : target;
            Vector2 mid = (target + from) * 0.5f;
            float span = Mathf.Max(Vector2.Distance(target, from) * 0.75f, 160f);
            if (result.NewContinent) span = Mathf.Max(span, 600f);
            if (result.NewRegion)
            {
                // Open the camera and paint the new country before flying there.
                OnRegionsChanged();
                span = Mathf.Max(span, Vector2.Distance(target, from) * 0.6f, 1400f);
            }

            _cam.FocusOn(mid, span, 1.1f, Ease.InOutCubic, () =>
            {
                _fog.Refresh(this, _sim.Network.Stations, _sim.Exploration.IsUnlocked, _sim.Exploration.IsRegionUnlocked);
                _routes.SetRouteVisible(result.RouteId, true);
                Route route = result.RouteId >= 0 && result.RouteId < _sim.Network.Routes.Count ? _sim.Network.Routes[result.RouteId] : null;
                bool fromA = route == null || route.A == result.ConnectedToStationId;
                _routes.DrawIn(result.RouteId, fromA, result.NewContinent ? 1.8f : 1.1f, () =>
                {
                    _stations.PlayDiscovery(result.StationId);
                    Game.Audio?.Play("discover");
                    _cam.FocusOn(target, Mathf.Min(span, 220f), 0.9f, Ease.InOutCubic, done);
                });
            });
        }

        /// <summary>
        /// A discovery without the cinematic (the survey office): the new line draws itself in and
        /// the city pops up wherever the camera happens to be.
        /// </summary>
        public void QuickDiscovery(DiscoveryResult result)
        {
            if (!IsBuilt) return;
            PrepareDiscovery(result);
            if (result.NewRegion) OnRegionsChanged();
            _fog.Refresh(this, _sim.Network.Stations, _sim.Exploration.IsUnlocked, _sim.Exploration.IsRegionUnlocked);
            _routes.SetRouteVisible(result.RouteId, true);
            Route route = result.RouteId >= 0 && result.RouteId < _sim.Network.Routes.Count ? _sim.Network.Routes[result.RouteId] : null;
            bool fromA = route == null || route.A == result.ConnectedToStationId;
            if (route == null)
            {
                _stations.PlayDiscovery(result.StationId);
                return;
            }
            _routes.DrawIn(result.RouteId, fromA, 0.9f, () => _stations.PlayDiscovery(result.StationId));
        }

        public void RefreshFog() => _fog?.Refresh(this, _sim.Network.Stations, _sim.Exploration.IsUnlocked, _sim.Exploration.IsRegionUnlocked, 0.01f);

        private void OnDestroy()
        {
            if (_sim != null) _sim.WorldExtended -= OnWorldExtended;
            _terrain?.Dispose();
        }

        /// <summary>Frames the whole explored network.</summary>
        public void FrameNetwork(bool animated)
        {
            List<Station> stations = _sim.Network.Stations;
            if (stations.Count == 0) return;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Station s in stations)
            {
                minX = Mathf.Min(minX, s.Position.x); maxX = Mathf.Max(maxX, s.Position.x);
                minY = Mathf.Min(minY, s.Position.y); maxY = Mathf.Max(maxY, s.Position.y);
            }
            var center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            float size = Mathf.Max((maxY - minY) * 0.5f + 140f, ((maxX - minX) * 0.5f + 180f) / Mathf.Max(0.5f, _cam.Cam.aspect), 200f);
            if (animated) _cam.FocusOn(center, size, 0.9f);
            else _cam.SetView(center, size);
        }
    }
}
