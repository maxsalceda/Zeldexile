using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World;

namespace Zeldexile.Player
{
    /// <summary>
    /// Diving. Crouch held at the surface goes under; there the hero swims where the view points, crouch and jump add
    /// straight down and up, and the run button hurries. It costs air instead of stamina: breathing means coming back up.
    /// </summary>
    public sealed partial class PlayerMotor
    {
        [Header("Dive")]
        [SerializeField] private float diveSpeed = 3.3f;
        [SerializeField] private float diveSprintSpeed = 5.8f;
        [SerializeField] private float diveSprintCost = 60f;
        /// <summary>Orbit pitch that swims level: the view normally looks a little down on the hero.</summary>
        private const float LevelPitch = 9f, LevelSlack = 6f;
        /// <summary>Feet below the surface where a rising diver breaks it.</summary>
        internal const float BreakDepth = 1.62f;

        private float _diveTime;
        private bool _warnedAir;

        /// <summary>Under the surface, holding the breath.</summary>
        public bool Diving { get; private set; }
        /// <summary>Slope of the swimmer's path in degrees: positive heads down.</summary>
        public float DivePitch { get; private set; }
        /// <summary>Hurrying underwater.</summary>
        public bool DiveSprinting { get; private set; }
        public BreathModel Breath { get; } = new BreathModel();
        public event System.Action Dived;
        public event System.Action Surfaced;

        private void TickBreath(float dt)
        {
            var hits = Breath.Tick(dt, Diving);
            if (!Diving) _warnedAir = false;
            else if (Breath.Low && !_warnedAir)
            {
                _warnedAir = true;
                Character.AddLog("O ar está acabando. Suba para respirar.");
            }

            for (var i = 0; i < hits && Diving; i++)
                Character.Health.TakeDamage(BreathModel.ChokeDamage, Element.None, fixedDamage: true);
        }

        private void EndDive()
        {
            if (!Diving) return;
            Diving = DiveSprinting = false;
            Surfaced?.Invoke();
        }

        private void TickDiving(WaterVolume water, float dt)
        {
            if (!Diving)
            {
                Diving = true;
                _diveTime = 0f;
                DivePitch = 0f;
                _velocity.y = Mathf.Min(_velocity.y, -2.2f);
                Dived?.Invoke();
            }

            _diveTime += dt;
            SwimWater = water;
            var pitch = 0f;
            if (CameraRig != null)
            {
                var off = CameraRig.Pitch - LevelPitch;
                pitch = Mathf.Clamp(Mathf.Sign(off) * Mathf.Max(0f, Mathf.Abs(off) - LevelSlack) * 1.25f, -80f, 80f);
            }

            var yaw = CameraRig != null ? CameraRig.Yaw : 0f;
            var stick = Input.Move;
            var wish = Quaternion.Euler(pitch, yaw, 0f) * new Vector3(stick.x, 0f, stick.y) + Vector3.up * Input.Rise;
            wish = Vector3.ClampMagnitude(wish, 1f);
            var moving = wish.sqrMagnitude > 0.01f;
            DiveSprinting = moving && Input.Sprint && Stamina.Drain(diveSprintCost * Stats.CostFactor(StatId.SwimCostReduction) * dt);
            var speed = (DiveSprinting ? diveSprintSpeed : diveSpeed) * Stats.Multiplier(StatId.SwimSpeedPercent);
            _velocity = Vector3.MoveTowards(_velocity, wish * speed, (DiveSprinting ? 13f : moving ? 8.5f : 3.4f) * dt);

            var travel = new Vector2(_velocity.x, _velocity.z).magnitude;
            var slope = _velocity.magnitude > 0.35f ? Mathf.Atan2(-_velocity.y, Mathf.Max(travel, 0.12f)) * Mathf.Rad2Deg : 0f;
            DivePitch = Mathf.Lerp(DivePitch, slope, 1f - Mathf.Exp(-5f * dt));
            Face(wish, dt, 300f);

            var before = transform.position;
            _controller.Move((_velocity + _external) * dt);
            // Rock stops the swimmer instead of letting the wish build up speed against it.
            var actual = (transform.position - before) / dt - _external;
            if (actual.sqrMagnitude < _velocity.sqrMagnitude * 0.8f) _velocity = Vector3.ClampMagnitude(actual, _velocity.magnitude);

            var top = water.SurfaceY - BreakDepth;
            if (_diveTime < 0.45f || transform.position.y < top || Input.Rise < -0.5f && _velocity.y < -0.05f) return;
            _velocity.y = 0f;
            EndDive();
        }
    }
}
