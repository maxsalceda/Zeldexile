using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// A recorded loop that carries the hero over the ground: a walk, a jog, a run. How fast it goes, where its floor is
    /// and when the left foot lands are measured once on the body that plays it, so any clip and any pair of legs fit.
    /// </summary>
    internal sealed class Gait
    {
        internal readonly DirectClip Clip;
        /// <summary>Both feet leave the ground, and the body leans into a slope.</summary>
        internal readonly bool Runs;
        /// <summary>How much of a pace other than the recorded one is a quicker step; the rest is a longer one.</summary>
        internal readonly float Quicker;

        /// <summary>Speed (m/s) at which the clip plays as recorded.</summary>
        internal float Speed;
        /// <summary>Where the clip has its ground, in metres over the hero's.</summary>
        internal float Floor;
        /// <summary>The share of the loop at which the left foot lands.</summary>
        internal float Strike;
        internal bool Measured;

        internal Gait(DirectClip clip, bool runs, float quicker)
        {
            Clip = clip;
            Runs = runs;
            Quicker = quicker;
        }
    }

    /// <summary>
    /// The gaits, bone for bone, over the shared stride and in step with it. The clips were recorded on a level floor at one
    /// pace; here the stride grows and shrinks with the speed, each foot finds its own piece of ground and the one that
    /// carries the weight stays where it landed.
    /// </summary>
    public sealed partial class DirectLayer
    {
        /// <summary>The hero's own walk (<see cref="HeroBearing.WalkClip"/>), or null; the jog of a full stick; the run button.</summary>
        internal Gait Walk, Jog, Run;

        /// <summary>The hero's own way of standing (<see cref="HeroBearing.StandClip"/>), or null. It finds the ground like a gait, but both feet carry and stay.</summary>
        internal Gait Stand;

        /// <summary>That stance is on the bones, coming or going.</summary>
        internal bool AtRest => Stand != null && _clip == Stand.Clip;

        /// <summary>On the way out of it: the feet belong to the ground again.</summary>
        internal bool LeavesRest => AtRest && _target <= 0f && _weight > 0f;

        /// <summary>Which foot sets off first out of that stance: in a turn the one on the outside, round the other.</summary>
        internal bool RightLeads;

        /// <summary>The gait on the bones, coming or going.</summary>
        internal Gait Moving => OnStep ? Walk : Of(_clip);

        private Gait Of(DirectClip clip) =>
            clip == null ? null : Walk?.Clip == clip ? Walk : Jog?.Clip == clip ? Jog : Run?.Clip == clip ? Run : null;

        /// <summary>0..1: he runs, and the thighs come up beside the hilts at each step.</summary>
        internal float HighKnees => Moving != null && Moving.Runs ? Weight : 0f;

        /// <summary>A clip that is an act of its own (a blow, the draw, the sprint), not a walk or a jog that any gesture may interrupt.</summary>
        internal bool Acting => Playing && !AtRest && (Moving == null || Moving == Run);

        /// <summary>0..1: the right arm and the head follow the procedural body, for a hand that shades the eyes from the rain.</summary>
        internal float Gesture;

        /// <summary>The share of the stride gone since the left foot landed.</summary>
        internal float StepPhase => Moving == null ? 0f : OnStep ? Mathf.Repeat(_step.Phase(_time) - Walk.Strike, 1f) : Mathf.Repeat(_time / _clip.Duration - Moving.Strike, 1f);

        private const float Carries = 0.012f, Hold = 0.09f, Clears = 0.045f;
        // The sole of the clip is not the boot's: up to here over its lowest point it is still on the ground.
        private const float Sole = 0.026f, Follow = 22f;
        private float _stretch = 1f, _tempo = 1f, _drop, _raised, _going;
        private readonly Planted _footL = new Planted(), _footR = new Planted();
        private bool _stands;
        /// <summary>Taken up at once: nothing to ease from. And on no ground but the plane the hero stands on.</summary>
        private bool _fresh, _ownFloor;

        private sealed class Planted
        {
            /// <summary>Where the sole touched last frame, in the space of what it stood on.</summary>
            public Transform Deck, Bone;
            public Vector3 Local, OnDeck;
            /// <summary>Where the ball of the foot was then.</summary>
            public Vector3 Ball;
            public Vector3 Held, Speed;
            public Quaternion Tilt = Quaternion.identity;

            // This frame: the ankle in the clip's pose, and where it goes.
            public Transform Ankle, Toes;
            public Vector3 At, Target;
            public Quaternion Facing;
            public float Low, Ground;
            /// <summary>How far ahead of the hip the foot is, and 0..1: coming forward through the air, not carrying.</summary>
            public float Reach = float.NaN, Swing;
            /// <summary>0..1: how much of its clearance the foot keeps; it gives it back on the way down to the landing.</summary>
            public float Lift;
            /// <summary>0..1: how little the body rests on it. In a walk it is the lift; a step of the hero's own says itself which foot is on its way.</summary>
            public float Away;

            public void Clear()
            {
                Deck = Bone = null;
                Held = Speed = Vector3.zero;
                Tilt = Quaternion.identity;
                Reach = float.NaN;
                Swing = Lift = Away = 0f;
            }
        }

        /// <summary>Sets off in <paramref name="gait"/>, <paramref name="phase"/> of a stride after the left foot landed.</summary>
        internal void Go(Gait gait, float fade, float phase)
        {
            Measure(gait);
            if (_weight <= 0f || Moving == null)
            {
                // Out of his own stance the hips are already where the ground put them.
                var (drop, raised) = AtRest ? (_drop, _raised) : (0f, 0f);
                ForgetGround();
                (_drop, _raised) = (drop, raised);
                _stretch = 1f;
            }

            _pacesAnew = OnStep;
            _stepFrom = OnStep ? _step : null;
            Play(gait.Clip, true, fade, Mathf.Repeat(phase + gait.Strike, 1f) * gait.Clip.Duration);
        }

        /// <summary>Settles into the hero's own stance: the feet step there one after the other while the rest of the body follows.</summary>
        internal void Settle(float fade)
        {
            if (Stand == null || AtRest && _target > 0f) return;
            // Taken up again on its way out, it goes on from where it was.
            if (AtRest)
            {
                _target = 1f;
                _fadeRate = 1f / fade;
                return;
            }

            ForgetGround();
            _stretch = 1f;
            _flows = false;
            Play(Stand.Clip, true, fade);
        }

        /// <summary>
        /// Already in the hero's own stance, from its first frame: who poses for a picture (<see cref="CharacterAnimator.Posed"/>)
        /// starts the same way every time. High over the valley there is nothing under the feet, so they keep to their own plane.
        /// </summary>
        internal void Pose()
        {
            if (Stand == null) return;
            ForgetGround();
            _stretch = 1f;
            Play(Stand.Clip, true, 0f);
            _from = null;
            _weight = 1f;
            _fresh = _ownFloor = true;
        }

        internal void SetPace(float speed)
        {
            var gait = Moving;
            if (gait == null) return;
            _going = speed;
            var pace = Mathf.Max(0f, speed) / gait.Speed;
            // Nobody's steps are all of one length: a quicker one is as much shorter, and the ground covered is the same.
            _tempo = Limbs != null ? Limbs.Tempo : 1f;
            _speed = Mathf.Pow(pace, gait.Quicker) * _tempo;
            // Out of a step of the hero's own the stride already has its length.
            _stretch = Mathf.Lerp(_stretch, Mathf.Pow(Mathf.Max(0.05f, pace), 1f - gait.Quicker), _pacesAnew ? 1f : 1f - Mathf.Exp(-14f * UnityEngine.Time.deltaTime));
            _pacesAnew = false;
        }

        private const int Samples = 60;

        /// <summary>Plays the loop once, unseen, on the hero's own bones.</summary>
        private void Measure(Gait gait)
        {
            if (gait.Measured) return;
            gait.Measured = true;
            gait.Speed = 1f;
            if (Body == null || Driver == null) return;
            var bones = Skeleton.Bones;
            var hips = bones[Skeleton.Hips];
            var (rest, place) = (new Quaternion[bones.Count], hips.localPosition);
            for (var i = 0; i < rest.Length; i++) rest[i] = bones[i].localRotation;
            var pose = (Quaternion[])rest.Clone();
            var feet = Body.Contacts.FindAll(c => c.bone == Body.AnkleL || c.bone == Body.ToesL || c.bone == Body.AnkleR || c.bone == Body.ToesR);
            var path = new Vector3[Samples, feet.Count];
            var visual = Body.transform;
            var lowest = new float[Samples];
            for (var s = 0; s < Samples; s++)
            {
                lowest[s] = float.PositiveInfinity;
                gait.Clip.Sample(gait.Clip.Duration * s / Samples, true, pose, out var at);
                for (var i = 0; i < pose.Length; i++) bones[i].localRotation = pose[i];
                hips.localPosition = at;
                Driver.FollowBones();
                for (var c = 0; c < feet.Count; c++)
                {
                    path[s, c] = visual.InverseTransformPoint(feet[c].bone.TransformPoint(feet[c].local)) - Vector3.up * Body.GroundY;
                    lowest[s] = Mathf.Min(lowest[s], path[s, c].y);
                }
            }

            for (var i = 0; i < rest.Length; i++) bones[i].localRotation = rest[i];
            hips.localPosition = place;
            Driver.FollowBones();

            // Neither the tip of a boot longer than the recorded shoe, which dips as it pushes off, nor the flight of a run.
            System.Array.Sort(lowest);
            var floor = gait.Floor = lowest[(int)(Samples * (gait.Runs ? 0.3f : 0.45f))];
            var speeds = new List<float>();
            var down = new bool[Samples];
            for (var s = 0; s < Samples; s++)
                for (var c = 0; c < feet.Count; c++)
                {
                    var next = path[(s + 1) % Samples, c];
                    if (path[s, c].y > floor + Sole) continue;
                    if (feet[c].bone == Body.AnkleL || feet[c].bone == Body.ToesL) down[s] = true;
                    if (next.y <= floor + Sole) speeds.Add((path[s, c].z - next.z) * Samples / gait.Clip.Duration);
                }

            if (speeds.Count > 0)
            {
                speeds.Sort();
                gait.Speed = Mathf.Max(0.2f, speeds[speeds.Count / 2]);
            }

            // The landing that begins the longest support: a toe may brush the ground on its way through.
            var longest = 0;
            for (var s = 0; s < Samples; s++)
            {
                if (!down[s] || down[(s + Samples - 1) % Samples]) continue;
                var n = 0;
                while (n < Samples && down[(s + n) % Samples]) n++;
                if (n <= longest) continue;
                longest = n;
                gait.Strike = (float)s / Samples;
            }
        }

        private void KeepGesture()
        {
            if (Gesture <= 0f || !AtRest && (Moving == null || Moving == Run)) return;
            if (_armSide == null || _armSide.Length != _pose.Length) MapLegs();
            for (var i = 0; i < _pose.Length; i++)
            {
                var bone = Skeleton.Names[i];
                if (_armSide[i] > 0 || bone == "RightShoulder" || bone == "Neck" || bone == "Head")
                    _pose[i] = Quaternion.Slerp(_pose[i], _procedural[i], Gesture);
            }
        }

        private void ForgetGround()
        {
            _footL.Clear();
            _footR.Clear();
            _drop = _raised = 0f;
        }

        private void Ground(Gait gait, float w, float dt)
        {
            if (w <= 0f || Body.ToesL == null || Body.ToesR == null) return;
            var hips = Skeleton.Bones[Skeleton.Hips];
            if (!Grounded)
            {
                // A jump or a dodge takes the body from where it was.
                hips.position += Vector3.up * (_raised * w);
                Body.Hips.position = hips.position;
                _footL.Clear();
                _footR.Clear();
                return;
            }

            var visual = Body.transform;
            var plane = visual.TransformPoint(Vector3.up * Body.GroundY).y;
            var ahead = Vector3.ProjectOnPlane(visual.forward, Vector3.up).normalized;
            _stands = gait == Stand;
            Look(_footL, Body.LegL, Body.AnkleL, Body.ToesL, ahead, plane, w, dt);
            Look(_footR, Body.LegR, Body.AnkleR, Body.ToesR, ahead, plane, w, dt);

            // The lower foot is on the ground unless the clip has both in the air. While the clip comes in it never pulls down
            // more than its share, but a sole under the ground comes up at once.
            // A toe that grazes the floor as it comes through is not a support: it clears it.
            // Neither is one that steps from one stance to the other, though the second foot swings already.
            // Nor, in a step of the hero's own, the one the step says is on its way.
            var low = Mathf.Min(_footL.Low - _arcL + Clears * _footL.Away, _footR.Low - _arcR + Clears * _footR.Away);
            var flight = gait.Runs ? Mathf.Max(0f, low - plane - gait.Floor - Sole) : 0f;
            var rise = plane + flight - low;
            if (rise < 0f) rise *= w;
            _drop = Mathf.Lerp(_drop, Mathf.Min(_footL.Ground, _footR.Ground), 1f - Mathf.Exp(-14f * dt));
            // Setting off, the first foot comes through clear before the clip has the whole body.
            var clear = Mathf.SmoothStep(0f, 1f, w / 0.35f);
            _footL.Target.y += rise + _footL.Ground * w + Clearance(_footL.Low + rise - plane, _footL.Lift * clear);
            _footR.Target.y += rise + _footR.Ground * w + Clearance(_footR.Low + rise - plane, _footR.Lift * clear);
            // The soles are exact; the hips follow them without their corners.
            var raise = rise + _drop * w;
            raise -= Mathf.Max(Short(_footL, low, Body.LegL, Body.KneeL, raise), Short(_footR, low, Body.LegR, Body.KneeR, raise)) * w;
            _raised = _fresh ? raise : Mathf.Lerp(_raised, raise, 1f - Mathf.Exp(-Follow * dt));
            _fresh = false;

            Settle(_footL, plane, w, dt);
            Settle(_footR, plane, w, dt);

            var place = hips.position + Vector3.up * _raised;
            if (gait.Runs)
            {
                // The whole body leans with the slope, about the hips; the feet already know where they go.
                _slopePitch = Mathf.Lerp(_slopePitch, SprintGrade(visual, plane), 1f - Mathf.Exp(-16f * dt));
                if (Mathf.Abs(_slopePitch) > 0.01f)
                    visual.rotation = Quaternion.AngleAxis(_slopePitch * w, Vector3.Cross(Vector3.up, ahead)) * visual.rotation;
            }

            var delta = place - hips.position;
            hips.position += delta;
            Body.Hips.position = hips.position;
            Step(_footL, Body.LegL, Body.KneeL, gait.Runs);
            Step(_footR, Body.LegR, Body.KneeR, gait.Runs);
        }

        private void Look(Planted foot, Transform thigh, Transform ankle, Transform toes, Vector3 ahead, float plane, float w, float dt)
        {
            (foot.Ankle, foot.Toes, foot.At, foot.Facing) = (ankle, toes, ankle.position, ankle.rotation);
            // A longer step opens the thighs further, with the knees as recorded: the foot alone would pull the leg straight.
            var leg = foot.At - thigh.position;
            var swing = Mathf.Atan2(Vector3.Dot(leg, ahead), -leg.y) * Mathf.Rad2Deg;
            foot.Target = thigh.position + Quaternion.AngleAxis(-swing * (Longer() - 1f) * w, Vector3.Cross(Vector3.up, ahead)) * leg;
            var lifted = foot.Lift;
            // Under the body's weight a foot goes back as fast as the hero goes on.
            var reach = Vector3.Dot(foot.Target - thigh.position, ahead);
            if (dt > 0f)
            {
                var rate = float.IsNaN(foot.Reach) ? -1f : (reach - foot.Reach) / dt / Mathf.Max(0.4f, _going);
                foot.Swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.6f, 0.1f, rate));
                foot.Lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.6f, 0.8f, rate));
            }

            // Standing, a foot swings only while it steps to its place.
            if (_stands) (foot.Swing, foot.Lift) = (_weight < 1f || _from != null && !(_flows && FromStep) ? 1f : 0f, 0f);
            // The steps say themselves which foot carries; a guess from its speed would lift the one she turns on.
            if (OnStep) (foot.Swing, foot.Lift) = (_step.Carries(ankle == Body.AnkleL, _time) ? 0f : 1f, 0f);
// Into a step and out of it the foot goes on from the height it has.
            if (OnStep || FromStep) foot.Lift = Mathf.MoveTowards(lifted, foot.Lift, dt / (OnStep ? 0.12f : 0.06f));
            foot.Away = OnStep ? Mathf.MoveTowards(foot.Away, foot.Swing, dt / 0.12f) : FromStep ? Mathf.MoveTowards(foot.Away, foot.Lift, dt / 0.06f) : foot.Lift;
            foot.Reach = reach;
            foot.Low = foot.Target.y - foot.At.y;
            var clearance = float.PositiveInfinity;
            foreach (var (bone, local) in Body.Contacts)
                if (bone == ankle || bone == toes) clearance = Mathf.Min(clearance, bone.TransformPoint(local).y);
            foot.Low += clearance;
            foot.Ground = GroundLevel(foot.Target, plane, out var y) ? Mathf.Clamp(y - plane, -0.26f, 0.26f) : 0f;
            // The procedural share of the pose already stands on its ground.
            foot.Low -= foot.Ground * (1f - w);
        }

        /// <summary>What a foot this high has to rise to come through clear of the ground, without a corner where it begins.</summary>
        private static float Clearance(float height, float lift)
        {
            if (lift <= 0.001f) return Mathf.Max(0f, -height);
            var soft = 0.015f * lift;
            var missing = (Clears * lift - height) / soft;
            return missing > 20f ? missing * soft : soft * Mathf.Log(1f + Mathf.Exp(missing));
        }

        /// <summary>How far the hips have to come down for this leg to reach its foot, a longer step than the recorded one.</summary>
        private static float Short(Planted foot, float low, Transform thigh, Transform knee, float body)
        {
            var hip = thigh.position + Vector3.up * body;
            var reach = ((knee.position - thigh.position).magnitude + (foot.At - knee.position).magnitude) * 0.997f;
            var flat = Vector3.ProjectOnPlane(foot.Target - hip, Vector3.up).sqrMagnitude;
            return Mathf.Clamp(hip.y - foot.Target.y - Mathf.Sqrt(Mathf.Max(0f, reach * reach - flat)), 0f, 0.06f)
                * Mathf.InverseLerp(0.10f, 0.02f, foot.Low - low);
        }

        private void Settle(Planted foot, float plane, float w, float dt)
        {
            var shift = foot.Target - foot.At;
            var gap = float.PositiveInfinity;
            var patch = Vector3.zero;
            Transform bone = null, deck = null;
            var at = Vector3.zero;
            var slope = Vector3.up;
            foreach (var (joint, local) in Body.Contacts)
            {
                if (joint != foot.Ankle && joint != foot.Toes) continue;
                var p = joint.TransformPoint(local) + shift;
                if (_ownFloor)
                {
                    if (p.y - plane < gap) (gap, patch, bone, at, deck, slope) = (p.y - plane, p, joint, local, Body.transform, Vector3.up);
                    continue;
                }

                if (!Physics.Raycast(new Vector3(p.x, plane + 0.6f, p.z), Vector3.down, out var hit, 1.2f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.65f) continue;
                if (p.y - hit.point.y >= gap) continue;
                (gap, patch, bone, at, deck, slope) = (p.y - hit.point.y, p, joint, local, hit.transform, hit.normal);
            }

            // The sole lies along the slope while it carries, and lets go of it in the air.
            var load = bone == null ? 0f : Mathf.InverseLerp(0.06f, Carries, gap) * (1f - foot.Swing);
            var tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, slope), load * w);
            foot.Tilt = Quaternion.Slerp(foot.Tilt, tilt, 1f - Mathf.Exp(-18f * dt));
            var arm = patch - (foot.At + shift);
            if (bone != null) shift += arm - foot.Tilt * arm;
            var ball = foot.Toes.position + foot.Target - foot.At;
            // In a step of the hero's own the foot turns on its ball, heel in the air or not: held by the heel, it would be pushed around.
            if (OnStep && bone != null) (patch, bone, at) = (ball, foot.Toes, Vector3.zero);

            if (bone != null && gap < (OnStep ? Carries * 3f : Carries) && foot.Swing < 0.5f && w > 0.22f)
            {
                if (foot.Deck != null)
                {
                    // The same piece of sole on both frames, also through the roll from the heel to the toes.
                    var before = foot.Bone == bone && foot.Local == at ? foot.Deck.TransformPoint(foot.OnDeck)
                        : OnStep || FromStep ? patch + foot.Deck.TransformPoint(foot.Ball) - ball : patch + foot.Held;
                    foot.Held = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(before - patch, Vector3.up), Hold);
                }

                foot.Speed = Vector3.zero;
                (foot.Deck, foot.Bone, foot.Local) = (deck, bone, at);
                foot.OnDeck = deck.InverseTransformPoint(patch + foot.Held);
                foot.Ball = deck.InverseTransformPoint(ball + foot.Held);
            }
            else
            {
                foot.Deck = null;
                foot.Held = Vector3.SmoothDamp(foot.Held, Vector3.zero, ref foot.Speed, 0.09f, 3f, dt);
            }

            foot.Target = foot.At + shift + foot.Held * Mathf.SmoothStep(0f, 1f, w / 0.22f);
        }

        private void Step(Planted foot, Transform thigh, Transform knee, bool runs)
        {
            var ankle = foot.Ankle;
            // The leg nears its length without ever locking: a foot left behind comes up off its toes instead.
            var leg = foot.Target - thigh.position;
            var full = (knee.position - thigh.position).magnitude + (ankle.position - knee.position).magnitude;
            var (free, last) = runs ? (0.955f * full, 0.035f * full) : (0.985f * full, 0.013f * full);
            var reach = leg.magnitude;
            if (reach > free) foot.Target = thigh.position + leg * ((free + last * (1f - Mathf.Exp((free - reach) / last))) / reach);
            CharacterAnimator.Reach(thigh, knee, ankle, 0f, foot.Tilt * foot.Facing * Quaternion.Inverse(ankle.rotation), foot.Target - ankle.position, 0.002f);
            Driver.ApplyLeg(thigh, knee, ankle);
        }
    }
}
