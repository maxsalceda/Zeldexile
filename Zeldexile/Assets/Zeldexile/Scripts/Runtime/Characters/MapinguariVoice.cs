using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Everything the Mapinguari sounds like, synthesized once: a throat far lower than a man's, stone on earth for the
    /// steps and the blows, air for the blade and a steady hum for the ray.
    /// </summary>
    internal sealed class MapinguariVoice : IDisposable
    {
        internal enum Line { Roar, Laugh, Grunt, Hurt, Death, Slam, Step, Swing, Hum }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[9];
        private readonly AudioSource _throat, _hum;
        private readonly AudioSource[] _body = new AudioSource[3];
        private int _next;
        private Line _pending;
        private float _at = -1f;

        internal MapinguariVoice(GameObject owner)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _throat = Source(owner, 0.75f, 110f);
            _hum = Source(owner, 0f, 80f);
            _hum.loop = true;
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
            _throat.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            _throat.clip = Sample(_pending);
            _throat.Play();
        }

        internal void Noise(Line line, Vector3 at, float volume)
        {
            var source = _body[_next = (_next + 1) % _body.Length];
            if (source == null) return;
            source.transform.position = at;
            source.volume = volume;
            source.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
            source.clip = Sample(line);
            source.Play();
        }

        /// <summary>The ray sings while it burns.</summary>
        internal void Hum(float strength)
        {
            if (_hum == null) return;
            _hum.volume = Mathf.MoveTowards(_hum.volume, strength * 0.5f, Time.deltaTime * 1.6f);
            if (_hum.volume <= 0.001f)
            {
                if (_hum.isPlaying) _hum.Stop();
                return;
            }

            if (_hum.isPlaying) return;
            _hum.clip = Sample(Line.Hum);
            _hum.Play();
        }

        public void Dispose()
        {
            if (_throat != null) _throat.Stop();
            if (_hum != null) _hum.Stop();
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

        private static AudioClip Synthesize(Line line)
        {
            var seconds = line switch
            {
                Line.Roar => 1.7f, Line.Laugh => 1.5f, Line.Grunt => 0.6f, Line.Hurt => 0.45f, Line.Death => 2.4f,
                Line.Slam => 1.3f, Line.Step => 0.45f, Line.Swing => 0.55f, _ => 2f
            };
            var data = new float[(int)(Rate * seconds)];
            Formant low = default, high = default, air = default;
            float phase = 0f, peak = 0.0001f, thud = 0f, crumbs = 0f;
            uint noise = 7717u + (uint)line * 977u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                var s = i / (float)Rate;
                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                float y;
                if (line >= Line.Slam)
                {
                    switch (line)
                    {
                        case Line.Slam:
                        case Line.Step:
                            // A falling thump with loose stones after it.
                            var big = line == Line.Slam;
                            thud += Mathf.Lerp(big ? 88f : 74f, 30f, Mathf.Sqrt(t)) / Rate;
                            if (hiss > (big ? 0.996f : 0.9985f)) crumbs = 1f;
                            crumbs *= 0.985f;
                            y = Mathf.Sin(thud * 2f * Mathf.PI) * Mathf.Exp(-s * (big ? 5f : 11f)) * 1.2f
                                + low.Run(hiss, 210f, 160f) * Mathf.Exp(-s * (big ? 7f : 16f)) * 3f
                                + high.Run(hiss * crumbs, 1450f, 500f) * (1f - t) * (big ? 2.2f : 0.8f);
                            break;
                        case Line.Swing:
                            var rush = Mathf.Sin(Mathf.PI * t);
                            y = air.Run(hiss, Mathf.Lerp(240f, 780f, rush), 260f) * rush * rush;
                            break;
                        default:
                            // Whole numbers of cycles in two seconds: the loop has no seam.
                            y = Mathf.Sin(s * 2f * Mathf.PI * 110f) * 0.5f + Mathf.Sin(s * 2f * Mathf.PI * 165.5f) * 0.32f
                                + Mathf.Sin(s * 2f * Mathf.PI * 331f + Mathf.Sin(s * 2f * Mathf.PI * 3f) * 1.5f) * 0.18f;
                            y *= 0.85f + 0.15f * Mathf.Sin(s * 2f * Mathf.PI * 4f);
                            break;
                    }
                }
                else
                {
                    float hertz, open, loud, breath = 0.45f;
                    switch (line)
                    {
                        case Line.Roar:
                            hertz = Mathf.Lerp(48f, 82f, Mathf.SmoothStep(0f, 1f, t * 3f)) * (1f - 0.25f * Mathf.SmoothStep(0.7f, 1f, t)) * (1f + 0.04f * Mathf.Sin(s * 38f));
                            open = Mathf.SmoothStep(0f, 1f, t * 4f);
                            loud = Mathf.SmoothStep(0f, 1f, t * 6f) * Mathf.SmoothStep(0f, 1f, (1f - t) * 3.5f);
                            breath = 0.7f;
                            break;
                        case Line.Laugh:
                            // "Hah, hah, hah": one beat each 0.30 s, as the chest shakes in the clip.
                            var beat = Mathf.Repeat(s / 0.30f, 1f);
                            hertz = Mathf.Lerp(92f, 62f, beat) * (1f - 0.18f * t);
                            open = 0.85f;
                            loud = Mathf.Min(beat * 12f, 1f) * Mathf.Pow(1f - beat, 1.4f) * (1f - 0.5f * t);
                            breath = 0.6f;
                            break;
                        case Line.Grunt:
                            hertz = Mathf.Lerp(58f, 96f, t * t);
                            open = t;
                            loud = Mathf.Min(t * 2.4f, (1f - t) * 5f);
                            break;
                        case Line.Hurt:
                            hertz = Mathf.Lerp(120f, 60f, Mathf.Sqrt(t));
                            open = 0.9f - 0.5f * t;
                            loud = Mathf.Min(t * 20f, 1f) * (1f - t);
                            break;
                        default:
                            hertz = Mathf.Lerp(94f, 30f, Mathf.Sqrt(t)) * (1f + 0.05f * Mathf.Sin(s * 30f));
                            open = 0.9f * (1f - t);
                            loud = Mathf.Min(t * 16f, 1f) * Mathf.Pow(1f - t, 0.8f);
                            breath = 0.65f;
                            break;
                    }

                    phase += hertz * (1f + 0.05f * hiss) / Rate;
                    var saw = 1f - 2f * Mathf.Repeat(phase, 1f);
                    saw *= 0.6f + 0.4f * Mathf.Sign(Mathf.Repeat(phase * 0.5f, 1f) - 0.5f);
                    var throat = saw * 0.85f + Mathf.Sin(phase * Mathf.PI) * 0.45f + hiss * breath;
                    y = (low.Run(throat, Mathf.Lerp(190f, 420f, open), 100f) * 1.3f + high.Run(throat, Mathf.Lerp(560f, 900f, open), 180f) * 0.6f) * Mathf.Max(0f, loud);
                }

                data[i] = y;
                peak = Mathf.Max(peak, Mathf.Abs(y));
            }

            var drive = line == Line.Hum || line == Line.Swing ? 1f : 1.9f;
            for (var i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] / peak * drive) * 0.88f;
            var clip = AudioClip.Create("Mapinguari " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
