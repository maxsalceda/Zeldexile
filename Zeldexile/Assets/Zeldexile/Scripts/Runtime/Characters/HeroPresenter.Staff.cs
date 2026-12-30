using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The magic staff on the body. It has no sheath and no clips: it lies across the back with its head over the right shoulder, the
    /// right hand goes up for it, and in the hand it is used as one: standing and walking its foot is on the ground and the body goes
    /// past it (<see cref="WalkingStaff"/>); faster than that, or off the ground, it is carried slanting ahead and swings with the
    /// arm, a little late, as a weight does. It goes back by itself when things are quiet, when the hands are needed, or at the sheathe key.
    /// </summary>
    public sealed partial class HeroPresenter
    {
        /// <summary>Seconds from the back to the hand; in the first half the hand goes up for it.</summary>
        private const float StaffTime = 0.55f;
        /// <summary>Where along the staff the hand takes it on the back, m from the grip.</summary>
        private const float StaffTaken = 0.34f;
        private MeshFilter _staff;
        private Vector3 _staffHangs;
        private Quaternion _staffLies;
        private float _staffReach, _staffButt;

        /// <summary>How far it slants ahead at a trot and at a run (degrees), and how much of the arm's own swing stays in the hand that carries it.</summary>
        private const float TrotSlant = 33f, RunSlant = 47f, Swings = 0.55f;
        /// <summary>Walking with its foot on the ground the fist is this much higher on the shaft, and goes this far ahead and back with the step (m).</summary>
        private const float Higher = 0.1f, StepSwing = 0.075f;
        private readonly WalkingStaff _walking = new WalkingStaff();
        private Pendulum _slant, _sway;
        private Vector3 _fist, _fistRate, _staffSpeed, _staffFoot;
        private float _stands, _staffPace;
        private bool _fistKnown;
        private HeelLift _heels;

        /// <summary>The staff, on the back or in the hand; null while he has none. For captures and tests.</summary>
        internal Transform Staff => _staff != null && _staff.gameObject.activeSelf ? _staff.transform : null;
        /// <summary>0 on the back, 1 in the hand.</summary>
        internal float StaffReach => _staffReach;
        /// <summary>What thick soles and heels still lift him by, after this pose (m).</summary>
        private float Raised => _heels != null ? _heels.Raises : 0f;

        private void PlaceStaff()
        {
            if (Rig.Chest == null || Rig.ArmR == null || Rig.ElbowR == null || Rig.WristR == null || !Rig.HoldR.HasValue) return;
            _staff = TravelGear.Piece("Cajado", Rig.Chest, Vector3.zero, Quaternion.identity, true);
            // Still at rest here, facing his forward. Behind the shoulder blades, and leaning to the right shoulder.
            var body = Rig.transform;
            var back = _backSocket != null ? body.InverseTransformPoint(_backSocket.position) : body.InverseTransformPoint(Rig.Chest.position) + Vector3.back * 0.13f;
            var way = body.TransformDirection(new Vector3(0.46f, 1f, -0.04f)).normalized;
            _staffHangs = Rig.Chest.InverseTransformPoint(body.TransformPoint(new Vector3(-0.07f, back.y - 0.10f, back.z - 0.055f)));
            _staffLies = Quaternion.Inverse(Rig.Chest.rotation) * Quaternion.LookRotation(way, -body.forward);
            _staff.gameObject.SetActive(false);
            _heels = Rig.GetComponent<HeelLift>();
        }

        /// <summary>Whether he has a staff; keeps its model and how far it is on its way to the hand. Nothing of the swords shows with it.</summary>
        private bool ShowStaff(bool drawn)
        {
            if (_staff == null) return false;
            var has = Character.Weapon != null && Character.Weapon.IsUsable && Character.Weapon.Definition.Channels;
            if (has && _staff.sharedMesh == null)
            {
                _staff.sharedMesh = TravelGear.For(Character.Weapon.Definition).hand;
                _staffButt = _staff.sharedMesh.bounds.min.z;
            }

            if (_staff.gameObject.activeSelf != has) _staff.gameObject.SetActive(has);
            _staffReach = has ? Mathf.MoveTowards(_staffReach, drawn ? 1f : 0f, Time.deltaTime / StaffTime) : 0f;
            if (Rig.Direct != null) Rig.Direct.StaffGrip = Mathf.Clamp01(_staffReach * 2f);
            return has;
        }

        /// <summary>The left hand on the shaft: the clip has it there for one body, and this closes what another's arms leave open.</summary>
        private void SecondHand(Vector3 place, float weight)
        {
            if (weight <= 0f || !Rig.HoldL.HasValue || Rig.ArmL == null || Rig.ElbowL == null || Rig.WristL == null) return;
            CarryHand(Rig.ArmL, Rig.ElbowL, Rig.WristL, (place - Rig.WristL.TransformPoint(Rig.HoldL.Value.position)) * weight, Quaternion.identity);
        }

        /// <summary>Where the fist goes with the staff in it, and where the staff points: standing on the ground, or carried.</summary>
        private (Vector3 fist, Vector3 way) HoldStaff(Vector3 palm, float cast, float size)
        {
            var body = Rig.transform;
            var dt = Time.deltaTime;
            Vector3 up = body.up, right = body.right, ahead = body.forward;
            var source = Animator != null ? Animator.Source : null;
            var motor = source as PlayerMotor;
            var velocity = motor != null ? motor.LocomotionVelocity : source?.Velocity ?? Vector3.zero;
            velocity.y = 0f;
            var speed = velocity.magnitude;
            var grounded = source == null || source.Locomotion == Locomotion.Grounded && (motor == null || !motor.Dodging);
            var walks = grounded && cast <= 0f && speed < (_stands > 0.5f ? 2.3f : 1.9f) && _staffReach >= 1f && !Animator.Crouching && !Animator.ActionPlaying &&
                (Combat == null || !Combat.ClipRunning) && !Animator.Impacts.Flinching;
            _stands = Mathf.MoveTowards(_stands, walks ? 1f : 0f, dt / (walks ? 0.35f : 0.22f));
            _staffPace = Mathf.MoveTowards(_staffPace, grounded ? speed < 4.2f ? Mathf.InverseLerp(1.7f, 3.4f, speed) : 1f + Mathf.InverseLerp(4.2f, 6.4f, speed) : Mathf.Min(1f, _staffPace), dt * 3.5f);

            var hips = body.InverseTransformPoint(Rig.Hips.position);
            var swung = body.InverseTransformPoint(palm);
            var pace = Mathf.Min(1f, _staffPace);

            // Carried: the hand goes with the arm's own swing, beside the hip and never across the body.
            var middle = Mathf.Lerp(hips.z + 0.21f, hips.z + 0.14f, pace);
            var fist = new Vector3(hips.x + Mathf.Lerp(0.27f, 0.29f, pace), Mathf.Lerp(hips.y + Mathf.Lerp(0.10f, 0.08f, pace), swung.y, 0.3f * pace),
                Mathf.Lerp(middle, swung.z, Swings * pace));

            // Standing on the ground: the fist is over it at the length it was taken by, and goes ahead and back less than the foot does.
            var length = (Higher - _staffButt) * size;
            if (_stands > 0f)
            {
                var rest = body.TransformPoint(new Vector3(hips.x + 0.25f, 0f, hips.z + 0.15f)) - body.position;
                rest = Quaternion.Inverse(Quaternion.Euler(0f, body.eulerAngles.y, 0f)) * rest;
                _walking.Tick(body, _walking.Placed || _staffFoot == Vector3.zero ? _walking.Butt : _staffFoot, rest, velocity,
                    motor != null ? Vector3.ProjectOnPlane(motor.Velocity, Vector3.up) - velocity : Vector3.zero, Animator.SinceLanding, Raised, dt);
                var stride = Mathf.SmoothStep(0f, 1f, speed / 1.1f);
                // Ahead as the left foot lands and the staff with it, back as it is lifted.
                var over = new Vector3(hips.x + 0.27f, 0f, hips.z + Mathf.Lerp(0.23f, 0.2f + StepSwing * Mathf.Cos(2f * Mathf.PI * (Animator.SinceLanding - 0.04f)), stride));
                var foot = body.InverseTransformPoint(_walking.Butt);
                var flat = new Vector2(over.x - foot.x, over.z - foot.z).magnitude * size;
                over.y = Mathf.Clamp(foot.y + Mathf.Sqrt(Mathf.Max(0.04f, length * length - flat * flat)) / size, hips.y + 0.08f, hips.y + 0.26f);
                fist = Vector3.Lerp(fist, over, Mathf.SmoothStep(0f, 1f, _stands));
            }
            else _walking.Lift();

            // It has weight: the hand is a moment late with it.
            if (!_fistKnown) (_fist, _fistRate, _staffSpeed) = (fist, Vector3.zero, velocity);
            else if (dt > 0f) _fist = Vector3.SmoothDamp(_fist, fist, ref _fistRate, 0.045f, float.PositiveInfinity, dt);

            // The slant follows the arm: more upright as the hand comes ahead, flatter as it goes back; it hangs behind as he sets off
            // and leans on as he stops.
            var pull = dt > 0f ? Vector3.ClampMagnitude((velocity - _staffSpeed) / dt, 14f) : Vector3.zero;
            _staffSpeed = velocity;
            var slant = (_staffPace < 1f ? Mathf.Lerp(7f, TrotSlant, _staffPace) : Mathf.Lerp(TrotSlant, RunSlant, _staffPace - 1f))
                - Mathf.Clamp((_fist.z - middle) * Mathf.Lerp(40f, 75f, pace), -14f, 14f) - 0.7f * Vector3.Dot(pull, ahead);
            var sway = 4f - 0.7f * Vector3.Dot(pull, right) + (hips.x - _fist.x + 0.28f) * 60f;
            if (!_fistKnown) (_slant, _sway) = (default, default);
            _fistKnown = true;
            var pitch = _slant.Push(slant, 13f, 0.5f, dt);
            var roll = _sway.Push(sway, 11f, 0.5f, dt);
            var way = Quaternion.AngleAxis(pitch, right) * Quaternion.AngleAxis(-roll, ahead) * up;
            var held = body.TransformPoint(_fist);
            if (_stands > 0f) way = Vector3.Slerp(way, (held - _walking.Butt).normalized, Mathf.SmoothStep(0f, 1f, _stands));
            return (held, way);
        }

        private void CarryStaff()
        {
            var staff = Staff;
            if (staff == null) return;
            var body = Rig.transform;
            var size = body.lossyScale.x;
            // Over a coat, and over long hair, it lies further out.
            var out_ = -body.forward * (Mathf.Max(0f, _bulk) * size);
            var restAt = Rig.Chest.TransformPoint(_staffHangs) + out_;
            var restTurn = Rig.Chest.rotation * _staffLies;
            if (_staffReach <= 0f)
            {
                _fistKnown = false;
                _walking.Lift();
                Seat(Rig.Chest, restAt, restTurn);
                return;
            }

            var wrist = Rig.WristR;
            var up = body.up;
            Vector3 Palm() => wrist.TransformPoint(Rig.HoldR.Value.position);
            // While it is thrust the arms are the clip's, and the staff goes where it was posed.
            var seconds = 0f;
            var cast = Rig.StaffWay != null && Rig.Direct != null ? Rig.Direct.Share(Rig.StaffCast, out seconds) : 0f;
            var going = Mathf.SmoothStep(0f, 1f, _staffReach * 2f) * (1f - cast);
            var coming = Mathf.SmoothStep(0f, 1f, _staffReach * 2f - 1f);

            var (held, way) = HoldStaff(Palm(), cast, size);
            var taken = restAt + restTurn * Vector3.forward * (StaffTaken * size);
            // From the shoulder it comes round the outside, not through the arm.
            var target = Vector3.Lerp(taken, held, coming) + body.right * (0.16f * size * 4f * coming * (1f - coming));
            var by = (target - Palm()) * going;
            CarryHand(by, Quaternion.identity);
            var stands = Mathf.SmoothStep(0f, 1f, _stands) * coming * (1f - cast);
            // From where the arm did get to: the foot of the staff does not move for it.
            if (stands > 0f) way = Vector3.Slerp(way, (Palm() - _walking.Butt).normalized, stands);
            if (cast > 0f) way = Vector3.Slerp(way, body.TransformDirection(Rig.StaffWay.At(seconds)), cast);
            var turn = Quaternion.Slerp(restTurn, Quaternion.LookRotation(way, Vector3.Cross(way, body.right)), coming);
            // The fist turns to the staff as far as a wrist goes.
            var axis = wrist.rotation * (Rig.HoldR.Value.rotation * Vector3.up);
            var along = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(axis, turn * Vector3.forward), 62f * going);
            var pivot = Palm() - wrist.position;
            CarryHand(pivot - along * pivot, along);

            if (_staffReach < 0.5f)
            {
                Seat(Rig.Chest, restAt, restTurn);
                return;
            }

            var line = turn * Vector3.forward;
            var at = Palm() - line * (StaffTaken * size * (1f - coming));
            // On the ground it stays where it was set down, and what the arm cannot follow slides through the fist.
            if (stands > 0f) at += line * ((-_staffButt * size - Vector3.Distance(at, _walking.Butt)) * stands);
            // Low on his thighs, or on a bank, it slides up through the fist instead of going into the ground.
            var butt = Vector3.Dot(at + line * (_staffButt * size) - body.position, up) + Raised;
            if (butt < 0.03f) at += line * ((0.03f - butt) * coming * (1f - stands) / Mathf.Max(0.3f, Vector3.Dot(line, up)));
            _staffFoot = at + line * (_staffButt * size);
            Seat(wrist, Vector3.Lerp(restAt, at, Mathf.SmoothStep(0f, 1f, (_staffReach - 0.5f) / 0.12f)), turn);
            if (cast > 0f) SecondHand(at - line * (Rig.StaffWay.Below * size), Rig.StaffWay.Pull(seconds) * cast);

            void Seat(Transform parent, Vector3 place, Quaternion lies)
            {
                if (staff.parent != parent) staff.SetParent(parent, true);
                staff.SetPositionAndRotation(place, lies);
            }
        }
    }
}
