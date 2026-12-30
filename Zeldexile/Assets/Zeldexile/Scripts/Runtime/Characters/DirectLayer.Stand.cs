using UnityEngine;

namespace Zeldexile.Characters
{
    public sealed partial class DirectLayer
    {
        // A blow struck on the spot is recorded on a flat floor. Over a rut or on a slope each foot
        // stands on what is under it, and the hips go down with the lower one.
        private struct Footing
        {
            /// <summary>What is under the foot, over the hero's own ground, and the way it leans.</summary>
            public float Ground;
            public Quaternion Tilt;
        }

        /// <summary>How far an ankle gives to the slope under it, in degrees: on the wall of a rut the foot stays a foot.</summary>
        private const float Lean = 14f;
        private Footing _soleL, _soleR;
        private bool _standing;
        private HeelLift _heels;
        private float _sink, _rise, _hipsRise;

        private static bool Stands(DirectClip clip) => clip != null && clip.PlacesFeet;

        /// <summary>How much of the pose stands this way: the rest has its own ground.</summary>
        private float Standing()
        {
            var old = _from != null ? _fromWeight : 0f;
            return (Stands(_clip) ? 1f - old : 0f) + (Stands(_from) ? old : 0f);
        }

        /// <summary>
        /// Reads the ground under the clip's own feet, before the hips move, and says where each foot goes. Returns how far
        /// the hips have to move with them.
        /// </summary>
        private float StandOn(ref Foot left, ref Foot right, float dt)
        {
            var visual = Body.transform;
            var plane = visual.TransformPoint(Vector3.up * Body.GroundY).y;
            float lowL = Lowest(Body.AnkleL, Body.ToesL), lowR = Lowest(Body.AnkleR, Body.ToesR);
            // One foot always carries him: whatever he has on his feet, its sole is on the floor. Toes that dip under it
            // for a moment, as a step lands, are that foot's own business, not the body's.
            var floor = plane - Mathf.Min(lowL, lowR);
            _rise = _standing ? Mathf.Lerp(_rise, floor, 1f - Mathf.Exp(-3f * dt)) : floor;
            var rise = _rise;
            Feel(ref _soleL, Body.ToesL.position, plane, lowL + rise - plane, dt);
            Feel(ref _soleR, Body.ToesR.position, plane, lowR + rise - plane, dt);
            var sink = Mathf.Min(_soleL.Ground, _soleR.Ground);
            _sink = _standing ? Mathf.Lerp(_sink, sink, 1f - Mathf.Exp(-14f * dt)) : sink;
            _standing = true;
            if (_heels == null) _heels = Body.GetComponent<HeelLift>();
            left = Stood(true, left, _soleL, Body.ToesL.position, lowL, rise, plane);
            right = Stood(false, right, _soleR, Body.ToesR.position, lowR, rise, plane);
            return rise + _sink;
        }

        private float Lowest(Transform ankle, Transform toes)
        {
            var low = float.PositiveInfinity;
            foreach (var (bone, local) in Body.Contacts)
                if (bone == ankle || bone == toes) low = Mathf.Min(low, bone.TransformPoint(local).y);
            return float.IsPositiveInfinity(low) ? ankle.position.y : low;
        }

        private void Feel(ref Footing sole, Vector3 at, float plane, float clearance, float dt)
        {
            at.y = plane + 0.6f;
            var ground = 0f;
            var tilt = Quaternion.identity;
            if (Physics.Raycast(at, Vector3.down, out var hit, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.65f)
            {
                ground = Mathf.Clamp(hit.point.y - plane, -0.26f, 0.26f);
                // The sole lies along the slope while it carries, and lets go of it in the air.
                tilt = Quaternion.RotateTowards(tilt, Quaternion.FromToRotation(Vector3.up, hit.normal), Lean * Mathf.InverseLerp(0.06f, 0.01f, clearance));
            }

            var follow = _standing ? 1f - Mathf.Exp(-30f * dt) : 1f;
            sole.Ground = Mathf.Lerp(sole.Ground, ground, follow);
            sole.Tilt = _standing ? Quaternion.Slerp(sole.Tilt, tilt, follow) : tilt;
        }

        /// <summary>The foot leans about the ball of it, which stays on its spot also while the heel comes up.</summary>
        private Foot Stood(bool isLeft, Foot foot, Footing sole, Vector3 ball, float low, float rise, float plane)
        {
            var spare = _heels != null ? _heels.Spare(isLeft, foot.Position, ball) : 0f;
            var back = Quaternion.AngleAxis(-spare, Vector3.Cross(ball - foot.Position, Vector3.down));
            ball.y = low;
            var arm = foot.Position - ball;
            // Nearly down is down, whatever the shoe; and no sole goes under.
            var clearance = low + rise - plane;
            rise = plane - low + Mathf.Max(0f, clearance) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.025f, 0.055f, clearance));
            foot.Position += Vector3.up * (rise + sole.Ground) + sole.Tilt * (back * arm) - arm;
            foot.Rotation = sole.Tilt * back * foot.Rotation;
            return foot;
        }
    }
}
