using UnityEngine;

namespace Zeldexile.World.Underwater
{
    /// <summary>Drops thrown up where something breaks the surface.</summary>
    internal static class WaterSplash
    {
        internal static ParticleSystem Create(string name, Transform parent, int most)
        {
            var ps = new GameObject(name).AddComponent<ParticleSystem>();
            ps.transform.SetParent(parent, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.gravityModifier = 1f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Region.WaterSpray.SoftMaterial(Color.white);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.3f;
            renderer.velocityScale = 0.02f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        internal static void Burst(ParticleSystem ps, System.Random dice, Vector3 at, float surface, int count, float force, float girth = 1f)
        {
            float R(float from, float to) => Mathf.Lerp(from, to, (float)dice.NextDouble());
            for (var i = 0; i < count; i++)
            {
                var a = R(0f, Mathf.PI * 2f);
                var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(at.x, surface + 0.03f, at.z) + out_ * (R(0.10f, 0.42f) * girth),
                    velocity = (out_ * R(0.5f, 1.7f) + Vector3.up * R(1.0f, 3.1f)) * force,
                    startLifetime = R(0.28f, 0.62f), startSize = R(0.018f, 0.050f),
                    startColor = new Color(0.86f, 0.96f, 1f, R(0.45f, 0.85f))
                }, 1);
            }
        }
    }
}
