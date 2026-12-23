using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>The three plans: the stone tavern, the araucaria manor and the barn.</summary>
    internal sealed partial class HouseCraft
    {
        internal struct Door
        {
            /// <summary>Foot of the hinge; the closed leaf runs from it along +x of the house.</summary>
            public Vector3 Hinge;
            public float Width, Height, Thick;
            public Color Board, Strap;
        }

        internal readonly List<Door> Doors = new List<Door>();
        /// <summary>Tops of the flues, where the smoke leaves.</summary>
        internal readonly List<Vector3> Flues = new List<Vector3>();
        internal float Width, Depth, Height, Rise, Thick;
        /// <summary>Floor over the ground, floor of the loft, and the edge where the loft ends (it runs from here to +x or to -z).</summary>
        internal const float Floor = 0.16f;
        internal float Loft, LoftEdge;
        /// <summary>Where the fire burns, on the floor of the hearth, and which way it looks.</summary>
        internal Vector3 Hearth;
        internal float HearthYaw;
        internal float StairZ, StairFoot;
        internal bool AlongWidth = true;

        internal float InX => Width * 0.5f - Thick;
        internal float InZ => Depth * 0.5f - Thick;
        internal const float StairWidth = 1.15f;

        private Wall _front, _back, _left, _right;

        internal struct Wear
        {
            public Color Stone, Mortar, Quoin, Wood, Trim, Shutter, Roof, Plaster, Boards;
            public Tiles Tile;
        }

        internal Wear Look;

        internal static HouseCraft Raise(BuildingSite site)
        {
            var craft = new HouseCraft(site.Id.Length * 131 + site.Look * 17 + (int)site.U);
            craft.Width = site.Width;
            craft.Depth = site.Depth;
            craft.Look = Dress(site.Kind, site.Look);
            if (site.Kind == BuildingKind.Tavern) craft.Tavern();
            else if (site.Kind == BuildingKind.Manor) craft.Manor();
            else craft.Barn();
            return craft;
        }

        private static Wear Dress(BuildingKind kind, int look)
        {
            var w = new Wear
            {
                Stone = C(0.53f, 0.49f, 0.43f, Rock), Mortar = C(0.35f, 0.31f, 0.26f, Rock), Quoin = C(0.63f, 0.58f, 0.49f, Rock), Wood = Oak, Trim = C(0.88f, 0.82f, 0.68f, Paint),
                Shutter = C(0.10f, 0.40f, 0.42f, Paint), Roof = C(0.70f, 0.33f, 0.19f, Clay), Plaster = White, Boards = C(0.80f, 0.60f, 0.27f, Paint), Tile = Tiles.Colonial
            };
            if (kind == BuildingKind.Tavern)
            {
                if (look == 1)
                {
                    w.Stone = C(0.45f, 0.48f, 0.51f, Rock);
                    w.Quoin = C(0.60f, 0.60f, 0.57f, Rock);
                    w.Mortar = C(0.30f, 0.30f, 0.30f, Rock);
                    w.Shutter = C(0.17f, 0.30f, 0.50f, Paint);
                    w.Roof = C(0.62f, 0.29f, 0.19f, Clay);
                }
                else if (look == 2)
                {
                    w.Stone = C(0.50f, 0.42f, 0.35f, Rock);
                    w.Quoin = C(0.58f, 0.50f, 0.42f, Rock);
                    w.Shutter = C(0.62f, 0.19f, 0.12f, Paint);
                    w.Roof = C(0.73f, 0.39f, 0.23f, Clay);
                }
                return w;
            }

            if (kind == BuildingKind.Barn)
            {
                w.Boards = C(0.50f, 0.34f, 0.22f, Bare);
                w.Trim = C(0.36f, 0.22f, 0.13f, Bare);
                w.Roof = C(0.45f, 0.36f, 0.28f, Clay);
                w.Tile = Tiles.Shingles;
                return w;
            }

            switch (look)
            {
                case 0:
                    w.Boards = C(0.86f, 0.63f, 0.25f, Paint);
                    w.Tile = Tiles.Scales;
                    w.Roof = C(0.64f, 0.27f, 0.17f, Clay);
                    break;
                case 1:
                    w.Boards = C(0.47f, 0.60f, 0.42f, Paint);
                    w.Shutter = C(0.60f, 0.20f, 0.13f, Paint);
                    w.Tile = Tiles.Scales;
                    w.Roof = C(0.42f, 0.29f, 0.25f, Clay);
                    break;
                case 2:
                    w.Boards = C(0.40f, 0.55f, 0.64f, Paint);
                    w.Shutter = C(0.92f, 0.72f, 0.26f, Paint);
                    w.Tile = Tiles.Shingles;
                    w.Roof = C(0.44f, 0.38f, 0.33f, Clay);
                    break;
                default:
                    w.Boards = C(0.72f, 0.31f, 0.20f, Paint);
                    w.Shutter = C(0.20f, 0.42f, 0.30f, Paint);
                    w.Tile = Tiles.Colonial;
                    w.Roof = C(0.66f, 0.34f, 0.21f, Clay);
                    break;
            }
            return w;
        }

        private void Shell(float height, float rise, float thick, bool alongWidth)
        {
            Height = height;
            Rise = rise;
            Thick = thick;
            AlongWidth = alongWidth;
            _front = new Wall(Vector3.forward, Depth * 0.5f, Width, height, alongWidth ? 0f : rise, thick);
            _back = new Wall(Vector3.back, Depth * 0.5f, Width, height, alongWidth ? 0f : rise, thick);
            _left = new Wall(Vector3.left, Width * 0.5f, Depth, height, alongWidth ? rise : 0f, thick);
            _right = new Wall(Vector3.right, Width * 0.5f, Depth, height, alongWidth ? rise : 0f, thick);
        }

        private Wall[] Walls => new[] { _front, _back, _left, _right };

        /// <summary>Every opening people walk through, for whoever climbs the walls around it.</summary>
        internal IEnumerable<(Vector3 centre, Vector3 outward, float wide, float tall)> Gates()
        {
            foreach (var wall in Walls)
            foreach (var h in wall.Holes)
                if (h.Kind == HoleKind.Door) yield return (wall.At(h.Middle, (h.Y0 + h.Y1) * 0.5f, -wall.Thick * 0.5f), wall.Out, h.X1 - h.X0, h.Y1 - h.Y0);
        }

        /// <summary>The top of the eave walls, which the eye meets from inside under the rafters.</summary>
        private void Caps(Color c)
        {
            foreach (var w in Walls)
                if (w.Rise <= 0f)
                    Quad(Near, w.At(0f, w.Height), w.At(w.Length, w.Height), w.At(w.Length, w.Height, -w.Thick), w.At(0f, w.Height, -w.Thick), Y, c, w.Right);
        }

        /// <summary>Two slopes with rafters, bargeboards and a ridge.</summary>
        private void Roof(float eaves, float verge, Color barge, float every = 0.95f)
        {
            float half = (AlongWidth ? Depth : Width) * 0.5f, run = (AlongWidth ? Width : Depth) + verge * 2f;
            var slope = Mathf.Atan2(Rise, half);
            float cos = Mathf.Cos(slope), sin = Mathf.Sin(slope), length = (half + eaves) / cos, lift = 0.11f / cos;
            var along = AlongWidth ? Vector3.right : Vector3.forward;
            var top = Y * (Height + Rise + lift);
            for (var s = -1; s <= 1; s += 2)
            {
                var down = (AlongWidth ? Vector3.forward : Vector3.right) * (s * cos) - Y * sin;
                var n = (AlongWidth ? Vector3.forward : Vector3.right) * (s * sin) + Y * cos;
                Cover(top - along * (run * 0.5f), along, down, run, length, Look.Tile, Look.Roof);
                var rafters = Mathf.RoundToInt(run / every);
                for (var k = 0; k <= rafters; k++)
                {
                    var foot = top + along * (Mathf.Lerp(-run * 0.5f + 0.10f, run * 0.5f - 0.10f, (float)k / rafters)) - n * 0.155f;
                    Beam(Near, foot + down * 0.05f, foot + down * (length - 0.05f), 0.085f, 0.13f, Tint(Oak, 0.92f), n, 0.012f);
                }
                foreach (var e in new[] { -1f, 1f })
                {
                    var edge = top + along * (e * (run * 0.5f + 0.025f)) - n * 0.09f;
                    Beam(Near, edge, edge + down * length, 0.045f, 0.23f, barge, n, 0.010f);
                    Beam(Far, edge, edge + down * length, 0.05f, 0.23f, barge, n, 0f);
                }
                Hull(top + down * (length * 0.5f) - n * 0.01f, V(run * 0.5f, 0.085f, length * 0.5f), Quaternion.LookRotation(down, n));
            }
            Ridge(top + Y * 0.02f - along * (run * 0.5f + 0.02f), top + Y * 0.02f + along * (run * 0.5f + 0.02f), Look.Tile == Tiles.Shingles ? Tint(Look.Roof, 0.85f) : Look.Roof);
        }

        /// <summary>A chimney breast that narrows into a stack, stone by stone.</summary>
        private void Chimney(Vector3 foot, float wide, float deep, float shoulder, float stackWide, float stackDeep, float top)
        {
            void Shaft(float w, float d, float y0, float y1, Vector3 at)
            {
                foreach (var (o, reach, length) in new[] { (Vector3.forward, w * 0.5f, d), (Vector3.back, w * 0.5f, d), (Vector3.left, d * 0.5f, w), (Vector3.right, d * 0.5f, w) })
                {
                    var wall = new Wall(o, reach, length, y1, 0f, 0.1f);
                    wall.Foot += at;
                    Masonry(wall, y0, y1, Look.Stone, Look.Mortar, 0.82f);
                    Plain(Far, wall, 0.03f, Tint(Look.Stone, 0.97f), false, y0, y1);
                }
                Hull(at + Y * ((y0 + y1) * 0.5f), V(d * 0.5f, (y1 - y0) * 0.5f, w * 0.5f), Quaternion.identity);
            }

            Shaft(wide, deep, -0.2f, shoulder, foot);
            var stack = foot;
            // Sloping shoulders of flat stones, like steps, up to the stack.
            const int steps = 4;
            for (var k = 0; k < steps; k++)
            {
                float t = (k + 0.5f) / steps, w = Mathf.Lerp(wide, stackWide, t) * 0.5f + 0.05f, d = Mathf.Lerp(deep, stackDeep, t) * 0.5f + 0.04f;
                Block(Near, foot + Y * (shoulder + 0.09f + k * 0.17f), V(d, 0.088f, w), Quaternion.identity, 0.03f, Tint(Look.Quoin, Roll(0.86f, 1.05f)), 0.008f);
                Block(Far, foot + Y * (shoulder + 0.09f + k * 0.17f), V(d, 0.088f, w), Quaternion.identity, 0f, Look.Quoin);
            }
            Shaft(stackWide, stackDeep, shoulder + steps * 0.17f, top, stack);
            foreach (var (y, grow) in new[] { (top + 0.05f, 0.09f), (top - 0.42f, 0.05f) })
            {
                Block(Near, stack + Y * y, V(stackDeep * 0.5f + grow, 0.055f, stackWide * 0.5f + grow), Quaternion.identity, 0.02f, Look.Quoin, 0.006f);
                Block(Far, stack + Y * y, V(stackDeep * 0.5f + grow, 0.055f, stackWide * 0.5f + grow), Quaternion.identity, 0f, Look.Quoin);
            }
            Block(Near, stack + Y * (top + 0.112f), V(stackDeep * 0.5f - 0.12f, 0.02f, stackWide * 0.5f - 0.12f), Quaternion.identity, 0f, C(0.06f, 0.05f, 0.05f, Rock));
            // Four stones hold a slab over the flue.
            for (var k = 0; k < 4; k++)
                Block(Near, stack + V((k % 2 * 2 - 1) * (stackDeep * 0.5f - 0.02f), top + 0.24f, (k / 2 * 2 - 1) * (stackWide * 0.5f - 0.02f)), V(0.085f, 0.14f, 0.085f), Quaternion.identity, 0.02f, Look.Quoin, 0.01f);
            Block(Near, stack + Y * (top + 0.42f), V(stackDeep * 0.5f + 0.13f, 0.05f, stackWide * 0.5f + 0.13f), Quaternion.Euler(0f, 0f, 2f), 0.02f, Tint(Look.Quoin, 0.9f), 0.01f);
            Block(Far, stack + Y * (top + 0.42f), V(stackDeep * 0.5f + 0.13f, 0.05f, stackWide * 0.5f + 0.13f), Quaternion.identity, 0f, Tint(Look.Quoin, 0.9f));
            Flues.Add(stack + Y * (top + 0.55f));
        }

        private void FrontDoor(Wall w, Hole h, float yaw)
        {
            DoorFrame(w, h, Tint(Oak, 0.85f));
            if (w != _front) return;
            var z = Depth * 0.5f - Mathf.Min(0.12f, Thick * 0.5f);
            // The front wall is measured from the right of the house, so its X1 is the left jamb.
            Doors.Add(new Door
            {
                Hinge = V(w.At(h.X1, 0f).x + 0.115f, Floor, z), Width = h.X1 - h.X0 - 0.23f, Height = h.Y1 - Floor - 0.125f, Thick = 0.07f,
                Board = Look.Shutter.a > 0.55f ? Tint(Look.Shutter, 0.95f) : Oak, Strap = Iron
            });
        }

        /// <summary>Flat stones of every size, worn by boots.</summary>
        private void Flagstones(float x0, float x1, float z0, float z1, Color c)
        {
            Quad(Near, V(x0, Floor - 0.022f, z0), V(x0, Floor - 0.022f, z1), V(x1, Floor - 0.022f, z1), V(x1, Floor - 0.022f, z0), Y, Tint(c, 0.42f), Vector3.right);
            var rows = Mathf.RoundToInt((z1 - z0) / 0.62f);
            var deep = Shares(rows, 0.28f);
            var z = z0;
            for (var r = 0; r < rows; r++)
            {
                var next = z + deep[r] * (z1 - z0);
                var count = Mathf.RoundToInt((x1 - x0) / 0.80f);
                var wide = Shares(count, 0.42f);
                var x = x0;
                for (var k = 0; k < count; k++)
                {
                    var to = x + wide[k] * (x1 - x0);
                    float g() => 0.010f + Roll(0f, 0.022f);
                    var tone = Tint(c, Roll(0.82f, 1.14f));
                    if (_rng.Next(5) == 0) tone = Color.Lerp(tone, C(0.52f, 0.40f, 0.28f, Rock), 0.45f);
                    Slab(Near, V(x + g(), Floor, z + g()), V(x + g(), Floor, next - g()), V(to - g(), Floor, next - g()), V(to - g(), Floor, z + g()), Y, 0.03f, 0.016f, tone, Vector3.right, 0.10f);
                    x = to;
                }
                z = next;
            }
            HullTo(V(x0 - 0.05f, -0.35f, z0 - 0.05f), V(x1 + 0.05f, Floor, z1 + 0.05f));
        }

        /// <summary>The threshold in the thickness of the wall and the stone in front of it.</summary>
        private void Doorstep(float x, float width, Color c)
        {
            var z = Depth * 0.5f;
            Block(Near, V(x, Floor * 0.5f - 0.04f, z - Thick * 0.5f + 0.02f), V(width * 0.5f + 0.02f, Floor * 0.5f + 0.045f, Thick * 0.5f + 0.06f), Quaternion.identity, 0.02f, Tint(c, 0.92f));
            Block(Near, V(x, 0.02f, z + 0.46f), V(width * 0.5f + 0.34f, 0.085f, 0.42f), Quaternion.identity, 0.03f, c, 0.01f);
            Block(Far, V(x, 0.02f, z + 0.46f), V(width * 0.5f + 0.34f, 0.085f, 0.42f), Quaternion.identity, 0f, c);
            HullTo(V(x - width * 0.5f - 0.05f, -0.3f, z - Thick - 0.05f), V(x + width * 0.5f + 0.05f, Floor, z + 0.06f));
            HullTo(V(x - width * 0.5f - 0.34f, -0.3f, z), V(x + width * 0.5f + 0.34f, 0.105f, z + 0.88f));
        }

        /// <summary>Tie beams, king posts and braces under the ridge.</summary>
        private void Trusses(Color c, params float[] places)
        {
            var half = AlongWidth ? InZ : InX;
            Vector3 P(float at, float y, float side) => AlongWidth ? V(at, y, side) : V(side, y, at);
            var up = AlongWidth ? Vector3.right : Vector3.forward;
            var ridge = Height + Rise - 0.18f;
            foreach (var at in places)
            {
                Beam(Near, P(at, Height - 0.02f, -half - 0.12f), P(at, Height - 0.02f, half + 0.12f), 0.20f, 0.24f, c, Y, 0.03f);
                Beam(Near, P(at, Height + 0.08f, 0f), P(at, ridge, 0f), 0.17f, 0.17f, c, up, 0.025f);
                for (var s = -1; s <= 1; s += 2)
                {
                    Beam(Near, P(at, Height + 0.32f, 0.04f * s), P(at, Height + Rise * 0.56f, s * half * 0.42f), 0.11f, 0.12f, c, up, 0.018f);
                    Beam(Near, P(at, Height - 0.85f, s * (half - 0.03f)), P(at, Height - 0.10f, s * (half - 0.72f)), 0.11f, 0.13f, c, up, 0.018f);
                }
            }
            var run = (AlongWidth ? InX : InZ) + 0.05f;
            Beam(Near, P(-run, ridge + 0.03f, 0f), P(run, ridge + 0.03f, 0f), 0.15f, 0.20f, c, Y, 0.02f);
            for (var s = -1; s <= 1; s += 2)
            {
                var side = half * 0.45f;
                var y = Height + Rise * (1f - side / ((AlongWidth ? Depth : Width) * 0.5f)) - 0.20f;
                Beam(Near, P(-run, y, s * side), P(run, y, s * side), 0.13f, 0.15f, c, Y, 0.02f);
            }
        }

        /// <summary>The loft over the right end of the hall: joists, boards, posts, a rail and its stairs along the back.</summary>
        private void LoftOver(float edge, float y, Color boards, Color beams, float stairZ)
        {
            Loft = y;
            LoftEdge = edge;
            StairZ = stairZ;
            var length = (y - Floor) / Mathf.Tan(34.5f * Mathf.Deg2Rad);
            StairFoot = edge - length;
            Boards(edge, InX, -InZ, InZ, y, boards, true);
            HullTo(V(edge, y - 0.16f, -InZ - 0.05f), V(InX + 0.05f, y, InZ + 0.05f));
            var joists = Mathf.RoundToInt((InX - edge) / 0.85f);
            for (var k = 0; k <= joists; k++)
            {
                var x = Mathf.Lerp(edge + 0.10f, InX - 0.12f, (float)k / joists);
                var girder = k == 0;
                Beam(Near, V(x, y - (girder ? 0.20f : 0.13f), -InZ - 0.08f), V(x, y - (girder ? 0.20f : 0.13f), InZ + 0.08f), girder ? 0.20f : 0.10f, girder ? 0.30f : 0.17f, beams, Y, 0.02f);
            }
            foreach (var z in new[] { InZ * 0.36f, -InZ * 0.30f })
            {
                Beam(Near, V(edge + 0.10f, Floor, z), V(edge + 0.10f, y - 0.32f, z), 0.18f, 0.18f, beams, Vector3.right, 0.03f);
                for (var s = -1; s <= 1; s += 2) Beam(Near, V(edge + 0.10f, y - 0.95f, z), V(edge + 0.10f, y - 0.34f, z + s * 0.58f), 0.10f, 0.11f, beams, Vector3.right, 0.02f);
                Hull(V(edge + 0.10f, y * 0.5f, z), V(0.10f, y * 0.5f, 0.10f), Quaternion.identity);
            }
            var lane = StairWidth * 0.5f + 0.06f;
            Rail(V(edge + 0.05f, y, stairZ + lane), V(edge + 0.05f, y, InZ - 0.02f), Tint(beams, 1.1f));
            if (InZ + stairZ - lane > 0.4f) Rail(V(edge + 0.05f, y, -InZ + 0.02f), V(edge + 0.05f, y, stairZ - lane), Tint(beams, 1.1f));
            Stairs(StairFoot, edge, stairZ, StairWidth, Floor, y, 1f, Tint(boards, 1.05f));
        }

        // ---------------------------------------------------------------- the stone tavern

        internal const float TavernDoor = 1.2f;

        private void Tavern()
        {
            const float thick = 0.5f;
            Shell(3.6f, Depth * 0.5f * 0.84f, thick, true);
            float w = Width, half = w * 0.5f;
            // Openings: the door off the middle, windows on every side, the hearth in the left gable.
            const float door = 1.56f, doorTop = 2.52f;
            _front.Open(HoleKind.Door, TavernDoor, door, Floor, doorTop);
            foreach (var x in new[] { -half * 0.66f, -half * 0.26f, half * 0.66f }) _front.Open(HoleKind.Window, x, 1.02f, 1.12f, 2.34f);
            foreach (var x in new[] { -half * 0.68f, half * 0.58f }) _back.Open(HoleKind.Window, x, 0.98f, 1.22f, 2.34f);
            _right.Open(HoleKind.Window, 1.9f, 0.90f, 1.22f, 2.28f);
            foreach (var z in new[] { -0.95f, 0.95f }) _right.Open(HoleKind.Window, z, 0.84f, 3.75f, 4.85f);
            _left.Open(HoleKind.Window, -2.95f, 0.86f, 1.22f, 2.28f);
            _left.Open(HoleKind.Window, 2.95f, 0.86f, 1.22f, 2.28f);
            _left.Open(HoleKind.Hearth, 0f, 2.10f, Floor, 1.56f);

            foreach (var wall in Walls)
            {
                Masonry(wall, -0.25f, wall.Height + wall.Rise, Look.Stone, Look.Mortar);
                Plain(Near, wall, -thick, Look.Plaster, true, 0f, wall.Height + wall.Rise);
                Plain(Far, wall, 0.035f, Tint(Look.Stone, 0.96f), false, -0.25f, wall.Height + wall.Rise);
                Reveals(Near, wall, Tint(Look.Plaster, 0.92f));
                HullWall(wall, true);
                foreach (var h in wall.Holes)
                {
                    if (h.Kind == HoleKind.Window)
                    {
                        WindowIn(wall, h, Tint(Oak, 0.9f), Look.Shutter, Look.Quoin, h.Y0 < 3f, true);
                        Glass(Far, wall, h, 0.045f);
                        FarShutters(wall, h, 0.06f);
                    }
                    else if (h.Kind == HoleKind.Door)
                    {
                        Arch(wall, h, Look.Quoin);
                        FrontDoor(wall, h, 0f);
                        Quad(Far, wall.At(h.X0, h.Y0, 0.045f), wall.At(h.X0, h.Y1, 0.045f), wall.At(h.X1, h.Y1, 0.045f), wall.At(h.X1, h.Y0, 0.045f), wall.Out, Look.Shutter, Y);
                    }
                }
            }
            Quoins(w, Depth, Height + 0.05f, Look.Quoin);
            Caps(Tint(Look.Quoin, 0.78f));
            Wainscot(1.02f, Tint(Oak, 1.05f));
            Doorstep(TavernDoor, door, Look.Quoin);
            Flagstones(-InX, InX, -InZ, InZ, Tint(Look.Quoin, 0.80f));
            Trusses(Oak, -half * 0.62f, -half * 0.18f);
            LoftOver(half * 0.33f, 2.92f, Tint(Pine, 0.92f), Oak, -InZ + 1.35f);
            Roof(0.62f, 0.48f, Tint(Oak, 0.9f));
            Chimney(V(-half - 0.42f, 0f, 0f), 2.90f, 0.94f, 3.15f, 1.36f, 0.86f, Height + Rise + 1.05f);
            Fireplace(V(-InX, Floor, 0f), 2.10f, 1.40f, 0.86f);
            Awning(TavernDoor, 3.3f, 1.75f, 3.08f, 2.62f);
        }

        /// <summary>Boards up to the waist and a rail over them, between the openings that reach the floor.</summary>
        private void Wainscot(float top, Color c)
        {
            foreach (var w in Walls)
            foreach (var (a, b, _, _) in w.Free(0.5f, 0f))
            {
                float from = Mathf.Max(a, w.Thick), to = Mathf.Min(b, w.Length - w.Thick);
                var count = Mathf.RoundToInt((to - from) / 0.24f);
                for (var k = 0; k < count; k++)
                {
                    float x0 = Mathf.Lerp(from, to, (float)k / count) + 0.004f, x1 = Mathf.Lerp(from, to, (k + 1f) / count) - 0.004f, o = -w.Thick - 0.026f;
                    Slab(Near, w.At(x0, Floor, o), w.At(x1, Floor, o), w.At(x1, top, o), w.At(x0, top, o), -w.Out, 0.026f, 0.006f, Tint(c, Roll(0.86f, 1.08f)), Y);
                }
                Beam(Near, w.At(from, top + 0.02f, -w.Thick - 0.03f), w.At(to, top + 0.02f, -w.Thick - 0.03f), 0.07f, 0.06f, Tint(c, 0.82f), w.Out, 0.012f);
                Beam(Near, w.At(from, Floor + 0.06f, -w.Thick - 0.03f), w.At(to, Floor + 0.06f, -w.Thick - 0.03f), 0.12f, 0.05f, Tint(c, 0.78f), w.Out, 0.012f);
            }
        }

        private void FarShutters(Wall w, Hole h, float o)
        {
            var leaf = (h.X1 - h.X0) * 0.5f;
            if (h.Y0 > 3f && Thick > 0.3f) return;
            foreach (var x in new[] { h.X0 - leaf - 0.06f, h.X1 + 0.06f })
                Quad(Far, w.At(x, h.Y0, o), w.At(x, h.Y1, o), w.At(x + leaf, h.Y1, o), w.At(x + leaf, h.Y0, o), w.Out, Look.Shutter, Y);
        }

        /// <summary>The mouth of the hearth: jambs, a great oak lintel, a shelf over it and the sooty box behind.</summary>
        private void Fireplace(Vector3 at, float width, float height, float deep)
        {
            float h = width * 0.5f, x = at.x;
            var soot = C(0.13f, 0.11f, 0.10f, Rock);
            var back = x - Thick - deep * 0.55f;
            Quad(Near, V(back, Floor, -h), V(back, height + 0.5f, -h), V(back, height + 0.5f, h), V(back, Floor, h), Vector3.right, soot, Y);
            for (var s = -1; s <= 1; s += 2) Quad(Near, V(back, Floor, s * h), V(back, height + 0.5f, s * h), V(x, height + 0.5f, s * h), V(x, Floor, s * h), Vector3.back * s, Tint(soot, 1.35f), Y);
            Quad(Near, V(back, Floor + 0.02f, -h), V(back, Floor + 0.02f, h), V(x, Floor + 0.02f, h), V(x, Floor + 0.02f, -h), Y, Tint(soot, 1.2f), Vector3.right);
            Quad(Near, V(back, height + 0.5f, -h), V(back, height + 0.5f, h), V(x, height + 0.5f, h), V(x, height + 0.5f, -h), -Y, Tint(soot, 0.5f), Vector3.right);
            for (var s = -1; s <= 1; s += 2)
            {
                var y = Floor;
                for (var k = 0; y < height + 0.02f; k++)
                {
                    var tall = Mathf.Min(Roll(0.24f, 0.33f), height + 0.10f - y);
                    var wide = k % 2 == 0 ? 0.24f : 0.17f;
                    Block(Near, V(x + 0.10f, y + tall * 0.5f, s * (h + wide - 0.03f)), V(0.16f, tall * 0.5f - 0.006f, wide), Quaternion.identity, 0.025f, Tint(Look.Quoin, Roll(0.86f, 1.1f)), 0.008f);
                    y += tall;
                }
            }
            Beam(Near, V(x + 0.10f, height + 0.24f, -h - 0.52f), V(x + 0.10f, height + 0.24f, h + 0.52f), 0.36f, 0.32f, Tint(Oak, 0.85f), Y, 0.04f);
            Beam(Near, V(x + 0.15f, height + 0.44f, -h - 0.66f), V(x + 0.15f, height + 0.44f, h + 0.66f), 0.44f, 0.075f, Oak, Y, 0.02f);
            Block(Near, V(x + 0.42f, Floor + 0.035f, 0f), V(0.46f, 0.045f, h + 0.36f), Quaternion.identity, 0.02f, Tint(Look.Quoin, 0.86f), 0.006f);
            HullTo(V(x - 0.1f, 0f, -h - 0.45f), V(x + 0.26f, height + 0.45f, -h));
            HullTo(V(x - 0.1f, 0f, h), V(x + 0.26f, height + 0.45f, h + 0.45f));
            HullTo(V(x - 0.1f, height, -h - 0.5f), V(x + 0.30f, height + 0.48f, h + 0.5f));
            HullTo(V(back, 0f, -h), V(x + 0.02f, 0.75f, h));
            Hearth = V(x - Thick * 0.55f, Floor + 0.02f, 0f);
            HearthYaw = 90f;
        }

        /// <summary>A little roof on two posts over the door.</summary>
        private void Awning(float x, float width, float deep, float high, float low)
        {
            float z = Depth * 0.5f, h = width * 0.5f;
            var down = V(0f, low - high, deep + 0.35f).normalized;
            var length = (V(0f, low - high, deep + 0.35f)).magnitude;
            Cover(V(x - h - 0.15f, high, z + 0.02f), Vector3.right, down, width + 0.30f, length, Look.Tile, Look.Roof);
            Hull(V(x, (high + low) * 0.5f, z + (deep + 0.35f) * 0.5f), V(h + 0.15f, 0.07f, length * 0.5f), Quaternion.LookRotation(down, Y));
            var beam = Mathf.Lerp(high, low, deep / (deep + 0.35f)) - 0.20f;
            Beam(Near, V(x - h - 0.1f, beam, z + deep), V(x + h + 0.1f, beam, z + deep), 0.14f, 0.16f, Oak, Y, 0.02f);
            for (var s = -1; s <= 1; s += 2)
            {
                var foot = V(x + s * (h - 0.10f), 0f, z + deep);
                Block(Near, foot + Y * 0.10f, V(0.17f, 0.17f, 0.17f), Quaternion.identity, 0.03f, Look.Quoin, 0.012f);
                Beam(Near, foot + Y * 0.2f, foot + Y * (beam - 0.06f), 0.15f, 0.15f, Oak, Vector3.right, 0.025f);
                Beam(Far, foot, foot + Y * beam, 0.16f, 0.16f, Oak, Vector3.right, 0f);
                Beam(Near, foot + Y * (beam - 0.62f), foot + V(-s * 0.58f, beam - 0.08f, 0f), 0.09f, 0.10f, Oak, Vector3.forward, 0.015f);
                Beam(Near, foot + Y * (beam - 0.04f), V(foot.x, high - 0.24f, z - 0.05f), 0.10f, 0.12f, Oak, Y, 0.015f);
                Hull(foot + Y * (beam * 0.5f), V(0.09f, beam * 0.5f, 0.09f), Quaternion.identity);
            }
            Beam(Near, V(x - h, high - 0.18f, z + 0.07f), V(x + h, high - 0.18f, z + 0.07f), 0.12f, 0.14f, Oak, Y, 0.02f);
        }

        // ---------------------------------------------------------------- the manor of araucaria boards

        internal const float PorchDeep = 2.3f;

        private void Manor()
        {
            const float thick = 0.18f, plinth = 0.62f, upper = 3.18f;
            Shell(4.75f, Depth * 0.5f * 1.02f, thick, true);
            float half = Width * 0.5f;
            const float door = 1.50f, doorTop = 2.50f;
            _front.Open(HoleKind.Door, 0f, door, Floor, doorTop);
            foreach (var x in new[] { -half * 0.70f, -half * 0.38f, half * 0.38f, half * 0.70f })
            {
                _front.Open(HoleKind.Window, x, 0.96f, 1.02f, 2.36f);
                _back.Open(HoleKind.Window, x, 0.92f, 1.20f, 2.36f);
            }
            foreach (var x in new[] { -half * 0.62f, 0f, half * 0.62f })
            {
                _front.Open(HoleKind.Window, x, 0.82f, 3.62f, 4.46f);
                _back.Open(HoleKind.Window, x, 0.82f, 3.62f, 4.46f);
            }
            foreach (var side in new[] { _left, _right })
            {
                foreach (var z in new[] { -Depth * 0.27f, Depth * 0.27f }) side.Open(HoleKind.Window, z, 0.92f, 1.10f, 2.36f);
                foreach (var z in new[] { -1.15f, 1.15f }) side.Open(HoleKind.Window, z, 0.88f, 3.80f, 5.05f);
                if (side == _right) side.Open(HoleKind.Window, 0f, 0.72f, 6.55f, 7.35f);
            }

            foreach (var wall in Walls)
            {
                Boarding(wall, plinth, 0f, Look.Boards, Tint(Look.Boards, 0.86f), 0.27f);
                Boarding(wall, Floor, -thick, Tint(Pine, 1.02f), Pine, 0.30f, true, false);
                Plain(Near, wall, -0.05f, Tint(Look.Boards, 0.4f), false, plinth, wall.Height + wall.Rise);
                Plain(Near, wall, -thick + 0.05f, Tint(Pine, 0.4f), true, Floor, wall.Height + wall.Rise);
                Plain(Far, wall, 0.02f, Tint(Look.Boards, 0.97f), false, plinth, wall.Height + wall.Rise);
                foreach (var (a, b, _, _) in wall.Free(0.5f, 0f))
                    Beam(Near, wall.At(Mathf.Max(a, thick), Floor + 0.055f, -thick - 0.014f), wall.At(Mathf.Min(b, wall.Length - thick), Floor + 0.055f, -thick - 0.014f), 0.12f, 0.032f, Tint(Oak, 0.92f), wall.Out, 0.008f);
                Reveals(Near, wall, Tint(Look.Trim, 0.9f));
                HullWall(wall, true);
                // The stone base, a hand wider than the boards.
                var foot = new Wall(wall.Out, (wall == _front || wall == _back ? Depth : Width) * 0.5f + 0.07f, wall.Length + 0.14f, plinth, 0f, 0.25f);
                if (wall == _front) foot.Open(HoleKind.Door, 0f, door + 0.10f, -0.3f, plinth);
                Masonry(foot, -0.25f, plinth, Look.Stone, Look.Mortar, 0.92f);
                Plain(Far, foot, 0.03f, Look.Stone, false, -0.25f, plinth);
                foreach (var (a, b, _, _) in foot.Free(0.3f, 0f)) Beam(Near, foot.At(a - 0.03f, plinth + 0.03f, -0.07f), foot.At(b + 0.03f, plinth + 0.03f, -0.07f), 0.20f, 0.07f, Look.Trim, Y, 0.015f);
                // A band where the upper floor begins.
                Beam(Near, wall.At(-0.06f, upper + 0.05f, 0.045f), wall.At(wall.Length + 0.06f, upper + 0.05f, 0.045f), 0.07f, 0.20f, Look.Trim, Y, 0.015f);
                Beam(Far, wall.At(-0.06f, upper + 0.05f, 0.045f), wall.At(wall.Length + 0.06f, upper + 0.05f, 0.045f), 0.07f, 0.20f, Look.Trim, Y, 0f);
                foreach (var h in wall.Holes)
                {
                    if (h.Kind == HoleKind.Window)
                    {
                        WindowIn(wall, h, Look.Trim, Look.Shutter, Look.Trim, h.Y0 < 5f, false);
                        Glass(Far, wall, h, 0.03f);
                        if (h.Y0 < 5f) FarShutters(wall, h, 0.05f);
                    }
                    else
                    {
                        FrontDoor(wall, h, 0f);
                        Quad(Far, wall.At(h.X0, h.Y0, 0.03f), wall.At(h.X0, h.Y1, 0.03f), wall.At(h.X1, h.Y1, 0.03f), wall.At(h.X1, h.Y0, 0.03f), wall.Out, Look.Shutter, Y);
                        foreach (var x in new[] { h.X0 - 0.07f, h.X1 + 0.07f }) Beam(Near, wall.At(x, Floor, 0.045f), wall.At(x, h.Y1 + 0.04f, 0.045f), 0.15f, 0.05f, Look.Trim, wall.Out, 0.012f);
                        Beam(Near, wall.At(h.X0 - 0.22f, h.Y1 + 0.12f, 0.06f), wall.At(h.X1 + 0.22f, h.Y1 + 0.12f, 0.06f), 0.18f, 0.09f, Look.Trim, wall.Out, 0.015f);
                    }
                }
            }
            for (var sx = -1; sx <= 1; sx += 2)
            for (var sz = -1; sz <= 1; sz += 2)
            {
                Vector3 a = V(sx * (half + 0.01f), plinth + 0.05f, sz * (Depth * 0.5f + 0.01f)), b = a;
                b.y = Height + 0.05f;
                Beam(Near, a, b, 0.20f, 0.20f, Look.Trim, Vector3.forward, 0.02f);
                Beam(Far, a, b, 0.20f, 0.20f, Look.Trim, Vector3.forward, 0f);
                Beam(Near, V(sx * (InX - 0.07f), Floor, sz * (InZ - 0.07f)), V(sx * (InX - 0.07f), Height + 0.1f, sz * (InZ - 0.07f)), 0.17f, 0.17f, Oak, Vector3.forward, 0.02f);
            }
            Caps(Oak);
            Doorstep(0f, door, Look.Quoin);
            Boards(-InX, InX, -InZ, InZ, Floor, Tint(Pine, 0.95f), false);
            HullTo(V(-InX - 0.05f, -0.35f, -InZ - 0.05f), V(InX + 0.05f, Floor, InZ + 0.05f));
            Trusses(Oak, -half * 0.55f, -half * 0.05f);
            LoftOver(half * 0.16f, 3.10f, Tint(Pine, 0.98f), Oak, -InZ + 0.72f);
            Roof(0.70f, 0.55f, Look.Trim);
            Eaves(0.70f, 0.55f);
            Chimney(V(-half - 0.36f, 0f, 0f), 1.16f, 0.78f, 3.0f, 0.80f, 0.74f, Height + Rise + 0.95f);
            Hearth = V(-InX + 0.54f, Floor, 0f);
            HearthYaw = 90f;
            Porch();
        }

        /// <summary>Lambrequins under the eaves and along both gables, and a finial on each peak.</summary>
        private void Eaves(float eaves, float verge)
        {
            float half = Depth * 0.5f, run = Width * 0.5f + verge, slope = Mathf.Atan2(Rise, half), lift = 0.11f / Mathf.Cos(slope);
            float ridge = Height + Rise + lift, foot = Height - eaves * Mathf.Tan(slope) + lift;
            for (var s = -1; s <= 1; s += 2)
            {
                var z = s * (half + eaves - 0.03f);
                Lace(V(-run, foot - 0.10f, z), V(run, foot - 0.10f, z), Vector3.forward * s, Look.Trim);
                for (var e = -1; e <= 1; e += 2) Lace(V(e * (run + 0.055f), ridge - 0.26f, 0f), V(e * (run + 0.055f), foot - 0.10f, z), Vector3.right * e, Look.Trim);
                // The king post that shows on the gable, with its turned drop.
                var peak = V(s * (run + 0.04f), ridge, 0f);
                Beam(Near, peak - Y * 1.05f, peak + Y * 0.62f, 0.11f, 0.11f, Look.Trim, Vector3.forward, 0.02f);
                Block(Near, peak + Y * 0.72f, V(0.10f, 0.10f, 0.10f), Quaternion.Euler(45f, 0f, 35f), 0.02f, Look.Shutter);
                Beam(Near, V(peak.x, ridge - 0.95f, -0.98f), V(peak.x, ridge - 0.95f, 0.98f), 0.08f, 0.11f, Look.Trim, Y, 0.015f);
            }
        }

        private void Porch()
        {
            float z = Depth * 0.5f, run = Width * 0.5f - 0.05f, front = z + PorchDeep;
            const float high = 3.12f, low = 2.62f, over = 0.42f;
            Boards(-run, run, z + 0.02f, front, Floor, Tint(Pine, 0.80f), false, false);
            HullTo(V(-run, -0.35f, z - 0.02f), V(run, Floor, front));
            foreach (var (a, b) in new[] { (V(-run, 0.06f, front), V(run, 0.06f, front)), (V(-run, 0.06f, z), V(-run, 0.06f, front)), (V(run, 0.06f, z), V(run, 0.06f, front)) })
            {
                Beam(Near, a, b, 0.09f, 0.20f, Tint(Look.Trim, 0.9f), Y, 0.015f);
                Beam(Far, a, b, 0.09f, 0.22f, Tint(Look.Trim, 0.9f), Y, 0f);
            }
            Block(Near, V(0f, 0.0f, front + 0.36f), V(1.05f, 0.075f, 0.34f), Quaternion.identity, 0.025f, Look.Quoin, 0.01f);
            HullTo(V(-1.05f, -0.3f, front), V(1.05f, 0.075f, front + 0.70f));

            var reach = PorchDeep + over;
            var down = V(0f, low - high, reach).normalized;
            var length = V(0f, low - high, reach).magnitude;
            Cover(V(-run - 0.35f, high, z + 0.03f), Vector3.right, down, run * 2f + 0.70f, length, Look.Tile, Look.Roof);
            Hull(V(0f, (high + low) * 0.5f, z + reach * 0.5f), V(run + 0.35f, 0.07f, length * 0.5f), Quaternion.LookRotation(down, Y));
            Beam(Near, V(-run - 0.35f, high + 0.06f, z + 0.05f), V(run + 0.35f, high + 0.06f, z + 0.05f), 0.10f, 0.14f, Look.Trim, Y, 0.015f);
            var beam = Mathf.Lerp(high, low, PorchDeep / reach) - 0.20f;
            Beam(Near, V(-run, beam, front - 0.12f), V(run, beam, front - 0.12f), 0.13f, 0.17f, Look.Trim, Y, 0.02f);
            Beam(Far, V(-run, beam, front - 0.12f), V(run, beam, front - 0.12f), 0.13f, 0.17f, Look.Trim, Y, 0f);
            Lace(V(-run - 0.35f, low - 0.06f, z + reach - 0.02f), V(run + 0.35f, low - 0.06f, z + reach - 0.02f), Vector3.forward, Look.Trim, 0.25f);
            var posts = new[] { -run + 0.08f, -run * 0.55f, -1.02f, 1.02f, run * 0.55f, run - 0.08f };
            for (var k = 0; k < posts.Length; k++)
            {
                var foot = V(posts[k], Floor, front - 0.12f);
                Beam(Near, foot, foot + Y * (beam - Floor - 0.05f), 0.13f, 0.13f, Look.Trim, Vector3.forward, 0.022f);
                Beam(Far, foot, foot + Y * (beam - Floor), 0.13f, 0.13f, Look.Trim, Vector3.forward, 0f);
                Block(Near, foot + Y * 0.12f, V(0.095f, 0.12f, 0.095f), Quaternion.identity, 0.015f, Look.Trim);
                Block(Near, foot + Y * 1.02f, V(0.085f, 0.03f, 0.085f), Quaternion.identity, 0.010f, Look.Trim);
                for (var s = -1; s <= 1; s += 2)
                {
                    if (k == 0 && s < 0 || k == posts.Length - 1 && s > 0) continue;
                    // Curved brackets in three short pieces.
                    var last = foot + Y * (beam - Floor - 0.72f);
                    for (var q = 1; q <= 4; q++)
                    {
                        var a = q / 4f * Mathf.PI * 0.5f;
                        var next = foot + V(s * 0.52f * (1f - Mathf.Cos(a)), beam - Floor - 0.72f + 0.62f * Mathf.Sin(a), 0f);
                        Beam(Near, last, next, 0.045f, 0.09f, Look.Trim, Vector3.forward, 0.010f);
                        last = next;
                    }
                }
                Hull(foot + Y * ((beam - Floor) * 0.5f), V(0.07f, (beam - Floor) * 0.5f, 0.07f), Quaternion.identity);
                if (k + 1 < posts.Length && k != 2) Rail(foot, V(posts[k + 1], Floor, front - 0.12f), Look.Trim, 0.90f, true);
            }
            foreach (var x in new[] { posts[0], posts[posts.Length - 1] }) Rail(V(x, Floor, z + 0.05f), V(x, Floor, front - 0.12f), Look.Trim, 0.90f, true);
        }

        // ---------------------------------------------------------------- the barn

        private void Barn()
        {
            const float thick = 0.16f;
            Shell(3.7f, Width * 0.5f * 0.92f, thick, false);
            float half = Width * 0.5f;
            _front.Open(HoleKind.Door, 0f, Width * 0.66f, -0.3f, 3.45f);
            _front.Open(HoleKind.Window, 0f, 1.5f, 5.0f, 6.4f);
            _back.Open(HoleKind.Window, 0f, 1.0f, 5.2f, 6.1f);
            foreach (var side in new[] { _left, _right })
                foreach (var z in new[] { -Depth * 0.25f, Depth * 0.25f }) side.Open(HoleKind.Window, z, 1.10f, 1.70f, 2.50f);
            foreach (var wall in Walls)
            {
                Boarding(wall, 0.32f, 0f, Look.Boards, Tint(Look.Boards, 0.84f), 0.30f);
                Plain(Near, wall, -0.05f, Tint(Look.Boards, 0.45f), false, 0.2f, wall.Height + wall.Rise);
                // Inside, the bare backs of the boards, and the girts they are nailed to.
                Boarding(wall, 0.02f, -thick, Tint(Pine, 0.74f), Tint(Pine, 0.60f), 0.30f, true, false);
                Plain(Near, wall, -thick + 0.05f, Tint(Pine, 0.30f), true, 0f, wall.Height + wall.Rise);
                foreach (var y in new[] { 1.32f, 2.72f })
                foreach (var (a, b, _, _) in wall.Free(y, thick + 0.01f)) Beam(Near, wall.At(a, y, -thick - 0.05f), wall.At(b, y, -thick - 0.05f), 0.13f, 0.10f, Tint(Oak, 0.92f), wall.Out, 0.018f);
                Plain(Far, wall, 0.02f, Tint(Look.Boards, 0.97f), false, 0f, wall.Height + wall.Rise);
                HullWall(wall, false);
                var foot = new Wall(wall.Out, (wall == _front || wall == _back ? Depth : Width) * 0.5f + 0.06f, wall.Length + 0.12f, 0.36f, 0f, 0.22f);
                if (wall == _front) foot.Open(HoleKind.Door, 0f, Width * 0.66f, -0.3f, 0.36f);
                Masonry(foot, -0.25f, 0.36f, Look.Stone, Look.Mortar, 0.92f);
                Plain(Far, foot, 0.03f, Look.Stone, false, -0.25f, 0.36f);
                foreach (var h in wall.Holes)
                {
                    foreach (var o in new[] { 0.04f, -thick - 0.03f })
                    {
                        foreach (var x in new[] { h.X0 - 0.06f, h.X1 + 0.06f }) Beam(Near, wall.At(x, Mathf.Max(0f, h.Y0 - 0.06f), o), wall.At(x, h.Y1 + 0.06f, o), 0.16f, 0.06f, Look.Trim, wall.Out, 0.014f);
                        Beam(Near, wall.At(h.X0 - 0.16f, h.Y1 + 0.09f, o), wall.At(h.X1 + 0.16f, h.Y1 + 0.09f, o), 0.18f, 0.07f, Look.Trim, wall.Out, 0.014f);
                        if (h.Kind == HoleKind.Window) Beam(Near, wall.At(h.X0 - 0.12f, h.Y0 - 0.07f, o), wall.At(h.X1 + 0.12f, h.Y0 - 0.07f, o), 0.14f, 0.07f, Look.Trim, wall.Out, 0.014f);
                    }
                    if (h.Kind != HoleKind.Window) continue;
                    // Bars instead of glass; the dark behind them only from afar.
                    for (var k = 1; k < 5; k++) Beam(Near, wall.At(Mathf.Lerp(h.X0, h.X1, k / 5f), h.Y0, -0.08f), wall.At(Mathf.Lerp(h.X0, h.X1, k / 5f), h.Y1, -0.08f), 0.05f, 0.05f, Look.Trim, wall.Out, 0.01f);
                }
            }
            // Black inside when the open front is seen from the fields.
            Quad(Far, V(-half + 0.2f, 0f, -Depth * 0.5f + 0.2f), V(-half + 0.2f, 3.6f, -Depth * 0.5f + 0.2f), V(half - 0.2f, 3.6f, -Depth * 0.5f + 0.2f), V(half - 0.2f, 0f, -Depth * 0.5f + 0.2f), Vector3.forward, Tint(Look.Boards, 0.45f), Y);
            Quad(Far, V(-half + 0.2f, 0.02f, -Depth * 0.5f), V(-half + 0.2f, 0.02f, Depth * 0.5f), V(half - 0.2f, 0.02f, Depth * 0.5f), V(half - 0.2f, 0.02f, -Depth * 0.5f), Y, C(0.40f, 0.31f, 0.21f, Lime), Vector3.right);
            // Trodden earth with straw in it.
            Quad(Near, V(-InX, 0.045f, -InZ), V(-InX, 0.045f, Depth * 0.5f), V(InX, 0.045f, Depth * 0.5f), V(InX, 0.045f, -InZ), Y, C(0.46f, 0.35f, 0.22f, Lime), Vector3.right);
            Caps(Oak);
            float edge = -Depth * 0.5f + 5.2f, loft = 3.05f;
            Trusses(Oak, -Depth * 0.20f, Depth * 0.05f, Depth * 0.30f);
            for (var s = -1; s <= 1; s += 2)
            foreach (var at in new[] { -Depth * 0.20f, Depth * 0.05f, Depth * 0.30f })
            {
                Beam(Near, V(s * (InX - 0.10f), 0f, at), V(s * (InX - 0.10f), Height, at), 0.20f, 0.20f, Oak, Vector3.forward, 0.03f);
                Hull(V(s * (InX - 0.10f), Height * 0.5f, at), V(0.10f, Height * 0.5f, 0.10f), Quaternion.identity);
            }
            // The hay loft over the back, reached by stairs along the left wall.
            Loft = loft;
            LoftEdge = edge;
            Boards(-InX, InX, -InZ, edge, loft, Tint(Pine, 0.8f), true);
            HullTo(V(-InX - 0.05f, loft - 0.16f, -InZ - 0.05f), V(InX + 0.05f, loft, edge));
            for (var k = 0; k <= 6; k++)
            {
                var z = Mathf.Lerp(-InZ + 0.1f, edge - 0.10f, k / 6f);
                Beam(Near, V(-InX - 0.05f, loft - (k == 6 ? 0.20f : 0.13f), z), V(InX + 0.05f, loft - (k == 6 ? 0.20f : 0.13f), z), k == 6 ? 0.20f : 0.10f, k == 6 ? 0.28f : 0.17f, Oak, Y, 0.02f);
            }
            foreach (var x in new[] { -1.9f, 1.9f })
            {
                Beam(Near, V(x, 0f, edge - 0.10f), V(x, loft - 0.3f, edge - 0.10f), 0.18f, 0.18f, Oak, Vector3.right, 0.03f);
                Hull(V(x, loft * 0.5f, edge - 0.10f), V(0.10f, loft * 0.5f, 0.10f), Quaternion.identity);
            }
            var mark = Near.Vertices.Count;
            var solid = HullPoints.Count;
            var rise = (loft - 0.04f) / Mathf.Tan(35f * Mathf.Deg2Rad);
            Stairs(0f, rise, 0f, 1.1f, 0.04f, loft, 1f, Tint(Pine, 0.8f));
            // Turned to climb towards the back along the left wall.
            var turn = Quaternion.Euler(0f, 90f, 0f);
            var at0 = V(-InX + 0.86f, 0f, edge + rise);
            for (var i = mark; i < Near.Vertices.Count; i++)
            {
                Near.Vertices[i] = at0 + turn * Near.Vertices[i];
                Near.Normals[i] = turn * Near.Normals[i];
            }
            for (var i = solid; i < HullPoints.Count; i++) HullPoints[i] = at0 + turn * HullPoints[i];
            StairFoot = edge + rise;
            Rail(V(-InX + 1.5f, loft, edge - 0.06f), V(InX - 0.02f, loft, edge - 0.06f), Tint(Oak, 1.1f), 0.95f, true);
            // The great doors stand open against the front.
            for (var s = -1; s <= 1; s += 2)
            {
                var leaf = Width * 0.33f;
                var hinge = V(s * (Width * 0.33f + 0.1f), 0f, Depth * 0.5f + 0.12f);
                var swing = Quaternion.Euler(0f, s * -14f, 0f);
                for (var k = 0; k < 7; k++)
                {
                    float a = s * leaf * k / 7f, b = s * leaf * (k + 1) / 7f;
                    Beam(Near, hinge + swing * V((a + b) * 0.5f, 0.12f, 0f), hinge + swing * V((a + b) * 0.5f, 3.36f, 0f), leaf / 7f - 0.010f, 0.05f, Tint(Look.Boards, Roll(0.95f, 1.1f)), swing * Vector3.forward, 0.010f);
                }
                foreach (var y in new[] { 0.45f, 3.0f }) Beam(Near, hinge + swing * V(s * 0.05f, y, 0.05f), hinge + swing * V(s * (leaf - 0.05f), y, 0.05f), 0.18f, 0.05f, Look.Trim, swing * Vector3.forward, 0.012f);
                Beam(Near, hinge + swing * V(s * 0.10f, 0.5f, 0.055f), hinge + swing * V(s * (leaf - 0.10f), 2.95f, 0.055f), 0.15f, 0.045f, Look.Trim, swing * Vector3.forward, 0.012f);
                Beam(Far, hinge + swing * V(s * leaf * 0.5f, 0.12f, 0f), hinge + swing * V(s * leaf * 0.5f, 3.36f, 0f), leaf, 0.06f, Look.Boards, swing * Vector3.forward, 0f);
                Hull(hinge + swing * V(s * leaf * 0.5f, 1.7f, 0f), V(leaf * 0.5f, 1.7f, 0.05f), swing);
            }
            Roof(0.60f, 0.75f, Look.Trim, 1.05f);
        }
    }
}
