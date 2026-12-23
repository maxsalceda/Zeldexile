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
    }
}
