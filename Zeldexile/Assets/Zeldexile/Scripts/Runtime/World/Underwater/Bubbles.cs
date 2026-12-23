using UnityEngine;

namespace Zeldexile.World.Underwater
{
    /// <summary>Air rising through water: the breath of a diver, the plunge, the springs of the lake bed.</summary>
    internal static class Bubbles
    {
        private static Material _material;

        private static Material Look()
        {
            if (_material == null) _material = new Material(Shader.Find("Zeldexile/Bubble")) { name = "Bolhas", hideFlags = HideFlags.HideAndDontSave };
            return _material;
        }

        internal static ParticleSystem Create(string name, Transform parent, int most)
        {
            var ps = new GameObject(name).AddComponent<ParticleSystem>();
            ps.transform.SetParent(parent, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.playOnAwake = false;
            main.loop = true;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            // They swing from side to side as they climb and swell a little as the water above gets thinner.
            var sway = ps.noise;
            sway.enabled = true;
            sway.strengthX = 0.34f;
            sway.strengthY = 0.10f;
            sway.strengthZ = 0.34f;
            sway.separateAxes = true;
            sway.frequency = 0.85f;
            sway.scrollSpeed = 0.35f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.08f, 1f), new Keyframe(1f, 1.35f)));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Look();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 0.2f;
            ps.Play();
            return ps;
        }

        /// <summary>One bubble that lives until it reaches the surface. push: the way it was thrown, on top of its climb.</summary>
        internal static void Release(ParticleSystem ps, Vector3 at, Vector3 push, float size, float surface)
        {
            var climb = 0.55f + Mathf.Sqrt(Mathf.Max(size, 0.004f)) * 4.6f;
            var life = (surface - 0.05f - at.y) / Mathf.Max(0.3f, climb + push.y);
            if (life < 0.08f) return;
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = push + Vector3.up * climb, startLifetime = Mathf.Min(life, 16f), startSize = size, startColor = Color.white
            }, 1);
        }
    }
}
