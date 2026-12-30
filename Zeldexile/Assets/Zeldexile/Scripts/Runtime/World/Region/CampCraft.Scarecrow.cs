using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>What a scarecrow swings by: the post in the ground, the stuffed trunk, and all that hangs from it.</summary>
    internal enum ScarecrowJoint { Post, Trunk, Skirt, Head, Hat, LeftArm, RightArm, LeftHand, RightHand }

    /// <summary>One shape of a scarecrow, in metres from its foot, and the joint it hangs from.</summary>
    internal readonly struct ScarecrowPart
    {
        internal readonly ScarecrowJoint Joint;
        internal readonly Builder Shape;
        internal ScarecrowPart(ScarecrowJoint joint, Builder shape) { Joint = joint; Shape = shape; }
    }

    /// <summary>Puts together the scarecrow that a <see cref="ScarecrowLook"/> describes: a post, old clothes stuffed with
    /// straw, a head of whatever was at hand and a hat. The same shapes, cut smaller, are the pieces it falls into.</summary>
    internal sealed partial class CampCraft
    {
        private static Color[] FieldDyes => new[]
        {
            Brick, Mustard, Teal, Leafy, new Color(0.13f, 0.24f, 0.40f, Loose), Rose, Cream,
            new Color(0.43f, 0.19f, 0.34f, Loose), new Color(0.50f, 0.30f, 0.17f, Loose), new Color(0.36f, 0.59f, 0.68f, Loose)
        };
        private static readonly Color Thread = new Color(0.17f, 0.115f, 0.10f, 0.1f), Chalk = new Color(0.97f, 0.92f, 0.80f, 0.1f);
        private static readonly Color Plait = new Color(0.90f, 0.71f, 0.34f, 0.28f), Tin = new Color(0.56f, 0.60f, 0.62f, 0.2f);
        private const float NeckHeight = 1.50f, WaistHeight = 0.96f;

        /// <summary>The old post of the field, in the mesh of the site: stones wedged around its foot and the straw it sheds.</summary>
        internal void Scarecrow(int seed)
        {
            Blocks.Add(new Block { Centre = Y * 0.95f, Size = V(0.4f, 1.9f, 0.4f), Turn = Quaternion.identity, Thin = true, Thing = new LooseThing { Standing = LooseStand.Scarecrow, Look = seed, Size = V(0.4f, 1.9f, 0.4f) } });
            for (int i = 0; i < 7; i++)
            {
                var d = Radial(i * Tau / 7f + Roll(-0.25f, 0.25f));
                float r = Roll(0.050f, 0.085f);
                Lump(d * Roll(0.115f, 0.17f) + Y * r * 0.35f, V(r * Roll(1f, 1.35f), r * 0.85f, r), Tint(Hearthstone, Roll(0.82f, 1.12f)), Roll(0f, 180f), 0.07f);
            }
            for (int i = 0; i < 26; i++)
            {
                var d = Radial(Roll(0f, Tau));
                var at = d * Roll(0.14f, 0.50f) + Y * 0.018f;
                Strand(at, V(Roll(-1f, 1f), Roll(0f, 0.10f), Roll(-1f, 1f)).normalized, Roll(0.10f, 0.24f), 0.02f, 0.0045f);
            }
        }

        // ---------------------------------------------------------------- the whole and its pieces

        internal static List<ScarecrowPart> ScarecrowParts(ScarecrowLook look)
        {
            var parts = new List<ScarecrowPart>();
            Stuffed Work(ScarecrowJoint joint, int salt)
            {
                var c = new CampCraft(null, Vector3.zero, unchecked(look.Seed * 31 + salt)) { Floor = _ => 0f };
                parts.Add(new ScarecrowPart(joint, c.Solid));
                return new Stuffed(c, look);
            }

            Work(ScarecrowJoint.Post, 1).Post(-0.34f, 1.02f);
            var trunk = Work(ScarecrowJoint.Trunk, 2);
            trunk.Post(0.98f, 1.62f);
            trunk.Trunk();
            Work(ScarecrowJoint.Skirt, 3).Skirt();
            for (var s = -1; s <= 1; s += 2)
            {
                Work(s < 0 ? ScarecrowJoint.LeftArm : ScarecrowJoint.RightArm, 6 + s).Arm(s);
                Work(s < 0 ? ScarecrowJoint.LeftHand : ScarecrowJoint.RightHand, 9 + s).Held(s);
            }
            Work(ScarecrowJoint.Head, 12).Head();
            Work(ScarecrowJoint.Hat, 13).Hat();
            parts.RemoveAll(p => p.Shape.Vertices.Count == 0);
            return parts;
        }

        /// <summary>Where each joint is, in metres from the foot.</summary>
        internal static Vector3 ScarecrowPivot(ScarecrowLook look, ScarecrowJoint joint)
        {
            var one = new Stuffed(new CampCraft(null, Vector3.zero), look);
            switch (joint)
            {
                case ScarecrowJoint.Trunk: return Y * 0.80f;
                case ScarecrowJoint.Skirt: return Y * WaistHeight;
                case ScarecrowJoint.Head: return Y * NeckHeight;
                case ScarecrowJoint.Hat: return Y * (NeckHeight + one.Brow);
                case ScarecrowJoint.LeftArm: return one.Reach(-1, 0f);
                case ScarecrowJoint.RightArm: return one.Reach(1, 0f);
                case ScarecrowJoint.LeftHand: return one.Reach(-1, 0.86f);
                case ScarecrowJoint.RightHand: return one.Reach(1, 0.86f);
                default: return Vector3.zero;
            }
        }

        /// <summary>What a blade leaves of it, each piece where it was: hat and head whole, sleeves in two, the shirt and the
        /// skirt in strips, the post in lengths, and handfuls of straw.</summary>
        internal static List<ScarecrowPart> ScarecrowPieces(ScarecrowLook look)
        {
            var parts = new List<ScarecrowPart>();
            Stuffed Work(ScarecrowJoint joint, int salt)
            {
                var c = new CampCraft(null, Vector3.zero, unchecked(look.Seed * 31 + salt)) { Floor = _ => 0f };
                parts.Add(new ScarecrowPart(joint, c.Solid));
                return new Stuffed(c, look) { Torn = true };
            }

            Work(ScarecrowJoint.Post, 1).Post(0.34f, 0.72f);
            Work(ScarecrowJoint.Post, 1).Post(0.72f, 1.06f);
            Work(ScarecrowJoint.Trunk, 2).Post(1.06f, 1.62f);
            for (var k = 0; k < 6; k++) Work(ScarecrowJoint.Trunk, 20 + k).ShirtPiece(k % 3, k / 3);
            for (var k = 0; k < 3; k++) Work(ScarecrowJoint.Skirt, 30 + k).SkirtPiece(k);
            for (var s = -1; s <= 1; s += 2)
            for (var k = 0; k < 2; k++) Work(s < 0 ? ScarecrowJoint.LeftArm : ScarecrowJoint.RightArm, 6 + s).ArmPiece(s, k);
            for (var s = -1; s <= 1; s += 2) Work(s < 0 ? ScarecrowJoint.LeftHand : ScarecrowJoint.RightHand, 9 + s).Held(s);
            if (look.Head == ScarecrowHead.Pot)
                for (var k = 0; k < 6; k++) Work(ScarecrowJoint.Head, 12).Shard(k);
            else Work(ScarecrowJoint.Head, 12).Head();
            Work(ScarecrowJoint.Hat, 13).Hat();
            for (var k = 0; k < 7; k++) Work(ScarecrowJoint.Trunk, 40 + k).Handful(k);
            parts.RemoveAll(p => p.Shape.Vertices.Count == 0);
            return parts;
        }

        /// <summary>What stays until another one comes: the stump, a heap of straw and a rag of its clothes.</summary>
        internal static Builder ScarecrowRemains(ScarecrowLook look)
        {
            var c = new CampCraft(null, Vector3.zero, unchecked(look.Seed * 31 + 50)) { Floor = _ => 0f };
            new Stuffed(c, look) { Torn = true }.Remains();
            return c.Solid;
        }

        /// <summary>Three straws, for the puff that a blow lets out.</summary>
        internal static Builder Chaff()
        {
            var c = new CampCraft(null, Vector3.zero, 71) { Floor = _ => 0f };
            for (int i = 0; i < 2; i++) c.Strand(V(-0.5f + 0.1f * i, 0.06f * i, 0.1f * i), V(1f, 0.1f - 0.3f * i, 0.15f), 1f, 0.12f, 0.045f);
            return c.Solid;
        }

        internal static Color StrawInTheAir => Tint(Straw, 1.05f);

        // ---------------------------------------------------------------- tools of the trade

        /// <summary>A straw: three thin faces that taper and bend under their own weight.</summary>
        private void Strand(Vector3 from, Vector3 way, float length, float droop, float r, Color? dye = null)
        {
            var colour = Tint(dye ?? Straw, Roll(0.74f, 1.20f));
            var side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? X : Y).normalized;
            var up = Vector3.Cross(side, way).normalized;
            const int steps = 3, sides = 3;
            float drift = Roll(0f, 9f);
            for (int k = 0; k <= steps; k++)
            {
                float t = (float)k / steps, wide = r * (1f - 0.72f * t);
                var at = from + way * (length * t) - Y * (droop * t * t);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Tau / sides;
                    var n = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    int p = Solid.Add(at + n * wide, n, colour, default, new Vector2(a * r + drift, length * t));
                    if (i > 0 && k > 0) Quad(Solid, p - sides - 2, p - 1, p, p - sides - 1);
                }
            }
        }

        /// <summary>A surface of cells, each with one dye of its own, so stripes and checks have clean edges; seen from both
        /// sides. inside: a point behind the surface, which tells its outer face.</summary>
        private void Woven(Func<float, float, Vector3> sheet, int across, int down, Func<int, int, Color> dye, Func<float, float, Vector3> inside,
            Func<float, float, float> wind = null, int fromI = 0, int toI = int.MaxValue, int fromJ = 0, int toJ = int.MaxValue, float lining = 0.78f)
        {
            const float e = 0.006f;
            for (int j = fromJ; j < Mathf.Min(down, toJ); j++)
            for (int i = fromI; i < Mathf.Min(across, toI); i++)
            {
                var c = dye(i, j);
                if (c.a < 0f) continue;
                int first = Solid.Vertices.Count;
                for (int side = 1; side >= -1; side -= 2)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float u = (i + (k == 1 || k == 2 ? 1f : 0f)) / across, v = (j + (k > 1 ? 1f : 0f)) / down;
                        var p = sheet(u, v);
                        var du = sheet(u + e, v) - sheet(u - e, v);
                        var dv = sheet(u, Mathf.Min(1f, v + e)) - sheet(u, Mathf.Max(0f, v - e));
                        var n = Vector3.Cross(dv.normalized, du.normalized).normalized;
                        var back = p - inside(u, v);
                        // At the point where a cap closes there is no side to go by.
                        if (n == Vector3.zero) n = back.normalized;
                        if (n == Vector3.zero) n = Y;
                        if (Vector3.Dot(n, back) < 0f) n = -n;
                        Solid.Add(p, n * side, side > 0 ? c : Tint(c, lining), new Vector4(wind?.Invoke(u, v) ?? 0f, 0f, 0f, 0f), new Vector2(u, v));
                    }
                    int at = side > 0 ? first : first + 4;
                    Quad(Solid, at, at + 1, at + 2, at + 3);
                }
            }
        }

        private static Vector2 Along((float at, float y, float r)[] rows, float v)
        {
            int k = 0;
            while (k < rows.Length - 2 && v > rows[k + 1].at) k++;
            Vector2 P(int i) => new Vector2(rows[Mathf.Clamp(i, 0, rows.Length - 1)].y, rows[Mathf.Clamp(i, 0, rows.Length - 1)].r);
            float At(int i) => rows[Mathf.Clamp(i, 0, rows.Length - 1)].at;
            float span = Mathf.Max(0.0001f, At(k + 1) - At(k)), t = Mathf.Clamp01((v - At(k)) / span);
            Vector2 Slope(int i) => (P(i + 1) - P(i - 1)) / Mathf.Max(0.0001f, At(i + 1) - At(i - 1)) * span;
            float t2 = t * t, t3 = t2 * t;
            return P(k) * (2f * t3 - 3f * t2 + 1f) + Slope(k) * (t3 - 2f * t2 + t) + P(k + 1) * (3f * t2 - 2f * t3) + Slope(k + 1) * (t3 - t2);
        }

        // ---------------------------------------------------------------- the one who puts it together

        private sealed partial class Stuffed
        {
            private readonly CampCraft _c;
            private readonly ScarecrowLook _look;
            private readonly Color _main, _second, _trim, _cloth;
            private readonly float _phase;
            private readonly bool _upright;
            /// <summary>Building pieces of it: what flutters less.</summary>
            internal bool Torn;

            internal Stuffed(CampCraft c, ScarecrowLook look)
            {
                _c = c;
                _look = look;
                _main = FieldDyes[look.Main];
                _second = FieldDyes[look.Second];
                _trim = FieldDyes[look.Trim];
                _cloth = look.Clothes == ScarecrowClothes.Sackcloth ? Sack : look.Clothes == ScarecrowClothes.Vest || look.Clothes == ScarecrowClothes.Poncho ? _second : _main;
                _phase = (look.Seed & 1023) * 0.0061f * 1.7f;
                _upright = (look.Seed >> 4 & 1) == 0;
                Shape();
            }

            private float Wind(float weight) => Torn ? weight * 0.3f : weight;

            // ------------------------------------------------------------ the post

            internal void Post(float low, float high)
            {
                bool foot = low < 0f, top = high > 1.6f;
                Vector3 At(float y) => V(0.010f * Mathf.Sin(y * 3.1f + _phase), y, 0.008f * Mathf.Cos(y * 2.3f));
                _c.Rod(At(low), At(high), Mathf.Lerp(0.050f, 0.036f, Mathf.InverseLerp(-0.3f, 1.6f, low)), Timber, Mathf.Lerp(0.050f, 0.036f, Mathf.InverseLerp(-0.3f, 1.6f, high)));
                if (foot)
                    for (int i = 0; i < 2; i++)
                    {
                        // The scars of the branches it had.
                        var d = Radial(_c.Roll(0f, Tau));
                        var at = At(_c.Roll(0.25f, 0.68f));
                        _c.Rod(at + d * 0.034f, at + d * 0.060f + Y * 0.012f, 0.019f, Walnut, 0.015f, 8);
                    }
                if (top)
                {
                    _c.Lash(At(1.40f), Y, 0.052f, 4, 0.010f);
                    _c.Lash(At(1.40f), X, 0.050f, 3, 0.010f);
                }
                if (!Torn) return;
                // Fresh wood at the cuts.
                foreach (var (y, s) in new[] { (low, -1f), (high, 1f) })
                    for (int i = 0; i < 6; i++)
                    {
                        var d = Radial(i * 1.05f) * 0.024f;
                        _c.Rod(At(y) + d, At(y) + d + Y * (s * _c.Roll(0.012f, 0.055f)), 0.011f, Tint(Split, _c.Roll(0.95f, 1.2f)), 0.002f, 4);
                    }
            }

            // ------------------------------------------------------------ the shirt

            // Height and half width from the collar to the hem.
            private static readonly (float, float, float)[] ShirtRows =
            {
                (0f, 1.500f, 0.082f), (0.06f, 1.478f, 0.108f), (0.15f, 1.432f, 0.178f), (0.29f, 1.320f, 0.222f), (0.50f, 1.125f, 0.230f),
                (0.66f, 0.985f, 0.204f), (0.82f, 0.865f, 0.243f), (1f, 0.715f, 0.288f)
            };

            private static float Angle(float u) => Tau * (0.75f - u);

            private Vector3 Shirt(float u, float v) => Shirt(u, v, 0f);

            private Vector3 Shirt(float u, float v, float lift)
            {
                float a = Angle(u);
                var row = Along(ShirtRows, v);
                float loose = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 1f, v));
                float fold = 1f + loose * (0.055f * Mathf.Sin(a * 5f + _phase) + 0.030f * Mathf.Sin(a * 9f - _phase * 2f + v * 3f)) + 0.018f * Mathf.Sin(a * 3f + v * 17f + _phase) * Mathf.Sin(v * Mathf.PI);
                float r = row.y * fold + lift;
                float hem = v > 0.9f ? (v - 0.9f) * 10f * (0.022f * Mathf.Sin(a * 7f + _phase) + 0.016f * Mathf.Sin(a * 23f)) : 0f;
                return V(Mathf.Cos(a) * r * 1.16f, row.x + hem, Mathf.Sin(a) * r * 0.82f);
            }

            private static Vector3 Spine(float u, float v) => Y * Along(ShirtRows, v).x;

            private Color Pattern(int i, int j, int wide)
            {
                switch (_look.Clothes)
                {
                    case ScarecrowClothes.Striped: return (_upright ? i / wide : j / 2) % 2 == 0 ? _main : _second;
                    case ScarecrowClothes.Checked:
                        bool a = i / wide % 2 == 0, b = j / 2 % 2 == 0;
                        return a && b ? Tint(_main, 0.86f) : a || b ? Color.Lerp(_main, _second, 0.45f) : _second;
                    default: return _cloth;
                }
            }

            private const int Around = 32, Rows = 16;

            private void ShirtCloth(int fromI = 0, int toI = Around, int fromJ = 0, int toJ = Rows) =>
                _c.Woven(Shirt, Around, Rows, (i, j) => Pattern(i, j, 2), Spine, (u, v) => Wind(0.30f * Mathf.Clamp01(v * 2f - 1f)), fromI, toI, fromJ, toJ);

            internal void ShirtPiece(int third, int half)
            {
                int from = third * 11 - (third == 2 ? 1 : 0);
                ShirtCloth(from, Mathf.Min(Around, from + 11), half * 8, half * 8 + 8);
                if (half == 0 && third == 1) Buttons(0.12f, 0.45f, 2);
                for (int i = 0; i < 9; i++)
                {
                    float u = (from + _c.Roll(1f, 10f)) / Around, v = (half * 8 + _c.Roll(1f, 7f)) / Rows;
                    _c.Strand(Shirt(u, v, -0.02f), V(_c.Roll(-1f, 1f), _c.Roll(-1f, 0.3f), _c.Roll(-1f, 1f)).normalized, _c.Roll(0.10f, 0.22f), 0.03f, 0.005f);
                }
            }

            private Vector3 Out(Func<float, float, Vector3> sheet, float u, float v, Vector3 core)
            {
                // Each side by itself first: the product of two short ones is taken for zero.
                var n = Vector3.Cross((sheet(u, v + 0.01f) - sheet(u, v - 0.01f)).normalized, (sheet(u + 0.01f, v) - sheet(u - 0.01f, v)).normalized).normalized;
                if (n == Vector3.zero) n = Y;
                return Vector3.Dot(n, sheet(u, v) - core) < 0f ? -n : n;
            }

            private void Buttons(float from, float to, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float v = count == 1 ? from : Mathf.Lerp(from, to, i / (count - 1f));
                    var n = Out(Shirt, 0.5f, v, Spine(0.5f, v));
                    Button(Shirt(0.5f, v) + n * 0.006f, n, 0.0165f, i % 2 == 0 ? Tint(Walnut, 1.5f) : Finish(_trim, 0.3f));
                }
            }

            /// <summary>A real button: rim, dish, four holes and the thread through them.</summary>
            private void Button(Vector3 p, Vector3 n, float r, Color colour)
            {
                colour = Finish(colour, 0.3f);
                _c.Rod(p - n * 0.004f, p + n * r * 0.16f, r, colour, r * 0.96f, 14);
                _c.Ring(p + n * r * 0.17f, n, r * 0.83f, r * 0.17f, Tint(colour, 1.12f), 14);
                var a = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? X : Y).normalized;
                var b = Vector3.Cross(n, a);
                for (int s = -1; s <= 1; s += 2)
                {
                    _c.Rod(p + n * r * 0.22f + (a + b * s) * r * 0.33f, p + n * r * 0.22f - (a + b * s) * r * 0.33f, r * 0.09f, Chalk, -1f, 4);
                }
            }

            /// <summary>A patch that follows the cloth, sewn on by hand.</summary>
            private void Patch(Func<float, float, Vector3> sheet, Func<float, float, Vector3> core, float u, float v, float du, float dv, float turn, Color dye)
            {
                float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                Vector3 On(float x, float y, float lift)
                {
                    float p = u + (x * cos - y * sin) * du, q = v + (x * sin + y * cos) * dv;
                    return sheet(p, q) + Out(sheet, p, q, core(p, q)) * lift;
                }
                float puff(float x, float y) => 0.0075f + 0.004f * (1f - x * x) * (1f - y * y);
                _c.Woven((s, t) => On(s * 2f - 1f, t * 2f - 1f, puff(s * 2f - 1f, t * 2f - 1f)), 4, 4, (i, j) => dye, (s, t) => core(u, v));
                for (int e = 0; e < 4; e++)
                for (int k = 0; k < 4; k++)
                {
                    float at = (k + 0.5f) / 2f - 1f;
                    Vector2 In = e < 2 ? new Vector2(at, (e * 2 - 1) * 0.84f) : new Vector2((e * 2 - 5) * 0.84f, at);
                    Vector2 Over = e < 2 ? new Vector2(at + 0.07f, (e * 2 - 1) * 1.14f) : new Vector2((e * 2 - 5) * 1.14f, at + 0.07f);
                    _c.Rod(On(In.x, In.y, 0.011f), On(Over.x, Over.y, 0.006f), 0.0026f, Thread, -1f, 4);
                }
            }

            internal void Trunk()
            {
                ShirtCloth();
                bool buttoned = _look.Clothes == ScarecrowClothes.Striped || _look.Clothes == ScarecrowClothes.Checked || _look.Clothes == ScarecrowClothes.Vest;
                if (buttoned)
                {
                    // The placket and the two points of the collar.
                    _c.Woven((u, v) => Shirt(0.5f + (u - 0.5f) * 0.055f, Mathf.Lerp(0.03f, 0.99f, v), 0.007f), 2, 16, (i, j) => Tint(_cloth, 0.93f), (u, v) => Spine(u, v), (u, v) => Wind(0.30f * Mathf.Clamp01(v * 2f - 1f)));
                    Buttons(0.13f, 0.90f, 5);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float side = s;
                        _c.Woven((u, v) =>
                        {
                            float at = 0.5f + side * Mathf.Lerp(0.018f, 0.47f, u), long_ = Mathf.Lerp(0.150f, 0.105f, Mathf.Clamp01(u * 3f));
                            return Shirt(at, Mathf.Lerp(0.005f, long_, v), Mathf.Lerp(0.006f, 0.024f, v));
                        }, 10, 2, (i, j) => _look.Clothes == ScarecrowClothes.Striped ? _trim : Tint(_cloth, 1.06f), (u, v) => Spine(u, 0.1f));
                    }
                }
                else if (_look.Clothes == ScarecrowClothes.Sackcloth) Sackcloth();
                else if (_look.Clothes == ScarecrowClothes.Dress) Bodice();

                if (_look.Clothes == ScarecrowClothes.Vest) Vest();
                if (_look.Clothes == ScarecrowClothes.Poncho) Poncho();
                if (_look.Has(ScarecrowExtras.Patches) || _look.Clothes == ScarecrowClothes.Sackcloth)
                {
                    int count = _look.Clothes == ScarecrowClothes.Sackcloth ? 4 : 3;
                    for (int k = 0; k < count; k++)
                    {
                        float u = 0.5f + (k % 2 == 0 ? 1f : -1f) * _look.Side * _c.Roll(0.085f, 0.17f), v = 0.30f + k * 0.17f + _c.Roll(-0.03f, 0.03f);
                        if (_look.Clothes == ScarecrowClothes.Poncho) v = 0.80f + 0.02f * k;
                        Patch(Shirt, Spine, u, v, 0.040f, 0.050f, _c.Roll(-0.35f, 0.35f), k % 3 == 0 ? _trim : k % 3 == 1 ? _second : Tint(_main, 0.9f));
                    }
                }
                if (_look.Has(ScarecrowExtras.Braces)) Braces();
                Belt();
                // Straw at the neck, between the clothes and the head.
                for (int i = 0; i < 46; i++)
                {
                    var d = Radial(i * 2.4f);
                    _c.Strand(d * 0.065f + Y * 1.475f, (d * V(1f, 0f, 1f).magnitude * 0.75f + Y * _c.Roll(-0.10f, 0.75f)).normalized, _c.Roll(0.07f, 0.15f), 0.035f, 0.0052f);
                }
                if (_look.Has(ScarecrowExtras.Scarf)) Scarf();
                if (_look.Has(ScarecrowExtras.Cobs)) Cobs();
                if (_look.Has(ScarecrowExtras.Sunflower) && !HatBears)
                {
                    float u = 0.5f - _look.Side * 0.115f;
                    var n = Out(Shirt, u, 0.27f, Spine(u, 0.27f));
                    Sunflower(Shirt(u, 0.27f, _look.Clothes == ScarecrowClothes.Poncho ? 0.10f : 0.012f), (n + Y * 0.25f).normalized, 0.070f);
                }
            }

            private void Belt()
            {
                bool rope = _look.Clothes != ScarecrowClothes.Dress;
                float v = 0.665f;
                Vector3 Around_(float t, float lift) => Shirt(0.5f + t, v, lift);
                if (_look.Clothes == ScarecrowClothes.Vest && _look.Has(ScarecrowExtras.Trousers))
                {
                    // An old belt with a brass buckle.
                    _c.Woven((u, w) => Shirt(u, Mathf.Lerp(0.645f, 0.705f, w), 0.016f), 28, 1, (i, j) => Leather, Spine);
                    var at = Shirt(0.5f, 0.675f, 0.020f);
                    foreach (var (a, b) in new[] { (V(-0.030f, -0.024f, 0f), V(0.030f, -0.024f, 0f)), (V(0.030f, -0.024f, 0f), V(0.030f, 0.024f, 0f)), (V(0.030f, 0.024f, 0f), V(-0.030f, 0.024f, 0f)), (V(-0.030f, 0.024f, 0f), V(-0.030f, -0.024f, 0f)) })
                        _c.Rod(at + a, at + b, 0.0055f, Brass, -1f, 6);
                    return;
                }
                var cord = rope ? Rope : Finish(_trim, 0.1f);
                for (int k = 0; k < 2; k++)
                {
                    float up = k * 0.012f;
                    _c.Bend(t => Shirt(0.5f + t, v + up * 1.4f, 0.011f), Y, 0.0105f, cord, 40, 6);
                }
                var knot = Around_(_look.Side * 0.04f, 0.022f);
                _c.Lump(knot, V(0.024f, 0.022f, 0.020f), cord, 20f, 0.05f, 9);
                for (int s = -1; s <= 1; s += 2)
                {
                    float w = s;
                    _c.Bend(t => knot + V(w * (0.012f + 0.030f * t), -0.02f - 0.17f * t - (w > 0f ? 0.04f * t : 0f), 0.030f * Mathf.Sin(t * 1.5f) + 0.010f), X, 0.0085f, cord, 8, 5);
                    var end = knot + V(w * 0.042f, -0.20f - (w > 0f ? 0.04f : 0f), 0.040f);
                    for (int i = 0; i < 7; i++) _c.Strand(end, V(_c.Roll(-0.4f, 0.4f), -1f, _c.Roll(-0.4f, 0.4f)).normalized, 0.045f, 0f, 0.0035f, cord);
                }
            }

            private void Braces()
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    float side = s;
                    for (int back = 0; back <= 1; back++)
                    {
                        float from = back == 0 ? 0.5f : 0f, flip = back == 0 ? 1f : -1f;
                        float Place(float v) => from + flip * side * (back == 0 ? 0.105f : Mathf.Lerp(0.10f, 0.055f, v));
                        _c.Woven((u, v) => Shirt(Place(v) + (u - 0.5f) * 0.036f, Mathf.Lerp(0.115f, 0.69f, v), 0.014f), 2, 12, (i, j) => _trim, Spine);
                    }
                    var n = Out(Shirt, 0.5f + side * 0.105f, 0.64f, Spine(0.5f, 0.64f));
                    Button(Shirt(0.5f + side * 0.105f, 0.635f, 0.019f), n, 0.018f, Brass);
                }
            }

            private void Vest()
            {
                var dye = _upright ? Finish(Tint(_main, 0.92f), Loose) : Leather;
                float Edge(float v) => 0.055f + 0.045f * Mathf.Abs(v - 0.45f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float side = s;
                    Vector3 Half(float u, float v) => Shirt(0.5f + side * Mathf.Lerp(Edge(v), 0.5f, u), Mathf.Lerp(0.10f, 0.86f - 0.05f * u, v), 0.017f);
                    _c.Woven(Half, 13, 13, (i, j) => dye, (u, v) => Spine(u, Mathf.Lerp(0.10f, 0.83f, v)), null, 0, int.MaxValue, 0, int.MaxValue, 0.62f);
                    _c.Bend(t => Half(0f, t), Vector3.forward, 0.0058f, _trim, 14, 5);
                    _c.Bend(t => Half(t, 1f), Y, 0.0058f, _trim, 14, 5);
                    // A pocket with something of the field in it.
                    if (s != _look.Side) continue;
                    Patch(Half, (u, v) => Spine(u, 0.5f), 0.20f, 0.72f, 0.10f, 0.075f, 0f, Tint(dye, 0.88f));
                    for (int i = 0; i < 6; i++) _c.Strand(Half(0.14f + i * 0.02f, 0.66f), (Y + V(_c.Roll(-0.3f, 0.3f), 0f, 0.25f)).normalized, _c.Roll(0.07f, 0.13f), 0.01f, 0.0045f);
                }
            }

            private void Sackcloth()
            {
                // The seam of the sack down one side, and the print of the mill, almost gone.
                for (int k = 0; k < 15; k++)
                {
                    float v = 0.16f + k * 0.055f, u = 0.5f + _look.Side * 0.205f;
                    _c.Rod(Shirt(u - 0.012f, v, 0.004f), Shirt(u + 0.012f, v + 0.022f, 0.004f), 0.0032f, Thread, -1f, 4);
                }
                var ink = new Color(_main.r * 0.75f, _main.g * 0.75f, _main.b * 0.75f, 0.1f);
                _c.Bend(t => Shirt(0.5f + 0.088f * Mathf.Cos(t * Tau), 0.42f + 0.105f * Mathf.Sin(t * Tau), 0.003f), Vector3.forward, 0.0040f, ink, 30, 4);
                for (int s = -1; s <= 1; s += 2)
                {
                    float side = s;
                    _c.Bend(t => Shirt(0.5f + side * 0.045f * Mathf.Sin(t * Mathf.PI), 0.36f + 0.12f * t, 0.003f), Vector3.forward, 0.0036f, ink, 8, 4);
                }
                _c.Bend(t => Shirt(0.5f, 0.35f + 0.15f * t, 0.003f), X, 0.0036f, ink, 6, 4);
            }

            private void Bodice()
            {
                // A round collar with a lace edge and a row of small buttons.
                _c.Woven((u, v) => Shirt(u, Mathf.Lerp(0.03f, 0.165f + 0.012f * Mathf.Cos(u * Tau * 14f), v), 0.010f + 0.010f * v), 56, 2, (i, j) => Cream, Spine);
                Buttons(0.22f, 0.56f, 4);
            }

            private void Poncho()
            {
                float Top(int s, float x)
                {
                    for (int k = 1; k <= 20; k++)
                    {
                        var p = Reach(s, k / 20f);
                        if (Mathf.Abs(p.x) >= x) return p.y;
                    }
                    return Reach(s, 1f).y;
                }
                Vector3 Fall(float u, float v)
                {
                    float a = Angle(u), side = Mathf.Cos(a), front = Mathf.Abs(Mathf.Sin(a));
                    float wide = Mathf.Lerp(0.095f, 0.44f, v), x = side * wide;
                    float shoulder = Top(side < 0f ? -1 : 1, Mathf.Abs(x)) + Mathf.Lerp(0.085f, 0.140f, Mathf.Clamp01(v * 2f));
                    float drop = 1.505f - 0.50f * Mathf.Pow(v, 1.15f) - 0.07f * v * front;
                    float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 0.92f, Mathf.Abs(side)));
                    float y = Mathf.Lerp(drop, Mathf.Min(1.505f + 0.25f * v, shoulder) - 0.05f * v * v, over);
                    float z = Mathf.Sin(a) * (Mathf.Lerp(0.085f, 0.235f, Mathf.Sqrt(v)) + 0.020f * v * Mathf.Sin(a * 6f + _phase));
                    return V(x * (1f - 0.18f * (1f - over) * v), y, z);
                }
                int Band(int j) => j < 2 ? 0 : j < 4 ? 1 : j < 5 ? 2 : j < 8 ? 0 : j < 9 ? 2 : j < 11 ? 1 : 0;
                _c.Woven(Fall, 40, 14, (i, j) =>
                {
                    int band = Band(j);
                    if (band == 1 && j % 2 == 0) return i % 4 < 2 ? _trim : _second;
                    return band == 0 ? _main : band == 1 ? _second : _trim;
                }, (u, v) => Y * 1.2f, (u, v) => Wind(0.30f * v * v));
                for (int i = 0; i < 72; i++)
                {
                    float u = (i + 0.5f) / 72f;
                    var at = Fall(u, 0.995f);
                    var way = (at - Fall(u, 0.90f)).normalized;
                    _c.Strand(at, (way * 0.4f - Y).normalized, 0.075f, 0f, 0.0050f, i % 3 == 0 ? _trim : _main);
                }
            }

            private void Scarf()
            {
                for (int k = 0; k < 2; k++)
                {
                    float tilt = k * 0.8f, high = 1.500f - k * 0.020f;
                    _c.Bend(t => V(Mathf.Cos(t * Tau) * 0.118f, high + 0.018f * Mathf.Sin(t * Tau * 2f + tilt), Mathf.Sin(t * Tau) * 0.108f + 0.012f), Y, 0.031f, k == 0 ? _trim : Tint(_trim, 0.9f), 26, 10);
                }
                float s = _look.Side;
                for (int k = 0; k < 2; k++)
                {
                    float turn = k * 0.055f, long_ = k == 0 ? 0.42f : 0.30f;
                    Vector3 Tail(float u, float v) => V(s * (0.055f + turn) + (u - 0.5f) * 0.085f + 0.02f * Mathf.Sin(v * 4f) * s, 1.485f - v * long_, Mathf.Lerp(0.125f, 0.215f + k * 0.012f, Mathf.Clamp01(v * 2.2f)) + 0.012f * Mathf.Sin(v * 9f + u * 3f));
                    _c.Woven(Tail, 3, 12, (i, j) => j >= 8 && j % 2 == 0 ? _second : _trim, (u, v) => Tail(u, v) - Vector3.forward, (u, v) => Wind(0.55f * v));
                    for (int i = 0; i < 8; i++) _c.Strand(Tail((i + 0.5f) / 8f, 1f), V(0f, -1f, 0.1f), 0.045f, 0f, 0.004f, _trim);
                }
                _c.Lump(V(s * 0.075f, 1.487f, 0.128f), V(0.038f, 0.034f, 0.030f), _trim, 15f, 0.04f);
            }

            private void Cobs()
            {
                // A string of corn cobs around the neck, the husks pulled back.
                _c.Bend(t => V(Mathf.Cos(t * Tau) * 0.135f, 1.455f - 0.085f * Mathf.Sin(t * Tau) - 0.02f, Mathf.Sin(t * Tau) * 0.118f + 0.075f * Mathf.Max(0f, Mathf.Sin(t * Tau))), Y, 0.0065f, Rope, 26, 5);
                for (int k = -2; k <= 2; k++)
                {
                    float a = Mathf.PI * 0.5f - k * 0.42f;
                    var at = V(Mathf.Cos(a) * 0.140f, 1.450f - 0.085f * Mathf.Sin(a) - 0.02f, Mathf.Sin(a) * 0.200f + 0.018f);
                    Cob(at, V(-k * -0.10f, -1f, 0.18f).normalized, 0.125f, 0.021f);
                }
            }

            private void Cob(Vector3 at, Vector3 way, float length, float r)
            {
                var side = Vector3.Cross(way, Vector3.forward).normalized;
                var up = Vector3.Cross(side, way);
                _c.Rod(at, at + way * length * 0.95f, r * 0.80f, Finish(Mustard, 0.3f), r * 0.35f, 10);
                for (int j = 0; j < 9; j++)
                for (int i = 0; i < 9; i++)
                {
                    float t = 0.10f + j * 0.098f, a = (i + j % 2 * 0.5f) * Tau / 9f, wide = r * Mathf.Lerp(0.95f, 0.45f, Mathf.Pow(t, 2.2f));
                    var d = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    var p = at + way * length * t + d * wide * 0.88f;
                    _c.Rod(p - way * length * 0.036f, p + way * length * 0.036f, r * 0.30f, Tint(Finish(Mustard, 0.3f), _c.Roll(0.92f, 1.18f)), r * 0.22f, 5);
                }
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Tau / 6f;
                    var d = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Petal(at - way * 0.004f, (way * 0.35f + d * 0.8f).normalized, d, length * 0.55f, r * 0.8f, new Color(0.74f, 0.70f, 0.38f, 0.1f), 0.25f);
                }
            }

            /// <summary>A leaf, a petal or a husk: pointed at both ends, hollow along the middle, curling at the tip.</summary>
            private void Petal(Vector3 at, Vector3 way, Vector3 face, float length, float wide, Color dye, float curl)
            {
                var side = Vector3.Cross(way, face).normalized;
                face = Vector3.Cross(side, way).normalized;
                _c.Woven((u, v) =>
                {
                    float w = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(v * 0.94f + 0.06f) * Mathf.PI)), 0.75f) * wide;
                    return at + way * (length * v) + side * ((u - 0.5f) * 2f * w) + face * (length * curl * v * v + Mathf.Abs(u - 0.5f) * w * 0.5f);
                }, 2, 4, (i, j) => Tint(dye, 0.88f + 0.06f * j), (u, v) => at + way * (length * v) - face);
            }

            private void Sunflower(Vector3 at, Vector3 face, float size)
            {
                var a = Vector3.Cross(face, Mathf.Abs(face.y) > 0.9f ? X : Y).normalized;
                var b = Vector3.Cross(a, face);
                var gold = new Color(0.99f, 0.74f, 0.14f, 0.1f);
                for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < 13; i++)
                {
                    float t = (i + ring * 0.5f) * Tau / 13f;
                    var d = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                    Petal(at + d * size * 0.36f + face * (0.006f * ring), (d + face * (0.10f + 0.22f * ring)).normalized, face, size * (ring == 0 ? 0.80f : 0.62f), size * 0.135f, Tint(gold, _c.Roll(0.90f, 1.05f)), -0.12f);
                }
                _c.Rod(at - face * 0.004f, at + face * size * 0.16f, size * 0.46f, Tint(Walnut, 0.95f), size * 0.36f, 16);
                for (int i = 0; i < 26; i++)
                {
                    float t = i * 2.4f, r = size * 0.074f * Mathf.Sqrt(i);
                    _c.Rod(at + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * r + face * size * 0.14f, at + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * r + face * size * 0.24f, size * 0.040f, Tint(Walnut, i < 9 ? 1.5f : 0.85f), size * 0.02f, 5);
                }
            }

            // ------------------------------------------------------------ below the waist

            private bool Dressed => _look.Clothes == ScarecrowClothes.Dress;

            private Vector3 Gown(float u, float v)
            {
                float a = Angle(u), r = Mathf.Lerp(0.205f, 0.415f, Mathf.Pow(v, 0.80f)) * (1f + v * (0.075f * Mathf.Sin(a * 9f + _phase) + 0.03f * Mathf.Sin(a * 17f - _phase)));
                return V(Mathf.Cos(a) * r * 1.10f, Mathf.Lerp(1.005f, 0.330f, v) + v * v * (0.018f * Mathf.Sin(a * 5f + _phase) + 0.012f * Mathf.Sin(a * 19f)), Mathf.Sin(a) * r * 0.90f);
            }

            private void GownCloth(int from = 0, int to = 48) => _c.Woven(Gown, 48, 14, (i, j) => j >= 12 ? _trim : j == 10 ? _second : _main, (u, v) => Y * 0.7f, (u, v) => Wind(0.42f * v), from, to);

            internal void Skirt()
            {
                if (Dressed)
                {
                    GownCloth();
                    // An apron with a pocket.
                    Vector3 Apron(float u, float v)
                    {
                        var p = Gown(0.5f + (u - 0.5f) * Mathf.Lerp(0.20f, 0.27f, v), v * 0.74f);
                        return p + V(p.x, 0f, p.z).normalized * 0.014f;
                    }
                    var linen = _look.Second == 6 || _look.Main == 6 ? Tint(_second, 1f) : Cream;
                    _c.Woven(Apron, 10, 10, (i, j) => j == 9 ? _trim : linen, (u, v) => Y * 0.7f, (u, v) => Wind(0.34f * v));
                    Patch(Apron, (u, v) => Y * 0.7f, 0.5f + _look.Side * 0.16f, 0.46f, 0.19f, 0.13f, 0f, _second);
                }
                else if (_look.Has(ScarecrowExtras.Trousers))
                {
                    for (int s = -1; s <= 1; s += 2) Leg(s);
                    return;
                }
                // Straw hanging out of the hem.
                for (int i = 0; i < 74; i++)
                {
                    float a = i * 2.39996f, r = Mathf.Sqrt((i + 0.5f) / 74f);
                    var d = Radial(a);
                    float high = Dressed ? 0.52f : 0.82f, wide = Dressed ? 0.24f : 0.235f;
                    _c.Strand(V(d.x * r * wide, high, d.z * r * wide * 0.72f), (V(d.x * r * 0.42f, -1f, d.z * r * 0.42f)).normalized, _c.Roll(0.24f, 0.44f), 0f, 0.0068f);
                }
            }

            private Vector3 Trouser(int s, float u, float v)
            {
                float a = Angle(u), kick = s == _look.Side ? 0.10f : -0.03f;
                var row = Along(new[] { (0f, 0.900f, 0.128f), (0.12f, 0.820f, 0.142f), (0.45f, 0.590f, 0.112f), (0.58f, 0.500f, 0.106f), (0.88f, 0.275f, 0.088f), (0.93f, 0.240f, 0.062f), (1f, 0.190f, 0.104f) }, v);
                float r = row.y * (1f + 0.045f * Mathf.Sin(a * 4f + v * 9f + _phase + s) + 0.035f * Mathf.Sin(v * 34f + a) * Mathf.Clamp01(v * 3f));
                return V(s * Mathf.Lerp(0.092f, 0.135f, v) + Mathf.Cos(a) * r, row.x + (v > 0.97f ? 0.014f * Mathf.Sin(a * 9f) : 0f), kick * v * v + Mathf.Sin(a) * r * 0.90f);
            }

            private Vector3 Bone(int s, float v) => V(s * Mathf.Lerp(0.092f, 0.135f, v), Mathf.Lerp(0.900f, 0.190f, v), (s == _look.Side ? 0.10f : -0.03f) * v * v);

            private void Leg(int s)
            {
                var dye = _look.Clothes == ScarecrowClothes.Sackcloth ? _second : Tint(_trim, 0.80f);
                _c.Woven((u, v) => Trouser(s, u, v), 16, 20, (i, j) => dye, (u, v) => Bone(s, v), (u, v) => Wind(0.10f * v));
                if (_look.Has(ScarecrowExtras.Patches) || s == _look.Side) Patch((u, v) => Trouser(s, u, v), (u, v) => Bone(s, v), 0.5f, 0.55f, 0.085f, 0.062f, 0.2f * s, s == _look.Side ? _second : _main);
                var ankle = Bone(s, 0.925f);
                _c.Lash(ankle, (Bone(s, 0.95f) - Bone(s, 0.90f)).normalized, 0.064f, 3, 0.0085f);
                for (int i = 0; i < 24; i++)
                {
                    var d = Radial(i * 2.4f);
                    _c.Strand(ankle - Y * 0.03f + d * 0.030f, (d * _c.Roll(0.15f, 0.6f) - Y).normalized, _c.Roll(0.09f, 0.17f), 0f, 0.0060f);
                }
            }

            internal void SkirtPiece(int k)
            {
                if (Dressed)
                {
                    GownCloth(k * 16, k * 16 + 16);
                    return;
                }
                if (_look.Has(ScarecrowExtras.Trousers))
                {
                    if (k < 2) Leg(k * 2 - 1);
                    return;
                }
                for (int i = 0; i < 24; i++)
                {
                    float a = (k + _c.Roll(0f, 1f)) * Tau / 3f;
                    var d = Radial(a);
                    _c.Strand(V(d.x * 0.16f, 0.82f, d.z * 0.12f), (V(d.x * 0.30f, -1f, d.z * 0.30f)).normalized, _c.Roll(0.22f, 0.40f), 0f, 0.0068f);
                }
            }

            // ------------------------------------------------------------ arms

            private float Lift(int s)
            {
                bool own = s == _look.Side;
                switch (_look.Arms)
                {
                    case ScarecrowArms.Drooping: return own ? -26f : -33f;
                    case ScarecrowArms.Waving: return own ? 40f : -13f;
                    case ScarecrowArms.Crooked: return own ? 15f : -15f;
                    case ScarecrowArms.Elbows: return -4f;
                    default: return own ? 3f : -2f;
                }
            }

            /// <summary>The middle of an arm, 0 at the shoulder and 1 at the wrist.</summary>
            internal Vector3 Reach(int s, float t)
            {
                Vector3 Way(float degrees) => V(s * Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad), 0f);
                var from = V(s * 0.115f, 1.400f, 0f);
                if (_look.Arms != ScarecrowArms.Elbows) return from + Way(Lift(s)) * (0.60f * t) - Y * (0.022f * Mathf.Sin(t * Mathf.PI));
                var elbow = from + Way(-5f) * 0.32f;
                var hand = elbow + Way(s == _look.Side ? 72f : -78f) * 0.33f;
                Vector3 Broken(float q) => q < 0.5f ? Vector3.Lerp(from, elbow, q * 2f) : Vector3.Lerp(elbow, hand, q * 2f - 1f);
                // The cloth goes around the elbow in a curve.
                const float soft = 0.13f;
                return (Broken(Mathf.Max(0f, t - soft)) + Broken(t) * 2f + Broken(Mathf.Min(1f, t + soft))) * 0.25f;
            }

            private Vector3 Sleeve(int s, float u, float v)
            {
                float a = u * Tau;
                var p = Reach(s, v);
                var along = (Reach(s, Mathf.Min(1f, v + 0.02f)) - Reach(s, Mathf.Max(0f, v - 0.02f))).normalized;
                var up = Vector3.Cross(Vector3.forward, along).normalized;
                float r = Mathf.Lerp(0.122f, 0.094f, Mathf.SmoothStep(0f, 1f, v * 1.2f)) * (1f + 0.045f * Mathf.Sin(v * 26f + a * 2f + _phase) + 0.035f * Mathf.Sin(a * 5f + v * 6f));
                if (v > 0.90f) r = Mathf.Lerp(r, 0.056f + 0.052f * Mathf.InverseLerp(0.945f, 1f, v), Mathf.InverseLerp(0.90f, 0.935f, v));
                return p + (up * Mathf.Cos(a) + Vector3.forward * (Mathf.Sin(a) * 0.94f)) * r;
            }

            private void SleeveCloth(int s, int from = 0, int to = 20) =>
                _c.Woven((u, v) => Sleeve(s, u, v), 16, 20, (i, j) => j >= 17 && _look.Clothes != ScarecrowClothes.Sackcloth ? _trim : Pattern(i, j, 2), (u, v) => Reach(s, v), (u, v) => Wind(0.10f * v), 0, int.MaxValue, from, to);

            private void Bar(int s, float from, float to)
            {
                if (_look.Arms == ScarecrowArms.Elbows)
                {
                    Vector3 shoulder = V(0f, 1.405f, 0.020f), elbow = Reach(s, 0f) + V(s * Mathf.Cos(0.087f), -Mathf.Sin(0.087f), 0f) * 0.36f, hand = Reach(s, 1f);
                    if (from < 0.5f) _c.Rod(shoulder, elbow, 0.027f, Timber, 0.024f, 10);
                    if (to > 0.5f) _c.Rod(Reach(s, 0.44f), hand + (hand - Reach(s, 0.8f)).normalized * 0.10f, 0.022f, Timber, 0.018f, 10);
                    return;
                }
                Vector3 a = V(0f, 1.402f, 0.020f), b = Reach(s, 1f);
                b += (b - Reach(s, 0.5f)).normalized * 0.13f;
                _c.Rod(Vector3.Lerp(a, b, from), Vector3.Lerp(a, b, to), Mathf.Lerp(0.030f, 0.022f, from), Timber, Mathf.Lerp(0.030f, 0.022f, to), 10);
            }

            internal void Arm(int s)
            {
                Bar(s, 0f, 1f);
                SleeveCloth(s);
                Hand(s);
            }

            internal void ArmPiece(int s, int half)
            {
                Bar(s, half * 0.5f, 0.5f + half * 0.5f);
                SleeveCloth(s, half * 10, half * 10 + 10);
                if (half == 1) Hand(s);
                else
                    for (int i = 0; i < 12; i++) _c.Strand(Reach(s, 0.42f), (V(s * 0.8f, _c.Roll(-0.7f, 0.5f), _c.Roll(-0.7f, 0.7f))).normalized, _c.Roll(0.10f, 0.20f), 0.03f, 0.0055f);
            }

            private void Hand(int s)
            {
                var wrist = Reach(s, 0.935f);
                var way = (Reach(s, 1f) - Reach(s, 0.86f)).normalized;
                var up = Vector3.Cross(Vector3.forward, way).normalized;
                _c.Lash(wrist, way, 0.059f, 3, 0.0085f);
                if (_look.Has(ScarecrowExtras.Gloves))
                {
                    // An old work glove, stuffed: palm, four fat fingers and a thumb.
                    var palm = Reach(s, 1f) + way * 0.065f;
                    _c.Rod(Reach(s, 0.95f), palm, 0.047f, Leather, 0.055f, 12);
                    _c.Rod(palm, palm + way * 0.035f, 0.055f, Leather, 0.047f, 12);
                    _c.Ring(Reach(s, 0.99f), way, 0.057f, 0.009f, Tint(Leather, 1.25f), 16);
                    for (int f = 0; f < 4; f++)
                    {
                        float at = (f - 1.5f) * 0.026f;
                        var root = palm + way * 0.022f + Vector3.forward * at;
                        var tip = root + (way + up * -0.18f + Vector3.forward * at * 5f).normalized * (f == 0 || f == 3 ? 0.066f : 0.084f);
                        _c.Rod(root, tip, 0.0165f, Tint(Leather, 1.04f), 0.0145f, 10);
                        _c.Lump(tip, V(0.0150f, 0.0150f, 0.0150f), Tint(Leather, 1.04f), 0f, 0f, 9);
                    }
                    var thumb = palm + (up * 0.75f + way * 0.55f).normalized * 0.092f;
                    _c.Rod(palm + up * 0.028f, thumb, 0.018f, Tint(Leather, 1.04f), 0.015f, 10);
                    _c.Lump(thumb, V(0.0155f, 0.0155f, 0.0155f), Tint(Leather, 1.04f), 0f, 0f, 9);
                    return;
                }
                for (int i = 0; i < 46; i++)
                {
                    float a = i * 2.39996f, r = Mathf.Sqrt((i + 0.5f) / 46f);
                    var d = up * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a);
                    _c.Strand(wrist + d * r * 0.040f, (way + d * (r * 0.62f)).normalized, _c.Roll(0.13f, 0.25f), 0.045f, 0.0064f);
                }
            }

            /// <summary>What swings from the wrist: cans that rattle, ribbons, or the broom it was given to hold.</summary>
            internal void Held(int s)
            {
                bool own = s == _look.Side;
                var wrist = Reach(s, 0.86f);
                if (_look.Has(ScarecrowExtras.Cans) && !own)
                    for (int k = 0; k < 3; k++)
                    {
                        float x = (k - 1) * 0.085f, low = 0.20f + 0.075f * (k * 2 % 3);
                        var top = wrist + V(x * 0.6f, -0.070f, 0f);
                        var can = wrist + V(x, -0.09f - low, 0.012f * k);
                        _c.Line(top, can + Y * 0.045f, 0f, 0.0038f, 3);
                        _c.Vessel(can - Y * 0.045f, 14, (0f, 0f, Tin), (0f, 0.036f, Tin), (0.004f, 0.0385f, Tin), (0.010f, 0.0355f, Tin), (0.030f, 0.0355f, k == 1 ? Finish(_main, 0.3f) : Tin), (0.060f, 0.0355f, k == 1 ? Finish(_main, 0.3f) : Tin),
                            (0.080f, 0.0355f, Tin), (0.086f, 0.0385f, Tin), (0.090f, 0.036f, Tin), (0.086f, 0.031f, Tint(Tin, 0.5f)), (0.086f, 0f, Tint(Tin, 0.6f)));
                    }
                if (_look.Has(ScarecrowExtras.Ribbons) && (own || !_look.Has(ScarecrowExtras.Cans)))
                    for (int k = 0; k < 4; k++)
                    {
                        float at = (k - 1.5f) * 0.036f, long_ = 0.34f + 0.07f * (k * 3 % 4);
                        var dye = k % 3 == 0 ? _trim : k % 3 == 1 ? _second : _main;
                        Vector3 Strip(float u, float v) => wrist + V(at + 0.016f * Mathf.Sin(v * 6f + k), -0.085f - v * long_, (u - 0.5f) * 0.028f + 0.020f * Mathf.Sin(v * 5f + k * 2f));
                        _c.Woven(Strip, 1, 9, (i, j) => dye, (u, v) => Strip(u, v) - X, (u, v) => Wind(0.95f * v));
                    }
                if (!_look.Has(ScarecrowExtras.Broom) || !own) return;
                {
                    // Held upright by the wrist, bristles up.
                    var at = Reach(s, 0.97f) + Vector3.forward * 0.070f;
                    Vector3 low = at - Y * 0.86f + X * (s * 0.03f), high = at + Y * 0.34f;
                    _c.Rod(low, high, 0.0155f, Split, 0.014f, 10);
                    _c.Lash(at, Y, 0.024f, 4, 0.008f);
                    _c.Lash(high + Y * 0.02f, Y, 0.036f, 5, 0.008f);
                    for (int i = 0; i < 64; i++)
                    {
                        float a = i * 2.39996f, r = Mathf.Sqrt((i + 0.5f) / 64f);
                        var d = Radial(a);
                        _c.Strand(high + d * r * 0.030f - Y * 0.01f, (Y + V(d.x * r * 0.42f, 0f, d.z * r * 0.14f)).normalized, _c.Roll(0.26f, 0.34f), 0f, 0.0062f, new Color(0.70f, 0.50f, 0.22f, 0f));
                    }
                }
            }

            internal void Handful(int k)
            {
                var at = V(_c.Roll(-0.14f, 0.14f), 0.86f + k * 0.085f, _c.Roll(-0.08f, 0.08f));
                for (int i = 0; i < 16; i++)
                    _c.Strand(at + V(_c.Roll(-0.03f, 0.03f), _c.Roll(-0.02f, 0.02f), _c.Roll(-0.03f, 0.03f)), V(_c.Roll(-1f, 1f), _c.Roll(-0.5f, 0.5f), _c.Roll(-1f, 1f)).normalized, _c.Roll(0.10f, 0.20f), 0.01f, 0.0060f);
            }

            internal void Remains()
            {
                // The stump, cut on the slant.
                _c.Rod(-Y * 0.34f, V(0.004f, 0.305f, 0f), 0.050f, Timber, 0.047f);
                _c.Rod(V(0.004f, 0.303f, 0f), V(0.008f, 0.318f, 0f), 0.0465f, Tint(Split, 1.1f), 0.042f, 14);
                for (int i = 0; i < 9; i++)
                {
                    var d = Radial(i * 0.70f) * _c.Roll(0.022f, 0.036f);
                    _c.Rod(d + Y * 0.30f, d * 1.1f + Y * _c.Roll(0.330f, 0.385f), 0.011f, Tint(Split, _c.Roll(0.95f, 1.2f)), 0.002f, 4);
                }
                _c.Lump(V(0.16f, 0.02f, 0.10f), V(0.30f, 0.085f, 0.25f), Tint(Plait, 0.74f), 25f, 0.09f);
                _c.Lump(V(-0.17f, 0.01f, -0.05f), V(0.24f, 0.070f, 0.21f), Tint(Plait, 0.70f), -30f, 0.09f);
                for (int i = 0; i < 300; i++)
                {
                    var d = Radial(_c.Roll(0f, Tau));
                    float r = 0.46f * Mathf.Sqrt(_c.Roll(0f, 1f)), high = 0.105f * (1f - r / 0.5f);
                    _c.Strand(d * r + Y * Mathf.Max(0.012f, high + _c.Roll(-0.01f, 0.012f)), V(_c.Roll(-1f, 1f), _c.Roll(-0.12f, 0.30f), _c.Roll(-1f, 1f)).normalized, _c.Roll(0.12f, 0.28f), 0.05f, 0.0062f);
                }
                // A rag caught on the stump, and another on the straw.
                Vector3 Rag(float u, float v) => V(0.045f + 0.13f * v + 0.02f * Mathf.Sin(u * 5f), 0.27f - 0.17f * v + 0.012f * Mathf.Sin(u * 9f + v * 4f), (u - 0.5f) * Mathf.Lerp(0.09f, 0.20f, v) + 0.02f);
                _c.Woven(Rag, 7, 7, (i, j) => j == 6 && i % 3 == 1 ? new Color(0f, 0f, 0f, -1f) : Pattern(i, j, 2), (u, v) => Rag(u, v) - X, (u, v) => 0.10f * v);
                Vector3 Scrap(float u, float v) => V(-0.33f + 0.26f * u, 0.090f + 0.020f * Mathf.Sin(u * 7f + v * 5f), -0.18f + 0.24f * v + 0.02f * Mathf.Sin(u * 11f));
                _c.Woven(Scrap, 8, 7, (i, j) => Pattern(i, j, 2), (u, v) => Scrap(u, v) - Y);
            }
        }
    }
}
