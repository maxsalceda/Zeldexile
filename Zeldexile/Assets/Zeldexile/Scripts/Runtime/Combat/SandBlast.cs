using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World;
using Zeldexile.World.Region;
using Zeldexile.World.Underwater;

namespace Zeldexile.Combat
{
    /// <summary>
    /// A body of tons goes through the sand of a beach: columns of sand that go up and come down as curtains, clods that fly,
    /// roll and lie still, the ridge that runs over it while it swims below, the furrow behind, the ring of the hole and the
    /// marks of its paws. In the water the same blows raise the sea. One of each mesh for all of it, and nothing at all while
    /// nothing moves.
    /// </summary>
    internal sealed class SandBlast : MonoBehaviour
    {
        private const int MostPuffs = 300, MostClods = 190, MostHoles = 6, MostPrints = 56;
        /// <summary>How long a hole and a furrow stay open, and how long they take to fill (s).</summary>
        private const float HoleStays = 7f, HoleFills = 6f, FurrowStays = 2.2f, FurrowFills = 3.6f, PrintStays = 16f, PrintFills = 10f;
        /// <summary>How long a clod lies there and how long it takes to sink out of sight (s).</summary>
        private const float Lies = 3.2f, Sinks = 0.9f;
        private static readonly Color Sand = new Color(0.94f, 0.85f, 0.66f), Damp = new Color(0.70f, 0.60f, 0.45f), Foam = new Color(0.93f, 0.97f, 1f);

        private struct Puff
        {
            internal Vector3 At, Speed;
            internal float Born, Life, Size, Seed, Turn, Drag, Fall, Alpha;
            internal Color Tint;
        }

        private struct Clod
        {
            internal Vector3 At, Speed, Spin;
            internal Quaternion Turn;
            internal float Size, Born, Still;
            internal Color Tint;
        }

        private struct Slice
        {
            internal Vector3 Middle, Side;
            internal float Passed, Strength;
        }

        private static SandBlast _current;
        private static readonly int NowId = Shader.PropertyToID("_Now"), SeaId = Shader.PropertyToID("_SeaLevel"), WholeId = Shader.PropertyToID("_Whole"), SoftId = Shader.PropertyToID("_Soft");

        private readonly List<Puff> _puffs = new List<Puff>(MostPuffs);
        private readonly List<Clod> _clods = new List<Clod>(MostClods);
        private readonly List<Slice> _slices = new List<Slice>(256);
        private readonly List<float> _floors = new List<float>(256 * 11);
        private readonly List<Vector3> _points = new List<Vector3>(4096);
        private readonly List<Color> _colors = new List<Color>(4096);
        private readonly List<Vector2> _uv = new List<Vector2>(4096), _ages = new List<Vector2>(4096);
        private readonly List<int> _faces = new List<int>(8192);
        private readonly Mesh[] _holes = new Mesh[MostHoles];
        private readonly MeshRenderer[] _holeViews = new MeshRenderer[MostHoles];
        private readonly float[] _holeEnds = new float[MostHoles];
        private readonly System.Random _dice = new System.Random(77);
        private RegionWorld _world;
        private Mesh _air, _furrow, _prints;
        private Material _dust, _heap;
        private MeshRenderer _airView, _furrowView, _printView;
        private ParticleSystem _drops;
        private int _nextHole, _nextPrint;
        private float _ploughed = -100f, _printed = -100f;
        private Vector3 _head, _heading = Vector3.forward;
        private float _strength;

        private static SandBlast Ready(Vector3 at)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            if (_current == null) _current = new GameObject("Areia revolvida").AddComponent<SandBlast>();
            var world = RegionWorld.At(at);
            if (world != null && world != _current._world)
            {
                _current._world = world;
                _current._heap.SetFloat(SeaId, world.Data.lake != null && world.Data.lake.sea ? world.Origin.y : -1000f);
            }

            return _current;
        }

        private float Floor(Vector3 at) => _world != null ? _world.GroundY(at) : at.y;

        /// <summary>How deep the water is over this ground (m); 0 on dry land.</summary>
        internal static float DepthAt(Vector3 ground, out float surface)
        {
            surface = ground.y;
            var water = WaterVolume.At(ground + Vector3.up * 0.05f);
            if (water == null) return 0f;
            surface = water.HeightAt(ground);
            return Mathf.Max(0f, surface - ground.y);
        }

        // ---------------------------------------------------------------- what is asked for

        /// <summary>It comes out: a column over the hole that leans the way it goes, a ring that runs out, clods, and the hole itself.</summary>
        internal static void Burst(Vector3 hole, Vector3 on, float force)
        {
            var all = Ready(hole);
            if (all == null) return;
            hole.y = all.Floor(hole);
            var deep = DepthAt(hole, out var surface);
            var wet = Mathf.InverseLerp(0.15f, 0.6f, deep);
            for (var i = 0; i < 78; i++)
            {
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                var up = Random.Range(0.15f, 1f);
                all.Blow(hole + way * Random.Range(0.2f, 1.7f), way * Random.Range(0.8f, 3.6f) * force + on * (Random.Range(0.5f, 3f) * force) + Vector3.up * ((4f + 10.5f * up) * force),
                    Random.Range(0.9f, 1.75f), Random.Range(0.45f, 1.05f) * force, 1.7f, 11f, 0.72f, wet, i * 0.0016f);
            }

            for (var i = 0; i < 46; i++)
            {
                var way = Quaternion.Euler(0f, (i + Random.value) * 360f / 46f, 0f) * Vector3.forward;
                all.Blow(hole + way * Random.Range(1.2f, 2.0f) + Vector3.up * 0.15f, way * Random.Range(4.5f, 8.5f) * force + Vector3.up * Random.Range(0.4f, 1.9f), Random.Range(0.8f, 1.5f), Random.Range(0.4f, 0.8f) * force, 3.4f, 0.6f, 0.55f, wet, 0f);
            }

            all.Throw(hole, on, Mathf.RoundToInt(74 * (1f - 0.6f * wet)), force);
            if (deep > 0.12f) all.Splash(hole, surface, Mathf.RoundToInt(260 * Mathf.Clamp01(deep + 0.3f)), 3.4f * force, 4.5f);
            all.Dig(hole, 2.7f * force, HoleStays, HoleFills);
        }

        /// <summary>It goes in, lands or kicks: sand thrown one way. <paramref name="along"/> is how it goes and how fast.</summary>
        internal static void Gush(Vector3 at, Vector3 along, float force, int puffs = 14, int clods = 8)
        {
            var all = Ready(at);
            if (all == null) return;
            var ground = new Vector3(at.x, all.Floor(at), at.z);
            var deep = DepthAt(ground, out var surface);
            var wet = Mathf.InverseLerp(0.12f, 0.45f, deep);
            for (var i = 0; i < puffs; i++)
            {
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                all.Blow(ground + way * Random.Range(0.1f, 0.7f) * force + Vector3.up * 0.08f, along * Random.Range(0.35f, 1f) + way * Random.Range(0.4f, 1.9f) + Vector3.up * Random.Range(0.6f, 2.4f) * force,
                    Random.Range(0.55f, 1.15f), Random.Range(0.22f, 0.5f) * force, 3.2f, 4f, 0.6f, wet, 0f);
            }

            all.Throw(ground, along * 0.3f, Mathf.RoundToInt(clods * (1f - wet)), force * 0.62f);
            if (deep > 0.08f) all.Splash(at, surface, Mathf.RoundToInt(puffs * 3.2f), 1.5f * force, 2.2f);
        }

        /// <summary>A ring of sand runs out along the ground, <paramref name="radius"/> metres from the middle now.</summary>
        internal static void Ring(Vector3 middle, float radius, float speed)
        {
            var all = Ready(middle);
            if (all == null) return;
            var many = Mathf.Clamp(Mathf.RoundToInt(radius * 3.2f), 8, 30);
            for (var i = 0; i < many; i++)
            {
                var way = Quaternion.Euler(0f, (i + Random.value * 0.8f) * 360f / many, 0f) * Vector3.forward;
                var at = middle + way * radius;
                at.y = all.Floor(at);
                all.Blow(at + Vector3.up * 0.12f, way * speed * 0.55f + Vector3.up * Random.Range(0.9f, 2.0f), Random.Range(0.4f, 0.75f), Random.Range(0.26f, 0.46f), 3.8f, 3f, 0.6f, Mathf.InverseLerp(0.1f, 0.4f, DepthAt(at, out _)), 0f);
                if (i % 3 == 0) all.Throw(at, way * 1.2f, 1, 0.42f);
            }
        }

        /// <summary>The surface of the sea is broken here.</summary>
        internal static void Spray(Vector3 at, float surface, int drops, float force, float girth, int mist = 0)
        {
            var all = Ready(at);
            if (all == null) return;
            all.Splash(at, surface, drops, force, girth);
            for (var i = 0; i < mist; i++)
            {
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                all.Blow(new Vector3(at.x, surface + 0.1f, at.z) + way * Random.Range(0.1f, 0.5f) * girth, way * Random.Range(0.4f, 1.4f) * force + Vector3.up * Random.Range(0.6f, 1.8f) * force, Random.Range(0.45f, 0.9f), Random.Range(0.18f, 0.42f), 3f, 5f, 0.5f, 1f, 0f);
            }
        }

        /// <summary>Called each frame while it swims under the sand: the ridge is over it and the furrow grows behind.</summary>
        internal static void Plough(Vector3 at, Vector3 heading, float strength)
        {
            var all = Ready(at);
            if (all == null || heading.sqrMagnitude < 1e-4f) return;
            all.enabled = true;
            all._ploughed = Time.time;
            all._head = at;
            all._heading = heading.normalized;
            all._strength = Mathf.MoveTowards(all._strength, strength, Time.deltaTime * 2.6f);
            if (all._slices.Count > 0)
            {
                // The ridge never runs back over itself: while the body catches up with it, it waits.
                var last = all._slices[all._slices.Count - 1];
                var on = new Vector3(at.x - last.Middle.x, 0f, at.z - last.Middle.z);
                var ahead = Vector3.Dot(on, all._heading);
                if (Time.time - last.Passed < 0.6f && on.sqrMagnitude < 16f && ahead < 0.3f)
                {
                    last.Passed = Time.time;
                    all._slices[all._slices.Count - 1] = last;
                    all._head = last.Middle;
                    return;
                }
            }

            all.Cut(at, all._heading, Time.time, all._strength);
        }

        /// <summary>The mark of a paw: the hollow of the sole, four toes, the cuts of the claws and the lip of pushed sand.</summary>
        internal static void Print(Vector3 at, float yaw, float size)
        {
            var all = Ready(at);
            if (all == null) return;
            all.enabled = true;
            all.Press(at, yaw, size);
        }

        // ---------------------------------------------------------------- making it

        private void Awake()
        {
            _dust = new Material(Shader.Find("Zeldexile/BlowDust")) { name = "Areia no ar" };
            _dust.SetFloat(WholeId, 1f);
            _dust.SetFloat(SoftId, 0.7f);
            _heap = new Material(Shader.Find("Zeldexile/SandHeap")) { name = "Areia revolvida" };
            (_air, _airView) = Sheet("Areia no ar", _dust, ShadowCastingMode.Off, false);
            (_furrow, _furrowView) = Sheet("Sulco na areia", _heap, ShadowCastingMode.Off, true);
            (_prints, _printView) = Sheet("Pegadas da fera", _heap, ShadowCastingMode.Off, true);
            for (var i = 0; i < MostHoles; i++) (_holes[i], _holeViews[i]) = Sheet("Buraco na areia", _heap, ShadowCastingMode.Off, true);
            _drops = WaterSplash.Create("Mar revolvido", transform, 1400);
        }

        private (Mesh, MeshRenderer) Sheet(string title, Material look, ShadowCastingMode shadow, bool shaded)
        {
            var go = new GameObject(title);
            go.transform.SetParent(transform, false);
            var mesh = RegionAssets.Own(gameObject, new Mesh { name = title });
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = look;
            view.shadowCastingMode = shadow;
            view.receiveShadows = shaded;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.enabled = false;
            return (mesh, view);
        }

        private void OnDestroy()
        {
            if (_current == this) _current = null;
            if (_dust != null) Destroy(_dust);
            if (_heap != null) Destroy(_heap);
        }

        /// <summary>The light on what hangs in the air: the sun of the hour, never darker than the night sky leaves it.</summary>
        private static Color Light()
        {
            var day = Mathf.Clamp01(Shader.GetGlobalVector("_ZxSunDir").y * 3.2f + 0.12f);
            return Color.Lerp(new Color(0.20f, 0.24f, 0.36f), new Color(1.0f, 0.98f, 0.93f), day);
        }

        private void Blow(Vector3 at, Vector3 speed, float life, float size, float drag, float fall, float alpha, float wet, float delay)
        {
            if (_puffs.Count >= MostPuffs) _puffs.RemoveAt(0);
            enabled = true;
            var tint = Color.Lerp(Color.Lerp(Sand, Damp, Random.Range(0f, 0.55f)), Foam * 1.16f, wet) * Light();
            _puffs.Add(new Puff { At = at, Speed = speed, Born = Time.time + delay, Life = life, Size = size, Seed = Random.Range(0f, 90f), Turn = Random.Range(-0.6f, 0.6f), Drag = drag, Fall = fall, Alpha = alpha * Mathf.Lerp(1f, 0.7f, wet), Tint = tint });
        }

        private void Throw(Vector3 at, Vector3 on, int many, float force)
        {
            var light = Light();
            for (var i = 0; i < many; i++)
            {
                if (_clods.Count >= MostClods) _clods.RemoveAt(0);
                enabled = true;
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                var size = Random.Range(0.03f, 0.13f) * (Random.value < 0.14f ? 1.8f : 1f) * Mathf.Sqrt(force);
                _clods.Add(new Clod
                {
                    At = at + way * Random.Range(0.1f, 1.3f) * force + Vector3.up * 0.1f, Speed = way * (Random.Range(1f, 5.2f) * force) + on * Random.Range(0.3f, 1.2f) + Vector3.up * (Random.Range(3.5f, 11.5f) * force),
                    Spin = Random.onUnitSphere * Random.Range(180f, 640f), Turn = Random.rotation, Size = size, Born = Time.time, Still = -1f, Tint = Color.Lerp(Sand, Damp, Random.Range(0.25f, 1f)) * light
                });
            }
        }

        /// <summary>Drops as big as what throws them, that live until they are back at the surface.</summary>
        private void Splash(Vector3 at, float surface, int count, float force, float girth)
        {
            float R(float from, float to) => Mathf.Lerp(from, to, (float)_dice.NextDouble());
            var big = Mathf.Clamp(force * 0.55f, 0.7f, 2.4f);
            for (var i = 0; i < count; i++)
            {
                var way = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                var up = R(0.9f, 3.1f) * force;
                _drops.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(at.x, surface + 0.03f, at.z) + way * (R(0.10f, 0.45f) * girth),
                    velocity = way * (R(0.4f, 1.6f) * force) + Vector3.up * up,
                    startLifetime = Mathf.Max(0.3f, up * 2f / 9.81f * R(0.8f, 1f)), startSize = R(0.02f, 0.06f) * big,
                    startColor = new Color(0.86f, 0.96f, 1f, R(0.45f, 0.85f))
                }, 1);
            }
        }

        /// <summary>
        /// The sea is thrown up by a body that comes out of it: a crown of foam that stands and falls, water that runs out over the
        /// surface, and rain after it. <paramref name="length"/> is how long the body is along <paramref name="along"/> (m).
        /// </summary>
        internal static void Surge(Vector3 middle, Vector3 along, float length, float surface, float force)
        {
            var all = Ready(middle);
            if (all == null) return;
            var across = new Vector3(along.z, 0f, -along.x);
            middle.y = surface;
            for (var i = 0; i < 64; i++)
            {
                var angle = (i + Random.value) * Mathf.PI * 2f / 64f;
                var way = along * Mathf.Cos(angle) + across * Mathf.Sin(angle);
                var at = middle + along * (Mathf.Cos(angle) * length * 0.42f) + across * (Mathf.Sin(angle) * 1.15f);
                var tall = Random.value;
                if (i % 2 == 1) all.Blow(at + Vector3.up * 0.1f, way * Random.Range(1.4f, 3.0f) * force + Vector3.up * ((1.2f + 4.6f * tall * tall) * force), Random.Range(0.5f, 1.05f), Random.Range(0.16f, 0.40f) * force, 1.3f, 9.5f, 0.55f, 1f, i * 0.002f);
                if (i % 2 == 0) all.Blow(at + way * 0.4f + Vector3.up * 0.05f, way * Random.Range(2.6f, 5.2f) * force, Random.Range(0.6f, 1.1f), Random.Range(0.2f, 0.42f) * force, 2.4f, 0.3f, 0.36f, 1f, 0f);
                if (i % 2 == 0) all.Splash(at, surface, 17, 2.3f * force * (0.55f + 0.75f * tall), 1.5f);
            }
        }

        /// <summary>Loose sand slides off its back and falls in threads.</summary>
        internal static void Shed(Vector3 at, float amount)
        {
            var all = Ready(at);
            if (all == null) return;
            all.Blow(at, new Vector3(Random.Range(-0.4f, 0.4f), -0.6f, Random.Range(-0.4f, 0.4f)), Random.Range(0.45f, 0.8f), Random.Range(0.12f, 0.30f), 0.6f, 7.5f, 0.5f * amount, 0f, 0f);
        }

        private readonly Vector4[] _pits = new Vector4[MostHoles];  // x, z, radius, when it was dug

        /// <summary>What a pit leaves of the older sand at this point: nothing within its rim (0), all of it outside (1).</summary>
        private static float Left(Vector4 pit, Vector3 at)
        {
            if (pit.z <= 0f) return 1f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.62f, new Vector2(at.x - pit.x, at.z - pit.y).magnitude / pit.z));
        }

        /// <summary>A new pit takes with it the part of the older heaps it opens under.</summary>
        private void Swallow(int fresh)
        {
            for (var i = 0; i < MostHoles; i++)
            {
                if (i == fresh || !_holeViews[i].enabled) continue;
                _holes[i].GetVertices(_points);
                _holes[i].GetColors(_colors);
                var any = false;
                for (var v = 0; v < _points.Count; v++)
                {
                    var left = Left(_pits[fresh], _points[v]);
                    if (left >= 1f) continue;
                    var c = _colors[v];
                    c.a *= left;
                    _colors[v] = c;
                    any = true;
                }

                if (any) _holes[i].SetColors(_colors);
            }
        }

        /// <summary>The ring round the hole: loose sand piled where it was thrown, and the dark of the pit.</summary>
        private void Dig(Vector3 at, float radius, float stays, float fills)
        {
            enabled = true;
            var k = _nextHole = (_nextHole + 1) % MostHoles;
            _pits[k] = new Vector4(at.x, at.z, radius, Time.time);
            Swallow(k);
            float[] rings = { 0f, 0.16f, 0.30f, 0.40f, 0.48f, 0.56f, 0.64f, 0.73f, 0.84f, 1f };
            const int around = 40;
            _points.Clear();
            _colors.Clear();
            _uv.Clear();
            _ages.Clear();
            _faces.Clear();
            var seed = Random.Range(0f, 50f);
            for (var r = 0; r < rings.Length; r++)
                for (var a = 0; a < around; a++)
                {
                    var angle = a * Mathf.PI * 2f / around;
                    float cx = Mathf.Cos(angle), cz = Mathf.Sin(angle);
                    var uneven = Mathf.PerlinNoise(seed + cx * 1.6f, seed + cz * 1.6f);
                    var reach = rings[r] * radius * (0.82f + 0.36f * uneven);
                    var p = at + new Vector3(cx * reach, 0f, cz * reach);
                    var ring = Mathf.Exp(-Mathf.Pow((rings[r] - 0.60f) / (rings[r] < 0.60f ? 0.13f : 0.20f), 2f));
                    var tall = radius * 0.17f * ring * (0.55f + 0.9f * uneven) + 0.02f;
                    p.y = Floor(p) + tall;
                    _points.Add(p);
                    var pit = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.26f, 0.54f, rings[r]));
                    _colors.Add(new Color(Mathf.Clamp01(1.15f - rings[r]), pit * 0.92f, 0f, r == rings.Length - 1 ? 0f : Mathf.Clamp01((1f - rings[r]) * 3.4f)));
                    _uv.Add(new Vector2(tall, Time.time + stays));
                    _ages.Add(new Vector2(fills, 0f));
                }

            for (var r = 0; r + 1 < rings.Length; r++)
                for (var a = 0; a < around; a++)
                {
                    int i = r * around + a, j = r * around + (a + 1) % around;
                    _faces.Add(i); _faces.Add(j + around); _faces.Add(i + around);
                    _faces.Add(i); _faces.Add(j); _faces.Add(j + around);
                }

            Fill(_holes[k], _holeViews[k], true);
            _holeEnds[k] = Time.time + stays + fills;
        }

        private void Fill(Mesh mesh, MeshRenderer view, bool normals)
        {
            mesh.Clear();
            view.enabled = _faces.Count > 0;
            if (!view.enabled) return;
            mesh.SetVertices(_points);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv);
            mesh.SetUVs(1, _ages);
            mesh.SetTriangles(_faces, 0);
            if (normals) mesh.RecalculateNormals();
        }

        // ---------------------------------------------------------------- the furrow

        private static readonly float[] Across = { -2.35f, -2.0f, -1.65f, -1.35f, -1.1f, -0.88f, -0.62f, -0.35f, 0f, 0.35f, 0.62f, 0.88f, 1.1f, 1.35f, 1.65f, 2.0f, 2.35f };

        private void Cut(Vector3 at, Vector3 heading, float passed, float strength)
        {
            var side = new Vector3(heading.z, 0f, -heading.x);
            if (_slices.Count > 0 && passed - _slices[_slices.Count - 1].Passed < 0.6f)
            {
                // It bends no tighter than it is wide, or its inner lip would fold.
                var last = _slices[_slices.Count - 1];
                side = Vector3.RotateTowards(last.Side, side, Mathf.Max(0.02f, new Vector2(at.x - last.Middle.x, at.z - last.Middle.z).magnitude / 2.6f), 0f);
            }

            _slices.Add(new Slice { Middle = at, Side = side, Passed = passed, Strength = strength });
            foreach (var l in Across) _floors.Add(Floor(at + side * l));
        }

        /// <summary>
        /// The section of the ridge: before it (negative age) the sand swells; over it stands a mound cracked by the fin; behind,
        /// two lips and a trough between them that slowly fill.
        /// </summary>
        private void Furrow(float now)
        {
            while (_slices.Count > 0 && now - _slices[0].Passed > FurrowStays + FurrowFills)
            {
                _slices.RemoveAt(0);
                _floors.RemoveRange(0, Across.Length);
            }

            if (now - _ploughed > 0.1f) _strength = Mathf.MoveTowards(_strength, 0f, Time.deltaTime * 2.5f);
            var real = _slices.Count;
            if (real < 2 && _strength <= 0f)
            {
                _furrowView.enabled = false;
                return;
            }

            // The swell ahead of it exists only for this frame.
            if (now - _ploughed < 0.5f)
                for (var i = 0; i < 7; i++) Cut(_head + _heading * (i * 0.33f + 0.02f), _heading, now + i * 0.045f, _strength);
            _points.Clear();
            _colors.Clear();
            _uv.Clear();
            _ages.Clear();
            _faces.Clear();
            Taper(real, Mathf.InverseLerp(0.1f, 0.5f, now - _ploughed));
            var wide = Across.Length;
            for (var i = 0; i < _slices.Count; i++)
            {
                var s = _slices[i];
                var age = now - s.Passed;
                var mound = age < 0f ? Mathf.SmoothStep(1f, 0f, -age / 0.27f) : Mathf.Exp(-Mathf.Pow(age / 0.42f, 2f));
                var pit = Vector4.zero;
                foreach (var hole in _pits)
                    if (hole.w > s.Passed && hole.w > pit.w && new Vector2(s.Middle.x - hole.x, s.Middle.z - hole.y).sqrMagnitude < (hole.z + 2.4f) * (hole.z + 2.4f)) pit = hole;
                var lips = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.05f, 0.4f, age)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FurrowStays, FurrowStays + FurrowFills, age)));
                for (var k = 0; k < wide; k++)
                {
                    var l = Across[k];
                    var p = s.Middle + s.Side * l;
                    var rough = Mathf.PerlinNoise(p.x * 1.9f, p.z * 1.9f);
                    var arch = Mathf.Pow(Mathf.Clamp01(1f - l * l / 4.6f), 1.15f);
                    var lip = Mathf.Exp(-Mathf.Pow((Mathf.Abs(l) - 0.88f) / 0.30f, 2f));
                    var tall = s.Strength * (0.66f * mound * arch * (0.72f + 0.56f * rough) + 0.24f * lips * lip * (0.5f + rough)) * _tapers[i] + 0.012f;
                    p.y = _floors[i * wide + k] + tall;
                    _points.Add(p);
                    var there = Mathf.Clamp01(Mathf.Max(mound, lips) * s.Strength * 1.5f) * Mathf.Clamp01(_tapers[i] * 2.5f) * Left(pit, p) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Lerp(1.1f, 1.7f, mound), Mathf.Lerp(1.7f, 2.3f, mound), Mathf.Abs(l))));
                    _colors.Add(new Color(0.75f * Mathf.Max(mound * 0.6f, lips), 0.42f * lips * Mathf.Exp(-l * l / 0.10f) * (1f - mound), 0f, i == 0 || i == _slices.Count - 1 ? 0f : there));
                    _uv.Add(new Vector2(0f, now + 100f));
                    _ages.Add(Vector2.one);
                }

                if (i == 0 || s.Passed - _slices[i - 1].Passed > 0.7f) continue;
                for (var k = 0; k + 1 < wide; k++)
                {
                    int a = (i - 1) * wide + k, b = a + 1, c = a + wide, d = c + 1;
                    _faces.Add(a); _faces.Add(c); _faces.Add(d);
                    _faces.Add(a); _faces.Add(d); _faces.Add(b);
                }
            }

            Fill(_furrow, _furrowView, true);
            if (_slices.Count > real)
            {
                _floors.RemoveRange(real * wide, (_slices.Count - real) * wide);
                _slices.RemoveRange(real, _slices.Count - real);
            }
        }

        private readonly List<float> _tapers = new List<float>();

        /// <summary>
        /// Every ridge rises from the flat sand and runs out into it. The end of the one still being cut slumps into a slope
        /// once nothing ploughs it any more (<paramref name="settled"/> 0 to 1); cut short it would stand as a wall.
        /// </summary>
        private void Taper(int real, float settled)
        {
            _tapers.Clear();
            var from = 0;
            for (var i = 1; i <= _slices.Count; i++)
            {
                var last = i == _slices.Count;
                if (!last && _slices[i].Passed - _slices[i - 1].Passed <= 0.7f) continue;
                var end = last ? real : i;
                for (var j = from; j < i; j++)
                {
                    var rises = Mathf.SmoothStep(0f, 1f, (j - from) / 4f);
                    var runs = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((end - 1 - j) / 6f));
                    _tapers.Add(rises * (last ? Mathf.Lerp(1f, runs, settled) : runs));
                }

                from = i;
            }
        }

        // ---------------------------------------------------------------- the paws

        /// <summary>Points on each side of the sheet a print is drawn on, and how far it reaches (m, for a paw of size one). The shape is of SandHeap.shader.</summary>
        private const int Weave = 7;
        private const float PawReach = 0.86f;
        private Vector3[] _printPoints;
        private Color[] _printColors;
        private Vector2[] _printUv;
        private Vector4[] _printPaws;

        private void Press(Vector3 at, float yaw, float size)
        {
            const int each = Weave * Weave;
            if (_printPoints == null)
            {
                _printPoints = new Vector3[each * MostPrints];
                _printColors = new Color[each * MostPrints];
                _printUv = new Vector2[each * MostPrints];
                _printPaws = new Vector4[each * MostPrints];
                var faces = new int[MostPrints * (Weave - 1) * (Weave - 1) * 6];
                var n = 0;
                for (var m = 0; m < MostPrints; m++)
                    for (var z = 0; z + 1 < Weave; z++)
                        for (var x = 0; x + 1 < Weave; x++)
                        {
                            int i = m * each + z * Weave + x, j = i + Weave;
                            faces[n++] = i; faces[n++] = j; faces[n++] = j + 1;
                            faces[n++] = i; faces[n++] = j + 1; faces[n++] = i + 1;
                        }

                _prints.vertices = _printPoints;
                _prints.triangles = faces;
            }

            var from = (_nextPrint++ % MostPrints) * each;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var heading = 2f + Mathf.Repeat(yaw, 360f) * Mathf.Deg2Rad;
            for (var z = 0; z < Weave; z++)
                for (var x = 0; x < Weave; x++)
                {
                    var on = new Vector2(x / (Weave - 1f) * 2f - 1f, z / (Weave - 1f) * 2f - 1f) * PawReach;
                    var p = at + turn * new Vector3(on.x, 0f, on.y) * size;
                    p.y = Floor(p) + 0.018f;
                    var i = from + z * Weave + x;
                    _printPoints[i] = p;
                    _printColors[i] = Color.black;
                    _printUv[i] = new Vector2(0f, Time.time + PrintStays);
                    _printPaws[i] = new Vector4(PrintFills, heading, on.x, on.y);
                }

            _prints.vertices = _printPoints;
            _prints.colors = _printColors;
            _prints.uv = _printUv;
            _prints.SetUVs(1, _printPaws);
            _prints.RecalculateNormals();
            _prints.bounds = new Bounds(at, Vector3.one * 160f);
            _printView.enabled = true;
            _printed = Time.time;
        }

        // ---------------------------------------------------------------- every frame

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            var now = Time.time;
            _heap.SetFloat(NowId, now);
            var open = false;
            for (var i = 0; i < MostHoles; i++)
            {
                if (!_holeViews[i].enabled) continue;
                if (now > _holeEnds[i]) _holeViews[i].enabled = false;
                else open = true;
            }

            if (_printView.enabled && now - _printed > PrintStays + PrintFills) _printView.enabled = false;
            Furrow(now);
            InTheAir(dt, now);
            if (!open && !_printView.enabled && !_furrowView.enabled && !_airView.enabled && _puffs.Count == 0 && _clods.Count == 0) enabled = false;
        }

        private void InTheAir(float dt, float now)
        {
            _points.Clear();
            _colors.Clear();
            _uv.Clear();
            _ages.Clear();
            _faces.Clear();
            var camera = Camera.main;
            if (camera == null) return;
            for (var i = _clods.Count - 1; i >= 0; i--)
            {
                var s = _clods[i];
                if (s.Still < 0f && dt > 0f)
                {
                    s.Speed.y -= 13f * dt;
                    s.At += s.Speed * dt;
                    s.Turn = Quaternion.Euler(s.Spin * dt) * s.Turn;
                    var floor = s.Speed.y < 0f ? Floor(s.At) : float.MinValue;
                    if (s.At.y < floor + s.Size * 0.5f)
                    {
                        s.At.y = floor + s.Size * 0.5f;
                        // Sand does not bounce: it hops once at most and rolls a little.
                        if (s.Speed.y > -2.2f) s.Still = now;
                        s.Speed = new Vector3(s.Speed.x * 0.42f, -s.Speed.y * 0.16f, s.Speed.z * 0.42f);
                        s.Spin *= 0.5f;
                    }
                }

                var sunk = s.Still < 0f ? 0f : (now - s.Still - Lies) / Sinks;
                if (sunk >= 1f || now - s.Born > 9f)
                {
                    _clods.RemoveAt(i);
                    continue;
                }

                _clods[i] = s;
                Draw(s, Mathf.Max(0f, sunk));
            }

            Vector3 right = camera.transform.right, up = camera.transform.up;
            for (var i = _puffs.Count - 1; i >= 0; i--)
            {
                var p = _puffs[i];
                var age = (now - p.Born) / p.Life;
                if (age >= 1f)
                {
                    _puffs.RemoveAt(i);
                    continue;
                }

                if (age < 0f) continue;
                p.Speed *= Mathf.Exp(-p.Drag * dt);
                p.Speed.y -= p.Fall * dt;
                p.At += p.Speed * dt;
                _puffs[i] = p;
                Draw(p, age, right, up);
            }

            Fill(_air, _airView, false);
        }

        private void Draw(in Puff p, float age, Vector3 right, Vector3 up)
        {
            var size = p.Size * (0.6f + 1.25f * Mathf.Sqrt(age));
            var turn = p.Turn * (0.5f + age);
            // What goes fast is drawn out along its way.
            var flat = Vector3.ProjectOnPlane(p.Speed, Vector3.Cross(right, up));
            var drawn = 1f + Mathf.Clamp(flat.magnitude * 0.07f, 0f, 0.9f);
            Vector3 x, y;
            if (drawn > 1.12f)
            {
                y = flat.normalized;
                x = Vector3.Cross(y, Vector3.Cross(right, up)).normalized;
            }
            else
            {
                x = right * Mathf.Cos(turn) + up * Mathf.Sin(turn);
                y = up * Mathf.Cos(turn) - right * Mathf.Sin(turn);
            }

            x *= size;
            y *= size * 0.9f * drawn;
            var first = _points.Count;
            var tint = p.Tint;
            tint.a = p.Alpha;
            for (var k = 0; k < 4; k++)
            {
                float a = k == 1 || k == 2 ? 1f : -1f, b = k > 1 ? 1f : -1f;
                _points.Add(p.At + x * a + y * b);
                _colors.Add(tint);
                _uv.Add(new Vector2(a, b));
                _ages.Add(new Vector2(p.Seed, age));
            }

            _faces.Add(first); _faces.Add(first + 1); _faces.Add(first + 2);
            _faces.Add(first); _faces.Add(first + 2); _faces.Add(first + 3);
        }

        /// <summary>A clod of damp sand: a lump of twenty faces with rounded tones, no two alike.</summary>
        private static readonly Vector3[] Corners =
        {
            new Vector3(-0.53f, 0.85f, 0f), new Vector3(0.53f, 0.85f, 0f), new Vector3(-0.53f, -0.85f, 0f), new Vector3(0.53f, -0.85f, 0f),
            new Vector3(0f, -0.53f, 0.85f), new Vector3(0f, 0.53f, 0.85f), new Vector3(0f, -0.53f, -0.85f), new Vector3(0f, 0.53f, -0.85f),
            new Vector3(0.85f, 0f, -0.53f), new Vector3(0.85f, 0f, 0.53f), new Vector3(-0.85f, 0f, -0.53f), new Vector3(-0.85f, 0f, 0.53f)
        };

        private static readonly byte[] Sides =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        private void Draw(in Clod s, float sunk)
        {
            var at = s.At + Vector3.down * (s.Size * 1.5f * sunk);
            var first = _points.Count;
            for (var k = 0; k < Corners.Length; k++)
            {
                var way = s.Turn * Corners[k];
                // The size tells one clod from another: it also says where each has its dents.
                var dent = Mathf.Repeat(Mathf.Sin(s.Size * 7919f + k * 12.9898f) * 43.7585f, 1f);
                _points.Add(at + way * (s.Size * (0.62f + 0.52f * dent)));
                var tint = s.Tint * (0.64f + 0.44f * Mathf.Clamp01(way.y * 0.6f + 0.4f) + 0.10f * dent);
                tint.a = 1f;
                _colors.Add(tint);
                _uv.Add(Vector2.zero);
                _ages.Add(new Vector2(0f, -1f));
            }

            foreach (var side in Sides) _faces.Add(first + side);
        }
    }
}
