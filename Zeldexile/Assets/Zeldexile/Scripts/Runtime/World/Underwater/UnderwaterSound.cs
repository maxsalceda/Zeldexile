using UnityEngine;

namespace Zeldexile.World.Underwater
{
    /// <summary>
    /// The ears go under with the camera: the world above turns dull, a low rumble with a few bubbles takes its place,
    /// and crossing the surface makes its own sound each way. Every clip is made here, in code.
    /// </summary>
    [RequireComponent(typeof(AudioListener)), DisallowMultipleComponent]
    public sealed class UnderwaterSound : MonoBehaviour
    {
        private const int Rate = 22050;
        private AudioLowPassFilter _wool;
        private AudioSource _deep, _crossing;
        private AudioClip _plunge, _emerge;
        private float _wet;
        private bool _under;
        private uint _seed = 60493u;

        private void LateUpdate()
        {
            var under = UnderwaterView.Submerged;
            if (!under && _wet <= 0f && !_under) return;
            if (_deep == null) Prepare();
            if (under != _under)
            {
                _under = under;
                _crossing.PlayOneShot(under ? _plunge : _emerge, under ? 0.42f : 0.34f);
            }

            _wet = Mathf.MoveTowards(_wet, under ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            _wool.enabled = _wet > 0f;
            _wool.cutoffFrequency = Mathf.Lerp(20000f, 520f, Mathf.Sqrt(_wet));
            _deep.volume = 0.20f * _wet * Mathf.Lerp(0.75f, 1.15f, Mathf.Clamp01(UnderwaterView.Depth / 25f));
            _deep.pitch = Mathf.Lerp(1.04f, 0.86f, Mathf.Clamp01(UnderwaterView.Depth / 30f));
            if (_wet > 0f && !_deep.isPlaying) _deep.Play();
            else if (_wet <= 0f) _deep.Stop();
        }

        private void OnDisable()
        {
            if (_wool != null) _wool.enabled = false;
            if (_deep != null) _deep.Stop();
            _wet = 0f;
            _under = false;
        }

        private void OnDestroy()
        {
            if (_deep != null) Destroy(_deep.clip);
            Destroy(_plunge);
            Destroy(_emerge);
        }

        private AudioSource Source(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            // Heard from inside the water, so the wool over the ears does not touch it.
            s.bypassListenerEffects = true;
            return s;
        }

        private void Prepare()
        {
            if (!TryGetComponent(out _wool)) _wool = gameObject.AddComponent<AudioLowPassFilter>();
            _wool.lowpassResonanceQ = 1.05f;
            _deep = Source("Fundo do lago");
            _deep.loop = true;
            _deep.clip = Rumble();
            _crossing = Source("Entrar e sair da água");
            _plunge = Crossing("Mergulho", 1.5f, 3400f, 240f, 0.018f, 3.1f, 30, 1f);
            _emerge = Crossing("Subida à tona", 1.0f, 2100f, 5200f, 0.030f, 4.6f, 14, 0.55f);
        }

        private float Noise()
        {
            _seed = unchecked(_seed * 1664525u + 1013904223u);
            return unchecked((int)_seed) * (1f / 2147483648f);
        }

        /// <summary>A bubble rings like a small bell whose pitch climbs as it rises.</summary>
        private void Bubble(float[] data, int start, float gain)
        {
            var hz = 330f + 1050f * Mathf.Abs(Noise() * Noise() + 0.12f);
            var fade = 26f + 40f * Mathf.Abs(Noise());
            var count = Mathf.Min((int)(Rate * 0.16f), data.Length - start);
            var phase = 0f;
            for (var i = 0; i < count; i++)
            {
                var t = i / (float)Rate;
                phase += hz * (1f + 2.1f * t) / Rate;
                data[start + i] += Mathf.Sin(phase * 2f * Mathf.PI) * gain * Mathf.Exp(-t * fade) * Mathf.Min(1f, i / 40f);
            }
        }

        private AudioClip Rumble()
        {
            const int length = Rate * 7, blend = Rate;
            var data = new float[length + blend];
            float a = 0f, b = 0f, c = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var n = Noise();
                a += (n - a) * 0.052f;
                b += (a - b) * 0.040f;
                c += (b - c) * 0.0032f;
                var t = i / (float)Rate;
                var swell = 0.72f + 0.28f * Mathf.Sin(t * 0.9f + Mathf.Sin(t * 0.37f) * 2f);
                data[i] = (b - c) * 5.4f * swell + (a - b) * 0.30f;
            }

            for (var k = 0; k < 15; k++) Bubble(data, (int)((0.03f + 0.80f * Mathf.Abs(Noise())) * length), 0.045f + 0.05f * Mathf.Abs(Noise()));
            // The tail runs into the head, so the loop has no seam.
            for (var i = 0; i < blend; i++)
            {
                var t = i / (float)blend;
                data[i] = data[i] * Mathf.Sqrt(t) + data[length + i] * Mathf.Sqrt(1f - t);
            }

            return Clip("Fundo do lago", data, length);
        }

        private AudioClip Crossing(string label, float seconds, float from, float to, float attack, float fall, int bubbles, float weight)
        {
            var data = new float[(int)(Rate * seconds)];
            float a = 0f, b = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)Rate;
                var u = i / (float)data.Length;
                var hz = Mathf.Lerp(from, to, Mathf.Sqrt(u));
                var k = 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate);
                a += (Noise() - a) * k;
                b += (a - b) * 0.012f;
                data[i] = (a - b * (1f - weight)) * 0.85f * Mathf.Min(1f, t / attack) * Mathf.Exp(-t * fall) * Mathf.Min(1f, (1f - u) * 6f);
            }

            for (var k = 0; k < bubbles; k++)
            {
                var at = Mathf.Abs(Noise());
                Bubble(data, (int)((0.05f + 0.82f * at * at) * data.Length), 0.10f + 0.13f * Mathf.Abs(Noise()));
            }
            return Clip(label, data, data.Length);
        }

        private static AudioClip Clip(string label, float[] data, int length)
        {
            for (var i = 0; i < length; i++) data[i] = Mathf.Clamp(data[i], -0.98f, 0.98f);
            var clip = AudioClip.Create(label, length, 1, Rate, false);
            if (length < data.Length) System.Array.Resize(ref data, length);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
