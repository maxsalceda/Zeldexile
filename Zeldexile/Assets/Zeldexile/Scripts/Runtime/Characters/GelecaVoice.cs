using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The sounds of a Geleca do Aguapé, synthesized once and shared. It has no throat: what is heard is the gel
    /// itself, a bubble that closes (a pure tone that slides) and the wet slap of its skin.
    /// </summary>
    internal sealed class GelecaVoice : IDisposable
    {
        internal enum Line { Hop, Attack, Hurt, Death }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[4];
        private readonly AudioSource _source;
        private readonly float _pitch;
        private Line _pending;
        private float _at = -1f;

        internal GelecaVoice(GameObject owner, float pitch)
        {
            _pitch = pitch;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 2f;
            _source.maxDistance = 26f;
            _source.dopplerLevel = 0f;
            _source.volume = 0.42f;
        }

        internal void Say(Line line, float delay)
        {
            _pending = line;
            _at = Time.time + Mathf.Max(0f, delay);
            if (delay <= 0f) Tick();
        }

        internal void Tick()
        {
            if (_source == null || _at < 0f || Time.time < _at) return;
            _at = -1f;
            var i = (int)_pending;
            if (Samples[i] == null) Samples[i] = Synthesize(_pending);
            _source.pitch = _pitch * UnityEngine.Random.Range(0.92f, 1.10f);
            _source.PlayOneShot(Samples[i], _pending == Line.Hop ? 0.45f : 1f);
        }

        public void Dispose()
        {
            if (_source != null) _source.Stop();
        }

        private static AudioClip Synthesize(Line line)
        {
            var seconds = line switch { Line.Hop => 0.16f, Line.Attack => 0.34f, Line.Hurt => 0.22f, _ => 0.6f };
            var data = new float[(int)(Rate * seconds)];
            float phase = 0f, low = 0f, peak = 0.0001f;
            uint noise = 9173u + (uint)line * 977u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                float hertz, tone, wet;
                switch (line)
                {
                    case Line.Hop: // "plop": the body meets the ground
                        hertz = Mathf.Lerp(210f, 95f, Mathf.Sqrt(t));
                        tone = Mathf.Min(t * 30f, 1f) * (1f - t) * (1f - t);
                        wet = 0.25f * (1f - t) * (1f - t);
                        break;
                    case Line.Attack: // "bl-UP": a bubble that closes upward as it leaps
                        hertz = Mathf.Lerp(170f, 560f, t * t) * (1f + 0.05f * Mathf.Sin(t * 70f));
                        tone = Mathf.Min(t * 8f, 1f) * Mathf.Min(1f, (1f - t) * 6f);
                        wet = 0.10f;
                        break;
                    case Line.Hurt: // a squelch
                        hertz = Mathf.Lerp(420f, 150f, t) * (1f + 0.12f * Mathf.Sin(t * 95f));
                        tone = Mathf.Min(t * 25f, 1f) * (1f - t);
                        wet = 0.55f * (1f - t);
                        break;
                    default: // it bursts: a slap of water and the last bubbles
                        hertz = Mathf.Lerp(300f, 70f, Mathf.Sqrt(t)) * (1f + 0.25f * Mathf.Sin(t * 44f));
                        tone = Mathf.Min(t * 20f, 1f) * Mathf.Pow(1f - t, 1.6f) * 0.7f;
                        wet = Mathf.Pow(1f - t, 3f) * 1.1f;
                        break;
                }

                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                // The splash is the hiss with its edge taken off.
                low += (hiss - low) * 0.22f;
                phase += hertz / Rate;
                data[i] = Mathf.Sin(phase * Mathf.PI * 2f) * tone + low * wet;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            for (var i = 0; i < data.Length; i++) data[i] = data[i] / peak * 0.8f;
            var clip = AudioClip.Create("Geleca " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
