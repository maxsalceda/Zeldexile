using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Player
{
    public sealed partial class PlayerMotor
    {
        internal const float VaultDuration = 1.1f;
        internal const float BoostDuration = 0.33f;
        private float _vaultTime, _climbImpulse, _impulseTime;
        private Vector3 _vaultStart, _vaultEnd;
        private bool _pullingUp;
        private Vector3 _wallTurn;
        internal Vector3 Lip { get; private set; }
        internal float PullUp => Current == State.Climbing && _pullingUp ? _vaultTime / VaultDuration : -1f;
        internal Vector3 WallNormal => _wallNormal;
        internal float ImpulsePhase => _climbImpulse == 0f ? -1f : _impulseTime / BoostDuration;
        internal bool Slipping => _climbImpulse < 0f;

        private void TickClimbing(float dt)
        {
            if (dt <= 0f) return;
            _fallTracked = false;
            if (_pullingUp)
            {
                PullOntoLedge(dt);
                return;
            }

            var p = transform.position;
            var reach = _controller.radius + 0.6f;
            var move = Input.Move;
            var wall = FindWall(p + Vector3.up * 1.1f, -_wallNormal, reach, out var hit);
            if (!wall)
            {
                // Keep the lower grip if the player is hanging below a low roof.
                // They can still slide sideways, descend or jump away.
                if (!FindWall(p + Vector3.up * 0.3f, -_wallNormal, reach, out hit))
                {
                    Detach(Vector3.zero);
                    return;
                }
                if ((move.y > 0.1f || _climbImpulse > 0f) && TryVault(hit)) return;
                _climbImpulse = 0f;
                move.y = Mathf.Min(move.y, 0f);
            }

            _wallNormal = Follow(hit, dt);
            var normal = _wallNormal;
            var outward = new Vector3(normal.x, 0f, normal.z).normalized;
            var right = Vector3.Cross(Vector3.up, -outward);
            Face(-outward, dt, 560f);
            var speed = climbSpeed * Stats.Multiplier(StatId.ClimbSpeedPercent);
            var moving = move.sqrMagnitude > 0.01f;
            var costFactor = Stats.CostFactor(StatId.ClimbCostReduction);
            // Hands stop at the frame of a door, from the side or from above.
            if (Mathf.Abs(move.x) > 0.01f && World.Region.Doorways.Bars(p + right * (Mathf.Sign(move.x) * 0.12f))) move.x = 0f;
            if (move.y < 0f && World.Region.Doorways.Bars(p + Vector3.down * 0.12f)) move.y = 0f;
            var raining = AtmosphereController.Current != null && AtmosphereController.Current.IsRaining;
            var cost = (moving ? climbCost * (move.y > 0.1f ? 1f : 0.5f) : climbIdleCost)
                       * costFactor * (raining ? rainClimbFactor : 1f);
            if (!Stamina.Drain(cost * dt))
            {
                BeginFall();
                Detach(outward * 1.5f);
                return;
            }

            if (raining && move.y > 0.1f)
            {
                if (Time.time >= _nextSlip && _climbImpulse == 0f)
                {
                    if (_nextSlip > 0f)
                    {
                        StartImpulse(-1.1f);
                        Stamina.Drain(rainSlipStamina);
                        GameFeel.AddTrauma(0.2f);
                    }
                    _nextSlip = Time.time + Random.Range(2f, 4f);
                }
            }
            else _nextSlip = 0f;

            if (Input.JumpPressed && _climbImpulse == 0f)
            {
                if (move.y > 0.5f && Stamina.Drain(climbJumpCost * costFactor))
                {
                    StartImpulse(1.4f);
                    ClimbJumped?.Invoke();
                }
                else
                {
                    BeginFall();
                    Detach(outward * 4f + Vector3.up * 3f);
                    return;
                }
            }

            if (move.y < -0.1f && _controller.isGrounded && _climbImpulse == 0f)
            {
                Current = State.Grounded;
                _velocity = Vector3.zero;
                _regrabCooldown = 0.4f;
                return;
            }

            float rise = move.y * speed * dt;
            if (_climbImpulse != 0f)
            {
                // Integrate a fixed distance, including the final fractional frame.
                var old = Mathf.SmoothStep(0f, 1f, ImpulsePhase);
                _impulseTime = Mathf.Min(_impulseTime + dt, BoostDuration);
                rise = _climbImpulse * (Mathf.SmoothStep(0f, 1f, ImpulsePhase) - old);
                if (_impulseTime >= BoostDuration) _climbImpulse = 0f;
            }

            // Keep an upright capsule and follow the tangent on an inclined face.
            // Correct distance gently instead of driving into the rock every frame.
            var slope = Mathf.Max(0.1f, new Vector2(normal.x, normal.z).magnitude);
            var ascent = Vector3.up - outward * (normal.y / slope);
            // On a sloping face the bottom (or top) of the capsule contacts
            // first. Allow for its height to avoid sliding up faster on impact.
            var cap = normal.y >= 0f ? _controller.radius : _controller.height - _controller.radius;
            var space = _controller.radius + _controller.skinWidth + normal.y * (hit.point.y - p.y - cap);
            var gap = space / slope - hit.distance;
            var correction = Mathf.Clamp(gap * (1f - Mathf.Exp(-22f * dt)), -2f * dt, 2f * dt);
            _controller.Move(ascent * rise + right * (move.x * speed * dt) + outward * correction);
            _velocity = (transform.position - p) / dt;
        }

        // The body hangs from a patch of rock, not from the one facet a ray happens to meet. On an edge that ray met
        // one side, turned the body, met the other side and turned it back, every frame: a double image.
        private Vector3 Follow(RaycastHit centre, float dt)
        {
            var into = -new Vector3(_wallNormal.x, 0f, _wallNormal.z).normalized;
            var side = Vector3.Cross(Vector3.up, into) * 0.24f;
            var sum = centre.normal * 2f;
            for (var i = 0; i < 4; i++)
            {
                var from = centre.point - into * (_controller.radius + 0.1f) + (i < 2 ? side * (i * 2 - 1) : Vector3.up * ((i - 2) * 0.6f - 0.3f));
                if (Physics.Raycast(from, into, out var hit, _controller.radius + 0.5f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < maxClimbNormalY) sum += hit.normal;
            }
            var next = Vector3.SmoothDamp(_wallNormal, sum.normalized, ref _wallTurn, 0.1f, float.PositiveInfinity, dt);
            return new Vector2(next.x, next.z).sqrMagnitude > 0.01f ? next.normalized : centre.normal;
        }

        private void StartImpulse(float height)
        {
            _climbImpulse = height;
            _impulseTime = 0f;
        }

        private bool TryVault(RaycastHit foot)
        {
            var p = transform.position;
            var into = -new Vector3(foot.normal.x, 0f, foot.normal.z).normalized;
            var radius = _controller.radius;
            var edge = p + into * foot.distance;
            var above = edge + into * (radius + 0.12f) + Vector3.up * 1.52f;
            if (!Physics.Raycast(above, Vector3.down, out var top, 1.44f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) ||
                top.normal.y < Mathf.Cos(_controller.slopeLimit * Mathf.Deg2Rad)) return false;

            // Check for a standing capsule and the head's route across the lip.
            // A ceiling on the far side must not trigger a failed pull-up loop.
            var bottom = top.point + Vector3.up * (radius + _controller.skinWidth);
            var head = bottom + Vector3.up * (_controller.height - radius * 2f);
            if (Physics.CheckCapsule(bottom, head, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                Physics.SphereCast(new Vector3(p.x, head.y, p.z), radius, into, out _, foot.distance + radius + 0.12f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

            _vaultStart = p;
            _vaultEnd = top.point + Vector3.up * _controller.skinWidth;
            Lip = new Vector3(edge.x, top.point.y, edge.z);
            _pullingUp = true;
            _climbImpulse = _vaultTime = 0f;
            _velocity = Vector3.zero;
            Vaulted?.Invoke();
            return true;
        }

        private void PullOntoLedge(float dt)
        {
            _vaultTime = Mathf.Min(VaultDuration, _vaultTime + dt);
            var t = PullUp;
            // Pull first, bring a knee over the edge, then rock onto the forward foot.
            var to = Vector3.Lerp(_vaultStart, _vaultEnd, Mathf.SmoothStep(0f, 1f, (t - 0.48f) / 0.45f));
            to.y = Mathf.Lerp(_vaultStart.y, _vaultEnd.y + 0.09f, Mathf.SmoothStep(0f, 1f, t / 0.58f))
                - Mathf.SmoothStep(0f, 0.11f, (t - 0.72f) / 0.28f);
            var from = transform.position;
            _controller.Move(Vector3.ClampMagnitude(to - from, 4f * dt));
            _velocity = (transform.position - from) / dt;
            if (_vaultTime < VaultDuration) return;
            _pullingUp = false;
            _velocity = Vector3.zero;
            Current = _controller.isGrounded ? State.Grounded : State.Airborne;
            _airTime = 0f;
            _regrabCooldown = 0.3f;
        }
    }
}
