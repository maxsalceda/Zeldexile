using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    public static partial class StylizedTree
    {
        /// <summary>A stretch of a buttress, to be walked against.</summary>
        internal struct ButtressWall
        {
            public Vector3 Middle, Size;
            public Quaternion Turn;
        }

        /// <summary>
        /// The plank roots of a forest giant: walls of living wood that leave the trunk high up, run out over the real
        /// ground in slow curves and end as roots. Built around the foot of the trunk, wearing the bark of the trees.
        /// </summary>
        /// <param name="open">Heading (radians, from +X towards +Z) kept free for who arrives.</param>
        internal static Mesh Buttresses(string name, float trunk, float open, int seed, Func<float, float, float> ground, List<ButtressWall> walls)
        {
            const int fins = 9, steps = 26, across = 12;
            var b = new Builder();
            // The grey of the trunk they carry, not the brown of the small roots.
            Color Grey(Color c) => new Color(c.r * 1.10f, c.g * 1.52f, c.b * 1.92f, c.a);
            Color low = Grey(NaturePalette.Slot("barkdark")), high = Grey(NaturePalette.Slot("bark"));
            for (var f = 0; f < fins; f++)
            {
                float Own(int k) => Hash(f + seed, k, 57);
                // Two fins leave between them the way in.
                var angle = open + 0.42f + (Mathf.PI * 2f - 0.84f) * (f + 0.30f * (Own(1) - 0.5f) * (f > 0 && f < fins - 1 ? 1f : 0f)) / (fins - 1f);
                var big = f % 2 == 0;
                float reach = trunk * (big ? 3.3f + 1.7f * Own(2) : 2.2f + 0.8f * Own(2)), tall = trunk * (big ? 2.1f + 0.9f * Own(3) : 1.2f + 0.6f * Own(3));
                float bend = (Own(4) - 0.5f) * 1.5f * trunk, phase = Own(5) * 6f;
                var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var side = new Vector3(-way.z, 0f, way.x);

                Vector3 Line(float s) => way * Mathf.Lerp(trunk * 0.45f, reach, s) + side * (bend * s * s + 0.16f * trunk * Mathf.Sin(s * 7f + phase) * s);
                float Crest(float s) => tall * Mathf.Pow(1f - s, 1.9f) * (1f + 0.10f * Mathf.Sin(s * 11f + phase)) + trunk * 0.20f * Mathf.Pow(1f - s, 0.6f);
                Vector3 At(int i, int j)
                {
                    float s = i / (float)steps, q = 2f * j / across - 1f, m = Mathf.Abs(q);
                    var p = Line(s);
                    // A wide foot, a thin waist, a rounded back.
                    float foot = trunk * Mathf.Lerp(0.34f, 0.10f, s), back = trunk * Mathf.Lerp(0.085f, 0.05f, s);
                    float off = Mathf.Sign(q) * (m < 0.34f ? back * Mathf.Sin(m / 0.34f * Mathf.PI * 0.5f) : Mathf.Lerp(back, foot, Mathf.Pow((m - 0.34f) / 0.66f, 2.6f)));
                    float rise = m < 0.34f ? 1f - 0.10f * m * m / 0.1156f : Mathf.Lerp(0.90f, 0f, (m - 0.34f) / 0.66f);
                    p += side * off;
                    float soil = ground(p.x, p.z) - 0.14f - 0.25f * Mathf.Pow(s, 8f) * trunk;
                    p.y = soil + (Crest(s) + 0.14f) * rise;
                    float grain = 0.030f * trunk * (Noise(new Vector3(s * 9f, q * 2.4f, f * 3.1f)) - 0.5f);
                    return p + side * (Mathf.Sign(q) * grain * (1f - m * m));
                }

                var start = b.Vertices.Count;
                var center = new Vector4(way.x * trunk, trunk, way.z * trunk, 1f);
                var run = 0f;
                for (var i = 0; i <= steps; i++)
                {
                    if (i > 0) run += Vector3.Distance(Line(i / (float)steps), Line((i - 1) / (float)steps));
                    var girth = 0f;
                    for (var j = 0; j <= across; j++)
                    {
                        var p = At(i, j);
                        if (j > 0) girth += Vector3.Distance(p, At(i, j - 1));
                        var n = Vector3.Cross(At(Mathf.Min(steps, i + 1), j) - At(Mathf.Max(0, i - 1), j), At(i, Mathf.Min(across, j + 1)) - At(i, Mathf.Max(0, j - 1))).normalized;
                        var outward = side * (2f * j / across - 1f) + Vector3.up * 0.4f;
                        if (Vector3.Dot(n, outward) < 0f) n = -n;
                        var m = Mathf.Abs(2f * j / across - 1f);
                        // Damp and dark at the foot, worn pale along the back.
                        var shade = Mathf.Lerp(1.10f, 0.70f, Mathf.SmoothStep(0f, 1f, m)) * Mathf.Lerp(0.88f, 1.04f, Mathf.Clamp01(i / 8f));
                        var c = Color.Lerp(high, low, m * m) * shade;
                        c.a = 0f;
                        b.Add(p, n, c, center, new Vector2(0.5f, -3f), new Vector4(girth / 0.95f, run * 0.53f, shade, -1f));
                    }
                }
                for (var i = 0; i < steps; i++)
                for (var j = 0; j < across; j++)
                {
                    int a0 = start + i * (across + 1) + j, b0 = a0 + across + 1;
                    var axis = Line((i + 0.5f) / steps);
                    axis.y = (b.Vertices[a0].y + b.Vertices[b0 + 1].y) * 0.5f - 0.3f * trunk;
                    b.Tri(a0, b0, a0 + 1, axis);
                    b.Tri(a0 + 1, b0, b0 + 1, axis);
                }

                for (var k = 0; k < 4; k++)
                {
                    float s0 = 0.14f + k * 0.20f, s1 = s0 + 0.20f;
                    Vector3 from = Line(s0), to = Line(s1), mid = (from + to) * 0.5f;
                    float h = Crest((s0 + s1) * 0.5f) * 0.94f;
                    if (h < 0.12f) continue;
                    mid.y = ground(mid.x, mid.z) + h * 0.5f - 0.1f;
                    walls.Add(new ButtressWall { Middle = mid, Size = new Vector3(trunk * 0.24f, h + 0.2f, (to - from).magnitude + 0.1f), Turn = Quaternion.LookRotation(to - from) });
                }
            }

            return Finish(b, name);
        }
    }
}
