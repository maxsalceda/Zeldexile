using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Region
{
    /// <summary>The one material of every flame, and how smoke is drawn.</summary>
    internal static class FireLook
    {
        private static Material _flames, _smoke, _plume;

        internal static Material Flames
        {
            get
            {
                if (_flames == null) _flames = new Material(Shader.Find("Zeldexile/Flame")) { name = "Labaredas", hideFlags = HideFlags.HideAndDontSave };
                return _flames;
            }
        }

        /// <summary>Dresses a plume in smoke. Its shader tears each puff by its age and by a roll of its own.</summary>
        /// <param name="open">Out in the open: lit by the sky.</param>
        internal static void Smoke(ParticleSystem plume, bool open = false)
        {
            if (_smoke == null) _smoke = new Material(Shader.Find("Zeldexile/Smoke")) { name = "Vapor", hideFlags = HideFlags.HideAndDontSave };
            if (_plume == null)
            {
                _plume = new Material(_smoke) { name = "Fumaça", hideFlags = HideFlags.HideAndDontSave };
                _plume.SetFloat("_Sky", 1f);
            }
            var renderer = plume.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = open ? _plume : _smoke;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX
            });
        }

        private static Material _whiff;

        /// <summary>Smoke of a pipe: seen from as near as a face in a talk, and a hand's breadth from it.</summary>
        internal static void Whiff(ParticleSystem plume)
        {
            Smoke(plume, true);
            if (_whiff == null)
            {
                _whiff = new Material(_plume) { name = "Fumaça miúda", hideFlags = HideFlags.HideAndDontSave };
                _whiff.SetVector("_Close", new Vector4(0.10f, 0.42f, 0.030f, 1f));
            }
            plume.GetComponent<ParticleSystemRenderer>().sharedMaterial = _whiff;
        }

        /// <summary>Smoke that climbs out of a flue. at: in the axes of the parent.</summary>
        internal static ParticleSystem Chimney(Transform parent, Vector3 at)
        {
            var go = new GameObject("Fumaça da chaminé");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.62f, 0.92f);
            main.maxParticles = 84;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 9.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = 0.16f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 4.2f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(new Color(0.80f, 0.77f, 0.74f), 0f), new GradientColorKey(new Color(0.95f, 0.95f, 0.97f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.62f, 0.07f), new GradientAlphaKey(0.34f, 0.50f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var drift = ps.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.maxParticleSize = 1.5f;
            Smoke(ps, true);
            // The column wavers on its own before the wind takes it.
            var turbulence = ps.noise;
            turbulence.enabled = true;
            turbulence.strength = 0.22f;
            turbulence.frequency = 0.34f;
            turbulence.scrollSpeed = 0.25f;
            turbulence.damping = true;
            ps.Play();
            return ps;
        }

        /// <summary>The wind of the moment takes the column.</summary>
        internal static void Blow(ParticleSystem column)
        {
            var wind = Atmosphere.WindField.At(column.transform.position);
            var drift = column.velocityOverLifetime;
            drift.x = wind.x * (0.35f + 0.75f * wind.z);
            drift.z = wind.y * (0.35f + 0.75f * wind.z);
        }
    }
}
