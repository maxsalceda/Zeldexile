using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>Climbing on the actual face. Going up, opposite hand and toe travel together while
    /// the other pair bears the load, and a freed leg trails long under the hip until the other boot
    /// has stepped: one side of the body is always long and the other gathered. A stance covers less
    /// than the reach of a leg, so the knee never folds past a high step and the two legs are never
    /// folded together. Sideways the limbs move one at a time on a wide, tall stance.</summary>
    internal sealed class ClimbMotion
    {
        // Distance climbed per cycle. Each limb stays pinned to the rock for Contact of it.
        private const float Stride = 1.0f;
        private const float Traverse = 0.88f;
        private const float HandContact = 0.44f, BootContact = 0.36f;
        // Sideways a limb cannot follow the body as far as it can along its own length.
        private const float HandContactAcross = 0.36f, BootContactAcross = 0.30f;
        // Going up, a boot lands just after the opposite hand. Sideways it follows
        // the hand of its own side by a quarter of the cycle: hand, boot, hand, boot.
        private const float BootLag = 0.055f;
        // Middle of each sweep above the base of the capsule, for a body with Kaya's reach.
        private const float HandHeight = 1.51f, BootHeight = 0.135f;
        private const float KneeRoom = 0.10f;

        private float _phase, _entry, _energy, _clock, _tilt, _sideways, _down, _still, _goal, _turning;
        private Vector2 _heading;
        private bool _applied;
        private Shift _settleHandL, _settleHandR, _settleBootL, _settleBootR;
        private Vector3 _pelvis;
        private Quaternion _hips, _torso, _chest, _neck, _clavicleL, _clavicleR;
        private Limb _leftArm, _rightArm, _leftLeg, _rightLeg;
        private Step _handL, _handR, _bootL, _bootR;
        private Hold _holdHandL, _holdHandR, _holdBootL, _holdBootR;
        private CharacterController _capsule;

        // Save the authored rotations before the solve. Otherwise next frame's
        // clip blending would accumulate the change in elbow and knee planes.
        private struct Limb
        {
            private Quaternion _a, _b, _c;
            public void Keep(Transform a, Transform b, Transform c)
            {
                _a = a.localRotation;
                _b = b.localRotation;
                _c = c.localRotation;
            }
            public void Restore(Transform a, Transform b, Transform c)
            {
                a.localRotation = _a;
                b.localRotation = _b;
                c.localRotation = _c;
            }
        }

        // A limb taking its place in the resting stance: its own offset from the shared phase.
        private struct Shift
        {
            public float Value, Lift;
            private float _from, _to, _progress;
            public bool Arrived => _progress >= 1f;

            public void Move(float target, float amount, float dt)
            {
                if (!Mathf.Approximately(target, _to))
                {
                    _from = Value;
                    _to = target;
                    _progress = 0f;
                }
                _progress = Mathf.Min(1f, _progress + dt / 0.2f);
                Value = Mathf.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, _progress));
                // Lifted clear of the rock while it changes place, never dragged across it.
                Lift = Mathf.Sin(_progress * Mathf.PI) * Mathf.Clamp01(Mathf.Abs(_to - _from) * amount / 0.1f) * 0.6f;
            }

            public void Clear() => this = default;

            public void Flip()
            {
                Value = -Value;
                _from = -_from;
                _to = -_to;
            }
        }

        // Where the rock was felt, relative to the reach. A ray that crosses an edge finds the next surface all at once:
        // the jump is carried as a lag that dies out, so the limb travels there instead of appearing.
        private struct Hold
        {
            private Vector3 _last, _lag;
            private bool _known;
            public float Palm, Open, Rise;
            public bool Known => _known;

            public Vector3 Settle(Vector3 felt, float dt)
            {
                if (_known)
                {
                    var step = felt - _last;
                    var allowed = 1.2f * dt;
                    if (step.magnitude > allowed) _lag -= step - Vector3.ClampMagnitude(step, allowed);
                }
                _known = true;
                _last = felt;
                _lag = Vector3.ClampMagnitude(_lag * Mathf.Exp(-11f * dt), 0.6f);
                return felt + _lag;
            }
        }

        // Where one limb is in its cycle: offset from the middle of its sweep, how far it is off the
        // rock (0 planted, 1 mid-reach), how high in its range (0..1) and how much weight it bears.
        private struct Step
        {
            public Vector2 Offset;
            public float Air, High, Load;
        }

        public void Restore(CharacterRig r, bool active)
        {
            if (!active)
            {
                _entry = _energy = _tilt = _sideways = _down = _still = _goal = _turning = 0f;
                _settleHandL.Clear();
                _settleHandR.Clear();
                _settleBootL.Clear();
                _settleBootR.Clear();
                _holdHandL = _holdHandR = _holdBootL = _holdBootR = default;
                _phase = 0.05f;
                _heading = Vector2.up;
                _applied = false;
                return;
            }
            if (!_applied) return;
            _applied = false;
            r.Hips.localPosition = _pelvis;
            r.Hips.localRotation = _hips;
            if (r.Torso != null) r.Torso.localRotation = _torso;
            if (r.Chest != null) r.Chest.localRotation = _chest;
            if (r.Neck != null) r.Neck.localRotation = _neck;
            if (r.ClavicleL != null) r.ClavicleL.localRotation = _clavicleL;
            if (r.ClavicleR != null) r.ClavicleR.localRotation = _clavicleR;
            _leftArm.Restore(r.ArmL, r.ElbowL, r.WristL);
            _rightArm.Restore(r.ArmR, r.ElbowR, r.WristR);
            _leftLeg.Restore(r.LegL, r.KneeL, r.AnkleL);
            _rightLeg.Restore(r.LegR, r.KneeR, r.AnkleR);
        }

        private static float Ease(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        private static float Pulse(float t) => t <= 0f || t >= 1f ? 0f : Mathf.Sin(t * Mathf.PI);

        // Way a released limb has made over the rock, in strides. It peels off, rides with the body
        // for `hang` of the flight, swings to the next hold and waits there for the body to catch up.
        private static float Way(float flight, float span, float hang)
        {
            const float peel = 0.06f, hover = 0.06f;
            if (flight <= 0f) return 0f;
            if (flight < peel) return span * flight * flight / (2f * peel);
            if (flight < hang) return span * (flight - peel * 0.5f);
            if (flight >= 1f - hover) return 1f;
            var from = Mathf.Max(hang, peel);
            var length = 1f - hover - from;
            var u = (flight - from) / length;
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * span * (from - peel * 0.5f) + (u3 - 2f * u2 + u) * span * length +
                   3f * u2 - 2f * u3;
        }

        // During the stance the offset changes by exactly minus the distance travelled, which pins
        // the limb to the rock. Going down the flight runs backwards: the limb reaches for the lower
        // hold at once and rides there, long, until the body has come down to it.
        private Step Sweep(float phase, float contact, float hang, float lift)
        {
            var f = Mathf.Repeat(phase, 1f);
            var span = 1f - contact;
            var flight = Mathf.InverseLerp(contact, 1f, f);
            var made = f < contact ? 0f
                : Mathf.Lerp(Way(flight, span, hang), 1f - Way(1f - flight, span, hang), _down);
            var distance = contact * 0.5f - f + made;
            var stance = f < contact ? Mathf.Sin(f / contact * Mathf.PI) : 0f;
            return new Step
            {
                Offset = new Vector2(_heading.x * Traverse, _heading.y * Stride) * distance,
                Air = Mathf.Max(Pulse(flight) * _energy, lift),
                High = Mathf.Clamp01(0.5f + _heading.y * distance / contact),
                Load = stance * stance
            };
        }

        // Heel up on a straight leg, nearly level under a high knee: the ankle has no more to give there.
        private static float BootPitch(Step step) => Mathf.Lerp(34f, 6f, step.High) + 10f * step.Air;

        public void Prepare(PlayerMotor motor, CharacterRig rig, ref CharacterAnimator.Pose pose, float dt)
        {
            var wall = motor.WallNormal;
            var flat = new Vector3(wall.x, 0f, wall.z);
            var front = flat.sqrMagnitude > 1e-6f ? -flat.normalized : motor.transform.forward;
            var right = Vector3.Cross(Vector3.up, front);
            // Lie on a slab and hang back under an overhang with the rock.
            var slope = Mathf.Atan2(wall.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg;
            _tilt = Mathf.Lerp(_tilt, Mathf.Clamp(slope, -35f, 35f), 1f - Mathf.Exp(-7f * dt));
            var along = Quaternion.AngleAxis(_tilt, right) * Vector3.up;
            var pace = new Vector2(Vector3.Dot(motor.Velocity, right) / Traverse, Vector3.Dot(motor.Velocity, along) / Stride);
            var speed = pace.magnitude;
            var impulse = motor.ImpulsePhase;
            var t = motor.PullUp;
            _entry = Mathf.Min(1f, _entry + dt * 5.6f);
            _clock += dt;
            _energy = Mathf.Lerp(_energy, speed > 0.05f ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));
            var moving = speed > 0.05f && t < 0f && impulse < 0f;
            var turned = 0f;
            if (moving)
            {
                var want = pace.normalized;
                if (Vector2.Dot(want, _heading) < 0f)
                {
                    // Turning back needs no new holds: the same pose is a point of the opposite
                    // cycle, read from the other end of each stance.
                    _heading = -_heading;
                    _phase = Mathf.Repeat(Mathf.Lerp(HandContact, HandContactAcross, _sideways) - _phase, 1f);
                    _settleHandL.Flip();
                    _settleHandR.Flip();
                    _settleBootL.Flip();
                    _settleBootR.Flip();
                }
                _phase = Mathf.Repeat(_phase + speed * dt, 1f);
                // Turn the heading without shortening it, or every limb would draw in on the way.
                var before = _heading;
                _heading = ((Vector2)Vector3.Slerp(_heading, want, 1f - Mathf.Exp(-12f * dt))).normalized;
                turned = Vector2.Angle(before, _heading) * Mathf.Deg2Rad / Mathf.Max(dt, 1e-4f);
            }
            // Changing between up and across rearranges the whole stance: step to it, do not slide.
            _turning = Mathf.Lerp(_turning, Mathf.Clamp01(turned / 8f) * 0.6f, 1f - Mathf.Exp(-30f * dt));
            float across = Mathf.Abs(_heading.x), upward = Mathf.Abs(_heading.y);
            _sideways = across / Mathf.Max(1e-3f, across + upward);
            _down = Mathf.InverseLerp(0.25f, -0.25f, _heading.y);

            // Holding still, do not freeze mid-move. The limbs take their places one at a time at
            // the nearest point of the cycle where one side is long: a boot high, the other leg straight.
            var poised = _heading.y >= 0f ? 0.10f : HandContact - 0.10f;
            var hold = !moving && t < 0f && impulse < 0f;
            if (!hold) _still = 0f;
            else
            {
                if (_still <= 0f)
                    _goal = (poised + Mathf.Round((_phase - poised) * 2f) * 0.5f - _phase) * (1f - _sideways);
                _still += dt;
            }
            _settleHandL.Move(hold && _still > 0f ? _goal : hold ? _settleHandL.Value : 0f, Stride, dt);
            _settleBootR.Move(hold && _still > 0.07f ? _goal : hold ? _settleBootR.Value : 0f, Stride, dt);
            _settleHandR.Move(hold && _still > 0.14f ? _goal : hold ? _settleHandR.Value : 0f, Stride, dt);
            _settleBootL.Move(hold && _still > 0.21f ? _goal : hold ? _settleBootL.Value : 0f, Stride, dt);
            if (hold && _still > 0.21f && _settleHandL.Arrived && _settleBootR.Arrived && _settleHandR.Arrived &&
                _settleBootL.Arrived && !Mathf.Approximately(_goal, 0f))
            {
                // Everyone is in place: the stance is now simply where the cycle stands.
                _phase = Mathf.Repeat(_phase + _goal, 1f);
                _goal = 0f;
                _settleHandL.Clear();
                _settleHandR.Clear();
                _settleBootL.Clear();
                _settleBootR.Clear();
            }
            // A free hand goes straight for the next hold. A free leg hangs first: the
            // climber stands up on the other boot before stepping again.
            // The two directions of each axis are timed as mirror images in time, which is what lets a turn-back keep the pose.
            var lag = Mathf.Lerp(
                _heading.y >= 0f ? 0.5f + BootLag : HandContact - BootContact + 0.5f - BootLag,
                _heading.x >= 0f ? 0.25f : HandContactAcross - BootContactAcross + 0.75f, _sideways);
            var hang = Mathf.Lerp(0.4f, 0f, _sideways);
            var grip = Mathf.Lerp(HandContact, HandContactAcross, _sideways);
            var tread = Mathf.Lerp(BootContact, BootContactAcross, _sideways);
            _handL = Sweep(_phase + _settleHandL.Value, grip, 0f, Mathf.Max(_settleHandL.Lift, _turning));
            _handR = Sweep(_phase + _settleHandR.Value + 0.5f, grip, 0f, Mathf.Max(_settleHandR.Lift, _turning));
            _bootL = Sweep(_phase + _settleBootL.Value - lag, tread, hang, Mathf.Max(_settleBootL.Lift, _turning));
            _bootR = Sweep(_phase + _settleBootR.Value + 0.5f - lag, tread, hang, Mathf.Max(_settleBootR.Lift, _turning));

            // The limbs own the rhythm. Take the trunk from here too: the captured loop
            // runs at its own cadence and would rock the spine against the reaches.
            var rest = (1f - _energy) * Mathf.Sin(_clock * 3.15f);
            pose.HipsOffsetZ = 0.118f;
            pose.HipsOffsetY = -0.004f + 0.010f * rest;
            pose.Hips = Quaternion.Euler(3f, 5f * _heading.x, 0f);
            pose.Torso = Quaternion.Euler(5f + rest, 4f * _heading.x, 0f);
            pose.FingersL = Quaternion.Euler(Mathf.Lerp(-32f, -8f, _handL.Air), 0f, 0f);
            pose.FingersR = Quaternion.Euler(Mathf.Lerp(-32f, -8f, _handR.Air), 0f, 0f);
            pose.ToesL = Quaternion.Euler(-0.6f * Mathf.Max(0f, BootPitch(_bootL) - 8f), 0f, 0f);
            pose.ToesR = Quaternion.Euler(-0.6f * Mathf.Max(0f, BootPitch(_bootR) - 8f), 0f, 0f);
            // Eyes on the way ahead, and on the hold each hand is going for.
            pose.Head = Quaternion.Euler(-20f * _heading.y - 4f, 30f * _heading.x + 9f * (_handR.Air - _handL.Air), 0f);
            if (t > 0.62f && rig.Idle != null)
                pose = CharacterAnimator.Mix(pose, rig.Idle.Sample(0), Ease(0.62f, 0.84f, t));
        }

        private static Vector3 Middle(Vector3 from, Vector3 to, float upper, float lower, Vector3 bend,
                                     out Vector3 line, out Vector3 side, out float span)
        {
            var reach = to - from;
            span = Mathf.Clamp(reach.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.004f);
            line = reach.normalized;
            side = Vector3.ProjectOnPlane(bend, line);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.ProjectOnPlane(Mathf.Abs(line.y) < 0.9f ? Vector3.up : Vector3.right, line);
            side.Normalize();
            float along = (upper * upper - lower * lower + span * span) / (2f * span);
            float off = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            return from + line * along + side * off;
        }

        // Two-bone reach that respects the joint: the first bone takes all of the swing and
        // twist, the middle one only folds about its own X axis, where the skin was weighted
        // to crease. fold is +1 for a knee (bends with +X) and -1 for an elbow.
        private static void Fold(Transform a, Transform b, Transform c, Vector3 target, Vector3 bend, float fold, float weight)
        {
            if (b.parent != a || c.parent != b)
            {
                LimbReach.Solve(a, b, c, target, bend, weight);
                return;
            }
            var origin = a.position;
            float upper = Vector3.Distance(origin, b.position), lower = Vector3.Distance(b.position, c.position);
            var joint = Middle(origin, target, upper, lower, bend, out var line, out var side, out var span);
            var first = (joint - origin).normalized;
            var second = (origin + line * span - joint).normalized;
            var hinge = Vector3.Cross(side, line) * fold;
            var before = a.localRotation;
            var bent = b.localRotation;
            var bone = b.localPosition.normalized;
            var axis = Vector3.ProjectOnPlane(Vector3.right, bone).normalized;
            a.rotation = Quaternion.LookRotation(hinge, -first) * Quaternion.Inverse(Quaternion.LookRotation(axis, -bone));
            var pivot = a.rotation * Vector3.right;
            var straight = a.rotation * c.localPosition.normalized;
            b.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(straight, pivot),
                Vector3.ProjectOnPlane(second, pivot), pivot), Vector3.right);
            // The rest pose is not perfectly square to the hinge. Close the last millimetres at the root.
            a.rotation = Quaternion.FromToRotation(c.position - origin, line * span) * a.rotation;
            a.localRotation = Quaternion.Slerp(before, a.localRotation, weight);
            b.localRotation = Quaternion.Slerp(bent, b.localRotation, weight);
        }

        public void Attach(CharacterRig r, PlayerMotor motor)
        {
            if (r.Hips == null || r.ArmL == null || r.ArmR == null || r.WristL == null || r.WristR == null ||
                r.ElbowL == null || r.ElbowR == null || r.KneeL == null || r.KneeR == null ||
                r.AnkleL == null || r.AnkleR == null || r.LegL == null || r.LegR == null) return;
            _applied = true;
            _pelvis = r.Hips.localPosition;
            _hips = r.Hips.localRotation;
            if (r.Torso != null) _torso = r.Torso.localRotation;
            if (r.Chest != null) _chest = r.Chest.localRotation;
            if (r.Neck != null) _neck = r.Neck.localRotation;
            if (r.ClavicleL != null) _clavicleL = r.ClavicleL.localRotation;
            if (r.ClavicleR != null) _clavicleR = r.ClavicleR.localRotation;
            if (_capsule == null) _capsule = motor.GetComponent<CharacterController>();
            const int mask = Physics.DefaultRaycastLayers;
            var dt = Time.deltaTime;
            var root = motor.transform;
            var wall = motor.WallNormal;
            var front = new Vector3(-wall.x, 0, -wall.z).normalized;
            var right = Vector3.Cross(Vector3.up, front);
            var t = motor.PullUp;
            var lift = Pulse(motor.ImpulsePhase);
            var weight = Ease(0f, 1f, _entry);
            // The cycle lets go of the trunk as the mantle starts.
            var cycle = weight * (t >= 0f ? 1f - Ease(0f, 0.16f, t) : 1f);
            var rock = root.position;
            var tip = motor.Lip;

            // Tip the whole figure with an inclined face, about the end of the capsule that rides
            // it. Everything below is then laid out as if the rock were vertical.
            var tilt = _tilt * weight * (t >= 0f ? 1f - Ease(0f, 0.3f, t) : 1f);
            var radius = _capsule != null ? _capsule.radius : 0.35f;
            var pivot = rock + Vector3.up * (tilt >= 0f || _capsule == null ? radius : _capsule.height - radius);
            var lean = Quaternion.AngleAxis(tilt, right);
            if (Mathf.Abs(tilt) > 0.01f) r.transform.RotateAround(pivot, right, tilt);
            var up = lean * Vector3.up;
            var into = lean * front;
            var facing = Quaternion.LookRotation(into, up);
            Vector3 Face(float x, float y) => pivot + lean * (rock - pivot + right * x + Vector3.up * y);

            // +1 when the right side is long (right hand high over a straight right leg), -1 for the left.
            var longSide = Mathf.Clamp(0.5f * (_handR.High - _handL.High - _bootR.High + _bootL.High), -1f, 1f);
            // Weight over the planted boot. The body sinks onto each new step and is pushed up off it.
            var shift = Mathf.Lerp(0.04f, 0.025f, _sideways) * (_bootR.Load - _bootL.Load);
            // Straight legs set wide lower the pelvis.
            var sink = 0.045f * _sideways *
                       Mathf.Clamp01(0.5f + 0.5f * (_bootR.Offset.x - _bootL.Offset.x) / (Traverse * BootContactAcross));
            var surge = 0.036f * (BootContact - _bootL.Load - _bootR.Load) * _energy * (1f - _sideways);
            var body = r.Hips.position + (right * shift + up * (surge - sink)) * cycle;
            if (t >= 0f)
            {
                // The capsule must clear the lip before moving over it. The
                // pelvis is still low here, balancing on the palms and lead knee.
                var rise = 0.36f * r.Body.Leg * Ease(0f, 0.58f, t) + 0.61f * r.Body.Leg * Ease(0.49f, 1f, t);
                var advance = -0.36f + 0.85f * Ease(0.22f, 0.96f, t);
                body = Vector3.Lerp(body, tip + front * advance + Vector3.up * rise,
                    Ease(0f, 0.18f, t) * (1f - Ease(0.82f, 1f, t)));
            }
            r.Hips.position = body;
            // The hip of the stepping leg hikes and opens while the shoulder above it drops; the
            // long side turns into the rock. The head stays level.
            var turn = longSide * cycle;
            r.Hips.localRotation = Quaternion.Euler(0f, -9f * turn, -7f * turn) * r.Hips.localRotation;
            var counter = Quaternion.Euler(0f, 3f * turn, 7f * turn);
            if (r.Torso != null) r.Torso.localRotation = counter * r.Torso.localRotation;
            if (r.Chest != null) r.Chest.localRotation = counter * r.Chest.localRotation;
            if (r.Neck != null) r.Neck.localRotation = Quaternion.Euler(0f, 0f, -5f * turn) * r.Neck.localRotation;

            var size = r.Body;
            var floor = float.NegativeInfinity;
            if (Physics.Raycast(rock + Vector3.up * 0.3f, Vector3.down, out var ground, 0.5f, mask, QueryTriggerInteraction.Ignore) &&
                ground.normal.y > 0.6f) floor = ground.point.y + 0.04f;

            void ReachHand(float side, Step step, Transform clavicle, Transform a, Transform b, Transform c, ref Limb limb, ref Hold hold)
            {
                var air = step.Air;
                // Sideways the arms hang long from high holds instead of folding beside the head.
                var across = side * ((0.215f + 0.035f * _sideways) * size.Shoulders + air * 0.06f) + step.Offset.x;
                var reach = Face(across, HandHeight * size.Overhead + step.Offset.y + (0.14f + 0.04f * air) * _sideways);
                if (lift > 0f) reach = Vector3.Lerp(reach, Face(across, (motor.Slipping ? 1.76f : 1.80f) * size.Overhead), lift);
                var release = side < 0 ? Ease(0.46f, 0.66f, t) : Ease(0.54f, 0.73f, t);
                var w = weight * (1f - release);
                if (clavicle != null)
                {
                    // The shoulder girdle rises into a high reach and settles under a low grip.
                    var raise = Mathf.Clamp01((Vector3.Dot(reach - a.position, up) + 0.04f) / 0.40f);
                    var shrug = Quaternion.Euler(0f, -side * 7f * raise, side * Mathf.Lerp(-3f, 25f, raise));
                    clavicle.localRotation = Quaternion.Slerp(clavicle.localRotation, shrug, w);
                }
                var shoulder = a.position;
                var length = Vector3.Distance(shoulder, b.position) + Vector3.Distance(b.position, c.position) - 0.01f;
                var gap = 0.043f + air * 0.10f + lift * 0.067f;
                var target = reach + into * 0.38f;
                var palm = 0f;
                if (Physics.Raycast(reach, into, out var hit, 0.91f, mask, QueryTriggerInteraction.Ignore))
                {
                    target = hit.point - into * gap;
                    // A contact can be higher than the current arm span on
                    // irregular walls. Lower it along the face instead of hovering.
                    var offset = target - shoulder;
                    var height = Vector3.Dot(offset, up);
                    var limit = Mathf.Sqrt(Mathf.Max(0.0025f, length * length - (offset.sqrMagnitude - height * height)));
                    if (height > limit)
                    {
                        target -= up * (height - limit);
                        if (Physics.Raycast(reach - up * (height - limit), into, out hit, 0.91f, mask, QueryTriggerInteraction.Ignore))
                            target = hit.point - into * gap;
                    }
                }
                else if (Physics.Raycast(reach + into * 0.55f + Vector3.up * 0.16f, Vector3.down, out var top, 1.03f,
                             mask, QueryTriggerInteraction.Ignore) && top.normal.y > 0.55f)
                {
                    palm = 1f;
                    target = top.point - front * (0.119f * size.Hand) + Vector3.up * 0.046f;
                }
                // The lift between holds (gap) is the limb's own and stays out of the lag.
                var lifted = into * gap;
                target = reach + facing * hold.Settle(Quaternion.Inverse(facing) * (target + lifted - reach), dt) - lifted;
                hold.Palm = palm = Mathf.MoveTowards(hold.Palm, palm, 5f * dt);
                var grip = t >= 0f ? Ease(0f, 0.14f, t) : 0f;
                if (grip > 0f)
                {
                    target = Vector3.Lerp(target, tip + right * (side * (0.272f * size.Shoulders)) + front * 0.045f + Vector3.up * 0.042f, grip);
                    palm = Mathf.Lerp(palm, 1f, grip);
                }
                // Elbows work in the plane of the wall, down and out as in a pull-up. The palm then
                // meets the rock without twisting the forearm. Over a lip they rise behind the wrist.
                var pole = right * (side * Mathf.Lerp(0.62f, 0.84f, palm)) - into * Mathf.Lerp(0.12f, 0.67f, palm) -
                           up * Mathf.Lerp(0.78f, -0.31f, palm);
                limb.Keep(a, b, c);
                Fold(a, b, c, target, pole, -1f, w);
                var forearm = (c.position - b.position).normalized;
                var fingers = Vector3.Slerp((up * 0.95f + into * 0.30f - right * (side * 0.10f)).normalized, into, palm);
                // Keep the wrist inside its range when the forearm meets the rock squarely.
                var cock = Vector3.Angle(forearm, fingers);
                if (cock > 55f) fingers = Vector3.Slerp(fingers, forearm, 1f - 55f / cock);
                var pad = Vector3.ProjectOnPlane(Vector3.Slerp(into, Vector3.down, palm), fingers).normalized;
                var hand = Quaternion.LookRotation(Vector3.Cross(pad, fingers) * side, -fingers);
                c.rotation = Quaternion.Slerp(c.rotation, hand, w);
            }

            void BraceBoot(float side, Step step, Transform a, Transform b, Transform c, Transform toes, ref Limb limb, ref Hold hold)
            {
                var air = step.Air;
                // Sideways the boots stay low and apart: legs nearly straight, and no crossing under the body.
                var reach = Face(side * ((0.165f + 0.095f * _sideways) * size.Hips + air * 0.05f) + step.Offset.x,
                    Mathf.Lerp(BootHeight * size.Leg, -0.04f, _sideways) + step.Offset.y + 0.05f * air * _sideways);
                var target = reach + into * 0.43f;
                var normal = -into;
                if (Physics.Raycast(reach, into, out var hit, 0.95f, mask, QueryTriggerInteraction.Ignore))
                {
                    target = hit.point;
                    normal = hit.normal;
                }
                var fresh = !hold.Known;
                target = reach + facing * hold.Settle(Quaternion.Inverse(facing) * (target - reach), dt);
                var rockface = target;
                target -= into * (0.05f + 0.10f * air + lift * 0.12f);
                if (target.y < floor) target += up * ((floor - target.y) / Mathf.Max(0.5f, up.y));
                var toe = toes != null ? toes.localPosition : new Vector3(0, -0.07f, 0.14f);
                var hip = a.position;
                float thigh = Vector3.Distance(hip, b.position), shin = Vector3.Distance(b.position, c.position);
                var pitch = BootPitch(step) + hold.Rise;
                var yaw = side * Mathf.Lerp(14f, 34f, step.High);
                var boot = facing * Quaternion.Euler(pitch, yaw, -4f * side);
                var ankle = target - boot * toe;
                // Out of leg at the end of a push: rise further onto the toes before letting go.
                var over = (ankle - hip).magnitude - (thigh + shin - 0.006f);
                hold.Rise = Mathf.MoveTowards(hold.Rise, Mathf.Clamp(hold.Rise + over * 420f, 0f, 14f), 90f * dt);
                // The knee points at the rock as far as the rock allows, and opens over a high step.
                Vector3 Out(float degrees) => Quaternion.AngleAxis(side * degrees, up) * into;
                float Room(float degrees) =>
                    Vector3.Dot(Middle(hip, ankle, thigh, shin, Out(degrees), out _, out _, out _) - rockface, normal);
                var open = Mathf.Lerp(24f, 48f, step.High);
                if (Room(open) < KneeRoom)
                {
                    var wide = 115f;
                    for (var i = 0; i < 7; i++)
                    {
                        var middle = (open + wide) * 0.5f;
                        if (Room(middle) < KneeRoom) open = middle;
                        else wide = middle;
                    }
                    open = wide;
                }
                hold.Open = open = fresh ? open : Mathf.MoveTowardsAngle(Mathf.Lerp(hold.Open, open, 1f - Mathf.Exp(-16f * dt)), open, 12f * dt);
                var pole = Out(open);
                if (t >= 0f)
                {
                    var lead = side < 0f;
                    var place = lead ? Ease(0.17f, 0.62f, t) : Ease(0.48f, 0.93f, t);
                    var f = Mathf.Lerp(-0.23f, lead ? 0.38f : 0.17f, Ease(lead ? 0.36f : 0.53f, 1f, place));
                    var h = Mathf.Lerp(lead ? -0.37f : -0.79f, 0.114f, place) + Pulse(place) * (lead ? 0.29f : 0.39f);
                    ankle = Vector3.Lerp(ankle, tip + right * (side * 0.19f) + front * f + Vector3.up * h, Ease(0f, 0.15f, t));
                    boot = Quaternion.Slerp(boot, Quaternion.LookRotation(front) * Quaternion.Euler(0f, side * 9f, 0f), place);
                    pole = Vector3.Slerp(pole, (front + right * (side * 0.21f)).normalized, Ease(0.37f, 0.9f, t));
                }
                var w = weight * (1f - Ease(0.86f, 1f, t));
                limb.Keep(a, b, c);
                Fold(a, b, c, ankle, pole, 1f, w);
                c.rotation = Quaternion.Slerp(c.rotation, boot, w);
            }

            ReachHand(-1f, _handL, r.ClavicleL, r.ArmL, r.ElbowL, r.WristL, ref _leftArm, ref _holdHandL);
            ReachHand(1f, _handR, r.ClavicleR, r.ArmR, r.ElbowR, r.WristR, ref _rightArm, ref _holdHandR);
            BraceBoot(-1f, _bootL, r.LegL, r.KneeL, r.AnkleL, r.ToesL, ref _leftLeg, ref _holdBootL);
            BraceBoot(1f, _bootR, r.LegR, r.KneeR, r.AnkleR, r.ToesR, ref _rightLeg, ref _holdBootR);
        }
    }
}
