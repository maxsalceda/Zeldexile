using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// How the rain forest dresses what the scatter planted: buttresses, lianas and climbers on its giants, bromeliads on its
    /// stones, moss on its fallen trunks, and the green roof of the cleft the jungle closed. Only in a region by the sea; the
    /// meshes are StylizedTree.Rainforest.
    /// </summary>
    internal static class RainforestPlants
    {
        /// <summary>Whether this region has a rain forest at all.</summary>
        public static bool In(RegionWorld world) => world.Data.lake != null && world.Data.lake.sea;

        /// <summary>How a family of these plants is drawn: steps, reach, shadows. False when the family is not one of them.</summary>
        public static bool Dress(InstancedNature.Kind kind, string family, string model, Material leaves)
        {
            (float mid, float lod, float draw, float wind, bool shadows) look;
            if (model.StartsWith(ScatterCatalog.MossyLog)) look = (18f, 48f, 170f, 0.5f, true);
            else if (model.StartsWith("arco_da_mata")) look = (34f, 170f, 420f, 0.8f, true);
            else if (model.StartsWith("manto_de_parede")) look = (22f, 55f, 230f, 0.7f, false);
            else
                switch (family)
                {
                    case ScatterCatalog.LowPalm: look = (19f, 50f, 120f, 1f, true); break;
                    case ScatterCatalog.Heliconia: look = (20f, 52f, 120f, 1f, true); break;
                    case ScatterCatalog.Taioba: look = (17f, 42f, 95f, 0.9f, true); break;
                    case ScatterCatalog.Guaimbe: look = (17f, 42f, 95f, 0.9f, true); break;
                    case ScatterCatalog.FernStand: look = (15f, 38f, 90f, 1f, false); break;
                    case "bromelia": look = (11f, 28f, 62f, 0.5f, false); break;
                    case "cipo": look = (24f, 55f, 115f, 1f, false); break;
                    case "trepadeira": look = (18f, 42f, 85f, 0.7f, false); break;
                    case "sapopema": look = (22f, 60f, 170f, 0f, true); break;
                    case ScatterCatalog.Litter: look = (0f, 0f, 40f, 0f, false); break;
                    default: return false;
                }

            if (look.mid > 0f)
            {
                kind.Mid = NatureMeshes.Get(model + "_meio");
                kind.MidDistance = look.mid;
                kind.LodDistance = look.lod;
            }
            kind.DrawDistance = look.draw;
            kind.WindStrength = look.wind;
            kind.CastShadows = look.shadows;
            kind.Outline = false;
            kind.Painted = true;
            kind.Paint = leaves;
            return true;
        }

        /// <summary>The model a fallen trunk wears here, or null to keep its own.</summary>
        public static string LogOf(RegionWorld world, string layer, ScatterInstance inst) =>
            layer == ScatterCatalog.Log && In(world) && world.Field.Nearest(inst.U, inst.V).Jungle > 0.3f ? ScatterCatalog.MossyLog + "_" + inst.Variant : null;

        private static float Roll(RegionWorld world, ScatterInstance inst, int n) => RegionMath.Hash01(world.Data.seed + 7300, inst.CellU + inst.Layer * 7919, inst.CellV, n);

        private static bool Clear(RegionWorld world, float u, float v, float room)
        {
            if (!world.Field.Contains(u, v)) return false;
            ref var s = ref world.Field.Nearest(u, v);
            return s.Clearing < 0.4f && s.PathDistance > Scatterer.PathHalfWidth(s.PathKind) + room;
        }

        // ---------------------------------------------------------------- giants

        /// <summary>
        /// Read from the model itself: where its lowest leaves hang over each spot, and how far the bark stands out at each
        /// height and side. Trunks lean and swell, so a number for the whole tree would leave plants floating.
        /// </summary>
        private sealed class Anatomy
        {
            private const int Side = 24, Sides = 12, Floors = 8;
            private readonly float[] _leaves = new float[Side * Side], _bark = new float[Sides * Floors];

            public Anatomy(Mesh mesh, float trunk)
            {
                for (var i = 0; i < _leaves.Length; i++) _leaves[i] = float.MaxValue;
                var near = new float[_bark.Length];
                var count = new int[_bark.Length];
                foreach (var p in mesh.vertices)
                {
                    var r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                    if (p.y > 4.5f && r > trunk * 1.8f)
                    {
                        int x = Mathf.FloorToInt(p.x) + Side / 2, z = Mathf.FloorToInt(p.z) + Side / 2;
                        if (x >= 0 && z >= 0 && x < Side && z < Side) _leaves[z * Side + x] = Mathf.Min(_leaves[z * Side + x], p.y);
                    }

                    if (p.y < 0f || p.y >= Floors * 0.75f || r > trunk * 2f || r < trunk * 0.3f) continue;
                    var k = (int)(p.y / 0.75f) * Sides + SideOf(Mathf.Atan2(p.z, p.x));
                    near[k] += r;
                    count[k]++;
                }

                for (var k = 0; k < _bark.Length; k++) _bark[k] = count[k] > 0 ? near[k] / count[k] : 0f;
            }

            private static int SideOf(float angle) => Mathf.FloorToInt(Mathf.Repeat(angle / (Mathf.PI * 2f), 1f) * Sides) % Sides;

            public bool Leaves(float x, float z, out float y)
            {
                int i = Mathf.FloorToInt(x) + Side / 2, j = Mathf.FloorToInt(z) + Side / 2;
                y = float.MaxValue;
                if (i < 1 || j < 1 || i >= Side - 1 || j >= Side - 1) return false;
                y = _leaves[j * Side + i];
                // Under the rim the end of a rope would show from outside: the crown must go on to every side.
                for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                    if (_leaves[(j + dz) * Side + i + dx] > y + 2.5f) return false;
                return y < float.MaxValue;
            }

            /// <summary>How far from the axis the bark is; 0 where the model tells nothing.</summary>
            public float Bark(float angle, float y) => _bark[Mathf.Clamp((int)(y / 0.75f), 0, Floors - 1) * Sides + SideOf(angle)];
        }

        private static readonly Dictionary<Mesh, Anatomy> Known = new Dictionary<Mesh, Anatomy>();

        /// <summary>Lianas out of the crown and gardens on the trunk of a tree of the closed forest.</summary>
        public static void OnTree(RegionWorld world, ScatterInstance tree)
        {
            var layer = world.Scatterer.Layers[tree.Layer].Id;
            var great = layer == ScatterCatalog.FigTree || layer == ScatterCatalog.Jequitiba;
            if (!great && layer != ScatterCatalog.BroadTree && layer != ScatterCatalog.Sapucaia && layer != ScatterCatalog.MangoTree) return;
            float jungle = world.Field.Nearest(tree.U, tree.V).Jungle, scale = tree.Scale;
            if (jungle < 0.35f || !great && Roll(world, tree, 0) > 0.55f * jungle) return;
            var species = TreeSpecies.Of(layer);
            var mesh = world.Kind(layer + "_" + tree.Variant).Near;
            if (mesh == null) return;
            var trunk = species.TrunkOf(tree.Variant);
            if (!Known.TryGetValue(mesh, out var body)) Known[mesh] = body = new Anatomy(mesh, trunk);
            var foot = world.WorldAt(tree.U, tree.V);
            var turn = Quaternion.Euler(0f, tree.Yaw, 0f);

            var ropes = layer == ScatterCatalog.FigTree ? 4 : great ? 3 : 1;
            for (var i = 0; i < ropes; i++)
            {
                var a = (i + Roll(world, tree, 10 + i)) * Mathf.PI * 2f / ropes;
                var reach = trunk + Mathf.Lerp(1.1f, layer == ScatterCatalog.FigTree ? 5.4f : 3.8f, Roll(world, tree, 20 + i));
                var local = new Vector3(Mathf.Cos(a) * reach, 0f, Mathf.Sin(a) * reach);
                if (!body.Leaves(local.x, local.z, out var leaves)) continue;
                var at = turn * local * scale;
                float u = tree.U + at.x, v = tree.V + at.z;
                if (!Clear(world, u, v, 2.2f)) continue;
                var ground = world.WorldAt(u, v);
                // It goes a good way up into the leaves: nobody sees where it is tied.
                var tall = foot.y + (leaves + 1.7f) * scale - ground.y;
                if (tall < 4.6f || tall > 14f) continue;
                Hang(world, ground, tall, Roll(world, tree, 30 + i), Roll(world, tree, 40 + i));
            }

            var gardens = layer == ScatterCatalog.FigTree ? 4 : great ? 3 : 1;
            for (var i = 0; i < gardens; i++)
            {
                var a = Mathf.PI * 2f * (i * 0.382f + Roll(world, tree, 50));
                var high = i % 2 == 0 ? 0.05f : 2.3f;
                var size = Mathf.Lerp(0.85f, 1.2f, Roll(world, tree, 60 + i)) * (great ? 1.15f : 0.9f);
                var bark = body.Bark(a, high + 1f);
                if (bark <= 0f) continue;
                var outward = turn * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var variant = high > 1f ? 1 + (int)(Roll(world, tree, 70 + i) * 2f) % 2 : Roll(world, tree, 70 + i) < 0.7f ? 0 : 2;
                world.Nature.Add(world.Kind("trepadeira_" + variant), Matrix4x4.TRS(foot + outward * (bark * 0.94f * scale) + Vector3.up * (high * scale), Quaternion.LookRotation(outward), Vector3.one * size), 2f * size);
            }
        }

        private static void Hang(RegionWorld world, Vector3 ground, float tall, float pick, float yaw)
        {
            var variant = pick < 0.38f ? 0 : pick < 0.60f ? 1 : pick < 0.76f ? 2 : 3;
            var stretch = tall / StylizedTree.LianaHeight;
            world.Nature.Add(world.Kind("cipo_" + variant), Matrix4x4.TRS(ground, Quaternion.Euler(0f, yaw * 360f, 0f), new Vector3(1f, stretch, 1f)), Mathf.Max(2.8f, tall * 0.55f));
        }

        /// <summary>Walls of wood at the foot of a great trunk, in place of the round roots of the other trees. radius: of the trunk.</summary>
        public static bool Buttresses(RegionWorld world, Vector3 trunk, float radius, float yaw, string species)
        {
            float u = trunk.x - world.Origin.x, v = trunk.z - world.Origin.z;
            if (radius < 0.55f || !In(world) || !world.Field.Contains(u, v) || world.Field.Nearest(u, v).Jungle < 0.25f) return false;
            // Grey like the bark of the jequitibá, or brown like that of the fig tree.
            var kind = world.Kind("sapopema_" + (species == ScatterCatalog.Jequitiba ? 0 : 1));
            // On a slope the walls of the lower side would stand on air: they are let down with the ground.
            var down = 0f;
            for (var i = 0; i < 6; i++)
            {
                var a = i * 1.0472f;
                down = Mathf.Max(down, trunk.y - world.WorldAt(u + Mathf.Cos(a) * radius * 2f, v + Mathf.Sin(a) * radius * 2f).y);
            }

            var size = new Vector3(radius, radius, radius);
            world.Nature.Add(kind, Matrix4x4.TRS(trunk + Vector3.down * Mathf.Max(0f, down - radius * 0.9f), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), size), radius * 3.4f);
            return true;
        }

        // ---------------------------------------------------------------- stones

        private static readonly Dictionary<Mesh, List<(Vector3 at, Vector3 up)>> Ledges = new Dictionary<Mesh, List<(Vector3, Vector3)>>();

        /// <summary>Bromeliads and ferns on the back of a stone of the closed forest.</summary>
        public static void OnStone(RegionWorld world, string layer, ScatterInstance stone, InstancedNature.Kind kind, Vector3 position, Quaternion rotation)
        {
            if (!ScatterCatalog.IsStone(layer) && layer != ScatterCatalog.Outcrop || !In(world)) return;
            var jungle = world.Field.Nearest(stone.U, stone.V).Jungle;
            if (jungle < 0.3f || !kind.Near.isReadable) return;
            var reach = kind.Near.bounds.extents.magnitude * stone.Scale;
            if (reach < 0.7f || Roll(world, stone, stone.Variant + 80) > 0.6f * jungle) return;
            if (!Ledges.TryGetValue(kind.Near, out var spots))
            {
                Ledges[kind.Near] = spots = new List<(Vector3, Vector3)>();
                var points = kind.Near.vertices;
                var normals = kind.Near.normals;
                var middle = kind.Near.bounds.center.y;
                for (var i = 0; i < points.Length; i++)
                    if (normals[i].y > 0.72f && points[i].y > middle) spots.Add((points[i], normals[i]));
            }

            if (spots.Count == 0) return;
            var count = Mathf.Min(4, 1 + (int)(reach * 0.8f));
            for (var i = 0; i < count; i++)
            {
                var (at, up) = spots[(int)(Roll(world, stone, 90 + i) * spots.Count) % spots.Count];
                var face = rotation * up;
                if (face.y < 0.6f) continue;
                var size = Mathf.Lerp(0.6f, 1.15f, Roll(world, stone, 100 + i));
                Set(world, "bromelia_" + (int)(Roll(world, stone, 110 + i) * 3f) % 3, position + rotation * at * stone.Scale - face * 0.03f, Quaternion.FromToRotation(Vector3.up, face) * Quaternion.Euler(0f, 360f * Roll(world, stone, 120 + i), 0f), size, 0.8f);
            }
        }

        private static void Set(RegionWorld world, string model, Vector3 at, Quaternion turn, float size, float reach) =>
            world.Nature.Add(world.Kind(model), Matrix4x4.TRS(at, turn, Vector3.one * size), reach * size);

        // ---------------------------------------------------------------- the closed cleft

        /// <summary>
        /// The roof and the floor of the cleft the jungle closed. Trees rooted at the foot of either wall lean over the way one
        /// after another; vines fall from them, great leaves crowd both sides of the way, and the same leaves spill out of the
        /// north mouth over the border: that is all that tells of it.
        /// </summary>
        public static void CloseCleft(RegionWorld world)
        {
            var way = JungleWay.Of(world.Terrain);
            if (way == null) return;
            var seed = world.Data.seed + 7500;
            float Dice(int i, int n) => RegionMath.Hash01(seed, i, n);
            float Ground(P2 p) => world.Field.Contains(p.u, p.v) ? world.Field.WorldY(p.u, p.v) : float.NaN;

            var length = way.Middle.Length;
            var trunks = new GameObject("Mata da grota").transform;
            trunks.SetParent(world.Root, false);
            var index = 0;
            for (var s = 5f; s < length - 3f; s += 4.1f + 1.6f * Dice(index, 0), index++)
            {
                var middle = way.Middle.At(s, out var dir);
                var side = index % 2 == 0 ? dir.Left : dir.Left * -1f;
                var floor = Ground(middle);
                // The foot of the wall: where the ground starts to climb.
                var foot = 5f;
                while (foot < 13f && Ground(middle + side * foot) - floor < 1.1f) foot += 0.5f;
                var root = middle + side * foot;
                var base_ = Ground(root);
                if (float.IsNaN(base_)) continue;
                var variant = (index + (int)(Dice(index, 1) * 2f)) % 3;
                var scale = Mathf.Clamp(foot / (new[] { 8.2f, 9.6f, 7.0f }[variant] * 0.74f), 0.9f, 1.4f) * Mathf.Lerp(0.95f, 1.08f, Dice(index, 2));
                var swing = (Dice(index, 3) - 0.5f) * 0.7f;
                var inward = new Vector3(-side.u, 0f, -side.v);
                inward = Quaternion.Euler(0f, swing * 57.3f, 0f) * inward;
                var turn = Quaternion.LookRotation(Vector3.Cross(inward, Vector3.up), Vector3.up);
                // Every one a little higher or lower than the last: the roof is not a ceiling.
                var at = new Vector3(world.Origin.x + root.u, base_ - 0.15f + 1.1f * Dice(index, 4), world.Origin.z + root.v);
                world.Nature.Add(world.Kind("arco_da_mata_" + variant), Matrix4x4.TRS(at, turn, Vector3.one * scale), 11f * scale);
                if (way.Distance(root) > JungleWay.Half + 0.7f)
                {
                    var go = new GameObject("Tronco inclinado");
                    go.transform.SetParent(trunks, false);
                    go.transform.SetPositionAndRotation(at, turn * Quaternion.Euler(0f, 0f, -21f));
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.radius = 0.28f * scale;
                    cap.height = 3.2f * scale;
                    cap.center = Vector3.up * 1.2f * scale;
                    go.isStatic = true;
                    world.CountCollider();
                }

                // Lianas between one tree and the next, off the way.
                for (var k = 0; k < 2; k++)
                {
                    var p = middle + side * ((k == 0 ? 1f : -1f) * Mathf.Lerp(1.6f, foot * 0.85f, Dice(index, 10 + k))) + dir * (2f * Dice(index, 12 + k));
                    if (way.Distance(p) < 1.7f || float.IsNaN(Ground(p))) continue;
                    var from = new Vector3(world.Origin.x + p.u, Ground(p), world.Origin.z + p.v);
                    Hang(world, from, Mathf.Clamp(floor + 7.2f * scale - from.y, 5f, 9.5f), Dice(index, 14 + k), Dice(index, 16 + k));
                }
            }

            // Both sides of the way, low by its edge and taller towards the walls; dead leaves on the way itself.
            for (var i = 0; i * 0.55f < length; i++)
            {
                var p = way.Way.At(i * 0.55f, out var dir);
                if (i % 4 == 0) Lay(world, null, p + dir.Left * (Dice(i, 20) - 0.5f), ScatterCatalog.Litter + "_" + i / 4 % 2, 0.9f + 0.4f * Dice(i, 21), Dice(i, 22));
                for (var k = 0; k < 2; k++)
                {
                    var off = Mathf.Lerp(1.15f, 6.5f, Mathf.Pow(Dice(i, 30 + k), 1.25f));
                    var (model, reach) = Growth(off, Dice(i, 32 + k), Dice(i, 34 + k));
                    var size = Mathf.Lerp(0.75f, 1.15f, Dice(i, 36 + k));
                    if (off < JungleWay.Half + reach * size * 0.55f) continue;
                    var spot = p + dir.Left * (k == 0 ? off : -off);
                    if (way.Distance(spot) < JungleWay.Half + reach * size * 0.5f) continue;
                    Lay(world, null, spot, model, size, Dice(i, 38 + k));
                }
            }

            Mouth(world, way, Dice);
        }

        private static (string model, float reach) Growth(float off, float pick, float which)
        {
            var two = which < 0.5f ? 0 : 1;
            if (off < 2.3f) return pick < 0.6f ? (ScatterCatalog.FernStand + "_" + two, 1.1f) : pick < 0.8f ? (ScatterCatalog.Taioba + "_2", 1f) : ("bromelia_" + two, 0.6f);
            if (pick < 0.26f) return (ScatterCatalog.FernStand + "_" + two, 1.1f);
            if (pick < 0.48f) return (ScatterCatalog.Taioba + "_" + two, 1.3f);
            if (pick < 0.68f) return (ScatterCatalog.Guaimbe + "_" + two, 1.4f);
            return pick < 0.86f ? (ScatterCatalog.LowPalm + "_" + two, 1.6f) : (ScatterCatalog.Heliconia + "_" + two, 1.5f);
        }

        /// <summary>One plant on the ground of this region, or of the neighbour when it falls beyond the border.</summary>
        private static void Lay(RegionWorld world, RegionWorld beyond, P2 p, string model, float size, float yaw)
        {
            var land = beyond ?? world;
            if (!land.Field.Contains(p.u, p.v)) return;
            ref var s = ref land.Field.Nearest(p.u, p.v);
            if (s.Water != WaterKind.None || s.StreamDistance < 0.2f || s.PathDistance < Scatterer.PathHalfWidth(s.PathKind) + 1.6f) return;
            var up = land.GroundNormal(p.u, p.v);
            if (up.y < 0.66f) return;
            var flat = model.StartsWith(ScatterCatalog.Litter);
            var turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, up), flat ? 1f : 0.4f) * Quaternion.Euler(0f, yaw * 360f, 0f);
            Set(world, model, land.WorldAt(p.u, p.v, flat ? 0f : -0.03f), turn, size, 2.2f);
        }

        /// <summary>Out of the north mouth the undergrowth runs a little way into the meadow and thins out. The valley's own plants stay as they are.</summary>
        private static void Mouth(RegionWorld world, JungleWay way, System.Func<int, int, float> dice)
        {
            var host = world.Host;
            if (host == null || host.Field == null) return;
            var start = way.Middle.Points[0];
            var border = world.Data.sizeV;
            for (var i = 0; i < 150; i++)
            {
                // Thick at the rock, only a few leaves forty metres out.
                var out_ = 40f * Mathf.Pow(dice(i, 60), 1.8f);
                var wide = Mathf.Lerp(15f, 6f, out_ / 40f);
                var across = (dice(i, 61) * 2f - 1f) * wide;
                if (Mathf.Abs(across) < 1.9f + 0.03f * out_) continue;
                var (model, reach) = Growth(Mathf.Abs(across), dice(i, 62), dice(i, 63));
                var size = Mathf.Lerp(1.15f, 0.7f, out_ / 40f) * Mathf.Lerp(0.85f, 1.1f, dice(i, 64));
                if (Mathf.Abs(across) < JungleWay.Half + reach * size * 0.55f) continue;
                Lay(world, host, new P2(start.u + across + world.Origin.x - host.Origin.x, out_ + world.Origin.z + border - host.Origin.z), model, size, dice(i, 65));
            }
        }
    }
}
