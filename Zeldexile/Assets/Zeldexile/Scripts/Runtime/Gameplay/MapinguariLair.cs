using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>The guardian of the flat top of the northern mesa. Nothing on the map or on the signs tells of it.</summary>
    public static class MapinguariLair
    {
        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Player == null || world.Data.id != "vale_inicial") return;
            var guardian = Spawn(world, root, world.WorldAt(MapinguariFight.HomeU, MapinguariFight.HomeV, 0.05f), MapinguariFight.HomeYaw, world.Player.transform);
            if (StoneSword.Current != null) StoneSword.Current.Guardian = guardian;
        }

        internal static EnemyBrain Spawn(RegionWorld world, Transform parent, Vector3 position, float yaw, Transform target)
        {
            var go = new GameObject(EnemyStats.FamilyName(EnemyFamily.Mapinguari));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var controller = go.AddComponent<CharacterController>();
            controller.height = 5.7f;
            controller.radius = 1.05f;
            controller.center = new Vector3(0f, 2.9f, 0f);
            controller.skinWidth = 0.04f;
            controller.stepOffset = 0.7f;
            controller.minMoveDistance = 0f;
            var brain = go.AddComponent<EnemyBrain>();
            var actor = MapinguariActor.Build(brain);
            brain.Target = target;
            // One of its kind: the world hardening does not repaint it.
            brain.Setup(EnemyFamily.Mapinguari, EnemyTier.Red, null);
            if (actor == null)
            {
                Debug.LogError("Mapinguari: modelo ausente.");
                return brain;
            }

            var corner = world.Origin + new Vector3(MapinguariFight.WestU, 0f, MapinguariFight.SouthV);
            var ground = new Rect(corner.x, corner.z, MapinguariFight.EastU - MapinguariFight.WestU, MapinguariFight.NorthV - MapinguariFight.SouthV);
            go.AddComponent<MapinguariMind>().Setup(brain, actor, ground, yaw);
            return brain;
        }
    }
}
