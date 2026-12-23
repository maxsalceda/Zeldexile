using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>The sounds of a swarm, synthesized once and shared: thin squeaks, never one that pierces, and leather wings.</summary>
    internal sealed class AndiraVoice
    {
        internal enum Line { Wake, Dive, Fall, Wings }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[4];
        private readonly AudioSource _source;
        private float _quietUntil;

        internal AndiraVoice(GameObject owner)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 2.5f;
            _source.maxDistance = 30f;
            _source.dopplerLevel = 0f;
            _source.volume = 0.34f;
        }

        internal void Say(Line line, float gap = 0.07f)
        {
            if (_source == null || Time.time < _quietUntil) return;
            _quietUntil = Time.time + gap;
            var i = (int)line;
            if (Samples[i] == null) Samples[i] = Synthesize(line);
            _source.pitch = Random.Range(0.92f, 1.10f);
            _source.PlayOneShot(Samples[i], line == Line.Wings ? 0.5f : 1f);
        }

        private static AudioClip Synthesize(Line line)
        {
            var seconds = line == Line.Wake ? 0.75f : line == Line.Dive ? 0.45f : line == Line.Fall ? 0.22f : 0.30f;
            var data = new float[(int)(Rate * seconds)];
            float phase = 0f, low = 0f, peak = 0.0001f;
            var noise = 4421u + (uint)line * 977u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                noise = unchecked(noise * 1664525u + 1013904223u);
                low += ((noise >> 8) / 8388608f - 1f - low) * 0.30f;
                float value;
                if (line == Line.Wings)
                {
                    // Three soft flaps.
                    var flap = Mathf.Repeat(t * 3f, 1f);
                    value = low * Mathf.Exp(-flap * 6f) * Mathf.Min(1f, flap * 25f) * (1f - t * 0.5f);
                }
                else
                {
                    // Short falling chirps, one after another: many small throats.
                    var many = line == Line.Wake ? 9f : line == Line.Dive ? 5f : 1f;
                    var chirp = Mathf.Repeat(t * many, 1f);
                    var which = Mathf.Floor(t * many);
                    var hertz = Mathf.Lerp(3300f + 420f * Mathf.Sin(which * 2.7f), 1750f, Mathf.Sqrt(chirp)) * (line == Line.Dive ? Mathf.Lerp(0.8f, 1.12f, t) : 1f);
                    phase += hertz / Rate;
                    var body = Mathf.Min(1f, chirp * 14f) * Mathf.Pow(1f - chirp, 1.8f);
                    value = (Mathf.Sin(phase * Mathf.PI * 2f) + 0.22f * Mathf.Sin(phase * Mathf.PI * 4f)) * body * Mathf.Min(1f, (1f - t) * 4f) + low * 0.10f * body;
                }

                data[i] = value;
                peak = Mathf.Max(peak, Mathf.Abs(value));
            }

            for (var i = 0; i < data.Length; i++) data[i] = data[i] / peak * 0.7f;
            var clip = AudioClip.Create("Andirá " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
