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
            if (_material != null)
            {
                // Keep the mist's look (≈1000 km swirls drifting slowly) however large the atlas is.
                float k = _renderer.SpanX / 6400f;
                _material.SetFloat("_NoiseScale", 6f * k);
                _material.SetVector("_Drift", new Vector4(0.006f, 0.003f, -0.004f, 0.005f) / k);
            }
        }

        /// <summary>Renders the mask synchronously-in-a-task (used during the loading screen).</summary>
        public IEnumerator Build(IReadOnlyList<Station> stations, Func<int, bool> unlocked, Func<int, bool> regions)
        {
            byte[] rgba = null;
            Station[] snapshot = Snapshot(stations);
            Task task = Task.Run(() => rgba = _renderer.Render(snapshot, unlocked, regions).ToRgba32());
            while (!task.IsCompleted) yield return null;
            if (task.Exception != null) Debug.LogException(task.Exception);
            else _current = CreateRenderer(rgba, 1f);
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
            byte[] rgba = null;
            Station[] snapshot = Snapshot(stations);
            Task task = Task.Run(() => rgba = _renderer.Render(snapshot, unlocked, regions).ToRgba32());
            while (!task.IsCompleted) yield return null;
            if (task.Exception != null)
            {
                Debug.LogException(task.Exception);
                _busy = false;
                yield break;
            }

            SpriteRenderer old = _current;
            _current = CreateRenderer(rgba, 1f);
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

        private static Station[] Snapshot(IReadOnlyList<Station> stations)
        {
            var arr = new Station[stations.Count];
            for (int i = 0; i < arr.Length; i++) arr[i] = stations[i];
            return arr;
        }

        private SpriteRenderer CreateRenderer(byte[] rgba, float alpha)
        {
            Texture2D tex = _sprites.ToTexture(rgba, _renderer.Width, _renderer.Height, "fog");
            float ppu = 1f / _renderer.KmPerPx;
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero, ppu, 0, SpriteMeshType.FullRect);
            SpriteRenderer sr = MapUtil.CreateSprite("Fog Mask", _root, sprite, MapSorting.Fog, new Color(1f, 1f, 1f, alpha));
            sr.transform.position = new Vector3(_renderer.X0, _renderer.Y0, 0f);
            if (_material != null) sr.sharedMaterial = _material;
            return sr;
        }

        public void SetVisible(bool visible) => _root.gameObject.SetActive(visible);
    }
}
