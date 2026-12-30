using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    public static partial class StylizedTree
    {
        /// <summary>One piece of wood along a smooth curve.</summary>
        private sealed class Timber
        {
            /// <summary>Points the curve passes through and the radius at each one.</summary>
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<float> Radii = new List<float>();
            public int Sides = 8;
            public int Rings = 8;
            /// <summary>Buttresses at the foot (trunks only): how far they spread and up to which height.</summary>
            public float Flare, FlareHeight = 1f;
            public int Toes = 5;
            public float Turn;
            /// <summary>Unevenness of the surface, as a share of the radius.</summary>
            public float Knots = 0.06f;
            /// <summary>Wind sway at the start and at the end.</summary>
            public float SwayFrom, SwayTo = 0.15f;
            /// <summary>Darkening toward the end, where the crown covers the wood.</summary>
            public float ShadeTo = 1f;
            /// <summary>Scars of fallen leaves on a palm, joints on a cane: every other ring this much darker.</summary>
            public float Bands;

            public Timber Through(Vector3 p, float radius)
            {
                Points.Add(p);
                Radii.Add(radius);
                return this;
            }
        }

        private static Vector3 Along(List<Vector3> p, float t)
        {
            var last = p.Count - 1;
            var x = Mathf.Clamp01(t) * last;
            var i = Mathf.Min(last - 1, (int)x);
            x -= i;
            var b = p[i];
            var c = p[i + 1];
            var a = i > 0 ? p[i - 1] : b * 2f - c;
            var d = i + 2 <= last ? p[i + 2] : c * 2f - b;
            return 0.5f * (2f * b + (c - a) * x + (2f * a - 5f * b + 4f * c - d) * (x * x) + (3f * b - a - 3f * c + d) * (x * x * x));
        }

        private static float RadiusAlong(List<float> r, float t)
        {
            var x = Mathf.Clamp01(t) * (r.Count - 1);
            var i = Mathf.Min(r.Count - 2, (int)x);
            return Mathf.Lerp(r[i], r[i + 1], x - i);
        }

        /// <summary>
        /// Smooth wood: a curve, a parallel-transported frame, an uneven round section and normals taken from the
        /// finished surface, so buttresses and knots catch the light. The bark texture wraps it without a seam.
        /// </summary>
        private static void Wood(Builder b, Timber w, Color low, Color high)
        {
            int sides = w.Sides, rings = w.Rings;
            var at = new Vector3[rings + 1];
            var radius = new float[rings + 1];
            var grid = new Vector3[rings + 1, sides + 1];
            var run = new float[rings + 1];
            var flared = w.Flare > 0f;
            for (var i = 0; i <= rings; i++)
            {
                // A trunk spends more rings on its foot, where the buttresses bend the surface.
                var t = i / (float)rings;
                if (flared) t = Mathf.Lerp(t, t * t, 0.55f);
                at[i] = Along(w.Points, t);
                radius[i] = RadiusAlong(w.Radii, t);
                if (i > 0) run[i] = run[i - 1] + Vector3.Distance(at[i], at[i - 1]);
            }

            var side = Vector3.right;
            for (var i = 0; i <= rings; i++)
            {
                var dir = (at[Mathf.Min(rings, i + 1)] - at[Mathf.Max(0, i - 1)]).normalized;
                side = Vector3.ProjectOnPlane(side, dir);
                if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(dir, Vector3.forward);
                if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(dir, Vector3.up);
                side.Normalize();
                var up = Vector3.Cross(side, dir).normalized;
                var foot = flared ? Mathf.Clamp01(1f - Mathf.Max(0f, at[i].y) / w.FlareHeight) : 0f;
                foot *= foot;
                for (var s = 0; s <= sides; s++)
                {
                    var a = s % sides * Mathf.PI * 2f / sides;
                    var radial = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    var r = radius[i];
                    if (w.Knots > 0f)
                        r *= 1f + (Noise(new Vector3(Mathf.Cos(a) * 1.7f, run[i] * 0.55f / Mathf.Max(0.05f, w.Radii[0]) + w.Turn, Mathf.Sin(a) * 1.7f)) - 0.5f) * 2f * w.Knots;
                    if (foot > 0f)
                    {
                        // Uneven toes: each with its own reach, deep folds between them.
                        var toe = (a + w.Turn) * w.Toes;
                        var which = Mathf.FloorToInt(toe / (Mathf.PI * 2f) + 0.5f);
                        var reach = 0.75f + 0.5f * Hash((which % w.Toes + w.Toes) % w.Toes, w.Toes, 41);
                        var ridge = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(toe), 1.6f);
                        r *= 1f + foot * w.Flare * (0.28f + ridge * reach);
                    }
                    grid[i, s] = at[i] + radial * r;
                }
            }

            // Whole turns of the texture around the thickest part; length follows the same scale.
            var around = Mathf.Max(1, Mathf.RoundToInt(Mathf.PI * 2f * w.Radii[0] / 0.95f));
            var stretch = around / (Mathf.PI * 2f * Mathf.Max(0.02f, w.Radii[0])) * 0.5f;
            var start = b.Vertices.Count;
            var middle = (at[0] + at[rings]) * 0.5f;
            var center = new Vector4(middle.x, middle.y, middle.z, 1f);
            var total = Mathf.Max(0.01f, run[rings]);
            for (var i = 0; i <= rings; i++)
            for (var s = 0; s <= sides; s++)
            {
                var k = s % sides;
                var along = grid[Mathf.Min(rings, i + 1), k] - grid[Mathf.Max(0, i - 1), k];
                var across = grid[i, (k + 1) % sides] - grid[i, (k + sides - 1) % sides];
                var n = Vector3.Cross(across, along).normalized;
                if (Vector3.Dot(n, grid[i, k] - at[i]) < 0f) n = -n;
                var t = run[i] / total;
                // Folds between the buttresses sit in shade; ridges stay bright.
                var proud = (grid[i, k] - at[i]).magnitude / Mathf.Max(0.001f, radius[i]) - 1f;
                var shade = Mathf.Clamp(0.94f + proud * 0.42f, 0.7f, 1.12f) * Mathf.Lerp(1f, w.ShadeTo, t * t);
                if (w.Bands > 0f && (i & 1) == 1) shade *= 1f - w.Bands;
                var c = Color.Lerp(low, high, Mathf.Clamp01(t * 3f)) * shade;
                c.a = Mathf.Lerp(w.SwayFrom, w.SwayTo, t);
                b.Add(grid[i, s], n, c, center, new Vector2(0.5f, -3f), new Vector4(s / (float)sides * around, run[i] * stretch, shade, -1f));
            }

            for (var i = 0; i < rings; i++)
            for (var s = 0; s < sides; s++)
            {
                var a0 = start + i * (sides + 1) + s;
                var b0 = a0 + sides + 1;
                var axis = (at[i] + at[i + 1]) * 0.5f;
                b.Tri(a0, b0, a0 + 1, axis);
                b.Tri(a0 + 1, b0, b0 + 1, axis);
            }

            // Close a blunt end; tapered tips close by themselves.
            if (radius[rings] < 0.02f) return;
            var lastRing = start + rings * (sides + 1);
            for (var s = 1; s < sides - 1; s++) b.Tri(lastRing, lastRing + s, lastRing + s + 1, at[rings - 1]);
        }

        // +Z runs from buried tip to trunk collar. ForestFloor scales the axis to
        // each slope, while the flared section retains the trunk's radial scale.
        private static Mesh Root(string name)
        {
            var b = new Builder();
            var w = new Timber { Sides = 7, Rings = 7, Knots = 0.10f, SwayTo = 0f }
                .Through(Vector3.zero, 0.05f)
                .Through(new Vector3(0.16f, 0.02f, 0.24f), 0.17f)
                .Through(new Vector3(0.04f, -0.10f, 0.50f), 0.27f)
                .Through(new Vector3(-0.07f, -0.16f, 0.76f), 0.37f)
                .Through(Vector3.forward, 0.36f);
            Wood(b, w, NaturePalette.Slot("barkdark"), NaturePalette.Slot("bark"));
            return Finish(b, name);
        }
    }
}
