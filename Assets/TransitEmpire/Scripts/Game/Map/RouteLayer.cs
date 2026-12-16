using System.Collections.Generic;
using TransitEmpire.Simulation;
using UnityEngine;
using PImage = TransitEmpire.Procedural.Image;
using Rgba = TransitEmpire.Procedural.Rgba;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Draws every route as a soft dark casing with a pale core, like an inked rail line on an old
    /// survey map. Overseas ferry routes are dashed. Line widths follow the zoom so they keep a
    /// constant on-screen thickness. New routes can "draw in" from their origin.
    /// </summary>
    public sealed class RouteLayer
    {
        private sealed class RouteVisual
        {
            public LineRenderer Casing, Core;
            public Vector3[] Points;
            public bool Overseas;
        }

        private readonly Transform _root;
        private readonly List<RouteVisual> _routes = new List<RouteVisual>();
        private readonly Material _solid, _dashed;
        private static readonly Color CasingColor = new Color(0.02f, 0.035f, 0.05f, 0.75f);
        private static readonly Color CoreColor = Conversions.Hex("#B9CCD6");
        private static readonly Color OverseasColor = Conversions.Hex("#7FA6B8");

        public RouteLayer(Transform parent, SpriteFactory sprites)
        {
            _root = new GameObject("Routes").transform;
            _root.SetParent(parent, false);
            _solid = MaterialLibrary.Textured(sprites.ToTexture(SoftLine(), "route_soft"), "Route Solid");
            Texture2D dash = sprites.ToTexture(DashLine(), "route_dash", FilterMode.Bilinear, TextureWrapMode.Repeat);
            _dashed = MaterialLibrary.Textured(dash, "Route Dashed");
        }

        public void Sync(TransportNetwork network)
        {
            while (_routes.Count < network.Routes.Count) _routes.Add(Create(network.Routes[_routes.Count]));
        }

        private RouteVisual Create(Route route)
        {
            var v = new RouteVisual { Overseas = route.Overseas };
            v.Points = new Vector3[route.Path.Count];
            for (int i = 0; i < route.Path.Count; i++) v.Points[i] = route.Path[i].ToWorld();
            v.Casing = CreateLine("Route " + route.Id + " casing", MapSorting.RouteCasing, _solid, CasingColor, v.Points);
            v.Core = CreateLine("Route " + route.Id, MapSorting.RouteCore, route.Overseas ? _dashed : _solid,
                route.Overseas ? OverseasColor : CoreColor, v.Points);
            if (route.Overseas) v.Core.textureMode = LineTextureMode.Tile;
            return v;
        }

        private LineRenderer CreateLine(string name, int order, Material material, Color color, Vector3[] points)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = material;
            lr.sortingOrder = order;
            lr.startColor = lr.endColor = color;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 2;
            lr.alignment = LineAlignment.TransformZ;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = points.Length;
            lr.SetPositions(points);
            return lr;
        }

        /// <summary>Updates widths after a zoom change. unitsPerPixel = world km per screen pixel.</summary>
        public void UpdateWidths(float unitsPerPixel)
        {
            float s = MapUtil.ScreenScale;
            float core = unitsPerPixel * 3.2f * s, casing = unitsPerPixel * 7.5f * s;
            foreach (RouteVisual v in _routes)
            {
                v.Casing.widthMultiplier = casing;
                v.Core.widthMultiplier = v.Overseas ? core * 0.9f : core;
            }
            // Dash length of ~14 px regardless of zoom.
            _dashed.mainTextureScale = new Vector2(1f / Mathf.Max(0.0001f, unitsPerPixel * 14f * s), 1f);
        }

        /// <summary>Animates the newest route drawing outwards from its origin station.</summary>
        public void DrawIn(int routeId, bool fromA, float duration, System.Action done)
        {
            if (routeId < 0 || routeId >= _routes.Count) { done?.Invoke(); return; }
            RouteVisual v = _routes[routeId];
            Vector3[] pts = v.Points;
            if (!fromA)
            {
                pts = (Vector3[])v.Points.Clone();
                System.Array.Reverse(pts);
            }
            int n = pts.Length;
            var buffer = new Vector3[n];
            Tweens.To(0f, 1f, duration, t =>
            {
                float f = t * (n - 1);
                int full = Mathf.Clamp(Mathf.FloorToInt(f), 0, n - 1);
                for (int i = 0; i <= full; i++) buffer[i] = pts[i];
                int count = full + 1;
                if (full < n - 1)
                {
                    buffer[count] = Vector3.Lerp(pts[full], pts[full + 1], f - full);
                    count++;
                }
                foreach (LineRenderer lr in new[] { v.Casing, v.Core })
                {
                    lr.positionCount = count;
                    for (int i = 0; i < count; i++) lr.SetPosition(i, buffer[i]);
                }
            }, Ease.InOutSine, () =>
            {
                v.Casing.positionCount = v.Core.positionCount = v.Points.Length;
                v.Casing.SetPositions(v.Points);
                v.Core.SetPositions(v.Points);
                done?.Invoke();
            });
        }

        public void SetRouteVisible(int routeId, bool visible)
        {
            if (routeId < 0 || routeId >= _routes.Count) return;
            _routes[routeId].Casing.enabled = visible;
            _routes[routeId].Core.enabled = visible;
        }

        private static PImage SoftLine()
        {
            // u runs along the line, v across it: soft edges across v.
            var img = new PImage(4, 32);
            for (int y = 0; y < 32; y++)
            {
                float d = Mathf.Abs((y + 0.5f) / 32f - 0.5f) * 2f;
                float a = Mathf.Clamp01((1f - d) / 0.35f);
                for (int x = 0; x < 4; x++) img.Set(x, y, new Rgba(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
            return img;
        }

        private static PImage DashLine()
        {
            var img = new PImage(32, 16);
            for (int y = 0; y < 16; y++)
            {
                float d = Mathf.Abs((y + 0.5f) / 16f - 0.5f) * 2f;
                float edge = Mathf.Clamp01((1f - d) / 0.4f);
                for (int x = 0; x < 32; x++)
                {
                    float u = (x + 0.5f) / 32f;
                    float dash = Mathf.Clamp01((0.62f - Mathf.Abs(u - 0.5f) * 2f) * 8f);
                    img.Set(x, y, new Rgba(1f, 1f, 1f, edge * dash));
                }
            }
            return img;
        }
    }
}
