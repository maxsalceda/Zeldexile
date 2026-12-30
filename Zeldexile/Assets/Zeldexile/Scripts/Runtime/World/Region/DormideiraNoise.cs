using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Region
{
    /// <summary>What a Dormideira-brava sounds like: leaves that stir, a green stalk drawn tight, the trap that claps shut,
    /// wet chewing, and the long whisper of leaves that close. Made once, from noise and a few tones.</summary>
    internal static class DormideiraNoise
    {
        internal enum Kind { Rustle, Creak, Snap, Chew, Fold, Thwack }

        private const int Rate = 32000;
        private static readonly float[] Seconds = { 0.55f, 0.42f, 0.34f, 0.26f, 1.15f, 0.30f };
        private static readonly float[] Loud = { 0.34f, 0.26f, 0.80f, 0.40f, 0.36f, 0.55f };
        private static AudioClip[][] _clips;
        private static AudioSource[] _voices;
        private static int _next;

        internal static void Play(Kind kind, Vector3 at, float strength)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (_clips == null || _clips[0][0] == null)
            {
                _clips = new AudioClip[Seconds.Length][];
                for (var k = 0; k < _clips.Length; k++) _clips[k] = new[] { Sampled((Kind)k, 0), Sampled((Kind)k, 1) };
            }
            if (_voices == null || _voices[0] == null)
            {
                _voices = new AudioSource[5];
                for (var i = 0; i < _voices.Length; i++)
                {
                    var go = new GameObject("Voz de dormideira " + i);
                    if (LooseProps.Current != null) go.transform.SetParent(LooseProps.Current.transform, false);
                    var made = _voices[i] = go.AddComponent<AudioSource>();
                    made.playOnAwake = false;
                    made.spatialBlend = 1f;
                    made.minDistance = 2f;
                    made.maxDistance = 22f;
                    made.dopplerLevel = 0f;
                    made.rolloffMode = AudioRolloffMode.Linear;
                }
            }
            var voice = _voices[_next = (_next + 1) % _voices.Length];
            voice.transform.position = at;
            voice.pitch = Random.Range(0.92f, 1.09f);
            voice.PlayOneShot(_clips[(int)kind][Random.Range(0, 2)], Mathf.Clamp01(strength) * Loud[(int)kind]);
        }

        private static AudioClip Sampled(Kind kind, int take)
        {
            var dice = new System.Random(6151 + (int)kind * 71 + take * 13);
            float Pick(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            var data = new float[(int)(Rate * Seconds[(int)kind])];
            float low = 0f, mid = 0f, phase = 0f, tune = Pick(0.92f, 1.1f);
            for (var i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, k = i / (float)data.Length, noise = Pick(-1f, 1f);
                switch (kind)
                {
                    case Kind.Rustle:
                        mid += (noise - mid) * 0.45f;
                        data[i] = (noise - mid) * Mathf.Sin(k * Mathf.PI) * (0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 37f * tune + take)), 3f));
                        break;
                    case Kind.Creak:
                    {
                        // A green stalk bent back: small sticky ticks that quicken.
                        phase += (55f + 150f * k) * tune / Rate;
                        var tick = Mathf.Exp(-(phase - Mathf.Floor(phase)) * 10f);
                        low += (tick * Pick(0.7f, 1f) - low) * 0.25f;
                        data[i] = (low - 0.25f) * Mathf.Sin(k * Mathf.PI) + 0.25f * Mathf.Sin(6.2832f * (170f + 130f * k) * tune * t) * tick * k;
                        break;
                    }
                    case Kind.Snap:
                        // Two wet cups that meet, the teeth just after, and the hollow between them.
                        low += (noise - low) * 0.10f;
                        mid += (noise - mid) * 0.55f;
                        data[i] = low * 5f * Mathf.Exp(-t * 48f) + Mathf.Sin(6.2832f * (205f - 260f * t) * tune * t) * Mathf.Exp(-t * 30f) * 0.9f
                            + (noise - mid) * (Mathf.Exp(-t * 160f) + (t > 0.018f ? 0.7f * Mathf.Exp(-(t - 0.018f) * 110f) : 0f));
                        break;
                    case Kind.Chew:
                        low += (noise - low) * 0.16f;
                        data[i] = (low * 3f + 0.5f * Mathf.Sin(6.2832f * (150f + 210f * k) * tune * t)) * Mathf.Pow(Mathf.Sin(k * Mathf.PI), 2f) * (0.6f + 0.4f * Mathf.Sin(t * 260f));
                        break;
                    case Kind.Fold:
                    {
                        // Nine leaves, one after the other.
                        mid += (noise - mid) * 0.38f;
                        var beat = Mathf.Repeat(k * 9f, 1f);
                        data[i] = (noise - mid) * Mathf.Exp(-beat * 4f) * Mathf.Min(1f, beat * 14f) * (1f - 0.75f * k);
                        break;
                    }
                    default:
                        low += (noise - low) * 0.09f;
                        mid += (noise - mid) * 0.6f;
                        data[i] = low * 5f * Mathf.Exp(-t * 34f) + (noise - mid) * 0.5f * Mathf.Exp(-t * 26f) + 0.5f * Mathf.Sin(6.2832f * 118f * tune * t) * Mathf.Exp(-t * 24f);
                        break;
                }
            }
            var peak = 0.001f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (var i = 0; i < data.Length; i++) data[i] *= 0.85f / peak * Mathf.Clamp01((data.Length - i) / (Rate * 0.03f)) * Mathf.Clamp01(i / 50f);
            var clip = AudioClip.Create("Dormideira " + kind + " " + take, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
