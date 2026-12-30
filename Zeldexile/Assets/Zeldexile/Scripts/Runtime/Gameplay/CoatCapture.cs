using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxheroi anahi -zxjaqueta": the coat of the Arara-azul over every pair of trousers she can wear, in everything she does. One
    /// sheet a pair and a situation (path-basico-parada...), the hips from four sides, and in the log how far the hands stand inside
    /// the cloth, how far the trousers come out through it, how much it trembles at rest and what it costs. "-zxcalca a,b" and
    /// "-zxparte a,b" do only those. Leaves with code 1 when a measure passes its limit.
    /// </summary>
    internal static class CoatCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxjaqueta", path => new Session(Path.ChangeExtension(path, null)).Run());

        private const string Coat = "araraazul_jaqueta";

        /// <summary>The coat, the hands and the trousers exactly as they are drawn, one against the other.</summary>
        internal sealed class Gauge
        {
            private readonly KayaRig _rig;
            private readonly SkinnedMeshRenderer _coat;
            private readonly Mesh _cloth = new Mesh(), _bake = new Mesh();
            private readonly int[] _triangles;
            private readonly MeshCollider _probe, _legsProbe;
            private readonly Mesh _legsCloth = new Mesh();
            /// <summary>Points of the coat that are seen as it was modelled: neither the lining nor what goes under another layer or into the trousers.</summary>
            private readonly int[] _face;
            private readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>();
            private readonly Dictionary<string, int[]> _samples = new Dictionary<string, int[]>();

            /// <summary>Metres a point of a hand is inside the cloth, and of the trousers outside it, at the worst; and the share of the points.</summary>
            internal float Hand, HandShare, Leg, LegShare;
            internal string HandAt = "", LegAt = "";
            internal int Count;
            private float _hands, _legs;

            internal Gauge(KayaRig rig)
            {
                _rig = rig;
                _coat = rig.Renderer(Coat);
                var mesh = _coat.sharedMesh;
                // The wide sleeves go with the arms: only the trunk and what hangs from it counts.
                var sleeve = Mostly(_coat, n => n.Contains("Arm") || n.Contains("Hand") || n.Contains("Shoulder"));
                var kept = new List<int>();
                var all = mesh.triangles;
                for (var i = 0; i < all.Length; i += 3)
                    if (!sleeve[all[i]] && !sleeve[all[i + 1]] && !sleeve[all[i + 2]]) kept.AddRange(new[] { all[i], all[i + 1], all[i + 2] });
                _triangles = kept.ToArray();
                _cloth.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                var go = new GameObject("Jaqueta medida") { layer = 2 };
                _probe = go.AddComponent<MeshCollider>();
                _probe.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
                _probe.enabled = false;
                _legsProbe = go.AddComponent<MeshCollider>();
                _legsProbe.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
                _legsProbe.enabled = false;
                _legsCloth.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                _face = Face(rig.Renderer(KayaBody.Trousers));
            }

            private int[] Face(SkinnedMeshRenderer trousers)
            {
                Matrix4x4 Seat(SkinnedMeshRenderer skin) => skin.sharedMesh.bindposes[Array.FindIndex(skin.bones, b => b != null && b.name == "Hips")];
                var seat = Seat(_coat);
                var size = _rig.Bones["Hips"].lossyScale.x;
                var scale = Matrix4x4.Scale(Vector3.one * size);
                var points = _coat.sharedMesh.vertices.Select(v => (scale * seat).MultiplyPoint3x4(v)).ToArray();
                var normals = _coat.sharedMesh.normals.Select(v => seat.MultiplyVector(v).normalized).ToArray();
                Lay(_cloth, _probe, points, _triangles);
                Lay(_legsCloth, _legsProbe, trousers.sharedMesh.vertices.Select(v => (scale * Seat(trousers)).MultiplyPoint3x4(v)).ToArray(), trousers.sharedMesh.triangles);
                var tails = Mostly(_coat, n => n.StartsWith("Capa"));
                var backs = Physics.queriesHitBackfaces;
                Physics.queriesHitBackfaces = true;
                var seen = Enumerable.Range(0, points.Length).Where(i => tails[i]
                    && !_probe.Raycast(new Ray(points[i] + normals[i] * 0.001f, normals[i]), out _, 0.15f)
                    && !_legsProbe.Raycast(new Ray(points[i], normals[i]), out _, 0.25f)).ToArray();
                Physics.queriesHitBackfaces = backs;
                _probe.enabled = _legsProbe.enabled = false;
                var step = Mathf.Max(1, seen.Length / 3000);
                return seen.Where((_, i) => i % step == 0).ToArray();
            }

            private static void Lay(Mesh mesh, MeshCollider probe, Vector3[] points, int[] triangles)
            {
                mesh.Clear();
                mesh.vertices = points;
                mesh.triangles = triangles;
                probe.sharedMesh = null;
                probe.enabled = true;
                probe.sharedMesh = mesh;
            }

            private static bool[] Mostly(SkinnedMeshRenderer skin, Func<string, bool> asked)
            {
                var bones = skin.bones.Select(b => b != null && asked(b.name)).ToArray();
                return skin.sharedMesh.boneWeights.Select(w =>
                    (bones[w.boneIndex0] ? w.weight0 : 0f) + (bones[w.boneIndex1] ? w.weight1 : 0f) + (bones[w.boneIndex2] ? w.weight2 : 0f) + (bones[w.boneIndex3] ? w.weight3 : 0f) > 0.5f).ToArray();
            }

            private int[] Sample(string id, Func<string, bool> asked, int most)
            {
                if (_samples.TryGetValue(id, out var found)) return found;
                var mine = Mostly(_rig.Renderer(id), asked);
                var list = Enumerable.Range(0, mine.Length).Where(i => mine[i]).ToArray();
                var step = Mathf.Max(1, list.Length / most);
                return _samples[id] = list.Where((_, i) => i % step == 0).ToArray();
            }

            private Matrix4x4 Bake(SkinnedMeshRenderer skin)
            {
                skin.BakeMesh(_bake, true);
                _bake.GetVertices(_points);
                _bake.GetNormals(_normals);
                return skin.transform.localToWorldMatrix;
            }

            internal void Clear() => (Hand, HandShare, Leg, LegShare, HandAt, LegAt, Count, _hands, _legs) = (0f, 0f, 0f, 0f, "", "", 0, 0f, 0f);

            internal void Measure(int frame)
            {
                if (!_coat.enabled) return;
                var to = Bake(_coat);
                for (var i = 0; i < _points.Count; i++) _points[i] = to.MultiplyPoint3x4(_points[i]);
                _cloth.Clear();
                _cloth.SetVertices(_points);
                _cloth.SetTriangles(_triangles, 0, true);
                _probe.sharedMesh = null;
                _probe.enabled = true;
                _probe.sharedMesh = _cloth;
                var backs = Physics.queriesHitBackfaces;
                Physics.queriesHitBackfaces = true;
                Count++;

                var hips = _rig.Bones["Hips"].position;
                var worn = _rig.Pieces.Where(id => _rig.Renderer(id).enabled).ToArray();
                var gloves = worn.FirstOrDefault(id => id.EndsWith("_luvas")) ?? "corpo";
                bool OfHand(string n) => n.Contains("Hand");
                to = Bake(_rig.Renderer(gloves));
                int inside = 0, all = 0;
                foreach (var v in Sample(gloves, OfHand, 1600))
                {
                    var p = to.MultiplyPoint3x4(_points[v]);
                    all++;
                    var way = Vector3.ProjectOnPlane(p - hips, Vector3.up).normalized;
                    // Beyond it, on the way out, the outer face of the cloth: the point is under it.
                    if (!Beyond(_probe, p, way, 0.14f, 0.2f, out var hit)) continue;
                    inside++;
                    if (hit.distance <= Hand) continue;
                    Hand = hit.distance;
                    HandAt = $"{(Vector3.Dot(p - hips, _rig.transform.right) < 0f ? "esquerda" : "direita")}, {p.y - _rig.transform.position.y:F2} m do chão, quadro {frame}";
                }

                _hands += inside / (float)Mathf.Max(1, all);
                HandShare = _hands / Count;

                var legs = worn.FirstOrDefault(id => id.EndsWith("_calca") || id.EndsWith("_perneira") || id.EndsWith("_macacao") || id == KayaBody.Trousers) ?? "corpo";
                var worns = _rig.Renderer(legs);
                to = Bake(worns);
                Lay(_legsCloth, _legsProbe, _points.Select(v => to.MultiplyPoint3x4(v)).ToArray(), worns.sharedMesh.triangles);
                to = Bake(_coat);
                inside = all = 0;
                foreach (var v in _face)
                {
                    var p = to.MultiplyPoint3x4(_points[v]);
                    var n = to.MultiplyVector(_normals[v]).normalized;
                    all++;
                    // Over the outer face of the coat, the outer face of the trousers: they stand out through it.
                    if (!Beyond(_legsProbe, p, n, 0.08f, 0.35f, out var hit)) continue;
                    inside++;
                    if (hit.distance <= Leg) continue;
                    Leg = hit.distance;
                    var off = Quaternion.Inverse(_rig.transform.rotation) * (p - hips);
                    LegAt = $"{p.y - _rig.transform.position.y:F2} m do chão, a {Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg:F0} graus da frente, quadro {frame}";
                }

                _legs += inside / (float)Mathf.Max(1, all);
                LegShare = _legs / Count;
                Physics.queriesHitBackfaces = backs;
                _probe.enabled = _legsProbe.enabled = false;
            }

            private static bool Beyond(MeshCollider probe, Vector3 p, Vector3 way, float far, float outward, out RaycastHit hit)
            {
                hit = default;
                var from = p;
                var gone = 0f;
                // The coat, like a skirt, has a lining: through it to the face that looks outward.
                for (var i = 0; i < 4 && gone < far; i++)
                {
                    if (!probe.Raycast(new Ray(from, way), out hit, far - gone)) return false;
                    gone += hit.distance + 0.0005f;
                    if (Vector3.Dot(hit.normal, way) > outward)
                    {
                        hit.distance = gone - 0.0005f;
                        return true;
                    }

                    from = p + way * gone;
                }

                return false;
            }
        }

        private sealed class Session
        {
            private const int Rate = 60, Columns = 8, Wide = 360, High = 420;
            private static readonly int SunDirId = Shader.PropertyToID("_ZxSunDir");
            private static readonly string[] AllTrousers = { "basico", "vaqueiro", "corticeira", "jacaranda", "araraazul" };

            private readonly string _stem;
            private readonly string[] _args = Environment.GetCommandLineArgs();
            private readonly List<string> _errors = new List<string>();
            private RegionWorld _world;
            private PlayerMotor _motor;
            private CharacterRig _rig;
            private KayaRig _kaya;
            private Gauge _gauge;
            private Camera _lens;
            private Light _sun;
            private Vector3 _stage;
            private Keyboard _keys;
            private RenderTexture _target;
            private string _legs;
            private int _images;
            private readonly List<string> _table = new List<string>();

            // Trembling: how much of what a joint of the tails went in a frame it takes back in the next, seen from the hips.
            private Transform[] _tails;
            private Vector3[] _a, _b;
            private float _shake, _cost, _worst;
            private int _seen, _frames;

            internal Session(string stem) => _stem = stem;

            private string[] Only(string flag, string[] all)
            {
                var at = Array.IndexOf(_args, flag);
                return at < 0 || at + 1 >= _args.Length ? all : _args[at + 1].Split(',');
            }

            private bool Wanted(string part) => Only("-zxparte", new[] { part }).Contains(part);

            internal IEnumerator Run()
            {
                Time.captureFramerate = Rate;
                Pilot.ScriptedMove = Vector2.zero;
                for (var i = 0; i < 140; i++) yield return null;
                if (Prepare())
                    foreach (var id in Only("-zxcalca", AllTrousers))
                    {
                        _legs = id;
                        yield return Dress(id);
                        if (Wanted("parada")) yield return Still();
                        if (Wanted("andar")) yield return Moving("andar", 0.5f, false);
                        if (Wanted("correr")) yield return Moving("correr", 1f, true);
                        if (Wanted("frear")) yield return Braking();
                        if (Wanted("pulo")) yield return Jumping();
                        if (Wanted("agachar")) yield return Crouching();
                        if (Wanted("golpes")) yield return Blows();
                        if (Wanted("escalar")) yield return Climbing();
                        if (Wanted("nadar")) yield return Swimming();
                        if (Wanted("lento")) yield return Slow();
                    }

                if (_kaya != null && Wanted("trocar")) yield return Changing();
                Pilot.ScriptedMove = null;
                Pilot.ScriptedSprint = Pilot.ScriptedJump = false;
                Time.captureFramerate = 0;
                File.WriteAllLines(_stem + "-medidas.csv", _table.Prepend("calca;parte;mao_mm;mao_pct;calca_mm;calca_pct;tremor_mm;custo_ms;custo_max_ms"));
                foreach (var error in _errors) Debug.LogError("[jaqueta] " + error);
                Debug.Log($"[jaqueta] {_images} imagens, {_errors.Count} erros.");
                Application.Quit(_errors.Count == 0 && _images > 0 ? 0 : 1);
            }

            private bool Prepare()
            {
                _world = RegionWorld.Current;
                _motor = _world != null ? _world.Motor : null;
                _rig = _motor != null ? _motor.GetComponent<CharacterAnimator>()?.Rig : null;
                _kaya = _rig != null ? _rig.GetComponent<KayaRig>() : null;
                var main = Camera.main;
                var sky = AtmosphereController.Current;
                _sun = sky != null ? sky.Sun : null;
                if (_kaya == null || main == null || _sun == null || HeroModel.Current != HeroModel.Anahi)
                {
                    _errors.Add("a captura precisa da Anahí no Vale (-zxheroi anahi)");
                    return false;
                }

                sky.Set(10f, WeatherKind.Clear);
                if (_motor.CameraRig != null) _motor.CameraRig.enabled = false;
                var hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
                if (hud != null) hud.enabled = false;
                _stage = _world.WorldAt(500f, 112f) + new Vector3(-22f, 0f, 38f).normalized * 8f + Vector3.up * 30f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.localScale = new Vector3(44f, 1f, 44f);
                floor.transform.position = _stage + Vector3.down * 0.5f;
                Physics.SyncTransforms();
                _keys = InputSystem.AddDevice<Keyboard>();
                var copy = UnityEngine.Object.Instantiate(main.gameObject);
                copy.tag = "Untagged";
                foreach (Transform child in copy.transform) UnityEngine.Object.Destroy(child.gameObject);
                foreach (var behaviour in copy.GetComponents<MonoBehaviour>())
                    if (behaviour.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(behaviour);
                foreach (var listener in copy.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(listener);
                _lens = copy.GetComponent<Camera>();
                _lens.enabled = false;
                _lens.rect = new Rect(0f, 0f, 1f, 1f);
                _lens.farClipPlane = 60f;
                _lens.clearFlags = CameraClearFlags.SolidColor;
                _lens.backgroundColor = new Color(0.62f, 0.64f, 0.66f);
                _target = new RenderTexture(Wide, High, 24);
                foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield, GearKind.Bow }) _world.Player.Unequip(kind);
                return true;
            }

            /// <summary>The bones of the tails that carry cloth: the coat is longer on one side, and below its hem nothing shows a tremor.</summary>
            private static Transform[] Hanging(SkinnedMeshRenderer coat)
            {
                var most = new float[coat.bones.Length];
                foreach (var w in coat.sharedMesh.boneWeights)
                {
                    most[w.boneIndex0] = Mathf.Max(most[w.boneIndex0], w.weight0);
                    most[w.boneIndex1] = Mathf.Max(most[w.boneIndex1], w.weight1);
                }

                return coat.bones.Where((b, i) => b.name.StartsWith("Capa") && most[i] > 0.2f).ToArray();
            }

            /// <summary>The coat with these trousers. The jumpsuit of its own set takes the place of the coat, so there only the gloves and the boots are of the set.</summary>
            private IEnumerator Dress(string legs)
            {
                var hero = _world.Player;
                hero.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Body));
                hero.Wear(new ArmorPiece(legs == ArmorCatalog.BlueMacaw.Id ? ArmorCatalog.Basic : ArmorCatalog.Find(legs), ArmorSlot.Legs));
                hero.Wear(new ArmorPiece(ArmorCatalog.Find(legs), ArmorSlot.Hands));
                hero.Wear(new ArmorPiece(ArmorCatalog.Find(legs), ArmorSlot.Feet));
                for (var i = 0; i < 40; i++) yield return null;
                if (!_kaya.Renderer(Coat).enabled) _errors.Add(legs + ": a jaqueta não aparece");
                _gauge ??= new Gauge(_kaya);
                _tails ??= Hanging(_kaya.Renderer(Coat));
                _a ??= new Vector3[_tails.Length];
                _b ??= new Vector3[_tails.Length];
            }

            private void Clear()
            {
                _gauge.Clear();
                (_shake, _cost, _worst, _seen, _frames) = (0f, 0f, 0f, 0, 0);
            }

            /// <summary>Every frame, after the cloth has moved.</summary>
            private void Read()
            {
                var hips = _kaya.Bones["Hips"];
                for (var i = 0; i < _tails.Length; i++)
                {
                    var p = _tails[i].position - hips.position;
                    if (_seen > 1) _shake = Mathf.Max(_shake, (p - 2f * _a[i] + _b[i]).magnitude);
                    _b[i] = _a[i];
                    _a[i] = p;
                }

                _seen++;
                foreach (var skirt in _rig.GetComponents<PetalSkirt>())
                {
                    if (!skirt.Worn || !skirt.IsCoat) continue;
                    _cost += skirt.Took;
                    _worst = Mathf.Max(_worst, skirt.Took);
                    _frames++;
                }
            }

            /// <summary>
            /// The limits are on the share, on average: how much of the hands stands in the cloth and how much of the face of the coat has the
            /// trousers over it, which is what one sees. Before the coat had its own cloth: 25 to 50% of a hand at rest, 2 to 6% over plain trousers, 22 to 53% over a skirt.
            /// </summary>
            private void Report(string part)
            {
                var g = _gauge;
                var cost = _cost / Mathf.Max(1, _frames);
                Debug.Log(FormattableString.Invariant($"[jaqueta] {_legs} {part}: mão {g.Hand * 1000f:F0} mm dentro do pano ({g.HandShare * 100f:F1}% dela; {g.HandAt}); calça {g.Leg * 1000f:F0} mm para fora ({g.LegShare * 100f:F2}%; {g.LegAt}); tremor {_shake * 1000f:F2} mm; {cost:F3} ms, no máximo {_worst:F3}"));
                _table.Add(string.Format(CultureInfo.InvariantCulture, "{0};{1};{2:F1};{3:F2};{4:F1};{5:F3};{6:F2};{7:F3};{8:F3}", _legs, part, g.Hand * 1000f, g.HandShare * 100f, g.Leg * 1000f, g.LegShare * 100f, _shake * 1000f, cost, _worst));
                if (g.Count == 0) _errors.Add(_legs + " " + part + ": nada foi medido");
                if (g.HandShare > 0.07f) _errors.Add(FormattableString.Invariant($"{_legs} {part}: {g.HandShare * 100f:F1}% da mão dentro do pano (limite 7)"));
                var most = _legs == "corticeira" || _legs == "jacaranda" || _legs == "troca" ? 0.2f : 0.03f;
                if (g.LegShare > most) _errors.Add(FormattableString.Invariant($"{_legs} {part}: a calça aparece em {g.LegShare * 100f:F1}% da jaqueta (limite {most * 100f:F0})"));
            }

            // ------------------------------------------------------------ the situations

            private IEnumerator Still()
            {
                yield return Place(Vector3.zero, 0f, 120);
                var sheet = new Texture2D(Columns * Wide, 4 * High, TextureFormat.RGB24, false);
                Clear();
                // Twenty-four seconds: the weight goes from one leg to the other and the hands with it.
                for (var i = 0; i < 24 * Rate; i++)
                {
                    yield return null;
                    Read();
                    if (i % 60 == 0) _gauge.Measure(i);
                    if (i % (3 * Rate) != 2 * Rate) continue;
                    for (var side = 0; side < 4; side++) Shot(sheet, i / (3 * Rate), side, 4, side * 90f, 1.15f);
                }

                Save(sheet, "parada");
                var whole = new Texture2D(Columns * Wide, High, TextureFormat.RGB24, false);
                for (var side = 0; side < Columns; side++) Shot(whole, side, 0, 1, side * 45f, 2.1f);
                Save(whole, "parada-inteira");
                Report("parada");
                if (_shake > 0.002f) _errors.Add(FormattableString.Invariant($"{_legs} parada: treme {_shake * 1000f:F2} mm"));
            }

            private IEnumerator Moving(string name, float stick, bool sprint)
            {
                yield return Place(Vector3.back * 18f, 0f, 60);
                Pilot.ScriptedSprint = sprint;
                yield return Act(name, sprint ? 200 : 260, i => Go(Vector3.forward, stick), 80);
            }

            private IEnumerator Braking()
            {
                yield return Place(Vector3.back * 18f, 0f, 60);
                Pilot.ScriptedSprint = true;
                Go(Vector3.forward, 1f);
                for (var i = 0; i < 110; i++) yield return null;
                Go(Vector3.zero, 0f);
                Pilot.ScriptedSprint = false;
                yield return Act("frear", 120, null);
            }

            private IEnumerator Jumping()
            {
                yield return Place(Vector3.back * 14f, 0f, 60);
                Go(Vector3.forward, 1f);
                for (var i = 0; i < 60; i++) yield return null;
                yield return Act("pulo", 84, i => Pilot.ScriptedJump = i == 0);
            }

            private IEnumerator Crouching()
            {
                yield return Place(Vector3.back * 6f, 0f, 60);
                yield return Act("agachar", 220, i =>
                {
                    InputSystem.QueueStateEvent(_keys, i < 3 ? new KeyboardState(Key.LeftCtrl) : new KeyboardState());
                    Go(Vector3.forward, i > 110 ? 0.7f : 0f);
                });
                if (!_motor.Crouching) _errors.Add("agachar: ela não agachou");
                Go(Vector3.zero, 0f);
                InputSystem.QueueStateEvent(_keys, new KeyboardState(Key.LeftCtrl));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(_keys, new KeyboardState());
                for (var i = 0; i < 60; i++) yield return null;
            }

            private IEnumerator Blows()
            {
                _world.Player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
                yield return Place(Vector3.back * 6f, 0f, 60);
                yield return Act("golpe-leve", 150, i => Pilot.ScriptedAttackPress = i == 0 || i == 40 || i == 72);
                Pilot.ScriptedAttackPress = false;
                yield return Place(Vector3.back * 6f, 0f, 90);
                yield return Act("golpe-pesado", 160, i => Pilot.ScriptedHeavyPress = i == 0);
                Pilot.ScriptedHeavyPress = false;
                Pilot.ScriptedSheathePress = true;
                yield return null;
                Pilot.ScriptedSheathePress = false;
                for (var i = 0; i < 90; i++) yield return null;
                _world.Player.Unequip(GearKind.Weapon);
            }

            private IEnumerator Climbing()
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.localScale = new Vector3(10f, 14f, 6f);
                wall.transform.position = _stage + new Vector3(0f, 1f, 5.3f);
                Physics.SyncTransforms();
                yield return Place(Vector3.zero, 0f, 60);
                for (var i = 0; i < 110; i++)
                {
                    Go(Vector3.forward, 1f);
                    yield return null;
                }

                yield return Act("escalar", 150, i => Pilot.ScriptedMove = i > 70 && i < 110 ? new Vector2(0.9f, 0.3f) : Vector2.up);
                if (_motor.Locomotion != Locomotion.Climbing) _errors.Add("escalar: ela não subiu a parede");
                Go(Vector3.zero, 0f);
                UnityEngine.Object.Destroy(wall);
                yield return null;
            }

            private IEnumerator Swimming()
            {
                yield return Place(_world.WorldAt(765f, 311f, 0.17f) - _stage, 0f, 60);
                for (var i = 0; i < 900 && _motor.Locomotion != Locomotion.Swimming; i++)
                {
                    Go(Vector3.forward, 1f);
                    yield return null;
                }

                if (_motor.Locomotion != Locomotion.Swimming) _errors.Add("nadar: ela não chegou à água funda");
                for (var i = 0; i < 90; i++) yield return null;
                yield return Act("nadar", 240, i => Go(Vector3.forward, i < 160 ? 1f : 0f));
            }

            /// <summary>Ten frames a second: walks, runs, stops and strikes.</summary>
            private IEnumerator Slow()
            {
                Time.captureFramerate = 10;
                yield return Place(Vector3.back * 18f, 0f, 20);
                yield return Act("lento", 70, i =>
                {
                    Pilot.ScriptedSprint = i > 20 && i < 45;
                    Go(Vector3.forward, i < 20 ? 0.5f : i < 45 ? 1f : 0f);
                });
                Pilot.ScriptedSprint = false;
                Time.captureFramerate = Rate;
            }

            /// <summary>Trousers and coat go off and on while she walks: neither a frame out of place nor a bare one.</summary>
            private IEnumerator Changing()
            {
                _legs = "troca";
                yield return Dress("basico");
                yield return Place(Vector3.back * 12f, 0f, 30);
                var next = 0;
                yield return Act("trocar", 240, i =>
                {
                    Go(Vector3.forward, 0.5f);
                    if (i % 30 != 10) return;
                    var hero = _world.Player;
                    hero.Wear(new ArmorPiece(ArmorCatalog.Find(AllTrousers[next % AllTrousers.Length]), ArmorSlot.Legs));
                    hero.Wear(new ArmorPiece(next % 3 == 2 ? ArmorCatalog.Basic : ArmorCatalog.BlueMacaw, ArmorSlot.Body));
                    next++;
                });
            }

            // ------------------------------------------------------------ the bench

            private void Go(Vector3 way, float stick)
            {
                way = Quaternion.Euler(0f, -(_motor.CameraRig != null ? _motor.CameraRig.Yaw : 0f), 0f) * way;
                Pilot.ScriptedMove = new Vector2(way.x, way.z) * stick;
            }

            private IEnumerator Place(Vector3 from, float heading, int wait)
            {
                _world.Player.Stamina.Refill();
                Go(Vector3.zero, 0f);
                Pilot.ScriptedSprint = Pilot.ScriptedJump = false;
                BodyBench.Seat(_motor, _stage + from, Quaternion.Euler(0f, heading, 0f));
                for (var i = 0; i < wait; i++) yield return null;
            }

            private IEnumerator Act(string name, int frames, Action<int> drive, int skip = 0)
            {
                var sheet = new Texture2D(Columns * Wide, 4 * High, TextureFormat.RGB24, false);
                Clear();
                var shot = 0;
                for (var i = 0; i < frames; i++)
                {
                    drive?.Invoke(i);
                    yield return null;
                    Read();
                    if (i >= skip && i % 8 == 0) _gauge.Measure(i);
                    if (shot >= Columns || i < skip + (frames - skip - 1) * shot / (Columns - 1)) continue;
                    for (var side = 0; side < 4; side++) Shot(sheet, shot, side, 4, side * 90f + 25f, 1.5f);
                    shot++;
                }

                Save(sheet, name);
                Report(name);
            }

            /// <summary>One cell: the hips and the thighs from a bearing round her (0 in front, 90 on her right).</summary>
            private void Shot(Texture2D sheet, int column, int row, int rows, float bearing, float size)
            {
                const float distance = 5f;
                var focus = size > 2f ? _motor.transform.position + Vector3.up * 0.95f : _rig.Hips.position + Vector3.down * 0.06f;
                var ahead = Vector3.ProjectOnPlane(_rig.transform.forward, Vector3.up).normalized;
                var toward = (Quaternion.Euler(0f, bearing, 0f) * ahead + Vector3.up * 0.08f).normalized;
                var rotation = Quaternion.LookRotation(-toward, Vector3.up);
                _lens.transform.SetPositionAndRotation(focus + toward * distance, rotation);
                _lens.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(size * 0.5f / distance);
                _lens.nearClipPlane = distance - 1.6f;
                var was = _sun.transform.rotation;
                var wasDir = Shader.GetGlobalVector(SunDirId);
                var toSun = (toward * 0.75f + rotation * Vector3.up * 0.5f - rotation * Vector3.right * 0.45f).normalized;
                _sun.transform.rotation = Quaternion.LookRotation(-toSun, Vector3.up);
                Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, wasDir.w));
                var active = RenderTexture.active;
                _lens.targetTexture = _target;
                _lens.Render();
                RenderTexture.active = _target;
                sheet.ReadPixels(new Rect(0, 0, Wide, High), column * Wide, (rows - 1 - row) * High);
                RenderTexture.active = active;
                _lens.targetTexture = null;
                _sun.transform.rotation = was;
                Shader.SetGlobalVector(SunDirId, wasDir);
            }

            private void Save(Texture2D sheet, string name)
            {
                File.WriteAllBytes(_stem + "-" + _legs + "-" + name + ".jpg", sheet.EncodeToJPG(92));
                UnityEngine.Object.Destroy(sheet);
                _images++;
            }
        }
    }
}
