using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Where the foot of a staff stands while its owner walks. It is set down ahead as the left foot lands, stays on that spot of
    /// ground while the body goes past it, and comes forward again with the right foot; standing, it rests beside the toes and is
    /// only moved when he has turned or stepped away from it. Knows nothing of hands: <see cref="HeroPresenter"/> takes the line
    /// from here to the fist.
    /// </summary>
    internal sealed class WalkingStaff
    {
        /// <summary>The share of a stride it stands on the ground, how high it comes through, and how far from its place it is still left alone (m).</summary>
        private const float Stands = 0.54f, Clears = 0.065f, Near = 0.15f, Far = 0.62f;
        /// <summary>The longest way ahead of the hand it is set down (m).</summary>
        private const float Longest = 0.36f;

        private Vector3 _butt, _from, _leaves;
        private float _step = -1f, _phase = -1f, _rate = 1f, _under;
        private bool _placed;

        /// <summary>The foot of the staff, in the world.</summary>
        internal Vector3 Butt => _butt;
        internal bool Placed => _placed;
        /// <summary>It is on its way through the air.</summary>
        internal bool Stepping => _step >= 0f;

        internal void Lift() => (_placed, _step, _phase) = (false, -1f, -1f);

        /// <summary>
        /// <paramref name="rest"/>: its place beside a standing body, in the body's own axes. <paramref name="phase"/>: the share of
        /// the stride since the left foot landed. <paramref name="carried"/>: what a moving floor does to them both.
        /// <paramref name="under"/>: how far under the ground it is set, for a body still to be raised by its heels.
        /// </summary>
        internal void Tick(Transform body, Vector3 now, Vector3 rest, Vector3 velocity, Vector3 carried, float phase, float under, float dt)
        {
            if (dt <= 0f && _placed) return;
            var turn = Quaternion.Euler(0f, body.eulerAngles.y, 0f);
            Vector3 Own(Vector3 world) => Quaternion.Inverse(turn) * (world - body.position);
            Vector3 World(Vector3 own) => body.position + turn * own;

            if (!_placed)
            {
                (_placed, _butt, _phase, _rate, _under) = (true, now, phase, 1f, under);
                Begin(Own(now), Vector3.zero);
            }

            _butt += carried * dt;
            // The shoes raise the body a little more or less as the step rolls over them: what stands on the ground stays on it.
            _butt.y += _under - under;
            _under = under;
            if (_step < 0f && (_butt - body.position).sqrMagnitude > 4f) _butt = World(rest);
            var flat = Quaternion.Inverse(turn) * new Vector3(velocity.x, 0f, velocity.z);
            var speed = flat.magnitude;
            var walks = speed > 0.35f;
            var gone = Mathf.Repeat(phase - _phase, 1f);
            _phase = phase;
            // Backwards, or a jump of the clock, says nothing of the pace.
            if (walks && gone > 0f && gone < 0.3f) _rate = Mathf.Lerp(_rate, Mathf.Clamp(gone / dt, 0.6f, 1.5f), 1f - Mathf.Exp(-8f * dt));
            var goal = rest;
            if (walks) goal += flat / speed * Mathf.Min(Longest, speed * Stands * 0.5f / _rate);

            if (_step < 0f)
            {
                var off = Own(_butt) - goal;
                off.y = 0f;
                var away = off.magnitude;
                if (walks ? away > Far || away > Near && phase > Stands && phase < 0.93f : away > Near) Begin(Own(_butt), -flat);
            }

            if (_step < 0f) return;
            // It lands with the left foot, and it lands standing still: over the ground it goes as fast as the body comes, the other way.
            var left = walks ? Mathf.Clamp((1f - (phase < 0.3f ? 0.9f : phase)) / _rate, 0.05f, 0.6f) : 0.34f * (1f - _step) + 0.02f;
            var whole = Mathf.Max(0.24f, left / Mathf.Max(0.05f, 1f - _step));
            _step = Mathf.Min(1f, _step + dt / whole);
            float u = _step, uu = u * u, uuu = uu * u;
            var place = (2f * uuu - 3f * uu + 1f) * _from + (uuu - 2f * uu + u) * whole * _leaves + (-2f * uuu + 3f * uu) * goal + (uuu - uu) * whole * -flat;
            var world = World(place);
            var arc = 4f * u * (1f - u);
            var ground = Ground(world, body.position.y) - under;
            world.y = Mathf.Lerp(body.position.y + _from.y, ground, Mathf.SmoothStep(0f, 1f, u / 0.8f)) + Clears * arc;
            _butt = world;
            if (_step >= 1f) _step = -1f;
        }

        private void Begin(Vector3 from, Vector3 leaves) => (_step, _from, _leaves) = (0f, from, leaves);

        private static float Ground(Vector3 at, float plane) =>
            Physics.Raycast(new Vector3(at.x, plane + 0.6f, at.z), Vector3.down, out var hit, 1.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.5f ? hit.point.y : plane;
    }
}
