using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>A place where somebody of the house stands, sits or lies: metres in its axes (the floor under them), where
    /// they look, and the height of the seat over that floor (0 on foot).</summary>
    internal readonly struct Perch
    {
        internal readonly Vector3 At;
        internal readonly float Yaw, Seat;
        /// <summary>Beds: the colour of the quilt (clear elsewhere) and half the width of the bed.</summary>
        internal readonly Color Quilt;
        internal readonly float Half;

        internal Perch(Vector3 at, float yaw, float seat, Color quilt = default, float half = 0f)
        {
            At = at;
            Yaw = yaw;
            Seat = seat;
            Quilt = quilt;
            Half = half;
        }
    }

    /// <summary>Who furnished each house: the tables of the taverns, the kitchens and bedrooms of the manors, the barn.
    /// Places are metres in the axes of the house; nothing here touches the engine, so it runs beside the walls.</summary>
    internal sealed class Furnishing
    {
        internal readonly CampCraft Inside, Outside;
        internal readonly List<(Vector3 at, float reach)> Worn = new List<(Vector3, float)>();
        internal readonly List<Vector3> Beds = new List<Vector3>(), Boards = new List<Vector3>();
        /// <summary>Real chests: place, yaw, and which of the rewards.</summary>
        internal readonly List<(Vector3 at, float yaw)> Chests = new List<(Vector3, float)>();
        /// <summary>Where the people of the house stand, sit and sleep, by the names the villagers use.</summary>
        internal readonly Dictionary<string, Perch> Perches = new Dictionary<string, Perch>();
        private readonly HouseCraft _house;
        private readonly BuildingSite _site;
        private float _level;

        private static readonly Color Orange = new Color(1.00f, 0.52f, 0.10f, 0.3f), Pear = new Color(0.94f, 0.79f, 0.23f, 0.3f), Nut = new Color(0.52f, 0.24f, 0.11f, 0.3f);
        private static readonly Color Red = new Color(0.62f, 0.16f, 0.10f, 0.6f), Teal = new Color(0.06f, 0.34f, 0.36f, 0.6f), Blue = new Color(0.12f, 0.22f, 0.38f, 0.6f), Green = new Color(0.26f, 0.38f, 0.17f, 0.6f);
        private static readonly Color Gold = new Color(0.93f, 0.62f, 0.16f, 0.63f), White = new Color(0.93f, 0.85f, 0.67f, 0.63f);

        internal Furnishing(BuildingSite site, HouseCraft house)
        {
            _site = site;
            _house = house;
            var salt = site.Id.Length * 77 + (int)site.V;
            Inside = new CampCraft(null, Vector3.zero, salt) { Floor = _ => _level, Loosens = true };
            Outside = new CampCraft(null, Vector3.zero, salt + 1) { Floor = _ => 0f, Loosens = true };
            Outside.Wear = (at, reach) => Worn.Add((at, reach));
            if (site.Kind == BuildingKind.Tavern) Tavern();
            else if (site.Kind == BuildingKind.Manor) Manor();
            else Barn();
            foreach (var window in house.Casements) window.Stuck = Stuck(window);
        }

        /// <summary>Whether a piece of furniture stands where the leaves of a window would swing.</summary>
        private bool Stuck(HouseCraft.Casement window)
        {
            float low = window.Middle.y - window.Size.y * 0.5f + 0.04f, wide = window.Size.x * 0.5f;
            foreach (var leaf in window.Leaves)
            {
                var along = window.Middle - leaf.Hinge;
                along -= window.Out * Vector3.Dot(along, window.Out);
                along.y = 0f;
                along.Normalize();
                for (var turn = 0.15f; turn <= 1f; turn += 0.17f)
                {
                    var arm = Quaternion.Euler(0f, leaf.Turn * turn, 0f) * along;
                    for (var r = 0.35f; r <= 1f; r += 0.2f)
                    for (var h = 0; h < 4; h++)
                    {
                        var p = leaf.Hinge + arm * (wide * r);
                        p.y = low + (window.Size.y - 0.08f) * h / 3f;
                        foreach (var block in Inside.Blocks)
                        {
                            var at = Quaternion.Inverse(block.Turn) * (p - block.Centre);
                            if (Mathf.Abs(at.x) < block.Size.x * 0.5f && Mathf.Abs(at.y) < block.Size.y * 0.5f && Mathf.Abs(at.z) < block.Size.z * 0.5f) return true;
                        }
                    }
                }
            }

            return false;
        }

        private void In(float x, float z, float yaw, Action piece, float shade = 0.7f, float rise = 0f) => Inside.Put(x, z, yaw, piece, shade, 0f, 1f, rise);
        private void Out(float x, float z, float yaw, Action piece, float shade = 0.8f, float rise = 0f) => Outside.Put(x, z, yaw, piece, shade, 0f, 1f, rise);

        private void Upstairs(Action rooms)
        {
            var before = _level;
            _level = _house.Loft;
            rooms();
            _level = before;
        }

        private void Bed(float x, float z, float yaw, Color quilt, bool wide = false)
        {
            In(x, z, yaw, () => Inside.Bed(quilt, wide), 1.1f);
            Beds.Add(new Vector3(x, _level + 0.6f, z));
            // The first bed of a manor is the one of its owners.
            var name = wide ? "cama_dono" : "cama_" + (Beds.Count - (_site.Kind == BuildingKind.Manor ? 1 : 0));
            var half = wide ? 0.72f : 0.48f;
            Perches[name] = new Perch(new Vector3(x, _level, z) - Quaternion.Euler(0f, yaw, 0f) * new Vector3(CampCraft.Aside(half), 0f, 0f), yaw, BedTop, quilt, half);
        }

        private static Color Finished(Color dye) => new Color(dye.r, dye.g, dye.b, 0.1f);
        private static readonly Color Mustard = new Color(0.88f, 0.60f, 0.18f, 0.1f);
        private const float BenchTop = 0.48f, ChairTop = 0.527f, BedTop = 0.575f;

        /// <summary>A place on foot, or on a seat of the given height, on the floor of the level being furnished.</summary>
        private void Place(string name, float x, float z, float yaw, float seat = 0f) => Perches[name] = new Perch(new Vector3(x, _level, z), yaw, seat);

        /// <summary>The same outdoors, on the ground or on the boards of the porch.</summary>
        private void Yard(string name, float x, float z, float yaw, float seat = 0f, float rise = 0f) => Perches[name] = new Perch(new Vector3(x, rise, z), yaw, seat);

        // ---------------------------------------------------------------- walls

        private enum Side { Back, Front, Left, Right }
        /// <summary>What already stands against a wall: which one, where along it, half its width, from and to which height.</summary>
        private readonly List<(Side side, float at, float half, float low, float high)> _taken = new List<(Side, float, float, float, float)>();

        private void Taken(Side side, float at, float half, float low, float high) => _taken.Add((side, at, half, _level + low, _level + high));

        private static Side SideOf(Vector3 outward) =>
            Mathf.Abs(outward.x) > 0.5f ? outward.x > 0f ? Side.Right : Side.Left : outward.z > 0f ? Side.Front : Side.Back;

        /// <summary>Hangs a piece on the inner face of a wall as near to a place as the windows and the furniture allow.
        /// Its middle stands at a height over the floor; half its width and half its height keep clear of the rest.</summary>
        private void OnWall(Side side, float at, float rise, float half, float tall, Action piece)
        {
            var across = side == Side.Left || side == Side.Right;
            float end = across ? _house.InZ : _house.InX;
            for (var k = 0; k < 19; k++)
            {
                var x = at + (k + 1) / 2 * 0.16f * (k % 2 == 0 ? 1f : -1f);
                float low = _level + rise - tall, high = _level + rise + tall;
                if (Mathf.Abs(x) + half > end - 0.12f) continue;
                if (_taken.Exists(t => t.side == side && Mathf.Abs(t.at - x) < t.half + half + 0.05f && t.low < high && t.high > low)) continue;
                _taken.Add((side, x, half, low, high));
                const float off = 0.012f;
                if (side == Side.Back) In(x, -_house.InZ + off, 0f, piece, 0f, rise);
                else if (side == Side.Front) In(x, _house.InZ - off, 180f, piece, 0f, rise);
                else if (side == Side.Left) In(-_house.InX + off, x, 90f, piece, 0f, rise);
                else In(_house.InX - off, x, -90f, piece, 0f, rise);
                return;
            }
        }

        /// <summary>Curtains for every window somebody can reach, where no furniture stands in their way. Windows and doors
        /// are taken from then on.</summary>
        private void Dress(Color dye, bool shortOnes)
        {
            foreach (var c in _house.Casements)
            {
                float top = c.Middle.y + c.Size.y * 0.5f, sill = top - c.Size.y, half = c.Size.x * 0.5f;
                var side = SideOf(c.Out);
                var face = c.Middle - c.Out * (c.Size.z * 0.5f - 0.012f);
                var at = side == Side.Left || side == Side.Right ? face.z : face.x;
                var upstairs = face.x > _house.LoftEdge - 0.2f && sill > _house.Loft;
                var reached = sill < HouseCraft.Floor + 1.9f || upstairs && sill < _house.Loft + 1.9f;
                float low = sill - 0.45f, high = top + 0.22f;
                var free = !_taken.Exists(t => t.side == side && Mathf.Abs(t.at - at) < t.half + half + 0.42f && t.low < high && t.high > low);
                if (reached && free)
                {
                    In(face.x, face.z, Mathf.Atan2(-c.Out.x, -c.Out.z) * Mathf.Rad2Deg, () => Inside.Curtains(c.Size.x, c.Size.y, dye, shortOnes), 0f, top - _level);
                    _taken.Add((side, at, half + 0.44f, low, high));
                }
                else _taken.Add((side, at, half + 0.12f, sill - 0.2f, top + 0.2f));
            }
        }

        private void Tavern()
        {
            _level = HouseCraft.Floor;
            float x = _house.InX, z = _house.InZ, half = _house.Width * 0.5f, front = _house.Depth * 0.5f, edge = _house.LoftEdge, beam = _house.Height - 0.14f;
            var c = Inside;
            // The hearth and its two rocking chairs.
            In(_house.Hearth.x, 0f, 90f, () => c.HearthFire(true), 0f, 0.02f);
            In(-x + 2.0f, 0f, 90f, () => c.Rug(1.9f, 1.3f), 0f);
            In(-x + 1.95f, 1.25f, -118f, () => c.Chair(Red, true), 0.5f);
            In(-x + 1.95f, -1.25f, -62f, () => c.Chair(Teal, true), 0.5f);
            // Three long tables with benches; the way from the door to the bar and to the stairs stays open.
            void Dine(float tx, float tz, float length)
            {
                In(tx, tz, 0f, () => c.Table(length), 1.1f);
                foreach (var s in new[] { -0.72f, 0.72f }) In(tx, tz + s, s > 0f ? 2f : -2f, () => c.Bench(true), 0.7f);
            }
            Dine(-x * 0.42f, z * 0.60f, 2.1f);
            // In the smallest tavern the middle table steps back from the foot of the stairs.
            var small = _house.Depth < 9f;
            float middle = small ? -0.15f : -0.45f;
            Dine(-x * 0.29f, middle, small ? 1.6f : 1.9f);
            // The little table keeps to the corner, clear of the first step.
            var nook = small ? -x + 1.22f : -x + 1.75f;
            In(nook, -z + 1.0f, 0f, () => c.Table(1.5f), 0.9f);
            In(nook, -z + 1.72f, 0f, () => c.Bench(true), 0.6f);
            In(nook + 1.0f, -z + 0.95f, 0f, c.Stool, 0.4f);
            // The bar under the loft.
            var bar = edge + 1.05f;
            In(bar, 0.75f, -90f, () => c.Counter(3.5f), 1.6f);
            foreach (var s in new[] { -0.75f, 0.35f, 1.35f }) In(bar - 0.72f, 0.75f + s, 0f, c.Stool, 0.4f);
            In(x - 0.05f, -1.05f, -90f, () => c.Shelves(2.7f, 0.94f, 3, true), 1.1f);
            In(x - 1.0f, -z + 0.50f, 0f, () => c.BarrelRack(2), 1.1f);
            In(x - 0.42f, z - 0.50f, 0f, () => c.SackPile(3, Nut), 0.7f);
            In(x - 0.40f, z - 1.55f, 20f, () => c.Barrel(), 0.6f);
            foreach (var (bx, water) in new[] { (edge - 0.55f, false), (edge - 1.25f, true) }) In(bx, -z + 0.36f, 0f, () => c.Barrel(water), 0.6f);
            In(edge - 2.05f, -z + 0.34f, 8f, () => c.Crate(Orange), 0.6f);
            In(edge + 0.55f, -z + 0.10f, 0f, () => c.Shelves(1.0f, 1.15f, 2, false), 0f);
            In(edge + 0.12f, 1.2f, 90f, () => c.Herbs(2.6f), 0f, _house.Loft - 0.62f - HouseCraft.Floor);
            // Who works and who rests.
            Place("fogo", _house.Hearth.x + 1.06f, 0f, -90f);
            Place("balanco_1", -x + 1.95f, 1.25f, -118f, ChairTop);
            Place("balanco_2", -x + 1.95f, -1.25f, -62f, ChairTop);
            Place("mesa_1", -x * 0.42f - 0.42f, z * 0.60f - 0.72f, 0f, BenchTop);
            Place("mesa_2", -x * 0.42f + 0.38f, z * 0.60f + 0.72f, 180f, BenchTop);
            Place("mesa_3", -x * 0.29f - 0.35f, middle - 0.72f, 0f, BenchTop);
            Place("balcao", bar + 0.72f, 0.28f, -90f);
            Place("banqueta_1", bar - 0.72f, 0f, 90f, BenchTop);
            Place("banqueta_2", bar - 0.72f, 1.10f, 90f, BenchTop);
            Place("banqueta_3", bar - 0.72f, 2.10f, 90f, BenchTop);
            Place("salao", -x * 0.29f + 0.55f, middle + 1.40f, -120f);
            Place("vassoura_1", 0.75f, z * 0.50f, 205f);
            Place("vassoura_2", edge - 1.35f, -0.35f, 35f);
            // Light, cloth and what hangs.
            In(-half * 0.18f, 1.05f, 0f, () => c.Chandelier(0.90f), 0f, beam - 0.12f - HouseCraft.Floor);
            In(-half * 0.62f, -1.6f, 0f, () => c.Chandelier(0.95f, 0.50f), 0f, beam - 0.12f - HouseCraft.Floor);
            In(-half * 0.24f, -z + 0.02f, 0f, c.WallLamp, 0f, 1.95f);
            In(x - 0.02f, 0.55f, -90f, c.WallLamp, 0f, 1.95f);
            In(-half * 0.46f, z - 0.02f, 180f, () => c.Hanging(_site.Look == 1 ? Blue : _site.Look == 2 ? Red : Teal, 0.9f, 1.25f), 0f, 2.75f);
            // What years of guests left on the walls.
            Taken(Side.Left, 0f, 1.75f, 0f, 9f);
            Taken(Side.Front, HouseCraft.TavernDoor, 1.05f, 0f, 3.0f);
            Taken(Side.Back, (_house.StairFoot + edge) * 0.5f, (edge - _house.StairFoot) * 0.5f + 0.2f, 0f, 9f);
            Taken(Side.Back, edge + 0.55f, 0.6f, 0f, 2.2f);
            Taken(Side.Back, x - 1.0f, 0.95f, 0f, 2.0f);
            Taken(Side.Right, -1.05f, 1.42f, 0f, 2.4f);
            Taken(Side.Right, 0.55f, 0.16f, 1.5f, 2.3f);
            Taken(Side.Back, -half * 0.24f, 0.16f, 1.5f, 2.3f);
            Taken(Side.Front, -half * 0.46f, 0.5f, 1.4f, 2.8f);
            var dye = _site.Look == 1 ? Mustard : _site.Look == 2 ? new Color(0.24f, 0.42f, 0.30f, 0.1f) : new Color(0.66f, 0.21f, 0.12f, 0.1f);
            Dress(dye, true);
            OnWall(Side.Front, HouseCraft.TavernDoor - 1.75f, 1.72f, 0.56f, 0.95f, () => c.Pegs(_site.Look == 1 ? Red : Teal));
            OnWall(Side.Left, -1.95f, 1.95f, 0.36f, 0.34f, () => c.Picture(0.62f, 0.44f, _site.Look == 1 ? 3 : 0));
            OnWall(Side.Left, 1.95f, 1.95f, 0.36f, 0.34f, () => c.Picture(0.62f, 0.44f, _site.Look == 2 ? 0 : 1));
            OnWall(Side.Back, -x * 0.30f, 1.65f, 0.30f, 0.30f, c.Target);
            OnWall(Side.Back, -x * 0.78f, 2.0f, 0.55f, 0.22f, () => c.WallPlates(3));
            OnWall(Side.Right, z - 0.9f, 1.9f, 0.22f, 0.45f, c.Cuckoo);
            In(-x * 0.42f, z * 0.60f, 0f, () => c.Runner(2.1f, 0.86f, dye), 0f, 0.800f);
            In(-x * 0.42f - 0.52f, z * 0.60f, 0f, () => c.Vase(_site.Look == 1 ? Teal : Blue, 7), 0f, 0.803f);
            // Little flags from the last June feast, never taken down.
            In(0f, 0f, 0f, () =>
            {
                c.Flags(new Vector3(-half * 0.60f, beam - 0.10f - _level, -z + 0.1f), new Vector3(-half * 0.20f, beam - 0.10f - _level, z - 0.1f), 0.32f, false);
                c.Flags(new Vector3(-half * 0.60f, beam - 0.10f - _level, z - 0.1f), new Vector3(-half * 0.20f, beam - 0.10f - _level, -z + 0.1f), 0.34f, false);
            }, 0f);
            // Beds for the road-weary upstairs.
            Upstairs(() =>
            {
                var quilts = new[] { Red, Teal, Green };
                for (var k = 0; k < 3; k++) Bed(x - 1.12f, (k - 1) * 1.92f, -90f, quilts[(k + _site.Look) % 3]);
                foreach (var s in new[] { -0.96f, 0.96f }) In(x - 0.32f, s, -90f, c.NightStand, 0.5f);
                In(x - 2.55f, 1.92f, -90f, () => c.Trunk(Blue), 0.6f);
                In(x - 2.55f, 0f, -90f, () => c.Trunk(Red), 0.6f);
                In(edge + 1.0f, 0.3f, 90f, () => c.Rug(2.0f, 0.95f), 0f);
                In(edge + 0.9f, z - 0.75f, 180f, () => c.Table(1.0f, 0.55f), 0.6f);
                In(x - 0.02f, 0f, -90f, c.WallLamp, 0f, 1.55f);
                // By the front wall: across the landing it would close the way from the stairs to the beds.
                In(edge + 1.95f, z - 0.02f, 180f, () => c.Washstand(Finished(quilts[(_site.Look + 1) % 3])), 0.5f);
                In(edge + 0.9f, z - 0.75f, 0f, () => c.Vase(Red, 7), 0f, 0.800f);
            });

            // Outside: the sign, the notes, benches under the windows.
            var o = Outside;
            const float door = HouseCraft.TavernDoor;
            foreach (var s in new[] { -1.22f, 1.22f }) Out(door + s, front + 0.02f, 0f, o.WallLamp, 0f, 2.02f);
            Out(door + 2.16f, front + 0.02f, 0f, () => o.HangingSign((CampCraft.Emblem)_site.Look), 0f, 3.05f);
            Out(door + 3.95f, front + 2.35f, -24f, o.NoticeBoard, 0.9f);
            Boards.Add(new Vector3(door + 3.9f, 1.0f, front + 2.5f));
            foreach (var wx in new[] { -half * 0.66f, -half * 0.26f, half * 0.66f }) Out(wx, front + 0.03f, 0f, () => o.FlowerBox(1.05f), 0f, 0.84f);
            Out(-half * 0.45f, front + 0.62f, 0f, o.Bench, 0.9f);
            Out(half - 0.55f, front + 0.58f, 0f, () => o.Barrel(), 0.6f);
            Out(half - 1.20f, front + 0.55f, 0f, () => o.Barrel(true), 0.6f);
            Out(half + 0.62f, front - 1.0f, 90f, () => o.Crate(Pear), 0.6f);
            Out(half + 0.62f, front - 1.75f, 84f, () => o.Crate(Orange), 0.6f);
            Out(-half + 1.2f, front + 2.55f, 6f, o.HitchingRail, 1.6f);
            Out(half + 0.75f, -front * 0.35f, 90f, o.LogPile, 1.2f);
            Yard("banco_fora", -half * 0.45f + 0.30f, front + 0.62f, 0f, BenchTop);
            Yard("porta", door - 1.32f, front + 0.72f, 12f);
            Yard("terreiro", door - 2.2f, front + 3.9f, 150f);
            Yard("prosa", door - 1.45f, front + 2.6f, -30f);
            if (_site.Look != 0) return;
            // The cool larder behind the Tacho, where Tico hid one of his bells.
            Out(-half * 0.22f, -front - 0.55f, 0f, () => o.Barrel(true), 0.6f);
            Out(-half * 0.22f - 0.78f, -front - 0.52f, 6f, () => o.Crate(Pear), 0.6f);
            Out(-half * 0.22f + 0.98f, -front - 0.56f, 0f, () => o.Basket(Orange), 0.6f);
        }

        private void Manor()
        {
            _level = HouseCraft.Floor;
            float x = _house.InX, z = _house.InZ, half = _house.Width * 0.5f, front = _house.Depth * 0.5f, edge = _house.LoftEdge;
            var c = Inside;
            var cloth = _site.Look == 0 ? Red : _site.Look == 1 ? Green : _site.Look == 2 ? Blue : Teal;
            // The kitchen around the stove.
            In(_house.Hearth.x, 0f, 90f, () => c.Stove(2.9f), 1.3f);
            In(-x + 0.03f, -z + 0.85f, 90f, () => c.Shelves(1.45f, 0.90f, 3, true), 0.8f);
            In(-x + 0.40f, 1.55f, 0f, c.LogPile, 0f);
            In(-x * 0.40f, -0.75f, 90f, () => c.Table(2.3f), 1.3f);
            foreach (var s in new[] { -0.74f, 0.74f }) In(-x * 0.40f + s, -0.75f, 90f, () => c.Bench(true), 0.7f);
            In(-x * 0.40f, -2.35f, 0f, () => c.Chair(cloth), 0.5f);
            In(-x * 0.40f, 0.86f, 180f, () => c.Chair(cloth), 0.5f);
            In(-half * 0.55f, 0f, 90f, () => c.Herbs(2.4f), 0f, 2.35f);
            // By the front windows, a corner to sit and mend things.
            In(-x * 0.66f, z - 1.35f, 8f, () => c.Rug(2.3f, 1.5f), 0f);
            In(-x * 0.86f, z - 1.25f, 100f, () => c.Chair(Red, true), 0.5f);
            In(-x * 0.48f, z - 1.05f, -104f, () => c.Chair(Teal), 0.5f);
            In(-x + 0.03f, z - 0.75f, 90f, () => c.Shelves(1.2f, 1.05f, 3, false), 0f);
            In(-1.35f, z - 0.42f, 0f, () => c.FlowerBox(1f, true), 0.5f);
            // Under the loft: the room of the owners.
            In(x * 0.62f, -0.2f, 0f, () => c.Rug(2.8f, 1.7f), 0f);
            Bed(x - 1.55f, -z + 1.12f, 0f, cloth, true);
            In(x - 0.42f, -z + 0.34f, 0f, c.NightStand, 0.5f);
            In(x - 0.33f, 0f, -90f, () => c.Wardrobe(_site.Look == 1 ? new Color(0.62f, 0.30f, 0.17f) : new Color(0.14f, 0.40f, 0.42f)), 0.8f);
            In(x - 0.55f, z - 0.45f, 180f, () => c.Trunk(cloth), 0.6f);
            In(edge + 1.75f, z - 1.15f, 0f, () => c.Table(1.35f, 0.75f), 0.8f);
            In(edge + 1.75f, z - 0.45f, 180f, () => c.Chair(cloth), 0.5f);
            In(edge + 1.75f, z - 1.85f, 0f, () => c.Chair(cloth), 0.5f);
            if (_site.Look == 1) { In(edge + 0.55f, -z + 0.5f, 0f, () => c.Crate(Orange), 0.6f); In(edge + 1.25f, -z + 0.5f, 8f, () => c.Crate(Pear), 0.6f); In(edge + 0.9f, -z + 1.0f, 0f, () => c.Basket(Orange), 0.5f); }
            else if (_site.Look == 2) { In(edge + 0.5f, -z + 0.45f, 0f, () => c.Barrel(), 0.6f); In(half * 0.02f, z - 0.02f, 180f, () => c.FishNet(1.5f, 1.1f), 0f, 2.35f); }
            else { In(edge + 0.55f, -z + 0.5f, 0f, () => c.SackPile(3, Nut), 0.8f); In(edge + 1.45f, -z + 0.42f, 0f, c.Pots, 0.6f); }
            // Light.
            In(-half * 0.55f, 1.35f, 0f, () => c.Chandelier(1.75f), 0f, _house.Height - 0.26f - HouseCraft.Floor);
            In(-half * 0.05f, 0.2f, 0f, () => c.Chandelier(1.65f, 0.52f), 0f, _house.Height - 0.26f - HouseCraft.Floor);
            In(x - 0.02f, 1.32f, -90f, c.WallLamp, 0f, 1.80f);
            In(1.25f, z - 0.02f, 180f, c.WallLamp, 0f, 1.80f);
            In(-half * 0.17f, -z + 0.02f, 0f, () => c.Hanging(cloth, 1.0f, 1.3f), 0f, 4.0f);
            // The hand of who lives here: cloth, pictures, flowers.
            Taken(Side.Front, 0f, 1.0f, 0f, 2.9f);
            Taken(Side.Left, 0f, 1.25f, 0f, 9f);
            Taken(Side.Left, -z + 0.85f, 0.80f, 0f, 2.4f);
            Taken(Side.Left, z - 0.75f, 0.68f, 0.8f, 2.4f);
            Taken(Side.Left, 1.55f, 0.85f, 0f, 1.1f);
            Taken(Side.Right, 0f, 0.72f, 0f, 2.1f);
            Taken(Side.Right, 1.32f, 0.16f, 1.4f, 2.2f);
            Taken(Side.Front, 1.25f, 0.16f, 1.4f, 2.2f);
            Taken(Side.Back, (_house.StairFoot + edge) * 0.5f, (edge - _house.StairFoot) * 0.5f + 0.2f, 0f, 9f);
            Taken(Side.Back, x - 1.55f, 0.85f, 0f, 1.25f);
            var linen = _site.Look == 1 ? new Color(0.93f, 0.79f, 0.50f, 0.1f) : _site.Look == 2 ? new Color(0.50f, 0.66f, 0.72f, 0.1f) : _site.Look == 0 ? new Color(0.92f, 0.86f, 0.73f, 0.1f) : new Color(0.80f, 0.47f, 0.33f, 0.1f);
            Dress(linen, false);
            OnWall(Side.Front, -1.45f, 1.72f, 0.56f, 0.95f, () => c.Pegs(cloth));
            OnWall(Side.Back, x - 1.55f, 1.95f, 0.42f, 0.34f, () => c.Picture(0.70f, 0.46f, _site.Look % 2));
            OnWall(Side.Back, -x * 0.45f, 1.90f, 0.72f, 0.24f, () => c.WallPlates(4));
            OnWall(Side.Right, z - 0.9f, 1.95f, 0.22f, 0.50f, c.Cuckoo);
            OnWall(Side.Right, -z + 0.75f, 1.80f, 0.34f, 0.34f, () => c.Picture(0.50f, 0.40f, _site.Look == 2 ? 3 : 2));
            OnWall(Side.Front, x * 0.55f, 1.80f, 0.34f, 0.34f, () => c.Picture(0.54f, 0.42f, _site.Look == 3 ? 0 : 3));
            In(-x * 0.40f, -0.75f, 90f, () => c.Runner(2.3f, 0.86f, cloth), 0f, 0.800f);
            In(-x * 0.40f, -0.75f + 0.55f, 90f, () => c.Vase(_site.Look == 0 ? Blue : Red), 0f, 0.803f);
            In(edge + 1.75f, z - 1.15f, 0f, () => c.Vase(Teal, 7), 0f, 0.800f);
            In(-x * 0.70f, z - 0.62f, 0f, c.Wool, 0.3f);
            if (_site.Look % 2 == 1) In(-x * 0.62f, z - 2.05f, 200f, c.SpinningWheel, 0.6f);
            // Who works and who rests.
            Place("fogao", _house.Hearth.x + 0.80f, 0f, -90f);
            Place("mesa_1", -x * 0.40f - 0.74f, -0.30f, 90f, BenchTop);
            Place("mesa_2", -x * 0.40f + 0.74f, -1.10f, -90f, BenchTop);
            Place("cabeceira_1", -x * 0.40f, -2.35f, 0f, ChairTop);
            Place("cabeceira_2", -x * 0.40f, 0.86f, 180f, ChairTop);
            Place("balanco", -x * 0.86f, z - 1.25f, 100f, ChairTop);
            Place("cadeira", -x * 0.48f, z - 1.05f, -104f, ChairTop);
            Place("vassoura_1", -0.35f, 1.15f, 140f);
            Place("vassoura_2", -0.25f, -0.95f, 20f);
            Upstairs(() =>
            {
                Bed(x - 1.12f, -2.45f, -90f, Teal);
                Bed(x - 1.12f, 0f, -90f, Green);
                Bed(x - 1.12f, 2.45f, -90f, Red);
                foreach (var s in new[] { -1.2f, 1.2f }) In(x - 0.32f, s, -90f, c.NightStand, 0.5f);
                In(edge + 1.7f, 0.1f, 90f, () => c.Rug(3.0f, 1.3f), 0f);
                In(edge + 1.9f, z - 0.36f, 180f, () => c.Wardrobe(new Color(0.70f, 0.52f, 0.24f)), 0.8f);
                In(edge + 0.75f, z - 0.55f, 200f, () => c.Chair(cloth, true), 0.5f);
                In(x - 0.35f, z - 0.62f, -90f, () => c.Trunk(Blue), 0.6f);
                In(edge + 2.7f, -z + 0.03f, 0f, () => c.Shelves(1.4f, 0.75f, 2, false), 0f);
                In(x - 0.02f, 0f, -90f, c.WallLamp, 0f, 1.75f);
                In(edge + 0.42f, -z + 1.75f, 90f, () => c.Washstand(Finished(cloth)), 0.5f);
                foreach (var bed in new[] { -1.225f, 1.225f }) In(x - 1.5f, bed, 90f, () => c.Rug(0.62f, 1.05f), 0f);
                if (_site.Look >= 2) Chests.Add((new Vector3(edge + 3.4f, _house.Loft, z - 0.75f), 180f));
            });

            // The porch and the yard.
            var o = Outside;
            var deck = HouseCraft.Floor;
            foreach (var s in new[] { -1.20f, 1.20f }) Out(s, front + 0.05f, 0f, o.WallLamp, 0f, 1.98f);
            Out(-half * 0.54f, front + 0.55f, 0f, o.Bench, 0.8f, deck);
            Out(half * 0.55f, front + 0.80f, -24f, () => o.Chair(cloth, true), 0.5f, deck);
            Out(half * 0.36f, front + 0.62f, 0f, o.Stool, 0.4f, deck);
            Yard("banco", -half * 0.54f + 0.32f, front + 0.55f, 0f, BenchTop, deck);
            Yard("varanda", half * 0.55f, front + 0.80f, -24f, ChairTop, deck);
            Yard("terreiro", 1.7f, front + HouseCraft.PorchDeep + 1.9f, 165f);
            foreach (var s in new[] { -1f, 1f }) Out(s * 1.42f, front + HouseCraft.PorchDeep + 0.42f, 0f, () => o.FlowerBox(1f, true), 0.5f);
            foreach (var wx in new[] { -half * 0.70f, -half * 0.38f, half * 0.38f, half * 0.70f }) Out(wx, front + 0.06f, 0f, () => o.FlowerBox(0.95f), 0f, 0.74f);
            Out(half - 0.55f, front + 0.55f, 0f, () => o.Barrel(true), 0.6f, deck);
            Out(-half - 0.85f, -front * 0.62f, 90f, o.LogPile, 1.2f);
            switch (_site.Look)
            {
                case 0:
                    Out(half + 1.6f, -front * 0.20f, 96f, () => o.Washing(4.2f), 0.8f);
                    Out(half + 0.7f, front - 0.8f, 0f, o.Pots, 0.9f);
                    Out(half + 0.7f, front - 1.9f, 0f, () => o.Basket(Pear), 0.6f);
                    break;
                case 1:
                    Out(half + 1.5f, 0.6f, 12f, () => o.Cart(false), 2f);
                    Out(half + 0.7f, -front + 0.9f, 0f, () => o.Crate(Orange), 0.7f);
                    Out(half + 0.7f, -front + 1.6f, 6f, () => o.Crate(Pear), 0.7f);
                    Out(-half - 1.0f, front - 1.6f, 100f, () => o.Ladder(2.6f), 0.7f);
                    break;
                case 2:
                    Out(half + 1.5f, -0.4f, 4f, () => o.Canoe(new Color(0.70f, 0.24f, 0.12f, 0f)), 1.6f);
                    Out(-half - 1.4f, front * 0.45f, 90f, o.FishRack, 1.3f);
                    Out(half + 0.05f, front * 0.55f, 90f, () => o.FishNet(1.7f, 1.2f), 0f, 2.3f);
                    break;
                default:
                    Out(half + 1.3f, 0.4f, 90f, () => o.Hay(3), 1.4f);
                    Out(half + 0.8f, front - 1.0f, 0f, () => o.SackPile(3, Nut), 1f);
                    Out(-half - 1.3f, 0.9f, 0f, o.ChoppingStump, 1.2f);
                    break;
            }
        }

        private void Barn()
        {
            _level = 0.05f;
            float x = _house.InX, z = _house.InZ, edge = _house.LoftEdge;
            var c = Inside;
            In(x - 2.2f, 2.9f, 178f, () => c.Cart(false), 1.8f);
            In(-x + 1.0f, -z + 1.2f, 90f, () => c.Hay(3), 1.3f);
            In(-x + 2.4f, -z + 0.9f, 4f, () => c.Hay(3), 1.3f);
            In(-x + 1.2f, -z + 2.7f, 84f, () => c.Hay(2), 1.2f);
            In(0.4f, -z + 0.42f, -3f, () => c.Hay(2), 1.2f);
            In(x - 0.10f, 0.1f, -90f, c.ToolRack, 0f);
            In(x - 0.8f, -z + 0.7f, 0f, () => c.SackPile(4, Nut), 1f);
            In(x - 2.0f, -z + 0.7f, 20f, () => c.SackPile(3, Pear), 0.9f);
            In(x - 0.5f, -z + 2.1f, 0f, () => c.Barrel(), 0.6f);
            In(x - 0.5f, -z + 2.8f, 0f, () => c.Barrel(true), 0.6f);
            In(x - 1.2f, -z + 2.5f, 12f, () => c.Crate(Pear), 0.6f);
            In(-x + 0.6f, z - 1.1f, 90f, c.LogPile, 1f);
            In(x - 0.6f, z - 1.0f, 0f, c.ChoppingStump, 1f);
            In(0f, _house.Depth * 0.05f, 0f, () => c.Chandelier(0.75f, 0.42f), 0f, _house.Height - 0.30f);
            In(1.9f, edge + 0.01f, 0f, c.WallLamp, 0f, 2.0f);
            In(-x + 0.02f, 0.9f, 90f, c.WallLamp, 0f, 1.95f);
            In(x - 0.02f, z - 2.1f, -90f, c.WallLamp, 0f, 1.95f);
            In(-1.7f, z - 0.02f, 180f, c.WallLamp, 0f, 2.05f);
            In(x - 0.02f, 2.75f, -90f, c.Tack, 0.5f);
            In(-0.4f, 0.4f, 0f, () => c.Litter(_house.InX * 1.5f, _house.InZ * 1.5f, 420), 0f);
            In(-x + 1.4f, -z + 1.7f, 12f, () => c.Litter(3.0f, 3.0f, 300), 0f);
            // The loose hay forked down from the loft, under the pulley that takes the bales up.
            In(0.75f, -z + 1.95f, 0f, () => c.Mound(1.30f, 1.02f), 1.6f);
            In(1.75f, -z + 3.05f, 70f, () => c.Mound(0.75f, 0.22f), 0f);
            In(-1.35f, -z + 2.0f, 30f, () => c.Mound(0.95f, 0.16f), 0f);
            In(-x + 2.2f, -z + 3.6f, 200f, () => c.Mound(0.85f, 0.14f), 0f);
            In(x - 2.9f, 0.7f, 100f, () => c.Mound(0.80f, 0.12f), 0f);
            In(0.75f, edge + 0.42f, 0f, () => c.Pulley(1.55f), 0f, 2.72f);
            // Under the stairs, what has no other place.
            In(-x + 0.55f, -0.55f, 90f, () => c.Crate(Nut), 0.6f);
            In(-x + 0.60f, 0.15f, 82f, () => c.Crate(Orange, 0.62f, 0.44f, 0.30f, false), 0.6f);
            In(-x + 0.55f, -1.25f, 0f, () => c.Barrel(), 0.6f);
            In(-x + 2.35f, -z + 1.75f, 0f, c.Pitchfork, 0f);
            Place("ferramentas", x - 0.95f, 0.1f, 90f);
            Place("palha", -x + 2.55f, -z + 2.65f, -95f);
            Upstairs(() =>
            {
                In(-x + 1.4f, -z + 0.9f, 3f, () => c.Hay(3), 1.2f);
                In(-x + 2.7f, -z + 1.0f, -5f, () => c.Hay(2), 1.2f);
                In(x - 0.9f, -z + 1.6f, 88f, () => c.Hay(3), 1.2f);
                In(x - 1.0f, -1.9f - 1.0f, 94f, () => c.Hay(2), 1.2f);
                In(x - 2.6f, -z + 0.7f, 0f, () => c.SackPile(3, Nut), 0.8f);
                Chests.Add((new Vector3(0.7f, _house.Loft, -z + 0.65f), 0f));
            });
            var o = Outside;
            float half = _house.Width * 0.5f, front = _house.Depth * 0.5f;
            Out(-half - 1.1f, 1.0f, 90f, () => o.Hay(3), 1.3f);
            Out(-half - 0.9f, -2.4f, 88f, o.LogPile, 1.2f);
            Out(half + 0.7f, 2.2f, 0f, () => o.Barrel(true), 0.6f);
            Out(half + 1.0f, -1.0f, 80f, () => o.Ladder(2.9f), 0.7f);
            Out(half - 0.4f, front + 2.6f, -20f, o.HitchingRail, 1.4f);
            Yard("terreiro", -1.1f, front + 1.9f, 25f);
        }
    }
}
