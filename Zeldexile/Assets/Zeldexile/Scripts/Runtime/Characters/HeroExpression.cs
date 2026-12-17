using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>Facial acting on the Meshy hero. The jaw has its own deformation, while
    /// the eyelids, brows, irises and lips follow the face in bind space.</summary>
    [DefaultExecutionOrder(1210)]
    public sealed class HeroExpression : MonoBehaviour
    {
        private static readonly int Face = Shader.PropertyToID("_ZxFace");
        private static readonly int Acting = Shader.PropertyToID("_ZxActing");
        private static readonly int Flash = Shader.PropertyToID("_ZxFlash");
        private static readonly int Exposure = Shader.PropertyToID("_ZxExposure");
        private const string JawShape = "JawOpen";
        private int _jaw = -1;
        private float _breath, _flush, _opening, _squeeze, _arch;
        private MaterialPropertyBlock _properties;
        private SkinnedMeshRenderer _skin;
        private CharacterAnimator _actor;
        private PlayerTargeting _targeting;
        private Transform _head;
        private Vector2 _look, _focus;
        private float _t, _nextBlink = 2.36f, _lastBlink = -1f, _nextLook = 0.67f, _effort;
        private int _cycle;
        private bool _flinching;
        private float _prayer;

        public static void Fit(CharacterRig rig, SkinnedMeshRenderer skin)
        {
            if (rig.Head == null) return;
            var face = skin.gameObject.AddComponent<HeroExpression>();
            face._head = rig.Head;
            face._skin = skin;
        }

        // Called on the per-actor copy while its bind-space portrait is available.
        // Hinge under the ears. Displace the chin down and back, fading to zero
        // at the upper lip, the neck and the outer corners. Coincident vertices
        // receive the same movement across the seam under the lower lip.
        internal static void FitJaw(Mesh copy, Vector3[] portrait, float metersPerUnit)
        {
            var delta = new Vector3[portrait.Length];
            var hinge = new Vector3(0f, 1466f, -27f);
            var turn = Quaternion.AngleAxis(5.3f, Vector3.right);
            for (int i = 0; i < portrait.Length; i++)
            {
                var p = portrait[i];
                if (p.y < 1397f || p.y > 1432f || p.z <= 0f || Mathf.Abs(p.x) > 40f) continue;
                float mask = Smooth(1432f, 1422f, p.y) * Smooth(0f, 16f, p.z) * Smooth(40f, 12f, Mathf.Abs(p.x));
                var radius = p - hinge;
                delta[i] = (turn * radius - radius) * (mask * 0.001f / metersPerUnit);
            }
            copy.AddBlendShapeFrame(JawShape, 100f, delta, null, null);
        }

        private static float Smooth(float a, float b, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, value));

        private void Start()
        {
            _properties = new MaterialPropertyBlock();
            if (_skin != null && _skin.sharedMesh != null)
                _jaw = _skin.sharedMesh.GetBlendShapeIndex(JawShape);
            _actor = GetComponentInParent<CharacterAnimator>();
            _targeting = GetComponentInParent<PlayerTargeting>();
        }

        private void LateUpdate()
        {
            if (_head == null || _skin == null) return;
            var dt = Mathf.Min(0.1f, Time.deltaTime);
            _t += dt;
            var rain = Shader.GetGlobalFloat(Exposure);
            var active = _actor != null;
            var hurt = active && (_actor.Impacts.Flinching || _actor.ActionPlaying && _actor.CurrentAction == ActionKind.Hurt);
            var aiming = active && _actor.Aiming;
            var intent = active && (aiming || _actor.Guarding || _actor.Tracking || _actor.Armed);
            var motion = active ? _actor.Source : null;
            var velocity = motion != null ? motion.Velocity : Vector3.zero;
            // The motor uses a small downward velocity to stay on the ground.
            if (motion != null && motion.Locomotion == Locomotion.Grounded) velocity.y = 0f;
            var speed = velocity.magnitude;
            var effort = Mathf.Lerp(-0.64f + 0.19f * Mathf.Sin(_t * 1.77f), 0.74f, Mathf.InverseLerp(0.15f, 6.9f, speed));
            if (intent) effort = Mathf.Max(effort, aiming ? 0.98f : 0.54f);
            if (active && _actor.Crouching) effort = Mathf.Max(effort, 0.27f);
            if (hurt || active && _actor.ActionPlaying && _actor.CurrentAction != ActionKind.Pickup) effort = 1f;
            if (rain > 0.25f) effort = Mathf.Max(effort, rain * 0.48f);
            _effort = Mathf.Lerp(_effort, effort, 1f - Mathf.Exp((effort > _effort ? -10f : -3f) * dt));

            // Saccades settle faster than a change of pose. A target takes precedence
            // over the brief peripheral glances that lead the idle head turns.
            if (_t >= _nextLook)
            {
                _focus = new Vector2(Mathf.Sin(3.26f * _t) * 0.49f, Mathf.Cos(1.7f * _t) * 0.33f);
                _nextLook = _t + 1.24f + Mathf.Sin(4.4f * _t) * 0.59f;
            }
            var goal = _focus * (intent ? 0.08f : Mathf.Lerp(1f, 0.23f, speed / 4f));
            if (active) goal += _actor.EyeLead;
            if (_targeting != null && _targeting.Target != null)
            {
                var delta = _targeting.Target.transform.position + Vector3.up * 1.18f - _head.position;
                var dir = _head.InverseTransformDirection(delta.normalized);
                goal = new Vector2(dir.x * 3.25f, dir.y * 3.2f);
            }
            else if (aiming)
            {
                var ray = _actor.transform.TransformDirection(Quaternion.Euler(_actor.AimPitch, 0f, 0f) * Vector3.forward);
                var dir = _head.InverseTransformDirection(ray);
                goal = new Vector2(dir.x * 3.25f, dir.y * 3.2f);
            }
            else if (active && _actor.Gathering.Active)
            {
                var dir = _head.InverseTransformDirection((_actor.Gathering.Focus - _head.position).normalized);
                goal = new Vector2(dir.x * 1.6f, dir.y * 2.1f);
            }
            _look = Vector2.Lerp(_look, Vector2.ClampMagnitude(goal, 1f), 1f - Mathf.Exp(-31f * dt));

            // Local clocks avoid changing the random sequence used for gameplay.
            if (_t >= _nextBlink || hurt && !_flinching ||
                rain > 0.3f && Shader.GetGlobalFloat(Flash) > 0.58f && _t - _lastBlink > 0.55f)
            {
                _lastBlink = _t;
                var gap = 3.94f + Mathf.Cos(++_cycle * 2.11f) * 1.14f;
                if (aiming) gap += 1.8f;
                if (_cycle % 7 == 3 && !intent) gap = 0.34f;
                _nextBlink = _t + gap * (1f - 0.27f * rain);
            }
            _flinching = hurt;
            var age = _t - _lastBlink;
            var blink = Mathf.SmoothStep(0f, 1f, age / 0.070f) *
                        (1f - Mathf.SmoothStep(0f, 1f, (age - (hurt ? 0.16f : 0.106f)) / 0.13f));
            bool bow = active && _actor.Praying && _actor.KneeLoad > 0.33f;
            _prayer = Mathf.MoveTowards(_prayer, bow ? 1f : 0f, dt * (bow ? 6f : 8f));
            blink = Mathf.Max(blink, Mathf.SmoothStep(0f, 1f, _prayer));
            // The face can be concentrated without gasping. Breathing follows
            // sustained physical exertion and recovers after the legs stop.
            var state = motion != null ? motion.Locomotion : Locomotion.Grounded;
            var exercise = state switch
            {
                Locomotion.Climbing => Mathf.Lerp(0.24f, 0.86f, speed / 1.9f),
                Locomotion.Swimming => Mathf.Lerp(0.16f, 0.64f, speed / 2.5f),
                Locomotion.Grounded => Smooth(2.3f, 7f, speed),
                _ => 0f
            };
            _flush = Mathf.Lerp(_flush, exercise, 1f - Mathf.Exp((exercise > _flush ? -1.85f : -0.67f) * dt));
            _breath += dt * Mathf.Lerp(1.77f, 5.45f, _flush);
            var inhale = 0.5f - 0.5f * Mathf.Cos(_breath);
            float opening = _flush * (0.20f + 0.48f * inhale);
            if (active && _actor.ActionPlaying && _actor.CurrentAction is ActionKind.SlashHeavy
                or ActionKind.SlashLight or ActionKind.Thrust or ActionKind.Kick or ActionKind.ClimbJump)
            {
                float progress = _actor.ActionProgress;
                opening = Mathf.Max(opening, 0.84f * Smooth(0.18f, 0.47f, progress) * Smooth(0.87f, 0.49f, progress));
            }
            if (aiming || state == Locomotion.Swimming) opening *= 0.20f;
            if (hurt) opening = Mathf.Max(opening, 0.67f);
            _opening = Mathf.Lerp(_opening, opening * (1f - _prayer), 1f - Mathf.Exp(-18f * dt));
            if (_jaw >= 0) _skin.SetBlendShapeWeight(_jaw, 100f * _opening);

            float tension = hurt ? 1f : Mathf.Max(aiming ? 0.44f : 0f, rain * 0.78f);
            _squeeze = Mathf.Lerp(_squeeze, tension, 1f - Mathf.Exp(-14f * dt));
            // Mild asymmetry follows the observer's attention. Level the brows
            // during prayer and while concentrating on the bow's sightline.
            float lift = (_look.x * 0.91f + 0.16f * Mathf.Sin(_t * 1.41f)) * (1f - _prayer);
            _arch = Mathf.Lerp(_arch, aiming ? 0.16f : lift, 1f - Mathf.Exp(-6.3f * dt));
            _skin.GetPropertyBlock(_properties);
            _properties.SetVector(Face, new Vector4(blink, _look.x, _look.y, _effort));
            _properties.SetVector(Acting, new Vector4(_opening, _arch, _squeeze, _flush));
            _skin.SetPropertyBlock(_properties);
        }
    }
}
