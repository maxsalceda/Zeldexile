using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The Lapa da Mãe-d'Água, the cave under the northeastern mesa: a painted gallery behind the mouth, a stair of
    /// flowstone down to a hall with a lake and a well of daylight, a balcony over it, the den of two trolls and a
    /// treasure at the end. Rock, light and places come from Tools/Caverna (Resources/World/Lapa/lapa.bytes).
    /// </summary>
    internal sealed class CaveWorld : MonoBehaviour
    {
        internal static CaveWorld Current { get; private set; }

        /// <summary>Height of the pool, in the world.</summary>
        internal float WaterY => _world.Origin.y + _pool;
        /// <summary>The two Trolls da Lapa that keep the fire of the den.</summary>
        internal readonly List<EnemyBrain> Trolls = new List<EnemyBrain>();
        /// <summary>Who keeps their day: the watch at the way in, the fire, the places where they sleep.</summary>
        internal TrollWatch DenWatch { get; private set; }
        /// <summary>The fire of the den, on its floor (world); the trolls sit around it.</summary>
        internal Vector3 DenFire { get; private set; }
        internal TrialChest Chest { get; private set; }

        /// <summary>A block of rock: drawn when it has normals, walked on when it has none.</summary>
        private sealed class Piece
        {
            internal Vector3[] Points, Normals;
            internal Color32[] Colours;
            internal Vector2[] Open;
            internal ushort[] Triangles;
        }

        private RegionWorld _world;
        private readonly List<Piece> _seen = new List<Piece>(), _solid = new List<Piece>();
        private Vector3[] _paintPoints, _paintNormals;
        private Vector2[] _paintPlaces;
        private Color32[] _paintColours;
        private float _pool;
        private int _poolU, _poolV;
        private Vector2[] _poolAt;
        private float[] _poolDepth;
        private readonly List<(Vector3 at, Vector3 wall)> _torches = new List<(Vector3, Vector3)>();
        private Vector3 _hearth;
        private readonly List<(Vector3 at, Vector3 up, float size)> _crystals = new List<(Vector3, Vector3, float)>();
        private readonly List<Vector4> _drips = new List<Vector4>();
        private int _nx, _ny, _nz;
        private Vector3 _probeAt;
        private float _probeStep;
        private Color32[] _probes, _carried;
        /// <summary>How many cells into the rock the light of the air is carried, and how far under the hill a cell has to lie to take it (metres).</summary>
        private const int CarryRings = 2;
        private const float CarryDepth = 3f;

        /// <summary>Reads the cave and opens its mouths in the ground. Before the terrain is built.</summary>
        internal static CaveWorld Open(RegionWorld world, Transform root)
        {
            if (world.Data.id != LapaSite.Region) return null;
            Current = null;
            var data = Resources.Load<TextAsset>("World/Lapa/lapa");
            if (data == null)
            {
                Debug.LogError("Exzel: falta a caverna (python Tools/Caverna/lapa.py).");
                return null;
            }

            var cave = new GameObject(LapaSite.Name).AddComponent<CaveWorld>();
            cave.transform.SetParent(root, false);
            cave.transform.position = world.Origin;
            cave._world = world;
            cave.Read(new Reader(data.bytes));
            Resources.UnloadAsset(data);
            cave.Pave();
            return Current = cave;
        }

        /// <summary>Old flagstones from the end of the trail to the mouth.</summary>
        private void Pave()
        {
            var craft = new CampCraft(null, Vector3.zero, 733);
            craft.Flagstones(new[] { new Vector2(884.3f, 828.6f), new Vector2(885.4f, 833.6f), new Vector2(885f, 839.6f) }, 1.45f, (u, v) => _world.WorldAt(u, v, 0f).y - _world.Origin.y);
            Show("Lajes da entrada", RegionAssets.Own(gameObject, StylizedTree.Finish(craft.Solid, "Lajes da entrada")), Wood());
        }

        private sealed class Reader
        {
            private readonly byte[] _b;
            private int _at;
            internal Reader(byte[] bytes) => _b = bytes;
            internal int Int() { _at += 4; return BitConverter.ToInt32(_b, _at - 4); }
            internal float Float() { _at += 4; return BitConverter.ToSingle(_b, _at - 4); }
            internal Vector3 Point() => new Vector3(Float(), Float(), Float());
            internal Vector3 Small() { _at += 3; return new Vector3((sbyte)_b[_at - 3], (sbyte)_b[_at - 2], (sbyte)_b[_at - 1]).normalized; }
            internal byte Byte() => _b[_at++];
            internal Color32 Colour() { _at += 4; return new Color32(_b[_at - 4], _b[_at - 3], _b[_at - 2], _b[_at - 1]); }
            internal ushort[] Shorts(int count)
            {
                var list = new ushort[count];
                Buffer.BlockCopy(_b, _at, list, 0, count * 2);
                _at += count * 2;
                return list;
            }

            internal T[] Many<T>(int count, Func<T> one)
            {
                var list = new T[count];
                for (var i = 0; i < count; i++) list[i] = one();
                return list;
            }
        }

        private void Read(Reader r)
        {
            if (r.Int() != 3) throw new InvalidOperationException("lapa.bytes de outra versão");
            for (var n = r.Int(); n > 0; n--)
            {
                var i = r.Int();
                _world.Field.Cut(i, r.Int());
            }

            for (var n = r.Int(); n > 0; n--)
            {
                int i = r.Int(), j = r.Int(), half = r.Int(), corners = r.Int(), indices = r.Int();
                _world.Field.Keep(i, j, new HeightField.Remnant { Half = half, Weights = r.Many(corners * 3, r.Float), Triangles = r.Shorts(indices) });
            }

            foreach (var list in new[] { _seen, _solid })
                for (var n = r.Int(); n > 0; n--)
                {
                    int count = r.Int(), indices = r.Int();
                    var piece = new Piece { Points = r.Many(count, r.Point) };
                    if (list == _seen)
                    {
                        piece.Normals = r.Many(count, r.Small);
                        piece.Colours = r.Many(count, r.Colour);
                        piece.Open = r.Many(count, () => new Vector2(r.Byte() / 255f, 0f));
                    }

                    piece.Triangles = r.Shorts(indices);
                    list.Add(piece);
                }

            var drawn = r.Int();
            _paintPoints = r.Many(drawn, r.Point);
            _paintNormals = r.Many(drawn, r.Point);
            _paintPlaces = r.Many(drawn, () => new Vector2(r.Float(), r.Float()));
            _paintColours = r.Many(drawn, r.Colour);

            _pool = r.Float();
            _poolU = r.Int();
            _poolV = r.Int();
            _poolAt = r.Many(_poolU * _poolV, () => new Vector2(r.Float(), r.Float()));
            _poolDepth = r.Many(_poolU * _poolV, r.Float);
            for (var n = r.Int(); n > 0; n--)
            {
                var at = r.Point();
                _torches.Add((at, r.Point()));
            }

            for (var n = r.Int(); n > 0; n--) _hearth = r.Point();
            for (var n = r.Int(); n > 0; n--)
            {
                var at = r.Point();
                var up = r.Point();
                _crystals.Add((at, up, r.Float()));
            }

            for (var n = r.Int(); n > 0; n--) _drips.Add(new Vector4(r.Float(), r.Float(), r.Float(), r.Float()));
            _nx = r.Int();
            _ny = r.Int();
            _nz = r.Int();
            _probeAt = r.Point();
            _probeStep = r.Float();
            _probes = r.Many(_nx * _ny * _nz, r.Colour);
        }

        // ---------------------------------------------------------------- light and air

        private Color32 Probe(int x, int y, int z) =>
            x < 0 || y < 0 || z < 0 || x >= _nx || y >= _ny || z >= _nz ? default : _probes[(x * _ny + y) * _nz + z];

        /// <summary>Baked light over the air of the cave: r day, g torches, b crystals (square roots), a how much air there is.</summary>
        private Vector4 LightAt(Vector3 local)
        {
            var p = (local - _probeAt) / _probeStep;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            var sum = Vector4.zero;
            for (var k = 0; k < 8; k++)
            {
                int dx = k & 1, dy = k >> 1 & 1, dz = k >> 2;
                var c = (Vector4)(Color)Probe(x + dx, y + dy, z + dz);
                sum += c * ((dx == 1 ? p.x - x : 1f - p.x + x) * (dy == 1 ? p.y - y : 1f - p.y + y) * (dz == 1 ? p.z - z : 1f - p.z + z));
            }
            return sum;
        }

        /// <summary>Open air under the hill, at a world point.</summary>
        internal bool Air(Vector3 world)
        {
            var p = world - _world.Origin;
            if (p.z < LapaSite.MouthV - 5f || !new Bounds(new Vector3(870f, 30f, 878f), new Vector3(84f, 100f, 92f)).Contains(p)) return false;
            if (p.y > 40f) return new Vector2(p.x - LapaSite.WellU, p.z - LapaSite.WellV).magnitude < 3f;
            return LightAt(p).w > 0.42f;
        }

        /// <summary>
        /// How far under the rock the shaders take a world point to be: 0 under the sky, 1 where only the cave fills the
        /// shade of whoever stands there (the same reading, cell by cell, that Atmosphere.cginc makes of the grid).
        /// </summary>
        internal float Shelter(Vector3 world)
        {
            if (_carried == null) return 0f;
            var p = (world - _world.Origin - _probeAt) / _probeStep;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            var air = 0f;
            for (var k = 0; k < 8; k++)
            {
                int dx = k & 1, dy = k >> 1 & 1, dz = k >> 2;
                var cell = _carried[(Mathf.Clamp(x + dx, 0, _nx - 1) * _ny + Mathf.Clamp(y + dy, 0, _ny - 1)) * _nz + Mathf.Clamp(z + dz, 0, _nz - 1)];
                air += cell.a / 255f * ((dx == 1 ? p.x - x : 1f - p.x + x) * (dy == 1 ? p.y - y : 1f - p.y + y) * (dz == 1 ? p.z - z : 1f - p.z + z));
            }

            var t = Mathf.Clamp01((air - 0.08f) / 0.47f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// The baked light of the air at a world point, each part on its own (x day, y fires, z crystals), as the shaders
        /// read it for a body. Only meaningful where <see cref="Shelter"/> is above zero.
        /// </summary>
        internal Vector3 Baked(Vector3 world)
        {
            var p = (world - _world.Origin - _probeAt) / _probeStep;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            var sum = Vector4.zero;
            for (var k = 0; k < 8; k++)
            {
                int dx = k & 1, dy = k >> 1 & 1, dz = k >> 2;
                var cell = _carried[(Mathf.Clamp(x + dx, 0, _nx - 1) * _ny + Mathf.Clamp(y + dy, 0, _ny - 1)) * _nz + Mathf.Clamp(z + dz, 0, _nz - 1)];
                sum += (Vector4)(Color)cell * ((dx == 1 ? p.x - x : 1f - p.x + x) * (dy == 1 ? p.y - y : 1f - p.y + y) * (dz == 1 ? p.z - z : 1f - p.z + z));
            }

            var air = Mathf.Max(sum.w, 0.05f);
            float day = sum.x / air, torch = sum.y / air, crystal = sum.z / air;
            return new Vector3(day * day, torch * torch, crystal * crystal);
        }

        /// <summary>What the sky gives through the mouths and the well at this hour.</summary>
        private static Vector3 Sky()
        {
            var ambient = Shader.GetGlobalVector(AmbientId);
            var sky = (ambient.w > 0f ? new Vector3(ambient.x, ambient.y, ambient.z) : Vector3.one) * Mathf.Lerp(0.42f, 1f, Shader.GetGlobalVector(SunId).w);
            return Vector3.Scale(sky, new Vector3(0.72f, 0.79f, 0.94f));
        }

        /// <summary>
        /// The color of the light the cave gives a body at a world point, composed from the grid as Atmosphere.cginc does
        /// (ZxCaveGlow, without the flicker of the flames). Only meaningful where <see cref="Shelter"/> is above zero.
        /// </summary>
        internal Color Glow(Vector3 world)
        {
            if (_carried == null) return Color.black;
            var baked = Baked(world);
            var light = Sky() * (baked.x * Mathf.Lerp(1.62f, 1f, baked.x)) + new Vector3(1.30f, 0.86f, 0.50f) * (baked.y * 2f * 0.93f)
                + new Vector3(0.24f, 0.80f, 1.02f) * baked.z + new Vector3(0.034f, 0.041f, 0.055f);
            light *= 1.12f;
            return new Color(light.x, light.y, light.z, 1f);
        }

        /// <summary>How far to each side the light is compared to find where it falls from (m).</summary>
        private const float LeanReach = 1.2f;

        /// <summary>
        /// Where the light falls from on a body at a world point: one way for the fires, another for the crystals, the
        /// mouths and the well. The baked light has no direction of its own: it falls from where the air grows brighter,
        /// and what is not fire also a little from above. The length says how much comes from that side: 0 when it comes
        /// from all round, 1 when all of it does.
        /// </summary>
        internal void Lean(Vector3 world, out Vector3 fires, out Vector3 rest)
        {
            fires = rest = Vector3.zero;
            if (_carried == null) return;
            var sky = Vector3.Dot(Sky(), new Vector3(0.30f, 0.59f, 0.11f));
            float burning = 0f, shining = 0f;
            for (var axis = 0; axis < 3; axis++)
            {
                var step = Vector3.zero;
                step[axis] = LeanReach;
                Vector3 ahead = Baked(world + step), behind = Baked(world - step);
                float cold = ahead.x * sky + ahead.z * 0.66f, back = behind.x * sky + behind.z * 0.66f;
                fires[axis] = ahead.y - behind.y;
                rest[axis] = cold - back;
                burning += ahead.y + behind.y;
                shining += cold + back;
            }

            fires = Sided(fires * (6f / Mathf.Max(burning, 0.006f)));
            rest = Sided(rest * (6f / Mathf.Max(shining, 0.006f)) + Vector3.up * 0.22f);
        }

        /// <summary>Eight metres from a flame, or nearer, all its light comes from one side.</summary>
        private static Vector3 Sided(Vector3 grows)
        {
            var much = grows.magnitude;
            return much < 0.0001f ? Vector3.zero : grows * (Mathf.Clamp01(much / 0.7f) / much);
        }

        private static readonly int AmbientId = Shader.PropertyToID("_ZxAmbient");

        /// <summary>The floor under a world point of the cave.</summary>
        internal float FloorY(Vector3 world, float above = 2.2f)
        {
            foreach (var body in _walls)
                if (body.Raycast(new Ray(world + Vector3.up * above, Vector3.down), out var hit, above + 14f)) world.y = Mathf.Max(hit.point.y, world.y - 14f);
            return world.y;
        }

        private readonly List<Collider> _walls = new List<Collider>();
        private readonly List<Renderer> _deep = new List<Renderer>(), _porch = new List<Renderer>();

        // ---------------------------------------------------------------- building

        internal void Build()
        {
            var rock = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Cave")) { name = "Rocha da lapa" });
            rock.SetFloat("_Water", WaterY);
            foreach (var piece in _seen)
            {
                var mesh = RegionAssets.Own(gameObject, new Mesh { name = "Rocha da lapa", vertices = piece.Points, normals = piece.Normals, colors32 = piece.Colours, uv = piece.Open });
                if (Turf(piece) is List<Vector4> turf)
                {
                    mesh.normals = piece.Normals;
                    mesh.SetUVs(1, turf);
                }

                mesh.SetTriangles(piece.Triangles, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                // Only the gallery and the lips can be seen from outside; the rest sleeps until someone comes near.
                var outer = mesh.bounds.min.z < 866f || mesh.bounds.max.y > 50f;
                var renderer = Show("Rocha", mesh, rock);
                if (outer) renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
                (outer ? _porch : _deep).Add(renderer);
            }

            foreach (var piece in _solid)
            {
                var go = new GameObject("Salões");
                go.transform.SetParent(transform, false);
                var mesh = RegionAssets.Own(gameObject, new Mesh { name = "Salões", vertices = piece.Points });
                mesh.SetTriangles(piece.Triangles, 0);
                var body = go.AddComponent<MeshCollider>();
                body.sharedMesh = mesh;
                _walls.Add(body);
            }

            var ochre = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/CavePaint")) { name = "Pinturas rupestres" });
            ochre.mainTexture = Resources.Load<Texture2D>("World/Lapa/pinturas");
            var paint = RegionAssets.Own(gameObject, new Mesh { name = "Pinturas", vertices = _paintPoints, normals = _paintNormals, uv = _paintPlaces, colors32 = _paintColours });
            var order = new int[_paintPoints.Length];
            for (var k = 0; k < order.Length; k++) order[k] = k;
            paint.SetTriangles(order, 0);
            _deep.Add(Show("Pinturas rupestres", paint, ochre));
            _paintPoints = _paintNormals = null;
            Lights();
            Pool();
            Torches();
            Crystals();
            _seen.Clear();
            _solid.Clear();
        }

        /// <summary>The grass of the hill over the lips of the cave: its colour, and how much of it grows on each point.
        /// Its light follows the ground beside it. Null for a block with no part in the open air.</summary>
        private List<Vector4> Turf(Piece piece)
        {
            if (Array.TrueForAll(piece.Open, o => o.x <= 0f)) return null;
            var list = new List<Vector4>(piece.Points.Length);
            for (var k = 0; k < piece.Points.Length; k++)
            {
                var p = piece.Points[k];
                var n = piece.Normals[k];
                var over = p.y - _world.Field.Height(p.x, p.z);
                var cover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 0.84f, n.y)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.16f, 0.80f, over));
                if (piece.Open[k].x <= 0f || cover <= 0f)
                {
                    list.Add(Vector4.zero);
                    continue;
                }

                var (colour, normal) = RegionTerrainBuilder.Turf(_world.Field, p.x, p.z);
                if (colour.a <= 0f) cover = 0f;
                list.Add(new Vector4(colour.r, colour.g, colour.b, cover));
                piece.Normals[k] = Vector3.Lerp(n, normal, cover * 0.75f).normalized;
            }

            return list;
        }

        /// <summary>Call once the hero and the scenery exist: who lives here and what they guard.</summary>
        internal void Populate()
        {
            Den();
            Treasure();
            gameObject.AddComponent<CaveDrips>().Setup(this, _drips, _world.Origin);
            var echo = gameObject.AddComponent<AudioReverbZone>();
            echo.reverbPreset = AudioReverbPreset.Cave;
            // Heard whole wherever the camera stands inside; Update turns it off outside.
            echo.minDistance = 4000f;
            echo.maxDistance = 4001f;
            echo.enabled = false;
            _echo = echo;
        }

        private AudioReverbZone _echo;

        private MeshRenderer Show(string label, Mesh mesh, Material material, bool shadow = false)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!shadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private void Lights()
        {
            // Cells over the hill or in front of the mouth belong to the open air.
            var tops = new float[_nx * _nz];
            for (var x = 0; x < _nx; x++)
            for (var z = 0; z < _nz; z++)
            {
                float u = _probeAt.x + x * _probeStep, v = _probeAt.z + z * _probeStep, top = _world.Field.Height(u, v);
                tops[x * _nz + z] = v < LapaSite.MouthV + 3f ? float.MinValue : top;
                for (var y = 0; y < _ny; y++)
                    if (_probeAt.y + y * _probeStep > top - 0.6f || v < LapaSite.MouthV + 3f) _probes[(x * _ny + y) * _nz + z] = default;
            }

            // The rock keeps the grid as it was baked: its light falls from where the air grows brighter.
            Shader.SetGlobalTexture("_ZxCaveBare", Volume("Luz da lapa (só o ar)", _probes));
            // Whoever stands in the cave reads it carried into the rock around. The empty cells of the rock used to pull a
            // body by a wall, or its feet on the floor, half way out under the sky: shade filled by the night or by the
            // noon in the middle of the hill, beside rock lit by the torches.
            _carried = Carried(tops);
            Shader.SetGlobalTexture("_ZxCaveLight", Volume("Luz da lapa", _carried));
            var corner = _world.Origin + _probeAt - Vector3.one * (_probeStep * 0.5f);
            Shader.SetGlobalVector("_ZxCaveMin", new Vector4(corner.x, corner.y, corner.z, 1f));
            Shader.SetGlobalVector("_ZxCaveSize", new Vector4(_nx, _ny, _nz, 0f) * _probeStep);
            var from = new Vector3(829f, 8f, LapaSite.MouthV + 2f);
            var to = new Vector3(910f, 41f, 921f);
            Indoors.Add(_room = new Indoors.Room
            {
                Floor = _world.Origin + new Vector3((from.x + to.x) * 0.5f, from.y, (from.z + to.z) * 0.5f),
                Half = new Vector3((to.x - from.x) * 0.5f, to.y - from.y, (to.z - from.z) * 0.5f),
                Cave = true
            });
        }

        private Indoors.Room _room;

        private Texture3D Volume(string name, Color32[] cells)
        {
            var volume = RegionAssets.Own(gameObject, new Texture3D(_nx, _ny, _nz, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear });
            var texels = new Color32[cells.Length];
            for (var x = 0; x < _nx; x++)
            for (var y = 0; y < _ny; y++)
            for (var z = 0; z < _nz; z++)
                texels[(z * _ny + y) * _nx + x] = cells[(x * _ny + y) * _nz + z];
            volume.SetPixels32(texels);
            volume.Apply(false, true);
            return volume;
        }

        /// <summary>
        /// The grid with the light of the air carried into the rock beside it, ring by ring: each cell of rock takes what
        /// the lit cells around it say. Only rock well under the hill takes it, so that nothing of the cave reaches the
        /// ground above or the cliff in front of the mouth.
        /// </summary>
        private Color32[] Carried(float[] tops)
        {
            var cells = (Color32[])_probes.Clone();
            for (var ring = 0; ring < CarryRings; ring++)
            {
                var from = (Color32[])cells.Clone();
                for (var x = 0; x < _nx; x++)
                for (var z = 0; z < _nz; z++)
                {
                    // The lowest ground over this column and the ones around it: a cell reaches as far as they do.
                    var roof = float.MaxValue;
                    for (var i = Mathf.Max(0, x - 1); i <= Mathf.Min(_nx - 1, x + 1); i++)
                    for (var l = Mathf.Max(0, z - 1); l <= Mathf.Min(_nz - 1, z + 1); l++)
                        roof = Mathf.Min(roof, tops[i * _nz + l]);
                    for (var y = 0; y < _ny; y++)
                    {
                        var k = (x * _ny + y) * _nz + z;
                        if (from[k].a != 0 || _probeAt.y + y * _probeStep > roof - CarryDepth) continue;
                        int r = 0, g = 0, b = 0, lit = 0;
                        for (var d = 0; d < 27; d++)
                        {
                            int i = x + d % 3 - 1, j = y + d / 3 % 3 - 1, l = z + d / 9 - 1;
                            if (i < 0 || j < 0 || l < 0 || i >= _nx || j >= _ny || l >= _nz) continue;
                            var near = from[(i * _ny + j) * _nz + l];
                            if (near.a == 0) continue;
                            r += near.r;
                            g += near.g;
                            b += near.b;
                            lit++;
                        }

                        if (lit > 0) cells[k] = new Color32((byte)(r / lit), (byte)(g / lit), (byte)(b / lit), 255);
                    }
                }
            }

            return cells;
        }

        private void Pool()
        {
            var points = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            var bounds = new Bounds();
            for (var i = 0; i < _poolU; i++)
            for (var j = 0; j < _poolV; j++)
            {
                var k = i * _poolV + j;
                var at = new Vector3(_poolAt[k].x, _pool, _poolAt[k].y);
                var light = LightAt(at + Vector3.up * 1.4f);
                var air = Mathf.Max(0.2f, light.w);
                light /= air;
                points.Add(at);
                colours.Add(new Color(Mathf.Clamp01(_poolDepth[k] / 6f), Mathf.Clamp01(light.x * light.x * 2.2f), Mathf.Clamp01(light.y * light.y * 0.9f + light.z * light.z * 1.3f), 1f));
                if (_poolDepth[k] <= 0f) continue;
                if (bounds.size == Vector3.zero) bounds = new Bounds(at, Vector3.one * 0.01f);
                bounds.Encapsulate(at);
            }

            for (var i = 0; i + 1 < _poolU; i++)
            for (var j = 0; j + 1 < _poolV; j++)
            {
                int a = i * _poolV + j, b = a + 1, c = a + _poolV + 1, d = a + _poolV;
                if (Mathf.Max(Mathf.Max(_poolDepth[a], _poolDepth[b]), Mathf.Max(_poolDepth[c], _poolDepth[d])) <= 0f) continue;
                triangles.AddRange(new[] { a, b, c, a, c, d });
            }

            var mesh = RegionAssets.Own(gameObject, new Mesh { name = "Lago da lapa" });
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            _deep.Add(Show("Lago da lapa", mesh, RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/CavePool")) { name = "Água da lapa" })));
            var water = new GameObject("Água da lapa");
            water.transform.SetParent(transform, false);
            var box = water.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(bounds.center.x, _pool - 3.5f, bounds.center.z);
            box.size = new Vector3(bounds.size.x + 0.8f, 7f, bounds.size.z + 0.8f);
            water.AddComponent<WaterVolume>();

            // Daylight stands in the well like a column.
            var beam = new List<Vector3>();
            var beamNormals = new List<Vector3>();
            var beamColours = new List<Color>();
            var beamTriangles = new List<int>();
            for (var ring = 0; ring < 3; ring++)
            {
                var wide = 1.1f + ring * 1.25f;
                var first = beam.Count;
                const int sides = 28;
                float[] heights = { 0f, 4f, 11f, 19f, 27f };
                float[] strength = { 0f, 0.42f, 0.75f, 0.85f, 0f };
                for (var h = 0; h < heights.Length; h++)
                for (var s = 0; s <= sides; s++)
                {
                    var a = s * Mathf.PI * 2f / sides;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    beam.Add(dir * (wide * Mathf.Lerp(1.28f, 0.92f, heights[h] / 27f)) + Vector3.up * heights[h]);
                    beamNormals.Add(dir);
                    beamColours.Add(new Color(1f, 1f, 1f, strength[h] * (0.62f - ring * 0.14f)));
                    if (s == 0 || h == 0) continue;
                    var q = first + h * (sides + 1) + s;
                    beamTriangles.AddRange(new[] { q, q - 1, q - sides - 2, q, q - sides - 2, q - sides - 1 });
                }
            }

            var shaft = RegionAssets.Own(gameObject, new Mesh { name = "Facho do poço" });
            shaft.SetVertices(beam);
            shaft.SetNormals(beamNormals);
            shaft.SetColors(beamColours);
            shaft.SetTriangles(beamTriangles, 0);
            shaft.RecalculateBounds();
            _beam = Show("Facho do poço", shaft, RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/CaveBeam")) { name = "Luz do poço" })).transform;
            _beam.localPosition = new Vector3(LapaSite.WellU, _pool, LapaSite.WellV);
            _deep.Add(_beam.GetComponent<Renderer>());
        }

        private Transform _beam;

        private void Torches()
        {
            var owner = new GameObject("Tochas").transform;
            owner.SetParent(transform, false);
            _air = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/CampAir")) { name = "Halo das tochas" });
            var craft = new CampCraft(null, Vector3.zero, 401);
            foreach (var (at, wall) in _torches)
            {
                craft.WallTorch(at, wall);
                var light = new GameObject("Tocha").AddComponent<Light>();
                light.transform.SetParent(owner, false);
                light.transform.localPosition = at + wall * 0.34f + Vector3.up * 0.50f;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.62f, 0.27f);
                light.range = 9f;
                light.intensity = 1.3f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                _lights.Add(light);
            }

            _deep.Add(Show("Tochas de parede", RegionAssets.Own(gameObject, StylizedTree.Finish(craft.Solid, "Tochas")), Wood()));
            _porch.Add(Show("Chamas", RegionAssets.Own(gameObject, StylizedTree.Finish(craft.Flames, "Chamas")), FireLook.Flames));
            _porch.Add(Show("Halos", RegionAssets.Own(gameObject, StylizedTree.Finish(craft.Halos, "Halos")), _air));
        }

        private Material _wood, _air;

        private Material Wood()
        {
            if (_wood != null) return _wood;
            _wood = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Camp")) { name = "Madeira e brasa da lapa" });
            _wood.SetFloat("_Hearth", 0f);
            return _wood;
        }

        private readonly List<Light> _lights = new List<Light>();

        private void Crystals()
        {
            var tints = new[] { new Color(0.28f, 0.86f, 1f), new Color(0.45f, 0.72f, 1f), new Color(0.30f, 1f, 0.82f) };
            var shader = Shader.Find("Zeldexile/Quartz");
            var materials = new Material[tints.Length];
            for (var i = 0; i < tints.Length; i++)
            {
                materials[i] = RegionAssets.Own(gameObject, new Material(shader) { name = "Cristal da lapa" });
                materials[i].SetColor("_Tint", tints[i]);
                materials[i].SetFloat("_Dry", 1f);
            }

            var meshes = new[] { RegionAssets.Own(gameObject, Underwater.WaterPlants.Quartz(0)), RegionAssets.Own(gameObject, Underwater.WaterPlants.Quartz(1)) };
            for (var i = 0; i < _crystals.Count; i++)
            {
                var (at, up, size) = _crystals[i];
                var gem = Show("Cristais da lapa", meshes[i % 2], materials[i % 3]);
                gem.transform.localPosition = at - up * (0.24f * size);
                gem.transform.localRotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, i * 73f, 0f);
                gem.transform.localScale = Vector3.one * (size * 0.72f);
                _deep.Add(gem);
            }
        }

        // ---------------------------------------------------------------- who lives here

        private void Den()
        {
            if (_world.Player == null) return;
            var fire = new GameObject("Fogueira da toca").transform;
            fire.SetParent(transform, false);
            fire.localPosition = _hearth;
            var middle = fire.position;
            middle.y = FloorY(middle);
            fire.position = middle;
            // No daylight reaches the den: its fire is the only light there, at any hour.
            CampfireLook.Build(fire, null, null, p => FloorY(middle + new Vector3(p.x, 0f, p.z)) - middle.y, true);
            var ring = fire.gameObject.AddComponent<CapsuleCollider>();
            ring.radius = TrollWatch.HearthStones;
            ring.height = 1.2f;
            ring.center = Vector3.up * 0.2f;
            foreach (var renderer in fire.GetComponentsInChildren<Renderer>()) _deep.Add(renderer);
            DenFire = middle;
            CaveBody.Light(middle);
            CaveBody.Attach(_world.Player.GetComponentInChildren<CharacterRig>(true));

            // Two trolls keep the den. The corridor opens at about 120 degrees from the fire (0 is north, clockwise).
            // Every place below was measured in the rock of lapa.bytes for a body 0.85 m wide: level floor, headroom,
            // the ways between them free, and nothing but floor where a body killed in its sleep falls back.
            Vector3 Place(float angle, float radius)
            {
                var a = angle * Mathf.Deg2Rad;
                var at = middle + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
                at.y = FloorY(at);
                return at;
            }

            // By day one keeps watch where the corridor comes in, looking down it, and the other keeps the fire; they
            // change places from time to time. North of the fire the floor climbs under a ceiling too low for them,
            // and at 60 degrees a pillar stands 3 m away.
            DenWatch = TrollWatch.Keep(transform, middle, Place(120f, 6.5f), Place(121f, 14f), p => FloorY(p));
            void Spawn(float angle, float radius, float turned, int which, Vector3 byFire)
            {
                var at = Place(angle, radius) + Vector3.up * 0.05f;
                var troll = TrollDen.Spawn(transform, at, angle + 180f + turned, _world.Player.transform, _world.Player.World.Promote(EnemyTier.Red), which);
                if (troll == null) return;
                troll.Group = 40;
                Trolls.Add(troll);
                DenWatch.Add(troll, byFire);
            }

            // They sleep sitting south and south-west of the fire, facing it: the first in profile to whoever comes in,
            // the second (the left-handed one) turned a little towards the way in, so the fire lights both faces.
            // By the fire each stands as far from it as its club is long, so that the point of it reaches the embers, on a
            // side where no leg of the tripod is in the way and the floor is as low as the fire (north of it the floor is
            // half a metre higher, and from there a club only reaches the pot). The second has its place a step from its bed.
            Spawn(165f, 2.6f, 0f, 0, Place(150f, 2.25f));
            Spawn(240f, 2.4f, 20f, 1, Place(240f, 2.16f));
            var sparks = fire.Find("Fagulhas");
            DenWatch.Embers = sparks != null ? sparks.GetComponent<ParticleSystem>() : null;
            if (DenWatch.Embers == null) return;
            // Room for the ones that fly when they stir it.
            var most = DenWatch.Embers.main;
            most.maxParticles = 80;
        }

        private void Treasure()
        {
            // At the end of the eastern alcove, facing whoever comes from the lake.
            var at = _world.Origin + new Vector3(900.4f, 17f, 905f);
            at.y = FloorY(at);
            Chest = TrialChest.Place(transform, at, WorldCoords.EngineYaw(111.5f), LapaSite.Name, WeaponClass.TwoHanded, 3, "safira", true);
        }

        // ---------------------------------------------------------------- every frame

        private bool _awake = true;

        /// <summary>Someone is near enough to see it.</summary>
        internal bool IsAwake => _awake;

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            var away = Mathf.Max(0f, new Bounds(_room.Floor + Vector3.up * 18f, new Vector3(82f, 62f, 80f)).SqrDistance(eye));
            var near = away < 60f * 60f;
            if (near != _awake)
            {
                _awake = near;
                foreach (var renderer in _deep) if (renderer != null) renderer.forceRenderingOff = !near;
                foreach (var renderer in _porch) renderer.shadowCastingMode = !near ? ShadowCastingMode.Off : renderer.sharedMaterial == _wood || renderer.sharedMaterial == _air ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            }

            if (!near)
            {
                foreach (var light in _lights) light.enabled = false;
                _echo.enabled = false;
                return;
            }

            var hero = _world.Player != null ? _world.Player.transform.position : eye;
            _echo.enabled = _room.Depth(eye) > 0f;
            for (var i = 0; i < _lights.Count; i++)
            {
                var light = _lights[i];
                var reach = Mathf.InverseLerp(24f, 14f, Vector3.Distance(light.transform.position, hero));
                light.enabled = reach > 0.01f;
                if (light.enabled) light.intensity = reach * (0.86f + 0.10f * Mathf.Sin(Time.time * 7.3f + i * 2.1f) + 0.07f * Mathf.Sin(Time.time * 12.7f + i));
            }

            // The column leans a little with the sun, as far as the throat of the well lets it.
            Vector3 sun = Shader.GetGlobalVector(SunId);
            var lean = sun.y > 0.05f ? new Vector3(sun.x, Mathf.Max(sun.y, 0.4f) * 5f, sun.z).normalized : Vector3.up;
            _beam.localRotation = Quaternion.Slerp(_beam.localRotation, Quaternion.FromToRotation(Vector3.up, lean), Time.deltaTime);
        }

        private static readonly int SunId = Shader.PropertyToID("_ZxSunDir");

        private void OnDestroy()
        {
            if (Current != this) return;
            Current = null;
            CaveBody.PutOut();
        }
    }

    /// <summary>Water dripping from the ceiling of the cave: a falling bead, its splash, and now and then the sound of it.</summary>
    internal sealed class CaveDrips : MonoBehaviour
    {
        private List<Vector4> _drips;
        private Vector3 _origin;
        private CaveWorld _cave;
        private ParticleSystem _beads;
        private readonly List<(float when, Vector3 at, bool wet)> _falls = new List<(float, Vector3, bool)>();
        private readonly List<AudioSource> _voices = new List<AudioSource>();
        private float _next;
        private int _turn;

        internal void Setup(CaveWorld cave, List<Vector4> drips, Vector3 origin)
        {
            _cave = cave;
            _drips = drips;
            _origin = origin;
            var go = new GameObject("Gotas");
            go.transform.SetParent(transform, false);
            _beads = go.AddComponent<ParticleSystem>();
            _beads.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _beads.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.gravityModifier = 1f;
            var emission = _beads.emission;
            emission.enabled = false;
            var shape = _beads.shape;
            shape.enabled = false;
            var look = go.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            look.renderMode = ParticleSystemRenderMode.Stretch;
            look.velocityScale = 0.018f;
            look.lengthScale = 1.4f;
            look.shadowCastingMode = ShadowCastingMode.Off;
            _beads.Play();

            // A drop in still water: a short falling blip that rings upwards, in three pitches.
            var clips = new AudioClip[3];
            for (var c = 0; c < clips.Length; c++)
            {
                const int rate = 32000;
                var samples = new float[rate / 3];
                var tone = 820f + c * 260f;
                var phase = 0f;
                for (var i = 0; i < samples.Length; i++)
                {
                    var t = (float)i / rate;
                    phase += (tone + 900f * t * (1f + c * 0.3f)) * 2f * Mathf.PI / rate;
                    var ring = Mathf.Sin(phase) * Mathf.Exp(-t * 21f) * Mathf.Clamp01(t * 700f);
                    var tick = Mathf.Sin(phase * 2.7f) * Mathf.Exp(-t * 90f) * 0.35f;
                    samples[i] = (ring + tick) * 0.5f;
                }
                clips[c] = RegionAssets.Own(gameObject, AudioClip.Create("Gota " + c, samples.Length, 1, rate, false));
                clips[c].SetData(samples, 0);
            }

            for (var i = 0; i < 4; i++)
            {
                var voice = new GameObject("Som de gota").AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                voice.clip = clips[i % clips.Length];
                voice.spatialBlend = 1f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 2f;
                voice.maxDistance = 24f;
                _voices.Add(voice);
            }
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null || _drips.Count == 0) return;
            var eye = cam.transform.position;
            if (Time.time >= _next)
            {
                _next = Time.time + 0.09f;
                var d = _drips[_turn = (_turn * 7 + 31) % _drips.Count == _turn ? (_turn + 1) % _drips.Count : (_turn + 37) % _drips.Count];
                var from = _origin + new Vector3(d.x, d.y - 0.05f, d.z);
                if ((from - eye).sqrMagnitude < 26f * 26f)
                {
                    var time = Mathf.Sqrt(2f * Mathf.Max(0.1f, d.y - d.w) / 9.81f);
                    _beads.Emit(new ParticleSystem.EmitParams { position = from, velocity = Vector3.down * 0.05f, startLifetime = time, startSize = 0.030f, startColor = new Color(0.75f, 0.92f, 1f, 0.75f) }, 1);
                    _falls.Add((Time.time + time, _origin + new Vector3(d.x, d.w, d.z), d.w < _cave.WaterY - _origin.y + 0.05f));
                }
            }

            for (var i = _falls.Count - 1; i >= 0; i--)
            {
                if (_falls[i].when > Time.time) continue;
                var (_, at, wet) = _falls[i];
                _falls.RemoveAt(i);
                for (var k = 0; k < (wet ? 4 : 3); k++)
                {
                    var a = k * 2.1f + at.x * 7f;
                    _beads.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + Vector3.up * 0.04f, velocity = new Vector3(Mathf.Cos(a) * 0.45f, 1.0f + 0.3f * k, Mathf.Sin(a) * 0.45f), startLifetime = 0.24f, startSize = 0.022f,
                        startColor = new Color(0.8f, 0.94f, 1f, 0.6f)
                    }, 1);
                }

                var voice = _voices[Mathf.Abs((int)(at.x * 13f)) % _voices.Count];
                if (voice.isPlaying || (at - eye).sqrMagnitude > 22f * 22f) continue;
                voice.transform.position = at;
                voice.volume = (wet ? 0.30f : 0.13f) * (0.7f + 0.3f * Mathf.PerlinNoise(at.x, Time.time));
                voice.Play();
            }
        }
    }
}
