using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Swings the coat skirt panels (front and back, per side) hung at the hip joints. A panel follows its thigh
    /// only where the thigh swings into it: the front one with the hip flexion, the back one with the extension
    /// (and a share of a deep flexion), both with the abduction, and none with the twist or with a leg swinging away. The hem keeps a little slack
    /// before the thigh reaches it, so in small strides the skirt stays with the pelvis; the slack is gone by
    /// large swings, where the panel lies on the thigh instead of cutting into it. The front panel keeps more
    /// slack, so it does not swing with every stride. Between the hip joints, the crotch turns with the swing both
    /// thighs share.
    /// </summary>
    // After the final retargeted pose (DirectLayer, HeroPresenter), before the skinning.
    [DefaultExecutionOrder(1185)]
    internal sealed class HeroSkirt : MonoBehaviour
    {
        private static readonly string[] Names = { "Saia frente E", "Saia tras E", "Saia frente D", "Saia tras D", "Entrepernas" };
        // Degrees the thigh swings before it reaches the hem, and the swing by which the cloth has taken it up.
        private const float Slack = 4f, SlackTaken = 35f, SlackGone = 75f;
        // The front panel hangs loose over the thigh: with the slack above it followed each stride like a trouser
        // leg (90% of the thigh's sweep). It is taken up only by high knees, and even then the panel trails the
        // thigh by FrontLag: on it, the hem's front corner tore 1.5 times.
        private const float FrontSlack = 12f, FrontTaken = 50f, FrontGone = 90f, FrontLag = 2.5f;
        // Past this hip flexion the back panel is drawn round the buttock and takes a share of the swing: held at
        // the pelvis, the trousers below its hem stretched to the raised knee. Walking strides stay under it. The
        // share levels off towards DrawnMost: in a squat the panel stuck out behind as a stiff wedge.
        private const float Drawn = 40f, DrawnShare = 0.5f, DrawnMost = 25f;
        // The crotch stays with the pelvis while either thigh swings less than CrotchEngaged (standing, strides):
        // turning with the standing pose's 11 degrees, it followed one leg swung back. By CrotchFull it turns
        // with the thighs.
        private const float CrotchEngaged = 20f, CrotchFull = 60f;

        private Transform _hips, _crotch;
        private readonly Transform[] _thighs = new Transform[2], _knees = new Transform[2], _panels = new Transform[4];
        private readonly Vector3[] _rest = new Vector3[2];
        private readonly float[] _swing = new float[2];
        private Vector3 _right, _up, _forward;

        /// <summary>
        /// Front and back panels of each side, at the hip joints, and the crotch between the joints, at rest with
        /// the pelvis.
        /// </summary>
        internal static Transform[] Hang(Dictionary<string, Transform> bones)
        {
            var hips = bones["Hips"];
            var hung = new Transform[Names.Length];
            for (int k = 0; k < hung.Length; ++k)
            {
                var bone = new GameObject(Names[k]).transform;
                bone.SetParent(hips, false);
                bone.position = k < 4 ? bones[k < 2 ? "LeftUpLeg" : "RightUpLeg"].position
                    : (bones["LeftUpLeg"].position + bones["RightUpLeg"].position) * 0.5f;
                hung[k] = bone;
            }
            return hung;
        }

        internal void Bind(Transform root, Dictionary<string, Transform> bones, Transform[] panels)
        {
            _hips = bones["Hips"];
            System.Array.Copy(panels, _panels, _panels.Length);
            _crotch = panels.Length > _panels.Length ? panels[_panels.Length] : null;
            _right = _hips.InverseTransformDirection(root.right);
            _up = _hips.InverseTransformDirection(root.up);
            _forward = _hips.InverseTransformDirection(root.forward);
            for (int side = 0; side < 2; ++side)
            {
                _thighs[side] = bones[side == 0 ? "LeftUpLeg" : "RightUpLeg"];
                _knees[side] = bones[side == 0 ? "LeftLeg" : "RightLeg"];
                _rest[side] = Direction(side);
            }
        }

        private Vector3 Direction(int side) =>
            _hips.InverseTransformDirection(_knees[side].position - _thighs[side].position).normalized;

        // Swing of a thigh direction from straight down in the body's sagittal plane (degrees, forward positive).
        private float Ahead(Vector3 d) => Mathf.Atan2(Vector3.Dot(d, _forward), -Vector3.Dot(d, _up)) * Mathf.Rad2Deg;

        // Lean of a thigh direction out of the sagittal plane (degrees, outward positive); defined in every pose,
        // unlike a frontal-plane angle once the thigh is horizontal.
        private static float Aside(Vector3 d, Vector3 outward) => Mathf.Asin(Mathf.Clamp(Vector3.Dot(d, outward), -1f, 1f)) * Mathf.Rad2Deg;

        private static float Push(float swing, float slack = Slack, float taken = SlackTaken, float gone = SlackGone, float lag = 0f)
        {
            float left = Mathf.Lerp(slack, lag, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(taken, gone, Mathf.Abs(swing))));
            return Mathf.Sign(swing) * Mathf.Max(0f, Mathf.Abs(swing) - left);
        }

        private void LateUpdate()
        {
            if (_hips == null) return;
            for (int side = 0; side < 2; ++side)
            {
                var outward = side == 0 ? -_right : _right;
                var rest = _rest[side];
                var now = Direction(side);
                float ahead = Ahead(rest), aside = Aside(rest, outward);
                float swing = Mathf.DeltaAngle(ahead, Ahead(now));
                _swing[side] = swing;
                float flexion = Push(swing);
                float lead = Push(swing, FrontSlack, FrontTaken, FrontGone, FrontLag);
                float drawn = DrawnMost * (float)System.Math.Tanh(Mathf.Max(0f, swing - Drawn) * DrawnShare / DrawnMost);
                float abduction = Mathf.Max(0f, Push(Aside(now, outward) - aside));
                _panels[2 * side].localRotation = Towards(rest, ahead + Mathf.Max(0f, lead), aside + abduction, outward);
                _panels[2 * side + 1].localRotation = Towards(rest, ahead + Mathf.Min(0f, flexion) + drawn, aside + abduction, outward);
            }
            if (_crotch == null) return;
            // The crotch turns with the flexion both thighs share (a squat): the midline above the crotch keeps to
            // neither thigh, and held to the pelvis it hung below the seat in a squat.
            float shared = Mathf.Min(_swing[0], _swing[1]);
            float both = shared <= 0f ? 0f : shared * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CrotchEngaged, CrotchFull, shared));
            both *= Mathf.Deg2Rad;
            _crotch.localRotation = Quaternion.FromToRotation(-_up, _forward * Mathf.Sin(both) - _up * Mathf.Cos(both));
        }

        private Quaternion Towards(Vector3 rest, float ahead, float aside, Vector3 outward)
        {
            float a = ahead * Mathf.Deg2Rad, b = aside * Mathf.Deg2Rad;
            var d = outward * Mathf.Sin(b) + (_forward * Mathf.Sin(a) - _up * Mathf.Cos(a)) * Mathf.Cos(b);
            return Quaternion.FromToRotation(rest, d);
        }
    }
}
