using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// The Trolls da Lapa. Where they live is the cave's business (two of them keep the fire of the den, see
    /// CaveWorld); this only puts one in the world, with its body, its brain and the room it takes up.
    /// </summary>
    public static class TrollDen
    {
        /// <summary>
        /// The room a troll takes up (m): it does not fit where the rock comes closer than this. As wide as its belly
        /// and arms, so nobody stands inside them to fight it.
        /// </summary>
        public const float Radius = 0.80f, Height = 2.6f;

        /// <summary>
        /// A Troll da Lapa standing at <paramref name="position"/>, or null where its model is missing. The club is part of
        /// it: it carries no weapon to drop. <paramref name="which"/> tells the two of a den apart: 0 is the body as it
        /// was made, 1 the same body in a mirror, a little smaller, with a time of its own.
        /// </summary>
        public static EnemyBrain Spawn(Transform parent, Vector3 position, float yaw, Transform target, EnemyTier tier, int which = 0)
        {
            // Without its model it would be a brain with no body: an enemy that hits and nobody sees. It is not born.
            if (Resources.Load<GameObject>("Models/Skinned/troll") == null)
            {
                // A warning, not an error: an error would fail every test that only walks past the cave.
                Debug.LogWarning("Troll: modelo ausente em Resources/Models/Skinned/troll; ele não nasce.");
                return null;
            }
            var go = new GameObject(EnemyStats.DisplayName(EnemyFamily.Troll, tier));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var controller = go.AddComponent<CharacterController>();
            controller.height = Height;
            controller.radius = Radius;
            controller.center = new Vector3(0f, Height * 0.5f, 0f);
            controller.skinWidth = 0.03f;
            controller.stepOffset = 0.45f;
            // At a very high frame rate a walking step is shorter than the default minimum and would be ignored.
            controller.minMoveDistance = 0f;
            var brain = go.AddComponent<EnemyBrain>();
            var actor = TrollActor.Build(brain);
            brain.Target = target;
            brain.Setup(EnemyFamily.Troll, tier, null);
            if (actor != null)
            {
                actor.Dye(tier);
                actor.Become(which);
            }

            return brain;
        }
    }
}
