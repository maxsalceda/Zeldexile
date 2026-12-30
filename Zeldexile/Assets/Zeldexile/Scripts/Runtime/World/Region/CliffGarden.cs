using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>Hanging stonecrop and flowering creepers on the limestone.
    /// Each rosette roots on a terrain triangle and grows along its plane.</summary>
    internal static class CliffGarden
    {
        private static InstancedNature.Kind[] _kinds;

        /// <summary>Creepers over the upright faces of a ruin, in clumps. Call after <see cref="Build"/>, before the plants are sorted.</summary>
        internal static void Drape(RegionWorld world, Transform piece, Mesh mesh, float amount)
        {
            var points = mesh.vertices;
            var corners = mesh.triangles;
            var turn = piece.localToWorldMatrix;
            var salt = Mathf.RoundToInt(piece.position.x * 13f) * 31 + Mathf.RoundToInt(piece.position.z * 7f);
            var seed = world.Field.Data.seed + 911;
            for (var t = 0; t < corners.Length; t += 3)
            {
                Vector3 a = turn.MultiplyPoint3x4(points[corners[t]]), b = turn.MultiplyPoint3x4(points[corners[t + 1]]), c = turn.MultiplyPoint3x4(points[corners[t + 2]]);
                var n = Vector3.Cross(b - a, c - a);
                var area = n.magnitude * 0.5f;
                if (area < 1e-5f) continue;
                n.Normalize();
                if (n.y > 0.45f || n.y < -0.25f) continue;
                float Roll(int k) => RegionMath.Hash01(seed, salt, t, k);
                var middle = (a + b + c) / 3f;
                var groups = RegionMath.Fbm((middle.x + middle.z) * 0.21f, middle.y * 0.19f + middle.z * 0.11f, seed + salt, 2) * 0.5f + 0.5f;
                if (Roll(0) > area * amount * 1.7f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 0.72f, groups))) continue;
                var size = 0.40f + 0.62f * Roll(2);
                if (middle.y - piece.position.y < size * 1.1f) continue;
                var variant = Roll(3) < 0.2f ? 2 : Roll(4) < 0.5f ? 0 : 1;
                var rotation = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, 36f * Roll(5) - 18f);
                world.Nature.Add(_kinds[variant], Matrix4x4.TRS(middle - rotation * Vector3.up * (1.25f * size) + n * 0.01f, rotation, Vector3.one * size), size * 1.08f);
            }
        }

        public static void Build(RegionWorld world)
        {
            var field = world.Field;
            var nature = world.Nature;
            var kinds = _kinds = new InstancedNature.Kind[3];
            for (int i = 0; i < kinds.Length; i++)
                kinds[i] = nature.AddKind(new InstancedNature.Kind
                {
                    Name = "hera_" + i,
                    Near = Sprig(i, false), Far = Sprig(i, true),
                    WindStrength = 0.64f, CastShadows = true, Outline = false,
                    LodDistance = 42f, DrawDistance = 218f
                });

            Vector3 At(int i, int j) => new Vector3(i * field.Cell, field.At(i, j).H, j * field.Cell);
            var seed = field.Data.seed + 837;
            // The wet rock of the rain forest wears a thicker coat, thickest inside the cleft the jungle closed.
            var rainforest = RainforestPlants.In(world);
            var way = rainforest ? JungleWay.Of(world.Terrain) : null;
            var coats = new InstancedNature.Kind[rainforest ? 3 : 0];
            for (int i = 0; i < coats.Length; i++) coats[i] = world.Kind("manto_de_parede_" + i);
            void Coat(int id, int j, Vector3 a, Vector3 b, Vector3 c, Vector3 n, float area)
            {
                ref var s = ref field.Nearest(a.x, a.z);
                if (s.Jungle < 0.2f || s.Water != WaterKind.None) return;
                float Roll(int k) => RegionMath.Hash01(seed + 5, id, j, k);
                var closed = way != null ? way.Inside(new P2(a.x, a.z)) : 0f;
                var patches = Mathf.InverseLerp(-0.12f, 0.35f, RegionMath.Fbm(a.x * 0.09f + a.y * 0.06f, a.z * 0.09f, seed + 5, 2));
                // One coat covers some seven square metres.
                var count = area * s.Jungle * Mathf.Lerp(0.085f * patches, 0.22f, closed);
                for (int k = 0; k < 4 && Roll(k * 5) < count - k; k++)
                {
                    var at = Vector3.Lerp(a, Vector3.Lerp(b, c, Roll(k * 5 + 1)), Mathf.Sqrt(Roll(k * 5 + 2)));
                    var size = Mathf.Lerp(0.75f, 1.25f, Roll(k * 5 + 3));
                    var pick = Roll(k * 5 + 4);
                    var rotation = Quaternion.LookRotation(n, Vector3.up);
                    // It hangs from its own middle: half of it over the spot, half under.
                    var origin = world.Origin + at - rotation * Vector3.up * (1.6f * size) - n * 0.05f;
                    nature.Add(coats[pick < 0.45f ? 0 : pick < 0.8f ? 1 : 2], Matrix4x4.TRS(origin, rotation, Vector3.one * size), 3f * size);
                }
            }

            void Plant(int i, int j, int face, Vector3 a, Vector3 b, Vector3 c)
            {
                var n = Vector3.Cross(b - a, c - a);
                var area = n.magnitude * 0.5f;
                n.Normalize();
                if (n.y > 0.62f) return;
                var id = 2 * i + face;
                if (rainforest) Coat(id, j, a, b, c, n, area);
                float Roll(int k) => RegionMath.Hash01(seed, id, j, k);
                // A wet belt supports more runners. Leave large areas of bare stone.
                float groups = RegionMath.Fbm(a.x * 0.13f + a.y * 0.047f, a.z * 0.13f, seed, 2);
                float density = Mathf.SmoothStep(0.004f, 0.114f, Mathf.InverseLerp(-0.32f, 0.44f, groups));
                int count = Mathf.Min(5, Mathf.FloorToInt(area * density + Roll(0)));
                for (int k = 0; k < count; k++)
                {
                    var start = 1 + 6*k;
                    var u = Mathf.Sqrt(0.13f + 0.79f * Roll(start));
                    var v = 0.06f + 0.88f * Roll(start + 1);
                    var surface = Vector3.Lerp(a, Vector3.Lerp(b, c, v), u);
                    if (surface.y < 0.4f || field.Nearest(surface.x, surface.z).Water != WaterKind.None) continue;
                    float size = 0.42f + 1.02f * Roll(start + 2);
                    int variant = Roll(start + 3) < 0.24f ? 2 : Roll(start + 4) < 0.5f ? 0 : 1;
                    var rotation = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, 42f * Roll(start + 5) - 21f);
                    var origin = world.Origin + surface - rotation * Vector3.up * (1.25f * size) - n * 0.011f;
                    nature.Add(kinds[variant], Matrix4x4.TRS(origin, rotation, Vector3.one * size), size * 1.08f);
                }
            }

            for (int j = 0; j < field.CountV - 1; j++)
            for (int i = 0; i < field.CountU - 1; i++)
            {
                var a = At(i, j);
                var b = At(i, j+1);
                var c = At(i+1, j+1);
                var d = At(i+1, j);
                if (Mathf.Max(Mathf.Max(a.y,b.y), Mathf.Max(c.y,d.y)) -
                    Mathf.Min(Mathf.Min(a.y,b.y), Mathf.Min(c.y,d.y)) < field.Cell * 0.84f) continue;
                if (field.MainDiagonal(i, j))
                {
                    Plant(i,j,0,a,b,c);
                    Plant(i,j,1,a,c,d);
                }
                else
                {
                    Plant(i,j,0,a,b,d);
                    Plant(i,j,1,b,c,d);
                }
            }

            if (rainforest) RainforestPlants.CloseCleft(world);
        }

        private static Mesh Sprig(int variant, bool far)
        {
            var b = new Builder();
            var heart = new Vector3(0, 1.25f, 0.012f);
            var dark = new Color(0.073f, 0.254f, 0.13f, 0.02f);
            var leaf = variant == 0 ? new Color(0.32f, 0.68f, 0.19f, 0.42f) : new Color(0.22f, 0.61f, 0.28f, 0.49f);
            var yellow = new Color(0.73f, 0.83f, 0.22f, 0.51f);
            int Add(Vector3 p, Color col, float tilt = 0.3f) =>
                b.Add(p, new Vector3(0f, tilt, 1f).normalized, col, Vector4.zero);
            void Face(int x, int y, int z) => b.Tri(x, y, z, b.Vertices[x] - Vector3.forward);
            void Petal(Vector3 root, Vector3 tip, float width, Color low, Color high)
            {
                var mid = Vector3.Lerp(root, tip, 0.42f);
                var side = Vector3.Cross(tip-root, Vector3.forward).normalized * width;
                var a = Add(root, low);
                var l = Add(mid - side, Color.Lerp(low, high, 0.66f), 0.5f);
                var r = Add(mid + side, Color.Lerp(low, high, 0.29f), -0.1f);
                var peak = Add(tip, high);
                Face(a, l, peak);
                Face(a, peak, r);
            }
            for (int arm = -1; arm <= 1; arm++)
            {
                float length = (arm == 0 ? 1.12f : arm < 0 ? 0.65f : 0.48f) * (variant == 1 ? 0.54f : 1f);
                var basePoint = heart + Vector3.right * (arm * 0.053f);
                int nodes = Mathf.CeilToInt(length * (far ? 3.1f : 10f));
                var last = basePoint;
                for (int i = 1; i <= nodes; i++)
                {
                    float t = i / (float)nodes;
                    var p = basePoint + new Vector3(arm * 0.21f * t + 0.042f * Mathf.Sin(8f*t + variant*2) + (variant - 1) * 0.16f * t,
                        -t * length, 0.026f * t + 0.03f * Mathf.Sin(t * Mathf.PI));
                    if (far)
                        Petal(last, p + Vector3.down * 0.09f, 0.139f - 0.05f*t, dark, leaf);
                    else
                    {
                        var w = Vector3.right * 0.008f;
                        int a = Add(last-w,dark), d = Add(last+w,dark), e = Add(p-w,dark), f = Add(p+w,dark);
                        Face(a,d,e);
                        Face(d,e,f);
                        int side = (i+arm) % 2 == 0 ? 1 : -1;
                        float scale = 0.18f - 0.082f*t;
                        Petal(p, p + new Vector3(side*scale, -scale*0.71f, 0.047f), 0.46f*scale, dark,
                            Color.Lerp(leaf, yellow, 0.43f * Mathf.Pow(t, 2)));
                    }
                    last = p;
                }
            }
            for (int i = 0; i < (far ? 6 : 14); i++)
            {
                var angle = i*2.4f + variant;
                float size = (0.21f + 0.056f * Mathf.Cos(0.82f * i)) * (variant == 1 ? 1.18f : 1f);
                var p = heart + new Vector3(size * Mathf.Cos(angle), size * Mathf.Sin(angle), 0.03f + 0.009f*i);
                Petal(heart, p, far ? 0.11f : 0.058f, dark, Color.Lerp(leaf, yellow, i/19f));
            }
            if (variant == 2 && !far)
            {
                for (int j = 0; j < 3; j++)
                {
                    var p = heart + new Vector3(0.119f * (j-1), 0.042f - 0.145f*(j%2), 0.14f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 1.25664f + j;
                        var tip = p + new Vector3(Mathf.Cos(a)*0.066f, Mathf.Sin(a)*0.066f, 0.028f);
                        Petal(p, tip, 0.024f, new Color(0.99f, 0.39f, 0.06f, 0.2f), new Color(1f, 0.86f, 0.41f, 0.37f));
                    }
                }
            }
            return StylizedTree.Finish(b, "Hera de falésia " + variant);
        }
    }
}
