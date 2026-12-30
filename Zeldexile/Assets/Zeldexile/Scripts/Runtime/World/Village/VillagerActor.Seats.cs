using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// Sitting down, getting up and going to bed as a body does it. One turns the back to the seat with the feet where they
    /// will stay, and the hips go back and down over them; a bed is entered by its edge: first seated, then the legs come
    /// up while the trunk goes down. Getting up is the same way back.
    /// </summary>
    public sealed partial class VillagerActor
    {
        /// <summary>The seat in use, or the one being left: the goal may already be another.</summary>
        private struct Perch
        {
            internal bool Any, Bed;
            /// <summary>The side of the bed was chosen on the paths, not guessed before they were ready.</summary>
            internal bool Sure;
            /// <summary>Where one stands before it, where the hips go and, in a bed, where one lies.</summary>
            internal Vector3 Stance, Seat, Lie, Nest;
            internal float Yaw, LieYaw, NestYaw, Half;
            internal Motion Pose;
        }

        private Perch _perch;
        /// <summary>From seated on the edge of the bed to lying in it.</summary>
        private float _abed;
        private bool _turnedTo;

        /// <summary>How far in front of the hips the feet of somebody seated rest.</summary>
        private float Ahead => 0.36f * _scale;

        private Perch PerchOf(Spot spot, Duty duty)
        {
            var perch = new Perch { Any = spot.Seat > 0f, Bed = duty == Duty.Sleep || duty == Duty.Muse || duty == Duty.Cross, Seat = spot.At, Yaw = spot.Yaw, Lie = spot.At, LieYaw = spot.Yaw, Half = spot.Half > 0f ? spot.Half : 0.48f, Pose = duty == Duty.Drink ? Motion.Drink : Motion.Sit };
            if (perch.Bed)
            {
                // By the side that has floor to stand on.
                var across = Quaternion.Euler(0f, spot.Yaw, 0f) * Vector3.right;
                var best = float.MaxValue;
                // The other side of a tent has floor too: the one that is near the middle of the bed is inside.
                // A journey opened at night puts people to bed before there are paths: until then the floor and the walls tell.
                perch.Sure = _paths.ReadyAt(spot.At);
                var inner = _paths.Nearest(spot.At, out var near) ? Vector3.Dot(near - spot.At, across) : 0f;
                foreach (var side in new[] { 1f, -1f })
                {
                    var wish = spot.At + across * (side * (perch.Half + 0.32f));
                    var found = _paths.Nearest(wish, out var floor) || !perch.Sure && Boards(wish, out floor);
                    var far = (found ? Flat(floor - wish).magnitude : 9f) + (inner * side < -0.15f ? 1f : 0f) + (Physics.Linecast(spot.At + Vector3.up * 1.0f, wish + Vector3.up * 1.0f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? 2f : 0f);
                    if (far >= best) continue;
                    best = far;
                    perch.Seat = spot.At + across * (side * (perch.Half - 0.17f));
                    perch.Yaw = spot.Yaw + side * 90f;
                    // On top of it one sits in the middle, a little turned to whoever comes in.
                    perch.Nest = spot.At + Quaternion.Euler(0f, spot.Yaw, 0f) * new Vector3(0f, 0f, 0.05f);
                    perch.NestYaw = spot.Yaw + side * 15f;
                }
            }
            perch.Stance = perch.Seat + Quaternion.Euler(0f, perch.Yaw, 0f) * Vector3.forward * Ahead;
            return perch;
        }

        /// <summary>A floor right under a place, at its own level.</summary>
        private static bool Boards(Vector3 at, out Vector3 floor)
        {
            floor = at;
            if (!Physics.Raycast(at + Vector3.up * 0.9f, Vector3.down, out var hit, 1.3f, ~(1 << 2), QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - at.y) > 0.33f) return false;
            floor = hit.point;
            return true;
        }

        /// <summary>Once there are paths, the side of the bed that was guessed is looked at again.</summary>
        private void Resettle()
        {
            if (!_perch.Any || !_perch.Bed || _perch.Sure || Step == Phase.Walking || !_paths.ReadyAt(At.At)) return;
            var guess = _perch;
            _perch = PerchOf(At, Goal.Duty);
            if (Mathf.Abs(Mathf.DeltaAngle(guess.Yaw, _perch.Yaw)) < 1f || Step != Phase.Settled) return;
            _snap = true;
            Rest();
        }

        /// <summary>One step of a change between floor, seat and bed. True when it has arrived.</summary>
        private bool Shift(float dt)
        {
            var down = Step == Phase.Settling;
            float sit = Elder ? 1.75f : _scale < 0.8f ? 1.05f : 1.3f, lie = Elder ? 2.9f : 2.3f;
            if (down)
            {
                if (Stowing(dt)) return false;
                if (_travel < 1f)
                {
                    _travel = Mathf.Min(1f, _travel + dt / _travelTime);
                    Way(_from, _perch.Stance, Rise(_travel, 0f, 0.8f), _fromYaw, _perch.Yaw, Rise(_travel, 0f, 0.92f));
                    _speed = Mathf.MoveTowards(_speed, 0f, dt * 2.5f);
                    return false;
                }
                // The feet come to rest before the knees bend.
                if (_seated <= 0f && !(_soles[0].Step < 0f && _soles[1].Step < 0f) && (_wait += dt) < 0.7f) return false;
                _wait = 0f;
                if (_seated < 1f) _seated = Mathf.Min(1f, _seated + dt / sit);
                else if (Goal.Duty == Duty.Cross) _cross = Mathf.Min(1f, _cross + dt / 3.4f);
                else if (Goal.Duty == Duty.Sleep) _abed = Mathf.Min(1f, _abed + dt / lie);
                Rest();
                if (_abed >= 1f) _cross = 0f;
                return _seated >= 1f && (Goal.Duty != Duty.Cross || _cross >= 1f) && (Goal.Duty != Duty.Sleep || _abed >= 1f);
            }

            // First off with the quilt, then up.
            if (_abed >= 1f && Cover != null && _toolSize > 0.30f) return false;
            if (_abed > 0f) { _abed = Mathf.Max(0f, _abed - dt / lie); Rest(); return false; }
            if (_cross > 0f) { _cross = Mathf.Max(0f, _cross - dt / 3.0f); Rest(); return false; }
            if (_seated > 0f)
            {
                _seated = Mathf.Max(0f, _seated - dt / sit);
                Rest();
                if (_seated > 0f) return false;
                _shelved = false;
                if (Taking(dt)) return false;
                _from = transform.position;
                _fromYaw = transform.eulerAngles.y;
                _toYaw = Heading(_to - _from, _fromYaw);
                _travelTime = Mathf.Max(0.15f, Vector3.Distance(_from, _to) / Mathf.Max(0.35f, 0.65f * Pace), Mathf.Abs(Mathf.DeltaAngle(_fromYaw, _toYaw)) / 105f) * Slow;
                return false;
            }
            if (_shelved)
            {
                if (Taking(dt)) return false;
                _shelved = false;
                _from = transform.position;
                _fromYaw = transform.eulerAngles.y;
                _toYaw = Heading(_to - _from, _fromYaw);
                _travel = 0f;
                _travelTime = Mathf.Max(0.15f, Vector3.Distance(_from, _to) / Mathf.Max(0.35f, 0.65f * Pace), Mathf.Abs(Mathf.DeltaAngle(_fromYaw, _toYaw)) / 105f) * Slow;
            }
            _travel = Mathf.Min(1f, _travel + dt / _travelTime);
            Way(_from, _to, Rise(_travel, 0f, 1f), _fromYaw, _toYaw, Rise(_travel, 0f, 0.9f));
            _speed = Vector3.Distance(_from, _to) / _travelTime * Mathf.Sin(_travel * Mathf.PI);
            return _travel >= 1f;
        }

        /// <summary>Where one stands to get in and out of the seat or the bed in use, for the tests.</summary>
        internal Vector3 Edge => _perch.Stance;

        private float _wait;

        private void Way(Vector3 from, Vector3 to, float along, float fromYaw, float toYaw, float around) =>
            transform.SetPositionAndRotation(Vector3.Lerp(from, to, along), Quaternion.Euler(0f, Mathf.LerpAngle(fromYaw, toYaw, around), 0f));

        /// <summary>The place of the body for how seated and how abed it is.</summary>
        private void Rest()
        {
            _speed = 0f;
            var at = Vector3.Lerp(_perch.Stance, _perch.Seat, Glided(_seated));
            var yaw = _perch.Yaw;
            if (_cross > 0f)
            {
                at = Vector3.Lerp(at, _perch.Nest, Rise(_cross, 0.26f, 0.94f));
                yaw = Mathf.LerpAngle(yaw, _perch.NestYaw, Rise(_cross, 0.16f, 0.84f));
            }
            // On the bed one turns on the seat first, then goes to the middle.
            transform.SetPositionAndRotation(Vector3.Lerp(at, _perch.Lie, Rise(_abed, 0.10f, 0.95f)), Quaternion.Euler(0f, Mathf.LerpAngle(yaw, _perch.LieYaw, Rise(_abed, 0f, 0.80f)), 0f));
        }

        /// <summary>The mix of the clips follows the hips, not a clock of its own.</summary>
        private bool Folding => _joints != null && _perch.Any && Step != Phase.Settled && Step != Phase.Walking && (_seated > 0f || _abed > 0f || _cross > 0f);

        private void Fold(float dt)
        {
            float s = Glided(_seated), b = Rise(_abed, 0.12f, 1f), k = 1f - Mathf.Exp(-16f * dt), total = 0f;
            for (var i = 0; i < _weights.Length; i++)
            {
                var goal = (i == (int)Motion.Idle ? 1f - s : 0f) + (i == (int)_perch.Pose ? s * (1f - b) : 0f) + (i == (int)Motion.Sleep ? s * b : 0f);
                _weights[i] = Mathf.Lerp(_weights[i], goal, k);
                if (_weights[i] < 0.002f && goal <= 0f) _weights[i] = 0f;
                _weightRates[i] = 0f;
                total += _weights[i];
            }
        }

        /// <summary>The height under a foot by the bed: over the mattress the legs lie on it, past the edge they go down to the floor.</summary>
        private float Under(Vector3 foot, float floor, float lying)
        {
            if (!_perch.Any || !_perch.Bed || _abed <= 0f && _cross <= 0f) return floor + _ankle;
            return floor + Mathf.Lerp(_ankle, _seatTop + lying, Aboard(foot));
        }

        /// <summary>1 over the mattress, 0 past its edge.</summary>
        private float Aboard(Vector3 foot) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_perch.Half + 0.17f, _perch.Half - 0.02f, Mathf.Abs((Quaternion.Inverse(Quaternion.Euler(0f, _perch.LieYaw, 0f)) * (foot - _perch.Lie)).x)));

        /// <summary>How far an ankle that comes up along the side of the bed has to keep out, for the shin not to cut through what hangs there.</summary>
        private Vector3 Beside(Vector3 ankle)
        {
            var frame = Quaternion.Euler(0f, _perch.LieYaw, 0f);
            float x = (Quaternion.Inverse(frame) * (ankle - _perch.Lie)).x, into = _perch.Half + 0.085f - Mathf.Abs(x), top = _floor + _seatTop;
            if (into <= 0f) return Vector3.zero;
            return frame * Vector3.right * (Mathf.Sign(x) * into * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(top + 0.07f, top - 0.03f, ankle.y)) * Mathf.InverseLerp(0.30f, 0.18f, into));
        }
    }
}
