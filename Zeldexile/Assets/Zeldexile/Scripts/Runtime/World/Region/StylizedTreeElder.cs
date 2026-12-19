using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The ancient tree of the meadow: an araucaria some 66 m tall. Its wood is one mesh that follows the hill it stands
    /// on (a thick trunk whose bark folds suggest an old man's face, roots that leave the soil, limbs raised like
    /// candelabra). Its foliage is a few round heads of leafy ropes, repeated at the tip of every limb, so each head
    /// steps down in detail by its own distance.
    /// </summary>
    public static partial class StylizedTree
    {
        public const string Head = "ramada_";
        public const int HeadVariants = 3;

        /// <summary>Where a head of foliage stands, in the tree's space: the foot of the head, where its limb arrives.</summary>
        public readonly struct HeadSpot
        {
            public readonly Vector3 Foot;
            public readonly float Scale, Yaw;
            public readonly int Variant;

            public HeadSpot(Vector3 foot, float scale, float yaw, int variant)
            {
                Foot = foot;
                Scale = scale;
                Yaw = yaw;
                Variant = variant;
            }
        }

        private sealed class Bough
        {
            public float Leave, Thick;
            public readonly List<HeadSpot> Heads = new List<HeadSpot>();
        }

        private const float ElderFoot = 4.1f;
        /// <summary>Height of the eyes and size of the face: metres across half of it, and from eyes to hairline.</summary>
        private const float FaceHeight = 11.6f, FaceHalf = 3.35f, FaceRise = 4.5f, FaceDepth = 1.25f;

        private static readonly Vector2[] ElderGirth =
        {
            new Vector2(-4f, 5.0f), new Vector2(0f, 4.6f), new Vector2(5f, 4.2f), new Vector2(11f, 4.0f), new Vector2(17f, 3.6f),
            new Vector2(25f, 2.9f), new Vector2(34f, 2.4f), new Vector2(42f, 1.9f), new Vector2(50f, 1.3f), new Vector2(57f, 0.7f), new Vector2(61f, 0.3f)
        };

        private static float ElderRadius(float y)
        {
            for (var i = 1; i < ElderGirth.Length; i++)
                if (y <= ElderGirth[i].x)
                    return Mathf.Lerp(ElderGirth[i - 1].y, ElderGirth[i].y, Mathf.InverseLerp(ElderGirth[i - 1].x, ElderGirth[i].x, y));
            return ElderGirth[ElderGirth.Length - 1].y;
        }

        private static Vector3 ElderSpine(float y)
        {
            var bend = Mathf.Max(0f, y - 16f);
            return new Vector3(Mathf.Sin(bend * 0.085f) * 0.9f, y, Mathf.Sin(bend * 0.06f + 0.8f) * 0.7f - Mathf.Sin(0.8f) * 0.7f);
        }

        // ---------------------------------------------------------------- crown

        // Whorls of limbs, each wider and lower than the one above: the flat parasol of an old araucaria.
        private static List<Bough> Boughs()
        {
            var rng = new System.Random(977);
            var boughs = new List<Bough>();
            void Whorl(int limbs, float reach, float foot, float leave, float thick, float scale, int tips, float turn)
            {
                for (var i = 0; i < limbs; i++)
                {
                    var bough = new Bough { Leave = leave + Range(rng, -1.8f, 1.8f), Thick = thick * Range(rng, 0.85f, 1.15f) };
                    var a = turn + (i + Range(rng, -0.16f, 0.16f)) * Mathf.PI * 2f / limbs;
                    for (var j = 0; j < tips; j++)
                    {
                        var aj = a + (tips == 1 ? 0f : (j - (tips - 1) * 0.5f) * Mathf.PI * 2f / (limbs * tips) * 1.04f);
                        var r = reach * Range(rng, 0.90f, 1.06f);
                        bough.Heads.Add(new HeadSpot(new Vector3(Mathf.Cos(aj) * r, foot + Range(rng, -1.5f, 1.5f), Mathf.Sin(aj) * r),
                            scale * Range(rng, 0.86f, 1.12f), Range(rng, 0f, 360f), rng.Next(HeadVariants)));
                    }
                    boughs.Add(bough);
                }
            }

            Whorl(11, 33.5f, 48.0f, 35.5f, 0.92f, 1.10f, 2, 0.2f);
            Whorl(9, 25.5f, 52.5f, 40.5f, 0.80f, 1.12f, 2, 0.5f);
            Whorl(11, 16.5f, 56.0f, 45.5f, 0.62f, 1.12f, 1, 0.1f);
            Whorl(6, 8.2f, 58.4f, 51f, 0.48f, 1.10f, 1, 0.4f);
            // A few low limbs kept from its youth, below the parasol.
            Whorl(5, 16f, 40.0f, 31.5f, 0.46f, 0.66f, 1, 0.9f);
            var top = new Bough { Leave = 58f, Thick = 0.4f };
            top.Heads.Add(new HeadSpot(ElderSpine(60f), 1.15f, 40f, 0));
            boughs.Add(top);
            return boughs;
        }

        /// <summary>Every head of the tree's foliage.</summary>
        public static List<HeadSpot> ElderHeads()
        {
            var all = new List<HeadSpot>();
            foreach (var bough in Boughs()) all.AddRange(bough.Heads);
            return all;
        }

        private static CrownSpec HeadSpec(int variant) => new CrownSpec
        {
            Seed = 2400 + variant * 37, CrownRadius = 5.2f, Squash = 0.66f, Ring = 6, Trunk = false, Limbs = false,
            TuftSize = 2.5f, Tuft = Vector2.zero, Cells = new Vector2(0.5f, 1f), Stand = 0.55f, HeartScale = 2.2f,
            Fruit = "cone", FruitCount = new[] { 4, 2, 3 }[variant], FruitSize = 0.27f,
            Dark = Leaf("leafdark", 0.72f, 0.86f, 0.92f), Mid = Leaf("leaf", 0.74f, 0.82f, 0.80f), Light = Leaf("leaflight", 0.86f, 0.94f, 0.86f)
        };

        // One head: a dome with a lumpy rim, flat below, where the limb comes in.
        private static Layout HeadPlan(CrownSpec spec)
        {
            var rng = new System.Random(spec.Seed);
            var plan = new Layout { Spec = spec, Crown = new Vector3(0f, 2.4f, 0f), Radii = new Vector3(5f, 3.5f, 5f), Turn = Range(rng, 0f, 6.28f) };
            void Mass(float a, float reach, float y, float r, float flat)
            {
                var lobe = new Lobe { Center = new Vector3(Mathf.Cos(a) * reach, y, Mathf.Sin(a) * reach), Radii = new Vector3(r, r * flat, r * Range(rng, 0.9f, 1.1f)) };
                Surface(lobe);
                plan.Lobes.Add(lobe);
            }

            Mass(0f, 0f, 2.1f, 3.3f, 0.66f);
            for (var i = 0; i < spec.Ring; i++)
                Mass(plan.Turn + (i + Range(rng, -0.2f, 0.2f)) * Mathf.PI * 2f / spec.Ring, Range(rng, 2.6f, 3.2f), Range(rng, 1.5f, 2.4f), Range(rng, 1.6f, 2.0f), 0.80f);
            for (var i = 0; i < 3; i++)
                Mass(plan.Turn + 0.5f + i * 2.09f, Range(rng, 1.0f, 1.6f), Range(rng, 3.1f, 3.8f), Range(rng, 1.7f, 2.0f), 0.82f);
            plan.Large = plan.Lobes.Count;
            return plan;
        }

        // ---------------------------------------------------------------- wood

        private static float Bell(float x) => Mathf.Exp(-x * x);

        /// <summary>
        /// The face in the bark, as metres the surface stands out (+) or sinks (-). x runs across the face (1 = its edge),
        /// y up it (0 = the eyes). Closed eyes under a heavy brow, a long nose, and a beard that runs down into the roots.
        /// </summary>
        private static float ElderFace(float x, float y)
        {
            // Nothing this old is symmetrical.
            x += 0.05f * Mathf.Sin(y * 2.3f + 0.6f);
            var side = Mathf.Abs(x);
            var tilt = y + x * 0.05f;
            var d = 0f;

            // Sockets, the swollen closed lids in them and the line where they meet.
            d -= 1.30f * Bell((side - 0.43f) / 0.28f) * Bell((tilt - 0.01f) / 0.19f);
            d += 0.95f * Bell((side - 0.43f) / 0.19f) * Bell((tilt + 0.035f) / 0.100f);
            d -= 0.50f * Bell((tilt + 0.075f - 1.1f * (side - 0.43f) * (side - 0.43f)) / 0.030f) * Bell((side - 0.43f) / 0.21f);
            // Bags under them.
            d += 0.20f * Bell((tilt + 0.235f - 0.5f * (side - 0.43f) * (side - 0.43f)) / 0.045f) * Bell((side - 0.42f) / 0.20f);

            // Brow: two thick ridges that drop toward the temples, knotted over the nose.
            var brow = 0.275f - 0.42f * (side - 0.28f) * (side - 0.28f) - 0.06f * side;
            d += 0.95f * Bell((tilt - brow) / 0.10f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.20f, side)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.62f, 1.02f, side));
            d -= 0.30f * Bell(x / 0.045f) * Bell((y - 0.33f) / 0.13f);

            // Nose: widens and rises downward, then ends in a round tip with its wings.
            var down = Mathf.InverseLerp(0.24f, -0.46f, y);
            if (y > -0.60f && y < 0.30f)
            {
                var end = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.60f, -0.47f, y));
                d += Mathf.Lerp(0.35f, 1.35f, down) * Bell(x / Mathf.Lerp(0.085f, 0.155f, down)) * end * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.16f, y));
            }
            d += 0.42f * Bell(x / 0.14f) * Bell((y + 0.44f) / 0.085f);
            d += 0.50f * Bell((side - 0.19f) / 0.085f) * Bell((y + 0.46f) / 0.075f);

            // Cheekbones, and the fold from the nose to the corner of the mouth.
            d += 0.60f * Bell((side - 0.60f) / 0.22f) * Bell((y + 0.36f + 0.2f * (side - 0.6f)) / 0.15f);
            d -= 0.40f * Bell((side - 0.86f) / 0.16f) * Bell((y + 0.66f) / 0.22f);

            // Moustache: two falls of bark from under the nose, in strands.
            var fall = -0.70f - 0.55f * side * side - 0.10f * side;
            var strands = Mathf.Sin((side * 0.55f - y) * 34f + x * 5f);
            d += (0.62f + 0.12f * strands) * Bell((y - fall) / 0.105f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.00f, 0.10f, side)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.52f, 0.86f, side));
            // Mouth: a dark hollow under it, and the lower lip.
            d -= 0.95f * Bell(x / 0.23f) * Bell((y + 0.885f) / 0.062f);
            d += 0.30f * Bell(x / 0.20f) * Bell((y + 1.00f) / 0.055f);

            // Beard: long strands, narrowing, that end among the roots.
            if (y < -0.85f)
            {
                var wide = Mathf.Lerp(0.80f, 0.42f, Mathf.InverseLerp(-0.95f, -2.5f, y));
                var body = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(wide * 0.62f, wide, side)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.95f, -1.25f, y));
                var lock_ = Mathf.Sin(x * 17f + Mathf.Sin(y * 2.1f) * 1.4f + Mathf.Sin(y * 5.3f + x * 4f) * 0.5f);
                d += body * (0.70f + 0.24f * lock_);
            }

            // Wrinkles of the forehead, and the temples behind them.
            if (y > 0.3f)
                for (var i = 0; i < 4; i++)
                {
                    var line = 0.52f + i * 0.17f + 0.05f * Mathf.Cos(x * 4.2f + i) - 0.10f * x * x;
                    d -= (0.26f - i * 0.035f) * Bell((y - line) / 0.030f) * Bell(x / (0.62f - i * 0.05f));
                    d += 0.12f * Bell((y - line - 0.075f) / 0.05f) * Bell(x / 0.6f);
                }
            return d;
        }

        /// <summary>The trunk: deep flutes that turn slowly as they climb, spread toes, and the face on one side.</summary>
        private static void ElderTrunk(Builder b, Level level, float faceAngle)
        {
            var near = level <= Level.Near;
            int sides = near ? 132 : level == Level.Mid ? 60 : 16;
            int low = near ? 150 : level == Level.Mid ? 44 : 9, high = near ? 26 : level == Level.Mid ? 14 : 6;
            int rings = low + high;
            const float waist = 17f;
            var grid = new Vector3[rings + 1, sides + 1];
            var depth = new float[rings + 1, sides + 1];
            var level_ = new float[rings + 1];
            var turn = new float[sides + 1];
            for (var s = 0; s <= sides; s++)
            {
                // Twice as many columns on the face as on the back.
                var t = (s / (float)sides * 2f - 1f) * Mathf.PI;
                turn[s] = t - 0.52f * Mathf.Sin(t);
            }

            for (var i = 0; i <= rings; i++)
            {
                var y = level_[i] = i <= low ? Mathf.Lerp(-4f, waist, i / (float)low) : Mathf.Lerp(waist, 61f, (i - low) / (float)high);
                var core = ElderSpine(y);
                var radius = ElderRadius(y);
                var foot = Mathf.Clamp01(1f - Mathf.Max(0f, y) / 6.5f);
                foot *= foot;
                for (var s = 0; s <= sides; s++)
                {
                    var f = turn[s % sides];
                    var a = faceAngle + f;
                    float fx = f * ElderFoot / FaceHalf, fy = (y - FaceHeight) / FaceRise;
                    var inFace = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.80f, 1.25f, Mathf.Abs(fx))) *
                        Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(1.05f, 1.45f, fy)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2.75f, -2.2f, fy));
                    // Sinews of bark: ridges of a slow noise around the trunk.
                    var twist = f + y * 0.018f;
                    var n = new Vector3(Mathf.Cos(twist) * 3.4f, y * 0.11f, Mathf.Sin(twist) * 3.4f);
                    var sinew = 1f - Mathf.Abs(Noise(n) * 2f - 1f) * 1.6f;
                    var fine = 1f - Mathf.Abs(Noise(new Vector3(n.x * 2.6f + 9f, y * 0.22f, n.z * 2.6f)) * 2f - 1f) * 1.6f;
                    var d = (sinew * 0.13f + fine * 0.045f) * radius * Mathf.Lerp(1f, 0.28f, inFace);
                    if (inFace > 0f) d += ElderFace(fx, fy) * inFace * FaceDepth;
                    if (foot > 0f)
                    {
                        var ridge = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(f * ElderRoots), 1.5f);
                        d += foot * (0.9f + 2.3f * ridge);
                    }
                    depth[i, s] = d;
                    grid[i, s] = core + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius + d);
                }
            }

            Color dark = NaturePalette.Slot("barkdark"), light = NaturePalette.Slot("bark");
            var center = new Vector4(0f, 20f, 0f, 1f);
            var start = b.Vertices.Count;
            const int around = 13;
            for (var i = 0; i <= rings; i++)
            for (var s = 0; s <= sides; s++)
            {
                int k = s % sides, up = Mathf.Min(rings, i + 1), below = Mathf.Max(0, i - 1);
                var n = Vector3.Cross(grid[i, (k + 1) % sides] - grid[i, (k + sides - 1) % sides], grid[up, k] - grid[below, k]).normalized;
                if (Vector3.Dot(n, grid[i, k] - ElderSpine(level_[i])) < 0f) n = -n;
                // What lies lower than its surroundings keeps the shade: folds, sockets, the mouth.
                int step = Mathf.Max(1, sides / 24), lift = Mathf.Max(1, low / 18);
                var about = (depth[i, (k + step) % sides] + depth[i, (k + sides - step) % sides] + depth[Mathf.Min(rings, i + lift), k] + depth[Mathf.Max(0, i - lift), k]) * 0.25f;
                var relief = depth[i, k] - about;
                var shade = Mathf.Clamp(0.96f + relief * (relief < 0f ? 1.15f : 0.65f), 0.24f, 1.30f) * Mathf.Lerp(1f, 0.62f, Mathf.InverseLerp(30f, 58f, level_[i]));
                var c = Color.Lerp(dark, light, Mathf.Clamp01(0.35f + level_[i] * 0.03f + (depth[i, k] - about) * 0.5f)) * shade;
                c.a = Mathf.InverseLerp(24f, 61f, level_[i]) * 0.2f;
                b.Add(grid[i, s], n, c, center, new Vector2(0.5f, -3f), new Vector4((turn[s] / (Mathf.PI * 2f) + 0.5f) * around, level_[i] * 0.24f, shade, -1f));
            }

            for (var i = 0; i < rings; i++)
            for (var s = 0; s < sides; s++)
            {
                var a0 = start + i * (sides + 1) + s;
                var b0 = a0 + sides + 1;
                var axis = (ElderSpine(level_[i]) + ElderSpine(level_[i + 1])) * 0.5f;
                b.Tri(a0, b0, a0 + 1, axis);
                b.Tri(a0 + 1, b0, b0 + 1, axis);
            }
        }

        private const int ElderRoots = 9;

        /// <summary>Roots as thick as trees: they leave the toes of the trunk, rise out of the soil, dive and come back.</summary>
        private static void ElderRootwork(Builder b, Level level, float faceAngle, Func<float, float, float> ground)
        {
            var near = level <= Level.Near;
            Color low = NaturePalette.Slot("barkdark"), high = NaturePalette.Slot("bark") * 0.9f;
            var rng = new System.Random(411);
            for (var i = 0; i < ElderRoots; i++)
            {
                var a = faceAngle + i * Mathf.PI * 2f / ElderRoots;
                var reach = Range(rng, 20f, 29f);
                var curl = Range(rng, -0.42f, 0.42f);
                // The one under the face stays short, so whoever comes up the path can walk to it.
                if (i == 0) reach = 13f;
                var arch = i == 2 || i == 5 || i == 7 ? Range(rng, 2.3f, 2.8f) : Range(rng, 0.35f, 0.9f);
                Vector3 At(float t, float lift, float off = 0f)
                {
                    var r = Mathf.Lerp(3.4f, reach, t);
                    var turned = a + curl * t * t + Mathf.Sin(t * 7f + i * 2f) * 0.07f * t + off;
                    float x = Mathf.Cos(turned) * r, z = Mathf.Sin(turned) * r;
                    return new Vector3(x, ground(x, z) + lift, z);
                }

                var main = new Timber { Sides = near ? 12 : 6, Rings = near ? 44 : 16, Knots = 0.15f, Turn = i * 3.1f, SwayTo = 0f }
                    .Through(At(0f, 3.4f), 1.55f).Through(At(0.14f, 1.7f), 1.35f).Through(At(0.28f, 0.62f), 1.05f)
                    .Through(At(0.37f, Mathf.Lerp(0.5f, arch, 0.72f)), 0.90f).Through(At(0.46f, arch), 0.80f).Through(At(0.55f, Mathf.Lerp(0.15f, arch, 0.66f)), 0.72f).Through(At(0.64f, 0.10f), 0.64f).Through(At(0.76f, 0.42f), 0.46f)
                    .Through(At(0.90f, -0.10f), 0.30f).Through(At(1f, -0.75f), 0.12f);
                Wood(b, main, low, high);
                if (level >= Level.Far) continue;
                for (var j = 0; j < 2; j++)
                {
                    var t = 0.30f + j * 0.28f;
                    var off = (j == 0 ? 0.34f : -0.30f) * (i % 2 == 0 ? 1f : -1f);
                    Wood(b, new Timber { Sides = near ? 8 : 5, Rings = near ? 16 : 7, Knots = 0.14f, Turn = i + j * 2.3f, SwayTo = 0f }
                        .Through(Along(main.Points, (t - 0.02f) * 0.97f), 0.62f - j * 0.2f).Through(At(t + 0.14f, 0.50f, off * 0.45f), 0.52f - j * 0.16f)
                        .Through(At(t + 0.28f, 0.05f, off * 0.85f), 0.38f - j * 0.12f).Through(At(t + 0.36f, 0.30f, off), 0.24f - j * 0.06f)
                        .Through(At(t + 0.46f, -0.5f, off * 1.15f), 0.08f), low, high);
                }
            }
        }

        /// <summary>The wood of the ancient tree. ground: height of the soil around it, in the tree's own space.</summary>
        internal static Mesh ElderWood(int step, float faceAngle, Func<float, float, float> ground)
        {
            var level = step == 0 ? Level.Near : step == 1 ? Level.Mid : Level.Far;
            var near = level <= Level.Near;
            var b = new Builder();
            ElderTrunk(b, level, faceAngle);
            ElderRootwork(b, level, faceAngle, ground);
            Color low = NaturePalette.Slot("bark") * 0.86f, high = NaturePalette.Slot("bark") * 1.04f;
            var rng = new System.Random(733);
            foreach (var bough in Boughs())
            {
                var mean = Vector3.zero;
                foreach (var head in bough.Heads) mean += head.Foot / bough.Heads.Count;
                var flat = new Vector3(mean.x, 0f, mean.z);
                if (flat.magnitude < 2f) continue;
                var spine = ElderSpine(bough.Leave);
                var dir = flat.normalized;
                var rise = mean.y - bough.Leave;
                var span = flat.magnitude;
                var bow = Vector3.Cross(dir, Vector3.up) * Range(rng, -0.06f, 0.06f) * span;
                Vector3 On(float t, float lift) => new Vector3(spine.x, 0f, spine.z) * (1f - t) + flat * t + Vector3.up * (bough.Leave + rise * lift);
                // Out almost level, sagging with its own weight, then up to the light: the arm of a candelabrum.
                var fork = On(0.66f, 0.30f) + bow;
                var limb = new Timber { Sides = near ? 10 : level == Level.Mid ? 6 : 3, Rings = near ? 15 : level == Level.Mid ? 7 : 3, Knots = 0.10f, Turn = bough.Leave, SwayTo = 0.10f }
                    .Through(spine - dir * 0.2f + Vector3.up * 0.5f, bough.Thick * 1.5f)
                    .Through(On(0.12f, -0.02f), bough.Thick * 1.1f).Through(On(0.36f, 0.00f) + bow * 0.8f, bough.Thick * 0.86f)
                    .Through(fork, bough.Thick * 0.62f);
                Wood(b, limb, low, high);
                for (var j = 0; j < bough.Heads.Count; j++)
                {
                    var foot = bough.Heads[j].Foot;
                    var scale = bough.Heads[j].Scale;
                    var elbow = Vector3.Lerp(fork, foot, 0.55f) + (foot - fork).normalized * 0.4f - Vector3.up * (foot.y - fork.y) * 0.22f;
                    var arm = new Timber { Sides = near ? 8 : level == Level.Mid ? 5 : 3, Rings = near ? 9 : level == Level.Mid ? 4 : 2, Knots = 0.09f, Turn = j, SwayFrom = 0.10f, SwayTo = 0.22f }
                        .Through(Along(limb.Points, 0.86f), bough.Thick * 0.60f).Through(elbow, bough.Thick * 0.44f)
                        .Through(foot + Vector3.up * 1.2f * scale, bough.Thick * 0.22f);
                    Wood(b, arm, low, high);
                    if (!near) continue;
                    // Inside the head the arm opens into fingers that carry its masses.
                    for (var f = 0; f < 5; f++)
                    {
                        var a = f * 1.257f + bough.Leave + j;
                        var to = foot + new Vector3(Mathf.Cos(a) * 2.9f, Range(rng, 1.2f, 2.3f), Mathf.Sin(a) * 2.9f) * scale;
                        var from = Along(arm.Points, 0.72f);
                        Wood(b, new Timber { Sides = 5, Rings = 4, Knots = 0f, SwayFrom = 0.18f, SwayTo = 0.3f }
                            .Through(from, bough.Thick * 0.26f).Through(Vector3.Lerp(from, to, 0.6f) - Vector3.up * 0.5f * scale, bough.Thick * 0.17f)
                            .Through(to, 0.05f), low, high);
                    }
                }
            }
            // -1.2 tells the shader this is the great bark: a slower turn from light to shade, and moss up to a man's height.
            for (var i = 0; i < b.Paint.Count; i++)
            {
                var paint = b.Paint[i];
                paint.w = -1.2f;
                b.Paint[i] = paint;
            }
            return Finish(b, "arvore_ancia_" + step);
        }
    }
}
