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
            public LineRenderer Casing, Core, Rails;
            public Vector3[] Points;
            public bool Overseas;
            public Rect Bounds;
            public float LastRailUse;
        }

        private readonly Transform _root;
        private readonly List<RouteVisual> _routes = new List<RouteVisual>();
        private readonly Material _solid, _dashed, _rails;
        private int _railCount;
        private const int MaxRailLines = 48;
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
            Texture2D rails = sprites.ToTexture(RailTrack(), "route_rails", FilterMode.Trilinear, TextureWrapMode.Repeat, true);
            _rails = MaterialLibrary.Textured(rails, "Route Rails");
        }

        public void Sync(TransportNetwork network)
        {
            while (_routes.Count < network.Routes.Count) _routes.Add(Create(network.Routes[_routes.Count]));
        }

        private RouteVisual Create(Route route)
        {
            var v = new RouteVisual { Overseas = route.Overseas };
            v.Points = new Vector3[route.Path.Count];
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < route.Path.Count; i++)
            {
                v.Points[i] = route.Path[i].ToWorld();
                x0 = Mathf.Min(x0, v.Points[i].x); y0 = Mathf.Min(y0, v.Points[i].y);
                x1 = Mathf.Max(x1, v.Points[i].x); y1 = Mathf.Max(y1, v.Points[i].y);
            }
            v.Bounds = Rect.MinMaxRect(x0, y0, x1, y1);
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
        public void UpdateWidths(float unitsPerPixel) => UpdateWidths(unitsPerPixel, 0f, default);

        /// <summary>
        /// Updates widths and, close up (<paramref name="deep"/> &gt; 0), swaps the inked line for real
        /// track: ballast, sleepers and two steel rails along the exact path the trains follow.
        /// </summary>
        public void UpdateWidths(float unitsPerPixel, float deep, Rect view)
        {
            float s = MapUtil.ScreenScale;
            float core = unitsPerPixel * 3.2f * s, casing = unitsPerPixel * 7.5f * s;
            float railAlpha = Mathf.InverseLerp(0.22f, 0.5f, deep);
            // A track bed ~60 m wide (exaggerated so trains fit it), never thinner than a few pixels.
            float railWidth = Mathf.Max(0.06f, unitsPerPixel * 7f * s);
            float now = Time.unscaledTime;
            foreach (RouteVisual v in _routes)
            {
                bool rails = railAlpha > 0f && !v.Overseas && view.width > 0f && v.Bounds.Overlaps(Expand(view, railWidth * 4f));
                if (rails && v.Rails == null && _railCount < MaxRailLines) CreateRails(v);
                else if (rails && v.Rails == null) RecycleOldestRails(now, v);
                if (v.Rails != null)
                {
                    v.Rails.enabled = rails;
                    if (rails)
                    {
                        v.LastRailUse = now;
                        v.Rails.widthMultiplier = railWidth;
                        v.Rails.startColor = v.Rails.endColor = new Color(1f, 1f, 1f, railAlpha);
                    }
                }
                bool hasRails = rails && v.Rails != null;
                v.Casing.widthMultiplier = hasRails ? Mathf.Lerp(casing, railWidth * 1.7f, railAlpha) : casing;
                v.Core.widthMultiplier = v.Overseas ? core * 0.9f : core;
                Color coreColor = v.Overseas ? OverseasColor : CoreColor;
                v.Core.startColor = v.Core.endColor = hasRails ? coreColor.WithAlpha(coreColor.a * (1f - railAlpha)) : coreColor;
            }
            // Dash length of ~14 px regardless of zoom.
            _dashed.mainTextureScale = new Vector2(1f / Mathf.Max(0.0001f, unitsPerPixel * 14f * s), 1f);
            // One texture repeat (four sleepers) per track width.
            _rails.mainTextureScale = new Vector2(1f / railWidth, 1f);
        }

        private static Rect Expand(Rect r, float m) => new Rect(r.xMin - m, r.yMin - m, r.width + 2f * m, r.height + 2f * m);

        private void CreateRails(RouteVisual v)
        {
            v.Rails = CreateLine("Rails", MapSorting.RouteCore, _rails, Color.white, v.Points);
            v.Rails.textureMode = LineTextureMode.Tile;
            v.Rails.numCornerVertices = 4;
            v.Rails.numCapVertices = 0;
            v.Rails.transform.SetParent(v.Core.transform, false);
            _railCount++;
        }

        private void RecycleOldestRails(float now, RouteVisual target)
        {
            RouteVisual oldest = null;
            foreach (RouteVisual v in _routes)
                if (v.Rails != null && now - v.LastRailUse > 0.5f && (oldest == null || v.LastRailUse < oldest.LastRailUse)) oldest = v;
            if (oldest == null) return;
            UnityEngine.Object.Destroy(oldest.Rails.gameObject);
            oldest.Rails = null;
            _railCount--;
            CreateRails(target);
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
            if (_routes[routeId].Rails != null) _routes[routeId].Rails.gameObject.SetActive(visible);
        }

        /// <summary>
        /// One repeat of track seen from above (u along the line, v across): a gravel bed with
        /// soft shoulders, four dark timber sleepers, and two pairs of moonlit steel rails.
        /// </summary>
        private static PImage RailTrack()
        {
            const int W = 64, H = 64;
            var img = new PImage(W, H);
            var rng = new System.Random(5);
            Rgba gravel = Rgba.Hex("#3B3D3C"), gravelDark = Rgba.Hex("#262827"), sleeper = Rgba.Hex("#2A231F"), sleeperLit = Rgba.Hex("#3D332C");
            Rgba steel = Rgba.Hex("#A9BAC4"), steelShade = Rgba.Hex("#55626B");
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                float shoulder = Mathf.Clamp01((0.5f - Mathf.Abs(v - 0.5f)) / 0.1f);
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    Rgba c = Rgba.Lerp(gravel, gravelDark, (float)rng.NextDouble() * 0.6f);
                    float a = shoulder * shoulder * (3f - 2f * shoulder);
                    // One centred track (trains run on the path's centre line): sleepers and two rails.
                    float dv = Mathf.Abs(v - 0.5f);
                    float su = (u * 4f) % 1f;
                    if (dv < 0.26f && su > 0.2f && su < 0.6f) c = su < 0.3f ? sleeperLit : sleeper;
                    for (int rail = -1; rail <= 1; rail += 2)
                    {
                        float rv = 0.5f + rail * 0.15f;
                        float d = Mathf.Abs(v - rv);
                        if (d < 0.028f) c = Rgba.Lerp(steel, steelShade, (v - rv + 0.028f) / 0.056f * 0.7f);
                    }
                    img.Set(x, y, new Rgba(c.r, c.g, c.b, a));
                }
            }
            return img;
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
