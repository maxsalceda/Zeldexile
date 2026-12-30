using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// What one sees past the limits of a region with a sea, all of it out of reach: the bed goes on under the water, the
    /// foot of the range goes on to both sides and gives way to the coarse hills of FarScenery, open sea runs to the
    /// horizon and takes the colour of the sky there, two or three islets stand offshore and, far to the south, the
    /// Ilha da Aurora barely shows. Nothing here has a collider.
    /// </summary>
    internal static class SeaHorizon
    {
        /// <summary>How far past the limits the bed is as fine as the ground, and the foot of the range beside the border with the host.</summary>
        private const float BedReach = 60f, ShoulderReach = FarScenery.ShoulderReach;
        private const float ShoulderDepth = FarScenery.ShoulderDepth;
        /// <summary>Open sea reaches this far past the limits: the camera sees 3000 m.</summary>
        private const float SeaReach = 3600f;
        /// <summary>The opaque floor under the far water (m below it): deep enough not to show, near enough to give the water a depth.</summary>
        private const float Floor = 7f;

        /// <summary>Islets: world place, radius of the part above water, height, seed.</summary>
        private static readonly (float x, float z, float radius, float height, int seed)[] Islets =
        {
            (-168f, -742f, 21f, 6.5f, 3), (1148f, -1010f, 27f, 8f, 8), (1236f, -1064f, 12f, 4.5f, 13), (205f, -1690f, 24f, 7.5f, 21)
        };

        internal static void Build(RegionWorld guest, RegionWorld host)
        {
            var data = guest.Data;
            if (data.lake == null || !data.lake.sea) return;
            var root = new GameObject("Horizonte do mar");
            root.transform.SetParent(guest.Root, false);
            root.transform.position = guest.Origin;
            var ring = host.Root.GetComponentInChildren<FarScenery.Ring>();
            var land = new Outskirts(guest, ring);
            var sector = guest.Root.Find("Terreno").GetComponentInChildren<MeshRenderer>();
            BuildLand(root, land, sector.sharedMaterial);
            Plant(guest, land);
            BuildSea(root, land);
            for (var k = 0; k < Islets.Length; k++) BuildIslet(root, guest, Islets[k], sector.sharedMaterial);
            BuildIsland(root, guest);
            SeaCurrent.Build(guest, guest.Root);
            if (ring != null) Object.Destroy(ring);
        }

        /// <summary>The ground outside the limits: the region's own relief, which gives way to the hills of the ring.</summary>
        private sealed class Outskirts
        {
            internal readonly RegionWorld World;
            internal readonly RegionData Data;
            private readonly FarScenery.Ring _ring;

            internal Outskirts(RegionWorld world, FarScenery.Ring ring)
            {
                World = world;
                Data = world.Data;
                _ring = ring;
            }

            internal float Ring(float u, float v) => _ring != null ? _ring.Y(u + World.Origin.x, v + World.Origin.z, out _) - World.Origin.y : -12f;

            internal TerrainSample At(float u, float v)
            {
                var field = World.Field;
                if (field.Contains(u, v)) return field.Nearest(u, v);
                // On the line itself the terrain copies the corner of the neighbour.
                var s = World.Terrain.Sample(u, Mathf.Min(v, Data.sizeV - 0.1f));
                var aside = Mathf.Max(-u, u - Data.sizeU);
                if (v > Data.sizeV - ShoulderDepth && aside > 0f)
                {
                    var own = RegionMath.SmoothStep(230f, 45f, aside + 18f * RegionMath.Noise(u / 40f, v / 40f, Data.seed + 71));
                    // It meets the ring on the line of the host and, past the fine bed, at its other end.
                    var clear = RegionMath.SmoothStep(8f, 25f, aside);
                    own *= RegionMath.SmoothStep(Data.sizeV - 25f * clear, Data.sizeV - 26f - 25f * clear, v);
                    own *= Mathf.Lerp(1f, RegionMath.SmoothStep(Data.sizeV - ShoulderDepth, Data.sizeV - ShoulderDepth + 70f, v), RegionMath.SmoothStep(BedReach, BedReach + 50f, aside));
                    if (own < 1f)
                    {
                        s.H = Mathf.Lerp(Ring(u, v), s.H, own);
                        s.Cliff *= own;
                        s.Forest = Mathf.Lerp(0.8f, s.Forest, own);
                        s.Water = s.H < 0f ? WaterKind.Lake : WaterKind.None;
                        s.LakeDistance = Mathf.Lerp(s.H * 2f, s.LakeDistance, own);
                        // Sand does not climb a hillside.
                        var low = RegionMath.SmoothStep(5.5f, 2.5f, s.H);
                        s.Sand *= low;
                        s.Beach *= low;
                        if (own < 0.5f)
                        {
                            s.Beach = s.Sand = s.Restinga = 0f;
                            s.RockyShore = 1f;
                        }
                    }

                    // The last row lies over the ring at one side and under it at the other, in patches: no line between two grounds.
                    if (v > Data.sizeV - 26f && aside > 25f)
                        s.H += RegionMath.SmoothStep(25f, 34f, aside) * (Mathf.Lerp(1.5f, -1.9f, (v - Data.sizeV + 25f) / 25f) + 1.5f * RegionMath.Fbm(u * 0.09f, v * 0.09f, Data.seed + 73, 2));
                }

                return s;
            }
        }

        /// <summary>Steps that are the cells of the ground beside the limit and widen away from it.</summary>
        private static List<float> Steps(float reach)
        {
            var steps = new List<float> { 0f };
            while (steps[steps.Count - 1] < reach - 0.1f)
            {
                var at = steps[steps.Count - 1];
                steps.Add(at + (at < 19f ? 2.5f : 5f));
            }
            return steps;
        }

        private static float[] Line(float from, float to, float step)
        {
            var line = new float[Mathf.RoundToInt((to - from) / step) + 1];
            for (var i = 0; i < line.Length; i++) line[i] = from + i * step;
            return line;
        }

        /// <summary>Outside steps on both sides of a line of corners, or of its two ends alone.</summary>
        private static float[] Around(float reach, float size, float[] middle)
        {
            var steps = Steps(reach);
            var all = new List<float>();
            for (var k = steps.Count - 1; k > 0; k--) all.Add(-steps[k]);
            all.AddRange(middle);
            for (var k = 1; k < steps.Count; k++) all.Add(size + steps[k]);
            return all.ToArray();
        }

        private static void BuildLand(GameObject root, Outskirts land, Material ground)
        {
            var data = land.Data;
            var cell = land.World.Field.Cell;
            var top = data.sizeV - ShoulderDepth;
            float[] West(float reach) => System.Array.FindAll(Around(reach, data.sizeU, new[] { 0f }), u => u <= 0f);
            float[] East(float reach)
            {
                var steps = Steps(reach);
                return steps.ConvertAll(s => data.sizeU + s).ToArray();
            }

            Patch("Serra a oeste", West(ShoulderReach), Line(top, data.sizeV, cell));
            Patch("Serra a leste", East(ShoulderReach), Line(top, data.sizeV, cell));
            Patch("Fundo a oeste", West(BedReach), Line(0f, top, cell));
            Patch("Fundo a leste", East(BedReach), Line(0f, top, cell));
            Patch("Fundo ao sul", Around(BedReach, data.sizeU, Line(0f, data.sizeU, cell)), System.Array.FindAll(Around(BedReach, data.sizeV, new[] { 0f }), v => v <= 0f));

            void Patch(string name, float[] us, float[] vs)
            {
                int n = us.Length, m = vs.Length;
                var samples = new TerrainSample[n * m];
                Parallel.For(0, m, j =>
                {
                    for (var i = 0; i < n; i++) samples[j * n + i] = land.At(us[i], vs[j]);
                });
                var vertices = new List<Vector3>(n * m);
                var normals = new List<Vector3>(n * m);
                var colors = new List<Color>(n * m);
                var triangles = new List<int>(n * m * 6);
                var field = land.World.Field;
                for (var j = 0; j < m; j++)
                for (var i = 0; i < n; i++)
                {
                    var p = new Vector3(us[i], samples[j * n + i].H, vs[j]);
                    vertices.Add(p);
                    // The corners of the limit are the region's own, dressed as it dresses them.
                    if (field.Contains(p.x, p.z))
                    {
                        var (own, colour) = RegionTerrainBuilder.Dressed(field, Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.z / cell));
                        normals.Add(own);
                        colors.Add(colour);
                        continue;
                    }

                    int w = Mathf.Max(0, i - 1), e = Mathf.Min(n - 1, i + 1), s = Mathf.Max(0, j - 1), t = Mathf.Min(m - 1, j + 1);
                    var dx = (samples[j * n + e].H - samples[j * n + w].H) / (us[e] - us[w]);
                    var dz = (samples[t * n + i].H - samples[s * n + i].H) / (vs[t] - vs[s]);
                    var normal = new Vector3(-dx, 1f, -dz).normalized;
                    var hash = Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f) % 1f;
                    normals.Add(normal);
                    colors.Add(NaturePalette.Ground(samples[j * n + i], p.y, normal.y, hash));
                }

                for (var j = 0; j < m - 1; j++)
                for (var i = 0; i < n - 1; i++)
                {
                    int a = j * n + i, b = a + n, c = b + 1, d = a + 1;
                    if (Mathf.Abs(vertices[a].y - vertices[c].y) <= Mathf.Abs(vertices[b].y - vertices[d].y))
                    {
                        RegionTerrainBuilder.Triangle(vertices, normals, colors, triangles, a, b, c);
                        RegionTerrainBuilder.Triangle(vertices, normals, colors, triangles, a, c, d);
                    }
                    else
                    {
                        RegionTerrainBuilder.Triangle(vertices, normals, colors, triangles, a, b, d);
                        RegionTerrainBuilder.Triangle(vertices, normals, colors, triangles, b, c, d);
                    }
                }

                Show(root, name, vertices, triangles, ground, normals, colors);
            }
        }

        private static GameObject Show(GameObject root, string name, List<Vector3> vertices, List<int> triangles, Material material, List<Vector3> normals = null, List<Color> colors = null, List<Vector3> beds = null)
        {
            var mesh = RegionAssets.Own(root, new Mesh { name = name });
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            if (normals != null) mesh.SetNormals(normals);
            if (colors != null) mesh.SetColors(colors);
            if (beds != null)
            {
                mesh.SetUVs(0, beds);
                // Said in full: a channel left out does not read as zero, and the water would think it covers seagrass.
                mesh.SetUVs(1, new List<Vector4>(new Vector4[beds.Count]));
                mesh.SetUVs(2, new List<Vector2>(new Vector2[beds.Count]));
            }
            mesh.SetTriangles(triangles, 0);
            if (normals == null) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>The woods go on over the foot of the range, so that nobody sees where the region ends.</summary>
        private static void Plant(RegionWorld guest, Outskirts land)
        {
            var data = guest.Data;
            var trees = new[] { "arvore_copa_0", "arvore_copa_1", "arvore_copa_2", "embauba_0", "jucara_0", "araucaria_0" };
            for (var k = 0; k < 620; k++)
            {
                var aside = 3f + 285f * RegionMath.Hash01(data.seed, 6101, k, 1);
                var u = k % 2 == 0 ? -aside : data.sizeU + aside;
                var v = data.sizeV - ShoulderDepth * RegionMath.Hash01(data.seed, 6101, k, 2);
                var s = land.At(u, v);
                if (s.H < 5f || RegionMath.Fbm(u / 42f, v / 42f, data.seed + 6103, 2) < -0.12f) continue;
                float dx = (land.At(u + 3f, v).H - land.At(u - 3f, v).H) / 6f, dz = (land.At(u, v + 3f).H - land.At(u, v - 3f).H) / 6f;
                var slope = Mathf.Sqrt(dx * dx + dz * dz);
                if (slope > 0.62f) continue;
                var pick = RegionMath.Hash01(data.seed, 6101, k, 3);
                var name = s.H > 62f && pick < 0.7f ? trees[5] : trees[Mathf.FloorToInt(pick * 4.99f)];
                var size = 0.85f + 0.4f * RegionMath.Hash01(data.seed, 6101, k, 4);
                guest.Nature.Add(guest.Kind(name), Matrix4x4.TRS(guest.Origin + new Vector3(u, s.H - 0.25f - 0.6f * slope, v),
                    Quaternion.Euler(0f, 360f * RegionMath.Hash01(data.seed, 6101, k, 5), 0f), Vector3.one * size), 9f * size);
            }
        }

        /// <summary>Lines of the open sea: close together by the region, wider and wider away from it.</summary>
        private static List<float> Grading(float low, float high, float reachLow, float reachHigh)
        {
            var lines = new List<float>();
            void Out(float from, float reach, int way)
            {
                for (var at = 0f; at < reach;)
                {
                    at += at < 12f ? 3f : at < 36f ? 6f : at < 90f ? 12f : at < 400f ? 25f : at < 1000f ? 60f : at < 2000f ? 150f : 400f;
                    lines.Add(from + way * at);
                }
            }

            Out(low, reachLow, -1);
            for (var at = low; at <= high + 0.1f; at += 25f) lines.Add(at);
            Out(high, reachHigh, 1);
            lines.Sort();
            return lines;
        }

        private static void BuildSea(GameObject root, Outskirts land)
        {
            var data = land.Data;
            var us = Grading(0f, data.sizeU, SeaReach, SeaReach);
            // The bays go up to about 160 m from the border; behind the last peaks the sea goes on to the north.
            var vs = Grading(0f, data.sizeV, SeaReach, 900f);
            int n = us.Count, m = vs.Count;
            var beds = new Vector3[n * m];
            Parallel.For(0, m, j =>
            {
                for (var i = 0; i < n; i++)
                {
                    float u = us[i], v = vs[j];
                    var aside = Mathf.Max(-u, u - data.sizeU);
                    var h = -24f;
                    if (aside < 230f && v > -200f && v < data.sizeV)
                    {
                        var own = land.At(u, v).H;
                        // The outline of the sea closes further out, and the bed would rise to it: a pale stripe along the horizon.
                        if (v < 1200f) own = Mathf.Lerp(own, Mathf.Min(own, land.At(Mathf.Clamp(u, -BedReach, data.sizeU + BedReach), Mathf.Max(v, -BedReach)).H), RegionMath.SmoothStep(0f, BedReach, Mathf.Max(aside, -v)));
                        h = Mathf.Lerp(own, h, RegionMath.SmoothStep(110f, 230f, Mathf.Max(aside, -v)));
                    }
                    // Paler over the shallows of the capes.
                    if (aside > 0f && aside < FarScenery.Reach - 50f && v > data.sizeV - 560f) h = Mathf.Max(h, land.Ring(u, v) * 1.6f);
                    beds[j * n + i] = new Vector3(-h, 0.2f, 1f);
                }
            });

            var vertices = new List<Vector3>(n * m);
            var floor = new List<Vector3>(n * m);
            for (var j = 0; j < m; j++)
            for (var i = 0; i < n; i++)
            {
                vertices.Add(new Vector3(us[i], 0f, vs[j]));
                // By the region the floor goes down under the bed drawn there.
                var outside = Mathf.Max(Mathf.Max(-us[i], us[i] - data.sizeU), Mathf.Max(-vs[j], 0f));
                floor.Add(new Vector3(us[i], -Mathf.Lerp(Mathf.Max(Floor, beds[j * n + i].x + 1.5f), Floor, RegionMath.SmoothStep(150f, 480f, outside)), vs[j]));
            }

            var water = new List<int>();
            var under = new List<int>();
            var veil = new List<int>();
            for (var j = 0; j < m - 1; j++)
            for (var i = 0; i < n - 1; i++)
            {
                float u = 0.5f * (us[i] + us[i + 1]), v = 0.5f * (vs[j] + vs[j + 1]);
                var aside = Mathf.Max(-u, u - data.sizeU);
                // Beside the host there is land: the sea only comes up again behind its last peaks.
                if (v > data.sizeV - 160f && aside < 1150f) continue;
                int a = j * n + i, b = a + n, c = b + 1, d = a + 1;
                veil.AddRange(new[] { a, b, c, a, c, d });
                if (v > 0f && aside < -1f) continue;
                water.AddRange(new[] { a, b, c, a, c, d });
                if (Mathf.Max(aside, -v) < BedReach - 10f && v < data.sizeV - ShoulderDepth || aside > 0f && aside < ShoulderReach - 20f && v > data.sizeV - ShoulderDepth) continue;
                under.AddRange(new[] { a, b, c, a, c, d });
            }

            var sea = RegionWaterBuilder.SeaMaterial();
            var open = Show(root, "Mar aberto", vertices, water, sea, beds: new List<Vector3>(beds));
            // The swell moves it in the shader.
            var filter = open.GetComponent<MeshFilter>().sharedMesh;
            filter.bounds = new Bounds(filter.bounds.center, filter.bounds.size + Vector3.up * 3f);

            var bed = RegionAssets.Own(root, new Material(Shader.Find("Zeldexile/Toon")) { name = "Fundo do mar aberto", color = new Color(0.10f, 0.24f, 0.33f) });
            Show(root, "Fundo do mar aberto", floor, under, bed);

            var haze = RegionAssets.Own(root, new Material(Shader.Find("Zeldexile/SeaHaze")) { name = "Bruma do mar" });
            // Right after the water, before anything that floats in the air.
            haze.renderQueue = sea.renderQueue + 1;
            Show(root, "Bruma do mar", vertices, veil, haze);
        }

        /// <summary>A hump of rock and sand with a few palms: nobody gets there.</summary>
        private static void BuildIslet(GameObject root, RegionWorld guest, (float x, float z, float radius, float height, int seed) at, Material ground)
        {
            const int half = 15;
            var seed = guest.Data.seed + at.seed * 131;
            var step = at.radius * 1.9f / half;
            float Height(float x, float z)
            {
                var r = Mathf.Sqrt(x * x + z * z) / at.radius;
                r += 0.34f * RegionMath.Fbm(x / at.radius * 1.3f, z / at.radius * 1.3f, seed, 3);
                var hump = at.height * (0.75f + 0.45f * RegionMath.Noise(x / 9f, z / 9f, seed + 3));
                return r < 1f ? 0.25f + hump * RegionMath.SmoothStep(1f, 0.25f, r) : 0.25f - 9.5f * RegionMath.SmoothStep(0.96f, 1.75f, r);
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var middle = new Vector3(at.x - guest.Origin.x, 0f, at.z - guest.Origin.z);
            const int row = 2 * half + 1;
            for (var j = -half; j <= half; j++)
            for (var i = -half; i <= half; i++)
            {
                float x = i * step, z = j * step, h = Height(x, z);
                var normal = new Vector3((Height(x - 1f, z) - Height(x + 1f, z)) * 0.5f, 1f, (Height(x, z - 1f) - Height(x, z + 1f)) * 0.5f).normalized;
                var hash = RegionMath.Hash01(seed, i, j, 5);
                var sandy = 1f - RegionMath.SmoothStep(1.2f, 2.4f, h + 0.7f * RegionMath.Noise(x / 4f, z / 4f, seed + 9));
                var s = new TerrainSample
                {
                    H = h, LakeDistance = h * 5f, StreamDistance = 999f, PathDistance = 999f, Variation = hash, Moisture = 0.7f, Beach = 1f, Sand = sandy, Restinga = 1f - sandy,
                    Water = h < 0f ? WaterKind.Lake : WaterKind.None
                };
                vertices.Add(middle + new Vector3(x, h, z));
                normals.Add(normal);
                colors.Add(NaturePalette.Ground(s, h, normal.y, hash));
            }

            for (var j = 0; j < row - 1; j++)
            for (var i = 0; i < row - 1; i++)
            {
                int a = j * row + i, b = a + row, c = b + 1, d = a + 1;
                RegionTerrainBuilder.Triangle(vertices, normals, colors, triangles, a, b, c);
                RegionTerrainBuilder.Triangle(vertices, normals, colors, triangles, a, c, d);
            }

            Show(root, "Ilhota", vertices, triangles, ground, normals, colors);

            var origin = new Vector3(at.x, guest.Origin.y, at.z);
            var palms = Mathf.RoundToInt(at.radius * 0.32f);
            for (var k = 0; k < palms; k++)
            {
                var angle = 2.4f * k + 6.28f * RegionMath.Hash01(seed, 1, k);
                var r = at.radius * (0.12f + 0.5f * RegionMath.Hash01(seed, 2, k));
                float x = r * Mathf.Cos(angle), z = r * Mathf.Sin(angle), h = Height(x, z);
                if (h < 1.2f) continue;
                var size = 0.8f + 0.45f * RegionMath.Hash01(seed, 3, k);
                guest.Nature.Add(guest.Kind("coqueiro_" + k % 3), Matrix4x4.TRS(origin + new Vector3(x, h - 0.2f, z), Quaternion.Euler(0f, 360f * RegionMath.Hash01(seed, 4, k), 0f), Vector3.one * size), 7f * size);
            }

            // Boulders around the foot, where the waves break, and one on the back.
            var stones = new[] { 2, 0, 5, 3, 10, 6, 11, 1 };
            var count = Mathf.RoundToInt(at.radius * 0.6f);
            for (var k = 0; k < count; k++)
            {
                var angle = 6.283f * (k + 0.8f * RegionMath.Hash01(seed, 5, k)) / count;
                var r = at.radius * (k == 0 ? 0.2f : 0.72f + 0.42f * RegionMath.Hash01(seed, 6, k));
                float x = r * Mathf.Cos(angle), z = r * Mathf.Sin(angle);
                var size = (k == 0 ? 1.5f : 0.7f + 0.8f * RegionMath.Hash01(seed, 7, k)) * Mathf.Lerp(0.8f, 1.15f, at.radius / 27f);
                var name = "pedra_" + stones[(k * 3 + at.seed) % stones.Length];
                guest.Nature.Add(guest.Kind(name), Matrix4x4.TRS(origin + new Vector3(x, Mathf.Max(-1.4f, Height(x, z) - 0.6f), z),
                    Quaternion.Euler(8f * RegionMath.Hash01(seed, 8, k), 360f * RegionMath.Hash01(seed, 9, k), 0f), Vector3.one * size), 7f * size);
            }
        }

        /// <summary>
        /// Where the hero came from (Lore: a rock with a lighthouse, beyond the sea of the same name). The lamp is out: the
        /// keeper is dead. Two flat outlines two kilometres away, seen only in fair weather and from the south.
        /// </summary>
        private static void BuildIsland(GameObject root, RegionWorld guest)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var seed = guest.Data.seed + 7919;

            float Outline(float x, float half, float top, int salt)
            {
                var t = Mathf.Abs(x) / half;
                var body = Mathf.Pow(Mathf.Max(0f, 1f - t * t), 0.55f) * (0.62f + 0.38f * RegionMath.SmoothStep(-0.5f, 0.45f, x / half));
                return top * body * (0.9f + 0.26f * RegionMath.Noise(x / 47f, 0.5f, seed + salt) + 0.10f * RegionMath.Noise(x / 13f, 0.5f, seed + salt + 1));
            }

            void Card(float z, float at, float half, float top, float pale, float alpha, int salt)
            {
                const int steps = 60;
                for (var k = 0; k <= steps; k++)
                {
                    var x = Mathf.Lerp(-half, half, k / (float)steps);
                    var first = vertices.Count;
                    var y = Outline(x, half, top, salt);
                    // The foot is lost in the haze over the water.
                    vertices.Add(new Vector3(at + x, 0f, z));
                    vertices.Add(new Vector3(at + x, Mathf.Min(y, 14f), z));
                    vertices.Add(new Vector3(at + x, y, z));
                    colors.Add(new Color(pale, 0f, 0f, 0.12f * alpha));
                    colors.Add(new Color(pale, 0f, 0f, 0.7f * alpha));
                    colors.Add(new Color(pale, 0f, 0f, alpha));
                    if (k == 0) continue;
                    for (var r = 0; r < 2; r++)
                        triangles.AddRange(new[] { first - 3 + r, first - 2 + r, first + 1 + r, first - 3 + r, first + 1 + r, first + r });
                }
            }

            void Block(float z, float x, float low, float high, float wideLow, float wideHigh, float alpha)
            {
                var first = vertices.Count;
                vertices.Add(new Vector3(x - wideLow, low, z));
                vertices.Add(new Vector3(x - wideHigh, high, z));
                vertices.Add(new Vector3(x + wideHigh, high, z));
                vertices.Add(new Vector3(x + wideLow, low, z));
                for (var k = 0; k < 4; k++) colors.Add(new Color(0f, 0f, 0f, alpha));
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            Card(-40f, -70f, 210f, 74f, 0.75f, 0.5f, 5);
            Card(0f, 0f, 260f, 58f, 0.2f, 0.62f, 9);
            var foot = Outline(120f, 260f, 58f, 9) - 2f;
            Block(1f, 120f, foot, foot + 50f, 6.5f, 4.6f, 0.66f);
            Block(1f, 120f, foot + 50f, foot + 53f, 7.6f, 7.6f, 0.66f);
            Block(1f, 120f, foot + 53f, foot + 61f, 4.2f, 4.2f, 0.5f);
            Block(1f, 120f, foot + 61f, foot + 68f, 5.6f, 0.4f, 0.66f);

            // Seen from the north.
            triangles.Reverse();
            var material = RegionAssets.Own(root, new Material(Shader.Find("Zeldexile/SeaHaze")) { name = "Ilha da Aurora ao longe" });
            material.SetFloat("_Silhouette", 1f);
            material.renderQueue = RegionWaterBuilder.SeaMaterial().renderQueue + 2;
            var go = Show(root, "Ilha da Aurora ao longe", vertices, triangles, material, colors: colors);
            go.transform.position = new Vector3(730f, guest.Origin.y, -3300f);
        }
    }
}
