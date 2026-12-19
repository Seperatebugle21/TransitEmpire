using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// A short buzz for the big moments (a new city or country, a story chapter, a milestone),
    /// when the player has switched haptics on. Rate-limited so moments that coincide give one buzz.
    /// </summary>
    public static class Haptics
    {
        private static float _last = -10f;

        public static void Pulse()
        {
            if (Game.Settings == null || !Game.Settings.haptics || !Application.isMobilePlatform) return;
            if (Time.unscaledTime - _last < 1.5f) return;
            _last = Time.unscaledTime;
#if UNITY_IOS || UNITY_ANDROID
            Handheld.Vibrate();
#endif
        }
    }
}
