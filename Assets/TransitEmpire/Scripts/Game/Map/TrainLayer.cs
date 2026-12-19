using System.Collections.Generic;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Renders every train on the map with level of detail: a glowing dot when zoomed out, and a
    /// locomotive with carriages that follow the curve of the line when zoomed in. At dusk the
    /// locomotives switch on headlights that sweep the land ahead, and overseas lines run ferries
    /// with a pale wake instead of trains. Visuals are pooled and culled against the camera.
    /// </summary>
    public sealed class TrainLayer
    {
        private const int Carriages = 2;
        private const float DetailZoomT = 0.42f;

        private sealed class TrainVisual
        {
            public GameObject Root;
            public SpriteRenderer Dot, Halo, Loco, Headlight, Ferry, Wake;
            public SpriteRenderer[] Cars;
            public float Sway;
        }

        private readonly Transform _root;
        private readonly SpriteFactory _sprites;
        private readonly List<TrainVisual> _visuals = new List<TrainVisual>();
        private static readonly Color DotColor = Conversions.Hex("#E8D3A6");
        private static readonly Color VipTint = Conversions.Hex("#E3B66C");
        private static readonly Color LampColor = Conversions.Hex("#F2D59B");
        // Locomotive tint per fleet generation: dark iron, maroon diesel, blue electric, silver, pale maglev.
        private static readonly Color[] ModelTints =
        {
            Color.white, Conversions.Hex("#E7C6B8"), Conversions.Hex("#BFD6E6"), Conversions.Hex("#E4ECF2"), Conversions.Hex("#D6F0FF"),
        };

        public TrainLayer(Transform parent, SpriteFactory sprites)
        {
            _root = new GameObject("Trains").transform;
            _root.SetParent(parent, false);
            _sprites = sprites;
        }

        private TrainVisual Create(int id)
        {
            var v = new TrainVisual { Root = new GameObject("Train " + id) };
            Transform t = v.Root.transform;
            t.SetParent(_root, false);
            v.Halo = MapUtil.CreateSprite("Halo", t, _sprites.Glow, MapSorting.Trains - 1, LampColor.WithAlpha(0f));
            v.Halo.sharedMaterial = MaterialLibrary.Glow;
            v.Headlight = MapUtil.CreateSprite("Headlight", t, _sprites.HeadlightCone, MapSorting.Trains - 1, LampColor.WithAlpha(0f));
            v.Headlight.sharedMaterial = MaterialLibrary.Glow;
            v.Wake = MapUtil.CreateSprite("Wake", t, _sprites.LightShaft, MapSorting.Trains - 2, new Color(0.8f, 0.9f, 1f, 0f));
            v.Dot = MapUtil.CreateSprite("Dot", t, _sprites.TrainDot, MapSorting.Trains + 2, DotColor);
            v.Loco = MapUtil.CreateSprite("Loco", t, _sprites.Locomotive, MapSorting.Trains + 1, Color.white);
            v.Ferry = MapUtil.CreateSprite("Ferry", t, _sprites.Ferry, MapSorting.Trains + 1, Color.white);
            v.Cars = new SpriteRenderer[Carriages];
            for (int i = 0; i < Carriages; i++)
                v.Cars[i] = MapUtil.CreateSprite("Car", t, _sprites.Carriage, MapSorting.Trains, Color.white);
            v.Sway = id * 1.7f;
            return v;
        }

        public void UpdateView(CameraController cam, GameSimulation sim, float night)
        {
            List<Train> trains = sim.Trains.Trains;
            while (_visuals.Count < trains.Count) _visuals.Add(Create(_visuals.Count));

            float upp = cam.Size * 2f / Mathf.Max(1, Screen.height);
            float s = MapUtil.ScreenScale;
            bool detail = cam.ZoomT < DetailZoomT;
            Rect view = cam.VisibleRect(cam.Size * 0.15f);
            float time = Time.time;

            // Sizes in world units for a constant on-screen size.
            float locoLen = upp * 26f * s, carLen = upp * 22f * s;
            float locoScale = locoLen / 0.96f, carScale = carLen / 0.80f; // sprites are 96/80 px at ppu 100
            float dotScale = upp * 11f * s / 0.48f;
            float lights = Mathf.Clamp01((night - 0.15f) / 0.5f);
            Color modelTint = ModelTints[Mathf.Clamp(sim.Research.TrainModelLevel, 0, ModelTints.Length - 1)];

            for (int i = 0; i < trains.Count; i++)
            {
                Train t = trains[i];
                TrainVisual v = _visuals[i];
                Route route = sim.Network.Routes[t.RouteId];
                Vec2 head = route.Sample(t.Distance, out Vec2 tangent);
                Vector3 pos = head.ToWorld();
                bool visible = view.Contains(pos);
                if (v.Root.activeSelf != visible) v.Root.SetActive(visible);
                if (!visible) continue;

                Vector2 facing = t.Direction > 0 ? tangent.ToWorld() : -tangent.ToWorld();
                bool vip = t.VipOnboard > 0;
                bool moving = t.State == TrainState.Moving && t.Speed > 0.5f;
                bool ferry = route.Overseas;

                v.Dot.enabled = !detail;
                v.Loco.enabled = detail && !ferry;
                v.Ferry.enabled = detail && ferry;
                for (int c = 0; c < Carriages; c++) v.Cars[c].enabled = detail && !ferry;

                // Night halo around every train; a little brighter when it carries VIPs.
                v.Halo.transform.position = pos;
                float haloSize = (detail ? locoLen * 2.6f : upp * 34f * s) / 1.28f;
                v.Halo.transform.localScale = Vector3.one * haloSize;
                v.Halo.color = (vip ? VipTint : LampColor).WithAlpha(lights * (detail ? 0.35f : 0.5f));

                if (!detail)
                {
                    v.Headlight.enabled = false;
                    v.Wake.enabled = false;
                    v.Dot.transform.position = pos;
                    v.Dot.transform.localScale = Vector3.one * dotScale;
                    v.Dot.color = vip ? VipTint : DotColor;
                    continue;
                }

                if (ferry)
                {
                    float bob = Mathf.Sin(time * 1.6f + v.Sway) * 2.5f;
                    Place(v.Ferry.transform, pos, facing, locoScale * 1.15f, bob);
                    v.Wake.enabled = moving;
                    if (moving)
                    {
                        // Wake: a pale shaft trailing behind the hull.
                        // The shaft is brightest at its top, so point the top at the hull.
                        Vector2 back = -facing.normalized;
                        float wakeLen = locoLen * 2.2f;
                        v.Wake.transform.position = pos + (Vector3)(back * (locoLen * 0.4f + wakeLen * 0.5f));
                        v.Wake.transform.rotation = Quaternion.Euler(0f, 0f, MapUtil.Angle(facing) - 90f);
                        v.Wake.transform.localScale = new Vector3(locoLen * 0.9f / 1.28f, wakeLen / 5.12f, 1f);
                        v.Wake.color = new Color(0.8f, 0.9f, 1f, 0.18f + 0.06f * Mathf.Sin(time * 3f + v.Sway));
                    }
                }
                else
                {
                    v.Wake.enabled = false;
                    // A touch of sway when running fast, like a train taking the curves.
                    float sway = moving ? Mathf.Sin(time * 5f + v.Sway) * Mathf.Min(1.5f, t.Speed * 0.04f) : 0f;
                    Place(v.Loco.transform, pos, facing, locoScale, sway);
                    // Each train wears its class's livery (lightened so it reads on the dark map).
                    Color livery = Livery(sim.ClassOf(t), modelTint);
                    v.Loco.color = vip ? VipTint : livery;
                    float back = locoLen * 0.5f + carLen * 0.55f;
                    for (int c = 0; c < Carriages; c++)
                    {
                        float d = Mathf.Clamp(t.Distance - t.Direction * back, 0f, route.Length);
                        Vec2 p = route.Sample(d, out Vec2 tan);
                        Vector2 f = t.Direction > 0 ? tan.ToWorld() : -tan.ToWorld();
                        float carSway = moving ? Mathf.Sin(time * 5f + v.Sway - (c + 1) * 0.9f) * Mathf.Min(1.5f, t.Speed * 0.04f) : 0f;
                        Place(v.Cars[c].transform, p.ToWorld(), f, carScale, carSway);
                        v.Cars[c].color = Color.Lerp(livery, Color.white, 0.25f);
                        back += carLen * 1.05f;
                    }
                }

                // Headlight cone sweeping ahead at night.
                v.Headlight.enabled = lights > 0.01f;
                if (v.Headlight.enabled)
                {
                    Vector2 dir = facing.normalized;
                    float coneLen = locoLen * 3.2f;
                    // The cone's apex is at the sprite's left edge: put it on the locomotive's nose.
                    v.Headlight.transform.position = pos + (Vector3)(dir * (locoLen * 0.45f + coneLen * 0.5f));
                    v.Headlight.transform.rotation = Quaternion.Euler(0f, 0f, MapUtil.Angle(dir));
                    v.Headlight.transform.localScale = new Vector3(coneLen / 2.56f, coneLen * 0.55f / 1.28f, 1f);
                    float flicker = 0.92f + 0.08f * Mathf.Sin(time * 23f + v.Sway);
                    v.Headlight.color = LampColor.WithAlpha(lights * (moving ? 0.75f : 0.35f) * flicker);
                }
            }
        }

        private readonly Dictionary<int, Color> _liveries = new Dictionary<int, Color>();

        private Color Livery(TrainClass c, Color fallback)
        {
            if (c == null) return fallback;
            if (_liveries.TryGetValue(c.Id, out Color col)) return col;
            Color body = TrainArt.Colour(c.Body).ToColor();
            col = Color.Lerp(body, Color.white, 0.5f);
            col.a = 1f;
            _liveries[c.Id] = col;
            return col;
        }

        private static void Place(Transform tr, Vector3 position, Vector2 facing, float scale, float extraAngle = 0f)
        {
            tr.position = position;
            tr.rotation = Quaternion.Euler(0f, 0f, MapUtil.Angle(facing) + extraAngle);
            tr.localScale = Vector3.one * scale;
        }
    }
}
