using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    public static partial class StylizedTree
    {
        /// <summary>Where everything in a crowned tree goes. Built from the seed alone, so every level agrees.</summary>
        private sealed class Layout
        {
            public CrownSpec Spec;
            public Vector3 Top, Crown, Radii, Bend;
            public float Turn;
            public readonly List<Lobe> Lobes = new List<Lobe>();
            /// <summary>The trunk as it was built, for what grows on it.</summary>
            public Timber Stem;
            /// <summary>Lobes before this index are the main masses; the rest are the shelves of the ring.</summary>
            public int Large;
        }

        private static Layout Plan(CrownSpec spec)
        {
            var rng = new System.Random(spec.Seed);
            var crownRadius = spec.CrownRadius;
            var crownHeight = crownRadius * spec.Squash;
            var lean = new Vector3(Range(rng, -spec.Lean, spec.Lean), 0f, Range(rng, -spec.Lean, spec.Lean));
            var plan = new Layout { Spec = spec, Top = new Vector3(lean.x, spec.TrunkHeight, lean.z) };
            var crown = plan.Crown = plan.Top + Vector3.up * crownHeight * 0.85f;
            plan.Radii = new Vector3(crownRadius, crownHeight, crownRadius);
            var lobes = plan.Lobes;

            // A core, a ring of side masses at different heights, a few on top and some hanging lower.
            lobes.Add(new Lobe { Center = crown, Radii = plan.Radii * spec.Core });
            var ring = spec.Ring;
            var turn = plan.Turn = Range(rng, 0f, Mathf.PI * 2f);
            for (var i = 0; i < ring; i++)
            {
                var a = turn + i * Mathf.PI * 2f / ring + Range(rng, -0.25f, 0.25f);
                var reach = crownRadius * Range(rng, spec.Reach - 0.10f, spec.Reach + 0.10f);
                var r = crownRadius * Range(rng, spec.LobeSize - 0.07f, spec.LobeSize + 0.06f);
                var level = (i % 2 == 0 ? -0.24f : 0.12f) + Range(rng, -0.14f, 0.14f);
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * reach, crownHeight * level, Mathf.Sin(a) * reach),
                    Radii = new Vector3(r * Range(rng, 0.94f, 1.12f), r * Range(rng, 0.66f, 0.84f), r)
                });
            }

            for (var i = 0; i < spec.Tops; i++)
            {
                var a = turn + 0.6f + i * Mathf.PI * 2f / spec.Tops;
                var r = crownRadius * Range(rng, 0.36f, 0.46f);
                var off = spec.Tops > 1 ? crownRadius * Range(rng, 0.17f, 0.36f) : 0f;
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * off, crownHeight * Range(rng, 0.40f, 0.64f), Mathf.Sin(a) * off),
                    Radii = new Vector3(r, r * 0.78f, r * 0.92f)
                });
            }

            for (var i = 0; i < spec.Hangs; i++)
            {
                var a = turn + 1.9f + i * Mathf.PI * 2f / Mathf.Max(1, spec.Hangs);
                var r = crownRadius * Range(rng, 0.26f, 0.32f);
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * crownRadius * 0.62f, -crownHeight * 0.46f, Mathf.Sin(a) * crownRadius * 0.62f),
                    Radii = new Vector3(r, r * 0.66f, r)
                });
            }

            plan.Large = lobes.Count;
            // Smaller masses on the margins of the ring break its round edge.
            for (var i = 1; i <= ring; i++)
            {
                var host = lobes[i];
                var outwards = Vector3.ProjectOnPlane(host.Center - crown, Vector3.up).normalized;
                var side = Vector3.Cross(outwards, Vector3.up);
                var offset = outwards * 0.72f + side * (i % 2 == 0 ? 0.46f : -0.5f) + Vector3.up * Range(rng, -0.55f, 0.35f);
                lobes.Add(new Lobe
                {
                    Center = host.Center + Vector3.Scale(host.Radii, offset),
                    Radii = host.Radii * Range(rng, 0.50f, 0.64f)
                });
            }

            if (spec.BloomShare > 0f)
            {
                var pick = new System.Random(spec.Seed + 911);
                foreach (var lobe in lobes)
                {
                    // The masses in the light flower first; the low ones keep their leaves longer.
                    var high = Mathf.InverseLerp(-0.5f, 0.5f, (lobe.Center.y - crown.y) / crownHeight);
                    lobe.Bloom = pick.NextDouble() < spec.BloomShare * Mathf.Lerp(0.55f, 1.45f, high);
                }
            }

            if (spec.Weep > 0f)
            {
                for (var i = 1; i <= ring; i++)
                {
                    var host = lobes[i];
                    var outwards = Vector3.ProjectOnPlane(host.Center - crown, Vector3.up).normalized;
                    var fall = Mathf.Min(crownRadius * spec.Weep * Range(rng, 0.8f, 1.05f), host.Center.y - 0.5f);
                    lobes.Add(new Lobe
                    {
                        Center = host.Center + outwards * host.Radii.x * 0.45f - Vector3.up * fall * 0.5f,
                        Radii = new Vector3(host.Radii.x * 0.66f, fall * 0.6f, host.Radii.z * 0.66f), Drape = true
                    });
                }
            }

            plan.Bend = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * spec.TrunkRadius * 0.6f;
            foreach (var lobe in lobes) Surface(lobe);
            return plan;
        }

        // The uneven skin of a mass on a coarse sphere: fruit rests on it and the dark core follows it.
        private static void Surface(Lobe lobe)
        {
            var sphere = UnitSphere(1);
            lobe.Surface = new Vector3[sphere.Vertices.Count];
            for (var k = 0; k < sphere.Vertices.Count; k++)
                lobe.Surface[k] = lobe.Center + Vector3.Scale(sphere.Vertices[k], lobe.Radii) * Bump(lobe, sphere.Vertices[k]);
        }

        private static float Bump(Lobe lobe, Vector3 dir)
        {
            var raw = lobe.Center + Vector3.Scale(dir, lobe.Radii);
            return 1f + (Noise(raw * 0.61f) - 0.5f) * 0.26f + (Noise(raw * 1.31f + Vector3.one * 7.1f) - 0.5f) * 0.18f;
        }

        private static Mesh Crowned(CrownSpec spec, Level level, string name)
        {
            var plan = Plan(spec);
            var b = new Builder();
            if (spec.Trunk) Skeleton(b, plan, level);
            if (spec.Bare) return Finish(b, name);
            if (spec.Berries > 0 && level <= Level.Near) Berries(b, plan, level);
            if (level <= Level.Mid)
            {
                Core(b, plan, level);
                Tufts(b, plan, level);
                if (spec.Weep > 0f) Curtains(b, plan, level);
            }
            else if (spec.Blobs) Blobs(b, plan, level);
            else Hull(b, plan, level);
            if (spec.Fruit != null && level != Level.Horizon)
                AddFruit(b, new System.Random(spec.Seed + 77), plan, level);
            return Finish(b, name);
        }

        /// <summary>The trunk runs on into the crown; limbs leave it at different heights, arch and fork.</summary>
        private static void Skeleton(Builder b, Layout plan, Level level)
        {
            var spec = plan.Spec;
            var low = spec.BarkLow ?? NaturePalette.Slot("barkdark");
            var high = spec.BarkHigh ?? NaturePalette.Slot("bark");
            float h = spec.TrunkHeight, r = spec.TrunkRadius, height = plan.Radii.y;
            var top = plan.Top;
            // A crooked trunk leaves its line to one side and comes back from the other.
            var kink = new Vector3(Mathf.Cos(plan.Turn + 1.3f), 0f, Mathf.Sin(plan.Turn + 1.3f)) * spec.Crook;
            if (level >= Level.Far)
            {
                var far = new Timber { Sides = level == Level.Far ? 5 : 3, Rings = level == Level.Far ? 3 : 1, Knots = 0f }
                    .Through(Vector3.down * 0.3f, r * 1.45f).Through(top * 0.5f + plan.Bend + kink * 0.5f, r * 0.9f)
                    // Bare wood shows all of its height; under leaves the end is hidden anyway.
                    .Through(spec.Bare ? plan.Crown + Vector3.up * height * 0.35f : top + Vector3.up * height * 0.3f, r * (spec.Bare ? 0.2f : 0.5f));
                Wood(b, far, low, high);
                if (level == Level.Horizon || !spec.Limbs) return;
                for (var i = 1; i <= spec.Ring; i += spec.Bare ? 1 : 2)
                    Wood(b, new Timber { Sides = 3, Rings = 1, Knots = 0f }
                        .Through(top * 0.82f, r * 0.45f).Through(plan.Lobes[i].Center, r * 0.16f), high, high);
                return;
            }

            var near = level <= Level.Near;
            var trunk = new Timber
            {
                Sides = level == Level.Close ? 20 : near ? 14 : 8, Rings = near ? 16 : 7, Flare = spec.Flare - 0.75f, FlareHeight = Mathf.Min(h * 0.5f, r * 3.2f),
                Toes = spec.Toes > 0 ? spec.Toes : r > 0.35f ? 6 : 4, Turn = plan.Turn, SwayTo = 0.35f, ShadeTo = spec.Bare ? 1f : 0.55f
            };
            plan.Stem = trunk;
            trunk.Through(Vector3.down * Mathf.Max(0.3f, r * 0.9f), r * 1.12f)
                .Through(plan.Bend * 0.25f + Vector3.up * h * 0.14f, r * 1.04f)
                .Through(top * 0.45f + plan.Bend + kink, r * 0.90f)
                .Through(top * 0.78f + plan.Bend * 0.35f - kink * 0.6f, r * 0.80f)
                .Through(top - plan.Bend * 0.3f + Vector3.up * height * 0.10f, r * 0.58f)
                .Through(Vector3.Lerp(top, plan.Crown, 0.75f) + plan.Bend * 0.5f, r * 0.34f)
                .Through(plan.Crown + Vector3.up * height * 0.35f, r * 0.10f);
            Wood(b, trunk, low, high);
            if (!spec.Limbs) return;

            var rng = new System.Random(spec.Seed + 311);
            for (var i = 1; i <= spec.Ring; i++)
            {
                var lobe = plan.Lobes[i];
                var end = lobe.Center;
                // Lower masses are carried by lower limbs.
                var rise = Mathf.InverseLerp(-0.4f, 0.3f, (end.y - plan.Crown.y) / height);
                var leave = Mathf.Lerp(spec.LimbFrom, spec.LimbTo, Mathf.Clamp01(rise * 0.8f + Range(rng, -0.05f, 0.2f)));
                var start = Along(trunk.Points, leave);
                var flat = Vector3.ProjectOnPlane(end - start, Vector3.up);
                var span = (end - start).magnitude;
                var side = Vector3.Cross(flat.normalized, Vector3.up) * Range(rng, -0.13f, 0.13f) * span;
                // Out first, then up into the light: an arch, with a slight crook.
                var elbow = start + flat * 0.30f + Vector3.up * ((end.y - start.y) * 0.20f + span * 0.06f) + side;
                var wrist = start + flat * 0.68f + Vector3.up * ((end.y - start.y) * 0.62f) - side * 0.6f;
                var tip = end + Vector3.up * lobe.Radii.y * 0.25f;
                var thick = r * Range(rng, 0.40f, 0.54f);
                var limb = new Timber { Sides = level == Level.Close ? 9 : near ? 7 : 5, Rings = near ? 11 : 4, Knots = 0.08f, Turn = i * 1.7f, SwayFrom = 0.15f, SwayTo = 0.7f, ShadeTo = 0.5f }
                    .Through(start - flat.normalized * r * 0.25f - Vector3.up * r * 0.5f, thick * 1.35f)
                    .Through(Vector3.Lerp(start, elbow, 0.45f), thick)
                    .Through(elbow, thick * 0.86f).Through(wrist, thick * 0.55f).Through(tip, thick * 0.14f);
                Wood(b, limb, high * 0.92f, high);

                // Each limb forks to its outer mass and, near by, into two twigs inside its own.
                var shelf = plan.Lobes[plan.Large + i - 1];
                var fork = Along(limb.Points, 0.56f);
                Wood(b, new Timber { Sides = near ? 6 : 3, Rings = near ? 6 : 2, Knots = 0.07f, Turn = i, SwayFrom = 0.35f, SwayTo = 0.8f, ShadeTo = 0.5f }
                    .Through(Along(limb.Points, 0.50f), thick * 0.46f).Through(Vector3.Lerp(fork, shelf.Center, 0.45f) - Vector3.up * span * 0.05f, thick * 0.34f)
                    .Through(shelf.Center, thick * 0.10f), high * 0.92f, high);
                if (!near) continue;
                for (var j = 0; j < 2; j++)
                {
                    var from = Along(limb.Points, 0.62f + j * 0.17f);
                    var a = Mathf.Atan2(flat.z, flat.x) + (j == 0 ? 0.9f : -0.8f) + Range(rng, -0.3f, 0.3f);
                    var to = end + new Vector3(Mathf.Cos(a) * lobe.Radii.x, lobe.Radii.y * Range(rng, -0.15f, 0.6f), Mathf.Sin(a) * lobe.Radii.z) * 0.72f;
                    Wood(b, new Timber { Sides = 5, Rings = 4, Knots = 0f, SwayFrom = 0.5f, SwayTo = 0.9f, ShadeTo = 0.6f }
                        .Through(from, thick * 0.30f).Through(Vector3.Lerp(from, to, 0.5f) - Vector3.up * span * 0.04f, thick * 0.20f)
                        .Through(to, thick * 0.05f), high * 0.9f, high);
                }

                if (!spec.Bare) continue;
                // A dead tree is its twigs: with no leaf to hide them, each limb ends in a broom of them.
                var brush = new System.Random(spec.Seed + 977 + i * 13);
                for (var j = 0; j < 5; j++)
                {
                    var from = Along(limb.Points, 0.42f + j * 0.11f);
                    var a = Mathf.Atan2(flat.z, flat.x) + (j % 2 == 0 ? -1f : 1f) * Range(brush, 0.5f, 1.3f);
                    var reach = span * Range(brush, 0.22f, 0.38f);
                    var to = from + new Vector3(Mathf.Cos(a), Range(brush, 0.25f, 0.9f), Mathf.Sin(a)).normalized * reach;
                    if (level != Level.Close && j > 1) continue;
                    Wood(b, new Timber { Sides = level == Level.Close ? 5 : 3, Rings = 3, Knots = 0f, SwayFrom = 0.5f, SwayTo = 0.9f }
                        .Through(from, thick * 0.22f).Through(Vector3.Lerp(from, to, 0.5f) + Vector3.up * reach * 0.06f, thick * 0.13f)
                        .Through(to, thick * 0.03f), high * 0.9f, high);
                }
            }
        }

        /// <summary>How light a point of the crown is painted: tops and rims bright, undersides and folds deep.</summary>
        private static float Exposure(Layout plan, Lobe lobe, Vector3 p, Vector3 own, out Vector3 whole)
        {
            var d = p - plan.Crown;
            var radial = new Vector3(d.x / plan.Radii.x, d.y / plan.Radii.y, d.z / plan.Radii.z);
            whole = radial.normalized;
            var depth = radial.magnitude;
            return 0.50f + radial.y * 0.23f + own.y * 0.21f + (Mathf.Min(depth, 1.1f) - 0.78f) * 0.5f
                + (Noise(p * 1.31f + Vector3.one * 7.1f) - 0.5f) * 0.16f + (Noise(lobe.Center * 2.8f) - 0.5f) * 0.22f;
        }

        // A dark heart inside each mass: it closes the crown behind the leaves, so few layers of them look dense.
        private static void Core(Builder b, Layout plan, Level level)
        {
            var lobes = plan.Lobes;
            var sphere = UnitSphere(level <= Level.Near ? 1 : 0);
            var center = new Vector4(plan.Crown.x, plan.Crown.y, plan.Crown.z, 1f);
            var index = new int[sphere.Vertices.Count];
            var inside = new uint[sphere.Vertices.Count];
            foreach (var lobe in lobes)
            {
                if (lobe.Drape) continue;
                var dark = lobe.Bloom ? plan.Spec.BloomDark : plan.Spec.Dark;
                var mid = lobe.Bloom ? plan.Spec.BloomMid : plan.Spec.Mid;
                var heart = lobe.Bloom ? new Vector4(center.x, center.y, center.z, OwnColour) : center;
                for (var k = 0; k < sphere.Vertices.Count; k++)
                {
                    var p = Vector3.Lerp(lobe.Center, lobe.Surface[k], sphere.Vertices[k].y < 0f ? 0.58f : 0.70f);
                    inside[k] = 0;
                    for (var i = 0; i < lobes.Count && i < 32; i++)
                        if (lobes[i] != lobe && !lobes[i].Drape && RadiusSquared(p, lobes[i]) < 0.42f) inside[k] |= 1u << i;
                    var own = Gradient(sphere.Vertices[k], lobe.Radii);
                    var light = Mathf.Clamp01(Exposure(plan, lobe, p, own, out var whole) * 0.62f - 0.12f);
                    var c = Shade(dark * 0.85f, Color.Lerp(dark, mid, 0.22f), mid, light);
                    index[k] = b.Add(p, Vector3.Lerp(own, whole, 0.5f).normalized, c, heart, new Vector2(light, -1f), new Vector4(0.62f * plan.Spec.HeartScale / plan.Spec.TuftSize, 0f, 0f, -2f));
                }

                for (var t = 0; t < sphere.Triangles.Count; t += 3)
                {
                    int i0 = sphere.Triangles[t], i1 = sphere.Triangles[t + 1], i2 = sphere.Triangles[t + 2];
                    // Only drop a face when one other mass encloses all of it.
                    if ((inside[i0] & inside[i1] & inside[i2]) != 0) continue;
                    b.Tri(index[i0], index[i1], index[i2], lobe.Center);
                }
            }
        }

        private static Vector3 Gradient(Vector3 unit, Vector3 radii) =>
            new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;

        private struct Spray
        {
            public Vector3 At, Facing, Grow, Normal;
            public float Size, Light, Roll, Order;
            public bool Bloom;
        }

        /// <summary>In TEXCOORD1.w: this part keeps its own colour, whatever the tint of the grove (flowers).</summary>
        internal const float OwnColour = 2f;

        /// <summary>
        /// Painted sprays over every mass: they lie like shingles, tips lifted and crossing each other, so no single
        /// card can be read. Close trees add a second layer of half-size sprays to the same first one, which is why
        /// the step between both is not seen. Outer sprays come first in the mesh: they hide the inner ones from the
        /// pixel shader.
        /// </summary>
        private static void Tufts(Builder b, Layout plan, Level level)
        {
            var sprays = new List<Spray>();
            Layer(sprays, plan, level <= Level.Near ? 1f : 1.5f, level <= Level.Near ? 3.5f : 2.5f, level <= Level.Near ? 0 : 5000, 0f);
            if (level == Level.Close) Layer(sprays, plan, 0.56f, 2.1f, 9000, 0.07f);
            sprays.Sort((x, y) => y.Order.CompareTo(x.Order));
            foreach (var s in sprays) Tuft(b, plan, s, level <= Level.Near);
        }

        private static void Layer(List<Spray> sprays, Layout plan, float scale, float cover, int salt, float lift)
        {
            var spec = plan.Spec;
            var size = spec.TuftSize * scale;
            for (var l = 0; l < plan.Lobes.Count; l++)
            {
                var lobe = plan.Lobes[l];
                if (lobe.Drape) continue;
                var rng = new System.Random(spec.Seed * 31 + l + salt);
                var e = lobe.Radii;
                const float q = 1.6f;
                var area = 4f * Mathf.PI * Mathf.Pow((Mathf.Pow(e.x * e.y, q) + Mathf.Pow(e.x * e.z, q) + Mathf.Pow(e.y * e.z, q)) / 3f, 1f / q);
                var count = Mathf.Max(5, Mathf.RoundToInt(area * cover / (size * size)));
                var spin = Range(rng, 0f, 6.28f);
                for (var i = 0; i < count; i++)
                {
                    var y = 1f - 2f * (i + 0.5f) / count;
                    var a = spin + i * 2.39996f;
                    var ry = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                    var dir = new Vector3(Mathf.Cos(a) * ry, y, Mathf.Sin(a) * ry);
                    var p = lobe.Center + Vector3.Scale(dir, e) * (Bump(lobe, dir) * Range(rng, 0.84f, 1.06f) + lift);
                    if (Hidden(p, lobe, plan.Lobes, out var fold)) continue;
                    var own = Gradient(dir, e);
                    var light = Exposure(plan, lobe, p, own, out var whole) - fold * 0.20f + Range(rng, -0.045f, 0.045f);
                    var jitter = new Vector3(Range(rng, -1f, 1f), Range(rng, -0.8f, 0.8f), Range(rng, -1f, 1f));
                    // Along the surface and away from the trunk: up on the crown, hanging over its rim.
                    var along = Vector3.ProjectOnPlane(whole * 0.5f + Vector3.up * Mathf.Lerp(-0.35f, 0.75f, own.y * 0.5f + 0.5f) + jitter * 1.5f, own);
                    if (along.sqrMagnitude < 0.01f) along = Vector3.ProjectOnPlane(Vector3.right, own);
                    along.Normalize();
                    // Tips stand off the mass, some almost upright: they fray the outline with real leaves.
                    var grow = (along + own * (i % 6 == 5 ? Range(rng, 0.6f, 1.1f) : Range(rng, 0.05f, 0.42f))).normalized;
                    var facing = Vector3.ProjectOnPlane(own + jitter * 0.30f, grow).normalized;
                    sprays.Add(new Spray
                    {
                        At = p, Facing = facing, Grow = grow, Normal = (Vector3.Lerp(own, whole, 0.45f) + jitter * 0.04f).normalized,
                        Size = size * Range(rng, 0.80f, 1.2f), Light = light, Roll = (float)rng.NextDouble(),
                        Order = (p + grow * size * 0.3f - plan.Crown).sqrMagnitude, Bloom = lobe.Bloom
                    });
                }
            }
        }

        // Buried in a neighbour, or (fold) how close to the crease between two masses.
        private static bool Hidden(Vector3 p, Lobe self, List<Lobe> all, out float fold)
        {
            fold = 0f;
            foreach (var other in all)
            {
                if (other == self || other.Drape) continue;
                var d = RadiusSquared(p, other);
                if (d < 0.74f) return true;
                fold = Mathf.Max(fold, 1f - Mathf.InverseLerp(0.74f, 1.5f, d));
            }
            return false;
        }

        private static void Tuft(Builder b, Layout plan, Spray s, bool near)
        {
            var spec = plan.Spec;
            // Mirrored or not, one of two paintings: four different sprays for every species.
            var across = Vector3.Cross(s.Facing, s.Grow) * (s.Roll > 0.5f ? 1f : -1f);
            var painting = spec.Paintings > 1 && Mathf.Repeat(s.Roll * 4f, 1f) > 0.5f ? 1f : 0f;
            var rows = near ? 2 : 1;
            const float margin = 0.015f;
            var center = new Vector4(s.At.x, s.At.y, s.At.z, s.Bloom ? OwnColour : 0f);
            var cell = s.Bloom ? spec.BloomTuft : spec.Tuft;
            Color dark = s.Bloom ? spec.BloomDark : spec.Dark, mid = s.Bloom ? spec.BloomMid : spec.Mid, bright = s.Bloom ? spec.BloomLight : spec.Light;
            // 1 + roll for leaves, 2 + roll for flowers: the shader lights petals in their own hue.
            var kind = (s.Bloom ? 2f : 1f) + s.Roll * 0.99f;
            var start = b.Vertices.Count;
            for (var j = 0; j <= rows; j++)
            for (var i = 0; i < 2; i++)
            {
                float u = i, v = j / (float)rows;
                // The stem starts inside the mass, the middle arches out and the tip falls back.
                var bulge = near ? (j == 1 ? 0.07f : j == 2 ? -0.06f : -0.04f) : 0f;
                var offset = (across * (u - 0.5f) + s.Grow * (v - 0.42f) + s.Facing * bulge) * s.Size;
                var exposure = Mathf.Clamp01(s.Light + (v - 0.5f) * 0.26f);
                b.Add(s.At + offset, (s.Normal + offset / s.Size * 0.18f).normalized, Shade(dark, mid, bright, exposure), center,
                    new Vector2(exposure, -1f), new Vector4((cell.x * 2f + painting + Mathf.Lerp(margin, 1f - margin, u)) * spec.Cells.x,
                        (cell.y + Mathf.Lerp(margin, 1f - margin, v)) * spec.Cells.y, 0.25f + 0.75f * v, kind));
            }

            for (var j = 0; j < rows; j++)
            {
                var k = start + j * 2;
                b.Triangles.Add(k); b.Triangles.Add(k + 2); b.Triangles.Add(k + 1);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 2); b.Triangles.Add(k + 3);
            }
        }

        /// <summary>Far crowns: one closed skin drawn over all the masses, with nothing hidden inside.</summary>
        private static void Hull(Builder b, Layout plan, Level level)
        {
            var spec = plan.Spec;
            int segments = level == Level.Far ? 16 : 7, rings = level == Level.Far ? 9 : 4;
            var swell = -spec.TuftSize * 0.03f;
            var heart = plan.Crown - Vector3.up * plan.Radii.y * 0.1f;
            var points = new List<Vector3>();
            var lobes = new List<Lobe>();
            void Reach(Vector3 dir)
            {
                var best = 0f;
                var owner = plan.Lobes[0];
                foreach (var lobe in plan.Lobes)
                {
                    var r = new Vector3(1f / lobe.Radii.x, 1f / lobe.Radii.y, 1f / lobe.Radii.z);
                    var o = Vector3.Scale(heart - lobe.Center, r);
                    var d = Vector3.Scale(dir, r);
                    float qa = d.sqrMagnitude, qb = Vector3.Dot(o, d), qc = o.sqrMagnitude - 1f;
                    var root = qb * qb - qa * qc;
                    if (root < 0f) continue;
                    var t = (-qb + Mathf.Sqrt(root)) / qa;
                    if (t <= best) continue;
                    best = t;
                    owner = lobe;
                }
                // Uneven steps stand for the tufts that fray the outline up close.
                points.Add(heart + dir * ((best + swell) * (1f + (Noise(dir * 5.3f + plan.Crown) - 0.5f) * 0.10f)));
                lobes.Add(owner);
            }

            Reach(Vector3.up);
            for (var j = 1; j < rings; j++)
            for (var i = 0; i < segments; i++)
            {
                var polar = Mathf.PI * j / rings;
                var a = plan.Turn + (i + (j % 2) * 0.5f) * Mathf.PI * 2f / segments;
                Reach(new Vector3(Mathf.Cos(a) * Mathf.Sin(polar), Mathf.Cos(polar), Mathf.Sin(a) * Mathf.Sin(polar)));
            }
            Reach(Vector3.down);

            var center = new Vector4(plan.Crown.x, plan.Crown.y, plan.Crown.z, 1f);
            // The warmth that light adds through the tufts of the near versions.
            var sunlit = new Color(1.14f, 1.06f, 0.82f, 1f);
            var start = b.Vertices.Count;
            for (var k = 0; k < points.Count; k++)
            {
                var lobe = lobes[k];
                var local = points[k] - lobe.Center;
                var own = Gradient(new Vector3(local.x / lobe.Radii.x, local.y / lobe.Radii.y, local.z / lobe.Radii.z), lobe.Radii);
                // Stronger steps than up close, where the gaps between tufts draw the shade.
                var light = Mathf.Clamp01((Exposure(plan, lobe, points[k], own, out var whole) - 0.5f) * 1.3f + 0.5f);
                var tone = lobe.Bloom ? Shade(spec.BloomDark, spec.BloomMid, spec.BloomLight, light) : Shade(spec.Dark, spec.Mid, spec.Light, light) * sunlit;
                b.Add(points[k], Vector3.Lerp(own, whole, 0.5f).normalized, tone, lobe.Bloom ? new Vector4(center.x, center.y, center.z, OwnColour) : center, new Vector2(light, -1f));
            }

            var last = start + points.Count - 1;
            for (var i = 0; i < segments; i++)
            {
                var n = (i + 1) % segments;
                b.Tri(start, start + 1 + i, start + 1 + n, heart);
                var foot = start + 1 + (rings - 2) * segments;
                b.Tri(last, foot + i, foot + n, heart);
                for (var j = 0; j < rings - 2; j++)
                {
                    int r0 = start + 1 + j * segments, r1 = r0 + segments;
                    // Every other ring is turned half a step: alternate the diagonal to match.
                    if (j % 2 == 0)
                    {
                        b.Tri(r0 + i, r1 + i, r1 + n, heart);
                        b.Tri(r0 + i, r1 + n, r0 + n, heart);
                    }
                    else
                    {
                        b.Tri(r0 + i, r1 + i, r0 + n, heart);
                        b.Tri(r0 + n, r1 + i, r1 + n, heart);
                    }
                }
            }
        }
    }
}
