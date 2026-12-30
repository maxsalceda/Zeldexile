using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Gameplay
{
    /// <summary>The flocks of Flamirubus of a region, each bird on the piece of shore nearest to its flock's spot.</summary>
    public static class FlamirubuFlock
    {
        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Player == null) return;
            int total = 0, group = FlamirubuSites.FirstGroupOf(world.Data.id);
            foreach (var site in FlamirubuSites.Of(world.Data.id))
            {
                var flock = new GameObject(site.Id).transform;
                flock.SetParent(root, false);
                var taken = new List<P2>();
                for (var i = 0; i < site.Count; i++)
                {
                    if (!FlamirubuSites.TryShore(world.Terrain, site, taken, out var at)) break;
                    taken.Add(at);
                    // The last of a flock of four is the old one, a tier above.
                    var tier = site.Count >= 4 && i == site.Count - 1 ? (EnemyTier)Mathf.Min((int)site.Tier + 1, (int)EnemyTier.Silver) : site.Tier;
                    var bird = Spawn(flock, world.WorldAt(at.u, at.v, 0.05f), (site.U * 3f + i * 97f) % 360f, world.Player.transform, world.Player.World.Promote(tier));
                    bird.Group = group;
                    bird.Footing = p => FlamirubuSites.CanStand(world.Terrain.Sample(p.x - world.Origin.x, p.z - world.Origin.z));
                    var actor = bird.GetComponent<FlamirubuActor>();
                    // The flock leaves together, one bird after the other.
                    if (actor != null) actor.Schedule(site.U * 2.3f % 360f, i * 0.45f);
                    total++;
                }

                group++;
                if (taken.Count == 0) Debug.LogWarning($"Flamirubu: sem margem perto de {site.Id} ({site.U}, {site.V}).");
            }

            Debug.Log($"Flamirubu: {total} nas margens.");
        }

        /// <summary>A Flamirubu with its body and brain at <paramref name="position"/>. Its beak is its weapon.</summary>
        public static EnemyBrain Spawn(Transform parent, Vector3 position, float yaw, Transform target, EnemyTier tier)
        {
            var go = new GameObject(EnemyStats.DisplayName(EnemyFamily.Flamirubu, tier));
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var controller = go.AddComponent<CharacterController>();
            controller.radius = 0.36f;
            controller.height = 1.6f;
            controller.center = new Vector3(0f, 0.82f, 0f);
            controller.skinWidth = 0.02f;
            controller.stepOffset = 0.35f;
            // At a very high frame rate a short step is below the default minimum and would be ignored.
            controller.minMoveDistance = 0f;
            var brain = go.AddComponent<EnemyBrain>();
            var actor = FlamirubuActor.Build(brain);
            brain.Target = target;
            brain.Setup(EnemyFamily.Flamirubu, tier, null);
            if (actor != null) actor.Dye(tier);
            return brain;
        }
    }
}
