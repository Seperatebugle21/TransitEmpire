using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Shared materials. World renderers use the bundled unlit "TransitEmpire/Sprite" shader so
    /// the game renders identically under URP (2D Renderer) and the built-in pipeline, without
    /// requiring 2D lights. If that shader is somehow missing, the pipeline's default sprite
    /// material (taken from a SpriteRenderer probe) is used instead.
    /// </summary>
    public static class MaterialLibrary
    {
        private static Material _sprite;
        private static Material _mist;
        private static bool _mistResolved;

        public static Material Sprite
        {
            get
            {
                if (_sprite != null) return _sprite;
                Shader shader = Shader.Find("TransitEmpire/Sprite");
                if (shader == null) shader = Resources.Load<Shader>("Shaders/TransitEmpireSprite");
                if (shader != null && shader.isSupported)
                {
                    _sprite = new Material(shader) { name = "TE Sprite" };
                    return _sprite;
                }
                var probe = new GameObject("MaterialProbe");
                var sr = probe.AddComponent<SpriteRenderer>();
                _sprite = sr.sharedMaterial;
                Object.Destroy(probe);
                if (_sprite == null) _sprite = new Material(Shader.Find("Sprites/Default"));
                return _sprite;
            }
        }

        private static Material _glow, _uiGlow;
        private static bool _glowResolved, _uiGlowResolved;

        private static Shader FindShader(string name, string resource)
        {
            Shader shader = Shader.Find(name);
            if (shader == null) shader = Resources.Load<Shader>("Shaders/" + resource);
            return shader != null && shader.isSupported ? shader : null;
        }

        /// <summary>Additive light material for world sprites; falls back to the normal sprite material.</summary>
        public static Material Glow
        {
            get
            {
                if (!_glowResolved)
                {
                    _glowResolved = true;
                    Shader s = FindShader("TransitEmpire/Glow", "TransitEmpireGlow");
                    if (s != null) _glow = new Material(s) { name = "TE Glow" };
                }
                return _glow != null ? _glow : Sprite;
            }
        }

        /// <summary>Additive material for uGUI graphics; null means use the default UI material.</summary>
        public static Material UiGlow
        {
            get
            {
                if (!_uiGlowResolved)
                {
                    _uiGlowResolved = true;
                    Shader s = FindShader("TransitEmpire/UIGlow", "TransitEmpireUIGlow");
                    if (s != null) _uiGlow = new Material(s) { name = "TE UI Glow" };
                }
                return _uiGlow;
            }
        }

        /// <summary>Animated water-glint material; null if the shader is unavailable.</summary>
        public static Material CreateWater(Texture2D noise)
        {
            Shader s = FindShader("TransitEmpire/Water", "TransitEmpireWater");
            if (s == null) return null;
            var m = new Material(s) { name = "TE Water" };
            m.SetTexture("_NoiseTex", noise);
            return m;
        }

        /// <summary>A sprite-shader material instance with a fixed main texture (for LineRenderers).</summary>
        public static Material Textured(Texture texture, string name)
        {
            var m = new Material(Sprite) { name = name, mainTexture = texture };
            return m;
        }

        /// <summary>
        /// Animated mist material (Resources/Shaders/TransitEmpireMist.shader). Returns null if the
        /// shader is unavailable, in which case callers fall back to the plain sprite material.
        /// </summary>
        public static Material CreateMist(Texture2D noise)
        {
            if (!_mistResolved)
            {
                _mistResolved = true;
                Shader shader = Shader.Find("TransitEmpire/Mist");
                if (shader == null) shader = Resources.Load<Shader>("Shaders/TransitEmpireMist");
                if (shader != null && shader.isSupported) _mist = new Material(shader);
            }
            if (_mist == null) return null;
            var m = new Material(_mist);
            m.SetTexture("_NoiseTex", noise);
            return m;
        }
    }
}
