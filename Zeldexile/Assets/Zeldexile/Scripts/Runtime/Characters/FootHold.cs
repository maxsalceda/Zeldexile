using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Keeps the feet of a heavy two-legged body where they take the ground. The clips step on the spot and the body is
    /// carried and turned over them: at an even walk the two agree, but a body that comes round with a foot down would
    /// drag that foot across the floor. Here the foot stays, the leg gives (two bones, hip to ankle), and the foot in the
    /// air comes down turned to where the body will be half way through the next step. Standing still again with the feet
    /// left behind, it brings them home one at a time, with a small step.
    /// </summary>
    internal sealed class FootHold
    {
        /// <summary>How far the ground may leave a foot behind before it is dragged (m), and how far round before it turns on its ball (degrees).</summary>
        private const float MostLeft = 0.36f, MostTurned = 38f;
        /// <summary>How far ahead of the turn the foot in the air may come down (degrees), and how soon it goes there.</summary>
        private const float MostAhead = 34f, AheadEager = 10f;
        /// <summary>Above its height at rest, the ball or the heel is off the ground (m): to come down, and to leave it.</summary>
        private const float Lands = 0.024f, Leaves = 0.034f;
        /// <summary>A leg is never straighter than this part of its bones, and the hips give this much for it (m).</summary>
        private const float Straightest = 0.992f, MostGiven = 0.30f;
        /// <summary>Standing, a foot this far from home (m, degrees) goes back to it, after a moment, in one step so long (s) and so high (m).</summary>
        private const float Astray = 0.06f, AstrayTurned = 9f, Notices = 0.10f, StepSeconds = 0.36f, StepHeight = 0.085f;

        /// <summary>On the move, a foot left behind by this part of what the leg gives takes a step of its own rather than be dragged, so long (s).</summary>
        private const float Stretched = 0.72f, CatchSeconds = 0.24f;

        /// <summary>The floor is not level: each foot stands on what is under it, up to so much above or below the body (m), tipped at most so far (degrees).</summary>
        private const float MostRise = 0.42f, MostTipped = 26f, GroundEager = 14f;

        /// <summary>The height of the ground under a point, given the height it is looked for from. False with none near.</summary>
        internal delegate bool Floor(Vector3 at, float level, out float height);

        private readonly Floor _floor;
        private readonly float[] _rise = new float[2], _tip = new float[2];
        private readonly Transform _body, _visual, _hips;
        private readonly Transform[] _thighs, _shins, _feet, _balls;
        private readonly float[] _ballRest = new float[2], _heelRest = new float[2];
        private readonly bool[] _down = new bool[2], _catch = new bool[2];
        private readonly Vector3[] _spot = new Vector3[2], _left = new Vector3[2], _from = new Vector3[2];
        private readonly float[] _spotYaw = new float[2], _turned = new float[2], _fromTurned = new float[2], _step = { -1f, -1f }, _wait = new float[2];
        private readonly Vector3[] _target = new Vector3[2];
        private readonly Quaternion[] _sole = new Quaternion[2];
        private float _hold, _given;

        /// <summary>The foot that a step of its own has just put down in this beat (0 left, 1 right), or -1.</summary>
        internal int Landed { get; private set; } = -1;

        /// <summary>Call with the body in the pose it was modelled in, both feet flat: that is the height of a foot at rest.</summary>
        internal FootHold(Transform body, Transform visual, Transform hips, Transform[] thighs, Transform[] shins, Transform[] feet, Transform[] balls, Floor floor)
        {
            _floor = floor;
            _body = body;
            _visual = visual;
            _hips = hips;
            _thighs = thighs;
            _shins = shins;
            _feet = feet;
            _balls = balls;
            for (var i = 0; i < 2; i++)
            {
                _ballRest[i] = Height(balls[i]);
                _heelRest[i] = Height(feet[i]);
            }
        }

        private float Height(Transform bone) => _visual.InverseTransformPoint(bone.position).y;

        /// <summary>How far above the floor of the body the ground under this foot is (m).</summary>
        internal float Rise(int foot) => _rise[foot] * _hold;

        /// <summary>Set down somewhere else, or shown in a pose: nothing is left behind.</summary>
        internal void Forget()
        {
            _hold = _given = 0f;
            for (var i = 0; i < 2; i++)
            {
                _down[i] = false;
                _left[i] = Vector3.zero;
                _turned[i] = _wait[i] = _rise[i] = _tip[i] = 0f;
                _step[i] = -1f;
            }
        }

        /// <summary>
        /// Once in each beat of the body, after the clips are on the bones. <paramref name="turn"/> is how fast it comes
        /// round (degrees a second, to the right), <paramref name="stance"/> how long a foot carries it (s),
        /// <paramref name="on"/> whether it is on its feet, <paramref name="still"/> whether it stands with nothing to do.
        /// </summary>
        internal void Hold(float beat, float turn, float stance, bool on, bool still)
        {
            Landed = -1;
            _hold = Mathf.MoveTowards(_hold, on ? 1f : 0f, beat / 0.2f);
            if (_hold <= 0f)
            {
                Forget();
                return;
            }

            var size = Mathf.Max(0.1f, _visual.localScale.y);
            var yaw = _body.eulerAngles.y;
            var ahead = Mathf.Clamp(turn * stance * 0.5f, -MostAhead, MostAhead);
            var need = 0f;
            for (var i = 0; i < 2; i++)
            {
                Vector3 ball = _balls[i].position, heel = _feet[i].position;
                var above = _down[i] ? Leaves : Lands;
                var down = Height(_balls[i]) < _ballRest[i] + above || Height(_feet[i]) < _heelRest[i] + above;
                var raise = 0f;
                if (_step[i] >= 0f) raise = Step(i, ball, yaw, _catch[i] ? ahead : 0f, beat, size);
                else if (!down)
                {
                    // In the air: it goes where the turn will have taken the body half way through the time it carries it.
                    _down[i] = false;
                    _wait[i] = 0f;
                    var arm = Level(ball - _body.position);
                    var ease = 1f - Mathf.Exp(-AheadEager * beat);
                    _left[i] = Vector3.Lerp(_left[i], Quaternion.AngleAxis(ahead, Vector3.up) * arm - arm, ease);
                    _turned[i] = Mathf.Lerp(_turned[i], ahead, ease);
                }
                else
                {
                    if (!_down[i])
                    {
                        _down[i] = true;
                        _spot[i] = ball + _left[i];
                        _spotYaw[i] = yaw + _turned[i];
                    }

                    _left[i] = Vector3.ClampMagnitude(Level(_spot[i] - ball), MostLeft * size);
                    _turned[i] = Mathf.Clamp(Mathf.DeltaAngle(yaw, _spotYaw[i]), -MostTurned, MostTurned);
                    // Past what the leg gives the foot is dragged, and past what the knee gives it turns on its ball.
                    _spot[i] = ball + _left[i];
                    _spotYaw[i] = yaw + _turned[i];
                    var astray = still && (_left[i].magnitude > Astray * size || Mathf.Abs(_turned[i]) > AstrayTurned);
                    _wait[i] = astray ? _wait[i] + beat : 0f;
                    var stretched = !still && _down[1 - i] && (_left[i].magnitude > Stretched * MostLeft * size || Mathf.Abs(_turned[i]) > Stretched * MostTurned);
                    if ((stretched || _wait[i] > Notices) && _step[1 - i] < 0f)
                    {
                        _wait[i] = 0f;
                        _step[i] = 0f;
                        _catch[i] = stretched;
                        _from[i] = _left[i];
                        _fromTurned[i] = _turned[i];
                    }
                }

                var about = Quaternion.AngleAxis(_turned[i] * _hold, Vector3.up);
                _target[i] = ball + _left[i] * _hold + about * (heel - ball) + Vector3.up * (raise * _hold);
                // The ground under the ankle lifts or lowers the foot; that under the ball tips it.
                var level = _body.position.y;
                Vector3 back = _target[i], front = ball + _left[i] * _hold, along = Level(front - back);
                float rise = 0f, tip = 0f;
                if (along.sqrMagnitude > 0.0025f && _floor(back, level, out var under) && _floor(front, level, out var fore))
                {
                    var step = MostRise * size;
                    under = Mathf.Clamp(under - level, -step, step);
                    fore = Mathf.Clamp(fore - level, -step, step);
                    rise = under;
                    tip = Mathf.Clamp(Mathf.Atan2(fore - under, along.magnitude) * Mathf.Rad2Deg, -MostTipped, MostTipped);
                    // Tipped less than the ground is, it stands on the higher of the two.
                    rise = Mathf.Max(rise, fore - Mathf.Tan(tip * Mathf.Deg2Rad) * along.magnitude);
                }

                var settle = 1f - Mathf.Exp(-GroundEager * beat);
                _rise[i] = Mathf.Lerp(_rise[i], rise, settle);
                _tip[i] = Mathf.Lerp(_tip[i], tip, settle);
                _target[i] += Vector3.up * (_rise[i] * _hold);
                var tipped = along.sqrMagnitude > 0.0025f ? Quaternion.AngleAxis(_tip[i] * _hold, Vector3.Cross(along, Vector3.up)) : Quaternion.identity;
                _sole[i] = tipped * about * _feet[i].rotation;
                var most = (Vector3.Distance(_thighs[i].position, _shins[i].position) + Vector3.Distance(_shins[i].position, heel)) * Straightest;
                need = Mathf.Max(need, Vector3.Distance(_thighs[i].position, _target[i]) - most);
            }

            // A leg that would not reach asks the hips to give a little, as they do in a long step.
            _given = Mathf.Lerp(_given, Mathf.Clamp(need * 1.15f, 0f, MostGiven * size), 1f - Mathf.Exp(-14f * beat));
            if (_given > 0.0005f) _hips.position += Vector3.down * _given;
            for (var i = 0; i < 2; i++) Reach(i);
        }

        /// <summary>The step that takes a foot home, or ahead of the turn when the body is on its way. Gives how high it is.</summary>
        private float Step(int i, Vector3 ball, float yaw, float ahead, float beat, float size)
        {
            _step[i] += beat / (_catch[i] ? CatchSeconds : StepSeconds);
            var k = Mathf.Clamp01(_step[i]);
            var gone = Mathf.SmoothStep(0f, 1f, k);
            var arm = Level(ball - _body.position);
            _left[i] = Vector3.Lerp(_from[i], Quaternion.AngleAxis(ahead, Vector3.up) * arm - arm, gone);
            _turned[i] = Mathf.Lerp(_fromTurned[i], ahead, gone);
            if (k < 1f) return Mathf.Sin(k * Mathf.PI) * StepHeight * size;
            _step[i] = -1f;
            _down[i] = true;
            _spot[i] = ball + _left[i];
            _spotYaw[i] = yaw + _turned[i];
            // On the move the walk has the sound of its own steps.
            if (!_catch[i]) Landed = i;
            return 0f;
        }

        /// <summary>Bends hip and knee so that the ankle is where it is wanted; the sole keeps the turn it was given.</summary>
        private void Reach(int i)
        {
            Transform thigh = _thighs[i], shin = _shins[i], foot = _feet[i];
            Vector3 hip = thigh.position, knee = shin.position, ankle = foot.position, to = _target[i] - hip;
            float upper = (knee - hip).magnitude, lower = (ankle - knee).magnitude, far = to.magnitude;
            if (upper < 0.01f || lower < 0.01f || far < 0.01f) return;
            var reach = Mathf.Clamp(far, Mathf.Abs(upper - lower) + 0.02f, (upper + lower) * Straightest);
            var bend = Vector3.Cross(ankle - hip, knee - hip);
            // A straight leg says nothing of where its knee goes: forward.
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(ankle - hip, _body.forward);
            bend.Normalize();
            float hipNow = Vector3.Angle(ankle - hip, knee - hip), kneeNow = Vector3.Angle(hip - knee, ankle - knee);
            thigh.rotation = Quaternion.AngleAxis(Corner(upper, reach, lower) - hipNow, bend) * thigh.rotation;
            shin.rotation = Quaternion.AngleAxis(Corner(upper, lower, reach) - kneeNow, bend) * shin.rotation;
            thigh.rotation = Quaternion.FromToRotation(foot.position - hip, to) * thigh.rotation;
            // The knee goes half the way the foot was left turned.
            thigh.rotation = Quaternion.AngleAxis(-_turned[i] * _hold * 0.5f, to / far) * thigh.rotation;
            foot.rotation = _sole[i];
        }

        /// <summary>The corner of a triangle between two sides, given the side across from it (degrees).</summary>
        private static float Corner(float a, float b, float across) =>
            Mathf.Acos(Mathf.Clamp((a * a + b * b - across * across) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;

        private static Vector3 Level(Vector3 way)
        {
            way.y = 0f;
            return way;
        }
    }
}
