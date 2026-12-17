using System.Collections;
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
        private const int Block = Rate / 15; // Divides both fabric cues and the wind splice.
        private static readonly int Wind = Shader.PropertyToID("_ZxWind");
        private AudioSource _wind, _sail;
        private AudioClip _loop, _cloth, _snap, _building;
        private IEnumerator _preparation;
        private float[] _samples;
        private TrailRenderer _left, _right;
        private bool _deployed, _taut, _windStarted;
        private float _strength, _trail, _previous, _tail;
        private int _lastFrame;

        public static GliderAir Attach(WindGlider wing, bool player = false)
        {
            var go = new GameObject("Ar nas velas");
            go.transform.SetParent(wing.transform.parent, false);
            var air = go.AddComponent<GliderAir>();
            if (player)
            {
                air._sail = air.Source();
                air._wind = air.Source();
                air._wind.loop = true;
                air._wind.volume = 0f;
                air._samples = new float[Block];
                air._preparation = air.Fabric(false);
            }
            else go.SetActive(false);
            return air;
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

        // Drive one bounded slice per frame. Pausing the player must not
        // restart the filters, the RNG or a partially filled clip.
        private void PrepareAudio()
        {
            if (_preparation.MoveNext()) return;
            if (_snap == null) _preparation = Fabric(true);
            else if (_loop == null) _preparation = WindLoop();
            else
            {
                _wind.clip = _loop;
                _preparation = null;
                _samples = null;
            }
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
            if (_left == null)
            {
                if (open <= 0f) return;
                _left = Tip("Vórtice esquerdo");
                _right = Tip("Vórtice direito");
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);

            transform.position = (leftTip + rightTip) * 0.5f;
            _lastFrame = Time.frameCount;
            open = Mathf.Clamp01(open);
            if (!_windStarted && open > 0.015f && _loop != null)
            {
                _windStarted = true;
                _wind.Play();
            }
            if (!_deployed && open > 0.015f && _cloth != null)
            {
                _deployed = true;
                _sail.pitch = 1f + 0.035f * Mathf.Sin(Time.time * 4.1f);
                _sail.PlayOneShot(_cloth, 0.37f);
            }
            if (!_taut && open >= 0.76f && _snap != null)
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
            if (_wind != null)
            {
                _wind.volume = 0.16f * _strength * _strength;
                _wind.pitch = Mathf.Lerp(0.78f, 1.16f, _strength);
            }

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
            if (_preparation != null) PrepareAudio();
            if (_previous > 0f)
            {
                // Permit late wing updates, but also recover from a cancelled flight.
                if (Time.frameCount - _lastFrame <= 1) return;
                Release();
            }
            if (_tail > 0f)
            {
                _strength *= Mathf.Exp(-13f * Time.deltaTime);
                if (_wind != null) _wind.volume = 0.16f * _strength * _strength;
                _tail -= Time.deltaTime;
            }
            if (_tail <= 0f && _preparation == null) gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            _deployed = _taut = _windStarted = false;
            _strength = _trail = _previous = _tail = 0f;
            if (_wind != null)
            {
                _wind.Stop();
                _wind.volume = 0f;
                _sail.Stop();
            }
        }

        private void OnDestroy()
        {
            _preparation = null;
            _samples = null;
            if (_building != null) Destroy(_building);
            if (_loop != null) Destroy(_loop);
            if (_cloth != null) Destroy(_cloth);
            if (_snap != null) Destroy(_snap);
        }

        // Two bands of turbulent air, overlapped at the loop point with an
        // equal-power splice so the level stays steady and the seam has no click.
        private IEnumerator WindLoop()
        {
            const int length = Rate * 3;
            const int overlap = Rate / 5;
            _building = AudioClip.Create("Ar sobre a asa", length, 1, Rate, false);
            var head = new float[overlap];
            var rng = new System.Random(19173);
            float rumble = 0f, low = 0f, mid = 0f, high = 0f;
            int cursor = 0;
            for (int i = 0; i < length + overlap; i++)
            {
                var n = (float)rng.NextDouble() * 2f - 1f;
                high += 0.54f * (n - high);
                mid += 0.135f * (high - mid);
                low += 0.075f * (mid - low);
                rumble += 0.018f * (low - rumble);
                var sample = Mathf.Clamp((low - rumble) * 2.3f + (mid - low) * 0.54f
                    + (high - mid) * 0.082f, -1f, 1f);
                if (i < overlap) head[i] = sample;
                else if (i < length) _samples[cursor++] = sample;
                else
                {
                    var j = i - length;
                    var a = 0.5f * Mathf.PI * j / overlap;
                    _samples[cursor++] = head[j] * Mathf.Sin(a) + sample * Mathf.Cos(a);
                }
                if (cursor != Block) continue;
                _building.SetData(_samples, i + 1 - Block - (i >= length ? length : 0));
                cursor = 0;
                if (i + 1 < length + overlap && (i + 1) % (Block * 4) == 0) yield return null;
            }
            _loop = _building;
            _building = null;
        }

        // The sail unfurls in three overlapping folds. At full extension a
        // separate short pressure pulse drops in pitch as the frame settles.
        private IEnumerator Fabric(bool snap)
        {
            var length = snap ? Rate / 5 : Rate / 3;
            _building = AudioClip.Create(snap ? "Tensão das varetas" : "Dobras da vela", length, 1, Rate, false);
            var rng = new System.Random(snap ? 829 : 594);
            float low = 0f, mid = 0f, high = 0f;
            int cursor = 0;
            for (int i = 0; i < length; i++)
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
                var fade = Mathf.Clamp01(t * (snap ? 920f : 100f)) * Mathf.Clamp01((length - 1 - i) / 490f);
                _samples[cursor++] = Mathf.Clamp(sample * fade, -0.95f, 0.95f);
                if (cursor != Block) continue;
                _building.SetData(_samples, i + 1 - Block);
                cursor = 0;
                if (i + 1 < length) yield return null;
            }
            if (snap) _snap = _building;
            else _cloth = _building;
            _building = null;
        }
    }
}
