using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Everything the Troll da Lapa sounds like, synthesized once and shared: a wide, slow throat (a low sawtooth with a
    /// rattle under it and plenty of breath) for the growl, the roar, the grunts and the snore; air for the sleeping
    /// breath and the sweep of the club; wood and flesh on packed earth for the blows, the steps and the fall; charred
    /// wood and embers for the fire it stirs. All of it
    /// low and short of loud: it is a big animal in a cave, not a storm. Each troll speaks at its own pitch.
    /// </summary>
    internal sealed class TrollVoice : IDisposable
    {
        internal enum Line { Growl, Roar, Grunt, Hurt, Death, Inhale, Exhale, Thud, Fall, Step, Swing, Poke }

        private const int Rate = 22050;
        private static readonly AudioClip[] Samples = new AudioClip[12];
        private readonly AudioSource _throat, _sleep;
        private readonly AudioSource[] _body = new AudioSource[2];
        private readonly float _pitch;
        private int _next;
        private Line _pending;
        private float _at = -1f;

        internal TrollVoice(GameObject owner, float pitch)
        {
            _pitch = pitch;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _throat = Source(owner, 28f);
            _sleep = Source(owner, 24f);
            for (var i = 0; i < _body.Length; i++)
            {
                var spot = new GameObject("Som " + (i + 1));
                spot.transform.SetParent(owner.transform, false);
                _body[i] = Source(spot, 36f);
            }
        }

        private static AudioSource Source(GameObject owner, float reach)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3.5f;
            source.maxDistance = reach;
            source.dopplerLevel = 0f;
            source.volume = 0.5f;
            return source;
        }

        /// <summary>Something from the throat, now or in a moment. A later line takes the place of one still waiting.</summary>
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
            // Only the roar is meant to carry down the galleries.
            _throat.maxDistance = _pending == Line.Roar ? 46f : 28f;
            _throat.volume = _pending switch { Line.Roar => 0.85f, Line.Death => 0.72f, Line.Growl => 0.38f, _ => 0.58f };
            _throat.pitch = _pitch * UnityEngine.Random.Range(0.96f, 1.05f);
            _throat.clip = Sample(_pending);
            _throat.Play();
        }

        /// <summary>A sound of the body or of the club, where it happens.</summary>
        internal void Noise(Line line, Vector3 at, float volume)
        {
            var source = _body[_next = (_next + 1) % _body.Length];
            if (source == null) return;
            source.transform.position = at;
            source.volume = volume;
            source.pitch = UnityEngine.Random.Range(0.92f, 1.07f);
            source.clip = Sample(line);
            source.Play();
        }

        /// <summary>One breath of its sleep: the snore going in, or the air coming out.</summary>
        internal void Breathe(bool inward)
        {
            if (_sleep == null) return;
            _sleep.volume = inward ? 0.40f : 0.20f;
            _sleep.pitch = _pitch * UnityEngine.Random.Range(0.97f, 1.03f);
            _sleep.clip = Sample(inward ? Line.Inhale : Line.Exhale);
            _sleep.Play();
        }

        /// <summary>It woke: the snore stops in the middle.</summary>
        internal void Hush()
        {
            if (_sleep != null && _sleep.isPlaying) _sleep.Stop();
        }

        /// <summary>Nothing waiting to be said, and nothing being said (the growl must not talk over the rest).</summary>
        internal bool Quiet => _throat == null || _at < 0f && !_throat.isPlaying;

        public void Dispose()
        {
            if (_throat != null) _throat.Stop();
            if (_sleep != null) _sleep.Stop();
            foreach (var source in _body) if (source != null) source.Stop();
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
            var seconds = line switch
            {
                Line.Growl => 1.4f, Line.Roar => 1.45f, Line.Grunt => 0.5f, Line.Hurt => 0.42f, Line.Death => 1.9f, Line.Inhale => 2.2f,
                Line.Exhale => 2.0f, Line.Thud => 0.7f, Line.Fall => 1.0f, Line.Step => 0.38f, Line.Poke => 0.8f, _ => 0.6f
            };
            var data = new float[(int)(Rate * seconds)];
            Formant low = default, high = default, air = default;
            float phase = 0f, peak = 0.0001f, thud = 0f, crumbs = 0f;
            uint noise = 9151u + (uint)line * 613u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)data.Length;
                var s = i / (float)Rate;
                noise = unchecked(noise * 1664525u + 1013904223u);
                var hiss = (noise >> 8) / 8388608f - 1f;
                float y;
                if (line >= Line.Exhale)
                {
                    switch (line)
                    {
                        case Line.Exhale:
                            // Air let out through slack lips: it swells, flutters a little at first and thins away.
                            var blow = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 1.4f);
                            y = air.Run(hiss, Mathf.Lerp(520f, 360f, t), 240f) * blow * (1f + 0.22f * (1f - t) * Mathf.Sin(s * 2f * Mathf.PI * 9f));
                            break;
                        case Line.Swing:
                            // A thick club moving air: lower and slower than a blade.
                            var rush = Mathf.Sin(Mathf.PI * t);
                            y = air.Run(hiss, Mathf.Lerp(200f, 620f, rush), 240f) * rush * rush;
                            break;
                        case Line.Poke:
                            // Charred wood gives way under the club: a dry knock, and the embers crackle after it.
                            thud += Mathf.Lerp(190f, 90f, Mathf.Sqrt(t)) / Rate;
                            if (hiss > 0.996f) crumbs = 1f;
                            crumbs *= 0.93f;
                            y = Mathf.Sin(thud * 2f * Mathf.PI) * Mathf.Exp(-s * 22f) * 0.9f + low.Run(hiss, 420f, 260f) * Mathf.Exp(-s * 26f) * 2f
                                + high.Run(hiss * crumbs, 2600f, 1500f) * (1f - t) * (1f - t) * 1.6f;
                            break;
                        default:
                            // A dull, falling thump and a little loose earth after it: the club, the body or a foot.
                            float start = line == Line.Thud ? 82f : line == Line.Fall ? 64f : 70f;
                            float fade = line == Line.Thud ? 7f : line == Line.Fall ? 5.5f : 13f;
                            float grit = line == Line.Thud ? 0.9f : line == Line.Fall ? 0.6f : 0.15f;
                            thud += Mathf.Lerp(start, 30f, Mathf.Sqrt(t)) / Rate;
                            if (hiss > 0.9975f) crumbs = 1f;
                            crumbs *= 0.985f;
                            y = Mathf.Sin(thud * 2f * Mathf.PI) * Mathf.Exp(-s * fade) * 1.25f
                                + low.Run(hiss, line == Line.Fall ? 150f : 180f, 150f) * Mathf.Exp(-s * fade * 1.6f) * 2.5f
                                + high.Run(hiss * crumbs, 1050f, 460f) * (1f - t) * grit;
                            break;
                    }
                }
                else
                {
                    float hertz, open, loud, breath = 0.45f;
                    switch (line)
                    {
                        case Line.Growl: // a closed-mouth rumble that purrs
                            hertz = 43f + 5f * Mathf.Sin(s * 9f);
                            open = 0.12f + 0.10f * Mathf.Sin(Mathf.PI * t);
                            loud = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.7f) * (0.72f + 0.28f * Mathf.Sin(s * 2f * Mathf.PI * 19f));
                            breath = 0.35f;
                            break;
                        case Line.Roar: // swells as the jaw drops, holds with a slow beat, sinks as it runs out of air
                            hertz = Mathf.Lerp(52f, 86f, Mathf.SmoothStep(0f, 1f, t * 3f)) * (1f - 0.22f * Mathf.SmoothStep(0.68f, 1f, t)) * (1f + 0.035f * Mathf.Sin(s * 36f));
                            open = Mathf.SmoothStep(0f, 1f, t * 4f) * (1f - 0.35f * Mathf.SmoothStep(0.8f, 1f, t));
                            loud = Mathf.SmoothStep(0f, 1f, t * 6f) * Mathf.SmoothStep(0f, 1f, (1f - t) * 3.2f) * (0.86f + 0.14f * Mathf.Sin(s * 41f));
                            breath = 0.65f;
                            break;
                        case Line.Grunt: // the effort of lifting the club
                            hertz = Mathf.Lerp(60f, 92f, t * t);
                            open = 0.25f + 0.6f * t;
                            loud = Mathf.Min(t * 3f, (1f - t) * 5f);
                            break;
                        case Line.Hurt: // a short groan, falling
                            hertz = Mathf.Lerp(124f, 62f, Mathf.Sqrt(t));
                            open = 0.85f - 0.5f * t;
                            loud = Mathf.Min(t * 20f, 1f) * (1f - t);
                            break;
                        case Line.Death: // the last groan empties the chest
                            hertz = Mathf.Lerp(96f, 33f, Mathf.Sqrt(t)) * (1f + 0.05f * Mathf.Sin(s * 27f));
                            open = 0.9f * (1f - t);
                            loud = Mathf.Min(t * 14f, 1f) * Mathf.Pow(1f - t, 0.8f);
                            breath = 0.62f;
                            break;
                        default: // the snore: the palate rattles twenty-four times a second while the air goes in
                            var rattle = 1f - Mathf.Repeat(s * 24f, 1f);
                            hertz = 36f + 6f * Mathf.Sin(Mathf.PI * t);
                            open = 0.30f + 0.15f * Mathf.Sin(Mathf.PI * t);
                            loud = Mathf.SmoothStep(0f, 1f, t * 4f) * Mathf.SmoothStep(0f, 1f, (1f - t) * 3.2f) * (0.25f + 0.75f * rattle * rattle);
                            breath = 1f;
                            break;
                    }

                    phase += hertz * (1f + 0.05f * hiss) / Rate;
                    var saw = 1f - 2f * Mathf.Repeat(phase, 1f);
                    // Every other pulse is weaker and a sub-octave runs under it: a throat too big to close well.
                    saw *= 0.6f + 0.4f * Mathf.Sign(Mathf.Repeat(phase * 0.5f, 1f) - 0.5f);
                    var throat = saw * 0.85f + Mathf.Sin(phase * Mathf.PI) * 0.42f + hiss * breath;
                    y = (low.Run(throat, Mathf.Lerp(210f, 460f, open), 105f) * 1.3f + high.Run(throat, Mathf.Lerp(620f, 980f, open), 185f) * 0.6f) * Mathf.Max(0f, loud);
                }

                data[i] = y;
                peak = Mathf.Max(peak, Mathf.Abs(y));
            }

            var drive = line == Line.Exhale || line == Line.Swing ? 1f : 1.8f;
            for (var i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] / peak * drive) * 0.86f;
            var clip = AudioClip.Create("Troll " + line, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
