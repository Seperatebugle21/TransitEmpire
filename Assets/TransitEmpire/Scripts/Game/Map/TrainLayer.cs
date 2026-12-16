using System.Collections.Generic;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Renders every train on the map with level of detail: a glowing dot when zoomed out, and a
    /// locomotive with carriages that follow the curve of the line when zoomed in. Visuals are
    /// pooled and culled against the camera so hundreds of trains stay cheap on iPhone.
    /// </summary>
    public sealed class TrainLayer
    {
        private const int Carriages = 2;
        private const float DetailZoomT = 0.42f;

        private sealed class TrainVisual
        {
            public GameObject Root;
            public SpriteRenderer Dot;
            public SpriteRenderer Loco;
            public SpriteRenderer[] Cars;
        }

        private readonly Transform _root;
        private readonly SpriteFactory _sprites;
        private readonly List<TrainVisual> _visuals = new List<TrainVisual>();
        private static readonly Color DotColor = Conversions.Hex("#E8D3A6");
        private static readonly Color VipTint = Conversions.Hex("#E3B66C");

        public TrainLayer(Transform parent, SpriteFactory sprites)
        {
            _root = new GameObject("Trains").transform;
            _root.SetParent(parent, false);
            _sprites = sprites;
        }

        private TrainVisual Create(int id)
        {
            var v = new TrainVisual { Root = new GameObject("Train " + id) };
            v.Root.transform.SetParent(_root, false);
            v.Dot = MapUtil.CreateSprite("Dot", v.Root.transform, _sprites.TrainDot, MapSorting.Trains + 2, DotColor);
            v.Loco = MapUtil.CreateSprite("Loco", v.Root.transform, _sprites.Locomotive, MapSorting.Trains + 1, Color.white);
            v.Cars = new SpriteRenderer[Carriages];
            for (int i = 0; i < Carriages; i++)
                v.Cars[i] = MapUtil.CreateSprite("Car", v.Root.transform, _sprites.Carriage, MapSorting.Trains, Color.white);
            return v;
        }

        public void UpdateView(CameraController cam, GameSimulation sim)
        {
            List<Train> trains = sim.Trains.Trains;
            while (_visuals.Count < trains.Count) _visuals.Add(Create(_visuals.Count));

            float upp = cam.Size * 2f / Mathf.Max(1, Screen.height);
            float s = MapUtil.ScreenScale;
            bool detail = cam.ZoomT < DetailZoomT;
            Rect view = cam.VisibleRect(cam.Size * 0.15f);

            // Sizes in world units for a constant on-screen size.
            float locoLen = upp * 26f * s, carLen = upp * 22f * s;
            float locoScale = locoLen / 0.96f, carScale = carLen / 0.80f; // sprites are 96/80 px at ppu 100
            float dotScale = upp * 11f * s / 0.48f;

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
                Color tint = t.VipOnboard > 0 ? VipTint : Color.white;

                v.Dot.enabled = !detail;
                v.Loco.enabled = detail;
                for (int c = 0; c < Carriages; c++) v.Cars[c].enabled = detail;

                if (!detail)
                {
                    v.Dot.transform.position = pos;
                    v.Dot.transform.localScale = Vector3.one * dotScale;
                    v.Dot.color = t.VipOnboard > 0 ? VipTint : DotColor;
                    continue;
                }

                Place(v.Loco.transform, pos, facing, locoScale);
                v.Loco.color = tint;
                float back = locoLen * 0.5f + carLen * 0.55f;
                for (int c = 0; c < Carriages; c++)
                {
                    float d = Mathf.Clamp(t.Distance - t.Direction * back, 0f, route.Length);
                    Vec2 p = route.Sample(d, out Vec2 tan);
                    Vector2 f = t.Direction > 0 ? tan.ToWorld() : -tan.ToWorld();
                    Place(v.Cars[c].transform, p.ToWorld(), f, carScale);
                    // Hide carriages that would fold back past the end of the line in a station.
                    v.Cars[c].enabled = d > 0.001f && d < route.Length - 0.001f || t.State == TrainState.Moving;
                    back += carLen * 1.05f;
                }
            }
        }

        private static void Place(Transform tr, Vector3 position, Vector2 facing, float scale)
        {
            tr.position = position;
            tr.rotation = Quaternion.Euler(0f, 0f, MapUtil.Angle(facing));
            tr.localScale = Vector3.one * scale;
        }
    }
}
