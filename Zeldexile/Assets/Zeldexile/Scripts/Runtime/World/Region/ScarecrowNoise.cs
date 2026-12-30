using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>What a stuffed thing on a post sounds like: a dull thump in the straw, the post that creaks, cloth that
    /// tears and tin cans against each other. Made once, from noise and a few tones.</summary>
    internal static class ScarecrowNoise
    {
        internal enum Kind { Thump, Creak, Rip, Cans }

        private static AudioClip[][] _clips;
        private static AudioSource[] _voices;
        private static int _next;

        internal static void Play(Kind kind, Vector3 at, float strength)
        {
            if (_clips == null || _clips[0][0] == null)
            {
                _clips = new AudioClip[4][];
                for (var k = 0; k < 4; k++)
                {
                    _clips[k] = new AudioClip[3];
                    for (var i = 0; i < 3; i++) _clips[k][i] = Sampled((Kind)k, i);
                }
            }
            if (_voices == null || _voices[0] == null)
            {
                _voices = new AudioSource[5];
                for (var i = 0; i < _voices.Length; i++)
                {
                    var go = new GameObject("Voz de espantalho " + i);
                    if (LooseProps.Current != null) go.transform.SetParent(LooseProps.Current.transform, false);
                    var made = _voices[i] = go.AddComponent<AudioSource>();
                    made.playOnAwake = false;
                    made.spatialBlend = 1f;
                    made.minDistance = 2.5f;
                    made.maxDistance = 34f;
                    made.rolloffMode = AudioRolloffMode.Linear;
                }
            }
            var voice = _voices[_next = (_next + 1) % _voices.Length];
            voice.transform.position = at;
            voice.pitch = Random.Range(0.92f, 1.09f);
            voice.PlayOneShot(_clips[(int)kind][Random.Range(0, 3)], Mathf.Clamp01(strength) * (kind == Kind.Cans ? 0.30f : kind == Kind.Creak ? 0.34f : 0.75f));
        }

        private static AudioClip Sampled(Kind kind, int take)
        {
            const int rate = 32000;
            var dice = new System.Random(4021 + (int)kind * 53 + take * 11);
            float Pick(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            var data = new float[(int)(rate * (kind == Kind.Thump ? 0.42f : kind == Kind.Creak ? 0.85f : kind == Kind.Rip ? 0.75f : 0.95f))];
            float low = 0f, mid = 0f, last = 0f;
            var tune = Pick(0.9f, 1.12f);
            switch (kind)
            {
                case Kind.Thump:
                    for (var i = 0; i < data.Length; i++)
                    {
                        var t = i / (float)rate;
                        var noise = Pick(-1f, 1f);
                        low += (noise - low) * 0.055f;
                        mid += (noise - mid) * 0.50f;
                        // The body of the blow, and the straw that rustles after it.
                        data[i] = low * 5.5f * Mathf.Exp(-t * 26f) + Mathf.Sin(6.2832f * 74f * tune * t * (1f - t * 0.5f)) * Mathf.Exp(-t * 30f) * 0.8f
                            + (noise - mid) * 0.34f * Mathf.Exp(-t * 11f) * (0.55f + 0.45f * Mathf.Sin(t * 190f + take));
                    }
                    break;
                case Kind.Creak:
                {
                    // Wood that sticks and slips: a train of small knocks whose pace rises and falls with the sway.
                    var phase = 0f;
                    for (var i = 0; i < data.Length; i++)
                    {
                        var t = i / (float)rate;
                        var sway = Mathf.Abs(Mathf.Sin(t * 5.6f * tune));
                        phase += (46f + 120f * sway) * tune / rate;
                        var tick = Mathf.Exp(-(phase - Mathf.Floor(phase)) * 9f);
                        low += (tick * Pick(0.7f, 1f) - low) * 0.32f;
                        var body = low - last * 0.92f;
                        last = low;
                        data[i] = (body * 1.6f + Mathf.Sin(6.2832f * 310f * tune * t) * tick * 0.25f) * sway * Mathf.Exp(-t * 3.4f);
                    }
                    break;
                }
                case Kind.Rip:
                    for (var i = 0; i < data.Length; i++)
                    {
                        var t = i / (float)rate;
                        var noise = Pick(-1f, 1f);
                        mid += (noise - mid) * 0.62f;
                        low += (noise - low) * 0.12f;
                        var thread = 0.45f + 0.55f * Mathf.Pow(Mathf.Abs(Mathf.Sin(6.2832f * (58f + 90f * t) * t * tune)), 3f);
                        data[i] = (noise - mid) * thread * (t < 0.27f ? Mathf.SmoothStep(0.25f, 1f, t / 0.2f) : Mathf.Exp(-(t - 0.27f) * 12f)) + low * 1.4f * Mathf.Exp(-t * 7f);
                    }
                    break;
                default:
                    for (var k = 0; k < 9; k++)
                    {
                        var start = (int)(rate * (k == 0 ? 0f : Pick(0.02f, 0.62f)));
                        float pitch = Pick(0.85f, 1.35f) * tune, size = Pick(0.3f, 1f) * (1f - 0.5f * start / data.Length);
                        for (var i = start; i < data.Length; i++)
                        {
                            var t = (i - start) / (float)rate;
                            if (t > 0.28f) break;
                            data[i] += size * (Mathf.Sin(6.2832f * 1270f * pitch * t) * Mathf.Exp(-t * 26f) + 0.7f * Mathf.Sin(6.2832f * 2310f * pitch * t) * Mathf.Exp(-t * 34f)
                                + 0.5f * Mathf.Sin(6.2832f * 3890f * pitch * t) * Mathf.Exp(-t * 48f)) * Mathf.Clamp01(t * 2500f);
                        }
                    }
                    break;
            }
            var peak = 0.001f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (var i = 0; i < data.Length; i++) data[i] *= 0.85f / peak * Mathf.Clamp01((data.Length - i) / (rate * 0.03f)) * Mathf.Clamp01(i / 60f);
            var clip = AudioClip.Create("Espantalho " + kind + " " + take, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
