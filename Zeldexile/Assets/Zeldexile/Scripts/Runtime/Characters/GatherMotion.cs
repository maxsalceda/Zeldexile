using UnityEngine;

namespace Zeldexile.Characters
{
    // A reach is layered on the live stride. The motor owns distance and timing
    // even while the hand closes, and can interrupt this at any moment.
    internal sealed class GatherMotion
    {
        private Vector3 _target;
        private float _start, _speed, _travel, _return, _side;
        private Transform _arm, _elbow;
        private Quaternion _upper, _lower, _hand;
        private bool _restore;
        // Both hands round an upright hilt, kept there while it is pulled.
        private bool _both;
        // An open hand that goes over something and back, and closes on nothing.
        private bool _open;
        private Vector3 _second;
        private float _hold;
        private Transform _arm2, _elbow2, _wrist2;
        private Quaternion _upper2, _lower2, _hand2;
        /// <summary>How hard he pulls, 0 to 1: he sinks on his legs and leans back.</summary>
        internal float Strain { get; set; }
        internal Transform Wrist { get; private set; }
        internal float Drop { get; private set; }
        internal float Contact { get; private set; }
        internal bool Left => _side < 0f;
        internal bool Active { get; private set; }
        internal Vector3 Focus => _target;

        private static bool Free(CharacterAnimator a) =>
            a.isActiveAndEnabled && a.Rig != null && a.Source?.Locomotion == Locomotion.Grounded &&
            a.PreviewClip == null && !a.Impacts.Flinching && !a.ActionPlaying && !a.Kneeling && !a.Aiming && !a.Guarding &&
            !a.Tracking && !a.Armed && !a.ShieldInHand && !a.WarmingHands &&
            (a.Rig.Direct == null || !a.Rig.Direct.Acting) && !(a.Source is Player.PlayerMotor m && m.Dodging);

        internal bool Begin(CharacterAnimator actor, Vector3 world)
        {
            if (Active || !Free(actor)) return false;
            var point = actor.transform.InverseTransformPoint(world);
            var velocity = actor.Source.Velocity;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (point.z < -0.16f || point.y > 1.28f || speed > 4.5f) return false;

            var rig = actor.Rig;
            _side = point.x < -0.06f ? -1f : 1f;
            _arm = Left ? rig.ArmL : rig.ArmR;
            _elbow = Left ? rig.ElbowL : rig.ElbowR;
            Wrist = Left ? rig.WristL : rig.WristR;
            if (_arm == null || _elbow == null || Wrist == null) return false;
            _speed = Mathf.InverseLerp(1.65f, 4f, speed);
            _travel = Mathf.InverseLerp(0.14f, 1.6f, speed);
            _target = world;
            _start = Time.time;
            Contact = speed < 0.35f ? 0.43f : Mathf.Clamp((point.z - 0.54f) / speed, 0.29f - _speed * 0.075f, 0.49f);
            _return = Mathf.Lerp(0.48f, 0.31f, _speed);
            _both = _open = false;
            _hold = Strain = 0f;
            Active = true;
            return true;
        }

        /// <summary>Takes an upright hilt with both hands and keeps them on it for so many seconds. Say where it is with <see cref="Follow"/>.</summary>
        internal bool Grasp(CharacterAnimator actor, Vector3 right, Vector3 left, float seconds)
        {
            if (!Begin(actor, right)) return false;
            var rig = actor.Rig;
            (_side, _arm, _elbow, Wrist) = (1f, rig.ArmR, rig.ElbowR, rig.WristR);
            (_arm2, _elbow2, _wrist2) = (rig.ArmL, rig.ElbowL, rig.WristL);
            _second = left;
            _hold = seconds;
            _both = _arm2 != null && _elbow2 != null && _wrist2 != null;
            return true;
        }

        /// <summary>One open hand on something that lives, for so many seconds. Say where it is with <see cref="Follow(Vector3)"/>.</summary>
        internal bool Stroke(CharacterAnimator actor, Vector3 at, float seconds)
        {
            if (!Begin(actor, at)) return false;
            _hold = seconds;
            _open = true;
            // Nobody snatches at a head.
            (Contact, _return) = (0.82f, 0.76f);
            return true;
        }

        internal bool Open => _open;

        /// <summary>For <see cref="PalmOnFur"/>, 0 to 1: how much of the arm is its own, over the place, and how far the hand has come down on it.</summary>
        internal (float reach, float drop) Laying
        {
            get
            {
                float t = Time.time - _start, gone = (t - Contact - _hold) / _return;
                // Up beside himself, out over the head, down on it; and the same way back.
                return gone <= 0f ? (Ease((t / Contact - 0.32f) / 0.42f), Ease((t / Contact - 0.66f) / 0.34f)) : (1f - Ease((gone - 0.24f) / 0.42f), 1f - Ease(gone / 0.32f));
            }
        }

        internal void Follow(Vector3 at)
        {
            if (_open) _target = at;
        }

        internal void Follow(Vector3 right, Vector3 left)
        {
            if (_both) (_target, _second) = (right, left);
        }

        /// <summary>Opens the hands now, whatever was left of the time.</summary>
        internal void LetGo()
        {
            if ((_both || _open) && Active) _hold = Mathf.Min(_hold, Mathf.Max(0f, Time.time - _start - Contact));
        }

        internal void Restore()
        {
            if (!_restore) return;
            _restore = false;
            if (_arm == null || _elbow == null || Wrist == null) return;
            _arm.localRotation = _upper;
            _elbow.localRotation = _lower;
            Wrist.localRotation = _hand;
            if (!_both || _arm2 == null || _elbow2 == null || _wrist2 == null) return;
            _arm2.localRotation = _upper2;
            _elbow2.localRotation = _lower2;
            _wrist2.localRotation = _hand2;
        }

        private static float Ease(float x) => Mathf.SmoothStep(0f, 1f, x);
        private static Quaternion Normal(Quaternion q) => q.Equals(default(Quaternion)) ? Quaternion.identity : q;

        internal void Apply(CharacterAnimator actor, ref CharacterAnimator.Pose p, float crouch, float dt)
        {
            float t = Time.time - _start;
            if (Active && (t > Contact + _hold + _return || !Free(actor))) Active = false;
            if (!Active)
            {
                Drop = Mathf.MoveTowards(Drop, 0f, dt * 2.7f);
                return;
            }

            float down = Ease((t + 0.024f) / Contact);
            // Once the hand is there, the way back waits for the hold to end.
            var after = t - Contact;
            if (after > 0f) t = Contact + Mathf.Max(0f, after - _hold);
            float up = Ease((t - Contact) / _return);
            float lean = Ease((t + 0.067f) / Contact) * (1f - Ease((t - Contact + 0.042f) / _return));
            var local = actor.transform.InverseTransformPoint(_target);
            float high = Mathf.InverseLerp(0.15f, 1.12f, local.y);
            float bend = lean * (1f - high * 0.84f);
            float depth = Mathf.Lerp(Mathf.Lerp(0.475f, 0.358f, _travel), 0.106f, _speed);
            Drop = down * (1f - up) * Mathf.Max(0f, depth * (1f - high) - crouch * 0.32f);

            // Rotate into the reaching shoulder, but let the other arm trail
            // and the eyes arrive at the spot before the chest.
            float turn = Mathf.Clamp(local.x * 30f, -24f, 24f);
            var chest = Quaternion.Euler(Mathf.Lerp(84f, 46f, _speed), turn - _side * 13f, -_side * 8f);
            // Hinge at the hip as well as the spine. Counter-rotate the legs
            // to keep the original stride underneath the bend.
            var previous = Normal(p.Hips);
            var hips = Quaternion.Slerp(previous, Quaternion.Euler(Mathf.Lerp(56f, 22f, _speed), 0f, -_side * 4f), bend);
            var legs = Quaternion.Inverse(hips) * previous;
            p.LegL = legs * Normal(p.LegL);
            p.LegR = legs * Normal(p.LegR);
            p.Hips = hips;
            p.Torso = Quaternion.Slerp(Normal(p.Torso), Quaternion.Inverse(hips) * chest, bend);
            float look = Ease((t + 0.04f) / (Contact * 0.58f)) * (1f - Ease((t - Contact) / (_return * 0.7f)));
            var face = Quaternion.Euler(Mathf.Lerp(58f, 14f, high), turn, -_side * 3f);
            p.Head = Quaternion.Slerp(Normal(p.Head), Quaternion.Inverse(hips * p.Torso) * face, look);

            ref var arm = ref (Left ? ref p.ArmR : ref p.ArmL);
            ref var elbow = ref (Left ? ref p.ElbowR : ref p.ElbowL);
            ref var grip = ref (Left ? ref p.FingersL : ref p.FingersR);
            arm = Quaternion.Slerp(Normal(arm), Quaternion.Euler(-31f, _side * 10f, -_side * 31f), bend);
            elbow = Quaternion.Slerp(Normal(elbow), Quaternion.Euler(-33f, 0f, 0f), bend);
            float close = _open ? 0.18f : Ease((after + 0.065f) / 0.12f);
            grip = Quaternion.Slerp(Normal(grip), Quaternion.Euler(-6f - 62f * close, 0f, 0f), lean);
            if (!_both) return;
            var fist = Quaternion.Euler(-6f - 74f * close, 0f, 0f);
            p.FingersL = Quaternion.Slerp(Normal(p.FingersL), fist, lean);
            p.FingersR = Quaternion.Slerp(Normal(p.FingersR), fist, lean);
            var pull = Strain * lean;
            Drop += 0.075f * pull;
            p.Torso = Quaternion.Slerp(Normal(p.Torso), Normal(p.Torso) * Quaternion.Euler(-1.5f, 0f, 0f), pull);
        }

        internal void Reach(Transform body)
        {
            if (!Active) return;
            float t = Time.time - _start;
            if (t > Contact) t = Contact + Mathf.Max(0f, t - Contact - _hold);
            float lift = Ease((t - Contact) / (_return * 0.7f));
            float weight = Ease(t / (Contact * 0.88f)) * (1f - Ease((t - Contact - 0.09f) / (_return - 0.09f)));
            if (_open) weight = Ease(t / (Contact * 0.40f)) * (1f - Ease(((t - Contact) / _return - 0.60f) / 0.40f));
            if (weight <= 0f) return;
            _upper = _arm.localRotation;
            _lower = _elbow.localRotation;
            _hand = Wrist.localRotation;
            _restore = true;
            if (_both)
            {
                (_upper2, _lower2, _hand2) = (_arm2.localRotation, _elbow2.localRotation, _wrist2.localRotation);
                Clasp(body, _arm, _elbow, Wrist, _target, 1f, weight);
                Clasp(body, _arm2, _elbow2, _wrist2, _second, -1f, weight);
                return;
            }
            var local = body.InverseTransformPoint(_target);
            // An open hand waits beside himself, higher than the head it goes to: PalmOnFur takes it there from above.
            if (_open) local = new Vector3(local.x, local.y + 0.20f, 0.25f);
            local.z = Mathf.Clamp(local.z, 0.20f, 0.85f);
            local.x = _side * Mathf.Clamp(local.x * _side, 0.07f, 0.66f);
            local.y = Mathf.Clamp(local.y + 0.085f, 0.13f, 1.24f);
            var back = _open ? new Vector3(_side * 0.33f, Mathf.Max(local.y, 0.95f), 0.27f) : new Vector3(_side * 0.35f, 1.01f, 0.41f);
            Vector3 goal = body.TransformPoint(Vector3.Lerp(local, back, lift));
            LimbReach.Solve(_arm, _elbow, Wrist, goal, body.right * _side * 0.8f - body.forward, weight);
            var hold = body.rotation * Quaternion.Euler(Mathf.Lerp(-18f, -56f, lift), _side * -20f, _side * -8f);
            Wrist.rotation = Quaternion.Slerp(Wrist.rotation, hold, weight);
        }

        // The forearm comes level to the hilt and the fist closes round it, thumb up.
        private static void Clasp(Transform body, Transform arm, Transform elbow, Transform wrist, Vector3 hilt, float side, float weight)
        {
            var local = body.InverseTransformPoint(hilt);
            local += new Vector3(side * 0.022f, -0.012f, -0.063f);
            local.x = Mathf.Clamp(local.x, -0.45f, 0.45f);
            local.y = Mathf.Clamp(local.y, 0.5f, 1.72f);
            local.z = Mathf.Clamp(local.z, 0.16f, 0.72f);
            LimbReach.Solve(arm, elbow, wrist, body.TransformPoint(local), body.right * side * 0.9f - body.up * 0.7f - body.forward * 0.3f, weight);
            var hold = body.rotation * Quaternion.Euler(-78f, side * -14f, 0f);
            wrist.rotation = Quaternion.Slerp(wrist.rotation, hold, weight);
        }
    }
}
