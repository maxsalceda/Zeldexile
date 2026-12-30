using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World;

namespace Zeldexile.Player
{
    /// <summary>
    /// Diving. Crouch held at the surface goes under; there the hero swims where the view points, crouch and jump add
    /// straight down and up, and the run button sets the pace as on the surface. It costs air besides stamina: breathing means
    /// coming back up. Out of stamina he drifts up by himself, and the air that ends on the way does not hurt him.
    /// </summary>
    public sealed partial class PlayerMotor
    {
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
            var hits = Breath.Tick(dt, Diving, Diving && WaveKit != null && WaveKit() ? WaveRun.BreathFactor : 1f);
            if (!Diving) _warnedAir = false;
            else if (Breath.Low && !_warnedAir)
            {
                _warnedAir = true;
                Character.AddLog("O ar está acabando. Suba para respirar.");
            }

            // Running out of stamina never kills: he cannot swim, so he is not made to choke for it.
            for (var i = 0; i < hits && Diving && !Spent; i++)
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
            var tilt = Mathf.Min(1f, wish.magnitude);
            var stroke = SwimRules.Stroke(Pace, tilt);
            var moving = tilt > 0.1f && PayStroke(stroke, dt);
            DiveSprinting = moving && stroke == Pace.Run;
            wish = moving ? wish.normalized * (SwimRules.Speed(stroke, tilt, true) * Stats.Multiplier(StatId.SwimSpeedPercent))
                : Spent ? Vector3.up * SwimRules.DriftUp : Vector3.zero;
            _velocity = Vector3.MoveTowards(_velocity, wish, (DiveSprinting ? 13f : moving ? 8.5f : 3.4f) * dt);

            var travel = new Vector2(_velocity.x, _velocity.z).magnitude;
            var slope = _velocity.magnitude > 0.35f && !Spent ? Mathf.Atan2(-_velocity.y, Mathf.Max(travel, 0.12f)) * Mathf.Rad2Deg : 0f;
            DivePitch = Mathf.Lerp(DivePitch, slope, 1f - Mathf.Exp(-5f * dt));
            Face(wish, dt, 300f);

            var before = transform.position;
            _controller.Move((_velocity + _external) * dt);
            // Rock stops the swimmer instead of letting the wish build up speed against it. The controller ignores the tiny first
            // moves of someone starting from rest: they are no rock, or he would never leave the bottom.
            var actual = (transform.position - before) / dt - _external;
            if (_velocity.magnitude * dt > _controller.minMoveDistance * 1.5f && actual.sqrMagnitude < _velocity.sqrMagnitude * 0.8f) _velocity = Vector3.ClampMagnitude(actual, _velocity.magnitude);

            var top = water.SurfaceY - BreakDepth;
            if (_diveTime < 0.45f || transform.position.y < top || Input.Rise < -0.5f && _velocity.y < -0.05f && !Spent) return;
            _velocity.y = 0f;
            EndDive();
        }
    }
}
