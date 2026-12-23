using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The murmur of a villager who starts a line: three to five open syllables, synthesized once and shared. There are
    /// no spoken words in the game; each person murmurs at their own pitch.
    /// </summary>
    internal sealed class VillagerVoice
    {
        private const int Rate = 22050, Kinds = 5;
        private static readonly AudioClip[] Samples = new AudioClip[Kinds];
        private readonly AudioSource _source;
        private readonly float _pitch;
        private int _last = -1;

        internal VillagerVoice(GameObject owner, float pitch)
        {
            _pitch = pitch;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 2.5f;
            _source.maxDistance = 16f;
            _source.dopplerLevel = 0f;
            _source.volume = 0.30f;
        }

        internal void Murmur()
        {
            if (_source == null) return;
            var i = UnityEngine.Random.Range(0, Kinds);
            if (i == _last) i = (i + 1) % Kinds;
            _last = i;
            if (Samples[i] == null) Samples[i] = Synthesize(i);
            _source.pitch = _pitch * UnityEngine.Random.Range(0.97f, 1.04f);
            _source.clip = Samples[i];
            _source.Play();
        }

        private struct Formant
        {
            private float _a, _b;

            internal float Run(float x, float hertz, float width)
            {
                var r = Mathf.Exp(-Mathf.PI * width / Rate);
                var y = (1f - r) * x + 2f * r * Mathf.Cos(2f * Mathf.PI * hertz / Rate) * _a - r * r * _b;
                _b = _a;
                _a = y;
                return y;
            }
        }

        // First and second formants of a, e, i, o, u.
        private static readonly Vector2[] Vowels = { new Vector2(760f, 1300f), new Vector2(480f, 1850f), new Vector2(330f, 2150f), new Vector2(500f, 920f), new Vector2(350f, 780f) };

        private static AudioClip Synthesize(int kind)
        {
            var dice = new System.Random(311 + kind * 97);
            var syllables = 3 + kind % 3;
            var each = 0.155f;
            var data = new float[(int)(Rate * (syllables * each + 0.12f))];
            Formant low = default, mid = default, high = default;
            var melody = new float[syllables + 1];
            var vowels = new int[syllables + 1];
            for (var s = 0; s <= syllables; s++)
            {
                // The tune falls to the end, as in a statement, or rises, as in a question.
                melody[s] = 172f * (1f + 0.17f * ((float)dice.NextDouble() - 0.5f) + (kind == 2 ? 0.05f : -0.045f) * s);
                vowels[s] = dice.Next(Vowels.Length);
            }

            float phase = 0f, peak = 0.0001f, breath = 0f;
            uint noise = 7717u + (uint)kind * 131u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                var place = Mathf.Min(t / each, syllables - 0.001f);
                var s = (int)place;
                var f = place - s;
                var hertz = Mathf.Lerp(melody[s], melody[s + 1], Mathf.SmoothStep(0f, 1f, f)) * (1f + 0.012f * Mathf.Sin(t * 34f));
                var vowel = Vector2.Lerp(Vowels[vowels[s]], Vowels[vowels[s + 1]], Mathf.SmoothStep(0.62f, 1f, f));
                var loud = t < syllables * each ? 0.24f + 0.76f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(f * 0.94f + 0.06f)), 0.75f) : 0f;
                breath = Mathf.Lerp(breath, loud, 0.006f);
                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                phase = Mathf.Repeat(phase + hertz / Rate, 1f);
                // A soft glottal pulse instead of a raw saw.
                var pulse = phase < 0.62f ? Mathf.Sin(phase / 0.62f * Mathf.PI) * (1f - phase) * 2f - 0.55f : -0.55f;
                var throat = pulse + hiss * 0.05f;
                var y = low.Run(throat, vowel.x, 90f) * 1.2f + mid.Run(throat, vowel.y, 130f) * 0.55f + high.Run(throat, 2650f, 220f) * 0.16f;
                data[i] = y * breath;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            for (var i = 0; i < data.Length; i++) data[i] = data[i] / peak * 0.75f;
            var clip = AudioClip.Create("Murmúrio " + kind, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
