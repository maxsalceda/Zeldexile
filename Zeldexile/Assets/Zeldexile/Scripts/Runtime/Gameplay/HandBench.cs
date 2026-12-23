using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Pilot = Zeldexile.Player.PlayerInputReader;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot dir/maos.png -zxmaos": the valley hero without gear on a stage 30 m up, forearms held forward with
    /// the thumbs up, the "Dedos" joints at open, relaxed, half closed, grip and fist. Each hand is shot through a
    /// long lens from the palm, the back, both edges and the fingertips against a gray card, and the skinned surface
    /// (BakeMesh, as drawn) is measured: how far each fingertip leaves its finger's flexion plane, how the fist
    /// closes on the palm, where the knuckles line up, how the two hands mirror each other, whether bending one
    /// finger alone drags its neighbours, and where each joint's weight blend sits against the joint. Writes JPGs,
    /// maos-metricas.csv and maos-resumo.txt, then quits.
    /// </summary>
    internal static class HandBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxmaos", path => new Session(path).Run());

        private static Quaternion X(float degrees) => Quaternion.AngleAxis(degrees, Vector3.right);
        private static Quaternion Y(float degrees) => Quaternion.AngleAxis(degrees, Vector3.up);
        private static Quaternion Z(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);

        private static readonly string[] Digits = { "Index", "Middle", "Ring", "Pinky" };

        /// <summary>Forearms forward and level, thumbs up, hands apart so every view sees one hand alone.</summary>
        internal static Pose Held(float fingers) => new Pose
        {
            Hips = Quaternion.identity, Torso = Quaternion.identity, Head = Quaternion.identity, Jaw = Quaternion.identity,
            ArmL = X(-25f) * Z(-30f), ArmR = X(-25f) * Z(30f),
            ElbowL = X(-80f), ElbowR = X(-80f),
            WristL = Quaternion.identity, WristR = Quaternion.identity,
            FingersL = X(fingers), FingersR = X(fingers),
            LegL = Z(-2f), LegR = Z(2f), KneeL = X(3f), KneeR = X(3f), AnkleL = Y(-6f), AnkleR = Y(6f),
            ToesL = Quaternion.identity, ToesR = Quaternion.identity
        };

        /// <summary>Bends one finger after the skin driver, before the frame is drawn.</summary>
        [DefaultExecutionOrder(1250)]
        private sealed class Bender : MonoBehaviour
        {
            public Transform[] Bones;
            public Vector3 Axis;
            public float[] Angles;

            private void LateUpdate()
            {
                if (Bones == null) return;
                for (var i = 0; i < Bones.Length; i++)
                    Bones[i].rotation = Quaternion.AngleAxis(Angles[i], Axis) * Bones[i].rotation;
            }
        }

        private sealed class Watchdog : MonoBehaviour
        {
            public float Deadline;

            private void Update()
            {
                if (Time.realtimeSinceStartup < Deadline) return;
                Debug.LogError("Hand bench: watchdog stopped a bench that did not finish.");
                enabled = false;
                Application.Quit(2);
            }
        }

        /// <summary>One hand: its bones, the frame read with the fingers flat, and each finger's vertices.</summary>
        private sealed class Hand
        {
            public string Side;
            public float Sign;
            public Transform Wrist, Thumb4;
            public readonly Transform[][] Fingers = new Transform[4][];
            public readonly int[] BoneOf = new int[4 * 3];
            public int WristBone = -1;
            public Vector3 Palm, Along, Across;
            public readonly Vector3[] Plane = new Vector3[4];
            public readonly List<int>[] Own = new List<int>[4];
            public readonly List<int>[] Tip = new List<int>[4];
            public readonly List<int>[] Pad = new List<int>[4];
            public readonly List<int> PalmSkin = new List<int>();
            // The thumb's skin, and its last 12 mm (the pad and the tip).
            public readonly List<int> ThumbSkin = new List<int>();
            public readonly List<int> ThumbPad = new List<int>();
            public readonly Vector3[] TipRest = new Vector3[4];
            // The same, in the hand's own frame (mm): the hand may turn a little between poses.
            public readonly Vector3[] TipLocal = new Vector3[4];
            public readonly Vector3[] PlaneLocal = new Vector3[4];
            public readonly Quaternion[,] Flat = new Quaternion[4, 3];
            // Thumb1 to Thumb3, their turn against the wrist with the hand flat, and the skin Thumb2 and Thumb3 carry.
            public readonly Transform[] ThumbBones = new Transform[3];
            public readonly Quaternion[] ThumbFlat = new Quaternion[3];
            public readonly List<int> ThumbDistal = new List<int>();
            // The back of each knuckle: the skin within 6 mm of it along the finger, on the back of the hand.
            public readonly List<int>[] Knuckle = new List<int>[4];
        }

        private sealed class Session
        {
            private const int Px = 560;
            private const float Fov = 8f;
            private static readonly int SunDirId = Shader.PropertyToID("_ZxSunDir");
            private static readonly (string name, float curl)[] States =
                { ("aberta", 8f), ("relaxada", -18f), ("meia", -45f), ("pegada", -75f), ("punho", -95f) };
            private static readonly string[] ViewNames = { "palma", "dorso", "radial", "ulnar", "pontas" };

            private readonly string _stem;
            private readonly StringBuilder _csv = new StringBuilder();
            private readonly StringBuilder _report = new StringBuilder();
            private readonly List<string> _errors = new List<string>();
            private RegionWorld _world;
            private Zeldexile.Player.PlayerMotor _motor;
            private CharacterAnimator _animator;
            private CharacterRig _rig;
            private SkinnedMeshRenderer _body;
            private BoneWeight[] _weights;
            private Transform[] _bones;
            private Camera _lens;
            private Light _sun;
            private Transform _card;
            private RenderTexture _target;
            private Vector3[] _flat, _flatNormals;
            private Hand[] _hands;
            private int _images;
            private float _floorY;
            private Vector3 _home;
            private Quaternion _sunRotation;
            private Vector4 _sunDir;

            public Session(string path)
            {
                _stem = Path.ChangeExtension(path, null);
            }

            public IEnumerator Run()
            {
                Time.captureFramerate = 30;
                Pilot.ScriptedMove = Vector2.zero;
                var dog = new GameObject("Vigia da bancada das maos").AddComponent<Watchdog>();
                dog.Deadline = Time.realtimeSinceStartup + 300f;
                UnityEngine.Object.DontDestroyOnLoad(dog.gameObject);
                for (var i = 0; i < 72; i++) yield return null;
                if (!Prepare())
                {
                    Finish();
                    yield break;
                }

                var player = _world.Player;
                player.Unequip(GearKind.Weapon);
                player.Unequip(GearKind.Shield);
                player.Unequip(GearKind.Bow);
                for (var i = 0; i < 40; i++) yield return null;

                _csv.AppendLine("estado,mao,dedo,metrica,valor");
                var contacts = HeroHands.Contacts;
                if (contacts != null)
                    _report.AppendLine(Invariant($"contato com a palma (fracao do punho fechado): Index {contacts[0]:F3} Middle {contacts[1]:F3} Ring {contacts[2]:F3} Pinky {contacts[3]:F3}"));
                var a = HeroHands.ThumbBase;
                var b = HeroHands.ThumbBend;
                var turns = HeroHands.ThumbFist;
                _report.AppendLine(Invariant($"polegar no punho fechado (referencial da mao esquerda): Thumb1 {turns[0]:F1} graus em ({a.x:F3},{a.y:F3},{a.z:F3}), Thumb2 {turns[1]:F1} e Thumb3 {turns[2]:F1} graus em ({b.x:F3},{b.y:F3},{b.z:F3})"));
                var table = HeroHands.ThumbProgress;
                var limits = new StringBuilder("polegar: parcela dessa pose a cada 5 graus da mao (0..95):");
                for (var i = 0; i < table.Length; i++) limits.Append(Invariant($" {5 * i}>{table[i]:F2}"));
                _report.AppendLine(limits.ToString());
                // Flat fingers first: the reference every other state is measured against.
                yield return Hold(0f);
                _flat = Bake(out _flatNormals);
                foreach (var hand in _hands) Read(hand);
                Joints();
                Blends();
                Loops();
                foreach (var (name, curl) in States)
                {
                    yield return Hold(curl);
                    var now = Bake(out var normals);
                    Measure(name, curl, now, normals);
                    Shoot(_stem + "-" + name + ".jpg");
                }

                yield return Hold(0f);
                yield return Drag();
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-zxmaosdump") >= 0) yield return Dump();
                Finish();
            }

            /// <summary>
            /// "-zxmaosdump": the hand skin (flat pose, weights, triangles) and, every 5 degrees of the "Dedos" joint,
            /// every hand bone and the skin as drawn, for measuring and prototyping outside the game (maos-malha.json).
            /// </summary>
            private IEnumerator Dump()
            {
                var names = new List<string>();
                var mine = new HashSet<int>();
                for (var i = 0; i < _bones.Length; i++)
                {
                    names.Add(_bones[i] != null ? RestPose.Bare(_bones[i].name) : "");
                    if (_bones[i] == null) continue;
                    foreach (var hand in _hands)
                        if (_bones[i] == hand.Wrist || _bones[i].IsChildOf(hand.Wrist)) mine.Add(i);
                }
                var keep = new List<int>();
                for (var v = 0; v < _flat.Length; v++)
                {
                    var w = _weights[v];
                    if ((w.weight0 > 0f && mine.Contains(w.boneIndex0)) || (w.weight1 > 0f && mine.Contains(w.boneIndex1)) ||
                        (w.weight2 > 0f && mine.Contains(w.boneIndex2)) || (w.weight3 > 0f && mine.Contains(w.boneIndex3)))
                        keep.Add(v);
                }
                var slot = new Dictionary<int, int>();
                for (var i = 0; i < keep.Count; i++) slot[keep[i]] = i;
                string V(Vector3 p) => Invariant($"[{p.x:R},{p.y:R},{p.z:R}]");
                string Q(Quaternion q) => Invariant($"[{q.x:R},{q.y:R},{q.z:R},{q.w:R}]");
                var json = new StringBuilder("{\n\"names\":[");
                for (var i = 0; i < names.Count; i++) json.Append(i > 0 ? "," : "").Append('"').Append(names[i]).Append('"');
                json.Append("],\n\"hand_bones\":[");
                var first = true;
                foreach (var i in mine)
                {
                    json.Append(first ? "" : ",").Append(i);
                    first = false;
                }
                json.Append("],\n\"vertex\":[");
                for (var i = 0; i < keep.Count; i++) json.Append(i > 0 ? "," : "").Append(keep[i]);
                json.Append("],\n\"flat\":[");
                for (var i = 0; i < keep.Count; i++) json.Append(i > 0 ? "," : "").Append(V(_flat[keep[i]]));
                json.Append("],\n\"normal\":[");
                for (var i = 0; i < keep.Count; i++) json.Append(i > 0 ? "," : "").Append(V(_flatNormals[keep[i]]));
                var rest = _body.sharedMesh.vertices;
                json.Append("],\n\"mesh\":[");
                for (var i = 0; i < keep.Count; i++) json.Append(i > 0 ? "," : "").Append(V(rest[keep[i]]));
                json.Append("],\n\"weights\":[");
                for (var i = 0; i < keep.Count; i++)
                {
                    var w = _weights[keep[i]];
                    json.Append(i > 0 ? "," : "").Append(Invariant($"[{w.boneIndex0},{w.weight0:R},{w.boneIndex1},{w.weight1:R},{w.boneIndex2},{w.weight2:R},{w.boneIndex3},{w.weight3:R}]"));
                }
                json.Append("],\n\"triangles\":[");
                var tris = _body.sharedMesh.triangles;
                first = true;
                for (var t = 0; t < tris.Length; t += 3)
                {
                    if (!slot.TryGetValue(tris[t], out var a) || !slot.TryGetValue(tris[t + 1], out var b) || !slot.TryGetValue(tris[t + 2], out var c)) continue;
                    json.Append(first ? "" : ",").Append(Invariant($"[{a},{b},{c}]"));
                    first = false;
                }
                json.Append("],\n\"bindposes\":{");
                var binds = _body.sharedMesh.bindposes;
                first = true;
                foreach (var i in mine)
                {
                    var m = binds[i];
                    json.Append(first ? "" : ",").Append(Invariant($"\"{i}\":[{m.m00:R},{m.m01:R},{m.m02:R},{m.m03:R},{m.m10:R},{m.m11:R},{m.m12:R},{m.m13:R},{m.m20:R},{m.m21:R},{m.m22:R},{m.m23:R}]"));
                    first = false;
                }
                json.Append("},\n\"frames\":{");
                for (var h = 0; h < 2; h++)
                {
                    var hand = _hands[h];
                    json.Append(h > 0 ? "," : "").Append($"\"{hand.Side}\":{{\"wrist\":{V(hand.Wrist.position)},\"across\":{V(hand.Across)},\"along\":{V(hand.Along)},\"palm\":{V(hand.Palm)}}}");
                }
                json.Append("},\n\"states\":[");
                var curls = new List<float> { 10f };
                for (var c = 0; c <= 95; c += 5) curls.Add(-c);
                for (var s = 0; s < curls.Count; s++)
                {
                    yield return Hold(curls[s]);
                    var now = Bake(out _);
                    json.Append(s > 0 ? ",\n" : "").Append(Invariant($"{{\"curl\":{curls[s]:R},\"bones\":{{"));
                    first = true;
                    foreach (var i in mine)
                    {
                        json.Append(first ? "" : ",").Append($"\"{i}\":{{\"p\":{V(_bones[i].position)},\"q\":{Q(_bones[i].rotation)}}}");
                        first = false;
                    }
                    json.Append("},\"skin\":[");
                    for (var i = 0; i < keep.Count; i++) json.Append(i > 0 ? "," : "").Append(V(now[keep[i]]));
                    json.Append("]}");
                }
                json.Append("]\n}\n");
                File.WriteAllText(_stem + "-malha.json", json.ToString());
                yield return Hold(0f);
            }

            private bool Prepare()
            {
                _world = RegionWorld.Current;
                _motor = _world != null ? _world.Motor : null;
                _animator = _motor != null ? _motor.GetComponent<CharacterAnimator>() : null;
                _rig = _animator != null ? _animator.Rig : null;
                var main = Camera.main;
                var sky = Zeldexile.World.Atmosphere.AtmosphereController.Current;
                _sun = sky != null ? sky.Sun : null;
                if (_rig == null || main == null || _sun == null || _world.Player == null || _rig.FingersL == null || _rig.FingersR == null)
                {
                    _errors.Add("a bancada das maos precisa do heroi do Vale, da camera principal e do sol");
                    return false;
                }

                foreach (var skin in _motor.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (skin.sharedMesh != null && (_body == null || skin.sharedMesh.vertexCount > _body.sharedMesh.vertexCount)) _body = skin;
                if (_body == null)
                {
                    _errors.Add("sem malha do corpo");
                    return false;
                }

                _weights = _body.sharedMesh.boneWeights;
                _bones = _body.bones;
                var named = new Dictionary<string, Transform>();
                foreach (var t in _rig.GetComponentsInChildren<Transform>(true))
                {
                    var bare = RestPose.Bare(t.name);
                    if (!named.ContainsKey(bare)) named[bare] = t;
                }

                _hands = new Hand[2];
                for (var h = 0; h < 2; h++)
                {
                    var side = h == 0 ? "Left" : "Right";
                    var hand = new Hand { Side = h == 0 ? "esq" : "dir", Sign = h == 0 ? -1f : 1f };
                    named.TryGetValue(side + "Hand", out hand.Wrist);
                    named.TryGetValue(side + "HandThumb4", out hand.Thumb4);
                    for (var k = 0; k < 3; k++) named.TryGetValue(side + "HandThumb" + (k + 1), out hand.ThumbBones[k]);
                    hand.WristBone = Array.IndexOf(_bones, hand.Wrist);
                    for (var f = 0; f < 4; f++)
                    {
                        hand.Fingers[f] = new Transform[4];
                        for (var k = 0; k < 4; k++)
                        {
                            named.TryGetValue(side + "Hand" + Digits[f] + (k + 1), out var bone);
                            if (bone == null)
                            {
                                _errors.Add("falta o osso " + side + "Hand" + Digits[f] + (k + 1));
                                return false;
                            }

                            hand.Fingers[f][k] = bone;
                            if (k < 3) hand.BoneOf[f * 3 + k] = Array.IndexOf(_bones, bone);
                        }
                    }

                    if (hand.Wrist == null || hand.Thumb4 == null || hand.WristBone < 0 || Array.IndexOf(hand.ThumbBones, null) >= 0)
                    {
                        _errors.Add("faltam ossos da mao " + side);
                        return false;
                    }

                    _hands[h] = hand;
                }

                sky.Set(10f, WeatherKind.Clear);
                if (_motor.CameraRig != null) _motor.CameraRig.enabled = false;
                var hud = UnityEngine.Object.FindAnyObjectByType<Zeldexile.UI.GameHud>();
                if (hud != null) hud.enabled = false;

                var place = _world.WorldAt(500f, 112f) + new Vector3(-22f, 0f, 38f).normalized * 8f;
                _floorY = place.y + 30f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Piso da bancada das maos";
                floor.transform.localScale = new Vector3(26f, 1f, 26f);
                floor.transform.position = new Vector3(place.x, _floorY - 0.5f, place.z);
                floor.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Physics.SyncTransforms();
                var control = _motor.GetComponent<CharacterController>();
                control.enabled = false;
                _motor.transform.SetPositionAndRotation(new Vector3(place.x, _floorY + 0.06f, place.z), Quaternion.identity);
                control.enabled = true;
                _home = _motor.transform.position;
                main.transform.SetPositionAndRotation(_home + new Vector3(0f, 0.9f, 6f), Quaternion.Euler(0f, 180f, 0f));

                var copy = UnityEngine.Object.Instantiate(main.gameObject);
                copy.name = "Camera da bancada das maos";
                copy.tag = "Untagged";
                foreach (Transform child in copy.transform) UnityEngine.Object.Destroy(child.gameObject);
                foreach (var behaviour in copy.GetComponents<MonoBehaviour>())
                    if (behaviour.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(behaviour);
                foreach (var listener in copy.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(listener);
                _lens = copy.GetComponent<Camera>();
                _lens.enabled = false;
                _lens.rect = new Rect(0f, 0f, 1f, 1f);
                _lens.fieldOfView = Fov;
                _target = new RenderTexture(Px, Px, 24) { name = "Bancada das maos" };

                // A gray card behind the hand, square to the lens; nothing nearer than the hand's slab is drawn.
                var quad = new Mesh { name = "Cartao da bancada das maos" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                quad.RecalculateNormals();
                var card = new GameObject("Cartao cinza");
                card.AddComponent<MeshFilter>().sharedMesh = quad;
                var paint = card.AddComponent<MeshRenderer>();
                paint.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.47f, 0.47f, 0.46f), renderQueue = 2996 };
                paint.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                paint.receiveShadows = false;
                _card = card.transform;
                card.SetActive(false);
                return true;
            }

            private IEnumerator Hold(float curl)
            {
                _animator.PreviewClip = MotionClip.Still(Held(curl));
                _animator.PreviewTime = 0f;
                for (var i = 0; i < 24; i++) yield return null;
                var last = Vector3.zero;
                for (var i = 0; i < 60; i++)
                {
                    yield return null;
                    var probe = _hands[0].Fingers[1][3].position + _hands[1].Fingers[3][3].position - 2f * _motor.transform.position;
                    if ((probe - last).sqrMagnitude < 1e-10f) break;
                    last = probe;
                }

                Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
                yield return null;
                yield return new WaitForEndOfFrame();
            }

            /// <summary>The body as drawn this frame, in world space.</summary>
            private Vector3[] Bake(out Vector3[] normals)
            {
                var mesh = new Mesh();
                _body.BakeMesh(mesh, false);
                var frame = Matrix4x4.TRS(_body.transform.position, _body.transform.rotation, Vector3.one);
                var v = mesh.vertices;
                var n = mesh.normals;
                for (var i = 0; i < v.Length; i++)
                {
                    v[i] = frame.MultiplyPoint3x4(v[i]);
                    if (i < n.Length) n[i] = frame.MultiplyVector(n[i]).normalized;
                }

                UnityEngine.Object.Destroy(mesh);
                normals = n;
                return v;
            }

            private int Dominant(int v)
            {
                var w = _weights[v];
                var best = w.boneIndex0;
                var top = w.weight0;
                if (w.weight1 > top) { best = w.boneIndex1; top = w.weight1; }
                if (w.weight2 > top) { best = w.boneIndex2; top = w.weight2; }
                if (w.weight3 > top) best = w.boneIndex3;
                return best;
            }

            private float WeightOn(int v, int bone)
            {
                var w = _weights[v];
                return (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f)
                     + (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);
            }

            /// <summary>The hand's frame and each finger's vertices, tip and flexion plane, with the fingers flat.</summary>
            private void Read(Hand hand)
            {
                var wrist = hand.Wrist.position;
                Vector3 K(int f) => hand.Fingers[f][0].position;
                var palm = Vector3.Cross(K(0) - wrist, K(3) - wrist).normalized;
                if (Vector3.Dot(hand.Thumb4.position - wrist, palm) < 0f) palm = -palm;
                hand.Palm = palm;
                hand.Along = Vector3.ProjectOnPlane((K(0) + K(1) + K(2) + K(3)) * 0.25f - wrist, palm).normalized;
                hand.Across = Vector3.Cross(palm, hand.Along);
                if (Vector3.Dot(K(0) - K(3), hand.Across) < 0f) hand.Across = -hand.Across;
                var thumbBones = new HashSet<int>();
                foreach (var t in hand.Wrist.GetComponentsInChildren<Transform>())
                    if (t.name.Contains("Thumb")) thumbBones.Add(Array.IndexOf(_bones, t));
                for (var f = 0; f < 4; f++)
                {
                    hand.Own[f] = new List<int>();
                    hand.Tip[f] = new List<int>();
                    hand.Pad[f] = new List<int>();
                }

                for (var v = 0; v < _flat.Length; v++)
                {
                    var d = Dominant(v);
                    if (thumbBones.Contains(d)) hand.ThumbSkin.Add(v);
                    if (d == Array.IndexOf(_bones, hand.ThumbBones[1]) || d == Array.IndexOf(_bones, hand.ThumbBones[2])) hand.ThumbDistal.Add(v);
                    for (var f = 0; f < 4; f++)
                        for (var k = 0; k < 3; k++)
                            if (hand.BoneOf[f * 3 + k] == d) hand.Own[f].Add(v);
                    // The palm as HeroHands takes it, by place alone: what the hand bone carries past 30 mm from the
                    // wrist on the palm's side, the ball of the thumb included.
                    if (d == hand.WristBone && Vector3.Dot(_flat[v] - wrist, hand.Along) > 0.03f && Vector3.Dot(_flat[v] - wrist, palm) > 0f)
                        hand.PalmSkin.Add(v);
                }

                if (hand.ThumbSkin.Count > 0)
                {
                    var thumbDir = (hand.Thumb4.position - hand.Thumb4.parent.parent.position).normalized;
                    var reach = float.MinValue;
                    foreach (var v in hand.ThumbSkin) reach = Mathf.Max(reach, Vector3.Dot(_flat[v] - wrist, thumbDir));
                    foreach (var v in hand.ThumbSkin)
                        if (Vector3.Dot(_flat[v] - wrist, thumbDir) >= reach - 0.012f) hand.ThumbPad.Add(v);
                }

                for (var k = 0; k < 3; k++) hand.ThumbFlat[k] = Quaternion.Inverse(hand.Wrist.rotation) * hand.ThumbBones[k].rotation;
                // The back of each knuckle, by place: skin the hand or the first phalanx carries within 6 mm of the
                // knuckle along the finger and 20 mm of its line, on the back of the hand, nearer this finger than
                // the next. The mean of that fixed set stands for the knuckle, where the single outermost vertex
                // jumped between neighbours from pose to pose.
                for (var f = 0; f < 4; f++)
                {
                    hand.Knuckle[f] = new List<int>();
                    var j1 = hand.Fingers[f][0].position;
                    var dir = (hand.Fingers[f][1].position - j1).normalized;
                    for (var v = 0; v < _flat.Length; v++)
                    {
                        var d = Dominant(v);
                        if (d != hand.WristBone && d != hand.BoneOf[f * 3]) continue;
                        var off = _flat[v] - j1;
                        var along = Vector3.Dot(off, dir);
                        var radial = off - dir * along;
                        if (Mathf.Abs(along) > 0.006f || radial.magnitude > 0.02f || Vector3.Dot(radial, palm) > -0.5f * radial.magnitude) continue;
                        var mine = true;
                        for (var g = 0; g < 4 && mine; g++)
                        {
                            if (g == f) continue;
                            var o = _flat[v] - hand.Fingers[g][0].position;
                            var line = (hand.Fingers[g][1].position - hand.Fingers[g][0].position).normalized;
                            if ((o - line * Vector3.Dot(o, line)).magnitude < radial.magnitude) mine = false;
                        }
                        if (mine) hand.Knuckle[f].Add(v);
                    }
                }

                var rest = _body.sharedMesh.vertices;
                var modelled = hand.Wrist.localToWorldMatrix * _body.sharedMesh.bindposes[hand.WristBone];
                var surface = new float[rest.Length];
                var triangles = _body.sharedMesh.triangles;
                for (var t = 0; t + 2 < triangles.Length; t += 3)
                {
                    var third = Vector3.Cross(rest[triangles[t + 1]] - rest[triangles[t]], rest[triangles[t + 2]] - rest[triangles[t]]).magnitude / 6f;
                    for (var c = 0; c < 3; c++) surface[triangles[t + c]] += third;
                }
                for (var f = 0; f < 4; f++)
                {
                    // The finger's own line, from its skin alone as modelled (the mesh at rest, placed with the hand):
                    // across the palm's plane, the line through the surface-weighted centres of 2 mm slices of what its
                    // middle and end phalanges carry. By vertices alone the more densely meshed side pulls it over
                    // (the two index fingers, mirror images within a millimetre, read 4 degrees apart). The joints
                    // give only the slicing direction.
                    var j2 = hand.Fingers[f][1].position;
                    var distal = new List<Vector3>();
                    var mass = new List<float>();
                    foreach (var v in hand.Own[f])
                    {
                        if (Dominant(v) == hand.BoneOf[f * 3]) continue;
                        distal.Add(Vector3.ProjectOnPlane(modelled.MultiplyPoint3x4(rest[v]) - wrist, palm));
                        mass.Add(surface[v]);
                    }
                    if (distal.Count < 6)
                    {
                        _errors.Add($"dedo {Digits[f]} {hand.Side} sem vertices");
                        continue;
                    }

                    var hint = Vector3.ProjectOnPlane(hand.Fingers[f][3].position - j2, palm).normalized;
                    var centres = HeroHands.SliceCentres(distal, mass, Vector3.ProjectOnPlane(j2 - wrist, palm), hint);
                    var dir = MainAxis(centres.Count >= 3 ? centres : distal, hint);
                    var worst = 0f;
                    foreach (var v in hand.Own[f]) worst = Mathf.Max(worst, (modelled.MultiplyPoint3x4(rest[v]) - _flat[v]).magnitude);
                    Row("plana", hand, Digits[f], "plana_contra_repouso_mm", worst * 1000f);
                    var far = float.MinValue;
                    foreach (var v in hand.Own[f]) far = Mathf.Max(far, Vector3.Dot(_flat[v] - j2, dir));
                    // The fingertip: the last 4 mm of the finger's skin along its line; the pad: the last 9 mm.
                    foreach (var v in hand.Own[f])
                    {
                        var s = Vector3.Dot(_flat[v] - j2, dir);
                        if (s >= far - 0.004f) hand.Tip[f].Add(v);
                        if (s >= far - 0.009f) hand.Pad[f].Add(v);
                    }

                    hand.TipRest[f] = Mean(_flat, hand.Tip[f]);
                    hand.Plane[f] = Vector3.Cross(dir, palm).normalized;
                    hand.TipLocal[f] = Local(hand, hand.TipRest[f]);
                    for (var k = 0; k < 3; k++) hand.Flat[f, k] = Quaternion.Inverse(hand.Wrist.rotation) * hand.Fingers[f][k].rotation;
                    hand.PlaneLocal[f] = new Vector3(Vector3.Dot(hand.Plane[f], hand.Across), Vector3.Dot(hand.Plane[f], hand.Along),
                        Vector3.Dot(hand.Plane[f], hand.Palm));
                }
            }

            /// <summary>The principal direction of a cloud of points, signed like <paramref name="hint"/>.</summary>
            private static Vector3 MainAxis(List<Vector3> points, Vector3 hint)
            {
                var c = Vector3.zero;
                foreach (var p in points) c += p;
                c /= points.Count;
                var m = new float[3, 3];
                foreach (var p in points)
                {
                    var d = p - c;
                    for (var a = 0; a < 3; a++)
                        for (var b = 0; b < 3; b++) m[a, b] += d[a] * d[b];
                }
                var axis = hint;
                for (var i = 0; i < 64; i++)
                {
                    var next = new Vector3(
                        m[0, 0] * axis.x + m[0, 1] * axis.y + m[0, 2] * axis.z,
                        m[1, 0] * axis.x + m[1, 1] * axis.y + m[1, 2] * axis.z,
                        m[2, 0] * axis.x + m[2, 1] * axis.y + m[2, 2] * axis.z);
                    if (next.sqrMagnitude < 1e-20f) break;
                    axis = next.normalized;
                }
                return Vector3.Dot(axis, hint) < 0f ? -axis : axis;
            }

            private static Vector3 Mean(Vector3[] points, List<int> set)
            {
                var sum = Vector3.zero;
                foreach (var v in set) sum += points[v];
                return set.Count > 0 ? sum / set.Count : sum;
            }

            /// <summary>Position in the hand's frame (x across to the index, y along, z to the palm), in mm.</summary>
            private static Vector3 Local(Hand hand, Vector3 world)
            {
                var d = world - hand.Wrist.position;
                return new Vector3(Vector3.Dot(d, hand.Across), Vector3.Dot(d, hand.Along), Vector3.Dot(d, hand.Palm)) * 1000f;
            }

            private void Row(string state, Hand hand, string finger, string metric, float value) =>
                _csv.AppendLine(Invariant($"{state},{hand.Side},{finger},{metric},{value:F2}"));

            /// <summary>Joint stations along the hand and segment lengths, with the flat fingers.</summary>
            private void Joints()
            {
                _report.AppendLine("juntas com os dedos planos (mm no referencial da mao: x para o indicador, y ao longo, z para a palma):");
                foreach (var hand in _hands)
                    for (var f = 0; f < 4; f++)
                    {
                        var b = hand.Fingers[f];
                        var line = new StringBuilder($"  {hand.Side} {Digits[f],-6}");
                        for (var k = 0; k < 4; k++)
                        {
                            var p = Local(hand, b[k].position);
                            line.Append(Invariant($" J{k + 1}({p.x:F1},{p.y:F1},{p.z:F1})"));
                            Row("plana", hand, Digits[f], "junta" + (k + 1) + "_ao_longo_mm", p.y);
                        }
                        for (var k = 0; k < 3; k++)
                        {
                            var len = Vector3.Distance(b[k].position, b[k + 1].position) * 1000f;
                            line.Append(Invariant($" F{k + 1}={len:F1}"));
                            Row("plana", hand, Digits[f], "falange" + (k + 1) + "_mm", len);
                        }
                        var tip = Local(hand, hand.TipRest[f]);
                        // The rig's own fold axis (palm normal across the line from the middle to the end joint),
                        // against the plane read from the skin.
                        var rig = Vector3.Cross(Vector3.ProjectOnPlane(b[3].position - b[1].position, hand.Palm), hand.Palm).normalized;
                        var off = Mathf.Asin(Mathf.Min(1f, Vector3.Cross(rig, hand.Plane[f]).magnitude)) * Mathf.Rad2Deg;
                        Row("plana", hand, Digits[f], "eixo_do_rig_contra_pele_graus", off);
                        line.Append(Invariant($" ponta da malha y={tip.y:F1} eixo do rig contra a pele {off:F1}°"));
                        _report.AppendLine(line.ToString());
                    }

                // Mirror of the joints: left against the right, each relative to its wrist in the body's frame.
                var root = _motor.transform;
                var worst = 0f;
                for (var f = 0; f < 4; f++)
                    for (var k = 0; k < 3; k++)
                    {
                        var l = root.InverseTransformVector(_hands[0].Fingers[f][k].position - _hands[0].Wrist.position);
                        var r = root.InverseTransformVector(_hands[1].Fingers[f][k].position - _hands[1].Wrist.position);
                        l.x = -l.x;
                        var gap = (l - r).magnitude * 1000f;
                        worst = Mathf.Max(worst, gap);
                        _csv.AppendLine(Invariant($"plana,ambas,{Digits[f]},espelho_junta{k + 1}_mm,{gap:F2}"));
                    }
                _report.AppendLine(Invariant($"  maior diferenca de junta entre as maos espelhadas: {worst:F1} mm"));
            }

            /// <summary>
            /// Where each joint's skin blend sits along the finger: the weighted centre of the vertices shared by the
            /// two bones of the joint (Hand and phalanx 1 for the knuckle), against the joint itself.
            /// </summary>
            private void Blends()
            {
                _report.AppendLine("centro da transicao de pesos de cada junta, ao longo do dedo, relativo a junta (mm; + para a ponta):");
                foreach (var hand in _hands)
                    for (var f = 0; f < 4; f++)
                    {
                        var line = new StringBuilder($"  {hand.Side} {Digits[f],-6}");
                        var b = hand.Fingers[f];
                        for (var k = 0; k < 3; k++)
                        {
                            var prev = k == 0 ? hand.WristBone : hand.BoneOf[f * 3 + k - 1];
                            var next = hand.BoneOf[f * 3 + k];
                            var dir = (b[k + 1].position - b[k].position).normalized;
                            float sum = 0f, weight = 0f;
                            var count = 0;
                            var carried = 0;
                            for (var v = 0; v < _flat.Length; v++)
                            {
                                var a = WeightOn(v, prev);
                                var c = WeightOn(v, next);
                                if (c > 0.5f) carried++;
                                if (a < 0.1f || c < 0.1f) continue;
                                count++;
                                var share = Mathf.Min(a, c);
                                sum += Vector3.Dot(_flat[v] - b[k].position, dir) * share;
                                weight += share;
                            }
                            var at = weight > 0f ? sum / weight * 1000f : float.NaN;
                            if (count == 0)
                            {
                                // A hard switch between two edge loops: the crease is midway between the last loop the
                                // inner bone carries and the first the outer one does, near this finger's line.
                                float inner = float.MinValue, outer = float.MaxValue;
                                for (var v = 0; v < _flat.Length; v++)
                                {
                                    var d = _flat[v] - b[k].position;
                                    var along = Vector3.Dot(d, dir);
                                    if (Mathf.Abs(along) > 0.015f || (d - dir * along).magnitude > 0.012f) continue;
                                    if (WeightOn(v, prev) >= 0.5f) inner = Mathf.Max(inner, along);
                                    if (WeightOn(v, next) >= 0.5f) outer = Mathf.Min(outer, along);
                                }
                                if (inner > float.MinValue && outer < float.MaxValue) at = (inner + outer) * 500f;
                            }
                            line.Append(Invariant($" J{k + 1}={at:F1} ({count}/{carried})"));
                            Row("plana", hand, Digits[f], "transicao_pesos_j" + (k + 1) + "_mm", at);
                        }
                        _report.AppendLine(line.ToString());
                    }
            }

            /// <summary>
            /// The fingers' edge loops against their middle and end joints. The Meshy fingers have no modelled crease:
            /// their skin is a smooth tapered tube, with full loops 6 to 8 mm apart where the remesher left them and
            /// none in places. A loop here is at least 6 vertices within 1.6 mm along the finger that go at least 240
            /// degrees around it. For each joint: the nearest loop on either side, and where between those two loops
            /// the skin has turned halfway with the outer bone (the outer bone's and its children's weight at each
            /// loop, read linearly between them): the crease as the mesh can show it.
            /// </summary>
            private void Loops()
            {
                _report.AppendLine("lacos de arestas em volta das juntas do meio e da ponta (mm ao longo do dedo, relativo a junta; meia dobra = onde a pele vira metade entre os dois lacos):");
                foreach (var hand in _hands)
                    for (var f = 0; f < 4; f++)
                    {
                        var b = hand.Fingers[f];
                        var line = new StringBuilder($"  {hand.Side} {Digits[f],-6}");
                        var at = new List<(float arc, float angle, int v)>();
                        var palm = hand.Palm;
                        var lengths = new[] { Vector3.Distance(b[0].position, b[1].position), Vector3.Distance(b[1].position, b[2].position), Vector3.Distance(b[2].position, b[3].position) };
                        foreach (var v in hand.Own[f])
                        {
                            var best = float.MaxValue;
                            float arc = 0f, angle = 0f, run = 0f;
                            for (var k = 0; k < 3; k++)
                            {
                                var dir = (b[k + 1].position - b[k].position) / lengths[k];
                                var t = Vector3.Dot(_flat[v] - b[k].position, dir);
                                var c = Mathf.Clamp(t, k == 0 ? -1f : 0f, k == 2 ? 1f : lengths[k]);
                                var r = _flat[v] - (b[k].position + dir * c);
                                if (r.magnitude < best)
                                {
                                    best = r.magnitude;
                                    arc = run + t;
                                    var radial = r - dir * Vector3.Dot(r, dir);
                                    angle = Mathf.Atan2(Vector3.Dot(radial, Vector3.Cross(dir, palm)), Vector3.Dot(radial, palm)) * Mathf.Rad2Deg;
                                }
                                run += lengths[k];
                            }
                            at.Add((arc * 1000f, angle, v));
                        }
                        at.Sort((x, y) => x.arc.CompareTo(y.arc));
                        var loops = new List<(float arc, List<int> members)>();
                        for (var i = 0; i < at.Count;)
                        {
                            var j = i;
                            while (j + 1 < at.Count && at[j + 1].arc - at[i].arc <= 1.6f) j++;
                            var angles = new List<float>();
                            for (var n = i; n <= j; n++) angles.Add(at[n].angle);
                            angles.Sort();
                            var gap = angles.Count > 0 ? angles[0] + 360f - angles[angles.Count - 1] : 360f;
                            for (var n = 1; n < angles.Count; n++) gap = Mathf.Max(gap, angles[n] - angles[n - 1]);
                            if (j - i + 1 >= 6 && 360f - gap >= 240f)
                            {
                                var members = new List<int>();
                                var sum = 0f;
                                for (var n = i; n <= j; n++)
                                {
                                    members.Add(at[n].v);
                                    sum += at[n].arc;
                                }
                                loops.Add((sum / members.Count, members));
                                i = j + 1;
                            }
                            else i++;
                        }
                        for (var k = 1; k < 3; k++)
                        {
                            var joint = (lengths[0] + (k == 2 ? lengths[1] : 0f)) * 1000f;
                            int inner = -1, outer = -1;
                            for (var i = 0; i < loops.Count; i++)
                            {
                                if (loops[i].arc <= joint && (inner < 0 || loops[i].arc > loops[inner].arc)) inner = i;
                                if (loops[i].arc > joint && (outer < 0 || loops[i].arc < loops[outer].arc)) outer = i;
                            }
                            float Turned(int i)
                            {
                                var sum = 0f;
                                foreach (var v in loops[i].members)
                                    for (var m = k; m < 3; m++) sum += WeightOn(v, hand.BoneOf[f * 3 + m]);
                                return sum / loops[i].members.Count;
                            }
                            var before = inner >= 0 && joint - loops[inner].arc <= 9f ? loops[inner].arc - joint : float.NaN;
                            var after = outer >= 0 && loops[outer].arc - joint <= 9f ? loops[outer].arc - joint : float.NaN;
                            var nearest = float.IsNaN(before) ? after : float.IsNaN(after) ? before : Mathf.Abs(before) < Mathf.Abs(after) ? before : after;
                            var half = float.NaN;
                            if (!float.IsNaN(before) && !float.IsNaN(after))
                            {
                                float wa = Turned(inner), wb = Turned(outer);
                                half = wb - wa > 0.05f ? before + Mathf.Clamp01((0.5f - wa) / (wb - wa)) * (after - before) : float.NaN;
                            }
                            line.Append(Invariant($" | J{k + 1} lacos {before:+0.0;-0.0} {after:+0.0;-0.0} mais proximo {nearest:+0.0;-0.0} meia dobra {half:+0.0;-0.0}"));
                            Row("plana", hand, Digits[f], "laco_mais_proximo_j" + (k + 1) + "_mm", nearest);
                            Row("plana", hand, Digits[f], "meia_dobra_entre_lacos_j" + (k + 1) + "_mm", half);
                        }
                        _report.AppendLine(line.ToString());
                    }
            }

            private void Measure(string state, float curl, Vector3[] now, Vector3[] normals)
            {
                var root = _motor.transform;
                _report.AppendLine($"{state}:");
                foreach (var hand in _hands) Refresh(hand);
                foreach (var hand in _hands)
                {
                    var line = new StringBuilder($"  {hand.Side}");
                    var knuckles = new Vector3[4];
                    for (var f = 0; f < 4; f++)
                    {
                        var tip = Mean(now, hand.Tip[f]);
                        var moved = Local(hand, tip) - hand.TipLocal[f];
                        var lateral = Vector3.Dot(moved, hand.PlaneLocal[f]);
                        var palmar = moved.z;
                        Row(state, hand, Digits[f], "desvio_lateral_ponta_mm", lateral);
                        Row(state, hand, Digits[f], "avanco_palmar_ponta_mm", palmar);

                        // The pad against the palm, as a height field over the palm: for each pad vertex the palm skin
                        // under it (within 4 mm in the palm's plane) gives the surface; above it is a gap, below it
                        // the pad has gone into the palm. A pad that is over no palm skin counts its straight distance.
                        var near = float.MaxValue;
                        var depth = 0f;
                        var palmSkin = new List<Vector3>(hand.PalmSkin.Count);
                        foreach (var q in hand.PalmSkin) palmSkin.Add(Local(hand, now[q]));
                        foreach (var v in hand.Pad[f])
                        {
                            var p = Local(hand, now[v]);
                            var surface = float.MinValue;
                            var straight = float.MaxValue;
                            var nearest = float.MaxValue;
                            var nearestZ = 0f;
                            foreach (var q in palmSkin)
                            {
                                straight = Mathf.Min(straight, (p - q).magnitude);
                                var dx = p.x - q.x;
                                var dy = p.y - q.y;
                                var flat = dx * dx + dy * dy;
                                if (flat < 36f) surface = Mathf.Max(surface, q.z);
                                if (flat < nearest)
                                {
                                    nearest = flat;
                                    nearestZ = q.z;
                                }
                            }

                            // Over the palm: the outermost skin within 6 mm across it, or the nearest within 10 mm where
                            // the palm's vertices are sparse; otherwise the straight distance.
                            if (surface == float.MinValue && nearest < 100f) surface = nearestZ;
                            if (surface == float.MinValue)
                            {
                                near = Mathf.Min(near, straight);
                                continue;
                            }

                            var gap = p.z - surface;
                            near = Mathf.Min(near, Mathf.Max(0f, gap));
                            depth = Mathf.Max(depth, -gap);
                        }

                        near *= 0.001f;
                        depth *= -0.001f;

                        Row(state, hand, Digits[f], "ponta_palma_mm", near * 1000f);
                        Row(state, hand, Digits[f], "ponta_dentro_da_palma_mm", Mathf.Max(0f, -depth) * 1000f);

                        // The knuckle: the mean of the skin on its back (see Read).
                        knuckles[f] = Local(hand, Mean(now, hand.Knuckle[f]));
                        Row(state, hand, Digits[f], "no_ao_longo_mm", knuckles[f].y);
                        Row(state, hand, Digits[f], "no_dorso_mm", -knuckles[f].z);

                        // Mirror, in each hand's own frame (x is toward the index on both): where the tips are, and how
                        // far they moved from the flat hand. The model's own hands differ by a few mm at the tips.
                        if (hand == _hands[1])
                        {
                            var left = _hands[0];
                            var l = Local(left, Mean(now, left.Tip[f]));
                            var r = Local(hand, tip);
                            var place = (l - r).magnitude;
                            var motion = ((l - left.TipLocal[f]) - (r - hand.TipLocal[f])).magnitude;
                            _csv.AppendLine(Invariant($"{state},ambas,{Digits[f]},espelho_ponta_mm,{place:F2}"));
                            _csv.AppendLine(Invariant($"{state},ambas,{Digits[f]},espelho_movimento_ponta_mm,{motion:F2}"));
                            line.Append(Invariant($" | espelho {Digits[f]} {place:F1} mov {motion:F1}"));
                        }

                        // Each phalanx's turn since the flat hand, about which axis: off the plane's normal by how much.
                        var plane = hand.PlaneLocal[f].x * hand.Across + hand.PlaneLocal[f].y * hand.Along + hand.PlaneLocal[f].z * hand.Palm;
                        var tilt = 0f;
                        var bends = new float[3];
                        for (var k = 0; k < 3; k++)
                        {
                            var turn = Quaternion.Inverse(hand.Wrist.rotation) * hand.Fingers[f][k].rotation * Quaternion.Inverse(hand.Flat[f, k]);
                            var parent = k == 0 ? Quaternion.identity
                                : Quaternion.Inverse(hand.Wrist.rotation) * hand.Fingers[f][k - 1].rotation * Quaternion.Inverse(hand.Flat[f, k - 1]);
                            (Quaternion.Inverse(parent) * turn).ToAngleAxis(out bends[k], out _);
                            turn.ToAngleAxis(out var degrees, out var spin);
                            if (degrees < 5f) continue;
                            spin = hand.Wrist.rotation * spin;
                            tilt = Mathf.Max(tilt, Mathf.Asin(Mathf.Min(1f, Vector3.Cross(spin, plane).magnitude)) * Mathf.Rad2Deg);
                        }
                        Row(state, hand, Digits[f], "eixo_fora_do_plano_graus", tilt);
                        Row(state, hand, Digits[f], "flexao_mcp_pip_dip_graus", bends[0]);
                        line.Append(Invariant($" | {Digits[f]} flex {bends[0]:F0}/{bends[1]:F0}/{bends[2]:F0} eixo {tilt:F1}° lat {lateral:+0.0;-0.0} palm {palmar:+0.0;-0.0} ponta-palma {near * 1000f:F1} dentro {Mathf.Max(0f, -depth) * 1000f:F1}"));
                    }

                    // Knuckle arc: residual of a parabola through the four knuckles (along the hand against across).
                    var arc = ArcResidual(knuckles);
                    Row(state, hand, "todos", "arco_nos_residuo_mm", arc);
                    line.Append(Invariant($" | nos y {knuckles[0].y:F0}/{knuckles[1].y:F0}/{knuckles[2].y:F0}/{knuckles[3].y:F0} residuo {arc:F1}"));

                    // Neighbouring fingers: the tips keep their order across the hand, and their pads stay apart.
                    var order = float.MaxValue;
                    var apart = float.MaxValue;
                    for (var f = 0; f + 1 < 4; f++)
                    {
                        order = Mathf.Min(order, Local(hand, Mean(now, hand.Tip[f])).x - Local(hand, Mean(now, hand.Tip[f + 1])).x);
                        foreach (var a in hand.Pad[f])
                            foreach (var b in hand.Pad[f + 1])
                                apart = Mathf.Min(apart, (now[a] - now[b]).magnitude * 1000f);
                    }
                    Row(state, hand, "todos", "ordem_pontas_menor_passo_mm", order);
                    Row(state, hand, "todos", "polpas_vizinhas_menor_distancia_mm", apart);
                    line.Append(Invariant($" | pontas em ordem, menor passo {order:F1} mm, polpas vizinhas {apart:F1} mm"));

                    // The thumb against the fingers: for each point of the skin its two outer bones carry, the nearest
                    // finger skin within 8 mm, and how far the point sinks below that skin's own normal. Only the
                    // nearest counts: the far side of a finger faces away from a thumb resting on its near side.
                    var thumbGap = float.MaxValue;
                    var thumbIn = 0f;
                    var thumbOn = "";
                    foreach (var p in hand.ThumbDistal)
                    {
                        var nearest = -1;
                        var finger = 0;
                        var best = 0.008f * 0.008f;
                        for (var f = 0; f < 4; f++)
                            foreach (var q in hand.Own[f])
                            {
                                var d2 = (now[p] - now[q]).sqrMagnitude;
                                if (d2 >= best) continue;
                                best = d2;
                                nearest = q;
                                finger = f;
                            }
                        if (nearest < 0) continue;
                        var d = now[p] - now[nearest];
                        var gap = d.magnitude * 1000f;
                        var side = nearest < normals.Length ? Vector3.Dot(d, normals[nearest]) * 1000f : gap;
                        if (side < 0f && -side > thumbIn)
                        {
                            thumbIn = -side;
                            thumbOn = Digits[finger];
                        }
                        if (side >= 0f && gap < thumbGap) thumbGap = gap;
                    }
                    if (thumbGap == float.MaxValue) thumbGap = float.NaN;
                    Row(state, hand, "Thumb", "polegar_dedos_folga_mm", thumbGap);
                    Row(state, hand, "Thumb", "polegar_dentro_dos_dedos_mm", thumbIn);

                    // The fingers' middle and end phalanges against the thumb's skin, below its own normal: a curling
                    // finger must not cut into the thumb either.
                    var fingersIn = 0f;
                    var into = "";
                    for (var f = 0; f < 4; f++)
                        foreach (var q in hand.Own[f])
                        {
                            var d = Dominant(q);
                            if (d != hand.BoneOf[f * 3 + 1] && d != hand.BoneOf[f * 3 + 2]) continue;
                            var nearest = -1;
                            var best = 0.008f * 0.008f;
                            foreach (var p in hand.ThumbSkin)
                            {
                                var d2 = (now[q] - now[p]).sqrMagnitude;
                                if (d2 >= best) continue;
                                best = d2;
                                nearest = p;
                            }
                            if (nearest < 0 || nearest >= normals.Length) continue;
                            var sunk = -Vector3.Dot(now[q] - now[nearest], normals[nearest]) * 1000f;
                            if (sunk > fingersIn)
                            {
                                fingersIn = sunk;
                                into = Digits[f];
                            }
                        }
                    Row(state, hand, "Thumb", "dedos_dentro_do_polegar_mm", fingersIn);

                    // The thumb's own fold: its end phalanx's turn against the wrist since the flat hand.
                    var thumbFold = Quaternion.Angle(hand.ThumbFlat[2], Quaternion.Inverse(hand.Wrist.rotation) * hand.ThumbBones[2].rotation);
                    var share = SkinnedRigDriver.ThumbShare(-curl, HeroHands.ThumbProgress);
                    Row(state, hand, "Thumb", "polegar_dobra_graus", thumbFold);
                    Row(state, hand, "Thumb", "polegar_parcela_da_pose", share);
                    line.Append(Invariant($" | polegar dobra {thumbFold:F0} parcela {share:F2} folga {thumbGap:F1} dentro {thumbIn:F1} {thumbOn} dedos dentro dele {fingersIn:F1} {into}"));
                    _report.AppendLine(line.ToString());
                }
            }

            private static float ArcResidual(Vector3[] k)
            {
                // Least squares y = a x^2 + b x + c through 4 points; the largest residual.
                double s0 = 4, s1 = 0, s2 = 0, s3 = 0, s4 = 0, t0 = 0, t1 = 0, t2 = 0;
                foreach (var p in k)
                {
                    double x = p.x, y = p.y;
                    s1 += x; s2 += x * x; s3 += x * x * x; s4 += x * x * x * x;
                    t0 += y; t1 += x * y; t2 += x * x * y;
                }

                var m = new[,] { { s4, s3, s2 }, { s3, s2, s1 }, { s2, s1, s0 } };
                var r = new[] { t2, t1, t0 };
                double Det(double[,] a) =>
                    a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0]) +
                    a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]);
                var det = Det(m);
                if (Math.Abs(det) < 1e-9) return float.NaN;
                var coef = new double[3];
                for (var c = 0; c < 3; c++)
                {
                    var mc = (double[,])m.Clone();
                    for (var row = 0; row < 3; row++) mc[row, c] = r[row];
                    coef[c] = Det(mc) / det;
                }

                var worst = 0.0;
                foreach (var p in k) worst = Math.Max(worst, Math.Abs(coef[0] * p.x * p.x + coef[1] * p.x + coef[2] - p.y));
                return (float)worst;
            }

            /// <summary>
            /// One finger at a time bent 60/70/50 degrees about its flexion axis, the others flat: the largest move of
            /// any vertex that belongs to another finger, and one sheet per hand with each finger bent alone.
            /// </summary>
            private IEnumerator Drag()
            {
                var bender = _rig.gameObject.AddComponent<Bender>();
                _report.AppendLine("um dedo dobrado sozinho (60/70/50 graus): maior deslocamento de vertice de outro dedo (mm):");
                foreach (var hand in _hands)
                {
                    var sheet = new Texture2D(4 * Px + 3 * 6, 2 * Px + 6, TextureFormat.RGB24, false);
                    Fill(sheet);
                    var line = new StringBuilder($"  {hand.Side}");
                    for (var f = 0; f < 4; f++)
                    {
                        // Positive angles bring the tip toward the palm.
                        Refresh(hand);
                        var axis = hand.PlaneLocal[f].x * hand.Across + hand.PlaneLocal[f].y * hand.Along + hand.PlaneLocal[f].z * hand.Palm;
                        var dir = (hand.TipRest[f] - hand.Fingers[f][1].position).normalized;
                        if (Vector3.Dot(Quaternion.AngleAxis(30f, axis) * dir, hand.Palm) < 0f) axis = -axis;
                        bender.Bones = new[] { hand.Fingers[f][0], hand.Fingers[f][1], hand.Fingers[f][2] };
                        bender.Axis = axis;
                        bender.Angles = new[] { 60f, 70f, 50f };
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        var now = Bake(out _);
                        var worst = 0f;
                        var label = "";
                        for (var g = 0; g < 4; g++)
                        {
                            if (g == f) continue;
                            foreach (var v in hand.Own[g])
                            {
                                var move = (now[v] - _flat[v]).magnitude * 1000f;
                                if (move <= worst) continue;
                                worst = move;
                                label = Digits[g];
                            }
                        }

                        Row("so-" + Digits[f], hand, Digits[f], "arrasto_vizinho_mm", worst);
                        line.Append(Invariant($" {Digits[f]}->{label} {worst:F2}"));
                        Frame(hand, out var focus, out var basis);
                        Render(sheet, f, 1, focus, basis[0], basis[1]);
                        Render(sheet, f, 0, focus, basis[2] * (f < 2 ? 1f : -1f), -basis[0]);
                    }

                    bender.Bones = null;
                    _report.AppendLine(line.ToString());
                    Save(sheet, _stem + "-sozinho-" + hand.Side + ".jpg");
                }

                UnityEngine.Object.Destroy(bender);
                yield return null;
            }

            /// <summary>The hand's frame as it is now; the palm keeps the side it had.</summary>
            private static void Refresh(Hand hand)
            {
                var wrist = hand.Wrist.position;
                Vector3 K(int f) => hand.Fingers[f][0].position;
                var palm = Vector3.Cross(K(0) - wrist, K(3) - wrist).normalized;
                if (Vector3.Dot(palm, hand.Palm) < 0f) palm = -palm;
                hand.Palm = palm;
                hand.Along = Vector3.ProjectOnPlane((K(0) + K(1) + K(2) + K(3)) * 0.25f - wrist, palm).normalized;
                hand.Across = Vector3.Cross(palm, hand.Along);
                if (Vector3.Dot(K(0) - K(3), hand.Across) < 0f) hand.Across = -hand.Across;
            }

            /// <summary>The hand's centre and its axes now: palm normal, along, across (to the index), back of the hand.</summary>
            private void Frame(Hand hand, out Vector3 focus, out Vector3[] basis)
            {
                var wrist = hand.Wrist.position;
                Vector3 K(int f) => hand.Fingers[f][0].position;
                var palm = Vector3.Cross(K(0) - wrist, K(3) - wrist).normalized;
                if (Vector3.Dot(hand.Thumb4.position - wrist, palm) < 0f) palm = -palm;
                var along = Vector3.ProjectOnPlane((K(0) + K(1) + K(2) + K(3)) * 0.25f - wrist, palm).normalized;
                var across = Vector3.Cross(palm, along);
                if (Vector3.Dot(K(0) - K(3), across) < 0f) across = -across;
                focus = wrist + along * 0.085f;
                basis = new[] { palm, along, across, -palm };
            }

            private void Shoot(string file)
            {
                var sheet = new Texture2D(5 * Px + 4 * 6, 2 * Px + 6, TextureFormat.RGB24, false);
                Fill(sheet);
                for (var h = 0; h < 2; h++)
                {
                    Frame(_hands[h], out var focus, out var b);
                    var row = h == 1 ? 1 : 0;
                    // palm, back (fingers up); radial and ulnar edges (back of the hand up); the fingertips head on.
                    Render(sheet, 0, row, focus, b[0], b[1]);
                    Render(sheet, 1, row, focus, -b[0], b[1]);
                    Render(sheet, 2, row, focus, b[2], -b[0]);
                    Render(sheet, 3, row, focus, -b[2], -b[0]);
                    Render(sheet, 4, row, focus + b[1] * 0.02f, b[1], -b[0]);
                }

                Save(sheet, file);
            }

            private static void Fill(Texture2D sheet)
            {
                var dark = new Color32[sheet.width * sheet.height];
                for (var i = 0; i < dark.Length; i++) dark[i] = new Color32(24, 24, 24, 255);
                sheet.SetPixels32(dark);
            }

            /// <summary>
            /// One view into a slot: the lens sits on <paramref name="toward"/> from the focus, looking back at it, with
            /// <paramref name="up"/> up; only a slab around the hand is drawn, against the card.
            /// </summary>
            private void Render(Texture2D sheet, int column, int row, Vector3 focus, Vector3 toward, Vector3 up)
            {
                const float distance = 2.0f;
                var forward = -toward.normalized;
                var rotation = Quaternion.LookRotation(forward, up);
                _lens.transform.SetPositionAndRotation(focus - forward * distance, rotation);
                _lens.nearClipPlane = distance - 0.16f;
                _lens.farClipPlane = distance + 0.4f;
                _card.gameObject.SetActive(true);
                _card.SetPositionAndRotation(focus + forward * 0.2f, rotation);
                _card.localScale = Vector3.one * 0.5f;

                _sunRotation = _sun.transform.rotation;
                _sunDir = Shader.GetGlobalVector(SunDirId);
                var right = rotation * Vector3.right;
                var toSun = (-forward * 0.7f + (rotation * Vector3.up) * 0.55f - right * 0.45f).normalized;
                _sun.transform.rotation = Quaternion.LookRotation(-toSun, Vector3.up);
                Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, _sunDir.w));
                var shadow = QualitySettings.shadowDistance;
                QualitySettings.shadowDistance = distance + 4f;

                var active = RenderTexture.active;
                _lens.targetTexture = _target;
                _lens.Render();
                RenderTexture.active = _target;
                sheet.ReadPixels(new Rect(0, 0, Px, Px), column * (Px + 6), (1 - row) * (Px + 6));
                RenderTexture.active = active;
                _lens.targetTexture = null;

                QualitySettings.shadowDistance = shadow;
                _sun.transform.rotation = _sunRotation;
                Shader.SetGlobalVector(SunDirId, _sunDir);
                _card.gameObject.SetActive(false);
            }

            private void Save(Texture2D sheet, string file)
            {
                sheet.Apply(false);
                File.WriteAllBytes(file, sheet.EncodeToJPG(92));
                UnityEngine.Object.Destroy(sheet);
                _images++;
            }

            private void Finish()
            {
                _report.AppendLine(Invariant($"imagens: {_images}"));
                foreach (var e in _errors) _report.AppendLine("ERRO: " + e);
                try
                {
                    File.WriteAllText(_stem + "-metricas.csv", _csv.ToString());
                    File.WriteAllText(_stem + "-resumo.txt", _report.ToString());
                }
                catch (Exception e)
                {
                    Debug.LogError("Hand bench: " + e.Message);
                }

                Debug.Log("Hand bench: " + _report.ToString().Replace('\n', ' '));
                if (_animator != null) _animator.PreviewClip = null;
                Pilot.ScriptedMove = null;
                Time.captureFramerate = 0;
                Application.Quit(_errors.Count == 0 && _images > 0 ? 0 : 1);
            }

            private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
        }
    }
}
