using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The painted ground. Every opened country has a base texture (painted once, on a worker
    /// thread). When the camera comes closer than the base texture's resolution, square detail
    /// tiles are painted around the view, finest level first near the centre, down to a few
    /// metres per pixel: fields and hedgerows, single tree crowns, rivers at their real width and
    /// the streets and roofs of every discovered city. Coarser tiles stay visible underneath
    /// while finer ones are painted, and the least recently seen tiles are recycled.
    /// </summary>
    public sealed class TerrainLayer
    {
        public const int TilePixels = 256;
        /// <summary>Side of a level-0 tile in km (1.56 km per pixel).</summary>
        public const float Level0Km = 400f;
        public const int MaxLevel = 9;

        private sealed class Tile
        {
            public int Level, X, Y;
            public SpriteRenderer Renderer;
            public Texture2D Texture;
            public bool Ready;
            public float LastSeen;
            public float FadeIn;
        }

        private readonly Transform _root, _detailRoot;
        private readonly SpriteFactory _sprites;
        private readonly WorldMap _world;
        private TerrainContext _ctx;
        private readonly bool _lowPower;
        private readonly int _maxTiles;
        private readonly Dictionary<long, Tile> _tiles = new Dictionary<long, Tile>();
        private readonly Stack<Tile> _pool = new Stack<Tile>();
        private readonly Dictionary<int, SpriteRenderer> _regions = new Dictionary<int, SpriteRenderer>();
        private readonly HashSet<int> _regionsPainting = new HashSet<int>();
        // Countries painted as a soft low-resolution preview (closed neighbours seen through the mist).
        private readonly HashSet<int> _previews = new HashSet<int>();
        private readonly List<Tile> _scratch = new List<Tile>();
        private readonly List<(int level, int x, int y, float d)> _wanted = new List<(int, int, int, float)>();

        private TownSpot[] _towns = Array.Empty<TownSpot>();
        private Func<Vec2, bool> _isOpen = _ => true;
        private Tile _job;
        private Task<byte[]> _jobTask;

        public TerrainLayer(Transform parent, SpriteFactory sprites, WorldMap world, bool lowPower)
        {
            _root = new GameObject("Terrain").transform;
            _root.SetParent(parent, false);
            _detailRoot = new GameObject("Detail").transform;
            _detailRoot.SetParent(_root, false);
            _sprites = sprites;
            _world = world;
            _ctx = new TerrainContext(world);
            _lowPower = lowPower;
            _maxTiles = lowPower ? 110 : 180;
        }

        public bool IsRegionPainted(int regionId) => _regions.ContainsKey(regionId) && !_previews.Contains(regionId);
        public bool IsRegionPreviewed(int regionId) => _regions.ContainsKey(regionId);

        /// <summary>Countries were added to the atlas: later paint jobs include their rivers.</summary>
        public void OnWorldExtended() => _ctx = new TerrainContext(_world);

        /// <summary>
        /// Paints a country's base texture in the background (no-op if already painted). A preview
        /// is a small, soft painting of a closed neighbour that shows through the edge of the mist;
        /// painting the country properly later replaces it.
        /// </summary>
        public IEnumerator PaintRegion(int regionId, Action<float> progress = null, bool preview = false)
        {
            if (regionId < 0 || regionId >= _world.Regions.Count || _regionsPainting.Contains(regionId)) yield break;
            if (_regions.ContainsKey(regionId) && (preview || !_previews.Contains(regionId))) yield break;
            Region r = _world.Regions[regionId];
            if (!r.Generated) yield break;
            _regionsPainting.Add(regionId);
            int width = preview ? (_lowPower ? 512 : 768) : regionId == 0 ? (_lowPower ? 2048 : 2560) : (_lowPower ? 1536 : 2048);
            float w = r.MaxX - r.MinX, h = r.MaxY - r.MinY;
            int height = 0;
            TerrainContext ctx = _ctx;
            Task<byte[]> task = Task.Run(() =>
            {
                Procedural.Image img = TerrainRenderer.Render(ctx, r.MinX, r.MinY, w, h, width);
                height = img.Height;
                return img.ToRgb24();
            });
            float fake = 0f;
            while (!task.IsCompleted)
            {
                fake = Mathf.Min(0.95f, fake + Time.unscaledDeltaTime * 0.3f);
                progress?.Invoke(fake);
                yield return null;
            }
            _regionsPainting.Remove(regionId);
            if (task.Exception != null) { Debug.LogException(task.Exception); yield break; }

            Texture2D tex = _sprites.ToTextureRgb24(task.Result, width, height, "terrain_" + regionId, FilterMode.Trilinear, true);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, width, height), Vector2.zero, width / w, 0, SpriteMeshType.FullRect);
            SpriteRenderer sr = MapUtil.CreateSprite("Country " + r.Name + (preview ? " (preview)" : ""), _root, sprite,
                preview ? MapSorting.Terrain - 1 : MapSorting.Terrain, Color.white);
            sr.transform.position = new Vector3(r.MinX, r.MinY, 0f);
            SpriteRenderer replaced = _regions.TryGetValue(regionId, out SpriteRenderer old) ? old : null;
            _regions[regionId] = sr;
            if (preview) _previews.Add(regionId);
            else _previews.Remove(regionId);
            // Fade new countries in out of the mist (the preview underneath goes once it is covered).
            if (regionId != 0)
            {
                sr.color = new Color(1f, 1f, 1f, 0f);
                Tweens.To(0f, 1f, 1.6f, a => { if (sr != null) sr.color = new Color(1f, 1f, 1f, a); }, Ease.InOutSine, () =>
                {
                    if (replaced == null) return;
                    _sprites.Release(replaced.sprite.texture);
                    UnityEngine.Object.Destroy(replaced.gameObject);
                });
            }
            progress?.Invoke(1f);
        }

        /// <summary>Which ground is open (tiles are only painted there; the rest lies under mist).</summary>
        public void SetOpenTest(Func<Vec2, bool> isOpen) => _isOpen = isOpen ?? (_ => true);

        /// <summary>Updates the cities painted into the detail tiles; tiles around changed cities are repainted.</summary>
        public void SetTowns(TownSpot[] towns)
        {
            TownSpot[] old = _towns;
            _towns = towns ?? Array.Empty<TownSpot>();
            // Find cities that are new or changed level.
            var changed = new List<TownSpot>();
            for (int i = 0; i < _towns.Length; i++)
                if (i >= old.Length || old[i].Level != _towns[i].Level || !old[i].Position.Equals(_towns[i].Position)) changed.Add(_towns[i]);
            if (changed.Count == 0) return;
            _scratch.Clear();
            foreach (Tile t in _tiles.Values)
            {
                float size = TileKm(t.Level), x0 = t.X * size, y0 = t.Y * size;
                foreach (TownSpot town in changed)
                {
                    float r = TerrainRenderer.TownRadius(town.Level) + 1f;
                    if (town.Position.x + r < x0 || town.Position.x - r > x0 + size || town.Position.y + r < y0 || town.Position.y - r > y0 + size) continue;
                    _scratch.Add(t);
                    break;
                }
            }
            foreach (Tile t in _scratch) if (t != _job) Recycle(t);
        }

        public static float TileKm(int level) => Level0Km / (1 << level);

        private static long Key(int level, int x, int y) => ((long)level << 56) ^ ((long)(x & 0xFFFFFFF) << 28) ^ (long)(y & 0xFFFFFFF);

        /// <summary>Call every frame while the map is visible.</summary>
        public void UpdateView(CameraController cam)
        {
            float now = Time.unscaledTime;
            float upp = cam.Size * 2f / Mathf.Max(1, Screen.height);
            // Phones have ~3x retina pixels: tiles may be magnified up to 2x there, which halves the
            // number of tiles (and paint time) per screen without a visible loss.
            float quality = _lowPower ? 2f : 1.25f;
            // Finest level whose pixels are not larger than the screen's.
            int target = -1;
            for (int l = 0; l <= MaxLevel; l++)
            {
                if (TileKm(l) / TilePixels <= upp * quality) { target = l; break; }
                if (l == MaxLevel) target = MaxLevel;
            }
            if (upp > (_lowPower ? 1.4f : 1.9f)) target = -1; // the base textures are sharp enough

            PollJob(now);

            _wanted.Clear();
            Rect view = cam.VisibleRect();
            if (target >= 0)
            {
                Vector2 c = cam.Position;
                float size = TileKm(target);
                int x0 = Mathf.FloorToInt(view.xMin / size), x1 = Mathf.FloorToInt(view.xMax / size);
                int y0 = Mathf.FloorToInt(view.yMin / size), y1 = Mathf.FloorToInt(view.yMax / size);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var center = new Vec2((x + 0.5f) * size, (y + 0.5f) * size);
                        if (!TileTouchesOpenGround(x, y, size)) continue;
                        float d = (new Vector2(center.x, center.y) - c).sqrMagnitude;
                        _wanted.Add((target, x, y, d));
                    }
                _wanted.Sort((a, b) => a.d.CompareTo(b.d));
            }

            // Mark the wanted tiles (and coarser ready tiles covering the view) as seen.
            foreach (var w in _wanted)
                if (_tiles.TryGetValue(Key(w.level, w.x, w.y), out Tile t)) t.LastSeen = now;

            // Visibility: ready tiles at the target level or up to three levels coarser, in view.
            foreach (Tile t in _tiles.Values)
            {
                bool show = false;
                if (t.Ready && target >= 0 && t.Level <= target && t.Level >= target - 3)
                {
                    float size = TileKm(t.Level);
                    show = t.X * size < view.xMax && (t.X + 1) * size > view.xMin && t.Y * size < view.yMax && (t.Y + 1) * size > view.yMin;
                    if (show) t.LastSeen = Mathf.Max(t.LastSeen, now - 0.5f);
                }
                if (t.Renderer.enabled != show) t.Renderer.enabled = show;
                if (show && t.FadeIn < 1f)
                {
                    t.FadeIn = Mathf.Min(1f, t.FadeIn + Time.unscaledDeltaTime / 0.35f);
                    t.Renderer.color = new Color(1f, 1f, 1f, t.FadeIn);
                }
            }

            // Start the next paint job: the nearest wanted tile that is missing.
            if (_job == null)
                foreach (var w in _wanted)
                {
                    if (_tiles.ContainsKey(Key(w.level, w.x, w.y))) continue;
                    StartJob(w.level, w.x, w.y, now);
                    break;
                }
        }

        private bool TileTouchesOpenGround(int x, int y, float size)
        {
            // Test the corners and centre (countries are huge compared with tiles).
            float x0 = x * size, y0 = y * size;
            return _isOpen(new Vec2(x0 + size * 0.5f, y0 + size * 0.5f)) || _isOpen(new Vec2(x0, y0)) || _isOpen(new Vec2(x0 + size, y0))
                || _isOpen(new Vec2(x0, y0 + size)) || _isOpen(new Vec2(x0 + size, y0 + size));
        }

        private void StartJob(int level, int x, int y, float now)
        {
            if (_tiles.Count >= _maxTiles) EvictOldest();
            Tile t = _pool.Count > 0 ? _pool.Pop() : CreateTile();
            t.Level = level; t.X = x; t.Y = y;
            t.Ready = false;
            t.LastSeen = now;
            t.FadeIn = 0f;
            t.Renderer.enabled = false;
            _tiles[Key(level, x, y)] = t;
            float size = TileKm(level);
            float tx = x * size, ty = y * size;
            TownSpot[] towns = _towns;
            TerrainContext ctx = _ctx;
            _job = t;
            _jobTask = Task.Run(() => TerrainRenderer.RenderTile(ctx, tx, ty, size, TilePixels, towns).ToRgb24());
        }

        private void PollJob(float now)
        {
            if (_job == null || !_jobTask.IsCompleted) return;
            Tile t = _job;
            Task<byte[]> task = _jobTask;
            _job = null;
            _jobTask = null;
            if (task.Exception != null)
            {
                Debug.LogException(task.Exception);
                Recycle(t);
                return;
            }
            if (!_tiles.TryGetValue(Key(t.Level, t.X, t.Y), out Tile current) || current != t) return; // recycled meanwhile
            t.Texture.SetPixelData(task.Result, 0);
            t.Texture.Apply(false, false);
            float size = TileKm(t.Level);
            t.Renderer.transform.position = new Vector3(t.X * size, t.Y * size, 0f);
            // A hair of overlap hides seams between neighbouring tiles.
            float s = size * (1f + 0.6f / TilePixels);
            t.Renderer.transform.localScale = new Vector3(s, s, 1f);
            t.Renderer.sortingOrder = MapSorting.TerrainDetail + t.Level;
            t.Ready = true;
            t.LastSeen = now;
        }

        private Tile CreateTile()
        {
            var tex = new Texture2D(TilePixels, TilePixels, TextureFormat.RGB24, false, false)
            {
                name = "terrain_tile",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            // One world unit per sprite; the transform scale sets the tile size in km.
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, TilePixels, TilePixels), Vector2.zero, TilePixels, 0, SpriteMeshType.FullRect);
            SpriteRenderer sr = MapUtil.CreateSprite("Tile", _detailRoot, sprite, MapSorting.TerrainDetail, Color.white);
            sr.enabled = false;
            return new Tile { Texture = tex, Renderer = sr };
        }

        private void EvictOldest()
        {
            Tile oldest = null;
            foreach (Tile t in _tiles.Values)
            {
                if (t == _job) continue;
                if (oldest == null || t.LastSeen < oldest.LastSeen) oldest = t;
            }
            if (oldest != null) Recycle(oldest);
        }

        private void Recycle(Tile t)
        {
            _tiles.Remove(Key(t.Level, t.X, t.Y));
            t.Ready = false;
            t.Renderer.enabled = false;
            _pool.Push(t);
        }

        /// <summary>Destroys pooled tile textures (the base textures belong to the sprite factory).</summary>
        public void Dispose()
        {
            foreach (Tile t in _tiles.Values) UnityEngine.Object.Destroy(t.Texture);
            foreach (Tile t in _pool) UnityEngine.Object.Destroy(t.Texture);
            _tiles.Clear();
            _pool.Clear();
        }
    }
}
