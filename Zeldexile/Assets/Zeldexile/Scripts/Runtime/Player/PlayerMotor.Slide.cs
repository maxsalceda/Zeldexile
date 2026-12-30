using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World.Region;

namespace Zeldexile.Player
{
    /// <summary>
    /// The slide off what nobody may stand on (Slippery: the ancient tree, the rock of a range). It is no state of its own: like the dodge it is a
    /// way of being Airborne, so nothing that asks for firm ground works in it. The keys do not hold him back.
    /// </summary>
    public sealed partial class PlayerMotor
    {
        /// <summary>Sliding off the ancient tree or a range, on the way to the soil.</summary>
        public bool Sliding { get; private set; }
        /// <summary>Where the bark under the soles looks.</summary>
        internal Vector3 SlideNormal { get; private set; } = Vector3.up;

        private readonly RaycastHit[] _soil = new RaycastHit[16];
        private Slippery _bark;
        private Vector3 _barkNormal;
        private int _barkFrame = -10;
        private float _offBark, _slideStill, _slideBest, _easedFall, _slideHeld;
        private int _slideHops;

        // The capsule itself says what it touched: a probe that starts against the trunk would not see the bark at all.
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var centre = transform.position + Vector3.up * _controller.radius;
            var normal = centre - hit.point;
            // Only what bears him; a wall beside the chest or a branch overhead does not.
            if (normal.y < 0.04f || normal.sqrMagnitude < 1e-6f) return;
            var bark = hit.collider.GetComponentInParent<Slippery>();
            if (bark == null) return;
            normal.Normalize();
            // Between two roots he rests on both: the flatter one carries him.
            if (_barkFrame == Time.frameCount && normal.y < _barkNormal.y) return;
            _bark = bark;
            _barkNormal = normal;
            _barkFrame = Time.frameCount;
        }

        private bool OnBark => _bark != null && _barkFrame >= Time.frameCount - 1;

        /// <summary>Height of the soles over the soil, whatever wood lies between (m).</summary>
        private float LiftOverSoil()
        {
            const float above = 0.35f, far = 3f;
            var count = Physics.RaycastNonAlloc(Feet + Vector3.up * above, Vector3.down, _soil, above + far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var lift = far;
            for (var i = 0; i < count; i++)
            {
                var solid = _soil[i].collider;
                if (solid == _controller || solid.transform.IsChildOf(transform) || solid.GetComponentInParent<Slippery>() != null) continue;
                lift = Mathf.Min(lift, _soil[i].distance - above);
            }
            return lift;
        }

        /// <summary>Takes the frame when he is on wood that sheds him. False: the usual states go on.</summary>
        private bool TickSlide(float dt)
        {
            if (Current != State.Airborne && Current != State.Grounded) Sliding = false;
            if (!Sliding)
            {
                if (!OnBark || Current != State.Grounded && (Current != State.Airborne || _velocity.y > 0f) || !SlideModel.Sheds(LiftOverSoil())) return false;
                Sliding = true;
                Current = State.Airborne;
                if (Waving) EndWave(false);
                _dodgeTime = -1f;
                _airTime = _offBark = _slideStill = 0f;
                _slideBest = _slideHeld = float.NegativeInfinity;
                _slideHops = 0;
                SlideNormal = _barkNormal;
                _velocity = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(_velocity, _barkNormal), SlideModel.TopSpeed(1f - _barkNormal.y));
            }

            _airTime += dt;
            // Rubbing down the trunk breaks a fall.
            _fallTracked = false;
            var held = OnBark;
            _offBark = held ? 0f : _offBark + dt;
            var lift = LiftOverSoil();
            if (!SlideModel.Sheds(lift) && (_controller.isGrounded || lift < 0.05f))
            {
                Sliding = false;
                _velocity = new Vector3(_velocity.x * 0.6f, -2f, _velocity.z * 0.6f);
                Current = State.Grounded;
                _wasGrounded = false;
                return false;
            }
            if (_offBark > SlideModel.Grip)
            {
                Sliding = false;
                BeginFall();
                _easedFall = SlideModel.Eased;
                return false;
            }

            var outward = _bark.Outward(transform.position, transform.forward, out var gone);
            if (held && _velocity.y < 3f)
            {
                SlideNormal = Vector3.Slerp(SlideNormal, _barkNormal, 1f - Mathf.Exp(-16f * dt)).normalized;
                var fall = Vector3.ProjectOnPlane(Vector3.down, _barkNormal);
                var steep = fall.magnitude;
                _velocity = Vector3.ProjectOnPlane(_velocity, _barkNormal);
                _velocity += (fall * SlideModel.Pull + Vector3.ProjectOnPlane(outward, _barkNormal) * (SlideModel.Outward * (1f - 0.7f * steep))) * dt;
                var top = SlideModel.TopSpeed(steep);
                if (_velocity.sqrMagnitude > top * top) _velocity = Vector3.MoveTowards(_velocity, _velocity.normalized * top, 24f * dt);
            }
            else _velocity.y += gravity * dt;

            // Farther out or lower down is progress. A fork, a hollow or two roots that squeeze him: a hop clears it.
            if (gone > _slideBest + 0.08f)
            {
                _slideBest = gone;
                _slideStill = 0f;
            }
            else if ((_slideStill += dt) > SlideModel.Patience)
            {
                _slideStill = 0f;
                if (_bark.Searches)
                {
                    if (gone > _slideHeld + 2f) _slideHops = 0;
                    _slideHeld = gone;
                    outward = Quaternion.Euler(0f, SlideModel.Turn(_slideHops++), 0f) * outward;
                }
                _velocity = outward * SlideModel.HopOut + Vector3.up * SlideModel.HopUp;
            }

            Face(new Vector3(_velocity.x, 0f, _velocity.z), dt, 420f);
            var from = transform.position;
            // A little into the bark, so that the capsule follows its curve.
            _controller.Move((_velocity + _external) * dt + (_velocity.y < 1f ? Vector3.down * (1.2f * dt) : Vector3.zero));
            var made = (transform.position - from) / dt;
            if (made.sqrMagnitude < _velocity.sqrMagnitude * 0.16f) _velocity = made;
            return true;
        }

        /// <summary>On foot the wood is a wall from the ankle up: he neither steps nor walks onto it, so he never slides back in a loop.</summary>
        private void RefuseBark(ref Vector3 horizontal)
        {
            if (!OnBark) return;
            var uphill = new Vector3(-_barkNormal.x, 0f, -_barkNormal.z);
            if (uphill.sqrMagnitude < 0.0025f) return;
            uphill.Normalize();
            var climbs = Vector3.Dot(horizontal, uphill);
            if (climbs > 0f) horizontal -= uphill * (climbs * SlideModel.Refusal(LiftOverSoil()));
        }

        private CollisionFlags MoveOnFoot(Vector3 step)
        {
            if (!Slippery.Around(transform.position)) return _controller.Move(step);
            var usual = _controller.stepOffset;
            _controller.stepOffset = Mathf.Min(usual, SlideModel.Foothold * 0.5f);
            var contacts = _controller.Move(step);
            _controller.stepOffset = usual;
            return contacts;
        }
    }
}
