using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// The camps of the Goblins do Mato, the first creatures the player meets: a fire, shelters of leaves and at least
    /// five goblins, one of them a white archer. What one of them notices the whole camp knows.
    /// </summary>
    public static class GoblinCamp
    {
        // Around the fire, from the camp's facing: degrees, metres.
        private static readonly (float angle, float radius)[] Shelters = { (150f, 6.6f), (-140f, 6.4f) };
        private static readonly (float angle, float radius)[] Seats = { (62f, 2.5f), (-70f, 2.6f), (178f, 2.7f) };
        private static readonly (float angle, float radius)[] Stakes = { (105f, 10.5f), (-98f, 10.5f), (38f, 11.5f), (-38f, 11.5f) };

        private static Vector2 Around(CampSite site, float angle, float radius)
        {
            var a = (site.Yaw + angle) * Mathf.Deg2Rad;
            return new Vector2(site.U + Mathf.Sin(a) * radius, site.V + Mathf.Cos(a) * radius);
        }

        /// <summary>Before the ground is shaded and the grass grows: trodden earth under the camp.</summary>
        internal static void Prepare(RegionWorld world)
        {
            foreach (var site in GoblinCampSites.Of(world.Data.id))
            {
                world.AddContact(site.U, site.V, 3.4f, 0.75f);
                foreach (var (angle, radius) in Shelters)
                {
                    var at = Around(site, angle, radius);
                    world.AddContact(at.x, at.y, 2.2f, 0.8f);
                }

                foreach (var member in site.Members)
                {
                    var at = Around(site, member.Angle, member.Radius);
                    world.AddContact(at.x, at.y, 1.2f, 0.35f);
                }
            }
        }

        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Player == null) return;
            var group = GoblinCampSites.GroupsAfter(world.Data.id);
            foreach (var site in GoblinCampSites.Of(world.Data.id))
            {
                group++;
                var camp = new GameObject(site.Id).transform;
                camp.SetParent(root, false);
                camp.position = world.WorldAt(site.U, site.V);
                Furnish(world, site, camp);
                foreach (var member in site.Members)
                {
                    var at = Around(site, member.Angle, member.Radius);
                    // Most look at the fire, the archer and the ones by the entrance look out.
                    var outward = member.Weapon == WeaponClass.Bow || member.Radius > 4.1f;
                    var goblin = Spawn(camp, world.WorldAt(at.x, at.y, 0.05f), site.Yaw + member.Angle + (outward ? 0f : 180f), world.Player.transform,
                        world.Player.World.Promote(member.Tier), member.WeaponTier, member.Weapon);
                    goblin.Group = group;
                    KeepAshore(world, goblin);
                    var ground = site.Ground;
                    goblin.Way = (from, to) =>
                    {
                        var origin = world.Origin;
                        var next = ground.Next(new Zeldexile.Domain.Regions.P2(from.x - origin.x, from.z - origin.z), new Zeldexile.Domain.Regions.P2(to.x - origin.x, to.z - origin.z));
                        return new Vector3(next.u + origin.x, from.y, next.v + origin.z);
                    };
                }
            }
        }

        /// <summary>
        /// By the sea a creature that walks gives up where the water passes its belt, instead of following a swimmer along
        /// the bed. One that was thrown in deeper may always walk out.
        /// </summary>
        internal static void KeepAshore(RegionWorld world, EnemyBrain brain)
        {
            if (world.Data.lake == null || !world.Data.lake.sea) return;
            bool Stands(Vector3 p)
            {
                float u = p.x - world.Origin.x, v = p.z - world.Origin.z;
                return !world.Field.Contains(u, v) || FlamirubuSites.CanStand(world.Field.Nearest(u, v));
            }

            var body = brain.transform;
            brain.Footing = p => Stands(p) || !Stands(body.position);
        }

        private static void Furnish(RegionWorld world, CampSite site, Transform camp)
        {
            Transform Put(string name, Mesh mesh, float angle, float radius, float turn)
            {
                var at = Around(site, angle, radius);
                return GoblinCampProps.Stand(name, mesh, camp, world.WorldAt(at.x, at.y, -0.02f), site.Yaw + angle + 180f + turn);
            }

            var fire = new GameObject("Fogueira dos goblins").transform;
            fire.SetParent(camp, false);
            fire.position = world.WorldAt(site.U, site.V, -0.02f);
            CampfireLook.Build(fire, null, world);
            var ring = fire.gameObject.AddComponent<CapsuleCollider>();
            ring.radius = 0.55f;
            ring.height = 1.2f;
            ring.center = Vector3.up * 0.2f;

            foreach (var (angle, radius) in Shelters)
                GoblinCampProps.Block(Put("Abrigo de folhas", GoblinCampProps.Shelter, angle, radius, angle > 0f ? -10f : 8f),
                    new Vector3(0f, 0.6f, -0.55f), new Vector3(2.4f, 1.2f, 0.5f));
            foreach (var (angle, radius) in Seats)
                GoblinCampProps.Block(Put("Tronco de sentar", GoblinCampProps.Seat, angle, radius, 6f), new Vector3(0f, 0.14f, 0f), new Vector3(1.5f, 0.32f, 0.34f));
            foreach (var (angle, radius) in Stakes)
                // The points look outwards.
                GoblinCampProps.Block(Put("Estacas afiadas", GoblinCampProps.Stakes, angle, radius, 0f), new Vector3(0f, 0.45f, -0.12f), new Vector3(1.7f, 0.9f, 0.3f));
            GoblinCampProps.Block(Put("Alvo de palha", GoblinCampProps.Target, -172f, 9.2f, 0f), new Vector3(0f, 0.75f, -0.08f), new Vector3(0.85f, 1.5f, 0.4f));
            GoblinCampProps.Block(Put("Mastro dos ouriços", GoblinCampProps.Totem, 22f, 7.4f, 180f), new Vector3(0f, 0.9f, 0f), new Vector3(0.16f, 1.8f, 0.16f));
            Put("Cesto de castanhas", GoblinCampProps.Basket, 118f, 4.6f, 0f);
        }

        /// <summary>A goblin with its body, brain and weapon, standing at <paramref name="position"/>.</summary>
        public static EnemyBrain Spawn(Transform parent, Vector3 position, float yaw, Transform target, EnemyTier tier, int weaponTier = 0,
            WeaponClass weapon = WeaponClass.OneHanded)
        {
            var go = new GameObject(weapon == WeaponClass.Bow ? EnemyStats.ArcherName(EnemyFamily.Goblin, tier) : EnemyStats.DisplayName(EnemyFamily.Goblin, tier));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.3f;
            controller.radius = 0.36f;
            controller.center = new Vector3(0f, 0.66f, 0f);
            controller.skinWidth = 0.02f;
            controller.stepOffset = 0.35f;
            // At a very high frame rate a walking step is shorter than the default minimum and would be ignored.
            controller.minMoveDistance = 0f;
            var brain = go.AddComponent<EnemyBrain>();
            var actor = GoblinActor.Build(brain);
            brain.Target = target;
            var carried = WeaponCatalog.ForTier(weapon, Mathf.Max(weaponTier, EnemyStats.WeaponTierOf(tier)));
            brain.Setup(EnemyFamily.Goblin, tier, new WeaponInstance(carried));
            if (actor != null) actor.Dye(tier, brain.IsArcher);
            return brain;
        }
    }
}
