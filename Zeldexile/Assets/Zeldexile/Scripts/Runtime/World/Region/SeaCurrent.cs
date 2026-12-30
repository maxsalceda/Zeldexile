using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Carries the hero back to land from the open sea (SeaDrift), swimming, diving, running as a wave or gliding over it.
    /// It is a push from outside, like a blow: the motor needs to know nothing about it. Threads of foam run past him the way
    /// the water goes.
    /// </summary>
    internal sealed class SeaCurrent : MonoBehaviour
    {
        /// <summary>How fast the motor forgets a push (1/s): fed at that rate, a push becomes a steady speed.</summary>
        private const float Forget = 3f;
        /// <summary>Above this the wind over the sea is left alone (m).</summary>
        private const float Ceiling = 90f;

        /// <summary>How hard it holds the hero now, 0 to 1.</summary>
        internal static float Hold { get; private set; }

        private RegionWorld _world;
        private Vector3 _land = Vector3.forward;
        private ParticleSystem _threads;
        private float _due;

        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Data.lake == null || !world.Data.lake.sea) return;
            var go = new GameObject("Correnteza");
            go.transform.SetParent(root, false);
            go.AddComponent<SeaCurrent>()._world = world;
        }

        private void OnDisable() => Hold = 0f;

        private void Update()
        {
            var motor = _world.Motor;
            var dt = Time.deltaTime;
            Hold = 0f;
            if (motor == null || !motor.enabled || dt <= 0f) return;
            var at = motor.transform.position;
            var land = _world.Land;
            if (at.x < land.xMin || at.x > land.xMax || at.z < land.yMin || at.z > land.yMax || at.y > _world.Origin.y + Ceiling) return;
            float u = at.x - land.xMin, v = at.z - land.yMin;
            var offshore = -Offing(u, v);
            // The north limit is the host's land.
            var edge = Mathf.Min(Mathf.Min(u, land.width - u), v);
            Hold = SeaDrift.Strength(offshore, edge);
            if (Hold <= 0.001f) return;

            // Which way land lies, over a stretch wide enough for a bay not to turn it round.
            const float span = 14f;
            var way = new Vector3(Offing(u + span, v) - Offing(u - span, v), 0f, Offing(u, v + span) - Offing(u, v - span));
            var inward = new Vector3(u < land.width - u ? 1f : -1f, 0f, 0f) * RegionMath.SmoothStep(SeaDrift.EdgeFrom, 0f, Mathf.Min(u, land.width - u))
                         + Vector3.forward * RegionMath.SmoothStep(SeaDrift.EdgeFrom, 0f, v);
            way = way.normalized + inward * 1.5f;
            if (way.sqrMagnitude > 0.01f) _land = Vector3.Slerp(_land, way.normalized, 1f - Mathf.Exp(-2.5f * dt)).normalized;

            var push = SeaDrift.Push(Hold, -Vector3.Dot(motor.Velocity, _land));
            if (!motor.IsGrounded || motor.Waving) motor.AddImpulse(_land * (push * Forget * dt));
            Thread(at, push, dt);
        }

        private float Offing(float u, float v) => _world.Field.Nearest(Mathf.Clamp(u, 0f, _world.Data.sizeU), Mathf.Clamp(v, 0f, _world.Data.sizeV)).LakeDistance;

        /// <summary>Foam drawn out by the current around the swimmer.</summary>
        private void Thread(Vector3 at, float push, float dt)
        {
            if (_threads == null) _threads = Threads();
            _due += dt * 20f * Hold;
            var view = _world.Motor.CameraRig != null ? _world.Motor.CameraRig.transform : null;
            while (_due >= 1f)
            {
                _due -= 1f;
                var around = Random.insideUnitCircle * 15f;
                var spot = new Vector3(at.x + around.x, _world.Origin.y + 0.07f, at.z + around.y) - _land * 3f;
                var pace = Mathf.Max(1.4f, push * 0.55f) * Random.Range(0.8f, 1.25f);
                // One that runs past right under the camera would fill the screen.
                if (view != null)
                {
                    var eye = view.position - spot;
                    if ((eye - _land * Mathf.Clamp(Vector3.Dot(eye, _land), 0f, pace * 2.6f)).sqrMagnitude < 16f) continue;
                }
                _threads.Emit(new ParticleSystem.EmitParams
                {
                    position = spot,
                    velocity = _land * pace,
                    startLifetime = Random.Range(1.6f, 2.6f),
                    startSize = Random.Range(0.10f, 0.22f),
                    startColor = new Color(0.93f, 0.98f, 1f, Random.Range(0.25f, 0.5f) * Hold)
                }, 1);
            }
        }

        private ParticleSystem Threads()
        {
            var go = new GameObject("Fios de espuma");
            go.transform.SetParent(transform, false);
            var threads = go.AddComponent<ParticleSystem>();
            threads.Stop();
            var main = threads.main;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var emission = threads.emission;
            emission.enabled = false;
            var shape = threads.shape;
            shape.enabled = false;
            var fade = threads.colorOverLifetime;
            fade.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = ramp;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 5f;
            renderer.velocityScale = 0.35f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return threads;
        }
    }
}
