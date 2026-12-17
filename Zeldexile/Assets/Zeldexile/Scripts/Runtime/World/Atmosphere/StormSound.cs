using UnityEngine;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>
    /// A stereo wash in the open, lower gusts and individual taps on the canvas.
    /// All three follow the weather controller. The flash reaches the listener
    /// immediately, while the front of the thunder travels at the speed of sound.
    /// </summary>
    internal sealed class StormSound : MonoBehaviour
    {
        private const int Rate = 22050;
        private enum Bed { Rain, Wind, Canvas }
        private AudioSource _rain, _wind, _canvas, _nearRoll, _lastRoll;
        private AudioLowPassFilter _outside;
        private float _level, _cover, _gust;
        private int _strike;
        private double _rollEnd;

        internal void Tick(float rain, Vector4 wind, float sheltered, float dt)
        {
            bool dry = rain < 0.002f;
            if (dry && _level == 0f)
            {
                // Don't truncate a delayed stroke if the storm has just cleared.
                if (_rollEnd > 0 && AudioSettings.dspTime >= _rollEnd)
                {
                    Silence(_nearRoll);
                    Silence(_lastRoll);
                    _rollEnd = 0;
                }
                return;
            }
            if (dt <= 0f || !isActiveAndEnabled) return;

            // Weather can be changed instantly by a time skip. Ramp the sound
            // even then, and avoid toggling the roof layer at the edge of the tent.
            float ease = 1f - Mathf.Exp(-7f * dt);
            // The canopy query stops in dry weather. Hold its last result
            // through the tail instead of abruptly opening the rain filter.
            if (!dry) _cover = Mathf.Lerp(_cover, Mathf.Clamp01(sheltered), _level == 0f ? 1f : ease);
            _level = Mathf.Lerp(_level, Mathf.Clamp01(rain), ease);
            _gust = Mathf.Lerp(_gust, Mathf.Clamp01(wind.z * (0.55f + wind.w * 0.62f)), ease);

            if (dry && _level < 0.003f)
            {
                // Retain the three generated recordings and their sources
                // for the next storm, without keeping any audio voices busy.
                Silence(_rain);
                Silence(_wind);
                Silence(_canvas);
                _level = _gust = _cover = 0f;
                return;
            }

            // Prepare at most one layer per frame, and only make the canvas
            // recording when a real shelter has been encountered.
            if (_rain == null)
            {
                _rain = Voice(Loop(Bed.Rain, 85613), true);
                _outside = _rain.gameObject.AddComponent<AudioLowPassFilter>();
            }
            else if (!dry && _wind == null) _wind = Voice(Loop(Bed.Wind, 110231), true);
            else if (!dry && _cover > 0.012f && _canvas == null) _canvas = Voice(Loop(Bed.Canvas, 72497), true);

            var open = 1f - _cover;
            _outside.cutoffFrequency = 1900f + 9700f * open * open;
            _rain.pitch = 0.93f + _level * 0.09f + _gust * 0.035f;
            Mix(_rain, _level * (0.028f + 0.062f * open), dt);
            if (_wind != null)
            {
                _wind.pitch = 0.74f + _gust * 0.41f;
                Mix(_wind, _level * (0.024f + 0.055f * _gust) * (0.54f + 0.46f * open), dt);
            }
            if (_canvas != null)
            {
                _canvas.pitch = 0.83f + 0.19f * _level;
                Mix(_canvas, _cover < 0.003f ? 0f : _level * _cover * 0.095f, dt);
            }
        }

        // A stopped loop has zero gain. Start softly even on an instant weather
        // change, as the seamless recordings need not start at a zero crossing.
        private static void Mix(AudioSource source, float target, float dt)
        {
            float previous = source.volume;
            if (target <= 0f)
            {
                if (previous > 0f) Silence(source);
                return;
            }
            if (previous == 0f)
            {
                source.volume = Mathf.Min(target, 0.001f);
                source.Play();
                return;
            }
            source.volume = Mathf.MoveTowards(previous, target, Mathf.Min(0.015f, 0.45f * dt));
        }

        private static void Silence(AudioSource voice)
        {
            if (voice == null) return;
            voice.volume = 0f;
            voice.Stop();
        }

        internal void Thunder(float distance)
        {
            if (!isActiveAndEnabled) return;
            distance = Mathf.Max(distance, 0f);
            // A warned strike and the following unannounced one can overlap.
            // Give each roll its own recording and preserve the preceding tail.
            var voice = _lastRoll;
            _lastRoll = _nearRoll;
            int index = _strike++ & 7;
            if (voice == null)
            {
                voice = Voice(Roll(index), false);
                voice.gameObject.AddComponent<AudioLowPassFilter>();
            }
            _nearRoll = voice;
            float far = distance / (distance + 40f);
            voice.GetComponent<AudioLowPassFilter>().cutoffFrequency =
                550f + 9600f * (1f - far) * (1f - far) * (1f - _cover * 0.79f);
            voice.pitch = 1.04f - far * 0.14f + (((index * 5) & 7) - 3.5f) * 0.014f;
            voice.volume = (0.51f - far * 0.39f) * (1f - _cover * 0.23f);
            float delay = distance / 343f;
            voice.PlayDelayed(delay);
            _rollEnd = System.Math.Max(_rollEnd, AudioSettings.dspTime + delay + voice.clip.length / voice.pitch + 0.1);
        }

        private AudioSource Voice(AudioClip clip, bool loop)
        {
            var go = new GameObject(clip.name);
            go.transform.SetParent(transform, false);
            var voice = go.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.loop = loop;
            voice.spatialBlend = 0f;
            voice.dopplerLevel = 0f;
            voice.volume = 0f;
            voice.clip = clip;
            return voice;
        }

        private static void Release(ref AudioSource voice)
        {
            if (voice == null) return;
            voice.Stop();
            Destroy(voice.clip);
            Destroy(voice.gameObject);
            voice = null;
        }

        private void OnDisable()
        {
            Release(ref _rain);
            Release(ref _wind);
            Release(ref _canvas);
            Release(ref _nearRoll);
            Release(ref _lastRoll);
            _outside = null;
            _level = _gust = _cover = 0f;
            _rollEnd = 0;
        }

        // Local noise only. Audio must never consume the gameplay random stream.
        private struct Noise
        {
            public uint Seed;
            private float _air, _body, _low, _floor, _tap, _skin, _speed, _rim, _ring;

            public float Next()
            {
                Seed = unchecked(1664525u * Seed + 1013904223u);
                return unchecked((int)Seed) * (1f / 2147483648f);
            }

            public float Sample(Bed kind)
            {
                float n = Next();
                if (kind == Bed.Wind)
                {
                    // A band of turbulence with the very low pressure removed.
                    _air += (n - _air) * 0.18f;
                    _body += (_air - _body) * 0.048f;
                    _low += (_body - _low) * 0.013f;
                    _floor += (_low - _floor) * 0.009f;
                    return (_body - _low) * 1.78f + (_low - _floor) * 0.82f + (_air - _body) * 0.24f;
                }

                _air += (n - _air) * 0.63f;
                _body += (_air - _body) * 0.26f;
                _low += (_body - _low) * 0.075f;
                _floor += (_low - _floor) * 0.015f;
                if (kind == Bed.Rain)
                {
                    // Discrete splats brighten a diffuse band of distant rain.
                    _tap *= 0.988f;
                    if (Mathf.Abs(n) > 0.994f) _tap = 0.25f + 0.21f * Next();
                    return (_low - _floor) * 0.70f + (_body - _low) * 0.61f
                        + (_air - _body) * (0.12f + _tap);
                }

                // Two damped membrane modes, excited by uneven drops. The
                // shorter bright one gives the taut edge a different voice.
                if (Mathf.Abs(n) > 0.9973f)
                {
                    float force = n * (0.72f + 0.46f * Next());
                    _speed += force * 0.016f;
                    _ring += force * 0.027f;
                }
                _speed = (_speed - _skin * 0.0042f) * 0.988f;
                _skin += _speed;
                _ring = (_ring - _rim * 0.024f) * 0.974f;
                _rim += _ring;
                return _skin + _rim + (_body - _low) * 0.39f;
            }
        }

        private static AudioClip Loop(Bed kind, int frames)
        {
            int channels = kind == Bed.Rain ? 2 : 1;
            var data = new float[frames * channels];
            var left = new Noise { Seed = (uint)frames };
            var right = new Noise { Seed = 2057741 };
            // Blend the continuation into the beginning at equal power.
            // The actual wrap is then two consecutive samples of the same noise.
            const int overlap = Rate / 7;
            for (int i = 0; i < frames + overlap; i++)
            {
                float a = left.Sample(kind);
                float b = channels > 1 ? right.Sample(kind) : a;
                int offset = i < frames ? i : i - frames;
                float old = 0f, fresh = 1f;
                if (i >= frames)
                {
                    float f = offset / (float)(overlap - 1);
                    old = Mathf.Sqrt(f);
                    fresh = Mathf.Sqrt(1f - f);
                }
                int j = offset * channels;
                data[j] = data[j] * old + (0.80f * a + 0.20f * b) * fresh;
                if (channels > 1)
                    data[j + 1] = data[j + 1] * old + (0.80f * b + 0.20f * a) * fresh;
            }
            string name = kind == Bed.Rain ? "Aguaceiro" : kind == Bed.Wind ? "Vento no vale" : "Gotas na lona";
            return Clip(name, data, channels);
        }

        private static AudioClip Roll(int index)
        {
            // The initial crack breaks into closely spaced returns. Slower
            // pressure waves from the valley reach the listener in irregular swells.
            var noise = new Noise { Seed = (uint)(17441 + index * 13567) };
            var data = new float[Rate * 9 / 2];
            float sharp = 0, mid = 0, bass = 0, low = 0, floor = 0;
            float crack = 0, attack = 0, swell = 0, body = 0;
            int nextCrack = 0, nextRoll = 0;
            for (int i = 0; i < data.Length; i++)
            {
                if (i == nextCrack && i < Rate / 4)
                {
                    crack = i == 0 ? 1f : 0.40f + 0.17f * noise.Next();
                    nextCrack += (int)(Rate * (0.07f + 0.04f * noise.Next()));
                }
                if (i == nextRoll && i < 3 * Rate)
                {
                    swell = (1f - i / (float)data.Length) * (i == 0 ? 1.1f : 0.68f + 0.17f * noise.Next());
                    nextRoll += (int)(Rate * (0.46f + 0.23f * noise.Next()));
                }
                // End the short impulse before its decay reaches denormals.
                if (i < Rate)
                {
                    attack += (crack - attack) * 0.082f;
                    crack *= 0.9981f;
                }
                else attack = 0f;
                body += (swell - body) * 0.0014f;
                swell *= 0.99991f;
                sharp += (noise.Next() - sharp) * 0.55f;
                mid += (sharp - mid) * 0.19f;
                bass += (mid - bass) * 0.046f;
                low += (bass - low) * 0.031f;
                floor += (low - floor) * 0.0105f;
                float hit = ((sharp - mid) * 0.57f + (mid - bass) * 2.44f) * attack;
                float valley = ((bass - low) * 1.36f + (low - floor) * 4.13f) * body;
                float sample = hit + valley;
                float fade = Mathf.Min(1f, (data.Length - 1 - i) / (0.41f * Rate));
                data[i] = fade * sample / (1f + 0.70f * Mathf.Abs(sample));
            }
            return Clip("Trovão na serra", data, 1);
        }

        private static AudioClip Clip(string name, float[] data, int channels)
        {
            var clip = AudioClip.Create(name, data.Length / channels, channels, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
