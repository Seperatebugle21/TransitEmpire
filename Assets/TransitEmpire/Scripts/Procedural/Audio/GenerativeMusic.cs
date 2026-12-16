using System;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Endless generative ambient score, rendered in real time on the audio thread.
    /// Slow minor-key chord changes on soft detuned pads, a quiet drone, and sparse piano-like
    /// notes wandering a pentatonic scale, all bathed in reverb. It never repeats exactly.
    /// <see cref="Render"/> is allocation-free and must only be called from one thread.
    /// </summary>
    public sealed class GenerativeMusic
    {
        private readonly int _sampleRate;
        private readonly Reverb _reverbL, _reverbR;
        private NoiseSource _rng;
        private OnePole _padFilterL, _padFilterR;

        // D minor colours: Dm9, Bbmaj7, Fmaj7/A, Csus2, Gm7, Am7.
        private static readonly int[][] Chords =
        {
            new[] { 50, 57, 64, 65, 69 },
            new[] { 46, 53, 57, 62, 65 },
            new[] { 45, 53, 57, 60, 64 },
            new[] { 48, 55, 60, 62, 67 },
            new[] { 43, 50, 58, 62, 65 },
            new[] { 45, 52, 60, 64, 67 },
        };
        private static readonly int[] Progression = { 0, 1, 2, 3, 0, 4, 5, 3 };
        private static readonly int[] Scale = { 62, 65, 67, 69, 72, 74, 77, 79, 81 };

        private const float ChordSeconds = 9f;
        private double _time;
        private int _chordStep;
        private float _chordBlend = 1f;
        private int _currentChord, _previousChord;
        private readonly float[] _padPhase = new float[20];

        private struct Note { public float Freq; public float Age; public float Amp; public float Pan; public bool Active; public float Phase1, Phase2; }
        private readonly Note[] _notes = new Note[10];
        private float _nextNoteIn = 2f;
        private int _lastScaleIndex = 3;

        public float Volume = 0.5f;

        public GenerativeMusic(int sampleRate, uint seed)
        {
            _sampleRate = sampleRate;
            _rng = new NoiseSource(seed);
            _reverbL = new Reverb(sampleRate, 0) { Wet = 0.45f, Feedback = 0.88f, Damp = 0.4f };
            _reverbR = new Reverb(sampleRate, 23) { Wet = 0.45f, Feedback = 0.88f, Damp = 0.4f };
            _padFilterL.SetCutoff(1100f, sampleRate);
            _padFilterR.SetCutoff(1000f, sampleRate);
            _currentChord = Progression[0];
            _previousChord = _currentChord;
        }

        private float Random01() => _rng.Next() * 0.5f + 0.5f;

        /// <summary>Fills an interleaved buffer (1 or 2 channels).</summary>
        public void Render(float[] data, int channels)
        {
            float dt = 1f / _sampleRate;
            int frames = data.Length / Math.Max(1, channels);
            for (int f = 0; f < frames; f++)
            {
                _time += dt;
                double chordTime = _time - _chordStep * ChordSeconds;
                if (chordTime >= ChordSeconds)
                {
                    _chordStep++;
                    _previousChord = _currentChord;
                    _currentChord = Progression[_chordStep % Progression.Length];
                    _chordBlend = 0f;
                }
                if (_chordBlend < 1f) _chordBlend = Math.Min(1f, _chordBlend + dt / 3.5f);

                // Pads: detuned triangle pairs, crossfading between chords.
                float padL = 0f, padR = 0f;
                int[] cur = Chords[_currentChord], prev = Chords[_previousChord];
                for (int v = 0; v < 5; v++)
                {
                    float wNew = _chordBlend, wOld = 1f - _chordBlend;
                    padL += Voice(v * 2, Dsp.MidiToHz(cur[v]), dt) * wNew + Voice(10 + v * 2, Dsp.MidiToHz(prev[v]), dt) * wOld;
                    padR += Voice(v * 2 + 1, Dsp.MidiToHz(cur[v]) * 1.004f, dt) * wNew + Voice(11 + v * 2, Dsp.MidiToHz(prev[v]) * 1.004f, dt) * wOld;
                }
                float breathe = 0.75f + 0.25f * (float)Math.Sin(_time * 0.21);
                padL = _padFilterL.Process(padL) * 0.05f * breathe;
                padR = _padFilterR.Process(padR) * 0.05f * breathe;

                // Sparse notes.
                _nextNoteIn -= dt;
                if (_nextNoteIn <= 0f)
                {
                    _nextNoteIn = 0.9f + Random01() * 3.2f;
                    if (Random01() < 0.8f) TriggerNote();
                }
                float noteL = 0f, noteR = 0f;
                for (int i = 0; i < _notes.Length; i++)
                {
                    if (!_notes[i].Active) continue;
                    ref Note n = ref _notes[i];
                    n.Age += dt;
                    n.Phase1 += n.Freq * dt;
                    n.Phase2 += n.Freq * 2.003f * dt;
                    float env = (float)Math.Exp(-n.Age / 2.4f) * Math.Min(1f, n.Age / 0.008f);
                    if (env < 0.0005f) { n.Active = false; continue; }
                    float s = ((float)Math.Sin(Dsp.TwoPi * n.Phase1) + (float)Math.Sin(Dsp.TwoPi * n.Phase2) * 0.18f * (float)Math.Exp(-n.Age / 0.4f)) * env * n.Amp;
                    noteL += s * (1f - n.Pan);
                    noteR += s * n.Pan;
                }

                float l = _reverbL.Process(padL + noteL * 0.11f);
                float r = _reverbR.Process(padR + noteR * 0.11f);
                l = Dsp.SoftClip(l * 2.2f) * Volume;
                r = Dsp.SoftClip(r * 2.2f) * Volume;
                if (channels == 1) data[f] = (l + r) * 0.5f;
                else
                {
                    data[f * channels] = l;
                    data[f * channels + 1] = r;
                    for (int c = 2; c < channels; c++) data[f * channels + c] = 0f;
                }
            }
        }

        private float Voice(int index, float freq, float dt)
        {
            _padPhase[index] += freq * dt;
            if (_padPhase[index] > 1000f) _padPhase[index] -= 1000f;
            return Dsp.Triangle(_padPhase[index]);
        }

        private void TriggerNote()
        {
            int step = (int)Math.Round((Random01() - 0.5f) * 4f);
            _lastScaleIndex = Math.Max(0, Math.Min(Scale.Length - 1, _lastScaleIndex + step));
            for (int i = 0; i < _notes.Length; i++)
            {
                if (_notes[i].Active) continue;
                _notes[i] = new Note
                {
                    Freq = Dsp.MidiToHz(Scale[_lastScaleIndex]),
                    Amp = 0.5f + Random01() * 0.5f,
                    Pan = 0.25f + Random01() * 0.5f,
                    Active = true,
                };
                return;
            }
        }
    }

    /// <summary>Real-time wind and distant crowd murmur; <see cref="Crowd"/> fades the murmur in.</summary>
    public sealed class AmbienceGenerator
    {
        private NoiseSource _noise;
        private OnePole _wind, _crowd1, _crowd2;
        private readonly int _sampleRate;
        private double _time;
        public float Crowd;
        public float Volume = 0.5f;

        public AmbienceGenerator(int sampleRate, uint seed)
        {
            _sampleRate = sampleRate;
            _noise = new NoiseSource(seed);
            _wind.SetCutoff(380f, sampleRate);
            _crowd1.SetCutoff(900f, sampleRate);
            _crowd2.SetCutoff(250f, sampleRate);
        }

        public void Render(float[] data, int channels)
        {
            float dt = 1f / _sampleRate;
            int frames = data.Length / Math.Max(1, channels);
            for (int f = 0; f < frames; f++)
            {
                _time += dt;
                float gust = 0.55f + 0.45f * (float)Math.Sin(_time * 0.13 + Math.Sin(_time * 0.031) * 2.0);
                float wind = _wind.Process(_noise.Next()) * gust * 0.5f;
                float murmur = (_crowd1.Process(_noise.Next()) - _crowd2.Process(_noise.Next())) * (0.6f + 0.4f * (float)Math.Sin(_time * 1.7)) * Crowd * 0.4f;
                float s = (wind + murmur) * Volume;
                for (int c = 0; c < channels; c++) data[f * channels + c] = s;
            }
        }
    }
}
