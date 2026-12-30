using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>The crabs of the beaches by the sea (maria-farinha) and the holes they live in (<see cref="SandCrabs"/>). Only
    /// the ones around the camera live: they are one moving mesh, and their holes another that changes when the camera has
    /// walked some metres. They are company, not creatures: nothing hits them and they hit nobody.</summary>
    internal sealed class CrabColony : MonoBehaviour
    {
        /// <summary>How far from the camera a crab is moved and drawn, and its hole drawn (m).</summary>
        private const float Reach = 28f, HoleReach = 34f;
        private const int Most = 22;
        /// <summary>A little larger than life, like the birds.</summary>
        private const float Size = 1.35f, Depth = 0.115f * Size;

        private struct Tenant
        {
            internal int I, J;
            internal SandCrab Crab;
            internal Vector3 Ground, Up;
            internal float Scale;
        }

        internal int Seen { get; private set; }
        internal int Holes => _count;

        private RegionWorld _world;
        private Transform _hero;
        private Combat.Health _heroLife;
        private readonly Tenant[] _crabs = new Tenant[Most];
        private int _count, _atI = int.MinValue, _atJ;
        private Mesh _mesh, _holes;
        private MeshRenderer _renderer, _holeRenderer;
        private Vector3[] _points, _normals, _holePoints, _holeNormals;
        private static CrabPlan _plan;
        /// <summary>The plan of a crab once more, in arrays: they are read for every crab in every frame.</summary>
        private static Vector3[] _shape, _facing;
        private static int[] _part;
        private static float[] _along;
        private readonly Vector2[] _step = new Vector2[9];
        private static HolePlan _hole;

        internal static CrabColony Build(RegionWorld world, Transform root)
        {
            if (world.Data.lake == null || !world.Data.lake.sea) return null;
            var colony = new GameObject("Marias-farinha").AddComponent<CrabColony>();
            colony.transform.SetParent(root, false);
            colony.Raise(world);
            return colony;
        }

        private void Raise(RegionWorld world)
        {
            _world = world;
            _hero = world.Player != null ? world.Player.transform : null;
            if (_hero != null) _hero.TryGetComponent(out _heroLife);
            if (_plan == null)
            {
                _plan = new CrabPlan();
                (_shape, _facing, _part, _along) = (_plan.Points.ToArray(), _plan.Normals.ToArray(), _plan.Parts.ToArray(), _plan.Along.ToArray());
            }
            _hole ??= new HolePlan();
            var paint = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Toon")) { name = "Casca de caranguejo" });
            paint.SetFloat("_Specular", 0f);
            (_mesh, _renderer, _points, _normals) = Many("Caranguejos", _plan.Points, _plan.Colours, _plan.Triangles, paint, ShadowCastingMode.On);
            _mesh.MarkDynamic();
            (_holes, _holeRenderer, _holePoints, _holeNormals) = Many("Tocas de caranguejo", _hole.Points, _hole.Colours, _hole.Triangles, paint, ShadowCastingMode.Off);
        }

        private (Mesh, MeshRenderer, Vector3[], Vector3[]) Many(string name, List<Vector3> plan, List<Color> paint, List<int> faces, Material material, ShadowCastingMode shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            int n = plan.Count;
            var points = new Vector3[n * Most];
            var normals = new Vector3[n * Most];
            var colours = new Color[n * Most];
            var triangles = new int[faces.Count * Most];
            for (var i = 0; i < Most; i++)
            {
                for (var k = 0; k < n; k++) colours[i * n + k] = paint[k];
                for (var k = 0; k < faces.Count; k++) triangles[i * faces.Count + k] = faces[k] + i * n;
            }

            var mesh = RegionAssets.Own(go, new Mesh { name = name, indexFormat = IndexFormat.UInt32 });
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.colors = colours;
            mesh.triangles = triangles;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadow;
            renderer.enabled = false;
            return (mesh, renderer, points, normals);
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            int i = Mathf.FloorToInt((eye.x - _world.Origin.x) / SandCrabs.Cell), j = Mathf.FloorToInt((eye.z - _world.Origin.z) / SandCrabs.Cell);
            if (i != _atI || j != _atJ) Gather(i, j, eye);
            if (_count > 0) Live(eye, cam.transform.forward, Mathf.Min(Time.deltaTime, 0.05f));
            else _renderer.enabled = false;
        }

        /// <summary>The camera is in another square: who is too far is forgotten, who came within reach moves in.</summary>
        private void Gather(int atI, int atJ, Vector3 eye)
        {
            _atI = atI;
            _atJ = atJ;
            float u = eye.x - _world.Origin.x, v = eye.z - _world.Origin.z;
            var changed = false;
            for (var k = _count - 1; k >= 0; k--)
            {
                if (Square(_crabs[k].Crab.HomeU - u) + Square(_crabs[k].Crab.HomeV - v) < Square(HoleReach + 8f)) continue;
                _crabs[k] = _crabs[--_count];
                changed = true;
            }

            // High over the land, or far from any shore, there is nothing to look for.
            if (eye.y < _world.Origin.y + 60f && Mathf.Abs(_world.Field.Contains(u, v) ? _world.Field.Nearest(u, v).LakeDistance : 999f) < HoleReach + 30f)
            {
                var reach = Mathf.CeilToInt(HoleReach / SandCrabs.Cell);
                for (var ring = 0; ring <= reach; ring++)
                for (var dj = -ring; dj <= ring; dj++)
                for (var di = -ring; di <= ring; di++)
                {
                    if (Mathf.Max(Mathf.Abs(di), Mathf.Abs(dj)) != ring || _count == Most || Living(atI + di, atJ + dj)) continue;
                    if (!SandCrabs.TryHole(_world.Field, atI + di, atJ + dj, out var hu, out var hv) || Square(hu - u) + Square(hv - v) > HoleReach * HoleReach) continue;
                    var seed = (uint)((atI + di) * 73856093 ^ (atJ + dj) * 19349663 ^ _world.Data.seed);
                    _crabs[_count++] = new Tenant
                    {
                        I = atI + di, J = atJ + dj, Crab = SandCrab.At(hu, hv, seed), Ground = _world.WorldAt(hu, hv),
                        Up = _world.GroundNormal(hu, hv), Scale = 0.82f + 0.36f * (seed % 97) / 97f
                    };
                    changed = true;
                }
            }

            if (changed) Dig();
        }

        private bool Living(int i, int j)
        {
            for (var k = 0; k < _count; k++)
                if (_crabs[k].I == i && _crabs[k].J == j) return true;
            return false;
        }

        private static float Square(float x) => x * x;

        /// <summary>The holes of the ones living now, in one still mesh.</summary>
        private void Dig()
        {
            var n = _hole.Points.Count;
            for (var i = 0; i < _count; i++)
            {
                ref var home = ref _crabs[i];
                var turn = Quaternion.FromToRotation(Vector3.up, home.Up) * Quaternion.Euler(0f, (home.I * 97 + home.J * 53) % 360, 0f);
                for (var k = 0; k < n; k++)
                {
                    _holePoints[i * n + k] = home.Ground + turn * (_hole.Points[k] * (home.Scale * Size));
                    _holeNormals[i * n + k] = turn * _hole.Normals[k];
                }
            }

            Upload(_holes, _holeRenderer, _holePoints, _holeNormals, n, _hole.Triangles.Count, _count);
            _holes.RecalculateBounds();
        }

        private static void Upload(Mesh mesh, Renderer renderer, Vector3[] points, Vector3[] normals, int n, int faces, int count)
        {
            renderer.enabled = count > 0;
            if (count == 0) return;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, faces * count), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }

        private void Live(Vector3 eye, Vector3 ahead, float dt)
        {
            // The free camera frightens nobody.
            var hidden = _hero == null || _heroLife != null && _heroLife.Untouchable;
            float hu = 0f, hv = 0f, pace = 0f;
            if (!hidden)
            {
                hu = _hero.position.x - _world.Origin.x;
                hv = _hero.position.z - _world.Origin.z;
                pace = _world.Motor != null ? _world.Motor.Velocity.magnitude : 0f;
            }

            var shown = 0;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (var i = 0; i < _count; i++)
            {
                ref var it = ref _crabs[i];
                var far = (it.Ground - eye).sqrMagnitude;
                if (far > Reach * Reach) continue;
                ref var crab = ref it.Crab;
                crab.Step(dt, hidden ? 999f : Mathf.Sqrt(Square(hu - crab.U) + Square(hv - crab.V)), pace);
                if (crab.Risen <= 0.02f) continue;
                // It lives behind the camera too, but nobody sees it there.
                if (far > 16f && Vector3.Dot(it.Ground - eye, ahead) < 0.4f * Mathf.Sqrt(far)) continue;
                var at = _world.WorldAt(crab.U, crab.V);
                // Before the end of the reach it has shrunk away: a crab there is a pixel or two.
                Pose(shown++, crab, it, at, it.Scale * Size * Mathf.InverseLerp(Reach, Reach * 0.8f, Mathf.Sqrt(far)));
                min = Vector3.Min(min, at);
                max = Vector3.Max(max, at);
            }

            Seen = shown;
            Upload(_mesh, _renderer, _points, _normals, _plan.Points.Count, _plan.Triangles.Count, shown);
            if (shown == 0) return;
            var bounds = new Bounds((min + max) * 0.5f, max - min);
            bounds.Expand(0.8f);
            _mesh.bounds = bounds;
        }

        private void Pose(int slot, in SandCrab crab, in Tenant it, Vector3 at, float size)
        {
            var n = _shape.Length;
            var turn = Quaternion.FromToRotation(Vector3.up, it.Up) * Quaternion.Euler(0f, crab.Facing * Mathf.Rad2Deg, 0f);
            var busy = Mathf.Clamp01(Mathf.Abs(crab.Speed) / SandCrab.Stroll);
            // Running it stands higher on its toes.
            at += turn * new Vector3(0f, (crab.Risen - 1f) * Depth + Mathf.Clamp01(Mathf.Abs(crab.Speed) - 1f) * 0.012f, 0f);
            var phase = crab.Walked * 52f / size;
            var clock = Time.time * 5.5f + it.I * 1.7f + it.J;
            for (var part = 1; part <= 8; part++)
            {
                // Four legs a side: neighbours are half a stride apart, and so are the two sides.
                var beat = phase + (part % 2) * Mathf.PI + (part > 4 ? Mathf.PI * 0.5f : 0f) + part * 0.35f;
                _step[part] = new Vector2(Mathf.Cos(beat) * 0.026f * busy, Mathf.Max(0f, -Mathf.Sin(beat)) * 0.024f * busy);
            }

            float left = crab.Feeding * (0.5f + 0.5f * Mathf.Sin(clock)), right = crab.Feeding * (0.5f - 0.5f * Mathf.Sin(clock));
            Vector3 x = turn * Vector3.right, y = turn * Vector3.up, z = turn * Vector3.forward;
            for (int k = 0, o = slot * n; k < n; k++, o++)
            {
                var p = _shape[k];
                var part = _part[k];
                var t = _along[k];
                if (part >= 1 && part <= 8)
                {
                    p.x += _step[part].x * t;
                    p.y += _step[part].y * t;
                }
                else if (part == 9 || part == 10)
                {
                    // One claw after the other from the sand to the mouth.
                    var lift = (part == 9 ? left : right) * t;
                    p = Vector3.Lerp(p, new Vector3(p.x * 0.35f, 0.050f, 0.056f), lift * 0.75f);
                }

                p *= size;
                _points[o] = new Vector3(at.x + x.x * p.x + y.x * p.y + z.x * p.z, at.y + x.y * p.x + y.y * p.y + z.y * p.z, at.z + x.z * p.x + y.z * p.y + z.z * p.z);
                var f = _facing[k];
                _normals[o] = new Vector3(x.x * f.x + y.x * f.y + z.x * f.z, x.y * f.x + y.y * f.y + z.y * f.z, x.z * f.x + y.z * f.y + z.z * f.z);
            }
        }

        // ---------------------------------------------------------------- shapes, in metres, looking towards +Z

        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        /// <summary>Every face turned to the side its normals point to: the shader draws only the outside.</summary>
        private static void FaceOut(List<Vector3> points, List<Vector3> normals, List<int> faces)
        {
            for (var i = 0; i < faces.Count; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                if (Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), normals[a] + normals[b] + normals[c]) < 0f) (faces[i + 1], faces[i + 2]) = (c, b);
            }
        }

        private sealed class CrabPlan
        {
            internal readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            internal readonly List<Color> Colours = new List<Color>();
            internal readonly List<int> Triangles = new List<int>();
            /// <summary>0 the body, 1 to 8 the legs, 9 and 10 the claws.</summary>
            internal readonly List<int> Parts = new List<int>();
            /// <summary>0 at the joint with the body, 1 at the tip.</summary>
            internal readonly List<float> Along = new List<float>();

            internal CrabPlan()
            {
                Color shell = C(0.91f, 0.68f, 0.42f), back = C(0.70f, 0.42f, 0.26f), belly = C(0.98f, 0.93f, 0.82f), leg = C(0.95f, 0.79f, 0.54f), toe = C(0.74f, 0.46f, 0.28f),
                    claw = C(0.99f, 0.93f, 0.82f), eye = C(0.07f, 0.06f, 0.08f);
                // The box of the carapace: broad, square at the front, higher in the middle.
                Shell(shell, back, belly);
                for (var s = -1; s <= 1; s += 2)
                {
                    for (var j = 0; j < 4; j++)
                    {
                        var part = (s < 0 ? 1 : 5) + j;
                        float z = 0.026f - j * 0.021f, splay = (1.5f - j) * 0.030f, reach = 0.088f + (j == 1 || j == 2 ? 0.014f : 0f);
                        Vector3 hip = new Vector3(0.046f * s, 0.036f, z), knee = new Vector3((0.046f + reach * 0.52f) * s, 0.064f, z + splay * 0.5f), foot = new Vector3((0.046f + reach) * s, 0.001f, z + splay);
                        Limb(part, hip, knee, 0.0085f, 0.0065f, leg, leg, 0f, 0.5f);
                        Limb(part, knee, foot, 0.0065f, 0.0014f, leg, toe, 0.5f, 1f);
                    }

                    // One claw is bigger than the other.
                    var big = s > 0 ? 1.28f : 0.92f;
                    var arm = 9 + (s > 0 ? 1 : 0);
                    Vector3 shoulder = new Vector3(0.040f * s, 0.034f, 0.034f), wrist = new Vector3(0.062f * s, 0.030f, 0.062f), mid = new Vector3(0.044f * s, 0.022f, 0.082f), tip = new Vector3(0.014f * s, 0.014f, 0.096f);
                    Limb(arm, shoulder, wrist, 0.009f, 0.011f, leg, claw, 0f, 0.5f);
                    Limb(arm, wrist, mid, 0.011f * big, 0.014f * big, claw, claw, 0.5f, 0.8f);
                    Limb(arm, mid, tip + Vector3.up * 0.010f, 0.010f * big, 0.0015f, claw, claw, 0.8f, 1f);
                    Limb(arm, mid, tip - Vector3.up * 0.004f, 0.008f * big, 0.0015f, claw, claw, 0.8f, 1f);
                    // Eyes on stalks, far apart and straight up.
                    Limb(0, new Vector3(0.021f * s, 0.050f, 0.040f), new Vector3(0.026f * s, 0.076f, 0.046f), 0.0045f, 0.004f, shell, leg, 0f, 0f);
                    Ball(new Vector3(0.027f * s, 0.086f, 0.047f), new Vector3(0.0085f, 0.0125f, 0.0085f), eye);
                }

                FaceOut(Points, Normals, Triangles);
            }

            private int Add(Vector3 p, Vector3 n, Color c, int part = 0, float along = 0f)
            {
                Points.Add(p);
                Normals.Add(n);
                Colours.Add(c);
                Parts.Add(part);
                Along.Add(along);
                return Points.Count - 1;
            }

            private void Shell(Color shell, Color back, Color belly)
            {
                const int around = 14, rings = 5;
                var first = Points.Count;
                for (var j = 0; j <= rings; j++)
                {
                    // From the middle of the belly over the rim to the middle of the back.
                    var tilt = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, (float)j / rings);
                    float wide = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(tilt)), 0.55f), high = Mathf.Sin(tilt);
                    for (var i = 0; i < around; i++)
                    {
                        var a = i * Mathf.PI * 2f / around;
                        // A rounded square, wider in front than behind.
                        float x = Mathf.Sin(a), z = Mathf.Cos(a);
                        x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.62f);
                        z = Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), 0.62f);
                        var p = new Vector3(x * (0.055f + 0.006f * z) * wide, 0.040f + high * (high > 0f ? 0.020f : 0.014f), z * 0.043f * wide);
                        var n = new Vector3(x * wide / 0.055f, high / 0.020f, z * wide / 0.043f).normalized;
                        var c = high < -0.2f ? belly : Color.Lerp(shell, back, Mathf.Clamp01((high - 0.55f) * 1.6f) * (z < 0.35f ? 1f : 0.35f));
                        Add(p, n, c);
                    }
                }

                for (var j = 0; j < rings; j++)
                for (var i = 0; i < around; i++)
                {
                    int a = first + j * around + i, b = first + j * around + (i + 1) % around, c = a + around, d = b + around;
                    Triangles.AddRange(new[] { a, b, c, b, d, c });
                }
            }

            private void Limb(int part, Vector3 from, Vector3 to, float thick, float thin, Color c0, Color c1, float t0, float t1)
            {
                const int sides = 5;
                var way = (to - from).normalized;
                var side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                var top = Vector3.Cross(side, way);
                var first = Points.Count;
                for (var e = 0; e < 2; e++)
                for (var i = 0; i < sides; i++)
                {
                    var a = i * Mathf.PI * 2f / sides;
                    var n = side * Mathf.Cos(a) + top * Mathf.Sin(a);
                    Add((e == 0 ? from : to) + n * (e == 0 ? thick : thin), n, e == 0 ? c0 : c1, part, e == 0 ? t0 : t1);
                }

                for (var i = 0; i < sides; i++)
                {
                    int a = first + i, b = first + (i + 1) % sides, c = a + sides, d = b + sides;
                    // Seen from outside, whatever way the limb points.
                    if (Vector3.Dot(Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]), Normals[a] + Normals[b]) > 0f) Triangles.AddRange(new[] { a, b, c, b, d, c });
                    else Triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            }

            private void Ball(Vector3 middle, Vector3 radii, Color c)
            {
                const int around = 6, rings = 4;
                var first = Points.Count;
                for (var j = 0; j <= rings; j++)
                for (var i = 0; i < around; i++)
                {
                    float tilt = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, (float)j / rings), a = i * Mathf.PI * 2f / around;
                    var n = new Vector3(Mathf.Cos(tilt) * Mathf.Sin(a), Mathf.Sin(tilt), Mathf.Cos(tilt) * Mathf.Cos(a));
                    Add(middle + Vector3.Scale(n, radii), n, c);
                }

                for (var j = 0; j < rings; j++)
                for (var i = 0; i < around; i++)
                {
                    int a = first + j * around + i, b = first + j * around + (i + 1) % around, d = a + around, e = b + around;
                    Triangles.AddRange(new[] { a, b, d, b, e, d });
                }
            }
        }

        /// <summary>The mouth of a hole: dark inside, a trodden rim, and on one side the sand it threw out, in lumps.</summary>
        private sealed class HolePlan
        {
            internal readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            internal readonly List<Color> Colours = new List<Color>();
            internal readonly List<int> Triangles = new List<int>();

            internal HolePlan()
            {
                const int around = 14;
                var sand = NaturePalette.SeaSand;
                Color damp = sand * 0.80f, dark = C(0.16f, 0.11f, 0.08f), throat = C(0.34f, 0.25f, 0.17f);
                damp.a = 1f;
                // Radius, height, colour, from the skirt under the sand to the bottom of the hole.
                var rings = new[] { (0.150f, -0.022f, sand), (0.098f, 0.013f, sand), (0.070f, 0.019f, damp), (0.056f, 0.010f, throat), (0.044f, 0.006f, dark), (0f, 0.006f, dark) };
                for (var j = 0; j < rings.Length; j++)
                for (var i = 0; i < around; i++)
                {
                    var a = i * Mathf.PI * 2f / around;
                    var rough = 1f + 0.10f * Mathf.Sin(a * 3f + 1f) + 0.07f * Mathf.Sin(a * 5f + j);
                    var (r, h, c) = rings[j];
                    // Heaped higher where the sand was thrown.
                    var heap = 1f + 0.9f * Mathf.Max(0f, Mathf.Cos(a)) * (j == 1 || j == 2 ? 1f : 0f);
                    Points.Add(new Vector3(Mathf.Sin(a) * r * rough, h * heap, Mathf.Cos(a) * r * rough));
                    Colours.Add(c);
                    var lean = j < 2 ? 0.45f : j < 4 ? -0.5f : 0f;
                    Normals.Add(new Vector3(Mathf.Sin(a) * lean, 1f, Mathf.Cos(a) * lean).normalized);
                    if (j == 0) continue;
                    int b = (j - 1) * around + i, b1 = (j - 1) * around + (i + 1) % around, t = j * around + i, t1 = j * around + (i + 1) % around;
                    Triangles.AddRange(new[] { b, b1, t, b1, t1, t });
                }

                // Little balls of sand in a fan.
                var dice = new System.Random(811);
                float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
                for (var k = 0; k < 26; k++)
                {
                    float a = R(-1.0f, 1.0f), r = Mathf.Sqrt(R(0.02f, 0.16f)), size = R(0.006f, 0.013f);
                    var at = new Vector3(Mathf.Sin(a) * r, size * 0.35f, Mathf.Cos(a) * r);
                    var c = Color.Lerp(sand, damp, R(0.1f, 0.8f));
                    var first = Points.Count;
                    Points.Add(at + Vector3.up * size * 0.8f);
                    Normals.Add(Vector3.up);
                    Colours.Add(c);
                    for (var i = 0; i < 6; i++)
                    {
                        var w = i * Mathf.PI / 3f + k;
                        // A rounded top over a belly that goes into the sand.
                        Points.Add(at + new Vector3(Mathf.Sin(w) * size * 0.72f, size * 0.50f, Mathf.Cos(w) * size * 0.72f));
                        Normals.Add(new Vector3(Mathf.Sin(w), 1f, Mathf.Cos(w)).normalized);
                        Colours.Add(c);
                        Points.Add(at + new Vector3(Mathf.Sin(w) * size, -size * 0.7f, Mathf.Cos(w) * size));
                        Normals.Add(new Vector3(Mathf.Sin(w), 0.1f, Mathf.Cos(w)).normalized);
                        Colours.Add(c);
                        int p = first + 1 + i * 2, q = first + 1 + (i + 1) % 6 * 2;
                        Triangles.AddRange(new[] { first, p, q, p, p + 1, q, q, p + 1, q + 1 });
                    }
                }

                FaceOut(Points, Normals, Triangles);
            }
        }
    }
}
