using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Plays <see cref="DirectClip"/>s on the skinned hero, bone for bone, over whatever the procedural animator left
    /// on the bones. At full weight the bones are exactly the clip's; the weight only ramps for the short fade into and
    /// out of a clip, and two clips cross-fade the same way. Runs after <see cref="SkinnedRigDriver"/>, then moves the
    /// rig's joints onto the bones so the gear in the hands and the next procedural frame follow the clip's pose.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public sealed partial class DirectLayer : MonoBehaviour
    {
        public HeroSkeleton Skeleton;
        public SkinnedRigDriver Driver;
        /// <summary>The rig whose feet find the ground: the gaits', and the ones that step into and out of the blows that walk (<see cref="DirectClip.Steps"/>).</summary>
        public CharacterRig Body;

        private DirectClip _clip;
        private float _time;
        private float _slopePitch;
        private bool _loop;
        private float _speed = 1f;
        private float _weight;
        private float _target;
        private float _fadeRate = 8f;

        // The clip being faded out when another one starts, kept running until the fade ends.
        private DirectClip _from;
        private float _fromTime;
        private bool _fromLoop;
        private float _fromWeight;
        private float _crossRate = 8f;

        private Quaternion[] _pose, _fromPose, _procedural;
        internal float LowStance;
        /// <summary>
        /// How much of each arm stays with the stance while he is crouched (0..1). Clips recorded on his feet bring the hands
        /// back past the hips, where the thighs are down there.
        /// </summary>
        internal float LowArmL, LowArmR;
        internal ImpactMotion Impacts;
        /// <summary>
        /// How far the left hand holds the shield's handle (0..1). The clips were recorded with that hand empty: while
        /// it holds, the fingers are the procedural fist and not the recorded ones.
        /// </summary>
        internal float ShieldGrip;
        private int[] _shieldFingers;
        /// <summary>The same of the right hand round a staff, which no clip was recorded with.</summary>
        internal float StaffGrip;
        private int[] _staffFingers;
        private float[] _lowerBody;
        private int[] _armSide;

        private void HoldShield()
        {
            CloseHand(ShieldGrip, ref _shieldFingers, "LeftHand");
            CloseHand(StaffGrip, ref _staffFingers, "RightHand");
        }

        /// <summary>How much of the pose drawn is this clip's (0..1), through every fade, and the second it is at.</summary>
        internal float Share(DirectClip clip, out float at)
        {
            at = 0f;
            if (clip == null) return 0f;
            var old = _from != null ? _fromWeight : 0f;
            var share = 0f;
            if (_from == clip) (share, at) = (old, _fromTime);
            if (_clip == clip) (share, at) = (share + 1f - old, _time);
            return share * Mathf.SmoothStep(0f, 1f, _weight);
        }

        private void CloseHand(float held, ref int[] digits, string hand)
        {
            if (held <= 0f) return;
            if (digits == null)
            {
                var fingers = new List<int>();
                for (var i = 0; i < Skeleton.Names.Count; i++)
                    if (Skeleton.Names[i].StartsWith(hand) && Skeleton.Names[i] != hand) fingers.Add(i);
                digits = fingers.ToArray();
            }

            var grip = Mathf.SmoothStep(0f, 1f, held);
            foreach (var i in digits) _pose[i] = Quaternion.Slerp(_pose[i], _procedural[i], grip);
        }

        // A sword can be drawn, swung or stowed under a beam. Keep the
        // procedural support through the hips. Ease in the swing up the spine.
        private void MapLegs()
        {
            _lowerBody = new float[Skeleton.Bones.Count];
            _armSide = new int[_lowerBody.Length];
            for (int i = 0; i < _lowerBody.Length; i++)
            {
                int parent = Skeleton.Parents[i];
                _lowerBody[i] = i == Skeleton.Hips || parent < 0 ? 1f :
                    Skeleton.Names[i] == "Spine" ? 0.38f :
                    Skeleton.Names[i] == "Spine1" ? 0f : _lowerBody[parent];
                _armSide[i] = Skeleton.Names[i] == "LeftArm" ? -1 : Skeleton.Names[i] == "RightArm" ? 1 : parent < 0 ? 0 : _armSide[parent];
            }
        }
        private readonly List<DirectClip> _owned = new List<DirectClip>();

        public DirectClip Current => _clip;
        /// <summary>Seconds played of the current clip.</summary>
        public float Time => _time;
        /// <summary>How much of the body the clips own now (0 = procedural, 1 = clip only).</summary>
        public float Weight => _weight;
        /// <summary>A one-shot clip still running (not counting its fade out).</summary>
        public bool Playing => _clip != null && _target > 0f && (_loop || _time < _clip.Duration);
        public int Serial { get; private set; }

        public DirectClip Load(string name) => Load(name, null);

        internal DirectClip Load(string name, ClipCut cut)
        {
            var holder = transform.Find("Clipes");
            if (holder == null)
            {
                holder = new GameObject("Clipes").transform;
                holder.SetParent(transform, false);
            }

            var clip = DirectClip.Load(name, Skeleton, holder, cut);
            if (clip != null) _owned.Add(clip);
            return clip;
        }

        /// <summary>
        /// Plays <paramref name="clip"/> from <paramref name="start"/> seconds, fading in over <paramref name="fade"/>
        /// seconds (from the procedural pose, or cross-fading from the clip already playing).
        /// </summary>
        public void Play(DirectClip clip, bool loop, float fade = 0.15f, float start = 0f, float speed = 1f)
        {
            if (clip == null) return;
            // A blow repeated right away is the same clip again: it still fades out of its own last pose.
            if (_clip != null && _weight > 0f && (_clip != clip || !loop))
            {
                _from = _clip;
                _fromTime = _time;
                _fromLoop = _loop;
                _fromWeight = 1f;
                _crossRate = fade > 0f ? 1f / fade : 1000f;
            }

            if (_weight <= 0f || Moving == null) _slopePitch = 0f;
            _clip = clip;
            _time = start;
            _loop = loop;
            _speed = speed;
            _target = 1f;
            _fadeRate = fade > 0f ? 1f / fade : 1000f;
            _stepping = false; // the feet step from where they were last drawn
            Serial++;
        }

        /// <summary>Hands the body back to the procedural animator over <paramref name="fade"/> seconds.</summary>
        public void Stop(float fade = 0.15f)
        {
            _target = 0f;
            _fadeRate = fade > 0f ? 1f / fade : 1000f;
        }

        private static bool GroundLevel(Vector3 point, float plane, out float y)
        {
            point.y = plane + 0.6f;
            if (Physics.Raycast(point, Vector3.down, out var hit, 1.2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y >= 0.65f)
            {
                y = hit.point.y;
                return true;
            }
            y = plane;
            return false;
        }

        // Probe the direction of travel independently of the alternating feet. The
        // slight forward bias anticipates a crest while the pitch filter catches up.
        private static float SprintGrade(Transform visual, float plane)
        {
            var forward = Vector3.ProjectOnPlane(visual.forward, Vector3.up).normalized;
            if (!GroundLevel(visual.position + forward * 0.74f, plane, out var ahead) ||
                !GroundLevel(visual.position - forward * 0.36f, plane, out var behind)) return 0f;
            var grade = Mathf.Atan2(ahead - behind, 1.10f) * Mathf.Rad2Deg;
            // Preserve the athlete's forward lean and ignore small ripples in the path.
            var pitch = -Mathf.Sign(grade) * Mathf.Max(0f, Mathf.Abs(grade) - 3f) * 0.85f;
            return Mathf.Clamp(pitch, -10.5f, 12f);
        }

        private const float TrailTail = 0.2f, TrailClearance = 0.05f;
        private float _trailTime;
        private Trail _trailL, _trailR;

        private struct Trail
        {
            public Matrix4x4 Ankle, Toes;
            public bool Valid;
            public float Lift;
        }

        // While a sprint hands the legs back, neither the clip nor the procedural
        // anchor owns the boots. A braking body has already passed its rear foot, so
        // that foot cannot stay pinned: it has to clear the ground as it comes
        // forward instead of being towed along on its toe.
        private void ClearTrailingFeet(float dt)
        {
            if (Body == null || Driver == null || Body.ToesL == null || Body.ToesR == null || dt <= 0f)
            {
                _trailL = _trailR = default;
                return;
            }
            var visual = Body.transform;
            var plane = visual.TransformPoint(Vector3.up * Body.GroundY).y;
            ClearFoot(ref _trailL, Body.LegL, Body.KneeL, Body.AnkleL, Body.ToesL, visual, plane, dt);
            ClearFoot(ref _trailR, Body.LegR, Body.KneeR, Body.AnkleR, Body.ToesR, visual, plane, dt);
        }

        private void ClearFoot(ref Trail trail, Transform thigh, Transform knee, Transform ankle, Transform toes,
            Transform visual, float plane, float dt)
        {
            float gap = float.PositiveInfinity, speed = 0f, behind = 0f;
            foreach (var (bone, local) in Body.Contacts)
            {
                if (bone != ankle && bone != toes) continue;
                var p = bone.TransformPoint(local);
                if (!GroundLevel(p, plane, out var ground) || p.y - ground >= gap) continue;
                gap = p.y - ground;
                // The same piece of sole on both frames, also through a heel-to-toe roll.
                var before = (bone == ankle ? trail.Ankle : trail.Toes).MultiplyPoint3x4(local);
                speed = Vector3.ProjectOnPlane(p - before, Vector3.up).magnitude / dt;
                behind = Vector3.Dot(thigh.position - p, visual.forward);
            }
            // Measured before the lift, so the correction never feeds itself.
            var ankleNow = ankle.localToWorldMatrix;
            var toesNow = toes.localToWorldMatrix;
            float wanted = 0f;
            if (trail.Valid && gap < TrailClearance)
                wanted = (TrailClearance - Mathf.Max(0f, gap)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1.8f, speed))
                    * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.25f, behind));
            trail.Lift = Mathf.Lerp(trail.Lift, wanted, 1f - Mathf.Exp(-30f * dt));
            trail.Ankle = ankleNow;
            trail.Toes = toesNow;
            trail.Valid = true;
            if (trail.Lift < 0.001f) return;
            CharacterAnimator.Reach(thigh, knee, ankle, trail.Lift, Quaternion.identity, Vector3.zero);
            Driver.ApplyLeg(thigh, knee, ankle);
        }

        // Blending two stances a stride apart drags both boots over the ground. Into and
        // out of the heavy attack each foot leaves the spot it stood on, lifts and lands
        // where the other pose wants it, one after the other.
        private struct Foot
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Foot(Transform t) { Position = t.position; Rotation = t.rotation; }
        }

        private Foot _leftFrom, _rightFrom, _leftLast, _rightLast;
        private bool _stepping, _stepOut, _drawn;
        private Vector3 _entryHips;

        /// <summary>On the ground: only there does a foot have a spot to step from. A jump or a dodge takes the feet along.</summary>
        internal bool Grounded = true;

        private bool Walks(DirectClip clip) => Body != null && clip != null && (clip.Steps || clip.PlacesFeet || clip == Stand?.Clip);

        private void StepFeet(Foot left, Foot right, float progress, bool settling)
        {
            if (settling && AtRest && RightLeads)
            {
                _arcR = StepFoot(Body.LegR, Body.KneeR, Body.AnkleR, _rightFrom, right, progress / 0.62f);
                _arcL = StepFoot(Body.LegL, Body.KneeL, Body.AnkleL, _leftFrom, left, (progress - 0.5f) / 0.5f);
                return;
            }

            _arcL = StepFoot(Body.LegL, Body.KneeL, Body.AnkleL, _leftFrom, left, settling ? progress / 0.62f : (progress - 0.2f) / 0.8f);
            _arcR = StepFoot(Body.LegR, Body.KneeR, Body.AnkleR, _rightFrom, right, settling ? (progress - 0.5f) / 0.5f : progress / 0.85f);
        }

        /// <summary>How high each foot is in its step between two stances this frame, on top of what the poses ask: the ground does not take it back.</summary>
        private float _arcL, _arcR;

        private float StepFoot(Transform thigh, Transform knee, Transform ankle, Foot from, Foot to, float progress)
        {
            var s = Mathf.SmoothStep(0f, 1f, progress);
            var position = Vector3.Lerp(from.Position, to.Position, s);
            var stride = Vector3.ProjectOnPlane(to.Position - from.Position, Vector3.up).magnitude;
            var arc = 4f * s * (1f - s) * 0.07f * Mathf.Clamp01(stride / 0.25f);
            position.y += arc;
            var rotation = Quaternion.Slerp(from.Rotation, to.Rotation, s);
            CharacterAnimator.Reach(thigh, knee, ankle, 0f, rotation * Quaternion.Inverse(ankle.rotation), position - ankle.position);
            Driver.ApplyLeg(thigh, knee, ankle);
            return arc;
        }

        private void OnDestroy()
        {
            foreach (var clip in _owned) clip.Dispose();
        }

        /// <summary>
        /// The other hand's turn at a clip: the same one seen in a mirror, over whatever he does, from the hips up. The feet stay
        /// where they are, and so does the arm that had the first turn.
        /// </summary>
        internal DirectClip Twin;
        /// <summary>The second of that clip, and how much of the hips and the chest, and of the left arm, it has.</summary>
        internal float TwinTime, TwinChest, TwinArm;
        /// <summary>How far that shoulder comes forward, on top of the clip, for a hand that goes across.</summary>
        internal float TwinReach;
        private const float ShoulderForward = 22f, ChestBends = 8f, ChestTurns = 8f;
        /// <summary>0..1: the right arm makes room for the blade that passes it. Degrees the arm opens and the sword leans out.</summary>
        internal float TwinRoom;
        private const float RoomArm = 20f, RoomBlade = 14f;
        private int _shoulder = -1, _hand, _back, _over, _neck, _other = -1, _otherHand;
        private ClipMirror _mirror;
        /// <summary>LowStance as the twin sees it: leaving the ground in the middle of it stands him up in no time.</summary>
        private float _twinLow;

        private void PlayTwin()
        {
            var plays = Skeleton != null && Twin != null && (TwinChest > 0f || TwinArm > 0f || TwinRoom > 0f);
            _twinLow = plays ? Mathf.MoveTowards(_twinLow, LowStance, UnityEngine.Time.deltaTime * 4f) : LowStance;
            if (!plays) return;
            _mirror ??= new ClipMirror(Skeleton);
            if (Driver != null) Driver.KeepJoints();
            if (_lowerBody == null || _lowerBody.Length != Skeleton.Bones.Count) MapLegs();
            var stands = Body != null && Driver != null;
            Foot left = stands ? new Foot(Body.AnkleL) : default, right = stands ? new Foot(Body.AnkleR) : default;
            var pose = _mirror.Sample(Twin, TwinTime);
            for (var i = 0; i < pose.Length; i++)
            {
                // Crouched, the hips and the legs keep the stance, as they do under every clip.
                var share = i == Skeleton.Hips ? stands ? TwinChest * (1f - _twinLow) : 0f :
                    _armSide[i] < 0 ? TwinArm : _armSide[i] > 0 || _lowerBody[i] >= 1f ? 0f : TwinChest * (1f - _twinLow * _lowerBody[i]);
                if (share > 0f) Skeleton.Bones[i].localRotation = Quaternion.Slerp(Skeleton.Bones[i].localRotation, pose[i], share);
            }

            // The blows he takes meanwhile still shake him.
            if (TwinChest > 0f) Impacts?.OnClip(Skeleton, TwinChest);
            if (TwinReach > 0f && TwinArm > 0f)
            {
                if (_shoulder < 0) (_shoulder, _hand, _back, _over, _neck) = (Skeleton.IndexOf("LeftShoulder"), Skeleton.IndexOf("LeftHand"), Skeleton.IndexOf("Spine"), Skeleton.IndexOf("Spine1"), Skeleton.IndexOf("Neck"));
                var bones = Skeleton.Bones;
                var held = bones[_hand].rotation;
                if (Body != null)
                {
                    // He leans over the hilt.
                    var lean = TwinReach * TwinArm;
                    bones[_over].rotation = Quaternion.AngleAxis(ChestTurns * lean, Body.transform.up) * Quaternion.AngleAxis(ChestBends * lean, Body.transform.right) * bones[_over].rotation;
                }

                bones[_shoulder].rotation = Quaternion.AngleAxis(ShoulderForward * TwinReach * TwinArm, bones[_neck].position - bones[_back].position) * bones[_shoulder].rotation;
                bones[_hand].rotation = held;
            }

            if (TwinRoom > 0f && Body != null)
            {
                // The other sword swings aside with its arm, and leans the same way.
                if (_other < 0) (_other, _otherHand) = (Skeleton.IndexOf("RightArm"), Skeleton.IndexOf("RightHand"));
                var bones = Skeleton.Bones;
                var front = Body.transform.forward;
                var held = bones[_otherHand].rotation;
                bones[_other].rotation = Quaternion.AngleAxis(RoomArm * TwinRoom, front) * bones[_other].rotation;
                bones[_otherHand].rotation = Quaternion.AngleAxis(-RoomBlade * TwinRoom, front) * held;
            }

            if (Driver == null) return;
            Driver.FollowBones();
            if (!stands || TwinChest <= 0f || _twinLow >= 1f) return;
            Plant(Body.LegL, Body.KneeL, Body.AnkleL, left);
            Plant(Body.LegR, Body.KneeR, Body.AnkleR, right);
        }

        /// <summary>Under hips that turned, a foot stays on its spot.</summary>
        private void Plant(Transform thigh, Transform knee, Transform ankle, Foot foot)
        {
            CharacterAnimator.Reach(thigh, knee, ankle, 0f, foot.Rotation * Quaternion.Inverse(ankle.rotation), foot.Position - ankle.position);
            Driver.ApplyLeg(thigh, knee, ankle);
        }

        private void LateUpdate()
        {
            PlayClip();
            LoosenArms();
            PlayTwin();
        }

        private void PlayClip()
        {
            if (Skeleton == null) return;
            var dt = UnityEngine.Time.deltaTime;
            if (_clip != null)
            {
                _time += dt * _speed;
                // A one-shot that reached its end holds its last frame while it fades out.
                if (!_loop && _time >= _clip.Duration && _target > 0f) _target = 0f;
            }

            _weight = Mathf.MoveTowards(_weight, _target, _fadeRate * dt);
            bool releasing = _target <= 0f && Grounded && Moving is { Runs: true };
            if (releasing) _trailTime = TrailTail;
            else if (_target > 0f) _trailTime = 0f;
            else _trailTime = Mathf.Max(0f, _trailTime - dt);
            if (_trailTime <= 0f) _trailL = _trailR = default;
            if (_weight <= 0f && _target <= 0f)
            {
                _stepping = _drawn = _standing = false;
                _hipsRise = 0f;
                ForgetGround();
                if (_trailTime > 0f) ClearTrailingFeet(dt);
                _clip = null;
                _from = null;
                return;
            }

            var bones = Skeleton.Bones;
            var n = bones.Count;
            if (_pose == null || _pose.Length != n)
            {
                _pose = new Quaternion[n];
                _fromPose = new Quaternion[n];
                _procedural = new Quaternion[n];
            }

            for (var i = 0; i < n; i++) _procedural[i] = bones[i].localRotation;
            var hipsBone = bones[Skeleton.Hips];
            var proceduralHips = hipsBone.localPosition;

            // The joints still hold the procedural pose here.
            var standL = Body != null ? new Foot(Body.AnkleL) : default;
            var standR = Body != null ? new Foot(Body.AnkleR) : default;
            var crossing = _from != null;
            var leaving = _target <= 0f;
            var steps = Grounded && Driver != null && LowStance <= 0f && (Walks(_clip) || crossing && Walks(_from)) && !OnStep && !(_flows && crossing && FromStep);
            if (steps && (!_stepping || _stepOut != leaving))
            {
                _leftFrom = _drawn ? _leftLast : standL;
                _rightFrom = _drawn ? _rightLast : standR;
                _stepOut = leaving;
            }
            _stepping = steps;
            var stands = steps && Body.ToesL != null && Body.ToesR != null && (Stands(_clip) || Stands(_from));
            if (!stands) _standing = false;

            System.Array.Copy(_procedural, _pose, n);
            _clip.Sample(_time, _loop, _pose, out var hips);
            if (_from != null)
            {
                // Two gaits cross on the same foot.
                var before = Of(_from);
                if (before != null && Moving != null) _fromTime = Mathf.Repeat(StepPhase + before.Strike, 1f) * _from.Duration;
                else _fromTime += dt;
                _fromWeight = Mathf.MoveTowards(_fromWeight, 0f, _crossRate * dt);
                if (_fromWeight <= 0f) _from = null;
                else
                {
                    System.Array.Copy(_procedural, _fromPose, n);
                    _from.Sample(_fromTime, _fromLoop, _fromPose, out var fromHips);
                    for (var i = 0; i < n; i++) _pose[i] = Quaternion.Slerp(_pose[i], _fromPose[i], _fromWeight);
                    hips = Vector3.Lerp(hips, fromHips, _fromWeight);
                }
            }

            HoldShield();
            KeepGesture();
            var w = Mathf.SmoothStep(0f, 1f, _weight);
            var entering = steps && !leaving && (_from != null || _weight < 1f);
            if (entering)
            {
                // Where the clip itself puts the feet.
                if (_from != null) _clip.Sample(_time, _loop, _fromPose, out _entryHips);
                for (var i = 0; i < n; i++) bones[i].localRotation = _from != null ? _fromPose[i] : _pose[i];
                hipsBone.localPosition = _from != null ? _entryHips : hips;
                Driver.FollowBones();
                standL = new Foot(Body.AnkleL);
                standR = new Foot(Body.AnkleR);
                if (stands && Stands(_clip)) _hipsRise = StandOn(ref standL, ref standR, dt);
            }
            if (LowStance > 0f && (_lowerBody == null || _lowerBody.Length != n)) MapLegs();
            for (var i = 0; i < n; i++)
            {
                float blend = LowStance <= 0f ? w : w * (1f - LowStance * Mathf.Max(_lowerBody[i],
                    _armSide[i] < 0 ? LowArmL : _armSide[i] > 0 ? LowArmR : 0f));
                bones[i].localRotation = blend >= 1f ? _pose[i] : Quaternion.Slerp(_procedural[i], _pose[i], blend);
            }
            var rootWeight = w * (1f - LowStance);
            hipsBone.localPosition = rootWeight >= 1f ? hips : Vector3.Lerp(proceduralHips, hips, rootWeight);

            Impacts?.OnClip(Skeleton, w);
            if (Driver != null) Driver.FollowBones();
            if (stands)
            {
                var held = !entering && !leaving;
                if (held)
                {
                    standL = new Foot(Body.AnkleL);
                    standR = new Foot(Body.AnkleR);
                    _hipsRise = StandOn(ref standL, ref standR, dt);
                }

                hipsBone.position += Vector3.up * (_hipsRise * Standing() * w);
                Driver.FollowBones();
                if (held)
                {
                    Plant(Body.LegL, Body.KneeL, Body.AnkleL, standL);
                    Plant(Body.LegR, Body.KneeR, Body.AnkleR, standR);
                }
            }
            else if (_hipsRise != 0f)
            {
                // A jump out of it takes the hips from where they were.
                _hipsRise = Mathf.Abs(_hipsRise) < 0.0005f ? 0f : _hipsRise * Mathf.Exp(-14f * dt);
                hipsBone.position += Vector3.up * (_hipsRise * Standing() * w);
                if (Driver != null) Driver.FollowBones();
            }
            _arcL = _arcR = 0f;
            if (entering || steps && leaving)
                StepFeet(standL, standR, leaving ? 1f - _weight : _from != null ? 1f - _fromWeight : _weight, leaving);
            if (Body != null)
            {
                _leftLast = new Foot(Body.AnkleL);
                _rightLast = new Foot(Body.AnkleR);
                _drawn = true;
            }
            var carried = AtRest ? Stand : Moving;
            if (carried == null || Body == null || Driver == null) return;
            Ground(carried, rootWeight, dt);
            if (releasing) ClearTrailingFeet(dt);
        }
    }
}
