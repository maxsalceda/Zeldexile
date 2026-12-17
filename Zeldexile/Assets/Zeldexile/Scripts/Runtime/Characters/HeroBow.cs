using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    // Reach for the bow after the body pose but before the skin follows the arm.
    [DefaultExecutionOrder(960)]
    internal sealed class BowTransfer : MonoBehaviour
    {
        internal HeroBow Bow;
        internal CharacterRig Rig;

        private void LateUpdate()
        {
            if (Bow == null || Bow.BackSocket == null || Bow.Reach <= 0f || Bow.Reach >= 1f) return;
            BowPose.Carry(Rig, Bow.BackSocket, Bow.Reach);
        }
    }

    /// <summary>Recurved bow. The carried copy is static. Only the bow in use flexes,
    /// following the two wrists after the final skeletal pose has been applied.</summary>
    [DefaultExecutionOrder(1180)]
    public sealed class HeroBow : MonoBehaviour
    {
        private static readonly Color Yew = new Color32(94, 46, 31, 12);
        private static readonly Color Heartwood = new Color32(162, 87, 43, 15);
        private static readonly Color Binding = new Color32(49, 32, 36, 10);
        private static readonly Color Teal = new Color32(21, 158, 155, 164);
        private static readonly Color Brass = new Color32(242, 174, 74, 255);
        private static readonly Color Cord = new Color32(249, 211, 150, 14);
        private const float Brace = 0.165f;
        private const float FullDraw = 0.72f;

        private static Mesh _rest;
        private static Vector3[] _braced, _drawn;
        private CharacterRig _rig;
        private PlayerCombat _combat;
        private MeshRenderer _display;
        private Mesh _dynamic;
        private Vector3[] _points;
        private float _lastShot = -10f;
        private float _weight;
        private Transform _arrow;
        public Transform BackSocket { get; set; }
        public float Reach { get; set; } = 1f;

        /// <summary>Shared, braced bow for the back socket and equipment on the ground.</summary>
        internal static Mesh RestMesh()
        {
            if (_rest == null)
            {
                var shape = new Bowyer();
                _rest = shape.Finish();
                _braced = shape.Braced.ToArray();
                _drawn = shape.Drawn.ToArray();
            }
            return _rest;
        }

        public static List<Renderer> Fit(CharacterRig rig, List<Renderer> originals, bool equipped)
        {
            if (rig == null) return originals;
            var anchor = equipped ? rig.WristL : rig.Chest != null ? rig.Chest : rig.Torso;
            if (anchor == null) return originals;
            var rest = RestMesh();
            var socket = TravelGear.Piece(equipped ? "Pulso E~Arco@wood" : "Tórax~Arco Costas@wood",
                anchor, Vector3.zero, Quaternion.identity);
            var display = socket.GetComponent<MeshRenderer>();
            display.enabled = false;
            if (equipped)
            {
                var bow = socket.gameObject.AddComponent<HeroBow>();
                var transfer = socket.gameObject.AddComponent<BowTransfer>();
                transfer.Bow = bow;
                transfer.Rig = rig;
                var arrow = TravelGear.Piece("Flecha", socket.transform, Vector3.zero, Quaternion.identity);
                arrow.sharedMesh = TravelGear.Arrow();
                bow._arrow = arrow.transform;
                bow._arrow.gameObject.SetActive(false);
                bow._rig = rig;
                bow._display = display;
                bow._points = new Vector3[_braced.Length];
                bow._dynamic = Instantiate(rest);
                bow._dynamic.MarkDynamic();
                socket.sharedMesh = bow._dynamic;
                bow._combat = rig.GetComponentInParent<PlayerCombat>();
                if (bow._combat != null) bow._combat.Acted += bow.OnAction;
            }
            else
            {
                // Flat on the leather pad, inside the shield plane. In the body frame,
                // the upper tip clears the right shoulder and the lower one clears the bag.
                socket.transform.localPosition = new Vector3(0.052f, -0.033f, -0.154f);
                socket.transform.localRotation = Quaternion.LookRotation(new Vector3(0.72f, -0.69f, 0f),
                    new Vector3(0.69f, 0.72f, 0f));
                socket.sharedMesh = rest;
            }
            if (originals != null)
                foreach (var part in originals)
                    if (part != null) part.enabled = false;
            return new List<Renderer> { display };
        }

        // Preserve the physical projectile and its hit point. The fletching trails
        // the tip, with a short streak so the shaft remains legible across frames.
        public static void Flight(Transform projectile)
        {
            projectile.localScale = Vector3.one;
            projectile.GetComponent<Renderer>().enabled = false;
            var arrow = TravelGear.Piece("Flecha em voo", projectile, Vector3.back * 0.80f, Quaternion.identity);
            arrow.sharedMesh = TravelGear.Arrow();
            var streak = arrow.gameObject.AddComponent<TrailRenderer>();
            streak.sharedMaterial = Palette.Glow(Color.white);
            streak.startColor = new Color(1f, 0.92f, 0.71f, 0.79f);
            streak.endColor = new Color(1f, 0.82f, 0.56f, 0f);
            streak.startWidth = 0.025f;
            streak.endWidth = 0.003f;
            streak.time = 0.055f;
            streak.minVertexDistance = 0.04f;
            streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            streak.receiveShadows = false;
        }

        private void OnAction(ActionKind kind)
        {
            if (kind == ActionKind.Shoot) _lastShot = Time.time;
        }

        private void OnDestroy()
        {
            if (_combat != null) _combat.Acted -= OnAction;
            if (_dynamic != null) Destroy(_dynamic);
        }

        private void LateUpdate()
        {
            if (!_display.enabled)
            {
                _weight = 0f;
                if (_arrow.gameObject.activeSelf) _arrow.gameObject.SetActive(false);
                return;
            }
            var body = _rig.transform;
            var grip = _rig.WristL.TransformPoint(BowPose.Grip);
            var camera = _combat != null && _combat.Motor != null ? _combat.Motor.CameraRig : null;
            var pitch = camera != null ? Mathf.Clamp(camera.Pitch, -40f, 58f) : 0f;
            var bow = body.rotation * Quaternion.Euler(pitch, 0f, 0f);
            var sight = bow * Vector3.forward;
            var shelf = grip + bow * BowPose.Shelf;
            var depth = _rig.WristR != null ? Vector3.Dot(shelf - _rig.WristR.TransformPoint(BowPose.Hook), sight) : Brace;
            // The left hand comes up from the side. Avoid flipping the bow while
            // the string hand is still on its way to the cheek.
            var align = Mathf.InverseLerp(0.06f, 0.31f, depth);
            var orientation = Quaternion.Slerp(body.rotation, bow, align);
            if (BackSocket != null && Reach < 1f)
            {
                // Stay on the back until the hand actually reaches the lower limb.
                orientation = Quaternion.Slerp(BackSocket.rotation, orientation, BowPose.Transfer(Reach));
                var hold = grip - orientation * BowPose.CarryPoint(Reach);
                grip = Vector3.Lerp(BackSocket.position, hold, Mathf.SmoothStep(0f, 1f, (Reach - 0.16f) / 0.06f));
            }
            transform.SetPositionAndRotation(grip, orientation);
            var elapsed = Time.time - _lastShot;
            var reload = Mathf.SmoothStep(0f, 1f, (elapsed - 0.07f) / 0.18f);
            var target = Mathf.InverseLerp(Brace, FullDraw, depth) * align * reload *
                Mathf.InverseLerp(0.82f, 1f, Reach);
            _weight = Mathf.MoveTowards(_weight, target, Time.deltaTime * (elapsed < 0.08f ? 24f : 6f));
            for (var i = 0; i < _points.Length; i++)
                _points[i] = Vector3.LerpUnclamped(_braced[i], _drawn[i], _weight);
            bool loaded = Reach >= 0.98f && reload > 0.75f && align > 0.4f && _combat != null && _combat.Character.Arrows > 0;
            if (_arrow.gameObject.activeSelf != loaded) _arrow.gameObject.SetActive(loaded);
            _arrow.localPosition = BowPose.Shelf + Vector3.back * Mathf.Lerp(Brace, FullDraw, _weight);
            _dynamic.vertices = _points;
            _dynamic.RecalculateNormals();
            _dynamic.RecalculateBounds();
        }

        // Two synchronized profiles in millimetres. The grip and brass collars stay
        // rigid. Each nock folds toward the archer, shortening the span of the tips.
        private sealed class Bowyer
        {
            public readonly List<Vector3> Braced = new();
            public readonly List<Vector3> Drawn = new();
            private readonly List<Color32> _colors = new();
            private readonly List<int> _faces = new();

            private void Tri(int a, int b, int c)
            {
                _faces.Add(a);
                _faces.Add(b);
                _faces.Add(c);
            }

            private void Ring(int sign, float height, float depth, float width, float thick,
                Color tint, bool first = false, bool last = false, bool stringPoint = false)
            {
                const int sides = 10;
                var baseIndex = Braced.Count;
                var t = Mathf.Clamp01((height - 130f) / 410f);
                var flex = t * t;
                var point = new Vector3(0, sign * height, depth);
                var pull = point + new Vector3(0, -sign * flex * 135f, -flex * 197f);
                if (stringPoint)
                {
                    point = (BowPose.Shelf + Vector3.back * Brace) * 1000f;
                    pull = (BowPose.Shelf + Vector3.back * FullDraw) * 1000f;
                }
                for (int j = 0; j < sides; j++)
                {
                    var angle = j * (Mathf.PI * 2f / sides);
                    var section = new Vector3(Mathf.Cos(angle) * width, 0, -sign * Mathf.Sin(angle) * thick);
                    Braced.Add((point + section) * 0.001f);
                    Drawn.Add((pull + section) * 0.001f);
                    _colors.Add(tint == Yew && (j == 0 || j == 5) ? Heartwood : tint);
                    if (first) continue;
                    var a = baseIndex + j;
                    var b = baseIndex + (j + 1) % sides;
                    Tri(a - sides, b - sides, a);
                    Tri(a, b - sides, b);
                }
                if (!first && !last) return;
                for (int j = 1; j < sides - 1; j++)
                {
                    if (first) Tri(baseIndex, baseIndex + j + 1, baseIndex + j);
                    else Tri(baseIndex, baseIndex + j, baseIndex + j + 1);
                }
            }

            private void Limb(int s)
            {
                // Wrapped grip, swept shoulders with an enamel inlay and gold ferrules.
                Ring(s, 0, 0, 14, 17, Binding, true);
                for (var i = 1; i < 10; i++)
                    Ring(s, i * 7f, 0, i % 2 == 0 ? 14 : 15, 17, i % 2 == 0 ? Binding : Yew);
                Ring(s, 66, 0, 16, 18, Brass);
                Ring(s, 73, 0, 18, 21, Brass);
                Ring(s, 76, 0, 18, 21, Binding);
                Ring(s, 92, 4, 19, 23, Yew);
                Ring(s, 116, 10, 22, 25, Brass);
                Ring(s, 122, 11, 23, 25, Brass);
                Ring(s, 125, 11, 21, 23, Teal);
                Ring(s, 158, 12, 17, 20, Teal);
                Ring(s, 162, 12, 18, 21, Brass);
                Ring(s, 167, 11, 18, 21, Brass);
                Ring(s, 174, 10, 16, 18, Yew);
                Ring(s, 211, 1, 15, 15, Yew);
                Ring(s, 252, -14, 14, 13, Yew);
                Ring(s, 295, -37, 13, 12, Yew);
                Ring(s, 336, -66, 12, 11, Yew);
                Ring(s, 379, -103, 11, 10, Yew);
                Ring(s, 410, -129, 11, 10, Brass);
                Ring(s, 415, -133, 12, 11, Brass);
                Ring(s, 423, -140, 12, 11, Teal);
                Ring(s, 455, -161, 11, 10, Teal);
                Ring(s, 461, -164, 11, 10, Brass);
                Ring(s, 466, -166, 11, 10, Brass);
                Ring(s, 490, -172, 10, 9, Yew);
                Ring(s, 511, -172, 9, 9, Yew);
                Ring(s, 529, -168, 9, 8, Binding);
                Ring(s, 537, -166, 10, 10, Brass);
                Ring(s, 543, -164, 10, 10, Brass);
                Ring(s, 558, -156, 6, 7, Teal);
                Ring(s, 567, -149, 2, 3, Brass, last: true);
                // The same tip deformation drives both the cord and the limb.
                Ring(s, 0, -Brace * 1000, 1.7f, 1.7f, Cord, first: true, stringPoint: true);
                Ring(s, 540, -Brace * 1000, 1.7f, 1.7f, Cord, last: true);
            }

            public Mesh Finish()
            {
                Limb(-1);
                Limb(1);
                var mesh = new Mesh { name = "Arco de teixo e esmalte" };
                mesh.SetVertices(Braced);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_faces, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
