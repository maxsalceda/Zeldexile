using UnityEngine;

namespace Zeldexile.Characters
{
    public sealed partial class DirectLayer
    {
        /// <summary>The hero's own way of setting off, stopping and turning (<see cref="HeroBearing.Steps"/>), or null.</summary>
        internal StepSet Steps;

        private StepClip _step, _stepFrom;
        /// <summary>The stance goes on where the stop ended: nobody steps to a place where the feet already are.</summary>
        private bool _flows;
        private bool _pacesAnew;

        /// <summary>One of those is on the bones. For the rest of the body it is the walk, from its first frame to its last.</summary>
        internal bool OnStep => _step != null && _clip == _step.Clip;
        private bool FromStep => _stepFrom != null && _from == _stepFrom.Clip;

        /// <summary>How far in the walk's own loop the feet are (0..1).</summary>
        internal float Stride => Walk == null ? 0f : Mathf.Repeat(StepPhase + Walk.Strike, 1f);

        internal void PlayStep(StepClip step, float fade)
        {
            Measure(Walk);
            // From the walk or the stance the soles stay on the spots they are on.
            if (_weight <= 0f || Moving == null && !AtRest) ForgetGround();
            var before = OnStep ? _step : null;
            Play(step.Clip, false, fade);
            _stepFrom = before;
            _step = step;
            _flows = true;
        }

        /// <summary>The second of the step this frame draws: the motor has walked and turned the hero up to there.</summary>
        internal void Sync(float time) => (_time, _speed) = (time, 0f);

        /// <summary>The hero's own stance, from the second where the stop left it.</summary>
        internal void Rest(float at, float fade)
        {
            _stepFrom = _step;
            _stretch = 1f;
            Play(Stand.Clip, true, fade, at);
            _flows = true;
        }

        /// <summary>The recorded walk is played with a longer stride; the steps were made with it.</summary>
        private float Longer()
        {
            var own = _stretch / _tempo;
            var now = OnStep ? 1f : own;
            return _from == null ? now : Mathf.Lerp(now, FromStep ? 1f : own, _fromWeight);
        }
    }
}
