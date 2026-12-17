using System.Collections.Generic;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Station markers (theme glyph in a lantern-lit medallion), their names, night glows, the
    /// selection ring and discovery pulses. Everything keeps a constant screen size; labels are
    /// decluttered greedily so bigger cities win when names would overlap.
    /// </summary>
    public sealed class StationLayer
    {
        private sealed class Marker
        {
            public Transform Root;
            public SpriteRenderer Icon, Glow, Town;
            public TextMeshPro Label;
            public float Pop = 1f;
            public bool LabelVisible = true;
            public float LabelAlpha = 1f;
            public float Flicker;
        }

        private readonly Transform _root;
        private readonly SpriteFactory _sprites;
        private readonly GameData _data;
        private readonly List<Marker> _markers = new List<Marker>();
        private readonly SpriteRenderer _selection;
        private readonly List<int> _order = new List<int>();
        private readonly List<Rect> _placed = new List<Rect>();
        private int _selected = -1;
        private float _scale = 1f;
        private float _declutterTimer;

        public const float MarkerPixels = 46f;
        private static readonly Color LampColor = Conversions.Hex("#F0C98A");

        public StationLayer(Transform parent, SpriteFactory sprites, GameData data)
        {
            _root = new GameObject("Stations").transform;
            _root.SetParent(parent, false);
            _sprites = sprites;
            _data = data;
            _selection = MapUtil.CreateSprite("Selection", _root, sprites.SelectionRing, MapSorting.Selection, UiTheme.Accent.WithAlpha(0.9f));
            _selection.gameObject.SetActive(false);
        }

        public int Count => _markers.Count;

        public void Sync(TransportNetwork network)
        {
            while (_markers.Count < network.Stations.Count) _markers.Add(Create(network.Stations[_markers.Count]));
        }

        private Marker Create(Station s)
        {
            ThemeDefinition theme = _data.Themes[s.ThemeIndex];
            var m = new Marker { Root = new GameObject("Station " + s.Name).transform };
            m.Root.SetParent(_root, false);
            m.Root.position = s.Position.ToWorld();
            m.Glow = MapUtil.CreateSprite("Glow", m.Root, _sprites.LightPool, MapSorting.StationGlow, LampColor.WithAlpha(0f));
            m.Glow.sharedMaterial = MaterialLibrary.Glow;
            m.Glow.transform.localScale = Vector3.one * 2.6f;
            m.Flicker = s.Id * 2.37f;
            m.Town = MapUtil.CreateSprite("Town Lights", m.Root, _sprites.CityLights(s.Id % 4), MapSorting.StationGlow - 1, LampColor.WithAlpha(0f));
            m.Town.sharedMaterial = MaterialLibrary.Glow;
            m.Town.transform.localRotation = Quaternion.Euler(0f, 0f, s.Id * 47f % 360f);
            m.Icon = MapUtil.CreateSprite("Icon", m.Root, _sprites.StationMarker(theme.icon ?? theme.id, theme.color), MapSorting.Stations, Color.white);
            m.Label = MapUtil.CreateLabel("Label", m.Root, UiTheme.SemiBold, MapSorting.Labels, 5.4f, UiTheme.Text);
            m.Label.text = s.Name.ToUpperInvariant();
            m.Label.characterSpacing = 6f;
            Material outlined = MapUtil.OutlinedMaterial(m.Label.font);
            if (outlined != null) m.Label.fontSharedMaterial = outlined;
            m.Label.transform.localPosition = new Vector3(0f, -1.25f, 0f);
            return m;
        }

        /// <summary>Applies zoom-dependent scale, night glow and label decluttering.</summary>
        public void UpdateView(CameraController cam, IReadOnlyList<Station> stations, float night, CityLevels levels = null)
        {
            float upp = cam.Size * 2f / Mathf.Max(1, Screen.height);
            // Marker sprite is 1.6 units wide at scale 1.
            _scale = upp * MarkerPixels * MapUtil.ScreenScale / 1.6f;
            Rect view = cam.VisibleRect(cam.Size * 0.2f);
            float labelFade = Mathf.InverseLerp(0.93f, 0.75f, cam.ZoomT);

            for (int i = 0; i < _markers.Count; i++)
            {
                Marker m = _markers[i];
                bool visible = view.Contains(m.Root.position);
                if (m.Root.gameObject.activeSelf != visible) m.Root.gameObject.SetActive(visible);
                if (!visible) continue;
                m.Root.localScale = Vector3.one * (_scale * m.Pop);
                // Gas-lamp flicker: two slow sines and a faint fast shimmer, per station.
                float t = Time.time + m.Flicker;
                float flicker = 0.88f + 0.07f * Mathf.Sin(t * 1.7f) + 0.04f * Mathf.Sin(t * 4.3f + 1f) + 0.03f * Mathf.Sin(t * 11f);
                m.Glow.color = LampColor.WithAlpha((0.1f + night * 0.55f) * flicker);
                m.Glow.transform.localScale = Vector3.one * (2.2f + night * 1.4f);
                // The town around the station lights up after dusk; bigger cities spread wider.
                float townA = Mathf.Clamp01((night - 0.25f) / 0.4f);
                bool townOn = townA > 0.01f;
                if (m.Town.enabled != townOn) m.Town.enabled = townOn;
                if (townOn)
                {
                    int level = levels != null && i < stations.Count ? levels.Level(stations[i]) : 1;
                    m.Town.transform.localScale = Vector3.one * (2.4f + level * 0.25f);
                    m.Town.color = LampColor.WithAlpha(townA * (0.55f + 0.08f * Mathf.Sin(t * 0.9f)));
                }
            }
            _declutterTimer -= Time.unscaledDeltaTime;
            if (_declutterTimer <= 0f)
            {
                _declutterTimer = 0.12f;
                Declutter(cam, stations, labelFade);
            }
            FadeLabels(labelFade);
            if (_selected >= 0 && _selected < _markers.Count)
            {
                _selection.transform.position = _markers[_selected].Root.position;
                _selection.transform.localScale = Vector3.one * (_scale * 0.95f);
            }
        }

        private void Declutter(CameraController cam, IReadOnlyList<Station> stations, float fade)
        {
            _order.Clear();
            for (int i = 0; i < _markers.Count; i++) if (_markers[i].Root.gameObject.activeSelf) _order.Add(i);
            _order.Sort((a, b) =>
            {
                if (a == _selected) return -1;
                if (b == _selected) return 1;
                return stations[b].Population.CompareTo(stations[a].Population);
            });
            _placed.Clear();
            if (fade <= 0.01f)
            {
                foreach (int i in _order) _markers[i].LabelVisible = false;
                return;
            }
            float s = MapUtil.ScreenScale;
            foreach (int i in _order)
            {
                Marker m = _markers[i];
                Vector2 sp = cam.WorldToScreen(m.Root.position);
                float w = (m.Label.text.Length * 11f + 20f) * s, h = 22f * s;
                var rect = new Rect(sp.x - w * 0.5f, sp.y - 46f * s, w, h + 34f * s);
                bool free = true;
                foreach (Rect r in _placed)
                        if (r.Overlaps(rect)) { free = false; break; }
                if (free) _placed.Add(rect);
                m.LabelVisible = free;
            }
        }

        private void FadeLabels(float fade)
        {
            float step = Time.unscaledDeltaTime * 6f;
            foreach (Marker m in _markers)
            {
                if (!m.Root.gameObject.activeSelf) continue;
                float target = m.LabelVisible ? fade : 0f;
                if (Mathf.Approximately(m.LabelAlpha, target) && m.Label.enabled == target > 0.01f) continue;
                m.LabelAlpha = Mathf.MoveTowards(m.LabelAlpha, target, step);
                m.Label.alpha = m.LabelAlpha;
                bool on = m.LabelAlpha > 0.01f;
                if (m.Label.enabled != on) m.Label.enabled = on;
            }
        }

        public void Select(int stationId)
        {
            _selected = stationId;
            bool on = stationId >= 0 && stationId < _markers.Count;
            _selection.gameObject.SetActive(on);
            if (!on) return;
            Tweens.To(0.4f, 1f, 0.35f, a => _selection.color = UiTheme.Accent.WithAlpha(0.9f * a), Ease.OutCubic, owner: _selection);
        }

        public void Spin(float dt)
        {
            if (_selection.gameObject.activeSelf) _selection.transform.Rotate(0f, 0f, -14f * dt);
        }

        public Vector3 Position(int stationId) => _markers[stationId].Root.position;

        /// <summary>Pops a newly discovered marker in and emits expanding pulse rings.</summary>
        public void PlayDiscovery(int stationId)
        {
            if (stationId < 0 || stationId >= _markers.Count) return;
            Marker m = _markers[stationId];
            Tweens.To(0f, 1f, 0.7f, v => m.Pop = v, Ease.OutBack, owner: m);
            for (int k = 0; k < 3; k++) Pulse(m.Root.position, k * 0.35f);
        }

        public void Pulse(Vector3 position, float delay)
        {
            SpriteRenderer ring = MapUtil.CreateSprite("Pulse", _root, _sprites.PulseRing, MapSorting.Selection, UiTheme.Accent.WithAlpha(0f));
            ring.transform.position = position;
            float baseScale = _scale;
            Tweens.To(0f, 1f, 1.6f, t =>
            {
                if (ring == null) return;
                ring.transform.localScale = Vector3.one * baseScale * Mathf.Lerp(0.6f, 3.2f, t);
                ring.color = UiTheme.Accent.WithAlpha((1f - t) * 0.8f);
            }, Ease.OutCubic, () => { if (ring != null) Object.Destroy(ring.gameObject); }, delay);
        }

        /// <summary>Nearest station to a screen point within the tap radius, or -1.</summary>
        public int Pick(CameraController cam, Vector2 screen)
        {
            float best = (MarkerPixels * 0.9f * MapUtil.ScreenScale);
            best *= best;
            int id = -1;
            for (int i = 0; i < _markers.Count; i++)
            {
                if (!_markers[i].Root.gameObject.activeSelf) continue;
                Vector2 sp = cam.WorldToScreen(_markers[i].Root.position);
                float d = (sp - screen).sqrMagnitude;
                if (d < best) { best = d; id = i; }
            }
            return id;
        }

        public void SetHidden(int stationId, bool hidden)
        {
            if (stationId >= 0 && stationId < _markers.Count) _markers[stationId].Pop = hidden ? 0f : 1f;
        }
    }
}
