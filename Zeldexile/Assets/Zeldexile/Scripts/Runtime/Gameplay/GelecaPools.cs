using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// The Gelecas do Aguapé of a region: small groups on the wet strip beside the lake and the streams. Each one
    /// takes the piece of shore nearest to its pool's spot, so they follow the water wherever the region puts it.
    /// </summary>
    public static class GelecaPools
    {
        /// <summary>Room between two Gelecas of a pool (m).</summary>
        private const float Apart = 2.6f;

        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Player == null) return;
            var total = 0;
            foreach (var pool in GelecaSites.Of(world.Data.id))
            {
                var group = new GameObject(pool.Id).transform;
                group.SetParent(root, false);
                var taken = new List<P2>();
                for (var i = 0; i < pool.Count; i++)
                {
                    if (!GelecaSites.TryShore(world.Terrain, pool, taken, Apart, out var at)) break;
                    taken.Add(at);
                    Spawn(group, world.WorldAt(at.u, at.v, 0.05f), (pool.U * 7f + i * 131f) % 360f, world.Player.transform, world.Player.World.Promote(pool.Tier));
                    total++;
                }

                if (taken.Count == 0) Debug.LogWarning($"Geleca: sem margem perto de {pool.Id} ({pool.U}, {pool.V}).");
            }

            Debug.Log($"Geleca: {total} nas margens.");
        }

        /// <summary>A Geleca do Aguapé with its body and brain at <paramref name="position"/>. It carries nothing.</summary>
        public static EnemyBrain Spawn(Transform parent, Vector3 position, float yaw, Transform target, EnemyTier tier)
        {
            var go = new GameObject(EnemyStats.DisplayName(EnemyFamily.Slime, tier));
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var size = 1f + 0.16f * (int)tier;
            var controller = go.AddComponent<CharacterController>();
            controller.radius = 0.34f * size;
            controller.height = 0.68f * size;
            controller.center = new Vector3(0f, 0.36f * size, 0f);
            controller.skinWidth = 0.02f;
            controller.stepOffset = 0.25f;
            // At a very high frame rate a short step is below the default minimum and would be ignored.
            controller.minMoveDistance = 0f;
            var brain = go.AddComponent<EnemyBrain>();
            var actor = GelecaActor.Build(brain);
            brain.Target = target;
            brain.Setup(EnemyFamily.Slime, tier, null);
            if (actor != null) actor.Dye(tier);
            return brain;
        }
    }
}
