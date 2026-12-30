using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// What makes a body look alive over the pose of a clip: it breathes, shifts its weight, winds up before a blow and
    /// settles after it; the eyes go first and the head follows. And the works of the five of the camp, second by second:
    /// how the lips part before the pipe arrives and close around it, how a sweet goes into a mouth that opened for it.
    /// All of it is a function of a clock, so each part can be checked against the others in -zxatores.
    /// </summary>
    public sealed partial class VillagerActor
    {
        private enum Fingers { Rest, Knee, Waist, Flat, Open, Offer, Pinch }

        /// <summary>What the work asks of the mouth and of the air that goes through it, 0..1 each.</summary>
        private struct Mouthing
        {
            internal float Open, Pout, Suck, CheekL, CheekR, Squint, Smile, Tongue, Draw, Blow, Full;
            /// <summary>The lips closed around a stem, and pressed together by an effort.</summary>
            internal float Stem, Effort;
            /// <summary>Lips around the stick with the sweet in the cheek; the mouth wide enough for the sweet to go through.</summary>
            internal float Sweet, Wide;
            /// <summary>Degrees the chin rises.</summary>
            internal float Chin;
        }

        /// <summary>Degrees forward, to the right and to the side, and metres down.</summary>
        private struct Bearing { internal float Lean, Twist, Tilt, Dip, Air; }

        private const float Sweet = 0.150f;

        private Mouthing _mouth;
        private Bearing _bear, _bearNow, _bearRate;
        private Vector3? _work;
        private Vector3 _between, _muse;
        private float _stand, _standRate, _shows, _showsRate, _free, _spin, _breathAt, _shift, _shiftGoal = 1f, _shiftRate, _shiftFor, _museFor, _pitch, _yaw, _pitchRate, _yawRate, _tap, _brisk = 0.26f;

        /// <summary>From 0 to 1 the way a hand or a head goes: it starts and ends without a jerk.</summary>
        private static float Glided(float t) { t = Mathf.Clamp01(t); return t * t * t * (10f + t * (6f * t - 15f)); }
        private static float Rise(float t, float from, float to) => Glided((t - from) / (to - from));
        private static float Span(float t, float a, float b, float c, float d) => Rise(t, a, b) * (1f - Rise(t, c, d));

        /// <summary>The seat of the shared clip folds over the knees every eight seconds, which turned arms held by their hands
        /// into rubber: these stay in its upright seconds and all else is added here.</summary>
        private float Still(Motion motion, float length, float next) =>
            _joints == null ? next : motion == Motion.Sit ? Mathf.Min(length - 0.05f, 10.1f + 0.38f * Mathf.Sin(Time.time * 0.37f + _scale * 40f))
            : motion == Motion.Idle || motion == Motion.Listen || motion == Motion.Explain || motion == Motion.Sleep ? There(motion, length) : next;

        private readonly float[] _loops = new float[16];

        /// <summary>To the end of a clip and back, slowing down at both: these do not close and would jump at each round.</summary>
        private float There(Motion motion, float length)
        {
            ref var at = ref _loops[(int)motion];
            at = Mathf.Repeat(at + _dt * Tempo(motion) / (2f * length), 1f);
            var t = 1f - Mathf.Abs(2f * at - 1f);
            return length * (0.01f + 0.98f * Mathf.Lerp(t, 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI), 0.7f));
        }

        private bool Abed => _joints != null ? _abed > 0.02f : Goal.Duty == Duty.Sleep && (Step == Phase.Settled || Step == Phase.Settling);

        /// <summary>The bend of the back over an anvil or a cauldron, for the bodies without joints of their own.</summary>
        private void Straighten() { }

        // ------------------------------------------------------------------------------------------------ the whole body

        private void Life(float dt)
        {
            if (_joints == null) return;
            Posture();
            _joints.Loose = Mathf.MoveTowards(_joints.Loose, _abed > 0.6f ? 0f : 1f, dt * 1.2f);
            if (Abed)
            {
                // Bent over his thoughts, he comes up little by little as he lies down, not all at once.
                Sitting(1f - Rise(_abed, 0.02f, 0.45f));
                if (_abed > 0.45f) _bearNow = _bearRate = default;
                Square(0);
                Square(1);
                Tailor();
                Settle(dt, 2);
                Pillow();
                return;
            }
            var settled = Step == Phase.Settled;
            var child = _scale < 0.8f;
            var labour = settled && Goal.Duty == Duty.Smith;
            _breathAt = Mathf.Repeat(_breathAt + dt * (child ? 0.33f : labour ? 0.42f : 0.24f), 1f);
            // In faster than out, with a rest before the next one.
            var air = _breathAt < 0.42f ? Glided(_breathAt / 0.42f) : 1f - Glided((_breathAt - 0.42f) / 0.48f);

            void Spring(ref float now, ref float rate, float goal) => now = _snap ? goal : Mathf.SmoothDamp(now, goal, ref rate, _brisk, 1000f, Mathf.Max(dt, 1e-4f));
            // Whoever leaves the work stays bent over it until the tool lies in its place.
            if (!settled && !(_craft.HasValue && _free > 0f) && !(Stows && _stow > 0f && _stow < 1f)) _bear = default;
            Spring(ref _bearNow.Lean, ref _bearRate.Lean, _bear.Lean);
            Spring(ref _bearNow.Twist, ref _bearRate.Twist, _bear.Twist);
            Spring(ref _bearNow.Tilt, ref _bearRate.Tilt, _bear.Tilt);
            Spring(ref _bearNow.Dip, ref _bearRate.Dip, _bear.Dip);
            Spring(ref _bearNow.Air, ref _bearRate.Air, _bear.Air);

            Vector3 side = transform.right, up = transform.up, fore = transform.forward;
            var walk = Step == Phase.Walking || _speed > 0.25f ? Mathf.Clamp01(_speed / 0.8f) : 0f;
            var stand = (1f - Rise(_seated, 0f, 0.35f)) * (1f - Glided(_speed * 4f));
            // A pace that ends within a frame does not put the whole weight on one leg within a frame.
            _stand = stand = _snap ? stand : Mathf.SmoothDamp(_stand, stand, ref _standRate, 0.11f, 20f, Mathf.Max(dt, 1e-4f));
            Vector3 l = _foot[0].position, r = _foot[1].position;
            Quaternion ql = _foot[0].rotation, qr = _foot[1].rotation;

            // The weight goes from leg to leg; the hip drops on the free side and the chest answers.
            _shiftFor -= dt;
            if (_shiftFor <= 0f)
            {
                _shiftFor = Random.Range(4.5f, 10f);
                _shiftGoal = -Mathf.Sign(_shiftGoal) * Random.Range(0.55f, 1f);
            }
            _shift = _snap ? _shiftGoal : Mathf.SmoothDamp(_shift, _shiftGoal, ref _shiftRate, 0.75f, 10f, Mathf.Max(dt, 1e-4f));
            var sway = _shift;
            if (_short < 1f && walk > 0f)
            {
                l -= fore * (Vector3.Dot(l - transform.position, fore) * (1f - _short) * _weights[(int)Motion.Walk]);
                r -= fore * (Vector3.Dot(r - transform.position, fore) * (1f - _short) * _weights[(int)Motion.Walk]);
                if (!Elder)
                {
                    // In a long skirt the heel does not kick up behind.
                    float Low(Vector3 p) => Mathf.Max(0f, p.y - _floor - _ankle) * 0.34f * Glided(Mathf.InverseLerp(0.02f, -0.22f, Vector3.Dot(p - transform.position, fore))) * walk;
                    l.y -= Low(l);
                    r.y -= Low(r);
                }
            }
            if (stand > 0f)
            {
                var closer = _keeps == CampCraft.Prop.Fan ? 0.42f : Goal.Duty == Duty.Brew || Definition.Voice > 1f && !child ? 0.32f : child ? 0.25f : Elder ? 0.30f : 0f;
                float Inward(Vector3 p) => -Vector3.Dot(p - transform.position, side) * closer * stand;
                l += side * Inward(l);
                r += side * Inward(r);
                _hips.position += side * (0.026f * _scale * sway * stand) + up * (-0.005f * Mathf.Abs(sway) - _bearNow.Dip - 0.012f * closer) * stand;
                _hips.rotation = Quaternion.AngleAxis(2.6f * sway * stand, fore) * _hips.rotation;
                _spine.rotation = Quaternion.AngleAxis(-3.4f * sway * stand, fore) * _spine.rotation;
            }
            // Bent over a work, almost half of it is of the hips, which go back to keep the balance. Under a breastplate and a
            // great sword nobody rounds his back: the smith bends at the hips, and the blade goes along with him.
            var fold = _bearNow.Lean * (Plated ? 0.74f : 0.45f) * stand;
            if (stand > 0f)
            {
                _hips.position -= fore * (0.16f * _scale * Mathf.Sin(fold * Mathf.Deg2Rad));
                _hips.rotation = Quaternion.AngleAxis(fold, side) * _hips.rotation;
            }
            // Whoever sits down or gets up takes the chest over the knees.
            var lean = _bearNow.Lean + (Elder ? 7f * (1f - _seated) : 0f) + 25f * Mathf.Sin(Mathf.Clamp01(_seated) * Mathf.PI) + 3.5f * stand + _seated * (2f + 1.2f * Mathf.Sin(Time.time * 0.31f + _scale * 9f));
            if (_seated > 0f)
            {
                Weigh(Glided(_seated));
                var bow = Mathf.Max(0f, lean) * 0.68f * Glided(_seated);
                Hinge(bow);
                fold += bow;
            }
            if (_cross > 0f) { Tailor(); Settle(dt, 2); }
            else Tread(dt, l, r, ql, qr);

            var twist = _bearNow.Twist;
            var tilt = _bearNow.Tilt + 1.8f * _shift * Mathf.Max(stand, 0.45f * Rise(_seated, 0.4f, 1f));
            if (walk > 0f)
            {
                // The arms answer the legs and the shoulders turn against the hips.
                var stride = Mathf.Clamp(Vector3.Dot(_foot[0].position - _foot[1].position, fore) / (0.55f * _scale), -1f, 1f) * walk;
                twist += 4.5f * stride;
                _left.Upper.rotation = Quaternion.AngleAxis(11f * stride, side) * _left.Upper.rotation;
                _right.Upper.rotation = Quaternion.AngleAxis(-11f * stride, side) * _right.Upper.rotation;
                _left.Lower.rotation = Quaternion.AngleAxis(-7f * Mathf.Max(0f, -stride), side) * _left.Lower.rotation;
                _right.Lower.rotation = Quaternion.AngleAxis(-7f * Mathf.Max(0f, stride), side) * _right.Lower.rotation;
            }

            var chest = (air - 0.4f) * (labour ? 2.0f : 1.25f) + 3.2f * _bearNow.Air;
            _spine.rotation = Quaternion.AngleAxis((lean - fold) * 0.5f, side) * Quaternion.AngleAxis(twist * 0.4f, up) * Quaternion.AngleAxis(-tilt * 0.5f, fore) * _spine.rotation;
            _chest.rotation = Quaternion.AngleAxis((lean - fold) * 0.5f - chest, side) * Quaternion.AngleAxis(twist * 0.6f, up) * Quaternion.AngleAxis(-tilt * 0.5f, fore) * _chest.rotation;
            // A collar of iron lets the chin up only so far: bent over, he looks from under his brow.
            var raise = Plated && lean > 0f ? Mathf.Min(1f, 27f / (0.87f * lean + 1e-3f)) : 1f;
            _neck.rotation = Quaternion.AngleAxis(-lean * 0.45f * raise + chest * 0.7f, side) * Quaternion.AngleAxis(-twist * 0.4f, up) * _neck.rotation;
            _head.rotation = Quaternion.AngleAxis(-lean * 0.42f * raise + chest * 0.2f - _mouth.Chin, side) * Quaternion.AngleAxis(-twist * 0.45f, up) * Quaternion.AngleAxis(tilt * 0.7f, fore) * _head.rotation;
            foreach (var arm in new[] { _right, _left })
            {
                var collar = arm.Upper.parent;
                collar.rotation = Quaternion.AngleAxis((arm == _right ? 1f : -1f) * (chest * 0.9f - 0.4f), fore) * collar.rotation;
                Square(arm == _right ? 1 : 0);
            }
        }

        /// <summary>Seated, the weight still goes from one side to the other.</summary>
        private void Weigh(float s)
        {
            Vector3 side = transform.right, up = transform.up, fore = transform.forward;
            _hips.position += side * (0.009f * _scale * _shift * s);
            _hips.rotation = Quaternion.AngleAxis(1.6f * _shift * s, fore) * Quaternion.AngleAxis(1.3f * s * Mathf.Sin(Time.time * 0.29f + _scale * 21f), up) * _hips.rotation;
            _spine.rotation = Quaternion.AngleAxis(-1.8f * _shift * s, fore) * _spine.rotation;
        }

        /// <summary>What is left of the life of somebody seated while they lie down: it goes out little by little, and comes back so.</summary>
        private void Sitting(float s)
        {
            if (s <= 0f || _seated <= 0f) return;
            Vector3 side = transform.right, fore = transform.forward;
            Weigh(Glided(_seated) * s);
            Vector3 up = transform.up;
            float lean = s * (_bearNow.Lean + 2f + 1.2f * Mathf.Sin(Time.time * 0.31f + _scale * 9f)), tilt = s * (_bearNow.Tilt + 1.8f * _shift * 0.45f), twist = s * _bearNow.Twist;
            var breath = s * (2.1f * ((_breathAt < 0.42f ? Glided(_breathAt / 0.42f) : 1f - Glided((_breathAt - 0.42f) / 0.48f)) - 0.4f) + 3.2f * _bearNow.Air);
            // The same share of the hips as in Life, or the trunk jumps when one takes over from the other.
            var bow = lean * 0.68f * Glided(_seated);
            Hinge(bow);
            _spine.rotation = Quaternion.AngleAxis((lean - bow) * 0.5f, side) * Quaternion.AngleAxis(twist * 0.4f, up) * Quaternion.AngleAxis(-tilt * 0.5f, fore) * _spine.rotation;
            _chest.rotation = Quaternion.AngleAxis((lean - bow) * 0.5f - breath, side) * Quaternion.AngleAxis(twist * 0.6f, up) * Quaternion.AngleAxis(-tilt * 0.5f, fore) * _chest.rotation;
            _neck.rotation = Quaternion.AngleAxis(-lean * 0.45f + breath * 0.7f, side) * Quaternion.AngleAxis(-twist * 0.4f, up) * _neck.rotation;
            _head.rotation = Quaternion.AngleAxis(-lean * 0.42f + breath * 0.2f, side) * Quaternion.AngleAxis(-twist * 0.45f, up) * Quaternion.AngleAxis(tilt * 0.7f, fore) * _head.rotation;
        }

        /// <summary>Something to look at when nobody asks for the eyes: the work, a neighbour, the road, the sky.</summary>
        private bool Attention(float dt, out Vector3 point, out float pull)
        {
            point = Vector3.zero;
            pull = 0f;
            if (_joints == null || Abed) return false;
            if (_work.HasValue) { point = _work.Value; pull = _mouth.Full > 0.3f ? 0.12f : 0.42f; _museFor = Mathf.Min(_museFor, 0.6f); return true; }
            _museFor -= dt;
            if (_museFor <= 0f)
            {
                _museFor = Random.Range(1.5f, 4.8f);
                var dice = Random.value;
                VillagerActor near = null;
                if (dice < 0.4f && VillageLife.Current != null)
                {
                    var best = 13f;
                    foreach (var other in VillageLife.Current.People)
                    {
                        if (other == this || other.Dormant) continue;
                        var to = other.transform.position - transform.position;
                        var far = to.magnitude + Random.Range(0f, 6f);
                        if (far > best || Vector3.Angle(transform.forward, to) > 62f) continue;
                        best = far;
                        near = other;
                    }
                }
                _muse = near != null ? near._head.position - _head.position
                    : transform.rotation * Quaternion.Euler(Random.Range(-9f, dice > 0.8f ? 26f : 8f), Random.Range(-46f, 46f) * Mathf.Sqrt(Random.value), 0f) * Vector3.forward * Random.Range(2.5f, 22f);
            }
            point = _head.position + _muse;
            pull = Step == Phase.Walking ? 0.25f : 0.45f;
            return true;
        }

        /// <summary>Where each eye should look, in degrees from the face (right, up): they meet on what is near.</summary>
        private (Vector2 left, Vector2 right)? Sight(Vector3 point)
        {
            Vector2 From(float side)
            {
                var at = _joints != null ? _head.position + _head.rotation * _between : _head.position + transform.up * 0.10f;
                var to = Quaternion.Inverse(Facing) * (point - at) - Vector3.right * (side * _face.Apart);
                return new Vector2(Mathf.Atan2(to.x, to.z), Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude)) * Mathf.Rad2Deg;
            }
            Vector2 left = From(-1f), right = From(1f);
            return Mathf.Abs(left.x + right.x) < 104f ? (left, right) : ((Vector2, Vector2)?)null;
        }

        /// <summary>The head lies on the pillow, not in it: chest and neck take it up as far as it is needed.</summary>
        private void Pillow()
        {
            var by = Rise(_abed, 0.45f, 0.95f);
            if (by <= 0f) return;
            var top = _floor + _seatTop + 0.080f;
            foreach (var bone in new[] { _chest, _neck })
            {
                var nape = _head.position + _head.rotation * _between - Facing * Vector3.forward * 0.205f;
                var lift = (top - nape.y) * by * (bone == _chest ? 0.45f : 1f);
                var arm = nape - bone.position;
                var level = Flat(arm).magnitude;
                if (lift <= 0f || level < 0.05f) continue;
                var turn = Mathf.Min(lift / level, 0.5f) * Mathf.Rad2Deg;
                bone.rotation = Quaternion.AngleAxis(turn, Vector3.Cross(arm, Vector3.up)) * bone.rotation;
            }
        }

        // ------------------------------------------------------------------------------------------------ hands

        private readonly float[] _belt = new float[2];
        private float _beltFor = 5f;

        /// <summary>From 0 at the side of the body to 1 on the belt.</summary>
        private float Belted(Arm arm) => Glided(_belt[arm == _right ? 0 : 1]);

        internal bool MouthBusy => _mouth.Open > 0.01f || _mouth.Full > 0.01f || _mouth.Tongue > 0.01f || _mouth.Stem > 0.01f;

        /// <summary>
        /// A hand on the waist follows its curve: the roots of the fingers touch it, the fingers go round to the front and the
        /// thumb to the back. Half width, half depth, middle and height are those of the mesh, from the hips (m).
        /// </summary>
        private (Vector3 at, Quaternion turn, Vector3 pole) Akimbo(float o)
        {
            var (a, b, z, y) = Waist;
            const float round = 0.80f;
            var frame = _hips.rotation * _hipsFrame;
            float s = Mathf.Sin(round), c = Mathf.Cos(round);
            return (_hips.position + frame * new Vector3(o * (a * c + 0.003f), y, z + b * s + 0.002f),
                Turned(frame * new Vector3(o * 0.20f, 0.92f, 0.36f), frame * new Vector3(-o * Mathf.Sin(round + 0.12f), -0.26f, Mathf.Cos(round + 0.12f))),
                Way(o, -0.20f, -0.72f));
        }

        /// <summary>The herdsman: the lasso hangs on his left, so only the right hand goes to the belt.</summary>
        private bool Drover => Definition.Id == "rosalino";

        private (float a, float b, float z, float y) Waist => Plated ? (0.166f, 0.149f, 0.018f, 0.078f) : Definition.Id == "matinta" ? (0.112f, 0.097f, 0.042f, 0.086f) : Drover ? (0.182f, 0.153f, 0.012f, 0.090f) : (0.113f, 0.102f, 0.023f, 0.118f);

        /// <summary>A wrist gives only so far, and then the palm is not where it was sent: what is left of it inside the waist comes out.</summary>
        private void Upon(Arm arm)
        {
            if (_joints == null || _seated > 0f || !(Plated || _fan || Drover || Definition.Id == "matinta")) return;
            var (a, b, z, _) = Waist;
            var frame = _hips.rotation * _hipsFrame;
            var back = Quaternion.Inverse(frame);
            var kept = arm.Hand.rotation;
            var palm = arm.Palm;
            // The root of the palm, three points of the thumb, whose ball is the thickest of a hand, and the knuckles and middles of the outer fingers.
            for (var pass = 0; pass < 3; pass++)
            for (var part = 0; part < 9; part++)
            {
                var room = part == 0 ? 0.026f : part < 4 ? 0.013f : 0.010f;
                var finger = palm.Fingers[part < 6 ? 0 : 3];
                var p = arm.Hand.position + (part == 0 ? Vector3.zero : kept * (part < 4 ? palm.Thumb.Points[part - 1] : part == 8 ? arm.Fist - palm.Down * room : finger.Points[(part - 4) % 2 * 2]));
                var q = back * (p - _hips.position);
                var x = q.x / (a + room);
                var y = (q.z - z) / (b + room);
                var far = Mathf.Sqrt(x * x + y * y);
                var on = Mathf.InverseLerp(0.02f, 0.06f, q.y) * Mathf.InverseLerp(0.32f, 0.25f, q.y);
                if (far >= 1f || far < 0.05f || on <= 0f) continue;
                var shoulder = arm.Upper.position;
                arm.Upper.rotation = Quaternion.FromToRotation(p - shoulder, p + frame * new Vector3(q.x, 0f, q.z - z) * ((1f / far - 1f) * on) - shoulder) * arm.Upper.rotation;
                arm.Hand.rotation = kept;
            }
        }

        /// <summary>
        /// In and out of a bed the thighs come up before the belly: the hands stay outside of them and push the body off the
        /// mattress, and only when the legs lie do they go to the belly.
        /// </summary>
        private void Push(Arm arm, ref Vector3 at, ref Quaternion turn, ref Vector3 pole, float down)
        {
            var o = arm == _right ? 1f : -1f;
            var bed = _hips.position + Way(o * 0.275f * _scale, 0f, -0.06f * _scale);
            bed.y = _floor + _seatTop + 0.024f;
            // An arm that does not reach leans on the knuckles of the air under it, not through the shoulder.
            var shoulder = arm.Upper.position;
            var reach = Vector3.Distance(shoulder, arm.Lower.position) + Vector3.Distance(arm.Lower.position, arm.Hand.position) + 0.05f * _scale;
            if ((bed - shoulder).magnitude > reach) bed = shoulder + (bed - shoulder).normalized * reach;
            at = Vector3.Lerp(at, bed, down) + Way(o * 0.13f, 0.04f, 0f) * Mathf.Sin(down * Mathf.PI);
            turn = Quaternion.Slerp(turn, Turned(Way(-o * 0.86f, 0f, 0.50f), Way(o * 0.50f, -0.05f, 0.86f)), down);
            pole = Vector3.Lerp(pole, Way(o * 0.9f, 0f, -0.8f), down);
        }

        private readonly float[] _belted = new float[2];

        /// <summary>In a talk the smith's hand that comes down beside the belt lies on it: it does not wait in the air at a palm from it.</summary>
        private void Settle(Arm arm, float dt)
        {
            var i = arm == _right ? 0 : 1;
            var (at, turn, pole) = Akimbo(arm == _right ? 1f : -1f);
            var off = (arm.Hand.position + arm.Hand.rotation * arm.Fist - at).magnitude;
            _belted[i] = Mathf.MoveTowards(_belted[i], off < (_belted[i] > 0f ? 0.21f : 0.16f) ? 1f : 0f, dt / 0.7f);
            arm.Drive = Mathf.Max(Mathf.MoveTowards(arm.Weight, 0f, dt * 1.4f), Glided(_belted[i]));
            if (arm.Drive <= 0f) return;
            (arm.Busy, arm.At, arm.Turn, arm.Pole, arm.Pose) = (true, at, turn, pole, _belted[i] > 0.5f ? Fingers.Waist : Fingers.Rest);
        }

        /// <summary>Whoever has nothing to do lets the arms hang, or lays the hands on the thighs; the smith rests one or the other on the belt.</summary>
        private (Vector3 at, Quaternion turn, Vector3 pole) Hanging(Arm arm)
        {
            float o = arm == _right ? 1f : -1f, clock = Time.time * 0.31f + o * 4f + _scale * 13f;
            var long1 = Vector3.Distance(arm.Upper.position, arm.Lower.position) + Vector3.Distance(arm.Lower.position, arm.Hand.position);
            // Clear of a full skirt, of the bottles of a belt or of a guerrilla of muscles.
            var aside = Plated ? 0.25f : Definition.Id == "matinta" ? (o > 0f ? 0.32f : 0.23f) : Drover ? (o > 0f ? 0.22f : 0.27f) : _fan ? 0.40f : _scale < 0.8f ? 0.30f : 0.18f;
            var down = Way(o * aside, -1f, 0.13f).normalized;
            var at = arm.Upper.position + down * (long1 * 0.955f + 0.070f * _scale) + Way(0.010f * (Mathf.PerlinNoise(clock, 1.7f) - 0.5f), 0f, 0.026f * (Mathf.PerlinNoise(2.3f, clock) - 0.5f));
            var turn = Turned(Way(-o * 0.34f, 0f, 0.94f), down);
            var pole = Way(o * 0.45f, 0f, -1f);
            var belt = Plated || Drover || Definition.Id == "matinta" ? Belted(arm) * (1f - Rise(_seated, 0f, 0.2f)) : 0f;
            if (belt > 0f)
            {
                var (waist, palm, elbow) = Akimbo(o);
                at = Vector3.Lerp(at, waist, belt) + Way(o * 0.08f, 0f, 0.04f) * Mathf.Sin(belt * Mathf.PI);
                turn = Quaternion.Slerp(turn, palm, belt);
                pole = Vector3.Lerp(pole, elbow, belt);
            }
            var s = Rise(_seated, 0.15f, 0.90f);
            if (s <= 0f) return (at, turn, pole);
            var i = arm == _right ? 1 : 0;
            var knee = Vector3.Lerp(_thigh[i].position, _shin[i].position, 0.66f) + Vector3.up * (0.088f * _scale) - Way(o * 0.012f, 0f, 0f);
            return (Vector3.Lerp(at, knee, s) + Vector3.up * (0.05f * Mathf.Sin(s * Mathf.PI)), Quaternion.Slerp(turn, Turned(Way(-o * 0.97f, 0.06f, 0.14f), Way(o * 0.10f, -0.16f, 0.98f)), s), Vector3.Lerp(pole, Way(o * 0.85f, -0.7f, -0.35f), s));
        }

        /// <summary>Now one hand goes to the belt, now the other, now none; never while the back is still bent over the work.</summary>
        private void Fidget(float dt)
        {
            var witch = Definition.Id == "matinta";
            if (!Plated && !witch && !Drover || _joints == null) return;
            _upFor = _craft.HasValue && _free > 0f ? 0f : _upFor + dt;
            _beltFor -= dt;
            // The bottles hang on her right: only the left one. In a talk the right one tells.
            if (_beltFor <= 0f) { _beltFor = Random.Range(6f, 12f); _stance = Drover ? (_stance == 1 ? 0 : 1) : witch || _listener != null ? 2 - _stance / 2 * 2 : (_stance + Random.Range(1, 3)) % 3; }
            if (_listener != null && _stance == 1 && !Drover) _stance = 2;
            for (var i = 0; i < 2; i++) _belt[i] = _snap && _upFor > 0f ? _stance == i + 1 ? 1f : 0f : Mathf.MoveTowards(_belt[i], _stance == i + 1 && _upFor > 0.5f && (_listener == null || witch) && !Changing ? 1f : 0f, dt / 1.2f);
        }

        private int _stance = 2;
        private float _upFor;
        private float _say, _sayAt;

        /// <summary>The hand that tells: while there are words it goes from place to place before the chest, and between two sentences it does not fall.</summary>
        private float Telling(out Vector3 at, out float open)
        {
            var dt = _dt;
            if (_listener != null && Speech > 0f) _spoke = Time.time;
            var on = _listener != null && Time.time - _spoke < 1.1f && _spoke > 0f;
            _say = _snap ? 0f : Mathf.MoveTowards(_say, on ? 1f : 0f, dt / 0.95f);
            if (_say <= 0f) _sayAt = 0f;
            _sayAt += dt / 1.55f;
            var k = (int)_sayAt;
            // Each phrase has its place, reached with a small stop and a beat of the wrist.
            var t = Glided((_sayAt - k) * 1.7f);
            Vector3 from = Told[k % Told.Length], to = Told[(k + 1) % Told.Length];
            at = Vector3.Lerp(from, to, t) + Vector3.up * (0.028f * Mathf.Sin(Mathf.Clamp01((_sayAt - k - 0.55f) / 0.45f) * Mathf.PI * 2f));
            open = Mathf.Lerp(from.x, to.x, t) * 5f - 0.7f;
            return Glided(_say);
        }

        /// <summary>To the side, up and to the front of the chest (m), for a body of one metre and three quarters.</summary>
        private static readonly Vector3[] Told = { new Vector3(0.17f, -0.17f, 0.32f), new Vector3(0.30f, -0.06f, 0.30f), new Vector3(0.20f, -0.20f, 0.38f), new Vector3(0.34f, -0.16f, 0.24f), new Vector3(0.15f, -0.08f, 0.36f) };

        /// <summary>Learns where a thing runs through the closed hand, or where an empty palm touches.</summary>
        private void Grasp(Arm arm, CampCraft.Prop? kind, bool now = false)
        {
            if (!now && kind == arm.For) return;
            arm.Regrip = !now;
            arm.For = kind;
            var palm = arm.Palm;
            if (kind.HasValue)
            {
                arm.Radius = palm.Thick + kind.Value switch { CampCraft.Prop.Hammer => 0.0150f, CampCraft.Prop.Tongs => 0.0170f, CampCraft.Prop.Ladle => 0.0130f, CampCraft.Prop.Fan => 0.0090f, CampCraft.Prop.Lollipop => 0.0050f, CampCraft.Prop.Cane => 0.0165f, CampCraft.Prop.Mug => 0.0430f, _ => 0.0085f };
                var (at, along) = VillagerJoints.Core(palm, arm.Radius);
                arm.Fist = at;
                arm.Hold = Turned(along, palm.Front);
                VillagerJoints.Oppose(palm, at, along, arm.Radius);
                return;
            }
            var middle = Vector3.zero;
            foreach (var finger in palm.Fingers) middle += finger.Root * 0.25f;
            arm.Fist = middle * 0.80f + palm.Down * (palm.Thick + 0.004f);
            arm.Hold = Turned(palm.Toward, palm.Front);
        }

        /// <summary>Bends the fingers around what they hold, or into the shape of a hand that rests, leans or offers.</summary>
        private void Close(Arm arm, bool holding, float dt)
        {
            var palm = arm.Palm;
            for (var k = 0; k < 4; k++)
            {
                var goal = palm.Fingers[k].Goal;
                if (holding) { VillagerJoints.Wrap(palm.Fingers[k], arm.Radius, goal); continue; }
                float late = 3 - k, ripple = arm.Pose == Fingers.Open ? 9f * Mathf.Sin(_act * 2.6f - k * 0.7f) : 0f;
                (goal[0], goal[1], goal[2]) = arm.Pose switch
                {
                    Fingers.Pinch => (VillagerJoints.Nipping[0], VillagerJoints.Nipping[1] + 3f * late, VillagerJoints.Nipping[2]),
                    Fingers.Knee => (24f + 2f * late, 20f + 2f * late, 10f),
                    Fingers.Waist => (14f + 3f * late, 22f + 3f * late, 12f),
                    Fingers.Open => (10f + 3f * late + ripple, 16f + 3f * late + ripple * 0.6f, 9f),
                    Fingers.Offer => (4f + 8f * late, 10f + 8f * late, 7f + 3f * late),
                    Fingers.Flat => (7f + 1.5f * late, 9f, 5f),
                    // At rest a hand is loosely curved, more towards the little finger; any more and it is a claw.
                    _ => (16f + 7f * late, 26f + 5f * late, 13f + 2f * late)
                };
            }
            var thumb = palm.Thumb.Goal;
            (palm.Thumb.SwayGoal, palm.Thumb.RollGoal) = holding ? (palm.Thumb.SwayHeld, palm.Thumb.RollHeld) : (0f, 0f);
            if (holding) { for (var i = 0; i < 3; i++) thumb[i] = palm.Held[i]; return; }
            if (arm.Pose == Fingers.Pinch)
            {
                (palm.Thumb.SwayGoal, palm.Thumb.RollGoal, thumb[0], thumb[1], thumb[2]) = (palm.Nip[0], palm.Nip[1], palm.Nip[2], palm.Nip[3], palm.Nip[4]);
                return;
            }
            if (arm.Pose == Fingers.Rest)
            {
                // Halfway to the index: spread out beside a hanging hand it would be a claw.
                (palm.Thumb.SwayGoal, palm.Thumb.RollGoal, thumb[0], thumb[1], thumb[2]) = (0.5f * palm.Nip[0], 0.5f * palm.Nip[1], 0.5f * palm.Nip[2], 6f + 0.3f * palm.Nip[3], 5f + 0.3f * palm.Nip[4]);
                return;
            }
            (thumb[0], thumb[1], thumb[2]) = arm.Pose switch { Fingers.Waist or Fingers.Flat => (-6f, 8f, 5f), Fingers.Open => (-8f, 6f, 4f), Fingers.Offer => (-10f, 5f, 3f), _ => (4f, 12f, 9f) };
        }

        /// <summary>The clock of the work runs while nobody asks for attention; a talk brings the hands gently back to rest.</summary>
        private void Free(float dt, bool can)
        {
            var on = can && (_listener == null || _stays) && Partner == null;
            _free = _snap ? (on ? 1f : 0f) : Mathf.MoveTowards(_free, on ? 1f : 0f, dt / (_craft.HasValue ? 1.9f : 0.9f));
            if (on && (!_craft.HasValue || _free >= 1f)) _act += dt;
            else if (_free <= 0f) _act = 0f;
            _bear = default;
            _brisk = 0.26f;
            Fidget(dt);
        }

        /// <summary>
        /// The clip of the drink was made for a hand without fingers: it says when the mug goes to the mouth and by where, and
        /// here the hand holds it upright, over the thigh, and tips it only at the lips.
        /// </summary>
        private void Sip()
        {
            var arm = _right;
            var palm = arm.Hand.position + (arm.Hand.position - arm.Lower.position).normalized * (0.075f * _scale);
            var sip = Mathf.InverseLerp(0.30f, 0.17f, Vector3.Distance(palm, Lips));
            var near = Ease(sip);
            _mug = Quaternion.AngleAxis(-48f * near, transform.right) * transform.rotation;
            var up = _mug * Vector3.up;
            arm.Busy = true;
            arm.Turn = Turned(up, Way(-0.62f, 0f, 0.78f));
            arm.At = Vector3.Lerp(palm + Way(0f, 0.045f, 0.035f), Lips + _mug * new Vector3(0f, -0.050f, 0.040f), near);
            arm.Pole = Way(0.60f, -1f, -0.25f);
        }

        private Quaternion _mug = Quaternion.identity;

        /// <summary>The free hand of whoever sits lies on the knee, and now and then the fingers drum.</summary>
        private void OnKnee()
        {
            _left.Busy = true;
            _left.Pose = Fingers.Knee;
            _left.At = Vector3.Lerp(_thigh[0].position, _shin[0].position, 0.74f) + Vector3.up * (0.083f * _scale) + Way(0.012f, 0f, 0f);
            _left.Turn = Turned(Way(0.97f, 0.06f, 0.14f), Way(-0.10f, -0.16f, 0.98f));
            _left.Pole = Way(-0.85f, -0.7f, -0.35f);
        }

        // ------------------------------------------------------------------------------------------------ the works

        /// <summary>
        /// Fifteen seconds of a pipe. The hand rises, the lips part before the stem arrives and close around it, the cheeks
        /// go in twice, the hand goes down with the smoke still held, and then the lips make a round opening and let it out.
        /// </summary>
        private void Smoke()
        {
            var t = Mathf.Repeat(_act, 15f);
            var f = Glided(_free);
            var s = Span(t, 3.3f, 5.1f, 7.7f, 9.5f) * f;
            float part = Span(t, 4.35f, 4.80f, 4.98f, 5.25f) * f, full = Span(t, 4.98f, 5.25f, 7.62f, 7.95f) * f, draw = (Span(t, 5.35f, 5.8f, 6.15f, 6.45f) + Span(t, 6.60f, 7.0f, 7.35f, 7.62f)) * f;
            float held = Span(t, 7.8f, 8.1f, 9.2f, 9.6f) * f, blow = Span(t, 9.4f, 9.85f, 11.2f, 12.3f) * f, ease = Span(t, 12.3f, 13f, 14f, 15f) * f;
            _mouth = new Mouthing
            {
                Open = 0.30f * part * (1f - full) + 0.03f * full + 0.26f * blow, Stem = full, Pout = 0.35f * part * (1f - full) + 0.12f * held * (1f - full) + 0.70f * blow, Suck = 0.95f * draw, CheekL = 0.40f * held + 0.22f * blow, CheekR = 0.40f * held + 0.22f * blow,
                Squint = 0.50f * draw + 0.25f * held + 0.40f * blow, Smile = 0.45f * ease, Draw = draw, Blow = blow, Full = full, Chin = 7f * blow - 3f * (part + full)
            };
            _bear.Lean = 2.5f * s - 3f * blow - 1.5f * draw;
            _bear.Air = draw + 0.8f * held - 0.9f * blow;

            var knee = Vector3.Lerp(_thigh[1].position, _shin[1].position, 0.66f) + Vector3.up * (0.146f * _scale) + Way(0.01f, 0f, 0f);
            var rest = Turned(Way(-0.30f, 0.66f, -0.45f), Way(-0.33f, 0.34f, 0.84f));
            var face = Facing;
            Vector3 fore = face * Vector3.forward, high = face * Vector3.up;
            var mouth = Turned(-fore * 0.86f + high * 0.46f + face * Vector3.left * 0.20f, high * 0.84f + fore * 0.02f + face * Vector3.left * 0.40f);
            // The stem passes the line between the lips and ends a finger's breadth behind it.
            var lips = Lips + mouth * Vector3.up * 0.013f - mouth * CampCraft.PipeMouth;
            _right.Busy = true;
            _right.Turn = Quaternion.Slerp(rest, mouth, s);
            // Out and around the beard, then straight in along the stem for the last hand's breadth.
            _right.At = Vector3.Lerp(knee, lips, s) + (Way(0.05f, -0.02f, 0.165f) - mouth * Vector3.up * 0.02f) * Mathf.Sin(s * Mathf.PI);
            _right.Pole = Way(0.60f, -1f, -0.25f);
            if (_right.Tool != null && t > 3.0f && t < 4.7f && _free > 0.9f) _work = _right.Tool.position;
            else if (blow > 0.2f) _work = _head.position + Way(-0.25f, 0.22f, 1f) * 9f;

            // To whoever listens he tells it with the pipe: the stem draws the story in the air.
            var say = Telling(out var place, out var wide);
            if (say <= 0f) return;
            _right.At = Vector3.Lerp(_right.At, _chest.position + Way(place.x, place.y, place.z) * _scale, say) + Way(0.03f, 0f, 0.05f) * Mathf.Sin(say * Mathf.PI);
            _right.Turn = Quaternion.Slerp(_right.Turn, 
                // The bowl is lit: its mouth stays up while the stem draws.
                Quaternion.Slerp(Turned(Way(-0.45f, 0.40f, -0.66f), Way(-0.30f, 0.82f, 0.36f)), Turned(Way(-0.05f, 0.42f, -0.78f), Way(-0.02f, 0.86f, 0.44f)), wide), say);
            _bear.Lean += 5f * say;
            _bear.Twist += (5f * wide - 2.5f) * say;
        }

        /// <summary>
        /// Fourteen seconds of a sweet. The mouth opens on the way, the sweet goes in and the lips close on it, a cheek and
        /// then the other fills while it turns, it comes out with a smack, gets a look and three licks with the tongue.
        /// </summary>
        private void Lick()
        {
            var t = Mathf.Repeat(_act, 14f);
            var f = Glided(_free);
            float near = Span(t, 1.3f, 2.6f, 10.9f, 12.2f) * f, into = Span(t, 2.15f, 2.85f, 6.45f, 7.0f) * f, full = Span(t, 2.62f, 2.92f, 6.40f, 6.75f) * f;
            float open = Span(t, 1.70f, 2.40f, 2.70f, 3.05f) * f, leave = Span(t, 6.20f, 6.55f, 6.70f, 6.95f) * f, look = Span(t, 6.8f, 7.3f, 7.9f, 8.3f) * f, licking = Span(t, 7.95f, 8.35f, 10.5f, 10.9f) * f;
            // Wide before the sweet reaches the lips and until it is past them; only then they close around the stick.
            float wide = Mathf.Max(Span(t, 1.65f, 2.25f, 2.80f, 3.05f), Span(t, 6.05f, 6.40f, 6.85f, 7.15f)) * f, held = Span(t, 2.85f, 3.10f, 6.05f, 6.30f) * f;
            // The tongue leaves a mouth that is already open and is back before it shuts.
            var tongue = Span(t, 8.22f, 8.55f, 10.20f, 10.55f) * f;
            var beat = Mathf.Repeat((t - 8.1f) / 0.84f, 1f);
            var stroke = licking * (0.5f - 0.5f * Mathf.Cos(beat * Mathf.PI * 2f));
            var roll = Mathf.Sin((t - 2.9f) * 2.1f);
            // Three good pulls: the cheeks go in, the chin works and all lets go.
            var pull = full * Mathf.Pow(Mathf.Max(0f, Mathf.Sin((t - 3.1f) * 5.0f)), 1.5f);
            _mouth = new Mouthing
            {
                Stem = full * (1f - Mathf.Clamp01(open + leave)), Open = open + 0.06f * full * (1f - open) + 0.85f * leave + (0.70f + 0.20f * stroke) * licking + 0.10f * Span(t, 11.2f, 11.4f, 11.5f, 11.8f) * f, Pout = 0.35f * leave + 0.30f * pull, Suck = 1f * pull,
                // The lips around the stick already have the sweet in the right cheek: here only the left one fills, when it rolls over.
                CheekL = 0.85f * full * Mathf.Clamp01(roll * 1.4f) * (1f - pull), CheekR = 0f, Squint = 0.15f * full + 0.12f * licking, Smile = 0.75f * (look + Span(t, 11.2f, 12f, 13.2f, 14f) * f) + 0.25f * licking,
                Sweet = held, Wide = wide, Tongue = tongue * (0.45f + 0.55f * Mathf.Sin(beat * Mathf.PI)), Full = full, Chin = -4f * near + 3f * open + 6f * stroke - 5f * pull
            };
            _bear.Lean = 3f * near;
            _bear.Tilt = 2.2f * roll * full;

            var face = Facing;
            Vector3 fore = face * Vector3.forward, high = face * Vector3.up;
            var chest = _chest.position;
            // At rest beside the chest, sweet up; before the face; flat between the lips with the stick out in front.
            var rest = Turned(Way(0.10f, 0.93f, -0.22f), Way(-0.45f, 0.25f, 0.86f));
            var before = Turned(face * new Vector3(-0.34f, 0.68f, -0.65f), face * new Vector3(-0.86f, -0.02f, 0.50f));
            // Almost level: a sweet that comes in aslant is higher than an open mouth.
            var inside = Turned(face * new Vector3(-0.28f, 0.12f, -0.95f), face * new Vector3(-0.72f, 0.45f, 0.40f));
            var turn = Quaternion.Slerp(Quaternion.Slerp(rest, before, near), inside, into);
            var beside = chest + Way(0.205f, -0.135f, 0.262f) * (_scale / 0.75f);
            var show = Vector3.Lerp(Lips + fore * 0.060f - high * 0.012f, Lips + fore * 0.031f + high * (-0.013f + 0.026f * stroke), licking) + fore * (0.045f * look);
            // The stick crosses the very line of the lips; the sweet is behind it, along the stick.
            var centre = Vector3.Lerp(show, Lips + fore * (0.0055f * held) + inside * Vector3.up * (0.0235f + 0.0055f * held + 0.003f * pull), into) - high * (0.006f * wide * (1f - held));
            _right.Busy = true;
            _right.Turn = turn;
            _right.At = Vector3.Lerp(beside, centre - turn * Vector3.up * Sweet, near);
            _right.Pole = Way(1f, -0.85f, -0.10f);
            // Flat in the mouth, so the swirl lies on the tongue; its face to whoever looks, outside.
            _spin = Mathf.Lerp(0f, 16f, into) + 9f * roll * full;
            // In a talk he turns the stick between his fingers, and whoever listens sees the swirl, not its edge.
            var shown = 0f;
            if (_listener != null)
            {
                var stick = turn * Vector3.up;
                shown = Vector3.SignedAngle(Vector3.ProjectOnPlane(turn * Quaternion.Euler(0f, 74f, 0f) * Vector3.forward, stick), Vector3.ProjectOnPlane(_listener.position + Vector3.up * 1.6f - beside, stick), stick);
                if (Mathf.Abs(shown) > 90f) shown -= Mathf.Sign(shown) * 180f;
            }
            _shows = Mathf.SmoothDamp(_shows, shown, ref _showsRate, 0.35f, 400f, Mathf.Max(_dt, 1e-4f));
            _spin += _shows * (1f - into);
            Loiter(t, f);
            if (_right.Tool != null && (t > 0.9f && t < 2.6f || look > 0.2f || licking > 0.3f) && _free > 0.9f) _work = _right.Tool.position + _right.Tool.up * Sweet;
        }

        /// <summary>What the free hand of a boy on his feet does meanwhile: it lies on the pocket of the bib and rubs the belly, for it is good; falls and swings, never still.</summary>
        private void Loiter(float t, float f)
        {
            if (_seated > 0f || _free <= 0f || Step != Phase.Settled) return;
            float hook = Span(t, 2.7f, 3.8f, 6.0f, 7.0f) * f, swing = Span(t, 9.0f, 10.0f, 12.6f, 13.8f) * f, rub = (t - 3.8f) * 4.2f;
            var (rest, hangs, elbow) = Hanging(_left);
            var arc = Mathf.Sin((t - 9.0f) * 4.4f);
            rest += Way(-0.012f, 0.012f * arc * arc, 0.060f * arc) * swing;
            // The front of the bib is round: what goes aside goes back.
            float aside = -0.052f + 0.013f * Mathf.Cos(rub), over = -0.132f + 0.012f * Mathf.Sin(rub);
            var belly = _chest.position + Bib * new Vector3(aside, over, 0.153f - 2.4f * aside * aside);
            _left.Busy = true;
            _left.Pose = hook > 0.40f ? Fingers.Flat : Fingers.Rest;
            _left.At = Vector3.Lerp(rest, belly, hook) + Way(-0.05f, 0f, 0.08f) * Mathf.Sin(hook * Mathf.PI);
            _left.Turn = Quaternion.Slerp(hangs * Quaternion.AngleAxis(-9f * arc * swing, Vector3.right), Bib * Turned(new Vector3(-0.20f, 0.95f, -0.20f), new Vector3(0.96f, 0.22f, 0.06f)), hook);
            _left.Pole = Vector3.Lerp(elbow, Way(-1f, -0.30f, 0.35f), hook);
            _bear.Twist += 2.5f * arc * swing;
        }

        /// <summary>The tongue comes over the lower lip, only when it is wanted.</summary>
        private void Lap()
        {
            if (_keeps != CampCraft.Prop.Lollipop) return;
            var t = _mouth.Tongue * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.45f, _mouth.Open));
            if (_tongue == null)
            {
                if (t < 0.03f) return;
                _tongue = Thing(CampCraft.Prop.Tongue);
            }
            _tongue.gameObject.SetActive(t >= 0.03f);
            var turn = Facing * Quaternion.Euler(12f - 24f * t, 0f, 0f);
            _tongue.SetPositionAndRotation(Lips - Facing * new Vector3(0f, 0.0040f + 0.0050f * _mouth.Open, 0.030f - 0.030f * t), turn);
            _tongue.localScale = Vector3.one * (_scale / 0.75f);
        }

        /// <summary>Fans herself below the chin with the wrist, stops to look, hides a smile behind the lace and shows her wares.</summary>
        private void Fan(bool settled)
        {
            var t = Mathf.Repeat(_act, 18f);
            var f = Glided(_free);
            float hide = Span(t, 9.0f, 10.2f, 12.2f, 13.2f) * f, offer = Span(t, 14.0f, 15.0f, 16.4f, 17.4f) * f;
            var stir = Mathf.Lerp(0.35f, Span(t, 0f, 0.8f, 6.6f, 7.8f) + 0.12f, f);
            float wave = Time.time * Mathf.PI * 2f * 1.05f, beat = Mathf.Sin(wave), lag = Mathf.Sin(wave - 0.9f);
            _mouth.Smile = 0.75f * hide + 0.45f * offer;
            _mouth.Squint = 0.35f * hide;
            _bear.Twist = 3f * hide - 5f * offer;
            _bear.Tilt = 2.5f * hide;
            _bear.Lean = 1.5f * offer;
            // Before the right shoulder and below the chin; the arm hardly moves, the wrist does.
            var talk = _listener != null ? 1f : 0f;
            _low = _snap ? talk : Mathf.MoveTowards(_low, talk, _dt * 1.4f);
            var from = Vector3.Lerp(_chest.position + Way(0.165f, -0.155f, 0.305f) + Way(0.03f, -0.11f, -0.02f) * Glided(_low), _head.position + Facing * new Vector3(0.120f, -0.225f, 0.245f), hide);
            var along = Quaternion.AngleAxis(-(6f + 14f * stir * beat), transform.right) * (Quaternion.AngleAxis(-Mathf.Lerp(23f + 14f * _low, 12f, hide), transform.forward) * transform.up);
            _right.Busy = true;
            _right.At = from + Way(0f, -0.006f * lag, 0.008f * lag) * stir;
            _right.Turn = Turned(along, Way(-0.88f, 0f, 0.48f));
            _right.Pole = Way(1f, -0.75f, -0.10f);
            if (!settled) return;
            // The other hand on the waist, or palm up towards the cart.
            var (waist, palm, elbow) = Akimbo(-1f);
            // The fingers follow the curve of the bodice, instead of going straight into its laces.
            palm = Quaternion.AngleAxis(-9f, transform.up) * palm;
            waist += Way(0f, 0f, 0.006f);
            var show = _chest.position + Way(-0.330f, -0.170f, 0.250f);
            _left.Busy = true;
            _left.Pose = offer > 0.4f ? Fingers.Offer : Fingers.Waist;
            _left.At = Vector3.Lerp(waist, show, offer) + Way(-0.10f, 0f, 0.05f) * Mathf.Sin(offer * Mathf.PI);
            _left.Turn = Quaternion.Slerp(palm, Turned(Way(-0.62f, 0.12f, -0.55f), Way(-0.62f, 0.10f, 0.75f)), offer);
            _left.Pole = Vector3.Lerp(elbow, Way(-0.6f, -1f, -0.3f), offer);
            if (offer > 0.4f) _work = show + Way(-0.9f, -0.2f, 0.6f);

            // Talking, that hand leaves the waist and counts, offers and weighs.
            var say = Telling(out var place, out var wide);
            if (say <= 0f) return;
            _left.At = Vector3.Lerp(_left.At, _chest.position + Way(-place.x - 0.02f, place.y, place.z) * _scale, say) + Way(-0.07f, 0f, 0.05f) * Mathf.Sin(say * Mathf.PI);
            _left.Turn = Quaternion.Slerp(_left.Turn, Quaternion.Slerp(Turned(Way(-0.20f, 0.85f, -0.10f), Way(0.45f, 0.10f, 0.88f)), Turned(Way(-0.72f, 0.30f, -0.45f), Way(-0.45f, 0.25f, 0.82f)), wide), say);
            _left.Pole = Vector3.Lerp(_left.Pole, Way(-0.7f, -1f, -0.3f), say);
            if (say > 0.5f) _left.Pose = Fingers.Offer;
            _bear.Twist += (3f - 5f * wide) * say;
            _bear.Lean += 2.5f * say;
        }

        /// <summary>Six blows on the hot iron from the hips up, then a look at it; while he talks the hammer rests on the anvil.</summary>
        private void Smith(float dt)
        {
            const float cycle = Blows * Beat + Pause;
            var t = Mathf.Repeat(_act, cycle);
            var working = _free >= 1f && t < Blows * Beat;
            var b = Rise(_free, 0f, 0.38f);
            var blow = Mathf.Min(Blows - 1, (int)(t / Beat));
            float p = Mathf.Repeat(t / Beat, 1f), rest = t - Blows * Beat;
            // Between the rounds the hammer bounces twice on the face of the anvil and is weighed in the hand.
            var want = 0.05f + (0.13f * Mathf.Max(Span(rest, 0.25f, 0.45f, 0.45f, 0.60f), 0.7f * Span(rest, 0.60f, 0.75f, 0.75f, 0.88f)) + (0.10f + 0.035f * Mathf.Sin(rest * 3.1f)) * Span(rest, 1.0f, 1.5f, 2.5f, 2.9f)) * Glided(_free);
            if (working)
            {
                // Up with the body, a breath at the top, down faster and faster, and the iron throws it back.
                want = p < 0.48f ? Glided(p / 0.48f) : p < 0.54f ? 1f : p < Impact ? 1f - Mathf.Pow((p - 0.54f) / (Impact - 0.54f), 2f) : 0.11f * Mathf.Sin((p - Impact) / (1f - Impact) * Mathf.PI);
                want *= Force[blow];
                if (p < 0.6f) _struck = false;
                else if (p >= Impact && !_struck) { _struck = true; Strike(); }
            }
            _sip = working ? want : Mathf.MoveTowards(_sip, want, dt * 2.2f);
            var k = _sip;
            var hit = working ? Mathf.Exp(-Mathf.Max(0f, p - Impact) * 16f) * (p >= Impact ? 1f : 0f) : 0f;
            // The body leads the arm by a moment.
            var lead = working ? p < 0.46f ? Glided(p / 0.46f) : 1f - Glided((p - 0.50f) / 0.20f) : 0f;
            var study = working ? 0f : Span(t - Blows * Beat, 0.2f, 0.9f, 2.0f, 2.8f) * Glided(_free);
            _brisk = working ? 0.055f : _free < 1f ? 0.16f : 0.24f;
            // To take the tools from the anvil, or to lay them down, he bends to them.
            _bear.Lean = (23f - 9f * lead + 2.5f * hit - 7f * study) * b + 34f * Stoop;
            _bear.Twist = 13f * lead + (6f * study - 4f) * b;
            _bear.Tilt = 2.5f * lead;
            _bear.Dip = (0.018f + 0.022f * (1f - lead) * (working ? 1f : 0.3f)) * b + 0.085f * Stoop;
            // Lips pressed on the way down and through the blow; between the rounds the breath goes out.
            var press = working ? Span(p, 0.40f, 0.58f, 0.80f, 0.97f) * Force[blow] : 0f;
            var sigh = working ? 0f : Span(rest, 0.30f, 0.65f, 1.10f, 1.70f) * Glided(_free);
            _mouth.Effort = press;
            _mouth.Squint = 0.55f * hit + 0.18f * press;
            _mouth.Open = 0.05f * lead * (1f - press) + 0.26f * sigh;
            _mouth.Pout = 0.45f * sigh;
            _bear.Air = 0.5f * lead - 1.1f * sigh;

            // The handle comes from above and from outside, so the fist passes clear of the thigh.
            var down = Turned(Way(-0.40f, -0.09f, 0.885f), Way(0f, -1f, -0.10f));
            // Up and out over the shoulder: the head of the hammer never crosses his own.
            var high = Turned(Way(0.38f, 0.86f, -0.34f), Way(-0.10f, 0.38f, 0.92f));
            var hammer = Quaternion.Slerp(down, high, k);
            var iron = Here(0.09f, 0.905f, Iron);
            var shift = working ? Mathf.Lerp(Place[(blow + Blows - 1) % Blows], Place[blow], Glided(p / 0.5f)) : Place[Blows - 1];
            iron += Way(shift, 0f, 0f);
            _right.Busy = true;
            _right.At = Vector3.Lerp(iron - down * new Vector3(0f, 0.292f, 0.074f), Here(0.43f, 1.47f, 0.20f), k) + Way(0.06f, 0f, 0.09f) * Mathf.Sin(k * Mathf.PI)
                // Between the rounds the fist waits clear of the leg.
                + Way(0.02f, 0.030f, 0.045f) * Span(rest, 0.05f, 0.35f, Pause - 0.55f, Pause - 0.10f);
            // Held aslant in the palm, as every hammer is.
            _right.Turn = hammer * Quaternion.Inverse(Slant);
            _right.Pole = Way(0.95f, -0.65f, -0.35f);

            // The tongs hold the iron and, between the rounds, bring it up to be judged.
            var jaws = Here(-0.27f, 0.893f + 0.17f * study + 0.006f * hit, Iron - 0.05f * study);
            var along = (jaws - Here(-0.46f, 1.045f + 0.05f * study, Iron - 0.42f)).normalized;
            _left.Busy = true;
            _left.At = jaws - along * 0.485f;
            _left.Turn = Quaternion.AngleAxis(24f * study * Mathf.Sin((t - Blows * Beat) * 2.4f), along) * Turned(along, Way(0.25f, -1f, 0.2f)) * Quaternion.Inverse(Slant);
            _left.Pole = Way(-0.9f, -0.75f, -0.4f);
            Fetch(_right, CampCraft.Prop.Hammer);
            Fetch(_left, CampCraft.Prop.Tongs);
            _work = study > 0.2f ? jaws + Way(0.05f, 0.02f, 0f) : iron;
        }

        /// <summary>The ladle goes round in the brew with the shoulders behind it; the free hand feels the steam and the lips say the words.</summary>
        private void Brew(float dt)
        {
            // To whoever stands before her she talks over the cauldron: the ladle goes on slowly and the other hand tells.
            _low = _snap ? 0f : Mathf.MoveTowards(_low, _listener != null && _stays ? 1f : 0f, dt * 1.1f);
            var calm = Glided(_low);
            _raise = Mathf.Repeat(_raise + dt * Mathf.Lerp(0.7f, 1.45f, _free) * (1f - 0.62f * calm), Mathf.PI * 2f);
            var t = Mathf.Repeat(_act, 19f);
            var spell = Span(t, 9f, 10.4f, 15.2f, 16.6f) * Glided(_free) * (1f - calm);
            float x = Mathf.Cos(_raise), z = Mathf.Sin(_raise);
            var b = Rise(_free, 0f, 0.38f);
            _bear.Lean = (13f - 5f * calm + 2.2f * z) * b + 19f * Stoop;
            _bear.Twist = -3.5f * x * b - 7f * Stoop;
            _bear.Tilt = -1.2f * x * b;
            _brisk = 0.18f;
            // The shaft leans to her right, across the forearm that drives it.
            var bowl = Here(-0.02f + 0.09f * x, 0.69f, Pot + 0.07f * z);
            // The fist stays near enough for a bent elbow: the back and the shoulder do the rest.
            var fist = Here(0.240f + 0.045f * x, 1.300f, 0.275f + 0.030f * z);
            var along = (fist - bowl).normalized;
            _right.Busy = true;
            _right.At = bowl + along * (Shaft - Lower(CampCraft.Prop.Ladle));
            _right.Turn = Turned(along, Way(-0.30f, -0.1f, 0.95f)) * Quaternion.Inverse(Set(CampCraft.Prop.Ladle));
            _right.Pole = Way(0.70f, -1f, -0.2f);
            Fetch(_right, CampCraft.Prop.Ladle);
            _left.Busy = _free > 0.3f;
            _left.Pose = spell > 0.3f ? Fingers.Open : Fingers.Rest;
            _left.At = Vector3.Lerp(Here(-0.20f, 1.075f, 0.340f) + Way(0.03f * Mathf.Sin(Time.time * 0.53f), 0.022f * Mathf.Sin(Time.time * 0.81f + 1f), 0.02f * Mathf.Sin(Time.time * 0.37f)), Here(-0.19f + 0.05f * Mathf.Sin(_act * 1.1f), 1.17f + 0.03f * Mathf.Sin(_act * 1.7f), 0.41f), spell);
            _left.Turn = Turned(Way(0.94f, 0.16f, -0.26f), Way(0.26f, Mathf.Lerp(-0.22f, 0.16f + 0.10f * Mathf.Sin(_act * 1.7f + 1f), spell), 0.95f));
            _left.Pole = Way(-0.85f, -0.7f, -0.3f);
            _murmur = spell > 0.5f && calm <= 0f ? 0.45f : 0f;
            var glance = t > 4.2f && t < 7.5f || t > 16.8f;
            if (!glance && calm <= 0f) _work = bowl + Vector3.up * 0.20f;
            if (calm <= 0f) return;
            var (rest, hangs, elbow) = Hanging(_left);
            _left.At = Vector3.Lerp(_left.At, rest, calm);
            _left.Turn = Quaternion.Slerp(_left.Turn, hangs, calm);
            _left.Pole = Vector3.Lerp(_left.Pole, elbow, calm);
            var say = Telling(out var place, out var wide);
            if (say <= 0f) return;
            _left.At = Vector3.Lerp(_left.At, _chest.position + Way(-place.x - 0.02f, place.y + 0.03f, place.z) * _scale, say) + Way(-0.07f, 0f, 0.05f) * Mathf.Sin(say * Mathf.PI);
            _left.Turn = Quaternion.Slerp(_left.Turn, Quaternion.Slerp(Turned(Way(-0.20f, 0.85f, -0.10f), Way(0.45f, 0.10f, 0.88f)), Turned(Way(-0.72f, 0.30f, -0.45f), Way(-0.45f, 0.25f, 0.82f)), wide), say);
            _left.Pole = Vector3.Lerp(_left.Pole, Way(-0.7f, -1f, -0.3f), say);
            if (say > 0.5f) _left.Pose = Fingers.Offer;
            _bear.Twist += (3f - 5f * wide) * say;
        }

        /// <summary>No two blows are the same: how high each one goes and where on the iron it lands.</summary>
        private static readonly float[] Force = { 0.92f, 1f, 0.84f, 1f, 0.52f, 0.60f }, Place = { 0f, 0.018f, -0.012f, 0.010f, -0.020f, 0.004f };

        /// <summary>
        /// Eighteen seconds of a braid that hangs before her. The hands pass one over the other, each time a little lower,
        /// while she hums; at the end of it they tighten the tie, she looks up at the road, and one hand smooths the whole of it.
        /// </summary>
        private void Braid()
        {
            var t = Mathf.Repeat(_act, 18f);
            var near = Glided(_free);
            float down = Mathf.InverseLerp(0.4f, 11.2f, t), back = Rise(t, 15.6f, 17.6f);
            var smooth = Span(t, 12.6f, 13.6f, 15.8f, 16.9f);
            var pass = t < 11.2f ? t * Mathf.PI * 2f / 1.35f : 11.2f * Mathf.PI * 2f / 1.35f;
            var weave = Rise(t, 0f, 0.6f) * (1f - Rise(t, 10.8f, 11.5f));
            var height = Mathf.Lerp(1.265f, 0.985f, down) + 0.280f * back;
            _brisk = 0.20f;
            _bear.Lean = (4f + 5f * down * (1f - back)) * near;
            _bear.Twist = 1.6f * Mathf.Sin(pass * 0.5f) * weave * near;
            _bear.Tilt = 2.2f * Mathf.Sin(_act * 0.62f) * near;
            foreach (var arm in new[] { _right, _left })
            {
                var o = arm == _right ? 1f : -1f;
                // One goes over while the other goes under; between two crossings both pull to the sides.
                float side = Mathf.Cos(pass), over = Mathf.Sin(pass) * o;
                var at = Here(o * (0.052f + 0.030f * Mathf.Abs(side) * weave), height + 0.014f * over * weave, Encampment.BraidReach - 0.052f - 0.022f * over * weave);
                var turn = Turned(Way(-o * 0.30f, 0.90f, -0.16f), Way(-o * (0.46f + 0.12f * over * weave), 0.16f, 0.86f));
                if (arm == _right && smooth > 0f)
                {
                    // Down the whole braid with an open hand, and away from it at the end.
                    var stroke = Mathf.Lerp(1.30f, 1.00f, Rise(t, 13.4f, 15.6f));
                    at = Vector3.Lerp(at, Here(0.058f, stroke, Encampment.BraidReach - 0.050f), smooth);
                    turn = Quaternion.Slerp(turn, Turned(Way(-0.12f, 0.95f, 0.05f), Way(-0.50f, 0.05f, 0.86f)), smooth);
                }
                var (rest, hangs, elbow) = Hanging(arm);
                arm.Busy = true;
                arm.Pose = arm == _right && smooth > 0.5f ? Fingers.Offer : near > 0.5f ? Fingers.Pinch : Fingers.Rest;
                arm.At = Vector3.Lerp(rest, at, near) + Way(o * 0.05f, 0f, 0.05f) * Mathf.Sin(near * Mathf.PI);
                arm.Turn = Quaternion.Slerp(hangs, turn, near);
                arm.Pole = Vector3.Slerp(elbow, Way(o * 0.80f, -1f, -0.25f), near);
            }
            // She looks at whoever goes by while the hand smooths; the rest of the time, at the braid.
            if (near > 0.6f && (t < 12.4f || t > 16.4f)) _work = Here(0f, height, Encampment.BraidReach);
            _murmur = near >= 1f && (t > 1.5f && t < 6.2f || t > 7.6f && t < 10.9f) ? 0.26f : 0f;
        }

        private float _murmur, _low;
        /// <summary>Whoever came to talk stands where she can see him from her work: she does not leave it.</summary>
        private bool _stays;
    }
}
