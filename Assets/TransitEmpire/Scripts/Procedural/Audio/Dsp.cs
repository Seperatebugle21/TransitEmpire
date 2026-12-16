using System;

namespace TransitEmpire.Procedural
{
    /// <summary>Tiny DSP building blocks. All allocation-free after construction (audio-thread safe).</summary>
    public static class Dsp
    {
        public const float TwoPi = (float)(Math.PI * 2.0);

        public static float MidiToHz(float note) => 440f * (float)Math.Pow(2.0, (note - 69f) / 12f);

        public static float Triangle(float phase)
        {
            float t = phase - (float)Math.Floor(phase);
            return t < 0.5f ? t * 4f - 1f : 3f - t * 4f;
        }

        public static float SoftClip(float x) => x / (1f + Math.Abs(x));
    }

    /// <summary>Xorshift white noise, deterministic and cheap.</summary>
    public struct NoiseSource
    {
        private uint _state;
        public NoiseSource(uint seed) { _state = seed == 0 ? 2463534242u : seed; }
        public float Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0xFFFFFF) / 8388608f - 1f;
        }
    }

    /// <summary>One-pole low-pass filter.</summary>
    public struct OnePole
    {
        private float _z;
        public float Coefficient;
        public void SetCutoff(float hz, float sampleRate) => Coefficient = (float)Math.Exp(-Dsp.TwoPi * hz / sampleRate);
        public float Process(float x) { _z = x * (1f - Coefficient) + _z * Coefficient; return _z; }
    }

    /// <summary>Compact Schroeder/Freeverb-style reverb (4 combs + 2 all-passes per channel).</summary>
    public sealed class Reverb
    {
        private readonly float[][] _comb;
        private readonly int[] _combIndex;
        private readonly float[] _combFilter;
        private readonly float[][] _allpass;
        private readonly int[] _allpassIndex;
        public float Feedback = 0.84f;
        public float Damp = 0.3f;
        public float Wet = 0.3f;

        public Reverb(int sampleRate, int seedOffset = 0)
        {
            float scale = sampleRate / 44100f;
            int[] combLengths = { 1116, 1188, 1277, 1356 };
            int[] allpassLengths = { 556, 441 };
            _comb = new float[4][];
            _combIndex = new int[4];
            _combFilter = new float[4];
            for (int i = 0; i < 4; i++) _comb[i] = new float[(int)((combLengths[i] + seedOffset) * scale)];
            _allpass = new float[2][];
            _allpassIndex = new int[2];
            for (int i = 0; i < 2; i++) _allpass[i] = new float[(int)((allpassLengths[i] + seedOffset / 2) * scale)];
        }

        public float Process(float input)
        {
            float outSum = 0f;
            for (int i = 0; i < 4; i++)
            {
                float[] buf = _comb[i];
                int idx = _combIndex[i];
                float y = buf[idx];
                _combFilter[i] = y * (1f - Damp) + _combFilter[i] * Damp;
                buf[idx] = input * 0.25f + _combFilter[i] * Feedback;
                _combIndex[i] = (idx + 1) % buf.Length;
                outSum += y;
            }
            for (int i = 0; i < 2; i++)
            {
                float[] buf = _allpass[i];
                int idx = _allpassIndex[i];
                float b = buf[idx];
                buf[idx] = outSum + b * 0.5f;
                outSum = b - outSum;
                _allpassIndex[i] = (idx + 1) % buf.Length;
            }
            return input * (1f - Wet) + outSum * Wet;
        }
    }
}
