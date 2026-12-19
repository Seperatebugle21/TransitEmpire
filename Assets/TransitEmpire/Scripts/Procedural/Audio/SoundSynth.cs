using System;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Synthesises the game's sound effects as mono PCM (44.1 kHz). Glassy bells, soft mallets
    /// and breathy noise, all with a touch of reverb: quiet, airy and a little sad, never "arcade".
    /// </summary>
    public static class SoundSynth
    {
        public const int SampleRate = 44100;

        public static readonly string[] All = { "tap", "open", "close", "purchase", "discover", "event", "event_bad", "vip", "coin", "horn", "error", "whoosh", "fanfare", "page" };

        public static float[] Generate(string id)
        {
            switch (id)
            {
                case "tap": return Finish(Mallet(0.09f, 2200f, 0.5f), 0.12f, 0.6f);
                case "open": return Finish(Sweep(0.22f, 300f, 900f, 0.25f), 0.25f, 0.5f);
                case "close": return Finish(Sweep(0.2f, 800f, 280f, 0.22f), 0.25f, 0.5f);
                case "purchase": return Finish(Bells(new[] { 74f, 81f }, 0.09f, 1.3f, 0.55f), 0.35f, 0.55f);
                case "discover": return Finish(Discovery(), 0.45f, 0.8f);
                case "event": return Finish(Bells(new[] { 69f, 72f }, 0.18f, 2.0f, 0.5f), 0.4f, 0.55f);
                case "event_bad": return Finish(Bells(new[] { 62f, 61f }, 0.2f, 2.0f, 0.45f), 0.4f, 0.5f);
                case "vip": return Finish(Shimmer(), 0.4f, 0.55f);
                case "coin": return Finish(Bells(new[] { 88f }, 0f, 0.35f, 0.25f), 0.15f, 0.35f);
                case "horn": return Finish(Horn(), 0.5f, 0.6f);
                case "error": return Finish(Mallet(0.18f, 220f, 0.6f), 0.2f, 0.5f);
                case "whoosh": return Finish(Whoosh(), 0.3f, 0.5f);
                // A slow rising chord for wonders and chapters of the story.
                case "fanfare": return Finish(Bells(new[] { 62f, 66f, 69f, 74f, 78f }, 0.14f, 2.8f, 0.42f), 0.6f, 0.6f);
                // A soft turn of paper between story pages.
                case "page": return Finish(Sweep(0.32f, 1500f, 520f, 0.1f), 0.3f, 0.3f);
                default: return new float[1];
            }
        }

        private static float[] Buffer(float seconds) => new float[(int)(seconds * SampleRate)];

        /// <summary>Soft wooden/glass tap.</summary>
        private static float[] Mallet(float length, float freq, float gain)
        {
            var b = Buffer(length + 0.05f);
            var noise = new NoiseSource(7);
            var lp = new OnePole();
            lp.SetCutoff(freq * 1.5f, SampleRate);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SampleRate;
                float env = (float)Math.Exp(-t / (length * 0.25f));
                float tone = (float)Math.Sin(Dsp.TwoPi * freq * t) * 0.6f + (float)Math.Sin(Dsp.TwoPi * freq * 1.51f * t) * 0.25f;
                float click = lp.Process(noise.Next()) * (float)Math.Exp(-t / 0.004f);
                b[i] = (tone * env + click * 0.6f) * gain;
            }
            return b;
        }

        private static float[] Sweep(float length, float f0, float f1, float gain)
        {
            var b = Buffer(length);
            var noise = new NoiseSource(11);
            var lp = new OnePole();
            float phase = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float f = f0 + (f1 - f0) * t;
                lp.SetCutoff(f * 2f, SampleRate);
                phase += f / SampleRate;
                float env = (float)Math.Sin(Math.PI * t);
                b[i] = ((float)Math.Sin(Dsp.TwoPi * phase) * 0.35f + lp.Process(noise.Next()) * 0.6f) * env * env * gain;
            }
            return b;
        }

        /// <summary>Struck glass bells: inharmonic partials with individual decays.</summary>
        private static float[] Bells(float[] notes, float spacing, float decay, float gain)
        {
            float length = spacing * notes.Length + decay * 1.6f;
            var b = Buffer(length);
            float[] ratios = { 1f, 2.0f, 2.76f, 4.07f, 5.4f };
            float[] amps = { 1f, 0.35f, 0.22f, 0.12f, 0.06f };
            for (int n = 0; n < notes.Length; n++)
            {
                float f0 = Dsp.MidiToHz(notes[n]);
                int start = (int)(n * spacing * SampleRate);
                for (int i = start; i < b.Length; i++)
                {
                    float t = (i - start) / (float)SampleRate;
                    float s = 0f;
                    for (int p = 0; p < ratios.Length; p++)
                        s += (float)Math.Sin(Dsp.TwoPi * f0 * ratios[p] * t) * amps[p] * (float)Math.Exp(-t * (1f + p * 0.9f) / decay);
                    float attack = Math.Min(1f, t / 0.003f);
                    b[i] += s * attack * gain * 0.5f;
                }
            }
            return b;
        }

        private static float[] Discovery()
        {
            // A rising arpeggio of bells over a slow, breathing low swell.
            float[] notes = { 62f, 69f, 74f, 77f, 81f };
            var bells = Bells(notes, 0.13f, 1.8f, 0.5f);
            var b = Buffer(3.2f);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SampleRate;
                float env = (float)Math.Sin(Math.PI * Math.Min(1.0, t / 3.0));
                float swell = (Dsp.Triangle(Dsp.MidiToHz(50f) * t) * 0.5f + (float)Math.Sin(Dsp.TwoPi * Dsp.MidiToHz(57f) * t) * 0.5f) * env * 0.16f;
                b[i] = swell + (i < bells.Length ? bells[i] : 0f);
            }
            return b;
        }

        private static float[] Shimmer()
        {
            var b = Buffer(1.6f);
            var noise = new NoiseSource(23);
            float[] notes = { 84f, 88f, 91f, 96f };
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float start = n * 0.06f;
                    if (t < start) continue;
                    float tt = t - start;
                    s += (float)Math.Sin(Dsp.TwoPi * Dsp.MidiToHz(notes[n]) * tt) * (float)Math.Exp(-tt / 0.5f) * 0.25f;
                }
                s += noise.Next() * 0.04f * (float)Math.Exp(-t / 0.3f);
                b[i] = s;
            }
            return b;
        }

        /// <summary>A distant two-tone train horn, softened by the air.</summary>
        private static float[] Horn()
        {
            var b = Buffer(2.4f);
            var lp = new OnePole();
            lp.SetCutoff(900f, SampleRate);
            float f1 = Dsp.MidiToHz(57f), f2 = Dsp.MidiToHz(61f);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SampleRate;
                float env = Math.Min(1f, t / 0.25f) * Math.Min(1f, (2.2f - t) / 0.6f);
                if (env < 0f) env = 0f;
                float vib = 1f + (float)Math.Sin(Dsp.TwoPi * 5f * t) * 0.003f;
                float s = Dsp.Triangle(f1 * vib * t) + Dsp.Triangle(f2 * vib * t) * 0.8f;
                b[i] = lp.Process(s) * env * 0.35f;
            }
            return b;
        }

        private static float[] Whoosh()
        {
            var b = Buffer(0.7f);
            var noise = new NoiseSource(31);
            var lp = new OnePole();
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                lp.SetCutoff(300f + 2500f * (float)Math.Sin(Math.PI * t), SampleRate);
                float env = (float)Math.Sin(Math.PI * t);
                b[i] = lp.Process(noise.Next()) * env * env * 0.5f;
            }
            return b;
        }

        /// <summary>Adds reverb, normalises to <paramref name="peak"/> and fades the tail.</summary>
        private static float[] Finish(float[] dry, float wet, float peak)
        {
            int tail = (int)(SampleRate * 0.6f);
            var outBuf = new float[dry.Length + tail];
            var reverb = new Reverb(SampleRate) { Wet = wet, Feedback = 0.8f, Damp = 0.35f };
            float max = 1e-5f;
            for (int i = 0; i < outBuf.Length; i++)
            {
                float x = i < dry.Length ? dry[i] : 0f;
                outBuf[i] = reverb.Process(x);
                max = Math.Max(max, Math.Abs(outBuf[i]));
            }
            float g = peak / max;
            for (int i = 0; i < outBuf.Length; i++)
            {
                float fade = i > outBuf.Length - tail / 2 ? (outBuf.Length - i) / (tail / 2f) : 1f;
                outBuf[i] *= g * fade;
            }
            return outBuf;
        }
    }
}
