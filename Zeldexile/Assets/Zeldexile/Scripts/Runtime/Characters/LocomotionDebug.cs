using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Zeldexile.Player;
using Zeldexile.UI;

namespace Zeldexile.Characters
{
    /// <summary>
    /// F3 or -zxlocdebug. Measures the rendered joints after DirectLayer and foot placement.
    /// It never feeds its measurements back into the motor or the pose.
    /// </summary>
    [DefaultExecutionOrder(1400)]
    public sealed class LocomotionDebug : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindAnyObjectByType<LocomotionDebug>() != null) return;
            var go = new GameObject("Análise de locomoção");
            DontDestroyOnLoad(go);
            var display = go.AddComponent<LocomotionDebug>();
            display.useGUILayout = false;
            var args = System.Environment.GetCommandLineArgs();
            display._visible = System.Array.IndexOf(args, "-zxlocdebug") >= 0;
            if (display._visible && System.Array.IndexOf(args, "-zxlocslow") >= 0)
            {
                display._slow = true;
                display._view = 4;
                display._layer = 2;
            }
        }

        private static readonly string[] Views = { "Jogo", "Lateral", "Frente", "Costas", "Oblíqua" };
        private static readonly float[] Angles = { 0f, 90f, 180f, 0f, 40f };
        private static readonly string[] Layers = { "Apoios", "Eixos", "Clipe base" };
        private bool _visible, _paused, _slow, _step, _ownsTime;
        private float _oldScale, _oldFixed;
        private int _view, _layer;
        private PlayerMotor _motor;
        private CharacterAnimator _animator;
        private CharacterRig _rig;
        private DevMenu _menu;
        private Camera _camera;
        private Vector3 _lastRoot;
        private float _worldSpeed, _speed, _cadence, _length, _travel;
        private Foot _left, _right, _previous;
        private float _strike;

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f3Key.wasPressedThisFrame)
            {
                _visible = !_visible;
                if (!_visible) Release();
            }
            if (!_visible) return;
            if (kb.f9Key.wasPressedThisFrame) _layer = (_layer + 1) % Layers.Length;
            if (kb.f7Key.wasPressedThisFrame) _view = (_view + 1) % Views.Length;
            if (kb.f6Key.wasPressedThisFrame) _slow = !_slow;
            if (kb.f5Key.wasPressedThisFrame) _paused = !_paused;
            if (kb.f4Key.wasPressedThisFrame) _paused = _step = true;
        }

        private void OnDisable() => Release();

        private void Release()
        {
            _paused = _slow = _step = false;
            _view = 0;
            _rig = null;
            ControlTime();
        }

        // GameFeel writes the normal clock in Update. Leave it alone until a manual
        // command, then advance just one rendered frame after F4.
        private void ControlTime()
        {
            if (!_slow && !_paused)
            {
                if (_ownsTime && (Combat.GameFeel.Current == null || !Combat.GameFeel.Current.isActiveAndEnabled))
                {
                    Time.timeScale = _oldScale;
                    Time.fixedDeltaTime = _oldFixed;
                }
                _ownsTime = false;
                return;
            }
            if (!_ownsTime)
            {
                _oldScale = Time.timeScale;
                _oldFixed = Time.fixedDeltaTime;
                _ownsTime = true;
            }
            float rate = _slow ? 0.25f : 1f;
            Time.timeScale = _paused && !_step ? 0f : rate;
            Time.fixedDeltaTime = 0.02f * rate;
            _step = false;
        }

        // Only override the camera for rendering. Restore it before targeting, input
        // and the next camera update, including when cycling back to the game view.
        private readonly WaitForEndOfFrame _end = new();

        private IEnumerator Inspect(Camera cam, float yaw)
        {
            var eye = cam.transform;
            var original = new Pose(eye.position, eye.rotation);
            var view = Quaternion.Euler(5f, _motor.transform.eulerAngles.y + yaw, 0f);
            var pivot = _motor.transform.position + Vector3.up * 0.82f;
            float distance = 1.28f / Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * 0.5f);
            eye.SetPositionAndRotation(pivot - view * Vector3.forward * distance, view);
            yield return _end;
            if (eye != null) eye.SetPositionAndRotation(original.position, original.rotation);
        }

        private void LateUpdate()
        {
            if (!_visible) return;
            if (_motor == null)
            {
                _motor = FindAnyObjectByType<PlayerMotor>();
                _menu = FindAnyObjectByType<DevMenu>();
            }
            if (_motor != null && _animator == null) _animator = _motor.GetComponent<CharacterAnimator>();
            if (_motor == null || _animator == null || _animator.Rig == null)
            {
                Release();
                return;
            }
            _camera = Camera.main;
            if (_rig != _animator.Rig) ResetMeasurements();
            var root = _motor.transform.position;
            var delta = Vector3.ProjectOnPlane(root - _lastRoot, Vector3.up).magnitude;
            if (delta > 1.5f) ResetMeasurements();
            else if (Time.deltaTime > 0f)
            {
                _worldSpeed = delta / Time.deltaTime;
                _speed = Vector3.ProjectOnPlane(_motor.LocomotionVelocity, Vector3.up).magnitude;
                _travel += _speed * Time.deltaTime;
                if (Time.time - _strike > 1.25f || _speed < 0.08f)
                {
                    _previous = null;
                    _length = _cadence = 0f;
                }
            }
            _lastRoot = root;
            if (_left.Sample(_rig)) Strike(_left);
            if (_right.Sample(_rig)) Strike(_right);
            ControlTime();
            if (_view != 0 && _camera != null) StartCoroutine(Inspect(_camera, Angles[_view]));
        }

        private void ResetMeasurements()
        {
            _rig = _animator.Rig;
            _left = new Foot(_rig.LegL, _rig.KneeL, _rig.AnkleL, _rig.ToesL);
            _right = new Foot(_rig.LegR, _rig.KneeR, _rig.AnkleR, _rig.ToesR);
            _lastRoot = _motor.transform.position;
            _previous = null;
            _worldSpeed = _speed = _cadence = _length = _travel = 0f;
        }

        private void Strike(Foot foot)
        {
            if (foot == _previous || !_motor.IsGrounded || _speed < 0.08f) return;
            float elapsed = Time.time - _strike;
            if (_previous != null)
            {
                if (elapsed < 0.14f) return;
                _cadence = 60f / elapsed;
                _length = _travel;
            }
            _previous = foot;
            _travel = 0f;
            _strike = Time.time;
        }

        private sealed class Foot
        {
            public readonly Transform Thigh, Knee, Ankle, Toes;
            public readonly Vector3[] Trail = new Vector3[32];
            public int Samples;
            public bool Down;
            public float Gap, Slip, Slope;
            public Vector3 Sole;
            private Matrix4x4 _lastAnkle, _lastToes;
            private float _lastSample;
            private Transform _floor;
            private Matrix4x4 _lastFloor;

            public Foot(Transform thigh, Transform knee, Transform ankle, Transform toes)
            {
                Thigh = thigh;
                Knee = knee;
                Ankle = ankle;
                Toes = toes;
            }

            public bool Sample(CharacterRig rig)
            {
                if (Ankle == null || (Time.deltaTime <= 0f && Samples > 0)) return false;
                Gap = float.PositiveInfinity;
                Vector3 old = default;
                RaycastHit floor = default;
                foreach (var (bone, local) in rig.Contacts)
                {
                    if (bone != Ankle && bone != Toes) continue;
                    var pt = bone.TransformPoint(local);
                    if (!Physics.Raycast(pt + Vector3.up * 0.48f, Vector3.down, out var hit, 1.2f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    float gap = pt.y - hit.point.y;
                    if (gap >= Gap) continue;
                    Sole = pt;
                    Gap = gap;
                    floor = hit;
                    // Compare the same material point on both frames even during heel-to-toe roll.
                    old = (bone == Ankle ? _lastAnkle : _lastToes).MultiplyPoint3x4(local);
                }
                bool wasDown = Down;
                Down = Gap < (wasDown ? 0.026f : 0.015f);
                if (Down && !wasDown) Slip = 0f;
                if (Down && wasDown)
                {
                    if (_floor != null && _floor == floor.transform)
                        old = _floor.TransformPoint(_lastFloor.MultiplyPoint3x4(old));
                    Slip += Vector3.ProjectOnPlane(Sole - old, floor.normal).magnitude;
                }
                _floor = floor.transform;
                if (_floor != null)
                {
                    _lastFloor = _floor.worldToLocalMatrix;
                    Slope = Vector3.Angle(Vector3.up, floor.normal);
                }
                _lastAnkle = Ankle.localToWorldMatrix;
                if (Toes != null) _lastToes = Toes.localToWorldMatrix;
                if (Samples == 0 || Time.time - _lastSample >= 0.023f)
                {
                    Trail[Samples++ % Trail.Length] = Ankle.position;
                    _lastSample = Time.time;
                }
                return Down && !wasDown;
            }
        }

        private static readonly Color Panel = new(0.025f, 0.067f, 0.095f, 0.94f);
        private static readonly Color Muted = new(0.72f, 0.8f, 0.84f);
        private static readonly Color Left = new(0.26f, 0.95f, 0.91f);
        private static readonly Color Right = new(1f, 0.67f, 0.31f);
        private static readonly Color Target = new(0.83f, 0.59f, 1f);
        private static readonly Color Mass = new(0.8f, 1f, 0.25f);
        private static readonly Color Warn = new(1f, 0.4f, 0.42f);
        private float _scale, _width, _height;
        private GUIStyle _font, _heading;

        private void OnGUI()
        {
            if (!_visible || Event.current.type != EventType.Repaint || _rig == null || _camera == null ||
                _motor == null || _animator == null || _rig.AnkleL == null || _rig.AnkleR == null) return;
            _font ??= new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
            _heading ??= new GUIStyle(_font) { fontStyle = FontStyle.Bold };
            _scale = Mathf.Min(Screen.width / 1140f, Screen.height / 690f);
            _width = Screen.width / _scale;
            _height = Screen.height / _scale;
            var matrix = GUI.matrix;
            var tint = GUI.color;
            int depth = GUI.depth;
            try
            {
                GUI.depth = -40;
                GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
                DrawPose();
                Panels();
            }
            finally
            {
                GUI.matrix = matrix;
                GUI.color = tint;
                GUI.depth = depth;
            }
        }

        private static void Box(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        private void Text(float x, float y, string label, Color color, bool bold = false)
        {
            GUI.color = color;
            GUI.Label(new Rect(x, y, 400f, 21f), label, bold ? _heading : _font);
        }

        private bool Project(Vector3 pt, out Vector2 pos)
        {
            var p = _camera.WorldToScreenPoint(pt);
            pos = new Vector2(p.x / _scale, _height - p.y / _scale);
            return p.z > _camera.nearClipPlane;
        }

        private void Dot(Vector3 p, Color color, float size)
        {
            if (!Project(p, out var v)) return;
            Box(v.x - size / 2 - 1f, v.y - size / 2 - 1f, size + 2f, size + 2f, Panel);
            Box(v.x - size / 2, v.y - size / 2, size, size, color);
        }

        private void Line(Vector3 p, Vector3 q, Color color, float weight = 1.85f)
        {
            if (!Project(p, out var a) || !Project(q, out var b)) return;
            var d = b - a;
            if (d.sqrMagnitude < 0.1f) return;
            var matrix = GUI.matrix;
            var rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            GUI.matrix = matrix * Matrix4x4.TRS(a, rotation, Vector3.one);
            Box(0f, -weight / 2, d.magnitude, weight, color);
            GUI.matrix = matrix;
        }

        private void DrawPose()
        {
            var r = _rig;
            var skel = r.Direct != null ? r.Direct.Skeleton : null;
            if (_layer == 1 && skel != null)
            {
                for (int i = 0; i < skel.Bones.Count; i++)
                    if (skel.Parents[i] >= 0)
                        Line(skel.Bones[skel.Parents[i]].position, skel.Bones[i].position, Muted, 1.2f);
            }
            void Joint(Transform joint, Color color)
            {
                if (joint == null) return;
                Vector3 p = joint.position;
                if (joint != r.Hips) Line(joint.parent.position, p, color);
                if (_layer == 1)
                {
                    Line(p, p + joint.right * 0.075f, Warn);
                    Line(p, p + joint.up * 0.075f, Mass);
                    Line(p, p + joint.forward * 0.075f, Color.cyan);
                }
                Dot(p, color, 4f);
            }
            Joint(r.Torso, Color.white); Joint(r.Chest, Color.white);
            Joint(r.Neck, Color.white); Joint(r.Head, Color.white);
            Joint(r.ClavicleL, Left); Joint(r.ArmL, Left); Joint(r.ElbowL, Left); Joint(r.WristL, Left);
            Joint(r.ClavicleR, Right); Joint(r.ArmR, Right); Joint(r.ElbowR, Right); Joint(r.WristR, Right);
            Joint(r.LegL, Left); Joint(r.KneeL, Left); Joint(r.AnkleL, Left); Joint(r.ToesL, Left);
            Joint(r.LegR, Right); Joint(r.KneeR, Right); Joint(r.AnkleR, Right); Joint(r.ToesR, Right);

            var root = _motor.transform.position;
            var hip = r.Hips.position;
            // Approximate segment masses. Use the final post-IK limb centres, not just the pelvis.
            Vector3 At(Transform joint) => joint != null ? joint.position : hip;
            var com = Vector3.Lerp(hip, r.Neck != null ? r.Neck.position : r.Head.position, 0.46f) * 0.5f + r.Head.position * 0.08f
                + (r.ArmL.position + r.ArmR.position) * 0.015f + (At(r.ElbowL) + At(r.ElbowR)) * 0.025f
                + (At(r.WristL) + At(r.WristR)) * 0.01f
                + (r.LegL.position + r.LegR.position) * 0.05f + (r.KneeL.position + r.KneeR.position) * 0.075f
                + (r.AnkleL.position + r.AnkleR.position) * 0.035f;
            Line(root, hip, Muted, 1f);
            Dot(root, Color.white, 9f);
            Dot(hip, Right, 9f);
            Dot(com, Mass, 8f);
            if (_layer == 0)
            {
                DrawFoot(_left, _animator.TargetL, Left);
                DrawFoot(_right, _animator.TargetR, Right);
            }
            else if (_layer == 2) DrawSource();
        }

        private void DrawFoot(Foot foot, Vector3 target, Color color)
        {
            int n = foot.Trail.Length;
            for (int i = 1; i < Mathf.Min(foot.Samples, n); i++)
            {
                int k = foot.Samples - i;
                color.a = 1f - i / (float)n;
                Line(foot.Trail[k % n], foot.Trail[(k - 1) % n], color);
            }
            var knee = foot.Knee.position;
            var pole = Vector3.ProjectOnPlane(knee - foot.Thigh.position, foot.Ankle.position - foot.Thigh.position);
            Line(knee, knee + pole.normalized * 0.13f, Target);
            if (_animator.AdaptFeet && _motor.IsGrounded && (target - foot.Ankle.position).sqrMagnitude < 1f)
            {
                Line(target - _camera.transform.right * 0.035f, target + _camera.transform.right * 0.035f, Target, 3f);
                Line(target - Vector3.up * 0.035f, target + Vector3.up * 0.035f, Target, 3f);
            }
            if (float.IsInfinity(foot.Gap)) return;
            var hit = foot.Sole - Vector3.up * foot.Gap;
            Line(hit, foot.Sole, Muted, 1f);
            Dot(hit, foot.Gap < -0.01f ? Warn : foot.Down ? Mass : Muted, foot.Down ? 8f : 4f);
        }

        // Reconstruct the original clip at the same phase, registered to today's
        // pelvis and limb lengths. No transforms in the live skeleton are changed.
        private void DrawSource()
        {
            var clip = _animator.PreviewClip ?? (_animator.RunBlend < 0.5f ? _rig.Walk : _rig.Run);
            if (clip == null || !_motor.IsGrounded) return;
            float phase = _animator.PreviewClip != null ? _animator.PreviewTime / clip.Duration
                : _animator.GaitPhase + clip.LeftStrike;
            var pose = clip.Sample(phase);
            var hips = _rig.Hips;
            var basis = hips.parent.rotation * CharacterAnimator.N(pose.Hips);
            void Limb(Foot limb, Quaternion leg, Quaternion shin, Quaternion ankle)
            {
                var a = hips.position + basis * limb.Thigh.localPosition;
                var q = basis * CharacterAnimator.N(leg);
                var b = a + q * limb.Knee.localPosition;
                q *= CharacterAnimator.N(shin);
                var c = b + q * limb.Ankle.localPosition;
                Line(a, b, Target, 2.5f);
                Line(b, c, Target, 2.5f);
                if (limb.Toes != null) Line(c, c + q * CharacterAnimator.N(ankle) * limb.Toes.localPosition, Target);
                Dot(b, Target, 5f);
            }
            Limb(_left, pose.LegL, pose.KneeL, pose.AnkleL);
            Limb(_right, pose.LegR, pose.KneeR, pose.AnkleR);
        }

        private void Panels()
        {
            float y = (_height - 316f) / 2;
            Box(16f, y, 258f, 339f, Panel);
            Box(16f, y, 3f, 339f, Left);
            Text(30, y + 11, "LOCOMOÇÃO", Left, true);
            Text(177, y + 11, _paused ? "Pausa" : $"{Time.timeScale:0.##}×", Color.white, true);
            void Row(int pos, string label, string value)
            {
                Text(30, y + pos, label, Muted);
                Text(169, y + pos, value, Color.white, true);
            }
            Row(42, "Velocidade real", $"{_worldSpeed:F2} m/s");
            Row(65, "Relativa ao solo", $"{_speed:F2} m/s");
            Row(88, "Solicitada", $"{_motor.RequestedGroundSpeed:F2} m/s");
            Row(111, "Passos por min", _cadence > 0f ? $"{_cadence:F0}" : "—");
            Row(134, "Último passo", _length > 0f ? $"{_length:F2} m" : "—");
            Row(157, "Peso do trote", $"{_animator.RunBlend * 100f:F0} %");
            Row(180, "Camada direta", $"{(_rig.Direct != null ? _rig.Direct.Weight : 0f) * 100f:F0} %");
            Row(203, "Câmera", Views[_view]);
            Row(226, "Camada", Layers[_layer]);
            Box(31, y + 257, 222, 1, Muted);
            Text(30, y + 265, "Raiz", Color.white);
            Text(84, y + 265, "Pelve", Right);
            Text(145, y + 265, "Massa estimada", Mass);
            if (_layer == 1)
            {
                Text(30, y + 286, "Eixo X", Warn);
                Text(107, y + 286, "Eixo Y", Mass);
                Text(184, y + 286, "Eixo Z", Color.cyan);
            }
            else Text(30, y + 286, _layer == 0 ? "Alvo IK + direção do joelho" : "Pernas do clipe original", Target);
            Text(30, y + 307, "F9   Alternar camada", Muted);

            if (_menu == null || !_menu.IsOpen)
            {
                var r = _rig;
                var phase = _animator.PreviewClip != null ? _animator.PreviewTime / _animator.PreviewClip.Duration
                    - _animator.PreviewClip.LeftStrike : _animator.GaitPhase;
                FootPanel(_left, "ESQUERDA", Left, phase, y, r.ArmL, r.ElbowL, r.WristL);
                FootPanel(_right, "DIREITA", Right, phase + 0.5f, y + 164, r.ArmR, r.ElbowR, r.WristR);
            }
            float x = (_width - 710f) / 2;
            Box(x, _height - 44f, 710f, 32f, Panel);
            Text(x + 10, _height - 39f, "F4 +1 quadro   F5 Pausa   F6 0,25×   F7 Vista", Color.white, true);
            Text(x + 380, _height - 39f, "F3  Sair    '  Estados e clipes    F10  HUD", Color.white, true);
        }

        private void FootPanel(Foot foot, string side, Color color, float phase, float y,
            Transform arm, Transform elbow, Transform wrist)
        {
            float x = _width - 280f;
            Box(x, y, 264f, 152f, Panel);
            Box(x + 261, y, 3f, 152f, color);
            x += 12;
            Text(x, y + 7, side, color, true);
            Text(x + 143, y + 7, foot.Down ? "APOIO" : "LIVRE", foot.Down ? Mass : Muted, true);
            Text(x, y + 30, $"Fase   {Mathf.Repeat(phase, 1f) * 100:F0} %", Color.white);
            string slope = float.IsInfinity(foot.Gap) ? "—" : $"{foot.Slope:F1}°";
            Text(x + 118, y + 30, $"Solo   {slope}", Color.white);
            Text(x, y + 52, $"Deslize no apoio   {foot.Slip * 100:F1} cm", Muted);
            string gap = float.IsInfinity(foot.Gap) ? "Sem solo" :
                $"{(foot.Gap < 0 ? "Penetração" : "Folga")}   {Mathf.Abs(foot.Gap) * 100:F1} cm";
            Text(x, y + 74, gap, foot.Gap < -0.01f ? Warn : Muted);
            // Diagnostic flexion bands, never a clamp on the player's joints.
            void Bend(string label, Transform a, Transform b, Transform c, int max, float offset)
            {
                if (a == null || b == null || c == null) return;
                float angle = Vector3.SignedAngle(b.position - a.position, c.position - b.position,
                    b == foot.Knee ? b.right : -b.right);
                Text(x, y + offset, $"{label}   {angle:F0}°   /   0–{max}°", angle > max || angle < -2f ? Warn : Muted);
            }
            Bend("Joelho", foot.Thigh, foot.Knee, foot.Ankle, 145, 96);
            Bend("Cotovelo", arm, elbow, wrist, 155, 118);
        }
    }
}
