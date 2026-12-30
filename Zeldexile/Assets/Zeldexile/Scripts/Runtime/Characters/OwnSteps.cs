using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    /// <summary>
    /// A hero's own way of setting off, stopping and turning, at a walk and with free hands. The motor asks every frame; while a step
    /// lasts it says how far to go and how much to turn, and the presenter draws the clip at the same second
    /// (<see cref="DirectLayer.PlayStep"/>). Whatever else the hero does, trot, jump, draw or aim, ends it at once.
    /// </summary>
    internal sealed class OwnSteps
    {
        internal enum Kind { None, Start, Stop, Back }

        /// <summary>What the player asks for in this frame.</summary>
        internal struct Wish
        {
            /// <summary>Where the hero looks and how the hero moves now (world).</summary>
            internal float Bearing;
            internal Vector3 Velocity;
            /// <summary>Degrees from there to where the stick points, and the speed it asks for: 0 with the stick let go.</summary>
            internal float Turn, Speed;
        }

        private const float Joins = 0.22f, Catches = 11f;
        private readonly HeroPresenter _hero;
        private readonly float _pace;
        private float _rate = 1f, _blocked;
        private Vector3 _carry;

        private OwnSteps(HeroPresenter hero, float pace) => (_hero, _pace) = (hero, pace);

        /// <summary>For a hero who has them; for the others the motor goes on as it was.</summary>
        internal static void Attach(Player.PlayerMotor motor, HeroPresenter hero)
        {
            if (hero.Rig == null || hero.Rig.Direct == null || hero.Rig.Direct.Steps == null) return;
            motor.OwnSteps = hero.Steps = new OwnSteps(hero, hero.Rig.Bearing.WalkSpeed);
        }

        internal StepClip Now { get; private set; }
        internal Kind Doing { get; private set; }
        internal float Time { get; private set; }
        internal float Fade { get; private set; }
        internal int Serial { get; private set; }
        /// <summary>The second of the stance that goes on where the last stop ended, or below zero.</summary>
        internal float RestAt { get; private set; } = -1f;

        private DirectLayer Layer => _hero != null && _hero.Rig != null ? _hero.Rig.Direct : null;

        /// <summary>Under way in the hero's own walk: it bends its way instead of turning on the spot.</summary>
        internal bool Walking
        {
            get
            {
                var layer = Layer;
                return layer != null && layer.Steps != null && layer.Playing && layer.Moving != null && layer.Moving == layer.Walk && layer.Weight > 0.6f;
            }
        }

        internal void Cancel()
        {
            Now = null;
            Doing = Kind.None;
            RestAt = -1f;
        }

        /// <summary>Something stands in the way: walking on the spot against it is worse than stopping.</summary>
        internal void Held(bool held, float dt)
        {
            _blocked = held ? _blocked + dt : 0f;
            if (_blocked > 0.12f) Cancel();
        }

        /// <summary>One frame of the step now on, or of one that begins. False: the motor moves the hero as ever.</summary>
        internal bool Drive(in Wish wish, float dt, out Vector3 travel, out float turn)
        {
            (travel, turn) = (Vector3.zero, 0f);
            var layer = Layer;
            if (layer == null || layer.Steps == null || !_hero.FreeToStep)
            {
                Cancel();
                return false;
            }

            Choose(wish, layer);
            if (Now == null) return false;
            var before = Time;
            Time = Mathf.Min(Now.Duration, Time + dt * _rate);
            // The clip's own frame, seen from where the hero looks now: what was turned beyond it is already in there.
            var frame = Quaternion.AngleAxis(wish.Bearing - Now.Yaw(before), Vector3.up);
            travel = frame * (Now.At(Time) - Now.At(before)) + _carry * dt;
            _carry *= Mathf.Exp(-Catches * dt);
            turn = Now.Yaw(Time) - Now.Yaw(before);
            if (wish.Speed > 0f && Doing != Kind.Stop && Time > Now.Leaves)
                turn += Mathf.Clamp(Left(wish, before) * (1f - Mathf.Exp(-6f * dt)), -StepModel.Corrects * dt, StepModel.Corrects * dt);
            return true;
        }

        /// <summary>What the stick asks for beyond what the clip has yet to turn.</summary>
        private float Left(in Wish wish, float time) => StepModel.Between(Now.Turns - Now.Yaw(time), wish.Turn);

        private void Choose(in Wish wish, DirectLayer layer)
        {
            var held = wish.Speed > 0f;
            var rate = StepModel.Rate(wish.Speed, _pace);
            var going = Vector3.ProjectOnPlane(wish.Velocity, Vector3.up).magnitude;
            switch (Doing)
            {
                case Kind.Start:
                    if (!held)
                    {
                        if (going >= StepModel.Strides) Stop(wish, layer);
                        else Cancel();
                    }
                    else if (rate <= 0f) Cancel();
                    else if (Mathf.Abs(Left(wish, Time)) > StepModel.Another)
                    {
                        if (Time < Now.Leaves) Start(wish, layer, rate);
                        else Cancel();
                    }
                    break;
                case Kind.Stop:
                    if (!held) break;
                    if (going < StepModel.Strides && rate > 0f) Start(wish, layer, rate);
                    else Cancel();
                    break;
                case Kind.Back:
                    var turned = Mathf.Abs(Now.Yaw(Time));
                    if (!held)
                    {
                        // On the balls of both feet there is no stopping: first the turn ends.
                        if (turned < 5f || turned > 175f && going >= StepModel.Strides) Stop(wish, layer);
                    }
                    else if (rate <= 0f || turned < 5f && Mathf.Abs(wish.Turn) < 90f || turned >= 5f && Mathf.Abs(Left(wish, Time)) > StepModel.Another) Cancel();
                    break;
                default:
                    RestAt = -1f;
                    if (Walking && layer.Current == layer.Walk.Clip)
                    {
                        if (!held && going >= StepModel.Strides) Stop(wish, layer);
                        else if (rate > 0f && going >= StepModel.Strides && Mathf.Abs(wish.Turn) > StepModel.TurnsBack)
                            Begin(Kind.Back, StepModel.LeftIsNext(layer.Stride) ? layer.Steps.BackLeft : layer.Steps.BackRight, layer.Stride, 0.2f, rate, wish);
                    }
                    else if (rate > 0f && layer.Playing && layer.AtRest && layer.Weight > 0.6f && going < 0.3f) Start(wish, layer, rate);
                    break;
            }

            if (Now == null || Time < Now.Duration - Joins * _rate) return;
            var rest = Doing == Kind.Stop ? Now.Stand - (Now.Duration - Time) : -1f;
            Cancel();
            RestAt = rest;
        }

        private void Start(in Wish wish, DirectLayer layer, float rate) =>
            Begin(Kind.Start, layer.Steps.Starts[StepModel.Nearest(layer.Steps.Angles, wish.Turn)], -1f, 0.2f, rate, wish);

        private void Stop(in Wish wish, DirectLayer layer) =>
            Begin(Kind.Stop, StepModel.LeftIsNext(layer.Stride) ? layer.Steps.StopLeft : layer.Steps.StopRight, layer.Stride, 0.2f, 1f, wish);

        private void Begin(Kind kind, StepClip clip, float stride, float fade, float rate, in Wish wish)
        {
            (Doing, Now, Fade, _rate, RestAt, _blocked) = (kind, clip, fade, rate, -1f, 0f);
            Time = stride < 0f ? 0f : clip.Entry(stride);
            Serial++;
            // The body does not change its speed from one frame to the next: what differs dies away.
            const float ahead = 1f / 30f;
            var pace = Quaternion.AngleAxis(wish.Bearing - clip.Yaw(Time), Vector3.up) * (clip.At(Time + ahead) - clip.At(Time)) / ahead * rate;
            _carry = Vector3.ProjectOnPlane(wish.Velocity, Vector3.up) - pace;
        }
    }
}
