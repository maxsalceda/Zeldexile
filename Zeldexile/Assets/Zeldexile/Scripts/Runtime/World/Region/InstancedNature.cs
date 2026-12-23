using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Draws thousands of nature props with GPU instancing, grouped in square cells so whole cells are culled by
    /// distance and frustum. Near props use the detailed mesh with a contour; far ones the low mesh, and one
    /// version dissolves into the next over a stretch of distance, never in one frame.
    /// Small plants stop drawing beyond their own short distance. Nothing here is a GameObject per prop.
    /// Visible cells past the reach of the shadows are joined by mesh, so a distant model costs one draw call
    /// instead of one per cell.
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
        }

        private sealed class Batch
        {
            public Kind Kind;
            public Bounds Bounds;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
            /// <summary>A lamp reaches this cell, so it keeps the point light pass and is never joined.</summary>
            public bool Lit;
        }

        /// <summary>Everything one mesh draws far away in a frame, gathered from the visible cells.</summary>
        private sealed class Vista
        {
            public Kind Kind;
            public Mesh Mesh;
            public Step Step;
            public bool Changing;
            public Bounds Bounds;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
        }

        public const float CellSize = 50f;
        private const int MaxMatrices = 500;

        private readonly List<Kind> _kinds = new List<Kind>();
        private readonly Dictionary<(Kind, int, int), Batch> _lookup = new Dictionary<(Kind, int, int), Batch>();
        private readonly List<Batch> _batches = new List<Batch>();
        private readonly Dictionary<(Step, bool), Vista> _vistas = new Dictionary<(Step, bool), Vista>();
        private readonly List<Vista> _vistaList = new List<Vista>();
        private readonly Plane[] _planes = new Plane[6];
        private Material _outlined;
        private Material _plain;
        private Material _outlinedStill;
        private Material _plainStill;
        private Material _stones;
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

        private static Material _fruit;

        /// <summary>The skin of fruit that lies about: the one it has on the tree, without the wind.</summary>
        internal static Material Fruit
        {
            get
            {
                if (_fruit != null) return _fruit;
                var still = Make("Materials/Folhagem", "Zeldexile/Foliage", 0f);
                _fruit = Painted(still);
                if (_fruit != null) _fruit.name = "Frutos soltos";
                if (still != null) DestroyImmediate(still);
                return _fruit;
            }
        }

        private readonly List<Material> _paints = new List<Material>();

        /// <summary>The material of painted trees with leaves of its own.</summary>
        public Material PaintedWith(string leaves)
        {
            var m = Painted(_plain);
            if (m == null) return null;
            m.SetTexture("_LeafTex", Resources.Load<Texture2D>(leaves));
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

        // One version of a model: the far end of its reach, and the properties that blend it with its neighbours.
        private sealed class Step
        {
            public Mesh Mesh;
            public float From, To;
            public bool Painted, Near;
            public readonly MaterialPropertyBlock Band = new MaterialPropertyBlock();
            public readonly List<Matrix4x4> Whole = new List<Matrix4x4>(), Changing = new List<Matrix4x4>();
        }

        // A version starts to give way at this share of its reach, and the next one is complete at the end of it.
        private static readonly float Change = Abrupt ? 1f : 0.86f;
        private static readonly int BandId = Shader.PropertyToID("_ZxLodBand");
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
                // Nothing follows the last version: small plants dissolve at their limit, the rest is lost in the haze.
                var step = new Step { Mesh = mesh, From = from, To = to, Near = near, Painted = near && k.Painted };
                step.Band.SetVector(BandId, new Vector4(from * Change, from, to < 500f ? to * Change : 0f, to < 500f ? to : 0f));
                step.Band.SetFloat(ReachId, near && k.Outline ? k.OutlineDistance : 0f);
                list.Add(step);
                from = to;
            }
            var detailed = k.Far == null ? k.DrawDistance : Mathf.Min(k.LodDistance, k.DrawDistance);
            Reach(k.Close, k.CloseDistance, true);
            Reach(k.Near, k.Mid != null ? Mathf.Min(k.MidDistance, detailed) : detailed, true);
            Reach(k.Mid, detailed, true);
            Reach(k.Far, k.Horizon != null ? Mathf.Min(k.HorizonDistance, k.DrawDistance) : k.DrawDistance, false);
            Reach(k.Horizon, k.DrawDistance, false);
            return _steps[k] = list.ToArray();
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
            foreach (var b in _batches)
            {
                var k = b.Kind;
                var d2 = b.Bounds.SqrDistance(eye);
                if (d2 > k.DrawDistance * k.DrawDistance) continue;
                var castsShadow = k.CastShadows && d2 < shadowRange * shadowRange;
                var seen = b.Bounds.min.y < ceiling && GeometryUtility.TestPlanesAABB(_planes, b.Bounds);
                if (!castsShadow && !seen) continue;
                var steps = StepsOf(k);
                if (steps.Length == 0) continue;
                float closest = Mathf.Sqrt(d2), furthest = closest + b.Bounds.size.magnitude;
                var outline = k.Outline && !k.Painted && closest < k.OutlineDistance;
                var join = JoinFar && !outline && !b.Lit && d2 >= shadowRange * shadowRange;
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

                Step only = null;
                foreach (var s in steps)
                    if (closest >= s.From && (furthest <= s.To * Change || s.To >= 500f && furthest <= s.To)) only = s;
                if (only == null)
                {
                    // Cells are wide: pick the version tree by tree, so detail is paid only where it is seen.
                    foreach (var s in steps)
                    {
                        s.Whole.Clear();
                        s.Changing.Clear();
                    }
                    foreach (var m in b.Matrices)
                    {
                        var away = (new Vector3(m.m03, m.m13, m.m23) - eye).magnitude;
                        foreach (var s in steps)
                        {
                            if (away < s.From * Change || away > s.To) continue;
                            (away < s.From || s.To < 500f && away > s.To * Change ? s.Changing : s.Whole).Add(m);
                        }
                    }
                }
                foreach (var s in steps)
                {
                    var whole = only == null ? s.Whole : s == only ? b.Matrices : null;
                    if (whole == null) continue;
                    if (join)
                    {
                        if (whole.Count > 0) Join(b, s, whole, false);
                        if (only == null && s.Changing.Count > 0) Join(b, s, s.Changing, true);
                        continue;
                    }
                    var material = MaterialOf(k, s.Painted, outline && s.Near);
                    s.Band.SetVector(EyeId, eye);
                    // A contour thins with the distance even where the model itself does not change.
                    if (whole.Count > 0) Submit(cam, exclusive, k, s.Mesh, material, b.Bounds, whole, shadow, outline && s.Near ? Thinning(k, eye) : null);
                    if (only == null && s.Changing.Count > 0) Submit(cam, exclusive, k, s.Mesh, material, b.Bounds, s.Changing, shadow, s.Band);
                }
            }

            foreach (var v in _vistaList)
            {
                if (v.Matrices.Count == 0) continue;
                v.Step.Band.SetVector(EyeId, eye);
                Submit(cam, exclusive, v.Kind, v.Mesh, Distant(v), v.Bounds, v.Matrices, ShadowCastingMode.Off, v.Changing ? v.Step.Band : null);
            }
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
            if (painted) return k.Paint != null ? k.Paint : _painted;
            if (k.WindStrength < 0f) return _afloat;
            if (k.Stone && !outline) return _stones;
            var still = k.WindStrength <= 0f;
            return outline ? (still ? _outlinedStill : _outlined) : (still ? _plainStill : _plain);
        }

        // A large tree still wears its painted leaves out here: without their cutout they would be bare cards.
        private Material Distant(Vista v) =>
            v.Step.Painted || v.Kind.WindStrength < 0f ? MaterialOf(v.Kind, v.Step.Painted, false) : v.Kind.WindStrength <= 0f ? _vistaStill : _vista;

        private void Join(Batch b, Step step, List<Matrix4x4> matrices, bool changing)
        {
            if (!_vistas.TryGetValue((step, changing), out var vista))
            {
                vista = new Vista { Kind = b.Kind, Mesh = step.Mesh, Step = step, Changing = changing };
                _vistas[(step, changing)] = vista;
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
