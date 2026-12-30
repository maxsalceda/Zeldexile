using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The Bugio Ruivo's voice, synthesized once and shared: a big, slack throat (a low sawtooth, a rattle under it and a
    /// lot of breath) through two low formants. The howl is the howler monkey's roar: it swells, holds and carries far.
    /// </summary>
    internal sealed class BugioVoice : IDisposable
    {
        internal enum Line { Howl, Attack, Hurt, Death, Swing, Knock, Clack }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[7];
        private readonly AudioSource _source;
        private readonly float _pitch;
        private Line _pending;
        private float _at = -1f;

        internal BugioVoice(GameObject owner, float pitch)
        {
            _pitch = pitch;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 4f;
            _source.maxDistance = 70f;
            _source.dopplerLevel = 0f;
            _source.volume = 0.5f;
        }

        internal void Say(Line line, float delay)
        {
            _pending = line;
            _at = Time.time + delay;
            if (delay <= 0f) Tick();
        }

        /// <summary>The staff: heard over the voice, never instead of it.</summary>
        internal void Noise(Line line, float volume)
        {
            if (_source == null) return;
            var i = (int)line;
            if (Samples[i] == null) Samples[i] = Wood(line);
            _source.PlayOneShot(Samples[i], volume);
        }

        /// <summary>A pole through the air, its end on the earth, and wood against wood.</summary>
        private static AudioClip Wood(Line line)
        {
            var seconds = line switch { Line.Swing => 0.30f, Line.Knock => 0.40f, _ => 0.16f };
            var data = new float[(int)(Rate * seconds)];
            Formant body = default, ring = default;
            float peak = 0.0001f, phase = 0f;
            uint noise = 9173u + (uint)line * 311u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                var s = i / (float)Rate;
                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                float y;
                if (line == Line.Swing)
                {
                    // Air that rises to the contact and drops: the narrow pitch is the thinness of the pole.
                    var swell = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)), 2f);
                    y = body.Run(hiss, Mathf.Lerp(420f, 1050f, swell), 260f) * swell;
                }
                else
                {
                    var knock = line == Line.Knock;
                    phase += (knock ? Mathf.Lerp(120f, 58f, Mathf.Clamp01(s * 9f)) : 0f) / Rate;
                    var crack = hiss * Mathf.Exp(-s * (knock ? 150f : 210f));
                    y = body.Run(crack, knock ? 430f : 880f, knock ? 60f : 55f) * 2.6f + ring.Run(crack, knock ? 960f : 1720f, 75f) * 1.3f;
                    if (knock) y += Mathf.Sin(phase * 2f * Mathf.PI) * Mathf.Exp(-s * 15f) * 0.32f + hiss * Mathf.Exp(-s * 20f) * 0.05f;
                }

                y *= Mathf.Min(1f, (1f - t) * 12f);
                data[i] = y;
                peak = Mathf.Max(peak, Mathf.Abs(y));
            }

            for (var i = 0; i < data.Length; i++) data[i] = data[i] / peak * 0.8f;
            var clip = AudioClip.Create("Vara " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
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
            var seconds = line switch { Line.Howl => 1.5f, Line.Attack => 0.5f, Line.Hurt => 0.3f, _ => 1.0f };
            var data = new float[(int)(Rate * seconds)];
            Formant low = default, high = default;
            float phase = 0f, peak = 0.0001f;
            uint noise = 4421u + (uint)line * 131u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                float hertz, open, loud, breath;
                switch (line)
                {
                    case Line.Howl: // "hrrooOOOoorr": swells in the first third, holds with a slow beat, sinks
                        hertz = Mathf.Lerp(62f, 96f, Mathf.SmoothStep(0f, 1f, t * 3f)) * (1f - 0.16f * Mathf.SmoothStep(0.7f, 1f, t)) * (1f + 0.03f * Mathf.Sin(t * 64f));
                        open = Mathf.SmoothStep(0f, 1f, t * 3.2f) * (1f - 0.5f * Mathf.SmoothStep(0.75f, 1f, t));
                        loud = Mathf.SmoothStep(0f, 1f, t * 4f) * Mathf.SmoothStep(0f, 1f, (1f - t) * 4.5f) * (0.82f + 0.18f * Mathf.Sin(t * 47f));
                        breath = 0.55f;
                        break;
                    case Line.Attack: // a bark that opens on the blow
                        hertz = Mathf.Lerp(80f, 150f, t * t) * (1f - 0.25f * Mathf.Clamp01((t - 0.75f) * 4f));
                        open = t;
                        loud = Mathf.Min(t * 2.4f, (1f - t) * 5f);
                        breath = 0.4f;
                        break;
                    case Line.Hurt: // a cough, falling
                        hertz = Mathf.Lerp(210f, 110f, Mathf.Sqrt(t));
                        open = 0.9f - 0.5f * t;
                        loud = Mathf.Min(t * 22f, 1f) * (1f - t);
                        breath = 0.45f;
                        break;
                    default: // the roar runs out of air
                        hertz = Mathf.Lerp(150f, 48f, Mathf.Pow(t, 0.5f)) * (1f + 0.04f * Mathf.Sin(t * 50f));
                        open = 0.9f * (1f - t);
                        loud = Mathf.Min(t * 16f, 1f) * Mathf.Pow(1f - t, 0.8f);
                        breath = 0.6f;
                        break;
                }

                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                phase += hertz * (1f + 0.04f * hiss) / Rate;
                var saw = 1f - 2f * Mathf.Repeat(phase, 1f);
                // Every other pulse is weaker and a sub-octave runs under it: the hollow rattle of the howler's throat.
                saw *= 0.62f + 0.38f * Mathf.Sign(Mathf.Repeat(phase * 0.5f, 1f) - 0.5f);
                var throat = saw * 0.8f + Mathf.Sin(phase * Mathf.PI) * 0.35f + hiss * breath;
                var y = low.Run(throat, Mathf.Lerp(260f, 520f, open), 110f) * 1.2f
                    + high.Run(throat, Mathf.Lerp(760f, 1150f, open), 190f) * 0.7f;
                data[i] = y * Mathf.Max(0f, loud);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            for (var i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] / peak * 1.8f) * 0.85f;
            var clip = AudioClip.Create("Bugio " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
