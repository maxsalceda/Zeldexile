using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World
{
    // One batch for all nearby hints. The proximity scan already knows the
    // distances, so distant trees never run a script or render a billboard.
    [DefaultExecutionOrder(1260)]
    internal sealed class PickupCue : MonoBehaviour
    {
        private readonly ParticleSystem.Particle[] _stars = new ParticleSystem.Particle[40];
        private readonly Spark[] _sparks = new Spark[16];
        private struct Spark
        {
            internal Vector3 Position, Velocity;
            internal float End;
        }

        private Material _material;
        private ParticleSystem _glints;
        private AudioSource _sound;
        private AudioClip _chime, _ring;
        private float _last = -1f;
        private int _write, _count, _frame;

        internal static PickupCue Attach(Transform parent)
        {
            var child = new GameObject("Reluzir");
            child.transform.SetParent(parent, false);
            return child.AddComponent<PickupCue>();
        }

        private void Awake()
        {
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.playOnAwake = false;
            _sound.dopplerLevel = 0f;
            _chime = Pluck(false);
            _ring = Pluck(true);
            _glints = gameObject.AddComponent<ParticleSystem>();
            _glints.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _glints.main;
            main.maxParticles = _stars.Length;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            var emission = _glints.emission;
            emission.enabled = false;
            var view = _glints.GetComponent<ParticleSystemRenderer>();
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            _material = new Material(Shader.Find("Zeldexile/PickupGlint"));
            view.sharedMaterial = _material;
            _glints.Play();
        }

        private void OnDestroy()
        {
            if (_chime != null) Destroy(_chime);
            if (_ring != null) Destroy(_ring);
            if (_material != null) Destroy(_material);
        }

        private void Star(Vector3 point, float size, float light, float angle)
        {
            if (light <= 0.02f || _count >= _stars.Length) return;
            _stars[_count++] = new ParticleSystem.Particle
            {
                position = point,
                startSize = size,
                startLifetime = 1f,
                remainingLifetime = 1f,
                startColor = new Color(1f, 0.81f, 0.36f, light),
                rotation = angle
            };
        }

        internal void Glint(Vector3 point, float distanceSquared, bool metal)
        {
            if (distanceSquared > 256f || _count >= 24) return;
            var phase = Mathf.Repeat(point.x * 0.71f + point.z * 0.53f + Time.time * 0.48f, 1f);
            float pulse = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(phase - 0.5f) * 5f);
            var near = Mathf.InverseLerp(256f, 115f, distanceSquared);
            float value = (pulse * 0.83f + (metal ? 0.16f : 0.065f)) * near;
            var lift = (metal ? 0.19f : 0.26f) + pulse * 0.058f;
            Star(point + Vector3.up * lift, 0.072f + pulse * 0.161f, value, 27f * phase - 8f);
        }

        internal void Touch(Vector3 at, bool gear)
        {
            if (_last + 0.074f < Time.time || gear)
            {
                _last = Time.time;
                _sound.pitch = 1f + Mathf.Sin(at.x + at.z * 0.5f) * 0.042f;
                _sound.PlayOneShot(gear ? _ring : _chime, gear ? 0.26f : 0.20f);
            }
            int count = gear ? 6 : 4;
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2f * Mathf.PI / count + at.x;
                _sparks[_write] = new Spark
                {
                    Position = at,
                    Velocity = new Vector3(Mathf.Sin(angle), 1.27f + 0.58f * Mathf.Sin(i * 2f), Mathf.Cos(angle)) * 0.69f,
                    End = Time.time + 0.29f
                };
                _write = (_write + 1) % _sparks.Length;
            }
        }

        private void LateUpdate()
        {
            foreach (var spark in _sparks)
            {
                if (spark.End <= Time.time) continue;
                float time = 0.29f - (spark.End - Time.time);
                float glow = Mathf.Clamp01((spark.End - Time.time) * 4.9f);
                var p = spark.Position + spark.Velocity * time - Vector3.up * (1.91f * time * time);
                Star(p, 0.111f * glow, glow * 0.87f, time * 126f);
            }
            if (_count + _frame > 0) _glints.SetParticles(_stars, _count);
            _frame = _count;
            _count = 0;
        }

        // A muted wooden tap and two pitched overtones. Equipment has a
        // slightly longer decay and a brighter second partial.
        private static AudioClip Pluck(bool metal)
        {
            const int rate = 22050;
            var data = new float[rate / 3];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float a = 2f * Mathf.PI * t * (metal ? 659.25f : 523.25f);
                float tap = 0.37f * Mathf.Sin(a * 0.43f) * Mathf.Exp(-59f * t);
                float ring = 0.26f * Mathf.Sin(a) + (metal ? 0.18f : 0.11f) * Mathf.Sin(a * (metal ? 2.57f : 1.5f));
                float tone = tap + ring * Mathf.Exp(-(metal ? 12f : 18f) * t);
                data[i] = tone * Mathf.Clamp01(t * 370f) * Mathf.Clamp01((1f / 3f - t) * 68f);
            }
            var clip = AudioClip.Create(metal ? "Equipamento" : "Colheita", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
