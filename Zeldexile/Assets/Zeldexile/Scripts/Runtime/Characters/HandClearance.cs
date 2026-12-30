using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Crouched, the blows recorded on his feet still swing the hands where the thighs now are. This carries one hand and its
    /// forearm over the legs, from the shoulder and the elbow, as far as the cloth asks and no further. A blow crosses a leg in
    /// two frames, so the hand starts to rise for where it will be, and settles back at leisure. The poses made for down there
    /// (SneakMotion.Arms) pass well clear, so it never touches them.
    /// </summary>
    internal sealed class HandClearance
    {
        /// <summary>From the middle of a closed fist to its knuckles, and half a forearm in its sleeve, on Kaya. The capsules
        /// round the legs already stand a finger off the cloth.</summary>
        private const float Fist = 0.055f, Sleeve = 0.036f;
        private const float Limit = 0.16f;
        /// <summary>How far ahead it looks along the hand's own path, in seconds and in metres.</summary>
        private const float Sight = 0.1f, SightLength = 0.22f;
        /// <summary>How much of what the hand will need there is given now, near to far.</summary>
        private static readonly float[] Foresight = { 0.95f, 0.85f, 0.7f, 0.45f, 0.25f };

        private readonly Vector3[] _legs = new Vector3[6];
        private Vector3 _push, _speed, _palm, _wrist, _elbow, _up;
        private bool _seen;
        private (float hip, float knee, float ankle) _round;
        private float _fist, _sleeve;

        /// <summary>How far the hand is carried now, in metres.</summary>
        internal float Push => _push.magnitude;

        /// <summary>Moves the arm by what the legs ask now. True if it moved. The hand's own joint is left alone.</summary>
        internal bool Apply(CharacterRig rig, bool left, float weight, float dt)
        {
            Transform arm = left ? rig.ArmL : rig.ArmR, elbow = left ? rig.ElbowL : rig.ElbowR, wrist = left ? rig.WristL : rig.WristR;
            if (arm == null || elbow == null || wrist == null || rig.AnkleL == null || rig.AnkleR == null) return false;
            if (weight <= 0f && _push == Vector3.zero)
            {
                _seen = false;
                return false;
            }

            // Everything in the body's own space: walking and turning are not the hand's motion.
            var body = rig.transform;
            _legs[0] = body.InverseTransformPoint(rig.LegR.position);
            _legs[1] = body.InverseTransformPoint(rig.KneeR.position);
            _legs[2] = body.InverseTransformPoint(rig.AnkleR.position);
            _legs[3] = body.InverseTransformPoint(rig.LegL.position);
            _legs[4] = body.InverseTransformPoint(rig.KneeL.position);
            _legs[5] = body.InverseTransformPoint(rig.AnkleL.position);
            _up = body.InverseTransformDirection(Vector3.up);
            _round = LegClearance.Radii(rig);
            _fist = Fist * rig.Body.Hand;
            _sleeve = Sleeve * rig.Body.Arm;
            var hold = left ? rig.HoldL : rig.HoldR;
            var hand = body.InverseTransformPoint(wrist.position);
            var bend = body.InverseTransformPoint(elbow.position);
            var palm = hold.HasValue ? body.InverseTransformPoint(wrist.TransformPoint(hold.Value.position)) : hand + (hand - bend) * 0.35f;

            var wanted = Vector3.zero;
            if (weight > 0f)
            {
                wanted = Out(palm, hand, bend, Vector3.zero);
                if (_seen && dt > 0f)
                {
                    Vector3 a = (palm - _palm) * (Sight / dt), b = (hand - _wrist) * (Sight / dt), c = (bend - _elbow) * (Sight / dt);
                    var reach = Mathf.Min(1f, SightLength / Mathf.Max(a.magnitude, 1e-5f));
                    for (var i = 0; i < Foresight.Length; i++)
                    {
                        var t = reach * (i + 1) / Foresight.Length;
                        var next = Out(palm + a * t, hand + b * t, bend + c * t, Vector3.zero) * Foresight[i];
                        if (next.sqrMagnitude > wanted.sqrMagnitude) wanted = next;
                    }
                }
            }

            (_palm, _wrist, _elbow, _seen) = (palm, hand, bend, weight > 0f);
            wanted *= weight;
            if (dt > 0f) _push = Vector3.SmoothDamp(_push, wanted, ref _speed, wanted.sqrMagnitude > _push.sqrMagnitude ? 0.03f : 0.09f, float.PositiveInfinity, dt);
            // Whatever is still inside goes out now.
            if (weight > 0f) _push = Vector3.ClampMagnitude(_push + Out(palm, hand, bend, _push) * weight, Limit);
            if (_push.sqrMagnitude < 1e-7f)
            {
                if (wanted == Vector3.zero) _push = _speed = Vector3.zero;
                return false;
            }

            LimbReach.Solve(arm, elbow, wrist, wrist.position + body.TransformVector(_push), elbow.position - (arm.position + wrist.position) * 0.5f, 1f);
            return true;
        }

        /// <summary>What a hand already carried this far still needs to be out of the legs.</summary>
        private Vector3 Out(Vector3 palm, Vector3 wrist, Vector3 elbow, Vector3 carried)
        {
            var push = carried;
            for (var pass = 0; pass < 5; pass++)
            {
                var before = push;
                // The knuckles, the palm, the wrist and the middle of the forearm, which follows the hand half the way.
                push += Clear(palm + (palm - wrist) * 0.6f + push, _fist);
                push += Clear(palm + push, _fist);
                push += Clear(wrist + push, _sleeve);
                push += Clear((wrist + elbow) * 0.5f + push * 0.5f, _sleeve) * 1.4f;
                if ((push - before).sqrMagnitude < 1e-7f) break;
            }

            return push - carried;
        }

        /// <summary>The way out of the left leg, or the right one, for a hand closed at this point.</summary>
        internal static Vector3 Room(CharacterRig rig, Vector3 point, bool right = false)
        {
            var round = LegClearance.Radii(rig);
            Transform hip = right ? rig.LegR : rig.LegL, knee = right ? rig.KneeR : rig.KneeL;
            return Past(point, Fist * rig.Body.Hand, hip.position, knee.position, round.hip, round.knee, Vector3.up);
        }

        /// <summary>How far a hand has to come, with its wrist here, for the forearm behind it to clear that thigh.</summary>
        internal static Vector3 SleeveRoom(CharacterRig rig, Vector3 wrist, Vector3 elbow, bool right)
        {
            var round = LegClearance.Radii(rig);
            Transform hip = right ? rig.LegR : rig.LegL, knee = right ? rig.KneeR : rig.KneeL;
            var by = Vector3.zero;
            // The elbow stays: what a point on the way to it needs, the wrist needs more of.
            for (var i = 0; i < 3; i++)
            {
                var hold = 1f - 0.25f * i;
                by += Past(Vector3.Lerp(elbow, wrist + by, hold), Sleeve * rig.Body.Arm, hip.position, knee.position, round.hip, round.knee, Vector3.up) / hold;
            }

            return by;
        }

        private Vector3 Clear(Vector3 point, float radius)
        {
            var push = Vector3.zero;
            for (var leg = 0; leg < 6; leg += 3)
            {
                push += Past(point + push, radius, _legs[leg], _legs[leg + 1], _round.hip, _round.knee, _up);
                push += Past(point + push, radius, _legs[leg + 1], _legs[leg + 2], _round.knee, _round.ankle, _up);
            }

            return push;
        }

        /// <summary>
        /// The way out of one part of a leg for a ball at this point, leaning to the top of a thigh that lies level: a hand
        /// that comes from between the knees goes over, instead of changing sides as it passes the bone.
        /// </summary>
        private static Vector3 Past(Vector3 point, float radius, Vector3 from, Vector3 to, float start, float end, Vector3 up)
        {
            var bone = to - from;
            var length = Mathf.Max(bone.sqrMagnitude, 1e-9f);
            var t = Mathf.Clamp01(Vector3.Dot(point - from, bone) / length);
            var away = point - from - bone * t;
            var room = Mathf.Lerp(start, end, t) + radius;
            if (away.sqrMagnitude >= room * room) return Vector3.zero;
            var way = (away / room + (up - bone * (Vector3.Dot(up, bone) / length)) * 0.6f).normalized;
            var along = Vector3.Dot(away, way);
            return way * (Mathf.Sqrt(Mathf.Max(0f, along * along + room * room - away.sqrMagnitude)) - along);
        }
    }
}
