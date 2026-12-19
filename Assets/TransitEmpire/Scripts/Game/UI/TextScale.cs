using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The player's text size (Settings: Normal, Large, Larger). Every interface text made by
    /// <see cref="UiFactory"/> is registered here with its designed size; changing the setting
    /// resizes all of them at once, live. Larger sizes use auto-sizing between the designed size
    /// and the larger one, so text grows where its box has room and never spills out of it.
    /// </summary>
    public static class TextScale
    {
        public static readonly float[] Steps = { 1f, 1.15f, 1.3f };
        public static readonly string[] Names = { "Normal", "Large", "Larger" };

        public static float Value { get; private set; } = 1f;

        private static readonly List<ScaledText> Registered = new List<ScaledText>();
        private static int _sincePrune;

        public static float StepValue(int step) => Steps[Mathf.Clamp(step, 0, Steps.Length - 1)];

        /// <summary>Gives a text its designed size (scaled by the setting).</summary>
        public static void Size(TMP_Text text, float size)
        {
            if (text == null) return;
            ScaledText s = Entry(text);
            s.Base = size;
            s.OwnAuto = s.OwnAuto && text.enableAutoSizing;
            if (text.enableAutoSizing && !s.OwnAuto) text.enableAutoSizing = false;
            Apply(s);
        }

        /// <summary>Lets a text shrink from <paramref name="max"/> down to <paramref name="min"/> to fit (the top of the range follows the setting).</summary>
        public static void AutoSize(TMP_Text text, float min, float max)
        {
            if (text == null) return;
            ScaledText s = Entry(text);
            s.Base = max;
            s.OwnAuto = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = max * Value;
            text.fontSize = max * Value;
            s.Applied = Value;
        }

        /// <summary>Changes the setting and resizes every live interface text.</summary>
        public static void Set(float scale)
        {
            Value = Mathf.Clamp(scale, 1f, 1.5f);
            for (int i = Registered.Count - 1; i >= 0; i--)
            {
                ScaledText s = Registered[i];
                if (s == null || s.Text == null) { Registered.RemoveAt(i); continue; }
                Apply(s);
            }
        }

        private static ScaledText Entry(TMP_Text text)
        {
            ScaledText s = text.GetComponent<ScaledText>();
            if (s != null) return s;
            s = text.gameObject.AddComponent<ScaledText>();
            s.Text = text;
            s.Base = text.fontSize;
            // Panels rebuild their texts each time they open: forget the destroyed ones now and then.
            if (++_sincePrune >= 256)
            {
                _sincePrune = 0;
                Registered.RemoveAll(r => r == null);
            }
            Registered.Add(s);
            return s;
        }

        private static void Apply(ScaledText s)
        {
            TMP_Text t = s.Text;
            float k = Value;
            if (t.enableAutoSizing && !s.OwnAuto)
            {
                // A range its owner chose: move the top of the range with the setting.
                t.fontSizeMax = t.fontSizeMax / Mathf.Max(0.01f, s.Applied) * k;
                t.fontSize = t.fontSizeMax;
                s.Applied = k;
                return;
            }
            t.fontSize = s.Base * k;
            if (k > 1.001f)
            {
                t.enableAutoSizing = true;
                t.fontSizeMin = s.Base;
                t.fontSizeMax = s.Base * k;
                s.OwnAuto = true;
            }
            else if (s.OwnAuto)
            {
                t.enableAutoSizing = false;
                s.OwnAuto = false;
            }
            s.Applied = k;
        }
    }

    /// <summary>The designed size of one interface text (see <see cref="TextScale"/>).</summary>
    [DisallowMultipleComponent]
    public sealed class ScaledText : MonoBehaviour
    {
        public TMP_Text Text;
        public float Base;
        public float Applied = 1f;
        /// <summary>Auto-sizing was switched on by the text-size setting (not by the text's owner).</summary>
        public bool OwnAuto;
    }
}
