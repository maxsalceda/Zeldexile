using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Visible and gameplay water of a region: the lake surface (only over the basin, so it never shows through
    /// the ground) with a swimmable volume, and a flowing ribbon for every stream, steep where the bed falls.
    /// </summary>
    public static class RegionWaterBuilder
    {
        public sealed class Result
        {
            public GameObject LakeSurface;
            public WaterVolume LakeVolume;
            public readonly List<GameObject> Streams = new List<GameObject>();
        }

        public static Result Build(Transform parent, RegionTerrain terrain, HeightField field)
        {
            var result = new Result();
            var data = terrain.Data;
            var origin = new Vector3(data.originX, data.lakeLevel, data.originZ);
            var root = new GameObject("Água").transform;
            root.SetParent(parent, false);

            if (data.lake != null && data.lake.shore.Length >= 3)
            {
                if (data.lake.sea) BuildSea(root, data, field, origin, result);
                else BuildLake(root, data, field, origin, result);
            }

            for (var i = 0; i < terrain.StreamCount; i++) BuildStream(root, terrain, field, i, origin, result);
            return result;
        }

        /// <summary>The sea: tiles of <see cref="SeaSurface"/> under one object, and a volume that knows where there is really sea.</summary>
        private static void BuildSea(Transform root, RegionData data, HeightField field, Vector3 origin, Result result)
        {
            var sea = new SeaSurface(field, origin);
            result.LakeSurface = sea.Build(root, data.lake.name, SeaMaterial());
            // The box runs a little past the borders, for a lens that floats there, but never inland of the last shore to the north.
            const float beyond = 60f;
            var top = 0f;
            foreach (var p in data.lake.shore) top = Mathf.Max(top, p.v);
            top = Mathf.Min(top + 8f, data.sizeV - 4f);
            var bottom = -data.lake.maxDepth - 2f;
            var volume = new GameObject("Volume do mar");
            volume.transform.SetParent(root, false);
            volume.transform.position = origin + new Vector3(data.sizeU / 2f, bottom / 2f, (top - beyond) / 2f);
            volume.AddComponent<BoxCollider>().size = new Vector3(data.sizeU + 2f * beyond, -bottom, top + beyond);
            result.LakeVolume = volume.AddComponent<WaterVolume>();
            result.LakeVolume.Sea = sea;
            volume.AddComponent<ElementalSurface>().Kind = SurfaceKind.Water;
        }

        private static void BuildLake(Transform root, RegionData data, HeightField field, Vector3 origin, Result result)
        {
            float minU = float.MaxValue, minV = float.MaxValue, maxU = float.MinValue, maxV = float.MinValue;
            foreach (var p in data.lake.shore)
            {
                minU = Mathf.Min(minU, p.u);
                minV = Mathf.Min(minV, p.v);
                maxU = Mathf.Max(maxU, p.u);
                maxV = Mathf.Max(maxV, p.v);
            }

            // Grid over the basin; a quad is kept only where the ground dips near or below the surface.
            const float cell = 3f;
            const float margin = 18f;
            var vertices = new List<Vector3>();
            // Water over the bed (m), steepness of the bed and how much of the lake is here (it fades out up the rivers).
            var beds = new List<Vector3>();
            var triangles = new List<int>();
            var index = new Dictionary<(int, int), int>();
            int Vertex(int x, int z, float u0, float v0)
            {
                if (index.TryGetValue((x, z), out var k)) return k;
                k = vertices.Count;
                float u = u0 + x * cell, v = v0 + z * cell;
                vertices.Add(new Vector3(u, 0f, v));
                var bedU = (field.Height(u + 1.5f, v) - field.Height(u - 1.5f, v)) / 3f;
                var bedV = (field.Height(u, v + 1.5f) - field.Height(u, v - 1.5f)) / 3f;
                Shores(field, u, v, out var lake, out var stream);
                var river = 1f - RegionMath.SmoothStep(4f, 7f, stream);
                beds.Add(new Vector3(-field.Height(u, v), Mathf.Sqrt(bedU * bedU + bedV * bedV), 1f - river * RegionMath.SmoothStep(-2f, 5f, lake)));
                index[(x, z)] = k;
                return k;
            }

            var startU = minU - margin;
            var startV = minV - margin;
            var nx = Mathf.CeilToInt((maxU - minU + 2 * margin) / cell);
            var nz = Mathf.CeilToInt((maxV - minV + 2 * margin) / cell);
            for (var z = 0; z < nz; z++)
            for (var x = 0; x < nx; x++)
            {
                var u = startU + (x + 0.5f) * cell;
                var v = startV + (z + 0.5f) * cell;
                if (!field.Contains(u, v)) continue;
                ref var s = ref field.Nearest(u, v);
                if (s.LakeDistance > 12f) continue;
                // Where a river leaves the lake its bed drops below the lake surface: that is river, not lake.
                if (s.LakeDistance > 8f && s.StreamDistance < 4f) continue;
                var low = Mathf.Min(Mathf.Min(field.Height(u - cell * 0.5f, v - cell * 0.5f), field.Height(u + cell * 0.5f, v - cell * 0.5f)),
                    Mathf.Min(field.Height(u - cell * 0.5f, v + cell * 0.5f), field.Height(u + cell * 0.5f, v + cell * 0.5f)));
                if (low > 0.25f) continue;
                var a = Vertex(x, z, startU, startV);
                var b = Vertex(x, z + 1, startU, startV);
                var c = Vertex(x + 1, z + 1, startU, startV);
                var d = Vertex(x + 1, z, startU, startV);
                triangles.AddRange(new[] { a, b, c, a, c, d });
            }

            var mesh = new Mesh { name = "Lago" };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, beds);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.up * 2f);
            var go = new GameObject(data.lake.name);
            go.transform.SetParent(root, false);
            go.transform.position = origin;
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(root.gameObject, mesh);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = LakeMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            result.LakeSurface = go;

            // Swimmable volume: the top of the box is the surface. Shallow shores stay walkable (the motor only
            // swims where the water is deeper than the player's chest).
            var volume = new GameObject("Volume do lago");
            volume.transform.SetParent(root, false);
            var bottom = -data.lake.maxDepth - 2f;
            volume.transform.position = origin + new Vector3((minU + maxU) / 2f, bottom / 2f, (minV + maxV) / 2f);
            volume.AddComponent<BoxCollider>().size = new Vector3(maxU - minU + 8f, -bottom, maxV - minV + 8f);
            result.LakeVolume = volume.AddComponent<WaterVolume>();
            volume.AddComponent<ElementalSurface>().Kind = SurfaceKind.Water;
        }

        /// <summary>Distances to the shore of the lake and to the nearest channel, smooth between the grid corners.</summary>
        private static void Shores(HeightField field, float u, float v, out float lake, out float stream)
        {
            var gu = u / field.Cell;
            var gv = v / field.Cell;
            var i = Mathf.FloorToInt(gu);
            var j = Mathf.FloorToInt(gv);
            var fu = Mathf.Clamp01(gu - i);
            var fv = Mathf.Clamp01(gv - j);
            float Lake(int x, int y) => Mathf.Clamp(field.At(x, y).LakeDistance, -30f, 30f);
            float Stream(int x, int y) => Mathf.Clamp(field.At(x, y).StreamDistance, -10f, 10f);
            lake = Mathf.Lerp(Mathf.Lerp(Lake(i, j), Lake(i + 1, j), fu), Mathf.Lerp(Lake(i, j + 1), Lake(i + 1, j + 1), fu), fv);
            stream = Mathf.Lerp(Mathf.Lerp(Stream(i, j), Stream(i + 1, j), fu), Mathf.Lerp(Stream(i, j + 1), Stream(i + 1, j + 1), fu), fv);
        }

        /// <summary>Direction of a channel, smooth enough for the inside edge not to fold over at bends.</summary>
        private static P2 Heading(Polyline line, float s) => (line.At(s + 2.5f, out _) - line.At(s - 2.5f, out _)).Normalized;

        /// <summary>
        /// How far beyond its ribbon the water of a channel goes to touch the bank, for every step and side (0 left, 1 right).
        /// It opens and closes little by little, so that the outline has no corners.
        /// </summary>
        private static float[] Banks(RegionTerrain terrain, HeightField field, int index, float step)
        {
            var line = terrain.StreamLineOf(index);
            var count = Mathf.FloorToInt((line.Length + 0.01f) / step) + 2;
            var reach = new float[count * 2];
            for (var i = 0; i < count; i++)
            {
                var s = Mathf.Min(i * step, line.Length);
                var p = line.At(s, out _);
                var y = terrain.StreamSurface(index, s, out var width, out _);
                for (var side = 0; side < 2; side++)
                {
                    var outward = Heading(line, s).Left * (side == 0 ? 1f : -1f);
                    var found = 0.45f;
                    for (var r = 0f; r <= 1.6f; r += 0.1f)
                    {
                        var q = p + outward * (width * 0.485f + r);
                        if (!field.Contains(q.u, q.v) || field.Height(q.u, q.v) < y + 0.04f) continue;
                        found = r;
                        break;
                    }

                    reach[i * 2 + side] = found;
                }
            }

            const float open = 0.12f;
            for (var k = 2; k < reach.Length; k++) reach[k] = Mathf.Min(reach[k], reach[k - 2] + open);
            for (var k = reach.Length - 3; k >= 0; k--) reach[k] = Mathf.Min(reach[k], reach[k + 2] + open);
            return reach;
        }

        /// <summary>Where two channels meet, each fades out over the other instead of ending in a straight cut.</summary>
        private static float Yielded(RegionTerrain terrain, int index, P2 q, float radial)
        {
            var lost = 0f;
            var data = terrain.StreamDataOf(index);
            for (var k = 0; k < terrain.StreamCount; k++)
            {
                if (k == index) continue;
                var other = terrain.StreamDataOf(k);
                var flowsInto = other.id == data.mouth;
                if (!flowsInto && other.mouth != data.id) continue;
                var d = terrain.StreamLineOf(k).Nearest(q, out var at);
                if (d > 14f) continue;
                terrain.StreamSurface(k, at, out var width, out _);
                var half = width * 0.5f;
                lost = Mathf.Max(lost, flowsInto
                    ? 1f - RegionMath.SmoothStep(half * 0.3f, half * 0.95f, d)
                    : RegionMath.SmoothStep(0.5f, 1f, Mathf.Abs(radial)) * (1f - RegionMath.SmoothStep(half * 0.8f, half + 1.2f, d)));
            }
            return lost;
        }

        private static void BuildStream(Transform root, RegionTerrain terrain, HeightField field, int index, Vector3 origin, Result result)
        {
            var line = terrain.StreamLineOf(index);
            var data = terrain.StreamDataOf(index);
            var vertices = new List<Vector3>();
            // Across, metres downstream, and how much this ribbon has given way to other water.
            var uvs = new List<Vector3>();
            var flow = new List<Vector4>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var falls = Waterfalls.Find(terrain, field, index);
            var piles = StreamDetails.Piles(terrain, field, data.id, origin);
            var travel = 0f;
            var previousY = 0f;
            var lastSpeed = 1f;
            const float step = 0.5f;
            const int lanes = 8;
            var started = false;
            var sea = terrain.Data.lake != null && terrain.Data.lake.sea;
            var banks = Banks(terrain, field, index, step);
            for (var s = 0f; s <= line.Length + 0.01f; s += step)
            {
                var p = line.At(s, out _);
                // Inside the lake the lake surface takes over, a few metres after it has begun.
                var given = 0f;
                if (field.Contains(p.u, p.v))
                {
                    Shores(field, p.u, p.v, out var lake, out _);
                    if (lake < -9f)
                    {
                        if (started) break;
                        continue;
                    }
                    given = 1f - RegionMath.SmoothStep(-8f, -1f, lake);
                }
                if (data.feedsLake) given = Mathf.Max(given, RegionMath.SmoothStep(line.Length - 4f, line.Length - 0.5f, s));
                if (data.leavesLake) given = Mathf.Max(given, 1f - RegionMath.SmoothStep(0.5f, 4f, s));

                var y = terrain.StreamSurface(index, s, out var width, out var slope);
                // A continuous tangent keeps the inside edge from folding over at bends.
                var dir = Heading(line, s);
                var side = dir.Left * (width * 0.485f);
                var steep = Mathf.InverseLerp(0.08f, 0.6f, slope);
                float Level(float d) => terrain.StreamSurface(index, s + d, out _, out _);
                var drop = Level(-0.5f) - Level(0.5f);
                var fall = Mathf.InverseLerp(0.22f, 1.1f, drop);
                var crest = Mathf.InverseLerp(0.4f, 2f, y - Level(1.5f)) * (1f - fall);
                var pool = Waterfalls.Churn(falls, s);
                // Integrate travel time down the actual slope. Scaling time by the
                // local speed in the shader would continuously stretch every streak.
                var speed = 1f + 1.2f * steep + 2.2f * fall;
                if (started)
                    travel += Mathf.Sqrt(step * step + (y - previousY) * (y - previousY)) * 2f / (lastSpeed + speed);
                previousY = y;
                lastSpeed = speed;
                var nearPile = 0f;
                foreach (var pile in piles)
                {
                    var dx = p.u + origin.x - pile.x;
                    var dz = p.v + origin.z - pile.y;
                    if (dx * dx + dz * dz < 49f) nearPile = 1f;
                }
                // Between a lip and its foot the curtain of Waterfalls replaces the ribbon.
                var open = Waterfalls.Falls(falls, s - step * 0.5f);
                // Across the ribbon, and one more strip on each side that reaches the bank, so that no edge hangs in the air.
                for (var j = 0; j <= lanes + 2; j++)
                {
                    var across = Mathf.Clamp01((j - 1f) / lanes);
                    var radial = 1f - 2f * across;
                    var q = p + side * radial;
                    var spill = 0f;
                    if (j == 0 || j == lanes + 2)
                    {
                        var reach = banks[Mathf.RoundToInt(s / step) * 2 + (j == 0 ? 0 : 1)];
                        q += dir.Left * (radial * reach);
                        across -= radial * reach / width;
                        // Next to a step the ground stays below: there the water spills over the side, down to it.
                        if (field.Contains(q.u, q.v)) spill = Mathf.Clamp(y + 0.06f - field.Height(q.u, q.v), 0f, 2.5f);
                        if (field.Contains(q.u, q.v) && field.Height(q.u, q.v) > y - 0.25f) spill = 0f;
                    }
                    // A rolling lip just above the steep bed keeps the sheet in
                    // front of the coarse terrain triangles without moving the bed.
                    var lift = (1f - radial * radial) * (0.105f * fall + 0.044f * crest);
                    var k = vertices.Count;
                    vertices.Add(new Vector3(q.u, y + lift - spill, q.v));
                    var yielded = Mathf.Max(given, Yielded(terrain, index, q, radial));
                    // On an open beach the channel has no banks for its edges to lean on: they dissolve in the wash of the sea.
                    if (sea && field.Contains(q.u, q.v))
                    {
                        Shores(field, q.u, q.v, out var inland, out _);
                        var edge = RegionMath.SmoothStep(0.30f, 0.95f, Mathf.Abs(radial)) * (1f - RegionMath.SmoothStep(4f, 14f, inland));
                        yielded = Mathf.Max(yielded, Mathf.Max(SeaSurface.GivenByRiver(-inland), edge));
                    }
                    uvs.Add(new Vector3(across, s, yielded));
                    flow.Add(new Vector4(travel, width, dir.u, dir.v));
                    colors.Add(new Color(fall, pool, crest, nearPile));
                    if (!started || j == 0 || open) continue;
                    var prev = k - lanes - 3;
                    triangles.Add(prev - 1); triangles.Add(k - 1); triangles.Add(prev);
                    triangles.Add(prev); triangles.Add(k - 1); triangles.Add(k);
                }
                started = true;
            }

            if (vertices.Count < 4) return;
            var mesh = new Mesh { name = data.name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, flow);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.up);
            var go = new GameObject(data.name);
            go.transform.SetParent(root, false);
            go.transform.position = origin;
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(root.gameObject, mesh);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = StreamMaterial();
            if (piles.Count > 0)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetFloat("_PierCount", piles.Count);
                properties.SetVectorArray("_Piers", piles);
                renderer.SetPropertyBlock(properties);
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            result.Streams.Add(go);
            StreamDetails.Dress(go.transform, terrain, field, index);
            Waterfalls.Build(go.transform, terrain, field, index, falls, root.gameObject);
        }

        private static Material _lake;
        private static Material _stream;

        public static Material LakeMaterial()
        {
            if (_lake != null) return _lake;
            _lake = new Material(Shader.Find("Zeldexile/Water"));
            _lake.SetColor("_Shallow", new Color(0.36f, 0.86f, 0.82f, 0.6f));
            _lake.SetColor("_Deep", new Color(0.11f, 0.45f, 0.72f, 0.9f));
            _lake.SetFloat("_DepthRange", 6.5f);
            _lake.SetColor("_Abyss", new Color(0.018f, 0.125f, 0.30f, 0.98f));
            _lake.SetFloat("_AbyssRange", 24f);
            _lake.SetFloat("_WaveHeight", 0.1f);
            _lake.SetFloat("_WaveScale", 0.22f);
            _lake.SetFloat("_WaveSpeed", 0.8f);
            return _lake;
        }

        private static Material _sea;

        /// <summary>
        /// Open sea (Sea.shader). One material for the coast and for the ring to the horizon. A mesh that wants only open
        /// water gives TEXCOORD0 = (depth, steepness, 1) and no other channel: then nothing moves it, and it meets the
        /// border of the region, where every wave has died and the sheet lies at the level of the sea.
        /// </summary>
        internal static Material SeaMaterial()
        {
            if (_sea != null) return _sea;
            return _sea = new Material(Shader.Find("Zeldexile/Sea")) { name = "Mar" };
        }

        public static Material StreamMaterial()
        {
            if (_stream != null) return _stream;
            var saved = Resources.Load<Material>("Materials/Riacho");
            _stream = saved != null ? new Material(saved) : new Material(Shader.Find("Zeldexile/Stream"));
            _stream.SetTexture("_WaterTex", Waterfalls.Texture);
            _stream.SetColor("_Shallow", new Color(0.33f, 0.79f, 0.73f, 0.59f));
            _stream.SetColor("_Deep", new Color(0.075f, 0.42f, 0.56f, 0.9f));
            _stream.SetFloat("_FoamWidth", 0.085f);
            _stream.SetFloat("_WaveHeight", 0.028f);
            return _stream;
        }
    }
}
