using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot dir/anahi.png -zxrosto -zxheroi anahi": the modelled face from near, on a stage above the valley. Saves
    /// anahi-retrato-dia and -noite (front, three quarters, profile), anahi-forma-&lt;forma&gt; (each of the 52 shapes alone) and
    /// anahi-formas (all together), anahi-expressoes-dia and -noite (ten faces), anahi-olhar (eight ways and the middle),
    /// anahi-atuacao (eight moments of nobody touching her) and anahi-golpes (a heavy blow, then pain).
    /// "-zxparte retrato,formas,expressoes,olhar,atuacao" runs only those parts. Leaves with code 1 if a shape or an eye's bone is
    /// missing, if a ball does not turn or the lids do not shut. Kaya's face is a drawing: it says so and leaves without an error.
    /// </summary>
    internal static class FaceCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxrosto", path => new Session(path).Run());

        /// <summary>Ten faces: the names are those of the sheet, left to right and down. Pain has no mood of its own.</summary>
        internal static (string name, FaceHold face)[] Expressions() => new[]
        {
            ("neutra", new FaceHold()),
            ("piscando", new FaceHold().With("eyeBlinkLeft", 1f).With("eyeBlinkRight", 1f)),
            ("sorriso", ModelledFace.Portrait(Mood.Joy)),
            ("riso", ModelledFace.Portrait(Mood.Laugh)),
            ("triste", ModelledFace.Portrait(Mood.Sad)),
            ("brava", ModelledFace.Portrait(Mood.Stern)),
            ("susto", ModelledFace.Portrait(Mood.Surprise)),
            ("esforço", ModelledFace.Portrait(Mood.Strain)),
            ("dor", ModelledFace.Portrait(null)),
            ("pensativa", ModelledFace.Portrait(Mood.Think))
        };

        private sealed class Session
        {
            private static readonly int SunDirId = Shader.PropertyToID("_ZxSunDir");
            private readonly string _stem;
            private readonly List<string> _errors = new List<string>();
            private World.Atmosphere.AtmosphereController _sky;
            private CharacterAnimator _animator;
            private CharacterRig _rig;
            private KayaRig _body;
            private HeroExpression _expression;
            private ModelledFace _face;
            private Camera _lens;
            private int _images;

            public Session(string path) => _stem = Path.ChangeExtension(path, null);

            private static bool Wanted(string part)
            {
                var args = Environment.GetCommandLineArgs();
                var at = Array.IndexOf(args, "-zxparte");
                return at < 0 || at + 1 >= args.Length || Array.IndexOf(args[at + 1].Split(','), part) >= 0;
            }

            public IEnumerator Run()
            {
                if (HeroModel.Current.DrawnFace)
                {
                    Debug.Log("Rosto: o rosto de " + HeroModel.Current.Name + " é desenhado pelo shader e não tem formas; nada a fotografar. Use -zxheroi anahi.");
                    Application.Quit(0);
                    yield break;
                }

                Time.captureFramerate = 60;
                Pilot.ScriptedMove = Vector2.zero;
                for (var i = 0; i < 72; i++) yield return null;
                if (Prepare())
                {
                    yield return Settle(50);
                    Check();
                    if (Wanted("retrato")) yield return Portraits("dia");
                    if (Wanted("formas")) yield return EachShape();
                    if (Wanted("expressoes")) yield return Faces("dia");
                    if (Wanted("olhar")) yield return Look();
                    if (Wanted("atuacao")) yield return Acting();
                    _sky.Set(23f, WeatherKind.Clear);
                    yield return Settle(4);
                    if (Wanted("retrato")) yield return Portraits("noite");
                    if (Wanted("expressoes")) yield return Faces("noite");
                }

                Finish();
            }

            private bool Prepare()
            {
                var world = RegionWorld.Current;
                var motor = world != null ? world.Motor : null;
                _animator = motor != null ? motor.GetComponent<CharacterAnimator>() : null;
                _rig = _animator != null ? _animator.Rig : null;
                _body = _rig != null ? _rig.GetComponent<KayaRig>() : null;
                _expression = _rig != null ? _rig.GetComponentInChildren<HeroExpression>() : null;
                _face = _expression != null ? _expression.Modelled : null;
                _sky = World.Atmosphere.AtmosphereController.Current;
                var main = Camera.main;
                if (_body == null || _face == null || main == null || _sky == null || _sky.Sun == null || world.Player == null)
                {
                    _errors.Add("a captura precisa de " + HeroModel.Current.Name + " no Vale com o rosto modelado, da câmera principal e do sol");
                    return false;
                }

                foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield, GearKind.Bow }) world.Player.Unequip(kind);
                _sky.Set(10f, WeatherKind.Clear);
                if (motor.CameraRig != null) motor.CameraRig.enabled = false;
                var hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
                if (hud != null) hud.enabled = false;

                // Beside the valley road, 30 m up, like Kaya's (KayaCapture): nothing of the world in the frame or its shadows.
                var place = world.WorldAt(500f, 112f) + new Vector3(-22f, 0f, 38f).normalized * 8f + Vector3.up * 30f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Piso da captura";
                floor.transform.localScale = new Vector3(26f, 1f, 26f);
                floor.transform.position = place - Vector3.up * 0.5f;
                Physics.SyncTransforms();
                BodyBench.Seat(motor, place, Quaternion.identity);
                main.transform.SetPositionAndRotation(motor.transform.position + new Vector3(0f, 0.9f, 6f), Quaternion.Euler(0f, 180f, 0f));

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
                return true;
            }

            // ------------------------------------------------------------ what must work

            private void Check()
            {
                foreach (var shape in _face.Missing) _errors.Add("falta a forma " + shape);
                foreach (var bone in new[] { "LeftEye", "RightEye" })
                    if (!_body.Bones.ContainsKey(bone)) _errors.Add("falta o osso " + bone);
                var balls = _body.Renderer(KayaBody.Eyes);
                var skin = _body.Renderer(KayaBody.Face);
                if (balls == null) _errors.Add("falta a malha dos olhos");
                if (balls == null || skin == null || !_face.HasEyes) return;

                // What reaches the screen, not what was asked for: the meshes as they are drawn.
                var rest = Still(balls, new FaceHold());
                var turned = Still(balls, new FaceHold { Look = new Vector2(15f, 0f) });
                foreach (var side in new[] { -1, 1 })
                {
                    var name = side < 0 ? "esquerdo" : "direito";
                    var most = Moved(rest, turned, side);
                    if (most < 0.0015f) _errors.Add($"o globo {name} não gira: {1000f * most:F1} mm em 15 graus");
                    var turn = _face.TurnOf(side < 0);
                    if (turn.x < 8f) _errors.Add($"o olho {name} vira {turn.x:F1} graus dos 15 pedidos");
                }

                var open = Still(skin, new FaceHold());
                var gap = new Vector2(_face.LidGap(true), _face.LidGap(false));
                var shut = Still(skin, Expressions()[1].face);
                if (!_face.Measured) _errors.Add("as bordas das pálpebras não foram achadas na malha (ela precisa ser legível e abrir diante do globo)");
                foreach (var side in new[] { -1, 1 })
                {
                    var name = side < 0 ? "esquerda" : "direita";
                    float left = _face.LidGap(side < 0), was = side < 0 ? gap.x : gap.y, most = Moved(open, shut, side);
                    if (left > 0.12f || most < 0.003f)
                        _errors.Add($"a pálpebra {name} não fecha: a fresta vai de {was:F2} a {left:F2} do raio e a pele anda {1000f * most:F1} mm");
                }

                Debug.Log($"Rosto: {ModelledFace.Shapes - _face.Missing.Count} de {ModelledFace.Shapes} formas; fresta das pálpebras {gap.x:F2} e {gap.y:F2} do raio, " +
                    $"fechadas {_face.LidGap(true):F2} e {_face.LidGap(false):F2}.");
                _expression.HeldFace = null;
            }

            /// <summary>The points of a mesh with that face on it, in the axes of the body.</summary>
            private Vector3[] Still(SkinnedMeshRenderer skin, FaceHold hold)
            {
                _face.Hold(hold);
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                var points = mesh.vertices;
                var to = Quaternion.Inverse(_rig.transform.rotation);
                for (var i = 0; i < points.Length; i++) points[i] = to * (skin.transform.TransformPoint(points[i]) - _rig.Head.position);
                UnityEngine.Object.Destroy(mesh);
                return points;
            }

            private static float Moved(Vector3[] a, Vector3[] b, int side)
            {
                var most = 0f;
                for (var i = 0; i < a.Length; i++)
                    if (a[i].x * side > 0f) most = Mathf.Max(most, (a[i] - b[i]).sqrMagnitude);
                return Mathf.Sqrt(most);
            }

            // ------------------------------------------------------------ pictures

            private Vector3 Middle => _rig.Head.position + Vector3.up * 0.075f;
            private Vector3 Near => _rig.Head.position + Vector3.up * 0.050f;

            /// <summary>Which way the face is turned, in degrees. The heavy blow of the acting leaves her turned: the night is shot from the same sides as the day.</summary>
            private float Faced
            {
                get
                {
                    var front = Vector3.ProjectOnPlane(_rig.Head.rotation * Vector3.forward, Vector3.up);
                    return front.sqrMagnitude > 0.01f ? Quaternion.LookRotation(front).eulerAngles.y : 0f;
                }
            }

            private IEnumerator Portraits(string when)
            {
                _expression.HeldFace = new FaceHold();
                yield return Settle(4);
                var faced = Faced;
                using (var sheet = new Sheet(this, 3, 2, 640, 640))
                {
                    var turns = new[] { 0f, 38f, 90f };
                    for (var i = 0; i < 3; i++)
                    {
                        sheet.Shot(i, 0, Middle, Yaw(faced + turns[i], 2f), 0.44f);
                        sheet.Shot(i, 1, Near, Yaw(faced - turns[i] * 0.6f, i == 2 ? 24f : 0f), 0.24f);
                    }

                    sheet.Save("retrato-" + when);
                }

                _expression.HeldFace = null;
            }

            private IEnumerator EachShape()
            {
                using (var sheet = new Sheet(this, 9, 6, 400, 400))
                {
                    for (var i = 0; i < ModelledFace.Shapes; i++)
                    {
                        _expression.HeldFace = new FaceHold().With(ModelledFace.Names[i], 1f);
                        yield return Settle(2);
                        sheet.Shot(i % 9, i / 9, Near, Yaw(-16f, 0f), 0.26f);
                        sheet.SaveCell(i % 9, i / 9, "forma-" + ModelledFace.Names[i]);
                    }

                    sheet.Save("formas");
                }

                _expression.HeldFace = null;
            }

            private IEnumerator Faces(string when)
            {
                var faces = Expressions();
                _expression.HeldFace = new FaceHold();
                yield return Settle(4);
                var faced = Faced;
                using (var sheet = new Sheet(this, 5, 2, 560, 560))
                {
                    for (var i = 0; i < faces.Length; i++)
                    {
                        _expression.HeldFace = faces[i].face;
                        yield return Settle(2);
                        sheet.Shot(i % 5, i / 5, Near, Yaw(faced - 14f, 0f), 0.27f);
                    }

                    sheet.Save("expressoes-" + when);
                }

                _expression.HeldFace = null;
            }

            private IEnumerator Look()
            {
                using (var sheet = new Sheet(this, 3, 3, 520, 520))
                {
                    for (var row = 0; row < 3; row++)
                        for (var column = 0; column < 3; column++)
                        {
                            // Seen from the front her right is on the left of the picture.
                            _expression.HeldFace = new FaceHold { Look = new Vector2(1 - column, 1 - row) * 60f };
                            yield return Settle(2);
                            sheet.Shot(column, row, Near, Yaw(0f, 0f), 0.24f);
                        }

                    sheet.Save("olhar");
                }

                _expression.HeldFace = null;
            }

            /// <summary>The face left to itself: eight moments in as many seconds, then a blow that takes all she has and one that she takes.</summary>
            private IEnumerator Acting()
            {
                const int frames = 480;
                var shut = 0f;
                Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
                using (var sheet = new Sheet(this, 4, 2, 520, 520))
                {
                    for (var i = 0; i < frames; i++)
                    {
                        yield return new WaitForEndOfFrame();
                        shut = Mathf.Max(shut, _face.WeightOf(FaceShape.eyeBlinkLeft));
                        low = Vector2.Min(low, _face.TurnOf(true));
                        high = Vector2.Max(high, _face.TurnOf(true));
                        var at = i / 60;
                        if (i % 60 == 30) sheet.Shot(at % 4, at / 4, Near, Yaw(-20f, 2f), 0.27f);
                        yield return null;
                    }

                    sheet.Save("atuacao");
                }

                var stray = high - low;
                Debug.Log($"Rosto: em {frames / 60} s parado, a pálpebra chegou a {shut:F2} e o olhar andou {stray.x:F1} por {stray.y:F1} graus.");
                if (shut < 0.95f) _errors.Add("ela não pisca sozinha");
                if (stray.magnitude < 3f) _errors.Add("os olhos ficam parados");

                using (var sheet = new Sheet(this, 4, 2, 520, 520))
                {
                    for (var row = 0; row < 2; row++)
                    {
                        _animator.Play(row == 0 ? ActionKind.SlashHeavy : ActionKind.Hurt);
                        for (var i = 0; i < 4; i++)
                        {
                            yield return Settle(row == 0 ? 11 : 7);
                            var front = Vector3.ProjectOnPlane(_rig.Head.rotation * Vector3.forward, Vector3.up);
                            var turn = front.sqrMagnitude > 0.01f ? Quaternion.LookRotation(front).eulerAngles.y : 0f;
                            sheet.Shot(i, row, Near, Yaw(turn - 20f, 2f), 0.32f);
                        }

                        yield return Settle(90);
                    }

                    sheet.Save("golpes");
                }
            }

            // ------------------------------------------------------------ lens

            private static Vector3 Yaw(float turn, float pitch) => Quaternion.Euler(-pitch, turn, 0f) * Vector3.forward;

            private static IEnumerator Settle(int frames)
            {
                for (var i = 0; i < frames; i++) yield return null;
                yield return new WaitForEndOfFrame();
            }

            private sealed class Sheet : IDisposable
            {
                private readonly Session _s;
                private readonly Texture2D _sheet;
                private readonly RenderTexture _target;
                private readonly int _w, _h, _rows;

                public Sheet(Session s, int columns, int rows, int w, int h)
                {
                    _s = s;
                    _w = w;
                    _h = h;
                    _rows = rows;
                    _sheet = new Texture2D(columns * w, rows * h, TextureFormat.RGB24, false);
                    _target = new RenderTexture(w, h, 24) { antiAliasing = 4 };
                }

                /// <summary>One view from <paramref name="toward"/>, far away, framing <paramref name="size"/> metres up. The light follows the lens, from its upper left.</summary>
                public void Shot(int column, int row, Vector3 focus, Vector3 toward, float size)
                {
                    const float distance = 3f;
                    var lens = _s._lens;
                    var sun = _s._sky.Sun.transform;
                    toward = toward.normalized;
                    var rotation = Quaternion.LookRotation(-toward, Vector3.up);
                    lens.transform.SetPositionAndRotation(focus + toward * distance, rotation);
                    lens.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(size * 0.5f / distance);
                    lens.nearClipPlane = distance - 1f;
                    var was = sun.rotation;
                    var wasDir = Shader.GetGlobalVector(SunDirId);
                    var toSun = (toward * 0.75f + rotation * Vector3.up * 0.5f - rotation * Vector3.right * 0.45f).normalized;
                    sun.rotation = Quaternion.LookRotation(-toSun, Vector3.up);
                    Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, wasDir.w));

                    var active = RenderTexture.active;
                    lens.targetTexture = _target;
                    lens.Render();
                    RenderTexture.active = _target;
                    _sheet.ReadPixels(new Rect(0, 0, _w, _h), column * _w, (_rows - 1 - row) * _h);
                    RenderTexture.active = active;
                    lens.targetTexture = null;
                    sun.rotation = was;
                    Shader.SetGlobalVector(SunDirId, wasDir);
                }

                public void Save(string name) => Write(_sheet, name);

                public void SaveCell(int column, int row, string name)
                {
                    var cell = new Texture2D(_w, _h, TextureFormat.RGB24, false);
                    cell.SetPixels(_sheet.GetPixels(column * _w, (_rows - 1 - row) * _h, _w, _h));
                    Write(cell, name);
                    UnityEngine.Object.Destroy(cell);
                }

                private void Write(Texture2D picture, string name)
                {
                    File.WriteAllBytes(_s._stem + "-" + name + ".jpg", picture.EncodeToJPG(92));
                    _s._images++;
                }

                public void Dispose()
                {
                    UnityEngine.Object.Destroy(_sheet);
                    _target.Release();
                    UnityEngine.Object.Destroy(_target);
                }
            }

            private void Finish()
            {
                Pilot.ScriptedMove = null;
                Time.captureFramerate = 0;
                foreach (var error in _errors) Debug.LogError("Rosto: " + error + ".");
                Debug.Log("Rosto: captura com " + _images + " imagens e " + _errors.Count + " erros.");
                Application.Quit(_errors.Count == 0 && _images > 0 ? 0 : 1);
            }
        }
    }
}
