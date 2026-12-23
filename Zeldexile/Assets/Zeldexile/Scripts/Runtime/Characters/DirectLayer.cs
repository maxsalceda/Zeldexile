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
    public sealed class DirectLayer : MonoBehaviour
    {
        public HeroSkeleton Skeleton;
        public SkinnedRigDriver Driver;
        public CharacterRig GroundRig;
        /// <summary>The rig whose feet step into and out of the heavy attack.</summary>
        public CharacterRig Body;
        public void SetLoopRate(float rate)
        {
            if (_loop) _speed = rate;
        }

        private DirectClip _clip;
        private float _time;
        private float _strideTime;
        private float _slopeLift;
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
        private float[] _lowerBody;
        private int[] _armSide;

        private void HoldShield()
        {
            if (ShieldGrip <= 0f) return;
            if (_shieldFingers == null)
            {
                var fingers = new List<int>();
                for (var i = 0; i < Skeleton.Names.Count; i++)
                    if (Skeleton.Names[i].StartsWith("LeftHand") && Skeleton.Names[i] != "LeftHand") fingers.Add(i);
                _shieldFingers = fingers.ToArray();
            }

            var grip = Mathf.SmoothStep(0f, 1f, ShieldGrip);
            foreach (var i in _shieldFingers) _pose[i] = Quaternion.Slerp(_pose[i], _procedural[i], grip);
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

            if (_weight <= 0f || clip != _clip) _slopeLift = _slopePitch = 0f;
            _clip = clip;
            _strideTime = _time = start;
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

        private Vector3 _drift, _driftVelocity;
        private Transform _support, _deck;
        private Matrix4x4 _lastAnkle, _lastToes, _lastDeck;

        // A full-weight sprint drives the mesh after procedural IK. Translate
        // both roots together, preserving the authored knee and arm rotations.
        // Compare the same material patch across a heel-to-toe transfer.
        private Vector3 AnchorSprint(CharacterRig rig, Vector3 delta, float plane, float lift, float w, float dt)
        {
            float gap = float.PositiveInfinity;
            Vector3 patch = default;
            Transform foot = null, toe = null, deck = null;
            var previous = Vector3.zero;
            foreach (var (bone, local) in rig.Contacts)
            {
                if (bone == rig.KneeL || bone == rig.KneeR) continue;
                var p = bone.TransformPoint(local) + delta;
                if (!Physics.Raycast(new Vector3(p.x, plane + 0.6f, p.z), Vector3.down, out var hit,
                    1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.65f) continue;
                float h = p.y - hit.point.y;
                if (h >= gap) continue;
                gap = h;
                patch = p;
                bool left = bone == rig.AnkleL || bone == rig.ToesL;
                foot = left ? rig.AnkleL : rig.AnkleR;
                toe = left ? rig.ToesL : rig.ToesR;
                previous = (bone == foot ? _lastAnkle : _lastToes).MultiplyPoint3x4(local);
                deck = hit.transform;
            }

            // Use the closest patch to the actual surface, even when a toe
            // is higher in world space than the other foot on a lower tread.
            var surface = foot == null ? 0f : Mathf.Clamp(lift - gap, -0.24f, 0.26f);
            _slopeLift = Mathf.Lerp(_slopeLift, surface, 1f - Mathf.Exp(-42f * dt));
            _slopeLift = Mathf.Clamp(_slopeLift, surface - 0.006f, surface + 0.025f);
            delta.y += w * _slopeLift;
            gap += w * _slopeLift;
            if (gap < 0.014f && foot != null && w > 0.22f)
            {
                if (foot == _support)
                {
                    if (_deck == deck) previous = deck.TransformPoint(_lastDeck.MultiplyPoint3x4(previous));
                    var correction = Vector3.ProjectOnPlane(previous - patch, Vector3.up);
                    _drift = Vector3.ClampMagnitude(correction, 0.088f);
                }
                _driftVelocity = Vector3.zero;
                _support = foot;
                _deck = deck;
                _lastDeck = deck.worldToLocalMatrix;
                var move = Matrix4x4.Translate(delta + _drift);
                _lastAnkle = move * foot.localToWorldMatrix;
                _lastToes = toe != null ? move * toe.localToWorldMatrix : _lastAnkle;
            }
            else
            {
                _support = null;
                _drift = Vector3.SmoothDamp(_drift, Vector3.zero, ref _driftVelocity, 0.043f, 3f, dt);
            }
            return delta + _drift * Mathf.SmoothStep(0f, 1f, w / 0.22f);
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
            if (GroundRig == null || Driver == null || GroundRig.ToesL == null || GroundRig.ToesR == null || dt <= 0f)
            {
                _trailL = _trailR = default;
                return;
            }
            var visual = GroundRig.transform;
            var plane = visual.TransformPoint(Vector3.up * GroundRig.GroundY).y;
            ClearFoot(ref _trailL, GroundRig.LegL, GroundRig.KneeL, GroundRig.AnkleL, GroundRig.ToesL, visual, plane, dt);
            ClearFoot(ref _trailR, GroundRig.LegR, GroundRig.KneeR, GroundRig.AnkleR, GroundRig.ToesR, visual, plane, dt);
        }

        private void ClearFoot(ref Trail trail, Transform thigh, Transform knee, Transform ankle, Transform toes,
            Transform visual, float plane, float dt)
        {
            float gap = float.PositiveInfinity, speed = 0f, behind = 0f;
            foreach (var (bone, local) in GroundRig.Contacts)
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

        private bool Steps(DirectClip clip) => Body != null && clip != null && clip == Body.HeavyAttack;

        private void StepFeet(Foot left, Foot right, float progress, bool settling)
        {
            StepFoot(Body.LegL, Body.KneeL, Body.AnkleL, _leftFrom, left, settling ? progress / 0.62f : (progress - 0.2f) / 0.8f);
            StepFoot(Body.LegR, Body.KneeR, Body.AnkleR, _rightFrom, right, settling ? (progress - 0.5f) / 0.5f : progress / 0.85f);
        }

        private void StepFoot(Transform thigh, Transform knee, Transform ankle, Foot from, Foot to, float progress)
        {
            var s = Mathf.SmoothStep(0f, 1f, progress);
            var position = Vector3.Lerp(from.Position, to.Position, s);
            var stride = Vector3.ProjectOnPlane(to.Position - from.Position, Vector3.up).magnitude;
            position.y += 4f * s * (1f - s) * 0.07f * Mathf.Clamp01(stride / 0.25f);
            var rotation = Quaternion.Slerp(from.Rotation, to.Rotation, s);
            CharacterAnimator.Reach(thigh, knee, ankle, 0f, rotation * Quaternion.Inverse(ankle.rotation), position - ankle.position);
            Driver.ApplyLeg(thigh, knee, ankle);
        }

        private void OnDestroy()
        {
            foreach (var clip in _owned) clip.Dispose();
        }

        private void LateUpdate()
        {
            if (Skeleton == null) return;
            var dt = UnityEngine.Time.deltaTime;
            if (GroundRig == null || _clip != GroundRig.Sprint)
            {
                _support = null;
                _drift = _driftVelocity = Vector3.zero;
            }
            if (_clip != null)
            {
                if (_loop && GroundRig != null && _clip == GroundRig.Sprint)
                {
                    // Equal distances advance equal strides. Spend slightly longer in
                    // flight to let the supporting foot travel back at ground speed.
                    _strideTime = Mathf.Repeat(_strideTime + dt * _speed, _clip.Duration);
                    var phase = _strideTime / _clip.Duration;
                    var angle = (phase + 0.018f) * (4f * Mathf.PI);
                    _time = _strideTime + _clip.Duration * 0.012f * Mathf.Sin(angle);
                }
                else _time += dt * _speed;
                // A one-shot that reached its end holds its last frame while it fades out.
                if (!_loop && _time >= _clip.Duration && _target > 0f) _target = 0f;
            }

            _weight = Mathf.MoveTowards(_weight, _target, _fadeRate * dt);
            bool releasing = _target <= 0f && GroundRig != null && _clip == GroundRig.Sprint;
            if (releasing) _trailTime = TrailTail;
            else if (_target > 0f) _trailTime = 0f;
            else _trailTime = Mathf.Max(0f, _trailTime - dt);
            if (_trailTime <= 0f) _trailL = _trailR = default;
            if (_weight <= 0f && _target <= 0f)
            {
                _stepping = _drawn = false;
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
            var steps = Grounded && Driver != null && LowStance <= 0f && (Steps(_clip) || crossing && Steps(_from));
            if (steps && (!_stepping || _stepOut != leaving))
            {
                _leftFrom = _drawn ? _leftLast : standL;
                _rightFrom = _drawn ? _rightLast : standR;
                _stepOut = leaving;
            }
            _stepping = steps;

            System.Array.Copy(_procedural, _pose, n);
            _clip.Sample(_time, _loop, _pose, out var hips);
            if (_from != null)
            {
                _fromTime += dt;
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
            if (entering || steps && leaving)
                StepFeet(standL, standR, leaving ? 1f - _weight : _from != null ? 1f - _fromWeight : _weight, leaving);
            if (Body != null)
            {
                _leftLast = new Foot(Body.AnkleL);
                _rightLast = new Foot(Body.AnkleR);
                _drawn = true;
            }
            if (GroundRig != null && _clip == GroundRig.Sprint && Driver != null)
            {
                w = rootWeight;
                // The retargeted sprint has a raised root. Remove the excess height while
                // retaining the airborne beat and all authored joint rotations.
                float height = GroundRig.LowestContactHeight();
                var stepAngle = _time / _clip.Duration * 4f * Mathf.PI;
                // Let the foot lift as the forefoot pushes off. A small fore-aft
                // excursion cancels residual support drift after retargeting.
                float push = Mathf.SmoothStep(0f, 1f, -Mathf.Cos(stepAngle - 0.2f));
                float lift = Mathf.Max(0.043f * push, height - 0.025f);
                var travel = -0.047f * Mathf.Sin(stepAngle - 0.08f) + 0.011f * Mathf.Sin(2f * stepAngle - 0.28f);
                var visual = GroundRig.transform;
                var plane = visual.TransformPoint(Vector3.up * GroundRig.GroundY).y;
                var delta = visual.TransformVector(new Vector3(0f, lift - height, travel) * w);
                // CharacterAnimator.Lean supplies a fresh visual rotation each frame.
                // Rotate both hierarchies about the hips, leaving bone locals intact.
                _slopePitch = Mathf.Lerp(_slopePitch, SprintGrade(visual, plane), 1f - Mathf.Exp(-16f * dt));
                if (Mathf.Abs(_slopePitch) > 0.01f)
                {
                    var pivot = hipsBone.position;
                    var side = Vector3.Cross(Vector3.up, visual.forward).normalized;
                    visual.rotation = Quaternion.AngleAxis(_slopePitch * w, side) * visual.rotation;
                    delta += pivot - hipsBone.position;
                }
                delta = AnchorSprint(GroundRig, delta, plane, lift, w, dt);
                hipsBone.position += delta;
                GroundRig.Hips.position += delta;
                if (releasing) ClearTrailingFeet(dt);
            }
        }
    }
}
