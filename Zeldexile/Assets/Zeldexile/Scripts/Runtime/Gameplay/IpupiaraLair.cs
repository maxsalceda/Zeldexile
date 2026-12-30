using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Gameplay
{
    /// <summary>The terror of the beach of the Mata da Juçara. It waits in the deep, off the sand where it comes ashore.</summary>
    public static class IpupiaraLair
    {
        /// <summary>The one of this world; null where there is none.</summary>
        internal static IpupiaraMind Current { get; private set; }

        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Player == null || world.Data.id != RegionIds.South) return;
            Spawn(world, root, world.Player.transform);
        }

        internal static EnemyBrain Spawn(RegionWorld world, Transform parent, Transform target)
        {
            // Layer 2, as the hero: the lens does not stop at the body, that is as wide as a cart and is everywhere at once.
            var go = new GameObject(EnemyStats.FamilyName(EnemyFamily.Ipupiara)) { layer = 2 };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(world.WorldAt(IpupiaraFight.HomeU, IpupiaraFight.HomeV), Quaternion.Euler(0f, IpupiaraFight.RiseYaw, 0f));
            var controller = go.AddComponent<CharacterController>();
            controller.height = 2.5f;
            controller.radius = 0.95f;
            controller.center = new Vector3(0f, 1.4f, 0.4f);
            controller.skinWidth = 0.05f;
            controller.stepOffset = 0.6f;
            controller.slopeLimit = 50f;
            controller.minMoveDistance = 0f;
            var brain = go.AddComponent<EnemyBrain>();
            var actor = IpupiaraActor.Build(brain, world);
            brain.Target = target;
            // One of its kind: the world hardening does not repaint it.
            brain.Setup(EnemyFamily.Ipupiara, EnemyTier.Red, null);
            if (actor == null)
            {
                Debug.LogError("Ipupiara: modelo ausente.");
                return brain;
            }

            var mind = go.AddComponent<IpupiaraMind>();
            mind.Setup(brain, actor, world);
            Current = mind;
            return brain;
        }
    }
}
