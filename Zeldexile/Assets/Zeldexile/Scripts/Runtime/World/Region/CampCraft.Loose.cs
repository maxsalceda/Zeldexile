using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    internal enum LooseKind { Barrel, Pot, Crate, Basket }

    /// <summary>A thing nobody nailed down: what it is, how heavy, what it carries and what it takes to break it.</summary>
    internal sealed class LooseThing
    {
        internal LooseKind Kind;
        internal Vector3 Size;
        internal Color Tint;
        internal string Load = "";
        internal bool Full;
        internal int Look;

        internal bool Brittle => Kind == LooseKind.Pot;
        /// <summary>How many blows of a weapon it stands.</summary>
        internal int Blows => Kind == LooseKind.Pot ? 1 : Kind == LooseKind.Basket ? int.MaxValue : 3;
        /// <summary>Low enough for feet to run into it instead of stopping at it.</summary>
        internal bool Low => Size.y < 0.45f;
        /// <summary>Lying on its side it loses what it holds.</summary>
        internal bool Spills => Full && Load != "castanha";
        internal string Key => $"{Kind}/{Load}/{Full}/{Look}/{Size.x:F2}/{Size.y:F2}/{Size.z:F2}";

        internal float Mass(bool full)
        {
            switch (Kind)
            {
                case LooseKind.Barrel: return full ? 40f : 15f;
                case LooseKind.Pot: return 1.5f + 26f * Size.x * Size.y * Size.z;
                case LooseKind.Crate: return full ? 11f : 4f;
                default: return full ? 5f : 1.5f;
            }
        }

        internal string Name => Kind == LooseKind.Barrel ? "Barril" : Kind == LooseKind.Pot ? "Vaso de barro" : Kind == LooseKind.Crate ? "Caixote" : "Cesto";
    }

    internal sealed partial class CampCraft
    {
        /// <summary>Barrels, pots, crates and baskets standing on the ground of this site are things of their own, which
        /// fall, roll and break, instead of parts of its single mesh.</summary>
        internal bool Loosens;
        // Set while a part of a larger piece is built: a crate on a cart stays on the cart.
        private bool _held;

        private bool Loosen(LooseThing thing, Vector3 at)
        {
            if (!Loosens || _held) return false;
            thing.Look = _rng.Next(3);
            Blocks.Add(new Block { Centre = at + Y * (thing.Size.y * 0.5f), Size = thing.Size, Turn = Quaternion.identity, Thing = thing });
            return true;
        }

        private static string LoadOf(Color fruit) => fruit.g < 0.35f ? "castanha" : fruit.g > 0.65f ? "pera_dourada" : "laranja_vale";
        private static Color DyeOf(string load) => load == "castanha" ? Nut : load == "pera_dourada" ? Pear : Orange;

        // ---------------------------------------------------------------- the shape of each

        /// <summary>The thing on its own foot. full: with what it was found holding.</summary>
        internal static StylizedTree.Builder Shape(LooseThing thing, bool full)
        {
            var c = new CampCraft(null, Vector3.zero, 1200 + thing.Look * 37 + thing.Load.Length) { Floor = _ => 0f };
            switch (thing.Kind)
            {
                case LooseKind.Barrel: c.Barrel(full && thing.Full); break;
                case LooseKind.Pot: c.Pot(Vector3.zero, thing.Size.y / PotHeight, thing.Tint); break;
                case LooseKind.Crate: c.Crate(DyeOf(thing.Load), thing.Size.x, thing.Size.z, thing.Size.y, full && thing.Full); break;
                default: c.Basket(DyeOf(thing.Load), full && thing.Full); break;
            }
            return c.Solid;
        }

        /// <summary>The outline it touches the world with, as rings from foot to rim; none for a box.</summary>
        internal static (float height, float radius)[] Outline(LooseThing thing)
        {
            var s = thing.Size.y / PotHeight;
            switch (thing.Kind)
            {
                case LooseKind.Barrel: return new[] { (0f, 0.232f), (0.14f, 0.267f), (0.40f, 0.298f), (0.66f, 0.267f), (0.80f, 0.232f) };
                case LooseKind.Pot: return new[] { (0f, 0.11f * s), (0.09f * s, 0.17f * s), (0.24f * s, 0.215f * s), (0.33f * s, 0.18f * s), (0.49f * s, 0.125f * s) };
                case LooseKind.Basket: return new[] { (0f, 0.19f), (0.10f, 0.237f), (0.22f, 0.264f), (0.31f, 0.25f) };
                default: return null;
            }
        }

        private const float PotHeight = 0.49f;

        private void Pot(Vector3 p, float s, Color glaze)
        {
            Vessel(p, 14, (0f, 0f, Clay), (0f, 0.11f * s, Clay), (0.09f * s, 0.17f * s, Clay), (0.22f * s, 0.215f * s, glaze), (0.30f * s, 0.20f * s, glaze),
                (0.33f * s, 0.18f * s, Clay), (0.42f * s, 0.10f * s, Clay), (0.46f * s, 0.10f * s, Clay), (0.49f * s, 0.125f * s, Clay), (0.48f * s, 0.10f * s, Char), (0.40f * s, 0f, Char));
        }

        // ---------------------------------------------------------------- what is left of it

        /// <summary>The pieces it breaks into, where they were in it.</summary>
        internal static List<StylizedTree.Builder> Pieces(LooseThing thing)
        {
            var pieces = new List<StylizedTree.Builder>();
            CampCraft Piece()
            {
                var c = new CampCraft(null, Vector3.zero, 1300 + pieces.Count * 7) { Floor = _ => 0f };
                pieces.Add(c.Solid);
                return c;
            }

            if (thing.Kind == LooseKind.Pot)
            {
                var s = thing.Size.y / PotHeight;
                Color inside = Tint(Clay, 0.72f), fresh = Tint(Clay, 1.28f);
                Color glaze = thing.Tint;
                var bands = new[]
                {
                    (new[] { (0f, 0.11f, Clay), (0.09f, 0.17f, Clay), (0.17f, 0.20f, Clay) }, 4, 0.2f),
                    (new[] { (0.17f, 0.20f, glaze), (0.22f, 0.215f, glaze), (0.30f, 0.20f, glaze) }, 5, 0.9f),
                    (new[] { (0.30f, 0.20f, Clay), (0.36f, 0.15f, Clay), (0.42f, 0.10f, Clay), (0.46f, 0.10f, Clay), (0.49f, 0.125f, Clay) }, 3, 1.7f)
                };
                foreach (var (rows, count, from) in bands)
                {
                    for (int i = 0; i < rows.Length; i++) rows[i] = (rows[i].Item1 * s, rows[i].Item2 * s, rows[i].Item3);
                    for (int k = 0; k < count; k++) Piece().Shell(rows, from + k * Tau / count, from + (k + 1) * Tau / count, 0.014f * s, 0.16f, inside, fresh);
                }
                Piece().Vessel(Vector3.zero, 12, (0f, 0f, Clay), (0f, 0.11f * s, fresh), (0.016f * s, 0.10f * s, fresh), (0.016f * s, 0f, inside));
            }
            else if (thing.Kind == LooseKind.Barrel)
            {
                const int staves = 11;
                for (int k = 0; k < staves; k++)
                {
                    var wood = Tint(k % 3 == 0 ? Walnut : Timber, 0.9f + 0.1f * (k % 4));
                    Piece().Shell(new[] { (0f, 0.23f, wood), (0.14f, 0.265f, wood), (0.40f, 0.295f, wood), (0.66f, 0.265f, wood), (0.80f, 0.23f, wood) },
                        k * Tau / staves + 0.02f, (k + 1) * Tau / staves - 0.02f, 0.022f, 0f, Split, Split);
                }
                for (int s = -1; s <= 1; s += 2) Piece().Plank(V(-0.19f, 0.02f, s * 0.10f), V(0.19f, 0.02f, s * 0.10f), 0.19f, 0.02f, Split, Y);
                foreach (var (y, r) in new[] { (0.25f, 0.287f), (0.55f, 0.287f) }) Piece().Ring(Y * y, Y, r, 0.014f, Iron, 14);
            }
            else
            {
                float w = thing.Size.x, d = thing.Size.z, h = thing.Size.y;
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float y = 0.055f + k * (h - 0.05f) / 2.4f;
                        Piece().Plank(V(-w / 2, y, s * d / 2), V(w / 2 * (k == 1 ? 0.2f : 1f), y, s * d / 2), 0.085f, 0.016f, Split, Vector3.forward * s);
                        if (k != 1) Piece().Plank(V(s * w / 2, y, -d / 2), V(s * w / 2, y, d / 2), 0.085f, 0.016f, Split, X * s);
                    }
                    Piece().Plank(V(-w / 2, 0.025f, s * d * 0.25f), V(w / 2, 0.025f, s * d * 0.25f), d * 0.46f, 0.018f, Walnut, Y);
                    Piece().Plank(V(s * (w / 2 - 0.022f), 0f, d * 0.45f), V(s * (w / 2 - 0.022f), h, d * 0.45f), 0.035f, 0.035f, Timber, X);
                }
            }
            return pieces;
        }

        /// <summary>A piece of a round wall, between two angles, as thick as it was: outside, inside and the broken edges.
        /// jag: how far the crack wanders; neighbours share it, so the pieces fit each other.</summary>
        private void Shell((float height, float radius, Color colour)[] rows, float from, float to, float thick, float jag, Color inside, Color edge)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt((to - from) / 0.24f)), last = rows.Length - 1;
            Vector3 At(int i, int j, bool inner)
            {
                float a = Mathf.Lerp(from, to, (float)i / steps);
                if (i == 0 || i == steps) a += jag * Mathf.Sin(j * 2.3f + Mathf.Round(a * 10f));
                return Radial(a) * (rows[j].radius - (inner ? thick : 0f)) + Y * rows[j].height;
            }
            Vector3 Face(int i, int j)
            {
                int low = Mathf.Max(0, j - 1), high = Mathf.Min(last, j + 1);
                return (Radial(Mathf.Lerp(from, to, (float)i / steps)) * (rows[high].height - rows[low].height) + Y * (rows[low].radius - rows[high].radius)).normalized;
            }
            foreach (var inner in new[] { false, true })
            {
                int start = Solid.Vertices.Count, row = steps + 1;
                for (int j = 0; j <= last; j++)
                for (int i = 0; i <= steps; i++)
                {
                    int p = Solid.Add(At(i, j, inner), Face(i, j) * (inner ? -1f : 1f), inner ? inside : rows[j].colour, default, new Vector2(rows[j].height, i * 0.07f));
                    if (i > 0 && j > 0) Quad(Solid, p - row - 1, p - 1, p, p - row);
                }
            }
            void Crack(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int p = Solid.Add(a, normal, edge, default, new Vector2(0f, 0f));
                Solid.Add(b, normal, edge, default, new Vector2(0.05f, 0f));
                Solid.Add(c, normal, edge, default, new Vector2(0.05f, 0.02f));
                Solid.Add(d, normal, edge, default, new Vector2(0f, 0.02f));
                Quad(Solid, p, p + 1, p + 2, p + 3);
            }
            for (int j = 1; j <= last; j++)
            foreach (var i in new[] { 0, steps })
            {
                var side = Vector3.Cross(Y, Radial(Mathf.Lerp(from, to, (float)i / steps))) * (i == 0 ? 1f : -1f);
                Crack(At(i, j - 1, false), At(i, j, false), At(i, j, true), At(i, j - 1, true), side);
            }
            for (int i = 1; i <= steps; i++)
            foreach (var j in new[] { 0, last })
                Crack(At(i - 1, j, false), At(i, j, false), At(i, j, true), At(i - 1, j, true), j == 0 ? -Y : Y);
        }
    }
}
