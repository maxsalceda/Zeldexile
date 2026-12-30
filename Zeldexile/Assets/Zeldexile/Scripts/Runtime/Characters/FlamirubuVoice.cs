using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The Flamirubu's voice, synthesized once and shared: the goose-like honk of a flamingo with the hiss of a vulture
    /// under it, and the clack of the hooked beak at the end of a peck.
    /// </summary>
    internal sealed class FlamirubuVoice : IDisposable
    {
        internal enum Line { Cry, Peck, Hurt, Death }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[4];
        private readonly AudioSource _source;
        private readonly float _pitch;
        private Line _pending;
        private float _at = -1f;

        internal FlamirubuVoice(GameObject owner, float pitch)
        {
            _pitch = pitch;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 4f;
            _source.maxDistance = 48f;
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
            var seconds = line switch { Line.Cry => 0.95f, Line.Peck => 0.28f, Line.Hurt => 0.26f, _ => 1.0f };
            var data = new float[(int)(Rate * seconds)];
            Formant low = default, high = default;
            float phase = 0f, peak = 0.0001f;
            uint noise = 7919u + (uint)line * 173u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                float hertz, open, loud, breath;
                switch (line)
                {
                    case Line.Cry: // "crrÓNC-crrÓÓNC": two honks of a flamingo, the second longer, over a vulture's hiss
                    {
                        var second = t > 0.36f;
                        var k = second ? (t - 0.36f) / 0.64f : t / 0.36f;
                        hertz = Mathf.Lerp(250f, second ? 430f : 390f, Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.7f))) * (1f + 0.05f * Mathf.Sin(t * 210f));
                        open = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f));
                        loud = Mathf.Min(k * 9f, 1f) * Mathf.SmoothStep(0f, 1f, (1f - k) * 4f) * (second ? 1f : 0.8f);
                        breath = 0.35f + 0.3f * k;
                        break;
                    }
                    case Line.Peck: // a hiss that ends in the clack of the beak
                        hertz = Mathf.Lerp(300f, 460f, t);
                        open = 0.4f + 0.6f * t;
                        loud = t < 0.72f ? 0.35f * t : Mathf.Exp(-(t - 0.72f) * 26f);
                        breath = t < 0.72f ? 1.1f : 0.5f;
                        break;
                    case Line.Hurt: // a cut squawk, falling
                        hertz = Mathf.Lerp(560f, 300f, Mathf.Sqrt(t));
                        open = 1f - 0.6f * t;
                        loud = Mathf.Min(t * 24f, 1f) * (1f - t);
                        breath = 0.4f;
                        break;
                    default: // the honk runs out of air
                        hertz = Mathf.Lerp(470f, 130f, Mathf.Pow(t, 0.6f)) * (1f + 0.07f * Mathf.Sin(t * 95f));
                        open = 0.9f * (1f - t);
                        loud = Mathf.Min(t * 16f, 1f) * Mathf.Pow(1f - t, 0.9f);
                        breath = 0.5f;
                        break;
                }

                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                phase += hertz * (1f + 0.04f * hiss) / Rate;
                var saw = 1f - 2f * Mathf.Repeat(phase, 1f);
                // Every other pulse is weaker: the honk is hoarse.
                saw *= 0.74f + 0.26f * Mathf.Sign(Mathf.Repeat(phase * 0.5f, 1f) - 0.5f);
                var throat = saw * 0.8f + Mathf.Sin(phase * Mathf.PI) * 0.35f + hiss * breath;
                var y = low.Run(throat, Mathf.Lerp(520f, 980f, open), 150f) * 1.2f
                    + high.Run(throat, Mathf.Lerp(1500f, 2300f, open), 260f) * 0.7f;
                data[i] = y * Mathf.Max(0f, loud);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            for (var i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] / peak * 1.8f) * 0.85f;
            var clip = AudioClip.Create("Flamirubu " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
