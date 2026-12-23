using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>Butterflies by day and a few gatherings of fireflies by night (<see cref="FireflyFoci"/>). The ground is
    /// split in squares; the ones around the hero keep one still mesh of each, and the shaders do all the flying. Rain
    /// sends both away.</summary>
    internal sealed class MeadowSwarms : MonoBehaviour
    {
        private const float Cell = 40f;
        private const int Reach = 3;

        private sealed class Square
        {
            internal int X, Z, Butterflies, Fireflies;
            internal MeshRenderer Day, Night;
        }

        private static readonly int Life = Shader.PropertyToID("_Life");
        private static readonly Color Morpho = new Color(0.10f, 0.42f, 0.95f, 1f);
        private static readonly Color[] Wings =
        {
            new Color(1f, 0.82f, 0.16f, 0.25f), new Color(1f, 0.97f, 0.88f, 0.35f), new Color(1f, 0.50f, 0.10f, 1f),
            new Color(0.97f, 0.91f, 0.45f, 0.2f), new Color(0.90f, 0.28f, 0.20f, 1f)
        };

        internal RegionWorld World;
        internal int Fireflies { get; private set; }
        internal List<FireflyFocus> Foci => _foci ??= FireflyFoci.Find(World.Field);
        private List<FireflyFocus> _foci;
        internal int Butterflies { get; private set; }
        private readonly Dictionary<(int, int), Square> _squares = new Dictionary<(int, int), Square>();
        private readonly List<(int, int)> _gone = new List<(int, int)>();
        private Material _wings, _sparks;
        private float _day, _night;
        private bool _settled;

        private void Start()
        {
            _wings = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Butterfly")) { name = "Borboletas" });
            _sparks = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Firefly")) { name = "Vaga-lumes" });
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null || World == null) return;
            var sky = AtmosphereController.Current;
            var sun = sky == null ? 0.5f : sky.SunHeight;
            var dry = sky == null ? 1f : Mathf.Clamp01(1f - sky.RainIntensity * 4f);
            var ease = _settled ? Time.deltaTime * 0.5f : 1f;
            _settled = true;
            _day = Mathf.MoveTowards(_day, Mathf.InverseLerp(0.04f, 0.22f, sun) * dry, ease);
            _night = Mathf.MoveTowards(_night, Mathf.InverseLerp(0.10f, -0.10f, sun) * dry, ease);
            _wings.SetFloat(Life, _day);
            _sparks.SetFloat(Life, _night);

            var eye = cam.transform.position - World.Origin;
            int cx = Mathf.FloorToInt(eye.x / Cell), cz = Mathf.FloorToInt(eye.z / Cell);
            _gone.Clear();
            foreach (var pair in _squares)
            {
                var square = pair.Value;
                if (Mathf.Abs(square.X - cx) > Reach + 1 || Mathf.Abs(square.Z - cz) > Reach + 1) _gone.Add(pair.Key);
                if (square.Day != null) square.Day.enabled = _day > 0.01f;
                if (square.Night != null) square.Night.enabled = _night > 0.01f;
            }
            foreach (var key in _gone)
            {
                var square = _squares[key];
                if (square.Day != null) Destroy(square.Day.gameObject);
                if (square.Night != null) Destroy(square.Night.gameObject);
                Butterflies -= square.Butterflies;
                Fireflies -= square.Fireflies;
                _squares.Remove(key);
            }

            // One new square per frame, the nearest first.
            for (var ring = 0; ring <= Reach; ring++)
            for (var dz = -ring; dz <= ring; dz++)
            for (var dx = -ring; dx <= ring; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring || _squares.ContainsKey((cx + dx, cz + dz))) continue;
                _squares[(cx + dx, cz + dz)] = Populate(cx + dx, cz + dz);
                return;
            }
        }

        private Square Populate(int x, int z)
        {
            var square = new Square { X = x, Z = z };
            var seed = World.Data.seed;
            List<Vector3> at = new List<Vector3>(), nightAt = new List<Vector3>();
            List<Vector4> seeds = new List<Vector4>(), nightSeeds = new List<Vector4>();
            var colours = new List<Color>();
            for (var i = 0; i < 170; i++)
            {
                float R(int salt) => RegionMath.Hash01(seed, 7000 + salt, x * 131 + i, z * 137 - i);
                float u = (x + R(1)) * Cell, v = (z + R(2)) * Cell;
                if (u < 2f || v < 2f || u > World.Data.sizeU - 2f || v > World.Data.sizeV - 2f) continue;
                ref var s = ref World.Field.Nearest(u, v);
                if (s.Water != WaterKind.None && s.LakeDistance < -5f) continue;
                var wood = Mathf.Max(s.Forest, s.SparseForest * 0.7f);
                var orchard = Mathf.Max(s.OrangeOrchard, s.PearOrchard);
                var bare = Mathf.Max(s.Rock, s.Cliff);
                var ground = World.Field.Height(u, v);
                var spot = new Vector3(u, Mathf.Max(0f, ground), v);

                if (s.Water != WaterKind.None) continue;
                var bloom = Mathf.Max(Mathf.Max(s.Flowers * 0.60f, orchard * 0.22f), wood * 0.16f);
                if (R(9) >= Mathf.Max(bloom, 0.07f) * (1f - bare) || Roofed(u, v)) continue;
                var blue = wood > 0.4f && R(10) < 0.6f;
                at.Add(spot + Vector3.up * Mathf.Lerp(0.75f, blue ? 2.6f : 1.5f, R(11)));
                seeds.Add(new Vector4(R(12), Mathf.Lerp(0.85f, 1.2f, R(13)), blue ? 0.17f : Mathf.Lerp(0.085f, 0.13f, R(14)), Mathf.Lerp(0.8f, 2.2f, R(15))));
                colours.Add(blue ? Morpho : Wings[Mathf.Min(Wings.Length - 1, (int)(R(16) * Wings.Length))]);
            }

            foreach (var focus in Foci)
            {
                if (Mathf.FloorToInt(focus.U / Cell) != x || Mathf.FloorToInt(focus.V / Cell) != z) continue;
                for (var i = 0; i < focus.Count; i++)
                {
                    float R(int salt) => RegionMath.Hash01(seed, 7200 + salt, x * 131 + i, z * 137 - i);
                    float angle = R(1) * Mathf.PI * 2f, reach = focus.Radius * Mathf.Sqrt(R(2));
                    float u = focus.U + Mathf.Cos(angle) * reach, v = focus.V + Mathf.Sin(angle) * reach;
                    nightAt.Add(new Vector3(u, Mathf.Max(0f, World.Field.Height(u, v)) + Mathf.Lerp(0.55f, 2.3f, R(4) * R(4)), v));
                    nightSeeds.Add(new Vector4(R(5) * 37f, Mathf.Lerp(0.7f, 1.3f, R(6)), Mathf.Lerp(0.5f, 1.3f, R(7)), R(8) < 0.2f ? 1f : R(8) * 0.3f));
                }
            }

            Butterflies += square.Butterflies = at.Count;
            Fireflies += square.Fireflies = nightAt.Count;
            square.Day = Raise("Borboletas", at, seeds, colours, _wings);
            square.Night = Raise("Vaga-lumes", nightAt, nightSeeds, null, _sparks);
            return square;
        }

        /// <summary>Inside a house, or close enough to flutter through its walls.</summary>
        private bool Roofed(float u, float v)
        {
            foreach (var house in BuildingSites.Of(World.Data.id))
            {
                house.Local(u, v, out var x, out var z);
                if (Mathf.Abs(x) < house.Width * 0.5f + 2.4f && Mathf.Abs(z) < house.Depth * 0.5f + 2.4f) return true;
            }
            return false;
        }

        private MeshRenderer Raise(string name, List<Vector3> at, List<Vector4> seeds, List<Color> colours, Material material)
        {
            if (at.Count == 0) return null;
            // A firefly is one quad; a butterfly is two, hinged at the body.
            var wings = colours != null;
            var quads = wings ? 2 : 1;
            int count = at.Count * quads * 4;
            var vertices = new Vector3[count];
            var uv = new Vector2[count];
            var marks = new Vector4[count];
            var tints = wings ? new Color[count] : null;
            var triangles = new int[at.Count * quads * 6];
            for (int i = 0, k = 0, t = 0; i < at.Count; i++)
            for (var q = 0; q < quads; q++, k += 4)
            {
                for (var c = 0; c < 4; c++)
                {
                    float across = c == 0 || c == 3 ? 0f : 1f, along = c < 2 ? -1f : 1f;
                    vertices[k + c] = at[i];
                    marks[k + c] = seeds[i];
                    // The sign of a tiny number still says which wing the hinge belongs to.
                    uv[k + c] = wings ? new Vector2((q == 0 ? 1f : -1f) * Mathf.Max(0.001f, across * 1.05f), along) : new Vector2(across * 2f - 1f, along);
                    if (wings) tints[k + c] = colours[i];
                }
                foreach (var corner in new[] { 0, 1, 2, 0, 2, 3 }) triangles[t++] = k + corner;
            }

            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = World.Origin;
            var mesh = RegionAssets.Own(go, new Mesh { name = name });
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.SetUVs(1, marks);
            if (wings) mesh.colors = tints;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(5f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }
    }
}
