using System;
using System.Collections.Generic;
using UnityEngine;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    internal enum StaveKind { Stile, Rung, Leg, Brace, Cap }

    /// <summary>A length of wood of a ladder and the joints that hold it: two staves with a joint in common stay together.</summary>
    internal sealed class Stave
    {
        internal StaveKind Kind;
        internal Vector3 A, B;
        internal float Foot, Tip;
        internal Color Dye;
        /// <summary>That end was cut, and shows fresh wood.</summary>
        internal bool CutA, CutB;
        /// <summary>Number of each joint and where along the stave it is, from 0 to 1.</summary>
        internal readonly List<(int joint, float at)> Joints = new List<(int, float)>();

        internal float Length => (B - A).magnitude;
        internal Vector3 At(float t) => Vector3.LerpUnclamped(A, B, t);

        /// <summary>The two halves, a saw's width apart.</summary>
        internal (Stave low, Stave high) Halve(float t)
        {
            var gap = 0.004f / Mathf.Max(0.05f, Length);
            var wide = Mathf.Lerp(Foot, Tip, t);
            var low = new Stave { Kind = Kind, A = A, B = At(t - gap), Foot = Foot, Tip = wide, Dye = Dye, CutA = CutA, CutB = true };
            var high = new Stave { Kind = Kind, A = At(t + gap), B = B, Foot = wide, Tip = Tip, Dye = Dye, CutA = true, CutB = CutB };
            foreach (var (joint, at) in Joints)
                if (at < t) low.Joints.Add((joint, at / t));
                else high.Joints.Add((joint, (at - t) / (1f - t)));
            return (low, high);
        }
    }

    internal sealed partial class CampCraft
    {
        /// <summary>A fruit picker's ladder: a front to climb and two legs behind, on a pin at the top.</summary>
        internal void Ladder(float height)
        {
            var size = V(0.5f, height, 1.2f);
            Blocks.Add(new Block { Centre = Y * (height * 0.5f), Size = size, Turn = Quaternion.identity, Thin = true, Thing = new LooseThing { Standing = LooseStand.Ladder, Size = size } });
        }

        /// <summary>The front and the legs of a ladder, each a frame of its own.</summary>
        internal static (List<Stave> front, List<Stave> back) LadderStaves(float height)
        {
            var front = new List<Stave>();
            var back = new List<Stave>();
            int joint = 0;
            Stave Add(List<Stave> to, StaveKind kind, Vector3 a, Vector3 b, float foot, float tip, Color dye)
            {
                var one = new Stave { Kind = kind, A = a, B = b, Foot = foot, Tip = tip, Dye = dye };
                to.Add(one);
                return one;
            }
            void Join(Stave a, float s, Stave b, float t)
            {
                a.Joints.Add((joint, s));
                b.Joints.Add((joint++, t));
            }

            var stiles = new Stave[2];
            var legs = new Stave[2];
            for (int k = 0; k < 2; k++)
            {
                float s = k * 2 - 1;
                stiles[k] = Add(front, StaveKind.Stile, V(s * 0.245f, -0.05f, 0.56f), V(s * 0.165f, height, 0.010f), 0.031f, 0.025f, Timber);
                legs[k] = Add(back, StaveKind.Leg, V(s * 0.235f, -0.05f, -0.64f), V(s * 0.125f, height - 0.055f, -0.030f), 0.027f, 0.022f, Tint(Timber, 0.90f));
            }
            int rungs = Mathf.RoundToInt(height / 0.30f);
            for (int i = 1; i < rungs; i++)
            {
                float t = (i * height / rungs + 0.05f) / (height + 0.05f);
                Vector3 a = stiles[0].At(t), b = stiles[1].At(t), over = (b - a).normalized * 0.048f;
                var rung = Add(front, StaveKind.Rung, a - over, b + over, 0.0185f, 0.0185f, Split);
                float edge = 0.048f / rung.Length;
                Join(stiles[0], t, rung, edge);
                Join(stiles[1], t, rung, 1f - edge);
            }
            var cap = Add(front, StaveKind.Cap, stiles[0].B + V(-0.055f, 0.012f, 0f), stiles[1].B + V(0.055f, 0.012f, 0f), 0.020f, 0.020f, Split);
            Join(stiles[0], 0.995f, cap, 0.13f);
            Join(stiles[1], 0.995f, cap, 0.87f);
            foreach (var t in new[] { 0.30f, 0.66f, 0.985f })
            {
                Vector3 a = legs[0].At(t), b = legs[1].At(t), over = (b - a).normalized * (t > 0.9f ? 0.075f : 0.035f);
                var brace = Add(back, StaveKind.Brace, a - over, b + over, 0.0165f, 0.0165f, t > 0.9f ? Iron : Tint(Timber, 1.12f));
                float edge = over.magnitude / brace.Length;
                Join(legs[0], t, brace, edge);
                Join(legs[1], t, brace, 1f - edge);
            }
            return (front, back);
        }

        /// <summary>The staves as they are now, bound at their joints and splintered where they were cut.</summary>
        internal static Builder LadderShape(IReadOnlyList<Stave> staves, int salt)
        {
            var c = new CampCraft(null, Vector3.zero, 5200 + salt) { Floor = _ => 0f };
            foreach (var one in staves)
            {
                var way = (one.B - one.A).normalized;
                if (one.Kind == StaveKind.Cap)
                {
                    // The board on top, where the basket stands.
                    c.Plank(one.A, one.B, 0.175f, 0.030f, one.Dye, Y);
                    for (int s = -1; s <= 1; s += 2)
                        if (s < 0 ? !one.CutA : !one.CutB) c.Rod((s < 0 ? one.A : one.B) - way * (s * 0.055f) + Y * 0.012f, (s < 0 ? one.A : one.B) - way * (s * 0.055f) + Y * 0.019f, 0.009f, Iron, 0.007f, 8);
                }
                else c.Rod(one.A, one.B, one.Foot, Tint(one.Dye, c.Roll(0.92f, 1.10f)), one.Tip, one.Kind == StaveKind.Rung ? 10 : 12);
                if (one.Kind == StaveKind.Rung && one.Length > 0.3f)
                    // Feet have worn the middle.
                    c.Rod(Vector3.Lerp(one.A, one.B, 0.34f), Vector3.Lerp(one.A, one.B, 0.66f), one.Foot * 1.03f, Tint(one.Dye, 1.17f), -1f, 10);
                for (int s = -1; s <= 1; s += 2)
                {
                    if (s < 0 ? !one.CutA : !one.CutB) continue;
                    var end = s < 0 ? one.A : one.B;
                    float r = one.Kind == StaveKind.Cap ? 0.013f : s < 0 ? one.Foot : one.Tip;
                    var side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? X : Y).normalized;
                    var up = Vector3.Cross(side, way);
                    c.Rod(end - way * (s * 0.002f), end + way * (s * 0.0035f), r * 0.985f, Tint(Split, 1.16f), r * 0.90f, 12);
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * 1.05f + 0.3f;
                        var at = end + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * (r * 0.62f);
                        c.Rod(at, at + way * (s * c.Roll(0.006f, 0.040f)), r * 0.26f, Tint(Split, c.Roll(0.95f, 1.22f)), 0.0012f, 4);
                    }
                }
            }
            // Cord around every joint that still holds.
            foreach (var post in staves)
            {
                if (post.Kind != StaveKind.Stile && post.Kind != StaveKind.Leg) continue;
                foreach (var (joint, at) in post.Joints)
                foreach (var other in staves)
                {
                    if (other == post || other.Kind == StaveKind.Cap || !other.Joints.Exists(j => j.joint == joint)) continue;
                    var p = post.At(at);
                    var along = (post.B - post.A).normalized;
                    float r = Mathf.Lerp(post.Foot, post.Tip, at) + 0.004f;
                    c.Lash(p + along * 0.028f, along, r, 2, 0.0058f);
                    c.Lash(p - along * 0.028f, along, r, 2, 0.0058f);
                }
            }
            return c.Solid;
        }
    }
}
