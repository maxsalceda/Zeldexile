using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// "-zxshot path.png -zxcabelo": the long hair of the hero of the moment in everything he does, one sheet a situation
    /// (path-parada, path-andar...), eight frames from the side and from behind, and its numbers in the log. "-zxparte a,b" does
    /// only those. "-zxensaio" hangs a stand-in head of long hair on a hero who has none. Exits with 1 when there is no chain
    /// of hair, when it does not move, when it trembles at rest, when it enters the body or when a number is lost.
    /// </summary>
    internal static class HairCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            BuildCapture.Register("-zxcabelo", path => new Session(Path.ChangeExtension(path, null), Environment.GetCommandLineArgs()).Run());
        }

        /// <summary>
        /// The body test follows the centre of each chain. At the temples several thin ribbons share a
        /// chain, so measure their edges too, against the actual animated skin. Only for -zxperto.
        /// </summary>
        internal sealed class FaceCheck
        {
            private readonly SkinnedMeshRenderer _skin, _hair;
            private readonly Mesh _face = new Mesh(), _locks = new Mesh();
            private readonly List<Vector3> _points = new List<Vector3>();
            private readonly List<int> _sample = new List<int>();
            private readonly Matrix4x4 _fromHead;
            private readonly Transform _head;
            private readonly MeshCollider _probe;
            internal float Gap;
            internal int Frame, Hits;
            internal Vector3 At;

            internal FaceCheck(SkinnedMeshRenderer skin, SkinnedMeshRenderer hair, Transform head, int boneIndex)
            {
                _skin = skin;
                _hair = hair;
                _head = head;
                var node = hair.transform;
                var rest = Matrix4x4.TRS(node.localPosition, node.localRotation, node.localScale);
                var mesh = hair.sharedMesh;
                _fromHead = rest * mesh.bindposes[boneIndex].inverse;
                var positions = mesh.vertices;
                var weights = mesh.boneWeights;
                var near = Array.ConvertAll(hair.bones, b => b != null && (b.name.Contains("Franja") || b.name.Contains("Lateral")));
                for (var i = 0; i < positions.Length; i++)
                {
                    // Below the roots, above the neck. Test the same vertices even if they disappear into the face.
                    var p = rest.MultiplyPoint3x4(positions[i]);
                    if (p.y < 1.46f || p.y > 1.59f || p.z < 0.035f) continue;
                    var w = weights[i];
                    if (near[w.boneIndex0] || w.weight1 > 0f && near[w.boneIndex1]) _sample.Add(i);
                }
                _probe = new GameObject("Medição da pele") { layer = Physics.IgnoreRaycastLayer }.AddComponent<MeshCollider>();
                _probe.enabled = false;
                Clear();
            }

            internal void Clear() { Gap = float.PositiveInfinity; Frame = Hits = 0; }

            internal void Measure(int frame)
            {
                var model = _fromHead * _head.worldToLocalMatrix;
                var hair = model * _hair.localToWorldMatrix;
                var face = model * _skin.localToWorldMatrix;
                _skin.BakeMesh(_face);
                _face.GetVertices(_points);
                for (var i = 0; i < _points.Count; i++) _points[i] = face.MultiplyPoint3x4(_points[i]);
                _face.SetVertices(_points);
                _hair.BakeMesh(_locks);
                _locks.GetVertices(_points);
                // Both meshes in upright bind axes. The collider lives only for the queries, never a physics step.
                _probe.sharedMesh = _face;
                _probe.enabled = true;
                foreach (var index in _sample)
                {
                    var p = hair.MultiplyPoint3x4(_points[index]);
                    var outward = new Vector3(p.x, 0f, p.z - 0.02f).normalized;
                    if (!_probe.Raycast(new Ray(p + 0.04f * outward, -outward), out var hit, 0.09f)) continue;
                    Hits++;
                    // The ray starts 40 mm outside the lock. A hit before the lock means penetration.
                    var gap = (hit.distance - 0.04f) * Mathf.Abs(Vector3.Dot(outward, hit.normal));
                    if (gap < Gap) (Gap, At, Frame) = (gap, p, frame);
                }
                _probe.enabled = false;
                _probe.sharedMesh = null;
            }

            internal void Release()
            {
                UnityEngine.Object.Destroy(_probe.gameObject);
                UnityEngine.Object.Destroy(_face);
                UnityEngine.Object.Destroy(_locks);
            }
        }

        /// <summary>Reads the hair after it has moved, every frame.</summary>
        [DefaultExecutionOrder(1300)]
        internal sealed class Meter : MonoBehaviour
        {
            internal HairChains Hair;
            internal FaceCheck Face;
            internal Transform Head;
            internal float Swing, Stray, Body, Arms, Step, Shake, Cost;
            internal string Where = "", Shaking = "", Detail = "", ArmDetail = "";
            internal int Frames, Caught;
            private int _caught;
            private Vector3[] _a, _b;
            private Vector3 _headA, _headB;
            private int _seen;
            private Mesh _baked;
            private readonly List<Vector3> _at = new List<Vector3>(), _out = new List<Vector3>();

            /// <summary>
            /// How far, in metres, the middle of a lock is under the clothes as they really are in this pose, and which: what the
            /// body is made of for the hair only comes near them. Slow, so only every sixth frame.
            /// </summary>
            internal float Cloth, FrontCloth;
            internal string Under = "", FrontUnder = "";

            private void Clothes()
            {
                if (!TryGetComponent<KayaRig>(out var rig)) return;
                _baked ??= new Mesh();
                var deep = new float[Hair.Points];
                var near = new float[Hair.Points];
                var name = new string[Hair.Points];
                for (var i = 0; i < near.Length; i++) near[i] = 0.05f * 0.05f;
                foreach (var piece in rig.Pieces)
                {
                    var skin = rig.Renderer(piece);
                    if (skin == null || !skin.enabled || !rig.IsWorn(piece) || piece.Contains("cabelo") || piece.Contains("chapeu") || piece == "rosto" || piece == "olhos" || piece == "corpo") continue;
                    skin.BakeMesh(_baked, true);
                    _baked.GetVertices(_at);
                    _baked.GetNormals(_out);
                    var place = skin.transform;
                    for (var i = 0; i < near.Length; i++)
                    {
                        var p = place.InverseTransformPoint(Hair.Point(i));
                        var best = -1;
                        for (var v = 0; v < _at.Count; v++)
                        {
                            var d = (_at[v] - p).sqrMagnitude;
                            if (d >= near[i]) continue;
                            near[i] = d;
                            best = v;
                        }

                        if (best < 0) continue;
                        deep[i] = Vector3.Dot(_at[best] - p, _out[best]);
                        name[i] = piece;
                    }
                }

                for (var c = 0; c < Hair.Chains; c++)
                {
                    var (first, count) = Hair.Chain(c);
                    var ahead = Hair.PlaceOf(c) == HairSim.Place.Front;
                    for (var i = first; i < first + count; i++)
                    {
                        if (deep[i] > (ahead ? FrontCloth : Cloth))
                        {
                            var what = $"{name[i]}, {Hair.NameOf(i)}, quadro {Frames}";
                            if (ahead) (FrontCloth, FrontUnder) = (deep[i], what);
                            else (Cloth, Under) = (deep[i], what);
                        }
                    }
                }
            }

            internal void Clear()
            {
                Swing = Stray = Body = Arms = Step = Shake = Cost = 0f;
                Frames = Caught = _caught = _seen = 0;
                Cloth = FrontCloth = 0f;
                Face?.Clear();
                Where = Under = FrontUnder = Detail = ArmDetail = "";
            }

            private void LateUpdate()
            {
                if (Hair == null || Time.deltaTime <= 0f) return;
                _a ??= new Vector3[Hair.Points];
                _b ??= new Vector3[Hair.Points];
                Frames++;
                Cost += Hair.Took;
                Swing = Mathf.Max(Swing, Hair.Swing);
                Stray = Mathf.Max(Stray, Hair.Stray());
                var deep = Hair.Depth(false, out var where);
                if (deep > Body) (Body, Where, Detail) = (deep, $"{where}, {Hair.NameOf(Hair.Deepest)}, quadro {Frames}", deep > 0.01f ? Hair.Report() : "");
                if (Frames % 6 == 1) Clothes();
                if (Frames % 3 == 1) Face?.Measure(Frames);
                deep = Hair.Depth(true, out where);
                if (deep > Arms) (Arms, ArmDetail) = (deep, deep > 0.015f ? $"{where}, {Hair.NameOf(Hair.Deepest)}, quadro {Frames}: {Hair.Report()}" : "");
                _caught = deep > 0.015f ? _caught + 1 : 0;
                Caught = Mathf.Max(Caught, _caught);
                // Seen from the head: how far each point goes in a frame, and how much of that it takes back in the next. A head that
                // jerks makes a lock that stays where it is seem to jerk too: only what trembles in the air as well trembles.
                var nod = Head.position - 2f * _headA + _headB;
                (_headA, _headB) = (Head.position, _headA);
                for (var i = 0; i < _a.Length; i++)
                {
                    var p = Hair.Point(i) - Head.position;
                    if (_seen > 0) Step = Mathf.Max(Step, (p - _a[i]).magnitude);
                    var turned = p - 2f * _a[i] + _b[i];
                    var back = Mathf.Min(turned.magnitude, (turned + nod).magnitude);
                    if (_seen > 1 && back > Shake) (Shake, Shaking) = (back, Hair.NameOf(i));
                    _b[i] = _a[i];
                    _a[i] = p;
                }

                _seen++;
            }
        }

        internal sealed class Session
        {
            private const int Rate = 60, Columns = 8, Wide = 300, High = 420;
            private static readonly int SunDirId = Shader.PropertyToID("_ZxSunDir");

            private readonly string _stem;
            private readonly string[] _args;
            internal readonly List<string> Errors = new List<string>();
            internal int Images { get; private set; }

            private RegionWorld _world;
            private PlayerMotor _motor;
            private CharacterRig _rig;
            private HairChains _hair;
            private Meter _meter;
            private Camera _lens;
            private Light _sun;
            private AtmosphereController _sky;
            private Vector3 _stage;
            private Keyboard _keys;
            private RenderTexture _target;

            internal Session(string stem, string[] args)
            {
                _stem = stem;
                _args = args;
            }

            private bool Wanted(string part)
            {
                var at = Array.IndexOf(_args, "-zxparte");
                return at < 0 || at + 1 >= _args.Length || Array.IndexOf(_args[at + 1].Split(','), part) >= 0;
            }

            internal IEnumerator Run()
            {
                Time.captureFramerate = Rate;
                Pilot.ScriptedMove = Vector2.zero;
                for (var i = 0; i < 140; i++) yield return null;
                if (Prepare())
                {
                    foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield, GearKind.Bow }) _world.Player.Unequip(kind);
                    if (Wanted("parada")) yield return Still();
                    if (Wanted("andar")) yield return Moving("andar", 0.5f, false, 0f);
                    if (Wanted("correr")) yield return Moving("correr", 1f, true, 8f);
                    if (Wanted("frear")) yield return Braking();
                    if (Wanted("girar")) yield return Turning();
                    if (Wanted("golpes")) yield return Blows();
                    if (Wanted("pulo")) yield return Jumping();
                    if (Wanted("agachar")) yield return Crouching();
                    if (Wanted("rolar")) yield return Rolling();
                    if (Wanted("vento")) yield return Windy();
                    if (Wanted("chuva")) yield return Rainy();
                    if (Wanted("escudo")) yield return Shielded();
                    if (Wanted("escalar")) yield return Climbing();
                    if (Wanted("planar")) yield return Gliding();
                    if (Wanted("nadar")) yield return Swimming();
                    if (_hair.Faults > 0) Errors.Add("a simulação perdeu um número e recomeçou " + _hair.Faults + " vezes");
                }

                Finish();
            }

            private bool Prepare()
            {
                _world = RegionWorld.Current;
                _motor = _world != null ? _world.Motor : null;
                var animator = _motor != null ? _motor.GetComponent<CharacterAnimator>() : null;
                _rig = animator != null ? animator.Rig : null;
                var main = Camera.main;
                _sky = AtmosphereController.Current;
                _sun = _sky != null ? _sky.Sun : null;
                if (_rig == null || main == null || _sun == null || _world.Player == null)
                {
                    Errors.Add("a captura precisa do herói no Vale, da câmera principal e do sol");
                    return false;
                }

                _hair = _rig.TryGetComponent<KayaRig>(out var worn) ? worn.Hair : null;
                if (_hair == null && Array.IndexOf(_args, "-zxensaio") >= 0 && _rig.TryGetComponent<KayaRig>(out var kaya)) _hair = HairRehearsal.Hang(kaya);
                if (_hair == null)
                {
                    Errors.Add("este herói não tem cadeias de cabelo (use -zxheroi para escolher outro)");
                    return false;
                }

                Debug.Log("Cabelo: " + _hair.Count + " cadeias, " + _hair.Bones + " ossos.");
                _meter = _rig.gameObject.AddComponent<Meter>();
                _meter.Hair = _hair;
                _meter.Head = _rig.Head;
                if (Array.IndexOf(_args, "-zxperto") >= 0 && _rig.TryGetComponent<KayaRig>(out var body)
                    && body.Renderer("rosto") is SkinnedMeshRenderer skin && body.HairShown is SkinnedMeshRenderer locks)
                {
                    // CharacterRig.Head is the pose control. The mesh is bound to the imported Head.
                    var bones = locks.bones;
                    var id = Array.FindIndex(bones, b => b != null && b.name == "Head");
                    if (id < 0 || id >= locks.sharedMesh.bindposeCount) Errors.Add("faltou o osso Head na malha do cabelo");
                    else _meter.Face = new FaceCheck(skin, locks, bones[id], id);
                }
                _sky.Set(10f, WeatherKind.Clear);
                if (_motor.CameraRig != null) _motor.CameraRig.enabled = false;
                var hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
                if (hud != null) hud.enabled = false;

                // Beside the valley road, 30 m up, like the body bench: room to run, and nothing of the world in the frame.
                var place = _world.WorldAt(500f, 112f) + new Vector3(-22f, 0f, 38f).normalized * 8f;
                _stage = place + Vector3.up * 30f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Piso da captura";
                floor.transform.localScale = new Vector3(44f, 1f, 44f);
                floor.transform.position = _stage + Vector3.down * 0.5f;
                Physics.SyncTransforms();

                _keys = InputSystem.AddDevice<Keyboard>();
                var copy = UnityEngine.Object.Instantiate(main.gameObject);
                copy.name = "Câmera da captura";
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
                return true;
            }

            // ------------------------------------------------------------ the situations

            private IEnumerator Still()
            {
                _hair.Calm = true;
                yield return Place(Vector3.zero, 0f, 120);
                var sheet = new Texture2D(4 * Wide, High, TextureFormat.RGB24, false);
                for (var side = 0; side < 4; side++) Shot(sheet, side, 0, 1, side * 90f);
                Save(sheet, "parada");
                // Standing still is how she is seen the most: the same two close sheets as the situations, all the way round.
                if (Array.IndexOf(_args, "-zxperto") >= 0)
                {
                    var near = new Texture2D(Columns * Wide, High, TextureFormat.RGB24, false);
                    for (var side = 0; side < Columns; side++) Shot(near, side, 0, 1, side * 360f / Columns, 0.95f);
                    Save(near, "parada-perto");
                }

                if (Array.IndexOf(_args, "-zxcostas") >= 0)
                {
                    var back = new Texture2D(Columns * Wide, High, TextureFormat.RGB24, false);
                    for (var side = 0; side < Columns; side++) Shot(back, side, 0, 1, 110f + side * 20f, 0.8f, true);
                    Save(back, "parada-costas");
                }

                _meter.Clear();
                for (var i = 0; i < 2 * Rate; i++) yield return null;
                Report("parada", 0f);
                Debug.Log($"Cabelo parada: tremor de {_meter.Shake * 1000f:F3} mm e passo de {_meter.Step * 1000f:F3} mm por quadro ({_meter.Shaking}).");
                if (_meter.Shake > 0.0005f) Errors.Add($"parada, treme {_meter.Shake * 1000f:F2} mm por quadro (limite 0,5)");
                _hair.Calm = false;
            }

            private IEnumerator Moving(string name, float stick, bool sprint, float least)
            {
                yield return Place(Vector3.back * 18f, 0f, 60);
                Pilot.ScriptedSprint = sprint;
                yield return Act(name, sprint ? 200 : 260, least, i => Go(Vector3.forward, stick), sprint ? 40 : 80);
            }

            private IEnumerator Braking()
            {
                yield return Place(Vector3.back * 18f, 0f, 60);
                Pilot.ScriptedSprint = true;
                Go(Vector3.forward, 1f);
                for (var i = 0; i < 110; i++) yield return null;
                Go(Vector3.zero, 0f);
                Pilot.ScriptedSprint = false;
                yield return Act("frear", 80, 0f, null);
            }

            private IEnumerator Turning()
            {
                yield return Place(Vector3.back * 12f, 0f, 60);
                Go(Vector3.forward, 1f);
                for (var i = 0; i < 80; i++) yield return null;
                Go(Vector3.back, 1f);
                yield return Act("girar", 64, 8f, null);
            }

            private IEnumerator Blows()
            {
                _world.Player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
                yield return Place(Vector3.back * 6f, 0f, 60);
                yield return Act("golpe-leve", 150, 8f, i => Pilot.ScriptedAttackPress = i == 0 || i == 40 || i == 72);
                Pilot.ScriptedAttackPress = false;
                yield return Place(Vector3.back * 6f, 0f, 90);
                yield return Act("golpe-pesado", 160, 8f, i => Pilot.ScriptedHeavyPress = i == 0);
                Pilot.ScriptedHeavyPress = false;
                Pilot.ScriptedSheathePress = true;
                yield return null;
                Pilot.ScriptedSheathePress = false;
                for (var i = 0; i < 90; i++) yield return null;
                _world.Player.Unequip(GearKind.Weapon);
            }

            private IEnumerator Jumping()
            {
                yield return Place(Vector3.back * 14f, 0f, 60);
                Pilot.ScriptedSprint = true;
                Go(Vector3.forward, 1f);
                for (var i = 0; i < 60; i++) yield return null;
                yield return Act("pulo", 84, 8f, i => Pilot.ScriptedJump = i == 0);
            }

            private IEnumerator Crouching()
            {
                yield return Place(Vector3.back * 6f, 0f, 60);
                yield return Act("agachar", 160, 0f, i =>
                {
                    InputSystem.QueueStateEvent(_keys, i < 3 ? new KeyboardState(Key.LeftCtrl) : new KeyboardState());
                    Go(Vector3.forward, i > 50 ? 0.7f : 0f);
                });
                if (!_motor.Crouching) Errors.Add("agachar: o herói não agachou");
                Go(Vector3.zero, 0f);
                InputSystem.QueueStateEvent(_keys, new KeyboardState(Key.LeftCtrl));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(_keys, new KeyboardState());
                for (var i = 0; i < 40; i++) yield return null;
            }

            private IEnumerator Rolling()
            {
                yield return Place(Vector3.back * 6f, 0f, 60);
                var dodged = false;
                yield return Act("rolar", 72, 8f, i =>
                {
                    dodged |= _motor.Dodging;
                    InputSystem.QueueStateEvent(_keys, i == 2 || i == 3 ? new KeyboardState(Key.C) : new KeyboardState());
                    Go(Vector3.forward, i < 8 ? 1f : 0f);
                });
                if (!dodged) Errors.Add("rolar: o herói não se esquivou");
            }

            private const float MostWindLean = 12f;

            /// <summary>
            /// The valley's everyday breeze and then a strong wind, both from his left and a little from the front, with the weather's own
            /// left out: five seconds of each. The fall on the back has to sway in it, lock after lock, and bend on its way down.
            /// A horse tail must not: past <see cref="MostWindLean"/> degrees the wind is lifting it.
            /// </summary>
            private IEnumerator Windy()
            {
                foreach (var (name, blow, least) in new[] { ("brisa", new Vector3(1.3f, 0f, -0.45f), 0.012f), ("vento", new Vector3(3.6f, 0f, -1.2f), 0.03f) })
                {
                    _hair.Calm = true;
                    // A tail that has just come down from a jump takes seconds to hang still again.
                    yield return Place(Vector3.zero, 0f, 300);
                    // Where every point hangs in still air, from the head; then how far the wind takes it, and how far it goes to and fro.
                    var rest = new Vector3[_hair.Points];
                    for (var i = 0; i < rest.Length; i++) rest[i] = _hair.Point(i) - _rig.Head.position;
                    var low = new float[_hair.Chains];
                    var high = new float[_hair.Chains];
                    for (var c = 0; c < low.Length; c++) (low[c], high[c]) = (float.MaxValue, float.MinValue);
                    float upper = 0f, lower = 0f;
                    var read = 0;
                    var tail = false;
                    var way = blow.normalized;
                    _hair.Blow = blow;
                    yield return Act(name, 300, 0f, frame =>
                    {
                        if (frame < 90) return;
                        read++;
                        for (var c = 0; c < _hair.Chains; c++)
                        {
                            if (_hair.PlaceOf(c) != HairSim.Place.Back && _hair.PlaceOf(c) != HairSim.Place.Nape && _hair.PlaceOf(c) != HairSim.Place.Tail) continue;
                            tail |= _hair.PlaceOf(c) == HairSim.Place.Tail;
                            var (first, count) = _hair.Chain(c);
                            int tip = first + count - 1, middle = first + count / 2;
                            var gone = Vector3.Dot(_hair.Point(tip) - _rig.Head.position - rest[tip], way);
                            // How far each half of the lock leans from the way it hangs: a board leans the same all the way down.
                            upper += Vector3.Angle(rest[middle] - rest[first], _hair.Point(middle) - _hair.Point(first));
                            lower += Vector3.Angle(rest[tip] - rest[middle], _hair.Point(tip) - _hair.Point(middle));
                            low[c] = Mathf.Min(low[c], gone);
                            high[c] = Mathf.Max(high[c], gone);
                        }
                    });
                    _hair.Blow = Vector3.zero;
                    _hair.Calm = false;
                    float sway = 0f, most = 0f;
                    var locks = 0;
                    for (var c = 0; c < low.Length; c++)
                    {
                        if (high[c] < low[c]) continue;
                        locks++;
                        sway += high[c] - low[c];
                        most = Mathf.Max(most, high[c] - low[c]);
                    }

                    if (locks == 0 || read == 0) continue;
                    sway /= locks;
                    upper /= locks * read;
                    lower /= locks * read;
                    Debug.Log($"Cabelo {name}: as pontas de trás vão e vêm {sway * 100f:F1} cm (a que mais, {most * 100f:F1}); a mecha inclina {upper:F1} graus até o meio e {lower:F1} do meio à ponta.");
                    // A horse tail has weight: the wind may stir it, not lift it.
                    if (tail)
                    {
                        if (Mathf.Max(upper, lower) > MostWindLean) Errors.Add($"{name}: o vento inclina o rabo {Mathf.Max(upper, lower):F1} graus (limite {MostWindLean:F0}): só o movimento pode levantá-lo");
                    }
                    else if (sway < least) Errors.Add($"{name}: as pontas de trás só vão e vêm {sway * 100f:F1} cm no vento (mínimo {least * 100f:F1})");
                }
            }

            private IEnumerator Rainy()
            {
                _sky.Set(10f, WeatherKind.Rain);
                yield return Place(Vector3.back * 16f, 0f, 90);
                yield return Act("chuva", 200, 0f, i => Go(Vector3.forward, i < 60 ? 0f : 1f));
                _sky.Set(10f, WeatherKind.Clear);
            }

            private IEnumerator Shielded()
            {
                _world.Player.TakeUpArms();
                yield return Place(Vector3.back * 16f, 0f, 120);
                yield return Act("escudo", 220, 0f, i => Go(Vector3.forward, i < 70 ? 0f : 1f));
                foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield, GearKind.Bow }) _world.Player.Unequip(kind);
            }

            private IEnumerator Climbing()
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Parede da captura";
                wall.transform.localScale = new Vector3(10f, 14f, 6f);
                wall.transform.position = _stage + new Vector3(0f, 1f, 5.3f);
                Physics.SyncTransforms();
                yield return Place(Vector3.zero, 0f, 60);
                for (var i = 0; i < 110; i++)
                {
                    Go(Vector3.forward, 1f);
                    yield return null;
                }

                var climbs = false;
                yield return Act("escalar", 150, 0f, i =>
                {
                    climbs |= _motor.Locomotion == Locomotion.Climbing;
                    Pilot.ScriptedMove = i > 70 && i < 110 ? new Vector2(0.9f, 0.3f) : Vector2.up;
                });
                if (!climbs) Errors.Add("escalar: o herói não subiu a parede");
                Go(Vector3.zero, 0f);
                UnityEngine.Object.Destroy(wall);
                yield return null;
            }

            private IEnumerator Gliding()
            {
                yield return Place(_world.WorldAt(570.5f, 700f, 0.16f) - _stage, 180f, 60);
                Pilot.ScriptedSprint = true;
                var glides = false;
                // The press in the air opens the glider. Where the hero touched down again before it, it was one more jump: press on.
                for (int i = 0, open = 0; i < 280 && open < 33; i++)
                {
                    Go(Vector3.back, 1f);
                    if (i == 66) Pilot.ScriptedSprint = false;
                    open = _motor.Locomotion == Locomotion.Gliding ? open + 1 : 0;
                    Pilot.ScriptedJump = open == 0 && i >= 67 && (i - 67) % 30 == 0;
                    yield return null;
                }

                Pilot.ScriptedJump = false;
                yield return Act("planar", 200, 0f, i =>
                {
                    glides |= _motor.Locomotion == Locomotion.Gliding;
                    Go(Quaternion.Euler(0f, 180f - Mathf.Clamp01((i - 60f) / 80f) * 70f, 0f) * Vector3.forward, 1f);
                });
                if (!glides) Errors.Add("planar: o herói não abriu o planador");
            }

            private IEnumerator Swimming()
            {
                yield return Swim();
                yield return Act("nadar", 320, 0f, i => Go(Vector3.forward, i < 200 ? 1f : 0f));

                // Worn out in deep water the hero stops and floats, his body rising from the crawl: four times, each at another moment
                // of the stroke.
                float deepest = 0f;
                for (var turn = 0; turn < 4; turn++)
                {
                    if (turn > 0) yield return Swim();
                    Go(Vector3.forward, 1f);
                    for (var i = 0; i < 11 * turn; i++) yield return null;
                    _meter.Clear();
                    var rests = 0;
                    for (var i = 0; i < 400 && rests < 90; i++)
                    {
                        if (rests == 0) _world.Player.Stamina.Drain(400f);
                        Go(Vector3.forward, 1f);
                        yield return null;
                        if (_motor.Spent) rests++;
                    }

                    if (rests < 90) Errors.Add("nadar: o herói cansado não ficou boiando");
                    if (_meter.Body < deepest) continue;
                    deepest = _meter.Body;
                    Report("cansado", 0f);
                }
            }

            /// <summary>Walks from the shore into the river until he swims.</summary>
            private IEnumerator Swim()
            {
                yield return Place(_world.WorldAt(765f, 311f, 0.17f) - _stage, 0f, 60);
                for (var i = 0; i < 900 && _motor.Locomotion != Locomotion.Swimming; i++)
                {
                    Go(Vector3.forward, 1f);
                    yield return null;
                }

                if (_motor.Locomotion != Locomotion.Swimming) Errors.Add("nadar: o herói não chegou à água funda");
                for (var i = 0; i < 90; i++) yield return null;
            }

            // ------------------------------------------------------------ the bench

            private Vector2 Stick(Vector3 way)
            {
                var yaw = _motor.CameraRig != null ? _motor.CameraRig.Yaw : 0f;
                way = Quaternion.Euler(0f, -yaw, 0f) * way;
                return new Vector2(way.x, way.z);
            }

            private void Go(Vector3 way, float stick) => Pilot.ScriptedMove = Stick(way) * stick;

            private IEnumerator Place(Vector3 from, float heading, int wait)
            {
                _world.Player.Stamina.Refill();
                Go(Vector3.zero, 0f);
                Pilot.ScriptedSprint = Pilot.ScriptedJump = false;
                BodyBench.Seat(_motor, _stage + from, Quaternion.Euler(0f, heading, 0f));
                for (var i = 0; i < wait; i++) yield return null;
            }

            /// <summary>
            /// Plays a situation and photographs it eight times, from his left side and from behind; with "-zxperto" also the chest, from
            /// three sides, and with "-zxcostas" the back from the shoulder blades to the hips, from behind and from both back quarters:
            /// where the ends of long hair meet the hem, which the whole body in a cell is too small to show.
            /// </summary>
            private IEnumerator Act(string name, int frames, float least, Action<int> drive, int skip = 0)
            {
                var sheet = new Texture2D(Columns * Wide, 2 * High, TextureFormat.RGB24, false);
                var near = Array.IndexOf(_args, "-zxperto") >= 0 ? new Texture2D(Columns * Wide, 3 * High, TextureFormat.RGB24, false) : null;
                var back = Array.IndexOf(_args, "-zxcostas") >= 0 ? new Texture2D(Columns * Wide, 3 * High, TextureFormat.RGB24, false) : null;
                _meter.Clear();
                var shot = 0;
                for (var i = 0; i < frames; i++)
                {
                    drive?.Invoke(i);
                    yield return null;
                    if (shot >= Columns || i < skip + (frames - skip - 1) * shot / (Columns - 1)) continue;
                    if (near != null)
                        for (var side = 0; side < 3; side++) Shot(near, shot, side, 3, side * 55f - 55f, 0.95f);
                    if (back != null)
                        for (var side = 0; side < 3; side++) Shot(back, shot, side, 3, 140f + side * 40f, 0.8f, true);
                    Shot(sheet, shot, 0, 2, -90f);
                    Shot(sheet, shot++, 1, 2, 180f);
                }

                Save(sheet, name);
                if (near != null) Save(near, name + "-perto");
                if (back != null) Save(back, name + "-costas");
                Report(name, least);
            }

            private void Report(string name, float least)
            {
                var m = _meter;
                Debug.Log($"Cabelo {name}: balanço {m.Swing:F1} graus, ponta a {m.Stray * 100f:F1} cm do repouso, entrou {m.Body * 1000f:F1} mm no corpo ({m.Where}) " +
                    $"e {m.Arms * 1000f:F1} mm nos braços ({m.Caught} quadros seguidos), custo {m.Cost / Mathf.Max(1, m.Frames):F3} ms.");
                Debug.Log($"Cabelo {name}: sob a roupa, {m.FrontCloth * 1000f:F1} mm na frente ({m.FrontUnder}) e {m.Cloth * 1000f:F1} mm no resto ({m.Under}).");
                if (m.Frames == 0) Errors.Add(name + ": nada foi medido");
                if (m.Face != null)
                {
                    var f = m.Face;
                    Debug.Log($"Cabelo {name}: folga no rosto {f.Gap * 1000:F2} mm em {f.At:F4}, quadro {f.Frame}, {f.Hits} amostras.");
                    if (f.Hits == 0) Errors.Add(name + ": faltou medir a franja e as laterais");
                    else if (f.Gap < -0.0001f) Errors.Add($"{name}: cabelo entra {-f.Gap * 1000:F2} mm no rosto");
                }
                if (m.Swing < least) Errors.Add($"{name}: o cabelo só balança {m.Swing:F1} graus (mínimo {least:F0})");
                if (m.Body > 0.015f) Errors.Add($"{name}: o cabelo entra {m.Body * 1000f:F1} mm no corpo, em {m.Where} (limite 15)");
                // Near the limit or past it: where the part of the body and the whole chain stood, to see what held the lock in.
                if (m.Detail.Length > 0) Debug.Log($"Cabelo {name}: no quadro em que mais entrou, {m.Detail}.");
                if (m.ArmDetail.Length > 0) Debug.Log($"Cabelo {name}: no quadro em que mais entrou num braço, {m.ArmDetail}.");
                // An arm swung through the hair is let through for an instant; a lock may not stay inside it.
                if (m.Caught > Rate / 4) Errors.Add($"{name}: uma mecha fica {m.Caught} quadros dentro de um braço");
                if (float.IsNaN(m.Swing) || float.IsNaN(m.Stray)) Errors.Add(name + ": número perdido");
            }

            /// <summary>One cell: the whole body, only the chest and the head, or only the back, from a bearing around the hero (0 in front, 90 on his right).</summary>
            private void Shot(Texture2D sheet, int column, int row, int rows, float bearing, float size = 2.5f, bool waist = false)
            {
                const float distance = 5f;
                var focus = _motor.transform.position + Vector3.up * 0.95f;
                if (size < 1f) focus = waist ? _rig.Hips.position + Vector3.up * 0.12f : _rig.Head.position + Vector3.down * 0.18f;
                if (_motor.Locomotion == Locomotion.Swimming) focus = _rig.Head.position;
                var ahead = Vector3.ProjectOnPlane(_rig.transform.forward, Vector3.up).normalized;
                var toward = Quaternion.Euler(0f, bearing, 0f) * ahead + Vector3.up * 0.08f;
                toward = toward.normalized;
                var rotation = Quaternion.LookRotation(-toward, Vector3.up);
                _lens.transform.SetPositionAndRotation(focus + toward * distance, rotation);
                _lens.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(size * 0.5f / distance);
                _lens.nearClipPlane = distance - 1.6f;

                // The light follows the lens, from its upper left, so every view reads the form.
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
                File.WriteAllBytes(_stem + "-" + name + ".jpg", sheet.EncodeToJPG(92));
                UnityEngine.Object.Destroy(sheet);
                Images++;
            }

            private void Finish()
            {
                Pilot.ScriptedMove = null;
                Pilot.ScriptedSprint = Pilot.ScriptedJump = false;
                Time.captureFramerate = 0;
                if (_keys != null) InputSystem.RemoveDevice(_keys);
                if (_target != null) _target.Release();
                if (_meter != null) _meter.Face?.Release();
                foreach (var error in Errors) Debug.LogError("Cabelo: " + error);
                Debug.Log("Cabelo: captura com " + Images + " imagens e " + Errors.Count + " erros.");
                Application.Quit(Errors.Count == 0 && Images > 0 ? 0 : 1);
            }
        }
    }

    /// <summary>
    /// A stand-in head of long hair for a body whose own has not been modelled: 18 locks of the shape and the length the
    /// real one has (fringe, temples, two long locks before the shoulders, eight down the back to the hips) and the body
    /// they lie on, sized from the joints. For the tests and for "-zxensaio".
    /// </summary>
    internal static class HairRehearsal
    {
        internal static (HairChainData[] chains, List<Vector3[]> joints, HairColliderData[] body) Design(Func<string, Vector3> joint)
        {
            Vector3 head = joint("Head"), chest = joint("Spine2"), hips = joint("Hips"), neck = joint("Neck");
            var skull = head + new Vector3(0f, 0.105f, 0.012f);
            var chains = new List<HairChainData>();
            var lines = new List<Vector3[]>();
            void Lock(string name, string place, float stiff, float tip, float thick, Vector3[] line, params string[] beside)
            {
                var bones = new string[line.Length - 1];
                var radii = new float[line.Length];
                for (var i = 0; i < bones.Length; i++) bones[i] = "Cabelo" + name + "_" + (i + 1);
                for (var i = 0; i < radii.Length; i++) radii[i] = thick * Mathf.Lerp(1f, 0.45f, i / (radii.Length - 1f));
                var end = line[line.Length - 1];
                chains.Add(new HairChainData { nome = name, lugar = place, ossos = bones, raios = radii, ponta = new[] { end.x, end.y, end.z }, rigidez = stiff, rigidez_ponta = tip, vizinhas = beside });
                lines.Add(line);
            }

            for (var i = 0; i < 5; i++)
            {
                var x = (i - 2) * 0.026f;
                var z = 0.012f * Mathf.Abs(i - 2);
                Lock("Franja" + (i + 1), "franja", 0f, 0f, 0.012f, new[]
                {
                    skull + new Vector3(x, 0.083f, 0.052f - z), skull + new Vector3(x * 1.2f, 0.058f, 0.092f - z), skull + new Vector3(x * 1.3f, 0.022f, 0.106f - z),
                    skull + new Vector3(x * 1.35f, -0.012f, 0.107f - z),
                });
            }

            for (var side = -1; side <= 1; side += 2)
            {
                var s = side < 0 ? "E" : "D";
                Lock("Lateral" + s, "lateral", 0f, 0f, 0.012f, new[]
                {
                    skull + new Vector3(side * 0.082f, 0.050f, 0.050f), skull + new Vector3(side * 0.094f, 0.005f, 0.056f), skull + new Vector3(side * 0.095f, -0.045f, 0.056f),
                    skull + new Vector3(side * 0.088f, -0.092f, 0.056f),
                });
                Lock("Mecha" + s, "mecha", 0f, 0f, 0.018f, Rope(7, new[]
                {
                    skull + new Vector3(side * 0.080f, 0.060f, 0.022f), skull + new Vector3(side * 0.102f, 0f, 0.026f), new Vector3(side * 0.104f, neck.y + 0.03f, head.z + 0.045f),
                    new Vector3(side * 0.100f, chest.y + 0.02f, chest.z + 0.128f), new Vector3(side * 0.094f, chest.y - 0.09f, chest.z + 0.150f), new Vector3(side * 0.086f, chest.y - 0.22f, chest.z + 0.148f),
                }));
            }

            const int back = 9;
            for (var i = 0; i < back; i++)
            {
                var angle = (i - (back - 1) * 0.5f) * 20f * Mathf.Deg2Rad;
                float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle), low = Mathf.Max(cos, 0.72f);
                Vector3 At(float y, float wide, float deep, float middle) => new Vector3(sin * wide, y, middle - low * deep);
                var length = 0.05f * Mathf.Abs(i - (back - 1) * 0.5f);
                Lock("Costas" + (i + 1), i == 4 ? "nuca" : "costas", 0f, 0f, 0.026f, Rope(9, new[]
                {
                    skull + new Vector3(sin * 0.086f, 0.045f, -cos * 0.080f), skull + new Vector3(sin * 0.108f, -0.03f, -cos * 0.104f), At(neck.y + 0.02f, 0.118f, 0.110f, neck.z),
                    At(chest.y + 0.03f, 0.145f, 0.142f, chest.z), At(chest.y - 0.12f, 0.165f, 0.156f, chest.z), At(hips.y + 0.10f, 0.175f, 0.150f, hips.z), At(hips.y - 0.06f + length, 0.180f, 0.165f, hips.z),
                }), i > 0 ? new[] { "Costas" + i } : new string[0]);
            }

            var body = new List<HairColliderData>();
            void Part(string bone, Vector3 a, Vector3 b, float ra, float rb) =>
                body.Add(new HairColliderData { osso = bone, a = new[] { a.x, a.y, a.z }, b = new[] { b.x, b.y, b.z }, raio_a = ra, raio_b = rb });
            Part("Head", skull + new Vector3(0f, 0.008f, 0.006f), skull + new Vector3(0f, -0.045f, 0.022f), 0.088f, 0.066f);
            Part("Neck", neck + new Vector3(0f, -0.02f, 0.004f), head + new Vector3(0f, 0.02f, 0f), 0.056f, 0.052f);
            Part("Spine2", chest + new Vector3(-0.075f, 0.02f, 0.012f), chest + new Vector3(0.075f, 0.02f, 0.012f), 0.108f, 0.108f);
            Vector3 waist = joint("Spine1"), belly = joint("Spine");
            Part("Spine1", waist + new Vector3(-0.055f, 0.02f, 0.012f), waist + new Vector3(0.055f, 0.02f, 0.012f), 0.108f, 0.108f);
            Part("Spine", belly + new Vector3(-0.055f, 0.03f, 0.008f), belly + new Vector3(0.055f, 0.03f, 0.008f), 0.102f, 0.102f);
            Part("Hips", hips + new Vector3(-0.07f, -0.01f, -0.008f), hips + new Vector3(0.07f, -0.01f, -0.008f), 0.118f, 0.118f);
            foreach (var s in new[] { "Left", "Right" })
            {
                Part(s + "Shoulder", joint(s + "Shoulder"), joint(s + "Arm"), 0.052f, 0.056f);
                Part(s + "Arm", joint(s + "Arm"), joint(s + "ForeArm"), 0.052f, 0.043f);
                Part(s + "ForeArm", joint(s + "ForeArm"), joint(s + "Hand"), 0.042f, 0.030f);
                Part(s + "Hand", joint(s + "Hand"), joint(s + "Hand") + (joint(s + "Hand") - joint(s + "ForeArm")).normalized * 0.10f, 0.034f, 0.034f);
                Part(s + "UpLeg", joint(s + "UpLeg"), joint(s + "Leg"), 0.092f, 0.062f);
                Part(s + "Leg", joint(s + "Leg"), joint(s + "Foot"), 0.060f, 0.045f);
            }

            return (chains.ToArray(), lines, body.ToArray());
        }

        /// <summary>
        /// Hangs the stand-in hair on the hero as he stands in the game: his bones go back to the bind pose for a moment, as
        /// <see cref="HairChains.Fit"/> asks, get the new ones under the head, and return to where they were.
        /// </summary>
        internal static HairChains Hang(KayaRig rig)
        {
            var root = rig.transform;
            var held = (root.position, root.rotation);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var own = new List<(Transform bone, Vector3 at, Quaternion turn)>();
            var bind = new Dictionary<Transform, Matrix4x4>();
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                var poses = skin.sharedMesh.bindposes;
                var bones = skin.bones;
                for (var i = 0; i < bones.Length && i < poses.Length; i++)
                    if (bones[i] != null && !bind.ContainsKey(bones[i])) bind[bones[i]] = skin.transform.localToWorldMatrix * poses[i].inverse;
                if (skin.name.ToLowerInvariant().Contains("cabelo")) skin.enabled = false;
            }

            // Parents first: a child is put in the world after what carries it.
            foreach (var bone in rig.Bones["Hips"].GetComponentsInChildren<Transform>(true))
            {
                own.Add((bone, bone.localPosition, bone.localRotation));
                if (bind.TryGetValue(bone, out var m)) bone.SetPositionAndRotation(m.GetPosition(), m.rotation);
            }

            var (chains, joints, body) = Design(name => root.InverseTransformPoint(rig.Bones[name].position));
            Build(rig.Bones["Head"], root, chains, joints, (Dictionary<string, Transform>)rig.Bones);
            var hair = HairChains.Fit(root.gameObject, rig, chains, body);
            foreach (var (bone, at, turn) in own)
            {
                bone.localPosition = at;
                bone.localRotation = turn;
            }

            root.SetPositionAndRotation(held.position, held.rotation);
            return hair;
        }

        /// <summary>The bones of the locks under the head, each along its stretch, and a tube over each lock so that it can be seen.</summary>
        internal static void Build(Transform head, Transform root, HairChainData[] chains, List<Vector3[]> joints, Dictionary<string, Transform> bones)
        {
            var paint = Shader.Find("Zeldexile/ToonOutlineTextured");
            var dye = new Texture2D(1, 1);
            dye.SetPixel(0, 0, new Color(0.16f, 0.13f, 0.20f));
            dye.Apply();
            const int sides = 8;
            for (var c = 0; c < chains.Length; c++)
            {
                var line = joints[c];
                var own = new Transform[line.Length - 1];
                var parent = head;
                for (var i = 0; i < own.Length; i++)
                {
                    var bone = new GameObject(chains[c].ossos[i]).transform;
                    bone.SetParent(parent, false);
                    bone.SetPositionAndRotation(root.TransformPoint(line[i]), root.rotation * Quaternion.FromToRotation(Vector3.up, line[i + 1] - line[i]));
                    bones[bone.name] = parent = own[i] = bone;
                }

                if (paint == null) continue;
                var tube = new GameObject("Mecha de ensaio " + chains[c].nome).AddComponent<SkinnedMeshRenderer>();
                tube.transform.SetParent(root, false);
                var points = new List<Vector3>();
                var normals = new List<Vector3>();
                var weights = new List<BoneWeight>();
                var faces = new List<int>();
                for (var j = 0; j < line.Length; j++)
                {
                    var way = (line[Mathf.Min(j + 1, line.Length - 1)] - line[Mathf.Max(j - 1, 0)]).normalized;
                    var across = Quaternion.FromToRotation(Vector3.up, way);
                    for (var s = 0; s < sides; s++)
                    {
                        var away = across * (Quaternion.Euler(0f, 360f * s / sides, 0f) * Vector3.forward);
                        points.Add(line[j] + away * chains[c].raios[j]);
                        normals.Add(away);
                        weights.Add(new BoneWeight { boneIndex0 = Mathf.Max(0, j - 1), weight0 = j == 0 ? 1f : 0.5f, boneIndex1 = Mathf.Min(j, own.Length - 1), weight1 = j == 0 ? 0f : 0.5f });
                        if (j == 0) continue;
                        int a = (j - 1) * sides + s, b = (j - 1) * sides + (s + 1) % sides, d = a + sides, e = b + sides;
                        faces.AddRange(new[] { a, b, d, b, e, d });
                    }
                }

                var mesh = new Mesh { name = tube.name };
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, new Vector2[points.Count]);
                mesh.boneWeights = weights.ToArray();
                mesh.SetTriangles(faces, 0);
                mesh.bindposes = Array.ConvertAll(own, bone => bone.worldToLocalMatrix * root.localToWorldMatrix);
                mesh.RecalculateBounds();
                tube.sharedMesh = mesh;
                tube.bones = own;
                tube.rootBone = head;
                tube.updateWhenOffscreen = true;
                tube.sharedMaterial = new Material(paint) { mainTexture = dye };
            }
        }

        /// <summary>Evenly spaced joints along a smooth line through these points.</summary>
        private static Vector3[] Rope(int bones, Vector3[] through)
        {
            const int fine = 24;
            var line = new List<Vector3>();
            for (var i = 0; i + 1 < through.Length; i++)
            {
                Vector3 a = through[Mathf.Max(0, i - 1)], b = through[i], c = through[i + 1], d = through[Mathf.Min(through.Length - 1, i + 2)];
                for (var k = 0; k < fine; k++)
                {
                    var t = k / (float)fine;
                    line.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)));
                }
            }

            line.Add(through[through.Length - 1]);
            var total = 0f;
            for (var i = 1; i < line.Count; i++) total += Vector3.Distance(line[i - 1], line[i]);
            var joints = new Vector3[bones + 1];
            joints[0] = line[0];
            var run = 0f;
            var at = 1;
            for (var j = 1; j <= bones; j++)
            {
                var want = total * j / bones;
                while (at < line.Count - 1 && run + Vector3.Distance(line[at - 1], line[at]) < want) run += Vector3.Distance(line[at - 1], line[at++]);
                var step = Vector3.Distance(line[at - 1], line[at]);
                joints[j] = Vector3.Lerp(line[at - 1], line[at], step > 1e-6f ? (want - run) / step : 1f);
            }

            return joints;
        }
    }
}
