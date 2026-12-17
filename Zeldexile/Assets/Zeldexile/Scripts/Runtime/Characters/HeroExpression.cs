using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>The Meshy hero has one painted face and no eyelid bones. Drive its fitted
    /// UV features after the final head pose, keeping the shared material unchanged.</summary>
    [DefaultExecutionOrder(1210)]
    public sealed class HeroExpression : MonoBehaviour
    {
        private static readonly int Face = Shader.PropertyToID("_ZxFace");
        private static readonly int Exposure = Shader.PropertyToID("_ZxExposure");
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

        private void Start()
        {
            _properties = new MaterialPropertyBlock();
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
                rain > 0.3f && Shader.GetGlobalFloat("_ZxFlash") > 0.58f && _t - _lastBlink > 0.55f)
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
            _skin.GetPropertyBlock(_properties);
            _properties.SetVector(Face, new Vector4(blink, _look.x, _look.y, _effort));
            _skin.SetPropertyBlock(_properties);
        }
    }
}
