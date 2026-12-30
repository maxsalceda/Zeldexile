using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>Everything Sereno sounds like, synthesized once and shared: the deep, short bark of a big dog, the whine of whoever wants
    /// something, breath for panting, sniffing and yawning, and the ears that slap when he shakes. All of it low: he is company, not an alarm.</summary>
    internal sealed class DogVoice
    {
        internal enum Line { Bark, Whine, Breath, Sniff, Yawn, Flap }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[6];
        private readonly AudioSource _throat, _air;

        internal DogVoice(GameObject owner)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _throat = Source(owner, 34f);
            _air = Source(owner, 9f);
        }

        private static AudioSource Source(GameObject owner, float reach)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = reach;
            source.dopplerLevel = 0f;
            return source;
        }

        internal void Say(Line line, float volume = 1f)
        {
            var source = line == Line.Bark || line == Line.Whine || line == Line.Yawn ? _throat : _air;
            if (source == null) return;
            source.pitch = UnityEngine.Random.Range(0.95f, 1.06f);
            source.PlayOneShot(Sample(line), volume * line switch { Line.Bark => 0.55f, Line.Whine => 0.16f, Line.Yawn => 0.22f, Line.Flap => 0.30f, Line.Sniff => 0.20f, _ => 0.13f });
        }

        private static AudioClip Sample(Line line) => Samples[(int)line] != null ? Samples[(int)line] : Samples[(int)line] = Synthesize(line);

        // Two-pole resonator: one formant of the throat, or one band of air.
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
            var seconds = line switch { Line.Bark => 0.34f, Line.Whine => 0.75f, Line.Breath => 0.20f, Line.Sniff => 0.42f, Line.Yawn => 1.1f, _ => 1.3f };
            var data = new float[(int)(Rate * seconds)];
            Formant low = default, high = default, air = default;
            float phase = 0f, peak = 0.0001f;
            uint noise = 4177u + (uint)line * 911u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                var s = i / (float)Rate;
                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                float y;
                switch (line)
                {
                    case Line.Bark:
                        // The chest pushes, the mouth opens on it and shuts again: the pitch jumps up and falls.
                        var hertz = Mathf.Lerp(118f, 205f, Mathf.SmoothStep(0f, 1f, t * 7f)) * Mathf.Lerp(1f, 0.58f, Mathf.SmoothStep(0.12f, 1f, t));
                        var open = Mathf.SmoothStep(0f, 1f, t * 6f) * (1f - 0.75f * Mathf.SmoothStep(0.35f, 0.95f, t));
                        var loud = Mathf.SmoothStep(0f, 1f, t * 22f) * Mathf.Pow(1f - t, 1.5f);
                        phase += hertz * (1f + 0.09f * hiss) / Rate;
                        var saw = 1f - 2f * Mathf.Repeat(phase, 1f);
                        saw *= 0.75f + 0.25f * Mathf.Sign(Mathf.Repeat(phase * 0.5f, 1f) - 0.5f);
                        var throat = saw + hiss * 0.55f;
                        y = (low.Run(throat, Mathf.Lerp(330f, 640f, open), 120f) * 1.4f + high.Run(throat, Mathf.Lerp(850f, 1350f, open), 210f) * 0.8f + air.Run(throat, 2500f, 600f) * 0.25f) * loud;
                        break;
                    case Line.Whine:
                        var tone = Mathf.Lerp(560f, 760f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f))) * (1f + 0.012f * Mathf.Sin(s * 46f));
                        phase += tone / Rate;
                        y = (Mathf.Sin(phase * 2f * Mathf.PI) + 0.28f * Mathf.Sin(phase * 4f * Mathf.PI) + 0.06f * hiss) * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 1.3f);
                        break;
                    case Line.Yawn:
                        // Air first, and a squeak at the end of it.
                        phase += Mathf.Lerp(420f, 690f, t * t) / Rate;
                        y = air.Run(hiss, Mathf.Lerp(500f, 1300f, t), 420f) * Mathf.Sin(Mathf.PI * t) * 1.6f + Mathf.Sin(phase * 2f * Mathf.PI) * 0.30f * Mathf.SmoothStep(0.55f, 0.8f, t) * Mathf.SmoothStep(1f, 0.86f, t);
                        break;
                    case Line.Breath:
                        y = air.Run(hiss, Mathf.Lerp(1500f, 900f, t), 700f) * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f));
                        break;
                    case Line.Sniff:
                        // Two short ones and a longer.
                        var gate = Mathf.Max(Pulse(s, 0.03f, 0.05f), Mathf.Max(Pulse(s, 0.13f, 0.05f), Pulse(s, 0.27f, 0.09f)));
                        y = air.Run(hiss, 2100f, 1100f) * gate;
                        break;
                    default:
                        // Two leather ears against the head, ten times a second.
                        var beat = Mathf.Repeat(s * 10f, 1f);
                        y = (low.Run(hiss, 420f, 300f) * 1.5f + high.Run(hiss, 1500f, 900f) * 0.6f) * Mathf.Exp(-beat * 7f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.05f));
                        break;
                }

                data[i] = y;
                peak = Mathf.Max(peak, Mathf.Abs(y));
            }

            var drive = line == Line.Bark ? 1.7f : 1f;
            for (var i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] / peak * drive) * 0.86f;
            var clip = AudioClip.Create("Cachorro " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Pulse(float s, float from, float length) => s < from || s > from + length ? 0f : Mathf.Sin(Mathf.PI * (s - from) / length);
    }
}
