using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Keeps the weapon in one hand, the right one unless told otherwise, out of the legs, whatever clip or stance put it there. The line of the weapon
    /// is measured against a capsule round each thigh and shin; where it would enter one, the forearm rolls the hand
    /// outward, the way that carries the blade past the outside of the knee, until the line is clear. The turn is the
    /// forearm's own (radius over ulna), so neither the wrist nor the fist moves. The shield on the other arm is passed
    /// the same way, as far as a small turn does it: the clips were recorded without one.
    /// </summary>
    internal sealed class LegClearance
    {
        // Radii of the trousers round the bones, measured on Kaya's: hip, knee (the rolled hem is wider), ankle.
        private const float HipRadius = 0.122f, KneeRadius = 0.09f, AnkleRadius = 0.062f;

        /// <summary>The same radii on this body.</summary>
        internal static (float hip, float knee, float ankle) Radii(CharacterRig rig) =>
            (HipRadius * rig.Body.Thigh + rig.Body.Fleshed, KneeRadius * rig.Body.Leg, AnkleRadius * rig.Body.Leg);

        /// <summary>Half the thickness of a blade or a stick, and the air left between it and the cloth.</summary>
        private const float Blade = 0.013f, Margin = 0.03f;
        /// <summary>The first of the blade is beside the fist, which the pose itself keeps off the body.</summary>
        private const float NearFist = 0.1f;
        private const float Limit = 68f, Step = 6f;
        /// <summary>The board at its rim, from the battens to the paint (the crown stands prouder, where no swing passes), the
        /// air round it, and the most the hand turns for it: where the swing crosses the rim at full speed, a bigger turn
        /// would jerk more than the crossing shows.</summary>
        private const float BoardBack = 0.012f, BoardFace = 0.020f, BoardAir = 0.018f, BoardLimit = 18f;

        private readonly Vector3[] _legs = new Vector3[6];
        private Vector3 _wrist, _axis, _from, _to;
        private Transform _turned, _board;
        private Quaternion _before;
        private float _wanted, _roll, _speed;
        private (float hip, float knee, float ankle) _round;
        private readonly bool _left;

        internal LegClearance(bool left = false) => _left = left;

        /// <summary>Degrees the forearm is rolled now.</summary>
        internal float Roll => _roll;

        /// <summary>Gives the hand back to the pose, before the next one is blended from it.</summary>
        internal void Undo()
        {
            if (_turned != null) _turned.localRotation = _before;
            _turned = null;
        }

        /// <summary>Turns the hand by what the weapon needs now. True if it moved. The board is the shield on the arm, or null.</summary>
        internal bool Apply(CharacterRig rig, Vector3 hilt, Vector3 tip, bool held, Transform board, float dt)
        {
            Undo();
            _board = board;
            Transform wrist = _left ? rig.WristL : rig.WristR, elbow = _left ? rig.ElbowL : rig.ElbowR;
            if (wrist == null || elbow == null || rig.AnkleL == null || rig.AnkleR == null) return false;
            _wrist = wrist.position;
            _axis = (_wrist - elbow.position).normalized;
            // The same turn seen in a mirror.
            if (_left) _axis = -_axis;
            if (dt <= 0f && _roll <= 0f) return false;
            _wanted = held && (tip - hilt).sqrMagnitude > NearFist * NearFist * 4f ? PastBoard(Outside(rig, hilt, tip)) : 0f;
            // Out of the way at once, back at leisure.
            if (dt > 0f) _roll = Mathf.SmoothDamp(_roll, _wanted, ref _speed, _wanted > _roll ? 0.015f : 0.085f, float.PositiveInfinity, dt);
            if (_roll < 0.05f && _wanted <= 0f) return false;
            _turned = wrist;
            _before = _turned.localRotation;
            _turned.rotation = Quaternion.AngleAxis(-_roll, _axis) * _turned.rotation;
            return true;
        }

        private float Outside(CharacterRig rig, Vector3 hilt, Vector3 tip)
        {
            _legs[0] = rig.LegR.position;
            _legs[1] = rig.KneeR.position;
            _legs[2] = rig.AnkleR.position;
            _legs[3] = rig.LegL.position;
            _legs[4] = rig.KneeL.position;
            _legs[5] = rig.AnkleL.position;
            _round = Radii(rig);
            _from = hilt + (tip - hilt).normalized * NearFist;
            _to = tip;
            // Start from the side of the leg the weapon is already on: back toward the pose while the way is clear, else
            // further out. A blade never jumps through the leg to a shorter turn.
            var turn = _wanted;
            var gap = Gap(turn);
            if (gap >= 0f)
            {
                while (turn > 0f)
                {
                    var next = Mathf.Max(0f, turn - Step);
                    if (Gap(next) < 0f) return Edge(next, turn);
                    turn = next;
                }

                return 0f;
            }

            float best = gap, at = turn;
            while (turn < Limit)
            {
                var next = Mathf.Min(Limit, turn + Step);
                var there = Gap(next);
                if (there >= 0f) return Edge(turn, next);
                if (there > best)
                {
                    best = there;
                    at = next;
                }

                turn = next;
            }

            return at;
        }

        /// <summary>The least turn from this one on that also takes the weapon past the shield. If none does, the hand stays
        /// where it was: going back would take the weapon further into the rim.</summary>
        private float PastBoard(float turn)
        {
            if (_board == null || OffBoard(turn) >= 0f) return turn;
            for (var further = 2f; further <= BoardLimit; further += 2f)
                if (OffBoard(turn + further) >= 0f && Gap(turn + further) >= Mathf.Min(0f, Gap(turn))) return turn + further;
            return Mathf.Clamp(_wanted, turn, turn + BoardLimit);
        }

        /// <summary>Air between the weapon and the shield beyond the margin, with the forearm rolled this much.</summary>
        private float OffBoard(float turn)
        {
            var roll = Quaternion.AngleAxis(-turn, _axis);
            var frame = Quaternion.Inverse(_board.rotation);
            var a = frame * (_wrist + roll * (_from - _wrist) - _board.position);
            var b = frame * (_wrist + roll * (_to - _wrist) - _board.position);
            var least = float.MaxValue;
            for (var i = 0; i <= 24; i++)
            {
                var p = Vector3.Lerp(a, b, i / 24f);
                var beside = Mathf.Sqrt(p.x * p.x + p.y * p.y) - HeroShield.Rim * 0.001f;
                least = Mathf.Min(least, Mathf.Max(beside, Mathf.Max(p.z - BoardFace, -BoardBack - p.z)));
            }

            return least - BoardAir;
        }

        /// <summary>The turn between a blocked one and a clear one where the leg ends.</summary>
        private float Edge(float blocked, float clear)
        {
            for (var i = 0; i < 4; i++)
            {
                var middle = (blocked + clear) * 0.5f;
                if (Gap(middle) < 0f) blocked = middle;
                else clear = middle;
            }

            return clear;
        }

        /// <summary>Air between the weapon and the nearest leg beyond the margin, with the forearm rolled this much.</summary>
        private float Gap(float turn)
        {
            var roll = Quaternion.AngleAxis(-turn, _axis);
            var a = _wrist + roll * (_from - _wrist);
            var b = _wrist + roll * (_to - _wrist);
            var gap = float.MaxValue;
            for (var leg = 0; leg < 6; leg += 3)
            {
                gap = Mathf.Min(gap, Between(a, b, _legs[leg], _legs[leg + 1], _round.hip, _round.knee));
                gap = Mathf.Min(gap, Between(a, b, _legs[leg + 1], _legs[leg + 2], _round.knee, _round.ankle));
            }

            return gap - Blade - Margin;
        }

        /// <summary>From one segment to the surface of a tapering capsule round another.</summary>
        private static float Between(Vector3 a, Vector3 b, Vector3 from, Vector3 to, float start, float end)
        {
            Vector3 u = b - a, v = to - from, w = a - from;
            float uu = Vector3.Dot(u, u), uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
            var area = uu * vv - uv * uv;
            var s = area > 1e-9f ? Mathf.Clamp01((uv * vw - vv * uw) / area) : 0f;
            var t = (uv * s + vw) / Mathf.Max(vv, 1e-9f);
            if (t < 0f || t > 1f)
            {
                t = Mathf.Clamp01(t);
                s = Mathf.Clamp01((uv * t - uw) / Mathf.Max(uu, 1e-9f));
            }

            return (w + u * s - v * t).magnitude - Mathf.Lerp(start, end, t);
        }
    }
}
