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
            (a.Rig.Direct == null || !a.Rig.Direct.Playing) && !(a.Source is Player.PlayerMotor m && m.Dodging);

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
            Active = true;
            return true;
        }

        internal void Restore()
        {
            if (!_restore) return;
            _restore = false;
            if (_arm == null || _elbow == null || Wrist == null) return;
            _arm.localRotation = _upper;
            _elbow.localRotation = _lower;
            Wrist.localRotation = _hand;
        }

        private static float Ease(float x) => Mathf.SmoothStep(0f, 1f, x);
        private static Quaternion Normal(Quaternion q) => q.Equals(default(Quaternion)) ? Quaternion.identity : q;

        internal void Apply(CharacterAnimator actor, ref CharacterAnimator.Pose p, float crouch, float dt)
        {
            float t = Time.time - _start;
            if (Active && (t > Contact + _return || !Free(actor))) Active = false;
            if (!Active)
            {
                Drop = Mathf.MoveTowards(Drop, 0f, dt * 2.7f);
                return;
            }

            float down = Ease((t + 0.024f) / Contact);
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
            float close = Ease((t - Contact + 0.065f) / 0.12f);
            grip = Quaternion.Slerp(Normal(grip), Quaternion.Euler(-6f - 62f * close, 0f, 0f), lean);
        }

        internal void Reach(Transform body)
        {
            if (!Active) return;
            float t = Time.time - _start;
            float lift = Ease((t - Contact) / (_return * 0.7f));
            float weight = Ease(t / (Contact * 0.88f)) * (1f - Ease((t - Contact - 0.09f) / (_return - 0.09f)));
            if (weight <= 0f) return;
            _upper = _arm.localRotation;
            _lower = _elbow.localRotation;
            _hand = Wrist.localRotation;
            _restore = true;
            var local = body.InverseTransformPoint(_target);
            local.z = Mathf.Clamp(local.z, 0.20f, 0.85f);
            local.x = _side * Mathf.Clamp(local.x * _side, 0.07f, 0.66f);
            local.y = Mathf.Clamp(local.y + 0.085f, 0.13f, 1.24f);
            var back = new Vector3(_side * 0.35f, 1.01f, 0.41f);
            Vector3 goal = body.TransformPoint(Vector3.Lerp(local, back, lift));
            LimbReach.Solve(_arm, _elbow, Wrist, goal, body.right * _side * 0.8f - body.forward, weight);
            var hold = body.rotation * Quaternion.Euler(Mathf.Lerp(-18f, -56f, lift), _side * -20f, _side * -8f);
            Wrist.rotation = Quaternion.Slerp(Wrist.rotation, hold, weight);
        }
    }
}
