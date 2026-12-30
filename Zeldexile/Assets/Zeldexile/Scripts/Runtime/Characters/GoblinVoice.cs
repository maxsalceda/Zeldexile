using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The goblin's grunts, synthesized once and shared: a rough throat (a sawtooth with breath) pushed through two
    /// moving formants, so each line has its own vowel. Each goblin speaks at its own pitch.
    /// </summary>
    internal sealed class GoblinVoice : IDisposable
    {
        internal enum Line { Notice, Attack, Hurt, Death }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[4];
        private readonly AudioSource _source;
        private readonly float _pitch;
        private Line _pending;
        private float _at = -1f;

        internal GoblinVoice(GameObject owner, float pitch)
        {
            _pitch = pitch;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 2.5f;
            _source.maxDistance = 32f;
            _source.dopplerLevel = 0f;
            _source.volume = 0.42f;
        }

        internal void Say(Line line, float delay)
        {
            _pending = line;
            _at = Time.time + delay;
            if (delay <= 0f) Tick();
        }

        internal void Tick()
        {
            if (_source == null || _at < 0f || Time.time < _at) return;
            _at = -1f;
            var i = (int)_pending;
            if (Samples[i] == null) Samples[i] = Synthesize(_pending);
            _source.pitch = _pitch * UnityEngine.Random.Range(0.95f, 1.06f);
            _source.clip = Samples[i];
            _source.Play();
        }

        public void Dispose()
        {
            if (_source != null) _source.Stop();
        }

        // Two-pole resonator: one formant of the throat.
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

        private static AudioClip Synthesize(Line line)
        {
            var seconds = line switch { Line.Notice => 0.62f, Line.Attack => 0.42f, Line.Hurt => 0.24f, _ => 0.85f };
            var data = new float[(int)(Rate * seconds)];
            Formant low = default, high = default;
            float phase = 0f, peak = 0.0001f;
            uint noise = 9127u + (uint)line * 77u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                float hertz, open, loud;
                switch (line)
                {
                    case Line.Notice: // "gre-hé!": two syllables, rising
                        var second = t > 0.40f;
                        var s = second ? (t - 0.40f) / 0.60f : t / 0.34f;
                        hertz = second ? Mathf.Lerp(205f, 290f, Mathf.Sin(s * Mathf.PI)) : Mathf.Lerp(135f, 175f, s);
                        open = second ? Mathf.Lerp(0.5f, 1f, s) : 0.25f;
                        // The sine of pi falls a hair below zero, and a power of that is not a number: one such sample silences the whole game.
                        loud = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(s) * Mathf.PI)), 0.6f);
                        break;
                    case Line.Attack: // a snarl that opens on the blow
                        hertz = Mathf.Lerp(120f, 230f, t * t) * (1f - 0.3f * Mathf.Clamp01((t - 0.75f) * 4f));
                        open = t;
                        loud = Mathf.Min(t * 2.2f, (1f - t) * 5f);
                        break;
                    case Line.Hurt: // a short yelp, falling
                        hertz = Mathf.Lerp(360f, 190f, Mathf.Sqrt(t));
                        open = 0.9f - 0.5f * t;
                        loud = Mathf.Min(t * 22f, 1f) * (1f - t);
                        break;
                    default: // a long deflating groan
                        hertz = Mathf.Lerp(300f, 78f, Mathf.Pow(t, 0.55f)) * (1f + 0.035f * Mathf.Sin(t * 58f));
                        open = 0.85f * (1f - t);
                        loud = Mathf.Min(t * 16f, 1f) * Mathf.Pow(1f - t, 0.8f);
                        break;
                }

                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                // Every other pulse is weaker: the rattle of a small, rough throat.
                phase += hertz * (1f + 0.02f * hiss) / Rate;
                var saw = 1f - 2f * Mathf.Repeat(phase, 1f);
                saw *= 0.72f + 0.28f * Mathf.Sign(Mathf.Repeat(phase * 0.5f, 1f) - 0.5f);
                var throat = saw * 0.85f + hiss * 0.22f;
                var y = low.Run(throat, Mathf.Lerp(430f, 920f, open), 130f) * 1.1f
                    + high.Run(throat, Mathf.Lerp(1250f, 2050f, open), 210f) * 0.8f;
                data[i] = y * Mathf.Max(0f, loud);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            for (var i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] / peak * 1.6f) * 0.8f;
            var clip = AudioClip.Create("Goblin " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
