using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// What grows and lies behind the beaches of the south, made with the wood, fronds and crowns of the other trees: the
    /// guriri (a palm that keeps its trunk under the sand), the glossy shrubs of the dune, dry fronds fallen from the
    /// coconut palms and the trunks the sea brings back, bare and bleached.
    /// </summary>
    public static partial class StylizedTree
    {
        /// <summary>Models of the coast by name, with the usual suffixes for the versions; null when it is not one of them.</summary>
        private static Mesh Coastal(string family, int variant, Level level, string name)
        {
            switch (family)
            {
                case "arbusto_praia": return Crowned(DuneShrub(variant), level, name);
                case "guriri": return Guriri(variant, level, name);
                case "palma_seca": return DryFrond(variant, level, name);
                case "madeira_do_mar": return Driftwood(variant, level, name);
                default: return null;
            }
        }

        /// <summary>Clusia and sea grape (variants 0..2): low cushions of large glossy leaves, lighter than the bushes of the woods; one flowers.</summary>
        private static CrownSpec DuneShrub(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            return new CrownSpec
            {
                Seed = 1700 + variant * 7,
                TrunkHeight = 0f,
                CrownRadius = new[] { 1.0f, 1.45f, 1.2f }[variant],
                Squash = new[] { 0.62f, 0.46f, 0.56f }[variant],
                Lean = 0.12f,
                Ring = new[] { 4, 6, 5 }[variant],
                Reach = 0.6f, LobeSize = 0.46f, Core = 0.62f, TuftSize = 0.62f, Tops = 1 + variant % 2, Hangs = 0,
                Limbs = false, Trunk = false,
                Fruit = variant == 2 ? "petal" : null, FruitCount = 18, FruitSize = 0.1f, Petal = Rgb(0.98f, 0.86f, 0.90f),
                Dark = Rgb(0.10f, 0.30f, 0.19f), Mid = Rgb(0.27f, 0.51f, 0.25f), Light = Rgb(0.56f, 0.73f, 0.37f)
            };
        }

        /// <summary>Guriri (variants 0..1): stiff silvery fronds straight out of the sand, the old ones lying on it.</summary>
        private static Mesh Guriri(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(6400 + variant * 89);
            var b = new Builder();
            var g = new Greens(Rgb(0.15f, 0.31f, 0.19f), Rgb(0.35f, 0.52f, 0.28f), Rgb(0.66f, 0.76f, 0.46f));
            var old = new Greens(Rgb(0.36f, 0.27f, 0.14f), Rgb(0.60f, 0.48f, 0.26f), Rgb(0.80f, 0.69f, 0.42f));
            var count = new[] { 13, 17 }[variant];
            var spin = Range(rng, 0f, 6.28f);
            var heart = Vector3.up * 0.35f;
            for (var i = 0; i < count; i++)
            {
                var k = (i + 0.5f) / count;
                var az = spin + i * 2.39996f;
                var rise = Mathf.Lerp(1.38f, 0.42f, Mathf.Pow(k, 0.8f)) + Range(rng, -0.12f, 0.12f);
                var droop = Mathf.Lerp(0.55f, 1.0f, k) + Range(rng, -0.15f, 0.2f);
                var length = new[] { 1.35f, 1.75f }[variant] * Mathf.Lerp(0.8f, 1f, Mathf.Sin(k * 2.6f)) * Range(rng, 0.88f, 1.1f);
                var roll = (float)rng.NextDouble();
                var dry = i >= count - 2;
                if (!Kept(level, i)) continue;
                var outward = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                Frond(b, level, outward * (0.03f + 0.09f * k) - Vector3.up * 0.05f, outward, dry ? 0.3f : rise, dry ? 0.5f : droop, length, length * 0.34f, 0.62f,
                    roll > 0.5f ? FineFrond : CocoB, dry ? old : g, heart, 0.36f + 0.2f * (1f - k), roll);
            }

            return Finish(b, name);
        }

        /// <summary>A frond a coconut palm let go of (variants 0..1): brown, flat on the sand, with the broad foot that held it.</summary>
        private static Mesh DryFrond(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var b = new Builder();
            var g = variant == 0
                ? new Greens(Rgb(0.34f, 0.22f, 0.12f), Rgb(0.60f, 0.43f, 0.24f), Rgb(0.80f, 0.64f, 0.38f))
                : new Greens(Rgb(0.34f, 0.31f, 0.13f), Rgb(0.58f, 0.52f, 0.24f), Rgb(0.76f, 0.72f, 0.38f));
            var length = new[] { 2.9f, 2.4f }[variant];
            var foot = new Vector3(0f, 0.07f, -length * 0.5f);
            Frond(b, level, foot, Vector3.forward, 0.10f, 0.22f, length, length * 0.36f, 0.16f, variant == 0 ? CocoA : CocoB, g, Vector3.down * 2f, 0.52f, 0.3f + variant * 0.4f);
            if (level <= Level.Mid)
                Wood(b, Stem(level, 5, 4, 0f, 0f, 0f, 0f).Through(foot - Vector3.forward * 0.5f + Vector3.down * 0.02f, 0.085f)
                    .Through(foot - Vector3.forward * 0.22f, 0.05f).Through(foot + Vector3.forward * 0.4f, 0.024f), Rgb(0.56f, 0.42f, 0.26f), Rgb(0.66f, 0.51f, 0.32f));
            Rest(b);
            return Finish(b, name);
        }

        /// <summary>Driftwood (variants 0..2): a trunk with the stubs of its limbs, a fork, the root of a drowned tree.</summary>
        private static Mesh Driftwood(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            var rng = new System.Random(6600 + variant * 97);
            var b = new Builder();
            Color low = Rgb(0.60f, 0.55f, 0.47f), high = Rgb(0.80f, 0.755f, 0.665f);
            Timber Piece(int sides, int rings) => new Timber
            {
                Sides = level <= Level.Near ? sides : level == Level.Mid ? Mathf.Max(5, sides / 2) : 4, Rings = level <= Level.Near ? rings : level == Level.Mid ? Mathf.Max(3, rings / 2) : 3,
                Knots = level <= Level.Mid ? 0.16f : 0f, SwayTo = 0f
            };

            void Arm(Vector3 from, Vector3 to, float bow, float thick)
            {
                var middle = Vector3.Lerp(from, to, 0.5f) + new Vector3(Range(rng, -bow, bow), Range(rng, 0f, bow), Range(rng, -bow, bow));
                Wood(b, Piece(7, 7).Through(from, thick).Through(middle, thick * 0.72f).Through(to, thick * 0.2f), low, high);
            }

            switch (variant)
            {
                case 0:
                    Wood(b, Piece(11, 16).Through(new Vector3(-2.3f, 0.17f, 0.12f), 0.27f).Through(new Vector3(-1.9f, 0.15f, 0.06f), 0.19f)
                        .Through(new Vector3(-0.4f, 0.13f, -0.10f), 0.165f).Through(new Vector3(1.1f, 0.16f, 0.12f), 0.13f).Through(new Vector3(2.4f, 0.24f, 0.42f), 0.05f), low, high);
                    for (var i = 0; i < 6; i++)
                    {
                        var a = i * 1.05f + 0.3f;
                        Arm(new Vector3(-2.15f, 0.19f, 0.1f), new Vector3(-2.55f - Range(rng, 0f, 0.35f), 0.2f + Mathf.Sin(a) * 0.55f, 0.1f + Mathf.Cos(a) * 0.62f), 0.1f, 0.1f);
                    }
                    Arm(new Vector3(-0.2f, 0.18f, -0.1f), new Vector3(0.45f, 0.72f, -0.55f), 0.08f, 0.075f);
                    Arm(new Vector3(0.9f, 0.18f, 0.1f), new Vector3(1.6f, 0.52f, -0.42f), 0.08f, 0.06f);
                    break;
                case 1:
                    Wood(b, Piece(9, 11).Through(new Vector3(-1.35f, 0.10f, 0f), 0.13f).Through(new Vector3(-0.5f, 0.09f, 0.10f), 0.115f)
                        .Through(new Vector3(0.35f, 0.10f, -0.02f), 0.10f).Through(new Vector3(1.0f, 0.20f, -0.34f), 0.06f).Through(new Vector3(1.55f, 0.42f, -0.46f), 0.018f), low, high);
                    Arm(new Vector3(0.25f, 0.10f, 0f), new Vector3(1.25f, 0.16f, 0.62f), 0.1f, 0.075f);
                    Arm(new Vector3(-0.6f, 0.12f, 0.08f), new Vector3(-0.25f, 0.42f, 0.5f), 0.05f, 0.045f);
                    break;
                default:
                    // Roots wound around each other, standing on their tips.
                    for (var i = 0; i < 9; i++)
                    {
                        var a = i * 2.39996f;
                        var ray = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var side = new Vector3(-ray.z, 0f, ray.x);
                        var reach = Range(rng, 0.7f, 1.25f);
                        Wood(b, Piece(7, 9).Through(new Vector3(0f, 0.34f, 0f) + ray * 0.05f, 0.15f).Through(ray * (reach * 0.35f) + Vector3.up * Range(rng, 0.35f, 0.62f) + side * Range(rng, -0.2f, 0.2f), 0.095f)
                            .Through(ray * (reach * 0.72f) + Vector3.up * Range(rng, 0.12f, 0.5f) + side * Range(rng, -0.3f, 0.3f), 0.06f)
                            .Through(ray * reach + Vector3.up * (i % 3 == 0 ? Range(rng, 0.5f, 0.85f) : Range(rng, -0.05f, 0.1f)), 0.014f), low, high);
                    }
                    Wood(b, Piece(9, 7).Through(new Vector3(-0.1f, 0.3f, 0f), 0.2f).Through(new Vector3(0.5f, 0.36f, 0.1f), 0.17f).Through(new Vector3(1.0f, 0.34f, 0.24f), 0.14f), low, high);
                    break;
            }

            // Sun and salt: no bark, long pale and grey fibres along the grain, a damp foot. The pattern of living wood stays off.
            for (var i = 0; i < b.Vertices.Count; i++)
            {
                var p = b.Vertices[i];
                var fibre = Noise(new Vector3(p.x * 1.3f, p.y * 13f, p.z * 13f)) - 0.5f;
                var c = b.Colors[i] * (1f + fibre * 0.34f) * Mathf.Lerp(0.72f, 1.03f, Mathf.Clamp01(p.y * 3.2f + 0.35f));
                b.Colors[i] = new Color(c.r, c.g, c.b, 0f);
            }

            Rest(b);
            return Finish(b, name);
        }

        /// <summary>What lies on the ground: the wind does not move it, and its wood carries no bark.</summary>
        private static void Rest(Builder b)
        {
            for (var i = 0; i < b.Vertices.Count; i++)
            {
                var c = b.Colors[i];
                b.Colors[i] = new Color(c.r, c.g, c.b, 0f);
                if (b.Marks[i].y > -2.5f) continue;
                b.Marks[i] = Vector2.zero;
                b.Paint[i] = Vector4.zero;
                var center = b.Centers[i];
                b.Centers[i] = new Vector4(center.x, center.y, center.z, 2f);
            }
        }

        /// <summary>Which way a coconut palm model leans, in degrees around the vertical at yaw 0.</summary>
        internal static float LeanOf(int variant)
        {
            var a = Range(new System.Random(5200 + variant * 61), 0f, 6.28f);
            return Mathf.Atan2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Rad2Deg;
        }
    }
}
