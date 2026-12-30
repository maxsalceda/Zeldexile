using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Everything the Ipupiara sounds like, synthesized once: two throats a little out of tune (one of the deep, one that
    /// screeches over it) with water in them, teeth that shut, sand that bursts, runs and falls, and the tremor of nine metres
    /// swimming under the ground.
    /// </summary>
    internal sealed class IpupiaraVoice : IDisposable
    {
        internal enum Line { Roar, Growl, Hiss, Hurt, Death, Snap, Swing, Step, Slam, Burst, Dig, Splash, Rumble }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[13];
        private readonly AudioSource _throat, _under;
        private readonly AudioSource[] _body = new AudioSource[5];
        private int _next;
        private Line _pending;
        private float _at = -1f;

        internal IpupiaraVoice(GameObject owner)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _throat = Source(owner, 0.95f, 130f);
            _under = Source(owner, 0f, 60f);
            _under.loop = true;
            for (var i = 0; i < _body.Length; i++)
            {
                var spot = new GameObject("Som " + (i + 1));
                spot.transform.SetParent(owner.transform, false);
                _body[i] = Source(spot, 0.8f, 90f);
            }
        }

        private static AudioSource Source(GameObject owner, float volume, float reach)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 7f;
            source.maxDistance = reach;
            source.dopplerLevel = 0f;
            source.volume = volume;
            return source;
        }

        internal void Say(Line line, float delay)
        {
            _pending = line;
            _at = Time.time + delay;
            if (delay <= 0f) Tick();
        }

        internal void Tick()
        {
            if (_throat == null || _at < 0f || Time.time < _at) return;
            _at = -1f;
            _throat.pitch = UnityEngine.Random.Range(0.94f, 1.05f);
            _throat.clip = Sample(_pending);
            _throat.Play();
        }

        internal void Noise(Line line, Vector3 at, float volume)
        {
            var source = _body[_next = (_next + 1) % _body.Length];
            if (source == null) return;
            source.transform.position = at;
            source.volume = volume;
            source.pitch = UnityEngine.Random.Range(0.91f, 1.08f);
            source.clip = Sample(line);
            source.Play();
        }

        /// <summary>It moves under the ground: the nearer to coming out, the higher and louder.</summary>
        internal void Rumble(float strength)
        {
            if (_under == null) return;
            _under.volume = Mathf.MoveTowards(_under.volume, Mathf.Clamp01(strength) * 0.85f, Time.deltaTime * 2.2f);
            _under.pitch = Mathf.MoveTowards(_under.pitch, 0.8f + 0.55f * Mathf.Clamp01(strength), Time.deltaTime * 0.9f);
            if (_under.volume <= 0.001f)
            {
                if (_under.isPlaying) _under.Stop();
                return;
            }

            if (_under.isPlaying) return;
            _under.clip = Sample(Line.Rumble);
            _under.Play();
        }

        public void Dispose()
        {
            if (_throat != null) _throat.Stop();
            if (_under != null) _under.Stop();
        }

        private static AudioClip Sample(Line line) => Samples[(int)line] != null ? Samples[(int)line] : Samples[(int)line] = Synthesize(line);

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

        private static float Swell(float t, float rise, float fall) => Mathf.SmoothStep(0f, 1f, t / rise) * Mathf.SmoothStep(0f, 1f, (1f - t) / fall);

        private static AudioClip Synthesize(Line line)
        {
            var seconds = line switch
            {
                Line.Roar => 2.3f, Line.Growl => 0.95f, Line.Hiss => 0.8f, Line.Hurt => 0.6f, Line.Death => 3.4f, Line.Snap => 0.32f, Line.Swing => 0.6f,
                Line.Step => 0.4f, Line.Slam => 1.4f, Line.Burst => 2.2f, Line.Dig => 1.3f, Line.Splash => 0.9f, _ => 2f
            };
            var data = new float[(int)(Rate * seconds)];
            Formant low = default, mid = default, high = default, air = default, grit = default;
            float phase = 0f, second = 0f, peak = 0.0001f, thud = 0f, crumbs = 0f, bubble = 0f, slow = 0f;
            uint noise = 4241u + (uint)line * 1213u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                var s = i / (float)Rate;
                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                slow += (hiss - slow) * 0.004f;
                float y;
                if (line >= Line.Snap)
                {
                    switch (line)
                    {
                        case Line.Snap:
                            // Two rows of teeth, one a hundredth of a second after the other, and the jaw behind them.
                            var late = Mathf.Max(0f, s - 0.012f);
                            y = high.Run(hiss, 1900f, 500f) * (Mathf.Exp(-s * 90f) + (s > 0.012f ? 0.8f * Mathf.Exp(-late * 70f) : 0f)) * 3f
                                + Mathf.Sin(2f * Mathf.PI * 96f * s) * Mathf.Exp(-s * 26f) * 1.1f + mid.Run(hiss, 640f, 300f) * Mathf.Exp(-s * 34f) * 1.6f;
                            break;
                        case Line.Swing:
                            var rush = Mathf.Sin(Mathf.PI * t);
                            y = air.Run(hiss, Mathf.Lerp(130f, 620f, rush), 230f) * rush * rush + low.Run(hiss, 85f, 60f) * rush * 1.4f;
                            break;
                        case Line.Step:
                            thud += Mathf.Lerp(80f, 34f, Mathf.Sqrt(t)) / Rate;
                            y = Mathf.Sin(thud * 2f * Mathf.PI) * Mathf.Exp(-s * 13f) * 1.1f + low.Run(hiss, 260f, 220f) * Mathf.Exp(-s * 18f) * 2.4f + grit.Run(hiss, 2600f, 1500f) * Mathf.Exp(-s * 15f) * 0.5f;
                            break;
                        case Line.Slam:
                            thud += Mathf.Lerp(92f, 27f, Mathf.Sqrt(t)) / Rate;
                            y = Mathf.Sin(thud * 2f * Mathf.PI) * Mathf.Exp(-s * 4.4f) * 1.4f + low.Run(hiss, 190f, 150f) * Mathf.Exp(-s * 6.5f) * 3f + grit.Run(hiss, 2300f, 1700f) * Mathf.Exp(-s * 3.6f) * Mathf.Min(1f, s * 14f) * 0.55f;
                            break;
                        case Line.Burst:
                            // The ground gives way, then what went up comes down like heavy rain.
                            thud += Mathf.Lerp(120f, 24f, Mathf.Pow(t, 0.35f)) / Rate;
                            if (hiss > 0.9965f) crumbs = 1f;
                            crumbs *= 0.982f;
                            y = Mathf.Sin(thud * 2f * Mathf.PI) * Mathf.Exp(-s * 3.1f) * 1.7f + low.Run(hiss, 150f, 130f) * Mathf.Exp(-s * 4.2f) * 4f
                                + mid.Run(hiss, 700f, 600f) * Mathf.Exp(-s * 5f) * 1.6f + grit.Run(hiss, 3100f, 2600f) * Mathf.SmoothStep(0f, 1f, s / 0.5f) * (1f - t) * (1f - t) * 0.9f
                                + high.Run(hiss * crumbs, 1250f, 500f) * (1f - t) * 1.8f;
                            break;
                        case Line.Dig:
                            var claw = 0.5f + 0.5f * Mathf.Sin(s * 2f * Mathf.PI * 7.5f);
                            y = (grit.Run(hiss, 1900f, 1500f) * 0.8f + mid.Run(hiss, 520f, 420f) * 1.3f) * (0.35f + 0.65f * claw * claw) * Swell(t, 0.12f, 0.45f) + low.Run(hiss, 110f, 90f) * 1.6f * Swell(t, 0.2f, 0.5f);
                            break;
                        case Line.Splash:
                            bubble = Mathf.Max(bubble * 0.9975f, hiss > 0.9988f ? 1f : 0f);
                            y = air.Run(hiss, Mathf.Lerp(900f, 420f, t), 700f) * Mathf.Exp(-s * 5.5f) * Mathf.Min(1f, s * 60f) * 1.8f + low.Run(hiss, 180f, 140f) * Mathf.Exp(-s * 11f) * 2.2f
                                + Mathf.Sin(2f * Mathf.PI * (420f + 900f * bubble) * s) * bubble * 0.16f * (1f - t);
                            break;
                        default:
                            // The seam of the loop falls where the swell is lowest.
                            var beat = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t * 5f);
                            y = (low.Run(hiss, 58f, 34f) * 2.6f + mid.Run(hiss, 140f, 90f) * 0.9f) * (0.55f + 0.45f * beat) + grit.Run(hiss, 1300f, 1100f) * 0.10f * beat;
                            y *= Mathf.Min(1f, Mathf.Min(t, 1f - t) * 60f);
                            break;
                    }
                }
                else
                {
                    float hertz, open, loud, breath = 0.5f, screech = 0.35f, water = 0.4f;
                    switch (line)
                    {
                        case Line.Roar:
                            hertz = Mathf.Lerp(44f, 76f, Mathf.SmoothStep(0f, 1f, t * 3.2f)) * (1f - 0.42f * Mathf.SmoothStep(0.55f, 1f, t)) * (1f + 0.05f * Mathf.Sin(s * 41f));
                            open = Mathf.SmoothStep(0f, 1f, t * 4.5f) * (1f - 0.5f * Mathf.SmoothStep(0.7f, 1f, t));
                            loud = Swell(t, 0.14f, 0.34f);
                            breath = 0.75f;
                            screech = Mathf.SmoothStep(0.05f, 0.3f, t) * (1f - Mathf.SmoothStep(0.5f, 0.9f, t));
                            break;
                        case Line.Growl:
                            hertz = Mathf.Lerp(40f, 58f, t);
                            open = 0.2f + 0.4f * t;
                            loud = Swell(t, 0.3f, 0.35f);
                            water = 0.75f;
                            screech = 0.08f;
                            break;
                        case Line.Hiss:
                            hertz = 52f;
                            open = 0.7f;
                            loud = Swell(t, 0.25f, 0.5f) * 0.8f;
                            breath = 2.2f;
                            screech = 0.15f;
                            break;
                        case Line.Hurt:
                            hertz = Mathf.Lerp(130f, 62f, Mathf.Sqrt(t));
                            open = 0.9f - 0.5f * t;
                            loud = Mathf.Min(t * 24f, 1f) * (1f - t);
                            screech = 0.9f * (1f - t);
                            break;
                        default:
                            hertz = Mathf.Lerp(98f, 25f, Mathf.Pow(t, 0.6f)) * (1f + 0.06f * Mathf.Sin(s * 27f));
                            open = 0.95f * (1f - t);
                            loud = Mathf.Min(t * 20f, 1f) * Mathf.Pow(1f - t, 0.75f);
                            breath = 0.7f;
                            screech = 0.7f * Mathf.Pow(1f - t, 2f);
                            water = 0.3f + 0.6f * t;
                            break;
                    }

                    phase += hertz * (1f + 0.07f * hiss) / Rate;
                    second += hertz * 1.507f * (1f + 0.05f * Mathf.Sin(s * 63f)) / Rate;
                    float saw = 1f - 2f * Mathf.Repeat(phase, 1f), other = 1f - 2f * Mathf.Repeat(second, 1f);
                    saw *= 0.6f + 0.4f * Mathf.Sign(Mathf.Repeat(phase * 0.5f, 1f) - 0.5f);
                    // Water in the throat: the voice is cut some twenty times a second, never evenly.
                    var gargle = 1f - water * (0.5f + 0.5f * Mathf.Sin(s * 2f * Mathf.PI * 21f + slow * 160f));
                    var throat = (saw * 0.8f + other * 0.42f + Mathf.Sin(phase * Mathf.PI) * 0.5f) * gargle + hiss * breath;
                    y = low.Run(throat, Mathf.Lerp(150f, 360f, open), 90f) * 1.35f + mid.Run(throat, Mathf.Lerp(480f, 980f, open), 170f) * 0.7f + high.Run(throat, Mathf.Lerp(1500f, 2350f, open), 260f) * (0.12f + 0.75f * screech);
                    y *= Mathf.Max(0f, loud);
                }

                data[i] = y;
                peak = Mathf.Max(peak, Mathf.Abs(y));
            }

            var drive = line == Line.Rumble || line == Line.Swing || line == Line.Splash ? 1.1f : 2.0f;
            for (var i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] / peak * drive) * 0.9f;
            var clip = AudioClip.Create("Ipupiara " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
