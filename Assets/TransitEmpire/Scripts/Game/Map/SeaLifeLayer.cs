using System;
using System.Collections.Generic;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Small life on the sea when the camera is near the ground: a few boats (sail, steamer,
    /// fishing smack) going about their business along the coasts with a pale wake, a lantern
    /// lit at night; and a lighthouse by each of the player's coastal stations whose beam
    /// sweeps the water after dark. Boats only sail in opened countries and steer clear of land.
    /// </summary>
    public sealed class SeaLifeLayer
    {
        private sealed class Boat
        {
            public SpriteRenderer Hull, Wake, Lamp;
            public Vector2 Pos;
            public float Heading, TargetHeading, Speed, Alpha, Age, Life;
            public bool Active, Leaving;
        }

        private sealed class Lighthouse
        {
            public Transform Pivot;
            public SpriteRenderer Beam, Core;
            public float Phase;
        }

        private readonly Transform _root;
        private readonly WorldMap _world;
        private readonly Func<Vec2, bool> _isOpen;
        private readonly SpriteFactory _sprites;
        private readonly Boat[] _boats;
        private readonly List<Lighthouse> _lighthouses = new List<Lighthouse>();
        private readonly System.Random _random;
        private float _spawnTimer;
        private int _lighthouseStations = -1;

        private static readonly Color LampColor = Conversions.Hex("#F0C27A");
        private static readonly Color BeamColor = Conversions.Hex("#F4DDB0");

        public SeaLifeLayer(Transform parent, SpriteFactory sprites, WorldMap world, Func<Vec2, bool> isOpen, bool lowPower)
        {
            _root = new GameObject("Sea Life").transform;
            _root.SetParent(parent, false);
            _world = world;
            _isOpen = isOpen;
            _sprites = sprites;
            _random = new System.Random(world.Seed ^ 0x5EA);
            _boats = new Boat[lowPower ? 6 : 10];
            for (int i = 0; i < _boats.Length; i++)
            {
                var b = new Boat
                {
                    Wake = MapUtil.CreateSprite("Wake", _root, sprites.Wake, MapSorting.SeaLife, new Color(1f, 1f, 1f, 0f)),
                    Hull = MapUtil.CreateSprite("Boat", _root, sprites.Boat(i % 3), MapSorting.SeaLife, Color.white),
                    Lamp = MapUtil.CreateSprite("Boat Lamp", _root, sprites.Glow, MapSorting.SeaLife, LampColor.WithAlpha(0f)),
                };
                b.Lamp.sharedMaterial = MaterialLibrary.Glow;
                b.Hull.enabled = b.Wake.enabled = b.Lamp.enabled = false;
                _boats[i] = b;
            }
        }

        private float Next() => (float)_random.NextDouble();

        private bool IsSea(Vector2 p)
        {
            var v = new Vec2(p.x, p.y);
            return _world.InBounds(v) && _isOpen(v) && !_world.IsLand(v);
        }

        /// <summary>Lighthouses stand on the shore by each coastal station (rebuilt when stations are added).</summary>
        private void SyncLighthouses(IReadOnlyList<Station> stations)
        {
            if (stations.Count == _lighthouseStations) return;
            _lighthouseStations = stations.Count;
            foreach (Lighthouse l in _lighthouses) if (l.Pivot != null) UnityEngine.Object.Destroy(l.Pivot.gameObject);
            _lighthouses.Clear();
            foreach (Station s in stations)
            {
                if ((s.Features & SiteFeature.Coastal) == 0) continue;
                if (!FindShore(new Vector2(s.Position.x, s.Position.y), out Vector2 shore)) continue;
                var pivot = new GameObject("Lighthouse").transform;
                pivot.SetParent(_root, false);
                pivot.position = new Vector3(shore.x, shore.y, 0f);
                var l = new Lighthouse
                {
                    Pivot = pivot,
                    Beam = MapUtil.CreateSprite("Beam", pivot, _sprites.LightShaft, MapSorting.SeaLife, BeamColor.WithAlpha(0f)),
                    Core = MapUtil.CreateSprite("Lamp", _root, _sprites.Glow, MapSorting.SeaLife, BeamColor.WithAlpha(0f)),
                    Phase = Next() * 10f,
                };
                l.Core.transform.position = pivot.position;
                l.Beam.sharedMaterial = l.Core.sharedMaterial = MaterialLibrary.Glow;
                _lighthouses.Add(l);
                if (_lighthouses.Count >= 24) break;
            }
        }

        /// <summary>The last bit of land before open water, searching outwards from a coastal town.</summary>
        private bool FindShore(Vector2 town, out Vector2 shore)
        {
            shore = town;
            for (float r = 0.6f; r <= 9f; r += 0.6f)
                for (int k = 0; k < 16; k++)
                {
                    float a = k / 16f * Mathf.PI * 2f;
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Vector2 p = town + dir * r;
                    if (!IsSea(p)) continue;
                    // Walk back to the waterline.
                    Vector2 land = town + dir * Mathf.Max(0f, r - 0.6f);
                    for (int i = 0; i < 6; i++)
                    {
                        Vector2 mid = (land + p) * 0.5f;
                        if (IsSea(mid)) p = mid; else land = mid;
                    }
                    shore = land;
                    return true;
                }
            return false;
        }

        public void UpdateView(CameraController cam, IReadOnlyList<Station> stations, float night, float dt)
        {
            SyncLighthouses(stations);
            Vector2 camPos = cam.Position;
            float h = cam.Size * 2f, w = h * cam.Cam.aspect;
            float px = h / Mathf.Max(1, Screen.height) * MapUtil.ScreenScale;
            float zoomT = cam.ZoomT;
            bool calm = Tweens.ReduceMotion;
            float show = Mathf.InverseLerp(0.5f, 0.32f, zoomT);
            Rect view = new Rect(camPos.x - w * 0.5f, camPos.y - h * 0.5f, w, h);

            UpdateBoats(view, px, show, night, dt, calm);
            UpdateLighthouses(view, px, Mathf.InverseLerp(0.62f, 0.4f, zoomT), night, calm);
        }

        private void UpdateBoats(Rect view, float px, float show, float night, float dt, bool calm)
        {
            // Bring a boat out now and then, somewhere on open water in view.
            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = 1.2f + Next() * 2f;
                if (show > 0.05f)
                    foreach (Boat b in _boats)
                    {
                        if (b.Active) continue;
                        TrySpawn(b, view, px);
                        break;
                    }
            }

            float boatLen = px * 26f;
            foreach (Boat b in _boats)
            {
                if (!b.Active) continue;
                b.Age += dt;
                Vector2 dir = new Vector2(Mathf.Cos(b.Heading), Mathf.Sin(b.Heading));
                // Steer away from land seen ahead; ease into the new heading.
                if (!IsSea(b.Pos + dir * boatLen * 2.2f))
                {
                    for (int k = 1; k <= 6; k++)
                    {
                        float a = k * 0.5f * (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2);
                        Vector2 d = new Vector2(Mathf.Cos(b.Heading + a), Mathf.Sin(b.Heading + a));
                        if (IsSea(b.Pos + d * boatLen * 2.2f)) { b.TargetHeading = b.Heading + a; break; }
                    }
                }
                b.Heading = Mathf.LerpAngle(b.Heading * Mathf.Rad2Deg, b.TargetHeading * Mathf.Rad2Deg, 1f - Mathf.Exp(-dt * 0.8f)) * Mathf.Deg2Rad;
                dir = new Vector2(Mathf.Cos(b.Heading), Mathf.Sin(b.Heading));
                Vector2 next = b.Pos + dir * b.Speed * dt * (calm ? 0.5f : 1f);
                if (IsSea(next)) b.Pos = next;

                bool gone = !view.Contains(b.Pos) && !new Rect(view.x - view.width * 0.2f, view.y - view.height * 0.2f, view.width * 1.4f, view.height * 1.4f).Contains(b.Pos);
                if (b.Age > b.Life || show <= 0.01f || gone || !IsSea(b.Pos)) b.Leaving = true;
                b.Alpha = Mathf.MoveTowards(b.Alpha, b.Leaving ? 0f : 1f, dt * 0.7f);
                if (b.Leaving && b.Alpha <= 0f)
                {
                    b.Active = false;
                    b.Hull.enabled = b.Wake.enabled = b.Lamp.enabled = false;
                    continue;
                }

                float a01 = b.Alpha * show;
                float deg = b.Heading * Mathf.Rad2Deg;
                // A gentle roll on the swell.
                float roll = 1f + Mathf.Sin(b.Age * 1.7f) * 0.03f;
                b.Hull.transform.position = new Vector3(b.Pos.x, b.Pos.y, 0f);
                b.Hull.transform.rotation = Quaternion.Euler(0f, 0f, deg);
                b.Hull.transform.localScale = new Vector3(boatLen / 0.64f, boatLen / 0.64f * roll, 1f);
                b.Hull.color = new Color(1f, 1f, 1f, a01);

                float wakeLen = px * 70f;
                Vector2 wp = b.Pos - dir * (boatLen * 0.45f + wakeLen * 0.5f);
                b.Wake.transform.position = new Vector3(wp.x, wp.y, 0f);
                b.Wake.transform.rotation = b.Hull.transform.rotation;
                b.Wake.transform.localScale = new Vector3(wakeLen / 1.28f, px * 26f / 0.48f, 1f);
                b.Wake.color = Color.Lerp(new Color(0.85f, 0.92f, 0.96f), new Color(0.62f, 0.74f, 0.88f), night).WithAlpha(a01 * (0.22f - night * 0.08f));

                float lamp = Mathf.Clamp01((night - 0.35f) / 0.3f) * a01;
                b.Lamp.enabled = lamp > 0.01f;
                if (b.Lamp.enabled)
                {
                    Vector2 lp = b.Pos - dir * boatLen * 0.25f;
                    b.Lamp.transform.position = new Vector3(lp.x, lp.y, 0f);
                    b.Lamp.transform.localScale = Vector3.one * (px * 16f / 1.28f);
                    b.Lamp.color = LampColor.WithAlpha(lamp * (0.75f + 0.25f * Mathf.Sin(b.Age * 2.3f)));
                }
            }
        }

        private void TrySpawn(Boat b, Rect view, float px)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 p = new Vector2(view.x + Next() * view.width, view.y + Next() * view.height);
                if (!IsSea(p)) continue;
                // Prefer coastal waters: within a few dozen boat lengths of land.
                float coast = _world.SampleCoastDistance(new Vec2(p.x, p.y));
                if (coast > Mathf.Max(6f, px * 900f)) continue;
                float heading = Next() * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));
                if (!IsSea(p + dir * px * 60f)) continue;
                b.Pos = p;
                b.Heading = b.TargetHeading = heading;
                b.Speed = px * (5f + Next() * 6f);
                b.Age = 0f;
                b.Life = 50f + Next() * 60f;
                b.Alpha = 0f;
                b.Active = true;
                b.Leaving = false;
                b.Hull.enabled = b.Wake.enabled = true;
                return;
            }
        }

        private void UpdateLighthouses(Rect view, float px, float show, float night, bool calm)
        {
            float dark = Mathf.Clamp01((night - 0.3f) / 0.35f) * show;
            float t = Time.time;
            Rect near = new Rect(view.x - view.width * 0.5f, view.y - view.height * 0.5f, view.width * 2f, view.height * 2f);
            foreach (Lighthouse l in _lighthouses)
            {
                bool on = dark > 0.01f && near.Contains((Vector2)l.Pivot.position);
                if (l.Beam.enabled != on) l.Beam.enabled = l.Core.enabled = on;
                if (!on) continue;
                // One sweep every nine seconds; the shaft's bright end sits on the lamp.
                float angle = calm ? 30f : (t + l.Phase) * 40f;
                l.Pivot.rotation = Quaternion.Euler(0f, 0f, angle);
                float len = px * 260f, width = px * 46f;
                l.Beam.transform.localPosition = new Vector3(0f, -len * 0.5f, 0f);
                l.Beam.transform.localScale = new Vector3(width / 1.28f, len / 5.12f, 1f);
                l.Beam.color = BeamColor.WithAlpha(0.16f * dark);
                float pulse = 0.75f + 0.25f * Mathf.Sin((t + l.Phase) * 3.1f);
                l.Core.transform.localScale = Vector3.one * (px * 22f / 1.28f);
                l.Core.color = BeamColor.WithAlpha(0.85f * dark * pulse);
            }
        }

        public void SetVisible(bool visible) => _root.gameObject.SetActive(visible);
    }
}
