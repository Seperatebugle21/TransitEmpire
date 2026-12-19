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
    /// Fog of war over unexplored land. The mask is rendered off the main thread by
    /// <see cref="FogRenderer"/>; when the network grows, the new mask is placed underneath and
    /// the old one dissolves away, so the reveal feels like mist lifting rather than a pop.
    /// Uses the animated mist shader when available.
    /// </summary>
    public sealed class FogLayer
    {
        private readonly Transform _root;
        private readonly SpriteFactory _sprites;
        private readonly FogRenderer _renderer;
        private readonly WorldMap _world;
        private readonly Material _material;
        private SpriteRenderer _current;
        private bool _busy;
        private bool _pending;

        public FogLayer(Transform parent, SpriteFactory sprites, WorldMap world, int width)
        {
            _root = new GameObject("Fog").transform;
            _root.SetParent(parent, false);
            _sprites = sprites;
            _world = world;
            _renderer = new FogRenderer(world, width);
            Texture2D noise = sprites.ToTexture(AtmosphereTextures.MistTile(128, world.Seed), "fog_noise", FilterMode.Bilinear, TextureWrapMode.Repeat);
            _material = MaterialLibrary.CreateMist(noise);
        }

        /// <summary>What the fog is rendered from, copied on the main thread (the render runs on a worker).</summary>
        private (List<Vec2> stations, HashSet<int> continents, HashSet<int> regions) Snapshot(IReadOnlyList<Station> stations,
            Func<int, bool> unlocked, Func<int, bool> regions)
        {
            var points = new List<Vec2>(stations.Count);
            foreach (Station s in stations) points.Add(s.Position);
            var continents = new HashSet<int>();
            for (int i = 0; i < _world.Continents.Count; i++) if (unlocked(i)) continents.Add(i);
            var open = new HashSet<int>();
            for (int i = 0; i < _world.Regions.Count; i++) if (regions == null ? i == 0 : regions(i)) open.Add(i);
            return (points, continents, open);
        }

        /// <summary>Renders the mask synchronously-in-a-task (used during the loading screen).</summary>
        public IEnumerator Build(IReadOnlyList<Station> stations, Func<int, bool> unlocked, Func<int, bool> regions)
        {
            var snap = Snapshot(stations, unlocked, regions);
            Task<(FogImage, byte[])> task = Task.Run(() => Render(snap));
            while (!task.IsCompleted) yield return null;
            if (task.Exception != null) Debug.LogException(task.Exception);
            else _current = CreateRenderer(task.Result.Item1, task.Result.Item2, 1f);
        }

        /// <summary>Re-renders the fog in the background and crossfades to it.</summary>
        public void Refresh(MonoBehaviour host, IReadOnlyList<Station> stations, Func<int, bool> unlocked, Func<int, bool> regions, float fade = 2.2f)
        {
            if (_busy) { _pending = true; return; }
            host.StartCoroutine(RefreshRoutine(host, stations, unlocked, regions, fade));
        }

        private IEnumerator RefreshRoutine(MonoBehaviour host, IReadOnlyList<Station> stations, Func<int, bool> unlocked, Func<int, bool> regions, float fade)
        {
            _busy = true;
            var snap = Snapshot(stations, unlocked, regions);
            Task<(FogImage, byte[])> task = Task.Run(() => Render(snap));
            while (!task.IsCompleted) yield return null;
            if (task.Exception != null)
            {
                Debug.LogException(task.Exception);
                _busy = false;
                yield break;
            }

            SpriteRenderer old = _current;
            _current = CreateRenderer(task.Result.Item1, task.Result.Item2, 1f);
            if (old != null)
            {
                old.sortingOrder = MapSorting.Fog + 1;
                Tweens.To(1f, 0f, fade, a => { if (old != null) old.color = new Color(1f, 1f, 1f, a); }, Ease.InOutSine, () =>
                {
                    if (old == null) return;
                    _sprites.Release(old.sprite.texture);
                    UnityEngine.Object.Destroy(old.gameObject);
                });
            }
            _busy = false;
            if (_pending)
            {
                _pending = false;
                Refresh(host, stations, unlocked, regions, fade);
            }
        }

        private (FogImage, byte[]) Render((List<Vec2> stations, HashSet<int> continents, HashSet<int> regions) snap)
        {
            FogImage fog = _renderer.Render(snap.stations, snap.continents, snap.regions);
            return (fog, fog.Image.ToRgba32());
        }

        private SpriteRenderer CreateRenderer(FogImage fog, byte[] rgba, float alpha)
        {
            Texture2D tex = _sprites.ToTexture(rgba, fog.Image.Width, fog.Image.Height, "fog");
            float ppu = 1f / fog.KmPerPx;
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero, ppu, 0, SpriteMeshType.FullRect);
            SpriteRenderer sr = MapUtil.CreateSprite("Fog Mask", _root, sprite, MapSorting.Fog, new Color(1f, 1f, 1f, alpha));
            sr.transform.position = new Vector3(fog.X0, fog.Y0, 0f);
            if (_material != null)
            {
                sr.sharedMaterial = _material;
                // Wisps locked to the world: ≈1070 km swirls wherever this mask starts and however large it is.
                const float wispKm = 6400f / 6f;
                var block = new MaterialPropertyBlock();
                sr.GetPropertyBlock(block);
                block.SetFloat("_NoiseScale", 1f);
                block.SetVector("_NoiseOffset", new Vector4(fog.X0 / wispKm, fog.Y0 / wispKm, fog.SpanX / wispKm, fog.SpanY / wispKm));
                sr.SetPropertyBlock(block);
            }
            return sr;
        }

        public void SetVisible(bool visible) => _root.gameObject.SetActive(visible);
    }
}
