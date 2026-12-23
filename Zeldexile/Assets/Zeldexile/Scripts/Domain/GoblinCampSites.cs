using System.Collections.Generic;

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
                Members = new[]
                {
                    new CampMember(0f, 3.2f, Club, 2, EnemyTier.Blue), new CampMember(40f, 4.6f, Club, 1), new CampMember(-40f, 4.4f, Club, 1),
                    new CampMember(100f, 3.6f, Spear, 1), new CampMember(-105f, 3.8f, Club), new CampMember(70f, 6.6f, Bow, 1),
                    new CampMember(-72f, 6.6f, Bow, 1)
                }
            }
        };

        private static readonly CampSite[] None = new CampSite[0];

        public static IReadOnlyList<CampSite> Of(string region) => region == "vale_inicial" ? Valley : None;
    }
}
