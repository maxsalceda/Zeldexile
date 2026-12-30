using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>Fronds, fallen leaves and small colonies growing beneath the valley's trees.</summary>
    internal static class ForestFloor
    {
        public static Mesh ForModel(string name)
        {
            switch (name)
            {
                case "samambaia_0": return Fern(name, 0);
                case "samambaia_1": return Fern(name, 1);
                case "samambaia_0_lod": return Fern(name, 0, true);
                case "samambaia_1_lod": return Fern(name, 1, true);
                case "folhas_cobre": return FallenLeaves(name);
                case "cogumelos_mel": return Mushrooms(name);
                default: return null;
            }
        }

        // Each root starts inside the hill and meets the trunk. On a ledge, retract
        // it towards the trunk until it finds soil, without displacing the tree.
        public static void Roots(RegionWorld world, Vector3 trunk, float radius, float yaw, string species = null)
        {
            if (RainforestPlants.Buttresses(world, trunk, radius, yaw, species)) return;
            var kind = world.Kind("raiz");
            for (int j = 0; j < 6; j++)
            {
                float angle = yaw + j * 1.0472f + RegionMath.Hash01(233, j) * 0.36f;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var collar = trunk + radius * (dir * 0.52f + Vector3.up * (1.25f + 0.44f * RegionMath.Hash01(613, j)));
                var reach = radius * (2.38f + RegionMath.Hash01(451, j) * 1.28f);
                for (int attempt = 0; attempt < 3; attempt++, reach *= 0.72f)
                {
                    var toe = trunk + dir * reach;
                    float u = toe.x - world.Origin.x, v = toe.z - world.Origin.z;
                    if (!world.Field.Contains(u, v)) continue;
                    toe.y = world.Field.WorldY(u, v) - radius * 0.4f;
                    float drop = trunk.y - toe.y;
                    if (drop < -radius * 0.55f || drop > reach * 0.95f) continue;
                    var axis = collar - toe;
                    var scale = new Vector3(radius, radius, axis.magnitude);
                    world.Nature.Add(kind, Matrix4x4.TRS(toe, Quaternion.LookRotation(axis), scale), axis.magnitude);
                    break;
                }
            }
        }

        // Keep the scatter seed and IDs intact. Place each clump on the actual slope
        // beneath its host rather than assuming the whole root area is horizontal.
        public static void UnderTree(RegionWorld world, ScatterInstance tree, bool orchard)
        {
            float Roll(int n) => RegionMath.Hash01(world.Data.seed + 263, tree.CellU, tree.CellV, n);
            // Under the closed forest the great leaves and the litter are planted by their own layers.
            var rainforest = !orchard && RainforestPlants.In(world);
            if (rainforest) RainforestPlants.OnTree(world, tree);
            int count = orchard ? 3 : rainforest ? 2 : 7;
            for (int j = 0; j < count; j++)
            {
                var r = Roll(j * 4);
                var cap = !orchard && j == 0 && r < 0.39f;
                var fern = !orchard && j == 1 && r < 0.68f;
                float a = j * 2.4f + tree.Yaw * Mathf.Deg2Rad + Roll(j * 4 + 1);
                float distance = (cap ? 0.96f : fern ? 1.58f : 0.68f + r * 2.22f) * tree.Scale;
                float u = tree.U + Mathf.Cos(a) * distance;
                float v = tree.V + Mathf.Sin(a) * distance;
                if (!world.Field.Contains(u, v)) continue;
                ref var s = ref world.Field.Nearest(u, v);
                if (s.Water != WaterKind.None || s.Path > 0.35f || s.Cliff > 0.2f) continue;
                var up = world.GroundNormal(u, v);
                if (up.y < 0.8f) continue;
                var rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, Roll(j * 4 + 2) * 360f, 0f);
                var scale = 0.68f + Roll(j * 4 + 3) * 0.62f;
                var location = world.WorldAt(u, v, fern || cap ? -0.018f : 0.012f);
                var kind = world.Kind(cap ? "cogumelos_mel" : fern ? "samambaia_1" : "folhas_cobre");
                world.Nature.Add(kind, Matrix4x4.TRS(location, rotation, Vector3.one * scale), scale * (fern ? 0.85f : 0.45f));
            }
        }

        // Double-sided, folded along the central vein. The same wind weight on
        // adjacent vertices avoids tearing the leaflet away from its stem.
        private static void Face(Builder b, int a, int c, int d)
        {
            b.Triangles.Add(a); b.Triangles.Add(c); b.Triangles.Add(d);
            b.Triangles.Add(a); b.Triangles.Add(d); b.Triangles.Add(c);
        }

        private static void Leaf(Builder b, Vector3 root, Vector3 tip, Vector3 halfWidth, Vector3 normal, Color low, Color high)
        {
            var mid = Vector3.Lerp(root, tip, 0.44f);
            var edge = Color.Lerp(low, high, 0.6f);
            int start = b.Add(root, normal, low, Vector4.zero);
            int l = b.Add(mid - halfWidth, normal, edge, Vector4.zero);
            int r = b.Add(mid + halfWidth, normal, Color.Lerp(low, high, 0.3f), Vector4.zero);
            int peak = b.Add(tip, normal, high, Vector4.zero);
            Face(b, start, l, peak);
            Face(b, start, peak, r);
        }

        private static Mesh Fern(string name, int variant, bool far = false)
        {
            var b = new Builder();
            var random = new System.Random(834 + variant);
            var dark = new Color(0.055f, 0.25f, 0.18f, 0f);
            var light = variant == 0 ? new Color(0.47f, 0.81f, 0.23f, 0.7f) : new Color(0.24f, 0.72f, 0.4f, 0.64f);
            for (int i = 0; i < 9; i++)
            {
                float a = 2.4f * i + variant;
                float size = StylizedTree.Range(random, 0.72f, 1.08f);
                float bend = i / 8f;
                var ray = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var outwards = ray * (0.67f - 0.45f * bend) * size;
                var side = Vector3.Cross(ray, Vector3.up);
                Vector3 Point(float t) => outwards * (t * (0.7f + t * 0.3f))
                    + Vector3.up * (size * t * (1.09f - t * (0.91f - bend * 0.52f)) - 0.04f);
                var tip = Color.Lerp(light, new Color(0.78f, 0.88f, 0.32f, 0.8f), bend * 0.5f);
                if (far)
                {
                    // Fold each frond into a pair of broad shapes at distance.
                    var mid = Point(0.55f);
                    var normal = Vector3.Cross(side, Point(1f)).normalized;
                    Leaf(b, Point(0f), mid, side * 0.094f, normal, dark, Color.Lerp(dark, tip, 0.55f));
                    Leaf(b, mid, Point(1f), side * 0.13f, normal, Color.Lerp(dark, tip, 0.55f), tip);
                    continue;
                }
                int lastL = 0, lastR = 0;
                for (int j = 0; j <= 8; j++)
                {
                    var t = j / 8f;
                    var p = Point(t);
                    var along = (Point(t + 0.03f) - p).normalized;
                    var normal = Vector3.Cross(side, along).normalized;
                    var shade = Color.Lerp(dark, tip, t);
                    var spine = side * (0.013f - t * 0.009f);
                    int l = b.Add(p - spine, normal, shade, Vector4.zero);
                    int r = b.Add(p + spine, normal, shade, Vector4.zero);
                    if (j > 0)
                    {
                        Face(b, lastL, lastR, r);
                        Face(b, lastL, r, l);
                    }
                    lastL = l;
                    lastR = r;
                    if (j < 2 || j == 8) continue;
                    var length = (0.036f + 0.115f * Mathf.Sin(t * Mathf.PI)) * size;
                    var edge = Color.Lerp(shade, tip, 0.3f);
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        var leafTip = p + (side * sign + along * 0.6f + normal * 0.22f) * length;
                        Leaf(b, p, leafTip, along * length * 0.28f, normal, shade, edge);
                    }
                }
            }
            return StylizedTree.Finish(b, name);
        }

        private static Mesh FallenLeaves(string name)
        {
            var b = new Builder();
            for (int i = 0; i < 5; i++)
            {
                var turn = Quaternion.Euler(0f, 137f * i, 0f);
                var p = turn * Vector3.right * (i * 0.067f);
                var tint = Color.Lerp(new Color(0.43f, 0.18f, 0.075f, 0f), new Color(0.86f, 0.61f, 0.17f, 0f), i * 0.24f);
                Leaf(b, p, p + turn * new Vector3(0f, 0.013f, 0.16f + i * 0.021f),
                    turn * Vector3.right * 0.058f, Vector3.up, tint * 0.6f, tint);
            }
            return StylizedTree.Finish(b, name);
        }

        private static Mesh Mushrooms(string name)
        {
            var b = new Builder();
            var stem = new Color(0.91f, 0.76f, 0.51f, 0f);
            var cap = new Color(0.96f, 0.43f, 0.09f, 0f);
            var radii = new[] { 0.036f, 0.021f, 0.122f, 0.11f, 0.069f, 0.002f };
            var levels = new[] { -0.095f, 0.175f, 0.16f, 0.214f, 0.246f, 0.261f };
            for (int i = 0; i < 4; i++)
            {
                float scale = 1f - i * 0.185f;
                var center = Quaternion.Euler(0f, 126f * i, 0f) * Vector3.right * (i == 0 ? 0f : 0.24f);
                for (int j = 0; j < radii.Length; j++)
                {
                    int start = b.Vertices.Count;
                    for (int k = 0; k < 8; k++)
                    {
                        var radial = Quaternion.Euler(0f, 45f * k, 0f) * Vector3.forward;
                        var normal = Vector3.Lerp(radial, Vector3.up, Mathf.Clamp01((j - 2f) * 0.41f)).normalized;
                        var tint = j <= 2 ? stem * (j == 1 ? 1f : 0.64f) : Color.Lerp(cap, stem, (j - 3) * 0.18f);
                        b.Add(center + (radial * radii[j] + Vector3.up * levels[j]) * scale, normal, tint, Vector4.zero);
                        if (j == 0) continue;
                        int a = start + k, next = start + (k + 1) % 8;
                        b.Triangles.Add(a - 8); b.Triangles.Add(next - 8); b.Triangles.Add(a);
                        b.Triangles.Add(a); b.Triangles.Add(next - 8); b.Triangles.Add(next);
                    }
                }
            }
            return StylizedTree.Finish(b, name);
        }
    }
}
