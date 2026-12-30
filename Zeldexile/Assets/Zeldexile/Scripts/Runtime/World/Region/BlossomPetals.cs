using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The petals the trees in flower let go, and the odd leaf of the others (<see cref="TreeSpecies.Petals"/>). As with the butterflies, the ground is
    /// split in squares and the ones around the camera keep one still mesh each: the shader does the falling
    /// (Zeldexile/Petal). The way of every petal is found once, when its square is made: a straight line from a point
    /// of the crown, leaning with the wind that prevails in the valley, down to whatever it meets first (ground, roof,
    /// rock, water).
    /// </summary>
    internal sealed class BlossomPetals : MonoBehaviour
    {
        private const float Cell = 48f;
        // The shader shows nothing past 39 m, less than one square.
        private const int Reach = 1;
        private const float Longest = 26f;
        /// <summary>Share of the leafy trees that lose a leaf now and then: a wood where every crown rains leaves is an autumn.</summary>
        private const float Losing = 0.65f;
        /// <summary>Where the wind of the valley comes back to (AtmosphereController veers around it).</summary>
        private const float Prevailing = 0.6435f;
        // A leaf of two halves that meet at the midrib; the shader cuts the outline of the petal out of it.
        private static readonly Vector2[] Corners =
        {
            new Vector2(-1f, -1f), new Vector2(0f, -1f), new Vector2(1f, -1f),
            new Vector2(-1f, 1f), new Vector2(0f, 1f), new Vector2(1f, 1f)
        };
        private static readonly int[] Faces = { 0, 1, 4, 0, 4, 3, 1, 2, 5, 1, 5, 4 };

        /// <summary>The crown of one model at scale 1: where petals let go from, and the egg that holds it, for its shade.</summary>
        private sealed class Crown
        {
            internal Vector3[] Spots;
            internal Vector3 Middle;
            internal float Wide, Tall;
        }

        private struct Tree
        {
            internal Vector3 Foot;
            internal Quaternion Turn;
            internal float Scale;
            internal Crown Crown;
            internal TreeSpecies Species;
            internal int A, B;
        }

        private sealed class Square
        {
            internal MeshRenderer Shown;
            internal int Petals;
        }

        /// <summary>A square being made: a few trees a frame, so that a grove in flower costs no stumble.</summary>
        private sealed class Work
        {
            internal (int, int) Key;
            internal List<Tree> Trees;
            internal int Next;
            internal readonly List<Vector3> At = new List<Vector3>();
            internal readonly List<Vector2> Corner = new List<Vector2>();
            internal readonly List<Vector4> Seeds = new List<Vector4>(), Falls = new List<Vector4>(), Crowns = new List<Vector4>();
            internal readonly List<Color> Tints = new List<Color>();
            internal Bounds Box;
            internal int Petals;
        }

        internal RegionWorld World;
        /// <summary>Trees in flower in the whole region.</summary>
        internal int Trees { get; private set; }
        /// <summary>Petals in the squares standing now.</summary>
        internal int Petals { get; private set; }
        /// <summary>Squares standing now, the empty ones included.</summary>
        internal int Squares => _squares.Count;
        /// <summary>Milliseconds spent finding ways since the region was made.</summary>
        internal double Spent { get; private set; }
        /// <summary>Set by a test: every way found from then on is kept here, from the crown to the landing, in world space.</summary>
        internal List<(Vector3 From, Vector3 To)> Ways;

        private readonly Dictionary<(int, int), List<Tree>> _trees = new Dictionary<(int, int), List<Tree>>();
        private readonly Dictionary<(int, int), Square> _squares = new Dictionary<(int, int), Square>();
        private readonly Dictionary<string, Crown> _crowns = new Dictionary<string, Crown>();
        private readonly List<(int, int)> _gone = new List<(int, int)>();
        private readonly List<Vector3> _measured = new List<Vector3>();
        private readonly RaycastHit[] _hits = new RaycastHit[12];
        private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
        private Material _material;
        private Work _work;

        internal static BlossomPetals Create(RegionWorld world, Transform root)
        {
            var petals = new GameObject("Pétalas").AddComponent<BlossomPetals>();
            petals.transform.SetParent(root, false);
            petals.World = world;
            return petals;
        }

        /// <summary>One more tree in flower, told as the scatter is planted.</summary>
        internal void Plant(InstancedNature.Kind kind, Vector3 foot, Quaternion turn, float scale, TreeSpecies species, int a, int b)
        {
            if (species.DryLeaf && RegionMath.Hash01(World.Data.seed, 8090, a, b) > Losing) return;
            var crown = CrownOf(kind);
            if (crown.Spots.Length == 0) return;
            var local = foot - World.Origin;
            var key = (Mathf.FloorToInt(local.x / Cell), Mathf.FloorToInt(local.z / Cell));
            if (!_trees.TryGetValue(key, out var list)) _trees[key] = list = new List<Tree>();
            list.Add(new Tree { Foot = foot, Turn = turn, Scale = scale, Crown = crown, Species = species, A = a, B = b });
            if (!species.DryLeaf) Trees++;
        }

        /// <summary>The crown of a model, measured once from its mesh.</summary>
        private Crown CrownOf(InstancedNature.Kind kind)
        {
            if (_crowns.TryGetValue(kind.Name, out var crown)) return crown;
            var mesh = kind.Near != null ? kind.Near : kind.Close;
            var found = new List<Vector3>();
            if (mesh != null)
            {
                mesh.GetVertices(_measured);
                var top = mesh.bounds.max.y;
                foreach (var p in _measured)
                    if (p.y > top * 0.45f) found.Add(p);
                _measured.Clear();
            }
            crown = new Crown { Spots = new Vector3[0] };
            if (found.Count > 0)
            {
                var box = new Bounds(found[0], Vector3.zero);
                foreach (var p in found) box.Encapsulate(p);
                crown.Middle = box.center;
                // The corners of the box are air: the egg inside it is what gives shade.
                crown.Wide = (box.extents.x + box.extents.z) * 0.5f * 0.92f;
                crown.Tall = box.extents.y * 0.92f;
                // A hundred of them, evenly taken, say where the petals come from.
                var step = Mathf.Max(1, found.Count / 96);
                var kept = new List<Vector3>();
                for (var i = 0; i < found.Count; i += step) kept.Add(found[i]);
                crown.Spots = kept.ToArray();
            }
            return _crowns[kind.Name] = crown;
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam != null && World != null) Around(cam.transform.position);
        }

        /// <summary>Keeps the squares around a point of the world; true while one of them is still being made.</summary>
        internal bool Around(Vector3 point)
        {
            if (_material == null) _material = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Petal")) { name = "Pétalas" });

            var eye = point - World.Origin;
            int cx = Mathf.FloorToInt(eye.x / Cell), cz = Mathf.FloorToInt(eye.z / Cell);
            _gone.Clear();
            foreach (var pair in _squares)
                if (Mathf.Abs(pair.Key.Item1 - cx) > Reach + 1 || Mathf.Abs(pair.Key.Item2 - cz) > Reach + 1) _gone.Add(pair.Key);
            foreach (var key in _gone)
            {
                var square = _squares[key];
                if (square.Shown != null) Destroy(square.Shown.gameObject);
                Petals -= square.Petals;
                _squares.Remove(key);
            }
            if (_work != null && (Mathf.Abs(_work.Key.Item1 - cx) > Reach + 1 || Mathf.Abs(_work.Key.Item2 - cz) > Reach + 1)) _work = null;

            if (_work == null)
            {
                // The nearest square with trees in flower comes first.
                var best = float.MaxValue;
                List<Tree> next = null;
                var at = (cx, cz);
                for (var dz = -Reach; dz <= Reach; dz++)
                for (var dx = -Reach; dx <= Reach; dx++)
                {
                    var key = (cx + dx, cz + dz);
                    if (_squares.ContainsKey(key)) continue;
                    if (!_trees.TryGetValue(key, out var trees))
                    {
                        _squares[key] = new Square();
                        continue;
                    }
                    var far = new Vector2((key.Item1 + 0.5f) * Cell - eye.x, (key.Item2 + 0.5f) * Cell - eye.z).sqrMagnitude;
                    if (far >= best) continue;
                    best = far;
                    next = trees;
                    at = key;
                }
                if (next != null) _work = new Work { Key = at, Trees = next };
            }
            if (_work == null) return false;

            // A millisecond and a half of it a frame; a capture, which waits for no one, gives it more.
            var spare = Time.captureFramerate > 0 ? 12.0 : 1.5;
            _clock.Restart();
            while (_work.Next < _work.Trees.Count && _clock.Elapsed.TotalMilliseconds < spare) Shed(_work, _work.Trees[_work.Next++]);
            Spent += _clock.Elapsed.TotalMilliseconds;
            if (_work.Next < _work.Trees.Count) return true;
            var made = new Square { Shown = Raise(_work), Petals = _work.Petals };
            _squares[_work.Key] = made;
            Petals += made.Petals;
            _work = null;
            return true;
        }

        /// <summary>Finds the way of each petal of one tree.</summary>
        private void Shed(Work work, Tree tree)
        {
            var species = tree.Species;
            var leaf = species.DryLeaf;
            var count = Mathf.Clamp(Mathf.RoundToInt(species.Petals * tree.Scale * tree.Scale), leaf ? 1 : 2, leaf ? 8 : 9);
            var origin = World.Origin;
            var spots = tree.Crown.Spots;
            var middle = tree.Foot + tree.Turn * (tree.Crown.Middle * tree.Scale) - origin;
            var egg = new Vector4(middle.x, middle.y, middle.z, tree.Crown.Wide * tree.Scale);
            // The alpha of the colour is free: it carries how tall the crown is for its width.
            var squat = Mathf.Clamp01(tree.Crown.Tall / Mathf.Max(0.01f, tree.Crown.Wide) * 0.5f);
            for (var i = 0; i < count; i++)
            {
                float R(int salt) => RegionMath.Hash01(World.Data.seed, 8100 + salt, tree.A * 131 + i, tree.B * 137 - i);
                var spot = spots[Mathf.Min(spots.Length - 1, (int)(R(1) * spots.Length))];
                var from = tree.Foot + tree.Turn * (spot * tree.Scale) + new Vector3(R(2) - 0.5f, R(3) - 0.5f, R(4) - 0.5f) * 0.5f;
                // Slowly down and with the wind: a petal weighs nothing.
                float down = Mathf.Lerp(0.75f, 1.25f, R(5)), drift = Mathf.Lerp(0.35f, 1.15f, R(6)), veer = Prevailing + (R(7) - 0.5f) * 0.7f;
                var speed = new Vector3(Mathf.Cos(veer) * drift, -down, Mathf.Sin(veer) * drift);
                var pace = speed.magnitude;
                var way = speed / pace;
                if (!Lands(from - origin, way, out var length)) continue;
                // Whatever stands in the way receives it: a roof, a rock, a wall.
                var hits = Physics.RaycastNonAlloc(from, way, _hits, length, ~0, QueryTriggerInteraction.Ignore);
                for (var h = 0; h < hits; h++)
                {
                    var solid = _hits[h].collider;
                    if (solid.attachedRigidbody != null || solid is CharacterController) continue;
                    length = Mathf.Min(length, _hits[h].distance);
                }
                if (length < 1.2f) continue;

                var seconds = length / pace;
                // Between one fall and the next it is away for half a minute or so: one lets go now and then, never a rain of them.
                // Few trees lose leaves, so each of theirs is seen more often.
                var air = leaf ? Mathf.Lerp(0.30f, 0.50f, R(8)) : Mathf.Lerp(0.12f, 0.26f, R(8));
                // Two more than the phase tells the shader that this one is a leaf.
                var seed = new Vector4(R(9) + (leaf ? 2f : 0f), air / seconds, leaf ? Mathf.Lerp(0.052f, 0.082f, R(10)) : Mathf.Lerp(0.060f, 0.095f, R(10)), R(11));
                var fall = new Vector4(way.x * length, way.y * length, way.z * length, air);
                var tint = Color.Lerp(species.PetalDeep, species.PetalLight, R(12));
                tint.a = squat;
                var local = from - origin;
                foreach (var corner in Corners)
                {
                    work.At.Add(local);
                    work.Corner.Add(corner);
                    work.Seeds.Add(seed);
                    work.Falls.Add(fall);
                    work.Crowns.Add(egg);
                    work.Tints.Add(tint);
                }
                var to = local + way * length;
                if (work.Petals == 0) work.Box = new Bounds(local, Vector3.zero);
                work.Box.Encapsulate(local);
                work.Box.Encapsulate(to);
                work.Petals++;
                Ways?.Add((from, from + way * length));
            }
        }

        /// <summary>How far along its way a petal meets the ground or the water. In the space of the region.</summary>
        private bool Lands(Vector3 from, Vector3 way, out float length)
        {
            var field = World.Field;
            length = 0f;
            float Over(float s)
            {
                var p = from + way * s;
                return p.y - Mathf.Max(0f, field.Height(p.x, p.z));
            }
            const float pace = 0.8f;
            for (var s = pace; s <= Longest; s += pace)
            {
                var p = from + way * s;
                if (!field.Contains(p.x, p.z)) return false;
                if (Over(s) > 0f) continue;
                float lo = s - pace, hi = s;
                for (var k = 0; k < 5; k++)
                {
                    var mid = (lo + hi) * 0.5f;
                    if (Over(mid) > 0f) lo = mid;
                    else hi = mid;
                }
                length = lo;
                return true;
            }
            return false;
        }

        private MeshRenderer Raise(Work work)
        {
            if (work.Petals == 0) return null;
            var triangles = new int[work.Petals * Faces.Length];
            for (int i = 0, t = 0; i < work.Petals; i++)
                foreach (var face in Faces) triangles[t++] = i * Corners.Length + face;

            var go = new GameObject("Pétalas " + work.Key.Item1 + " " + work.Key.Item2);
            go.transform.SetParent(transform, false);
            go.transform.position = World.Origin;
            var mesh = RegionAssets.Own(go, new Mesh { name = go.name });
            if (work.At.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(work.At);
            mesh.SetUVs(0, work.Corner);
            mesh.SetUVs(1, work.Seeds);
            mesh.SetUVs(2, work.Falls);
            mesh.SetUVs(3, work.Crowns);
            mesh.SetColors(work.Tints);
            mesh.triangles = triangles;
            // The mesh is only the points they let go from: the box takes in where they land and the swaying.
            var box = work.Box;
            box.Expand(3f);
            mesh.bounds = box;
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }
    }
}
