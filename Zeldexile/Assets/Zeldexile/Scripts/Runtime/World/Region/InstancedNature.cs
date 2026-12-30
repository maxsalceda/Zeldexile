using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Draws thousands of nature props with GPU instancing, grouped in square cells so whole cells are culled by
    /// distance and frustum. Near props use the detailed mesh with a contour; far ones the low mesh. Crossing
    /// a limit starts a short dissolve that always finishes, so a still camera never sees a tree half changed.
    /// Small plants stop drawing beyond their own short distance. Nothing here is a GameObject per prop.
    /// Visible cells past the reach of the shadows, and at any distance those of plants that throw none, are joined by
    /// mesh, so a model costs one draw call instead of one per cell.
    /// </summary>
    public sealed class InstancedNature : MonoBehaviour
    {
        /// <summary>A model and how it is drawn.</summary>
        public sealed class Kind
        {
            public string Name;
            public Mesh Near;
            public Mesh Far;
            /// <summary>Optional steps of a tree: between near and far, and past far. The shadows of both close
            /// versions come from the middle one.</summary>
            public Mesh Mid;
            /// <summary>The fullest version of a tree, only for the few that stand within CloseDistance.</summary>
            public Mesh Close;
            public float CloseDistance = 20f;
            public Mesh Horizon;
            public float MidDistance = 45f;
            public float HorizonDistance = 380f;
            /// <summary>Near and middle meshes carry TEXCOORD2 and use the painted leaf and bark textures.</summary>
            public bool Painted;
            /// <summary>Another painting for those meshes (see PaintedWith); null = the common leaves.</summary>
            public Material Paint;
            /// <summary>A material of its own for every version of it (the ancient tree); null = one of the shared ones.</summary>
            public Material Own;
            public bool Outline = true;
            public bool CastShadows = true;
            /// <summary>Beyond this, the far mesh (or nothing, without one).</summary>
            public float LodDistance = 140f;
            public float DrawDistance = 1500f;
            public float OutlineDistance = 90f;
            /// <summary>How much the wind moves it; negative = it grows under water and sways with the current.</summary>
            public float WindStrength = 1f;
            /// <summary>Loose rock: near, it wears the matter of the cliffs.</summary>
            internal bool Stone;
            /// <summary>A modelled stone, with a painting of its own (HewnStone).</summary>
            internal bool Hewn;
        }

        private sealed class Batch
        {
            public Kind Kind;
            public Bounds Bounds;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
            /// <summary>A lamp reaches this cell, so it keeps the point light pass and is never joined.</summary>
            public bool Lit;

            // The version each prop wears in the game's view. Settled: all of them wear this one; -1 = each its own.
            public int Settled = -1;
            public int LastFrame = -10;
            public byte[] Version, Former;
            /// <summary>Tick in which the prop began to change; 0 = it is not changing.</summary>
            public int[] Since;

            public void Remember()
            {
                if (Version == null || Version.Length != Matrices.Count)
                {
                    Version = new byte[Matrices.Count];
                    Former = new byte[Matrices.Count];
                    Since = new int[Matrices.Count];
                }
                if (Settled < 0) return;
                for (var i = 0; i < Version.Length; i++)
                {
                    Version[i] = (byte)Settled;
                    Since[i] = 0;
                }
                Settled = -1;
            }
        }

        /// <summary>
        /// Everything that grows in one square of land. Two regions hold tens of thousands of batches and most are far
        /// away: asked together, a square out of reach costs one test instead of one per model.
        /// </summary>
        private sealed class Plot
        {
            /// <summary>The ones seen from furthest first.</summary>
            public readonly List<Batch> Batches = new List<Batch>();
            public Bounds Bounds;
            public Vector3 Min, Max;
        }

        /// <summary>How the props of a cell reach the screen: on their own, or with the same mesh of other cells.</summary>
        private enum Way { Alone, Far, Near, NearOutlined }

        /// <summary>Everything one mesh draws in a frame, gathered from the visible cells.</summary>
        private sealed class Vista
        {
            public Kind Kind;
            public Mesh Mesh;
            public Step Step;
            public Way Way;
            public MaterialPropertyBlock Band;
            public Bounds Bounds;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
        }

        public const float CellSize = 50f;
        private const int MaxMatrices = 500;

        private readonly List<Kind> _kinds = new List<Kind>();
        private readonly Dictionary<(Kind, int, int), Batch> _lookup = new Dictionary<(Kind, int, int), Batch>();
        private readonly List<Batch> _batches = new List<Batch>();
        private readonly List<Plot> _plots = new List<Plot>();
        private bool _replot;
        private readonly Dictionary<(Group, Way), Vista> _vistas = new Dictionary<(Group, Way), Vista>();
        private readonly List<Vista> _vistaList = new List<Vista>();
        private readonly Plane[] _planes = new Plane[6];
        private Material _outlined;
        private Material _plain;
        private Material _outlinedStill;
        private Material _plainStill;
        private Material _stones;
        private Material _hewn;
        private Material _hewnVista;
        private Material _vista;
        private Material _vistaStill;
        private Material _painted;
        private Material _afloat;

        /// <summary>A bush the hero can wade through: its foot, reach and height (m).</summary>
        public struct Thicket
        {
            public Vector3 Foot;
            public float Radius;
            public float Height;
        }

        private const float ThicketCell = 4f;
        private static readonly List<InstancedNature> _active = new List<InstancedNature>();
        private readonly Dictionary<(int, int), List<Thicket>> _thickets = new Dictionary<(int, int), List<Thicket>>();

        private void OnEnable() => _active.Add(this);
        private void OnDisable() => _active.Remove(this);

        /// <summary>The bush around a standing figure, if any. feet: the ground point below it.</summary>
        public static bool ThicketAt(Vector3 feet, out Thicket found)
        {
            int x = Mathf.FloorToInt(feet.x / ThicketCell), z = Mathf.FloorToInt(feet.z / ThicketCell);
            foreach (var nature in _active)
                for (var i = -1; i <= 1; i++)
                    for (var j = -1; j <= 1; j++)
                    {
                        if (!nature._thickets.TryGetValue((x + i, z + j), out var list)) continue;
                        foreach (var t in list)
                        {
                            float dx = feet.x - t.Foot.x, dz = feet.z - t.Foot.z;
                            if (dx * dx + dz * dz > t.Radius * t.Radius) continue;
                            if (feet.y > t.Foot.y + t.Height * 0.85f || feet.y < t.Foot.y - 1.2f) continue;
                            found = t;
                            return true;
                        }
                    }
            found = default;
            return false;
        }

        /// <summary>The closest bush at least this wide (captures and tests).</summary>
        public bool FindThicket(Vector3 near, float radius, out Thicket found)
        {
            found = default;
            var best = float.MaxValue;
            foreach (var list in _thickets.Values)
                foreach (var t in list)
                {
                    var d = (t.Foot - near).sqrMagnitude;
                    if (t.Radius < radius || d >= best) continue;
                    best = d;
                    found = t;
                }
            return best < float.MaxValue;
        }

        private void AddThicket(Kind kind, Matrix4x4 matrix)
        {
            var size = Vector3.Scale(kind.Near.bounds.size, matrix.lossyScale);
            Vector3 foot = matrix.GetColumn(3);
            var key = (Mathf.FloorToInt(foot.x / ThicketCell), Mathf.FloorToInt(foot.z / ThicketCell));
            if (!_thickets.TryGetValue(key, out var list)) _thickets[key] = list = new List<Thicket>();
            list.Add(new Thicket { Foot = foot, Radius = (size.x + size.z) * 0.25f * 0.92f, Height = size.y });
        }

        public int InstanceCount { get; private set; }
        public int BatchCount { get; private set; }
        /// <summary>Instances and draw calls submitted in the last frame (for the performance report).</summary>
        public int DrawnInstances { get; private set; }
        public int DrawnBatches { get; private set; }

        // Capture-only, scoped to the explicit camera draw in RegionWorld.RenderFor.
        internal event System.Action<Camera, string, Mesh, int> CaptureBatch;

        /// <summary>"-zxsoltos" draws every cell on its own again, to compare both ways in the same build.</summary>
        public static bool JoinFar { get; set; } = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxsoltos") < 0;

        /// <summary>"-zxseco" swaps versions and cuts leaves at once, as before, to compare both ways in the same build.</summary>
        public static bool Abrupt { get; } = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxseco") >= 0;

        private static readonly int WindId = Shader.PropertyToID("_WindStrength");

        private void Awake()
        {
            _outlined = Make("Materials/FolhagemContorno", "Zeldexile/FoliageOutline", 1f);
            _plain = Make("Materials/Folhagem", "Zeldexile/Foliage", 1f);
            _outlinedStill = Make("Materials/FolhagemContorno", "Zeldexile/FoliageOutline", 0f);
            _plainStill = Make("Materials/Folhagem", "Zeldexile/Foliage", 0f);
            _stones = Make("Materials/Folhagem", "Zeldexile/Foliage", 0f);
            if (_stones != null) _stones.EnableKeyword("ZX_STONES");
            _hewn = Make("Materials/Folhagem", "Zeldexile/Foliage", 0f);
            if (_hewn != null)
            {
                _hewn.EnableKeyword("ZX_HEWN");
                _hewn.SetTexture("_HewnTone", Resources.Load<Texture2D>("Textures/pedras_tom"));
                _hewn.SetTexture("_HewnRelief", Resources.Load<Texture2D>("Textures/pedras_relevo"));
            }
            _hewnVista = WithoutLamps(_hewn);
            _vista = WithoutLamps(_plain);
            _vistaStill = WithoutLamps(_plainStill);
            _painted = Painted(_plain);
            _afloat = Make("Materials/Folhagem", "Zeldexile/Foliage", -1f);
            if (_afloat != null) _afloat.SetFloat("_Cull", (float)CullMode.Off);
        }

        private static Material Painted(Material source)
        {
            if (source == null) return null;
            var m = new Material(source);
            m.EnableKeyword("ZX_TREE_TEXTURES");
            // Leaves are single sheets seen from both sides.
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetTexture("_LeafTex", Resources.Load<Texture2D>("Textures/copas"));
            m.SetTexture("_HeartTex", Resources.Load<Texture2D>("Textures/miolo"));
            m.SetTexture("_BarkTex", Resources.Load<Texture2D>("Textures/casca"));
            return m;
        }

        private readonly List<Material> _paints = new List<Material>();

        /// <summary>The material of painted trees with leaves of its own.</summary>
        public Material PaintedWith(string leaves)
        {
            var m = Painted(_plain);
            if (m == null) return null;
            m.SetTexture("_LeafTex", Resources.Load<Texture2D>(leaves));
            if (leaves == ModelledTree.Leaves) ModelledTree.Dress(m);
            _paints.Add(m);
            return m;
        }

        private void OnDestroy()
        {
            static void Release(Material m)
            {
                if (m == null) return;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            foreach (var m in _paints) Release(m);
            Release(_vista);
            Release(_vistaStill);
            Release(_painted);
            Release(_afloat);
            Release(_plain);
            Release(_plainStill);
            Release(_stones);
            Release(_hewn);
            Release(_hewnVista);
            Release(_outlined);
            Release(_outlinedStill);
        }

        /// <summary>Joined cells cover a wide area: without this, one campfire in it would redraw them all.</summary>
        private static Material WithoutLamps(Material source)
        {
            if (source == null) return null;
            var m = new Material(source);
            m.SetShaderPassEnabled("ForwardAdd", false);
            return m;
        }

        private static Material Make(string saved, string shaderName, float wind)
        {
            // Saved materials keep the instanced shader variants in builds (see RegionSceneBuilder).
            var asset = Resources.Load<Material>(saved);
            var shader = Shader.Find(shaderName);
            var m = asset != null ? new Material(asset) : shader != null ? new Material(shader) : null;
            if (m == null) return null;
            m.enableInstancing = true;
            m.SetFloat(WindId, wind);
            return m;
        }

        public Kind AddKind(Kind kind)
        {
            _kinds.Add(kind);
            return kind;
        }

        public void Add(Kind kind, Matrix4x4 matrix, float radius)
        {
            var p = matrix.GetColumn(3);
            var key = (kind, Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
            if (!_lookup.TryGetValue(key, out var batch))
            {
                batch = new Batch { Kind = kind, Bounds = new Bounds(p, Vector3.zero) };
                // Those of the lake are called "lago rocha_...".
                kind.Stone = kind.Name.Contains("rocha_") || kind.Name.Contains("seixo_");
                _lookup[key] = batch;
                _batches.Add(batch);
            }

            if (batch.Matrices.Count % MaxMatrices == 0) BatchCount++;
            batch.Matrices.Add(matrix);
            if (kind.Name.StartsWith("arbusto_", System.StringComparison.Ordinal)) AddThicket(kind, matrix);
            var extent = Vector3.one * radius;
            batch.Bounds.Encapsulate(new Bounds((Vector3)p + Vector3.up * radius, extent * 2f));
            InstanceCount++;
            _replot = true;
        }

        private void Plots()
        {
            if (!_replot) return;
            _replot = false;
            _plots.Clear();
            var found = new Dictionary<(int, int), Plot>();
            foreach (var pair in _lookup)
            {
                var b = pair.Value;
                var key = (pair.Key.Item2, pair.Key.Item3);
                if (!found.TryGetValue(key, out var plot))
                {
                    found[key] = plot = new Plot { Bounds = b.Bounds };
                    _plots.Add(plot);
                }
                plot.Bounds.Encapsulate(b.Bounds);
                plot.Batches.Add(b);
            }
            foreach (var plot in _plots)
            {
                plot.Min = plot.Bounds.min;
                plot.Max = plot.Bounds.max;
                plot.Batches.Sort((a, b) => b.Kind.DrawDistance.CompareTo(a.Kind.DrawDistance));
            }
        }

        private static float SqrDistance(Plot plot, Vector3 eye)
        {
            float x = eye.x < plot.Min.x ? plot.Min.x - eye.x : eye.x > plot.Max.x ? eye.x - plot.Max.x : 0f;
            float y = eye.y < plot.Min.y ? plot.Min.y - eye.y : eye.y > plot.Max.y ? eye.y - plot.Max.y : 0f;
            float z = eye.z < plot.Min.z ? plot.Min.z - eye.z : eye.z > plot.Max.z ? eye.z - plot.Max.z : 0f;
            return x * x + y * y + z * z;
        }

        /// <summary>Cells within reach of a lamp keep its light at any distance. Call after the props are added.</summary>
        public void KeepLit(Vector3 lamp, float range)
        {
            foreach (var b in _batches)
                if (b.Bounds.SqrDistance(lamp) < range * range) b.Lit = true;
        }

        // Update (not LateUpdate) so captures rendered from a coroutine in the same frame include the props.
        private void Update()
        {
            var cam = Camera.main;
            if (cam == null || _plain == null) return;
            Draw(cam, false);
        }

        /// <summary>Props of one version that share the same moment of a change, so one draw call holds them.</summary>
        private sealed class Group
        {
            public readonly MaterialPropertyBlock Band = new MaterialPropertyBlock();
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
        }

        // One version of a model, the stretch it covers and the properties that blend it with its neighbours.
        private sealed class Step
        {
            public Mesh Mesh;
            public float From, To;
            public bool Painted, Near;
            /// <summary>Nothing follows it and it ends in plain sight: small plants thin out towards their limit.</summary>
            public bool Ends;
            public readonly Group Whole = new Group(), Ending = new Group();
            public readonly Group[] Arriving = Groups(), Leaving = Groups();

            private static Group[] Groups()
            {
                var groups = new Group[Slots];
                for (var i = 0; i < Slots; i++) groups[i] = new Group();
                return groups;
            }
        }

        // The last version starts to give way at this share of its reach.
        private static readonly float Change = Abrupt ? 1f : 0.86f;
        // Coming back, the fuller version returns a little later than it left: standing on the line changes nothing.
        private const float Return = 0.95f;
        // A change lasts this long (s), whatever the camera does. Props that start within one tick go together.
        private const float ChangeTime = 0.6f, Tick = 0.1f;
        private const int Slots = 8;
        // A jump this long between frames (m) is a cut: everything is already in its place.
        private const float Cut = 6f;
        private Vector3 _lastEye;
        private static readonly int BandId = Shader.PropertyToID("_ZxLodBand");
        private static readonly int NowId = Shader.PropertyToID("_ZxLodNow");
        private static readonly int EyeId = Shader.PropertyToID("_ZxLodEye");
        private static readonly int ReachId = Shader.PropertyToID("_OutlineReach");
        private static readonly int CoverageId = Shader.PropertyToID("_ZxCoverage");
        private readonly Dictionary<Kind, Step[]> _steps = new Dictionary<Kind, Step[]>();

        private Step[] StepsOf(Kind k)
        {
            if (_steps.TryGetValue(k, out var steps)) return steps;
            var list = new List<Step>();
            var from = 0f;
            void Reach(Mesh mesh, float to, bool near)
            {
                if (mesh == null || to <= from) return;
                list.Add(new Step { Mesh = mesh, From = from, To = to, Near = near, Painted = near && k.Painted });
                from = to;
            }
            var detailed = k.Far == null ? k.DrawDistance : Mathf.Min(k.LodDistance, k.DrawDistance);
            Reach(k.Close, k.CloseDistance, true);
            Reach(k.Near, k.Mid != null ? Mathf.Min(k.MidDistance, detailed) : detailed, true);
            Reach(k.Mid, detailed, true);
            Reach(k.Far, k.Horizon != null ? Mathf.Min(k.HorizonDistance, k.DrawDistance) : k.DrawDistance, false);
            Reach(k.Horizon, k.DrawDistance, false);
            for (var i = 0; i < list.Count; i++)
            {
                var step = list[i];
                // Small plants dissolve at their limit, the rest is lost in the haze.
                step.Ends = i == list.Count - 1 && step.To < 500f;
                var reach = step.Near && k.Outline ? k.OutlineDistance : 0f;
                step.Ending.Band.SetFloat(ReachId, reach);
                step.Ending.Band.SetVector(BandId, new Vector4(0f, 0f, step.To * Change, step.To));
                for (var j = 0; j < Slots; j++)
                    foreach (var group in new[] { step.Arriving[j], step.Leaving[j] })
                    {
                        group.Band.SetFloat(ReachId, reach);
                        // What comes in near the limit is already as thin as the plants around it.
                        if (step.Ends) group.Band.SetVector(BandId, new Vector4(0f, 0f, step.To * Change, step.To));
                    }
            }
            return _steps[k] = list.ToArray();
        }

        private static int VersionAt(Step[] steps, float away)
        {
            var i = 0;
            while (i < steps.Length - 1 && away > steps[i].To) i++;
            return i;
        }

        private static float ShareOf(int since, float now) => Mathf.Clamp01((now - since * Tick) / ChangeTime);

        // Sorts the props of a cell by version. The game's view remembers them from frame to frame and changes them over
        // time; any other camera (captures) sees each one whole, by its distance alone.
        private static void Sort(Batch b, Step[] steps, Vector3 eye, bool remember, bool cut, float now)
        {
            foreach (var s in steps)
            {
                s.Whole.Matrices.Clear();
                s.Ending.Matrices.Clear();
                for (var i = 0; i < Slots; i++)
                {
                    s.Arriving[i].Matrices.Clear();
                    s.Leaving[i].Matrices.Clear();
                }
            }

            if (remember) b.Remember();
            // Rounded up, so a change starts from nothing and not from a part of its first tick.
            var next = Mathf.FloorToInt(now / Tick) + 1;
            for (var i = 0; i < b.Matrices.Count; i++)
            {
                var m = b.Matrices[i];
                var away = (new Vector3(m.m03, m.m13, m.m23) - eye).magnitude;
                var version = VersionAt(steps, away);
                if (remember)
                {
                    if (cut) b.Since[i] = 0;
                    else
                    {
                        if (b.Since[i] != 0 && ShareOf(b.Since[i], now) >= 1f) b.Since[i] = 0;
                        int worn = b.Version[i];
                        if (b.Since[i] != 0 || version < worn && away > steps[worn].From * Return) version = worn;
                        else if (version != worn)
                        {
                            b.Former[i] = (byte)worn;
                            b.Since[i] = next;
                        }
                    }
                    b.Version[i] = (byte)version;
                    if (b.Since[i] != 0)
                    {
                        var slot = b.Since[i] % Slots;
                        if (away <= steps[version].To || !steps[version].Ends) steps[version].Arriving[slot].Matrices.Add(m);
                        steps[b.Former[i]].Leaving[slot].Matrices.Add(m);
                        continue;
                    }
                }
                var step = steps[version];
                if (away > step.To) continue;
                (step.Ends && away > step.To * Change ? step.Ending : step.Whole).Matrices.Add(m);
            }
        }

        /// <summary>Submits every visible batch for a camera. exclusive: only that camera draws them (captures).</summary>
        public void Draw(Camera cam, bool exclusive)
        {
            var eye = cam.transform.position;
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            Shader.SetGlobalFloat(CoverageId, !Abrupt && cam.allowMSAA && QualitySettings.antiAliasing > 1 ? 1f : 0f);
            var shadowRange = QualitySettings.shadowDistance + CellSize;
            // From well below the surface, only what stands in the water can be seen.
            var ceiling = !exclusive && Underwater.UnderwaterView.Depth > 1.2f ? eye.y + Underwater.UnderwaterView.Depth : float.MaxValue;
            DrawnInstances = 0;
            DrawnBatches = 0;
            foreach (var v in _vistaList) v.Matrices.Clear();
            // Only the game's own view moves the changes on.
            var now = Time.time;
            var remember = !exclusive && !Abrupt;
            var jumped = (eye - _lastEye).sqrMagnitude > Cut * Cut;
            if (remember) _lastEye = eye;
            Plots();
            foreach (var plot in _plots)
            {
                var nearest = SqrDistance(plot, eye);
                if (nearest > plot.Batches[0].Kind.DrawDistance * plot.Batches[0].Kind.DrawDistance) continue;
                // Too far to throw a shadow into view, and out of view itself.
                if (nearest >= shadowRange * shadowRange && !GeometryUtility.TestPlanesAABB(_planes, plot.Bounds)) continue;
                foreach (var b in plot.Batches)
                {
                    var k = b.Kind;
                    // From here on all the others end even closer.
                    if (nearest > k.DrawDistance * k.DrawDistance) break;
                    var d2 = b.Bounds.SqrDistance(eye);
                    if (d2 > k.DrawDistance * k.DrawDistance) continue;
                    var castsShadow = k.CastShadows && d2 < shadowRange * shadowRange;
                    var seen = b.Bounds.min.y < ceiling && GeometryUtility.TestPlanesAABB(_planes, b.Bounds);
                    if (!castsShadow && !seen) continue;
                    var steps = StepsOf(k);
                    if (steps.Length == 0) continue;
                    float closest = Mathf.Sqrt(d2), furthest = closest + b.Bounds.size.magnitude;
                    var outline = k.Outline && !k.Painted && closest < k.OutlineDistance;
                    var way = !JoinFar || b.Lit ? Way.Alone
                    : !outline && d2 >= shadowRange * shadowRange ? Way.Far
                    : k.CastShadows ? Way.Alone
                    : outline ? Way.NearOutlined : Way.Near;
                    var shadow = ShadowCastingMode.Off;
                    if (castsShadow)
                    {
                        // Close trees borrow the shadow of their middle version, whole, whatever is seen of them.
                        var caster = k.Mid != null && closest < k.LodDistance ? k.Mid : null;
                        if (caster == null && !seen) foreach (var s in steps) { caster = s.Mesh; if (closest < s.To) break; }
                        if (caster != null)
                            Submit(cam, exclusive, k, caster, MaterialOf(k, k.Painted && (caster == k.Mid || caster == k.Near), false), b.Bounds, b.Matrices, ShadowCastingMode.ShadowsOnly, null);
                        else shadow = ShadowCastingMode.On;
                    }
                    if (!seen) continue;

                    // A cell that was out of sight comes back already settled.
                    var cut = jumped || b.LastFrame < Time.frameCount - 1;
                    if (remember) b.LastFrame = Time.frameCount;
                    var only = -1;
                    for (var i = 0; i < steps.Length; i++)
                    {
                        var s = steps[i];
                        if (closest >= s.From && furthest <= (s.Ends ? s.To * Change : i < steps.Length - 1 && remember ? s.To * Return : s.To)) only = i;
                    }
                    if (only >= 0 && remember && b.Settled != only)
                    {
                        if (cut) b.Settled = only;
                        else only = -1;
                    }
                    if (only >= 0)
                    {
                        Put(cam, exclusive, b, steps[only], null, b.Matrices, eye, shadow, outline, way);
                        continue;
                    }

                    // Cells are wide: pick the version tree by tree, so detail is paid only where it is seen.
                    Sort(b, steps, eye, remember, cut, now);
                    for (var i = 0; i < steps.Length; i++)
                    {
                        var s = steps[i];
                        if (remember && s.Whole.Matrices.Count == b.Matrices.Count) b.Settled = i;
                        Put(cam, exclusive, b, s, null, s.Whole.Matrices, eye, shadow, outline, way);
                        Put(cam, exclusive, b, s, s.Ending, s.Ending.Matrices, eye, shadow, outline, way);
                        if (!remember) continue;
                        for (var slot = 0; slot < Slots; slot++)
                        {
                            // The latest tick that falls in this slot: none lives long enough to meet the next one.
                            var tick = Mathf.FloorToInt(now / Tick) + 1;
                            tick -= ((tick - slot) % Slots + Slots) % Slots;
                            var share = ShareOf(tick, now);
                            Group arriving = s.Arriving[slot], leaving = s.Leaving[slot];
                            if (arriving.Matrices.Count > 0) arriving.Band.SetVector(NowId, new Vector4(share, 0f, 1f, 0f));
                            if (leaving.Matrices.Count > 0) leaving.Band.SetVector(NowId, new Vector4(1f, share, 1f, 0f));
                            Put(cam, exclusive, b, s, arriving, arriving.Matrices, eye, shadow, outline, way);
                            Put(cam, exclusive, b, s, leaving, leaving.Matrices, eye, shadow, outline, way);
                        }
                    }
                }
            }

            foreach (var v in _vistaList)
            {
                if (v.Matrices.Count == 0) continue;
                v.Band?.SetVector(EyeId, eye);
                var outlined = v.Way == Way.NearOutlined;
                Submit(cam, exclusive, v.Kind, v.Mesh, v.Way == Way.Far ? Distant(v) : MaterialOf(v.Kind, v.Step.Painted, outlined), v.Bounds,
                    v.Matrices, ShadowCastingMode.Off, v.Band ?? (outlined ? Thinning(v.Kind, eye) : null));
            }
        }

        /// <summary>Draws these props of a cell now, or leaves them for the joined draw of the far view. group: null = whole.</summary>
        private void Put(Camera cam, bool exclusive, Batch b, Step s, Group group, List<Matrix4x4> matrices, Vector3 eye,
            ShadowCastingMode shadow, bool outline, Way way)
        {
            if (matrices.Count == 0) return;
            if (way != Way.Alone)
            {
                Join(b, s, group, matrices, way == Way.NearOutlined && !s.Near ? Way.Near : way);
                return;
            }
            var k = b.Kind;
            var band = group?.Band;
            if (band != null) band.SetVector(EyeId, eye);
            // A contour thins with the distance even where the model itself does not change.
            else if (outline && s.Near) band = Thinning(k, eye);
            Submit(cam, exclusive, k, s.Mesh, MaterialOf(k, s.Painted, outline && s.Near), b.Bounds, matrices, shadow, band);
        }

        private readonly Dictionary<Kind, MaterialPropertyBlock> _contours = new Dictionary<Kind, MaterialPropertyBlock>();

        private MaterialPropertyBlock Thinning(Kind k, Vector3 eye)
        {
            if (!_contours.TryGetValue(k, out var block))
            {
                _contours[k] = block = new MaterialPropertyBlock();
                block.SetFloat(ReachId, k.OutlineDistance);
            }
            block.SetVector(EyeId, eye);
            return block;
        }

        private Material MaterialOf(Kind k, bool painted, bool outline)
        {
            if (k.Own != null) return k.Own;
            if (painted) return k.Paint != null ? k.Paint : _painted;
            if (k.WindStrength < 0f) return _afloat;
            if (k.Hewn) return _hewn;
            if (k.Stone && !outline) return _stones;
            var still = k.WindStrength <= 0f;
            return outline ? (still ? _outlinedStill : _outlined) : (still ? _plainStill : _plain);
        }

        // A large tree still wears its painted leaves out here: without their cutout they would be bare cards.
        private Material Distant(Vista v) =>
            v.Kind.Own != null ? v.Kind.Own : v.Kind.Hewn ? _hewnVista : v.Step.Painted || v.Kind.WindStrength < 0f ? MaterialOf(v.Kind, v.Step.Painted, false) : v.Kind.WindStrength <= 0f ? _vistaStill : _vista;

        private void Join(Batch b, Step step, Group group, List<Matrix4x4> matrices, Way way)
        {
            var key = (group ?? step.Whole, way);
            if (!_vistas.TryGetValue(key, out var vista))
            {
                vista = new Vista { Kind = b.Kind, Mesh = step.Mesh, Step = step, Way = way, Band = group?.Band };
                _vistas[key] = vista;
                _vistaList.Add(vista);
            }

            if (vista.Matrices.Count == 0) vista.Bounds = b.Bounds;
            else vista.Bounds.Encapsulate(b.Bounds);
            vista.Matrices.AddRange(matrices);
        }

        private void Submit(Camera cam, bool exclusive, Kind kind, Mesh mesh, Material material, Bounds bounds,
            List<Matrix4x4> matrices, ShadowCastingMode shadows, MaterialPropertyBlock band)
        {
            var rp = new RenderParams(material)
            {
                worldBounds = bounds,
                shadowCastingMode = shadows,
                receiveShadows = true,
                matProps = band,
                layer = gameObject.layer
            };
            // Preserve the entire bounds, LOD and shadows across slices. The List overload
            // accepts a start index, so even large groups need no temporary arrays.
            for (int start = 0; start < matrices.Count; start += MaxMatrices)
            {
                int count = Mathf.Min(MaxMatrices, matrices.Count - start);
                if (exclusive)
                {
                    rp.camera = cam;
                    CaptureBatch?.Invoke(cam, kind.Name, mesh, count);
                }
                Graphics.RenderMeshInstanced(rp, mesh, 0, matrices, count, start);
                DrawnBatches++;
            }
            if (shadows != ShadowCastingMode.ShadowsOnly) DrawnInstances += matrices.Count;
        }
    }
}
