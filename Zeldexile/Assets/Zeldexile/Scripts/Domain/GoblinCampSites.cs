using System.Collections.Generic;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Domain
{
    /// <summary>One creature of a camp: where it stands around the fire and what it carries.</summary>
    public readonly struct CampMember
    {
        /// <summary>Degrees around the fire, from the camp's own facing.</summary>
        public readonly float Angle;
        public readonly float Radius;
        public readonly WeaponClass Weapon;
        public readonly int WeaponTier;
        public readonly EnemyTier Tier;

        public CampMember(float angle, float radius, WeaponClass weapon, int weaponTier = 0, EnemyTier tier = EnemyTier.Red)
        {
            Angle = angle; Radius = radius; Weapon = weapon; WeaponTier = weaponTier; Tier = tier;
        }
    }

    /// <summary>A camp of goblins: at least five of them, and at least one is an archer.</summary>
    public sealed class CampSite
    {
        /// <summary>Ground kept free of trees and rocks.</summary>
        public const float Clearing = 12f;

        public string Id;
        public float U, V;
        /// <summary>Where the open side of the camp looks, in degrees from north.</summary>
        public float Yaw;
        public CampMember[] Members;
        /// <summary>The rock around it.</summary>
        public CampGround Ground;
    }

    public static class GoblinCampSites
    {
        private const WeaponClass Club = WeaponClass.OneHanded, Bow = WeaponClass.Bow, Spear = WeaponClass.Spear;

        private static readonly CampSite[] Valley =
        {
            // Beside the trail out of the entrance: the first fight of the game, five beginners.
            new CampSite
            {
                Id = "acampamento_da_entrada", U = 475f, V = 205f, Yaw = 170f,
                // A pit among the rocks: a wall all around and one mouth, towards the road.
                Ground = new CampGround { Shape = CampShape.Bowl, Height = 9.2f, Outer = 31f, GateHalf = 4.2f, GateEnd = 27f },
                Members = new[]
                {
                    new CampMember(20f, 4.2f, Club), new CampMember(-35f, 3.6f, Club), new CampMember(95f, 3.4f, Club),
                    new CampMember(-110f, 3.8f, Club, 1), new CampMember(70f, 6.6f, Bow, 1)
                }
            },
            // The flower meadow below the ancient tree.
            new CampSite
            {
                Id = "acampamento_do_prado", U = 445f, V = 375f, Yaw = 230f,
                // On top of a rock that looks over the whole meadow: cliffs on every side and one ramp.
                Ground = new CampGround { Shape = CampShape.Mound, Height = 6.5f, Outer = 22f, GateHalf = 3.6f, GateEnd = 38f },
                Members = new[]
                {
                    new CampMember(15f, 4.4f, Club), new CampMember(-45f, 3.8f, Club, 1), new CampMember(80f, 3.4f, Club),
                    new CampMember(-100f, 4f, Club), new CampMember(0f, 6.6f, Spear, 1), new CampMember(-72f, 6.6f, Bow, 1)
                }
            },
            // On the way to the western woods, led by a blue one.
            new CampSite
            {
                Id = "acampamento_do_bosque", U = 170f, V = 335f, Yaw = 45f,
                // The bottom of a blind canyon: high walls and a long way in, watched by the Bugios.
                Ground = new CampGround { Shape = CampShape.Bowl, Height = 12f, Outer = 40f, GateHalf = 4.8f, GateEnd = 36f, Raise = 1.5f },
                Members = new[]
                {
                    new CampMember(0f, 3.2f, Club, 2, EnemyTier.Blue), new CampMember(40f, 4.6f, Club, 1), new CampMember(-40f, 4.4f, Club, 1),
                    new CampMember(100f, 3.6f, Spear, 1), new CampMember(-105f, 3.8f, Club), new CampMember(70f, 6.6f, Bow, 1),
                    new CampMember(-72f, 6.6f, Bow, 1)
                }
            }
        };

        // Mata da Juçara: easy beside the road out of the gorge, hard over the eastern beach.
        private static readonly CampSite[] South =
        {
            // A pit in the closed woods west of the road, the first one below the range.
            new CampSite
            {
                Id = "acampamento_da_descida", U = 367f, V = 1223f, Yaw = 126f,
                Ground = new CampGround { Shape = CampShape.Bowl, Height = 8.6f, Outer = 31f, GateHalf = 4.2f, GateEnd = 28f },
                Members = new[]
                {
                    new CampMember(0f, 3.2f, Club, 1, EnemyTier.Blue), new CampMember(42f, 4.5f, Club, 1), new CampMember(-40f, 4.4f, Club),
                    new CampMember(-108f, 3.7f, Club, 1), new CampMember(72f, 6.6f, Bow, 1)
                }
            },
            // A rock in the middle of the woods, over the road that comes back from the river.
            new CampSite
            {
                Id = "acampamento_da_varzea", U = 616f, V = 562f, Yaw = 299f,
                Ground = new CampGround { Shape = CampShape.Mound, Height = 6.8f, Outer = 22f, GateHalf = 3.6f, GateEnd = 38f },
                Members = new[]
                {
                    new CampMember(15f, 4.4f, Club, 2, EnemyTier.Blue), new CampMember(-45f, 3.8f, Club, 2, EnemyTier.Blue), new CampMember(80f, 3.4f, Club, 1),
                    new CampMember(-100f, 4f, Club, 1), new CampMember(0f, 6.6f, Spear, 2, EnemyTier.Blue), new CampMember(-72f, 6.6f, Bow, 1, EnemyTier.Blue)
                }
            },
            // The top of the last hill before the eastern beach: the hardest one, with a black chief and two archers.
            new CampSite
            {
                Id = "acampamento_da_lombada", U = 780f, V = 540f, Yaw = 350f,
                Ground = new CampGround { Shape = CampShape.Bowl, Height = 9.5f, Outer = 33f, GateHalf = 4.4f, GateEnd = 30f, Raise = 1f },
                Members = new[]
                {
                    new CampMember(0f, 3.2f, Club, 3, EnemyTier.Black), new CampMember(40f, 4.6f, Club, 2, EnemyTier.Blue), new CampMember(-40f, 4.4f, Club, 2, EnemyTier.Blue),
                    new CampMember(100f, 3.6f, Spear, 2, EnemyTier.Blue), new CampMember(70f, 6.6f, Bow, 2, EnemyTier.Blue), new CampMember(-72f, 6.6f, Bow, 2, EnemyTier.Blue)
                }
            }
        };

        private static readonly CampSite[] None = new CampSite[0];

        static GoblinCampSites()
        {
            foreach (var list in new[] { Valley, South })
            foreach (var site in list)
            {
                site.Ground.U = site.U;
                site.Ground.V = site.V;
                site.Ground.Yaw = site.Yaw;
            }
        }

        public static IReadOnlyList<CampSite> Of(string region) => region == "vale_inicial" ? Valley : region == RegionIds.South ? South : None;

        /// <summary>The camps of a region call each other by the numbers after this one (see EnemyBrain.Group), never used by another region.</summary>
        public static int GroupsAfter(string region) => region == RegionIds.South ? 19 : 0;
    }
}
