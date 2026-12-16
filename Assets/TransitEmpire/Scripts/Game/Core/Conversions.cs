using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>Conversions between engine-free simulation types and Unity types. 1 Unity unit = 1 km.</summary>
    public static class Conversions
    {
        public static Vector3 ToWorld(this Vec2 v, float z = 0f) => new Vector3(v.x, v.y, z);
        public static Vec2 ToVec2(this Vector3 v) => new Vec2(v.x, v.y);
        public static Vec2 ToVec2(this Vector2 v) => new Vec2(v.x, v.y);
        public static Color ToColor(this Rgba c) => new Color(c.r, c.g, c.b, c.a);
        public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static Color Hex(string hex) => Rgba.Hex(hex).ToColor();
    }
}
