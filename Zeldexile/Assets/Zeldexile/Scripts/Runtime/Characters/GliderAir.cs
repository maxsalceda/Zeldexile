using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.World.Region;

namespace Zeldexile.Characters
{
    /// <summary>Wind, fabric and tip vortices. A sibling of the folding wing so
    /// the last rustle and short fade survive its immediate deactivation.</summary>
    public sealed class GliderAir : MonoBehaviour
    {
        private const int Rate = 22050;
        private static readonly int Wind = Shader.PropertyToID("_ZxWind");
        private AudioSource _wind, _sail;
        private AudioClip _loop, _cloth, _snap;
        private TrailRenderer _left, _right;
        private bool _deployed, _taut;
        private float _strength, _trail, _previous, _tail;
        private int _lastFrame;

        public static GliderAir Attach(WindGlider wing)
        {
            var go = new GameObject("Ar nas velas");
            go.SetActive(false);
            go.transform.SetParent(wing.transform.parent, false);
            return go.AddComponent<GliderAir>();
        }

        private AudioSource Source()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.78f;
            source.dopplerLevel = 0f;
            source.minDistance = 5f;
            source.maxDistance = 26f;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        private TrailRenderer Tip(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var t = go.AddComponent<TrailRenderer>();
            t.emitting = false;
            t.enabled = false;
            t.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            t.textureMode = LineTextureMode.Stretch;
            t.time = 0.26f;
            t.minVertexDistance = 0.055f;
            t.startWidth = 0.034f;
            t.endWidth = 0.008f;
            t.endColor = new Color(0.84f, 0.95f, 1f, 0f);
            t.shadowCastingMode = ShadowCastingMode.Off;
            t.receiveShadows = false;
            return t;
        }

        private void Prepare()
        {
            _wind = Source();
            _wind.loop = true;
            _wind.volume = 0f;
            _loop = WindLoop();
            _wind.clip = _loop;
            _sail = Source();
            _cloth = Fabric(false);
            _snap = Fabric(true);
            _left = Tip("Vórtice esquerdo");
            _right = Tip("Vórtice direito");
        }

        private static void Trace(TrailRenderer trail, Vector3 position, float amount)
        {
            bool visible = amount > 0.045f;
            if (visible)
            {
                var tr = trail.transform;
                if (!trail.enabled || (tr.position - position).sqrMagnitude > 4f) trail.Clear();
                tr.position = position;
                trail.startColor = new Color(0.95f, 0.99f, 1f, amount * 0.46f);
            }
            if (trail.enabled == visible) return;
            if (!visible) trail.Clear();
            trail.enabled = visible;
            trail.emitting = visible;
        }

        public void Fly(float open, Vector3 leftTip, Vector3 rightTip, float speed, float bank, float dt, float lift = 0f)
        {
            if (!gameObject.activeSelf)
            {
                if (open <= 0f) return;
                gameObject.SetActive(true);
                if (_wind == null) Prepare();
            }

            transform.position = (leftTip + rightTip) * 0.5f;
            _lastFrame = Time.frameCount;
            open = Mathf.Clamp01(open);
            if (!_deployed && open > 0.015f)
            {
                _deployed = true;
                if (!_wind.isPlaying) _wind.Play();
                _sail.pitch = 1f + 0.035f * Mathf.Sin(Time.time * 4.1f);
                _sail.PlayOneShot(_cloth, 0.37f);
            }
            if (!_taut && open >= 0.76f)
            {
                _taut = true;
                _sail.PlayOneShot(_snap, 0.46f);
            }
            if (open < 0.6f && _previous >= 0.6f && _taut)
            {
                _taut = false;
                _sail.pitch = 0.83f;
                _sail.PlayOneShot(_cloth, 0.21f);
            }
            _previous = open;
            if (open <= 0f)
            {
                Release();
                return;
            }

            var wind = Shader.GetGlobalVector(Wind);
            var gust = Mathf.Clamp01(wind.z * (0.69f + 0.52f * wind.w));
            bank = Mathf.Clamp(bank, -32f, 32f);
            var turn = Mathf.Abs(bank) / 32f;
            var rush = Mathf.Max(Mathf.InverseLerp(1.5f, 8f, speed), lift);
            var flow = Mathf.Clamp01(0.58f * rush + 0.27f * gust + 0.22f * turn);
            var k = 1f - Mathf.Exp(-9f * dt);
            _strength = Mathf.Lerp(_strength, flow * open, k);
            _wind.volume = 0.16f * _strength * _strength;
            _wind.pitch = Mathf.Lerp(0.78f, 1.16f, _strength);

            var gustTrail = Mathf.InverseLerp(0.57f, 0.95f, gust) * 0.75f;
            var curveTrail = Mathf.InverseLerp(0.15f, 0.88f, turn);
            _trail = Mathf.Lerp(_trail, rush * Mathf.Max(gustTrail, Mathf.Max(lift, curveTrail)), k);
            var visible = _trail * Mathf.InverseLerp(0.8f, 0.98f, open);
            Trace(_left, leftTip, visible * (1f + bank * 0.006f));
            Trace(_right, rightTip, visible * (1f - bank * 0.006f));
        }

        private void Release()
        {
            _deployed = _taut = false;
            _previous = _trail = 0f;
            _tail = 0.48f;
            Trace(_left, Vector3.zero, 0f);
            Trace(_right, Vector3.zero, 0f);
        }

        private void LateUpdate()
        {
            if (_previous > 0f)
            {
                // Permit late wing updates, but also recover from a cancelled flight.
                if (Time.frameCount - _lastFrame <= 1) return;
                Release();
            }
            _strength *= Mathf.Exp(-13f * Time.deltaTime);
            _wind.volume = 0.16f * _strength * _strength;
            _tail -= Time.deltaTime;
            if (_tail <= 0f) gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            _deployed = _taut = false;
            _strength = _trail = _previous = 0f;
            if (_wind != null)
            {
                _wind.Stop();
                _wind.volume = 0f;
                _sail.Stop();
            }
        }

        private void OnDestroy()
        {
            if (_loop != null) Destroy(_loop);
            if (_cloth != null) Destroy(_cloth);
            if (_snap != null) Destroy(_snap);
        }

        private static AudioClip Clip(string label, float[] samples)
        {
            var clip = AudioClip.Create(label, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // Two bands of turbulent air, overlapped at the loop point with an
        // equal-power splice so the level stays steady and the seam has no click.
        private static AudioClip WindLoop()
        {
            const int length = Rate * 3;
            const int overlap = Rate / 5;
            var data = new float[length];
            var rng = new System.Random(19173);
            float rumble = 0f, low = 0f, mid = 0f, high = 0f;
            for (int i = 0; i < length + overlap; i++)
            {
                var n = (float)rng.NextDouble() * 2f - 1f;
                high += 0.54f * (n - high);
                mid += 0.135f * (high - mid);
                low += 0.075f * (mid - low);
                rumble += 0.018f * (low - rumble);
                var sample = Mathf.Clamp((low - rumble) * 2.3f + (mid - low) * 0.54f
                    + (high - mid) * 0.082f, -1f, 1f);
                if (i < length) data[i] = sample;
                else
                {
                    var j = i - length;
                    var a = 0.5f * Mathf.PI * j / overlap;
                    data[j] = data[j] * Mathf.Sin(a) + sample * Mathf.Cos(a);
                }
            }
            return Clip("Ar sobre a asa", data);
        }

        // The sail unfurls in three overlapping folds. At full extension a
        // separate short pressure pulse drops in pitch as the frame settles.
        private static AudioClip Fabric(bool snap)
        {
            var data = new float[snap ? Rate / 5 : Rate / 3];
            var rng = new System.Random(snap ? 829 : 594);
            float low = 0f, mid = 0f, high = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                var t = i / (float)Rate;
                var n = (float)rng.NextDouble() * 2f - 1f;
                high += 0.72f * (n - high);
                mid += 0.34f * (high - mid);
                low += 0.105f * (mid - low);
                float sample;
                if (snap)
                {
                    var thump = Mathf.Sin(2f * Mathf.PI * (152f - 544f * t) * t);
                    var crack = (high - mid) * 0.68f * Mathf.Exp(-143f * t);
                    sample = crack + (0.46f * thump + 1.38f * low) * Mathf.Exp(-36f * t);
                }
                else
                {
                    var fold = 0.75f * Mathf.Exp(-47f * Mathf.Abs(t - 0.041f))
                             + Mathf.Exp(-39f * Mathf.Abs(t - 0.102f))
                             + 0.7f * Mathf.Exp(-26f * Mathf.Abs(t - 0.18f));
                    var flutter = 0.84f + 0.16f * Mathf.Sin(198f * t + 2.7f * Mathf.Sin(61f * t));
                    sample = (0.23f * high + 0.57f * mid + 0.49f * low) * fold * flutter;
                }
                var fade = Mathf.Clamp01(t * (snap ? 920f : 100f)) * Mathf.Clamp01((data.Length - 1 - i) / 490f);
                data[i] = Mathf.Clamp(sample * fade, -0.95f, 0.95f);
            }
            return Clip(snap ? "Tensão das varetas" : "Dobras da vela", data);
        }
    }
}
