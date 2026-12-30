using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// The bands of Bugios Ruivos in the woods. They have no camp: they train with the staff among the trees, and the first to see the
    /// hero stands up and howls, which every creature within <see cref="BugioSites.Howl"/> metres hears.
    /// </summary>
    public static class BugioTroop
    {
        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Player == null) return;
            foreach (var site in BugioSites.Of(world.Data.id))
            {
                var band = new GameObject(site.Id).transform;
                band.SetParent(root, false);
                band.position = world.WorldAt(site.U, site.V);
                for (var i = 0; i < site.Count; i++)
                {
                    var a = (site.Yaw + 90f + i * 360f / site.Count) * Mathf.Deg2Rad;
                    var at = Dry(world, site.U + Mathf.Sin(a) * 3.2f, site.V + Mathf.Cos(a) * 3.2f, site.U, site.V);
                    // The last of a band of three is the old one, a tier above.
                    var tier = site.Count >= 3 && i == site.Count - 1 ? (EnemyTier)Mathf.Min((int)site.Tier + 1, (int)EnemyTier.Silver) : site.Tier;
                    // They train apart, not on top of each other.
                    var bugio = Spawn(band, world.WorldAt(at.x, at.y, 0.05f), site.Yaw + i * 35f - 20f, world.Player.transform, world.Player.World.Promote(tier));
                    bugio.HowlReach = site.Howl;
                    GoblinCamp.KeepAshore(world, bugio);
                }
            }
        }

        /// <summary>Solid ground near the wanted spot: a band never starts inside the lake or a stream.</summary>
        private static Vector2 Dry(RegionWorld world, float u, float v, float homeU, float homeV)
        {
            for (var k = 0; k < 12; k++)
            {
                var a = k * 2.4f;
                var r = k * 1.5f;
                var p = new Vector2(u + Mathf.Sin(a) * r, v + Mathf.Cos(a) * r);
                var s = world.Terrain.Sample(p.x, p.y);
                if (s.Water == WaterKind.None && s.Cliff < 0.3f) return p;
            }

            return new Vector2(homeU, homeV);
        }

        /// <summary>A Bugio Ruivo with its body and brain, sitting at <paramref name="position"/>. Its staff is part of its body: it is never dropped.</summary>
        public static EnemyBrain Spawn(Transform parent, Vector3 position, float yaw, Transform target, EnemyTier tier)
        {
            var go = new GameObject(EnemyStats.DisplayName(EnemyFamily.Bugio, tier));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.15f;
            controller.radius = 0.4f;
            controller.center = new Vector3(0f, 0.6f, 0f);
            controller.skinWidth = 0.02f;
            controller.stepOffset = 0.35f;
            // At a very high frame rate a walking step is shorter than the default minimum and would be ignored.
            controller.minMoveDistance = 0f;
            var brain = go.AddComponent<EnemyBrain>();
            var actor = BugioActor.Build(brain);
            brain.Target = target;
            brain.Setup(EnemyFamily.Bugio, tier, null);
            if (actor != null) actor.Dye(tier);
            return brain;
        }
    }
}
