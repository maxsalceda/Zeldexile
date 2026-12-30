using UnityEngine;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// Nobody goes to bed with a sword on the back or a pipe in the hand. Before sitting down they put it away: the sword
    /// comes off the shoulder and leans on the wall, the pipe goes under the sash, the sweet into the pocket of the bib, the
    /// fan onto the quilt. Getting up they take it back the same way.
    /// </summary>
    public sealed partial class VillagerActor
    {
        /// <summary>0 with the thing worn or held, 1 with it put away and the hand back at the side.</summary>
        private float _stow;
        private bool _shelved;
        private Quaternion _hipsFrame = Quaternion.identity, _chestFrame = Quaternion.identity;

        private bool Stows => !_night && _joints != null && _perch.Bed && (_keeps.HasValue || _blade != null || _hat != null);
        /// <summary>First the thing of the hand is put away, then the hat; out of bed the other way round.</summary>
        private float Kept => !Stows ? 0f : _hat != null && _keeps.HasValue ? Mathf.Clamp01(Early * 2f) : Early;
        private float Bare => !Stows || _hat == null ? 0f : _keeps.HasValue ? Mathf.Clamp01(Early * 2f - 1f) : Early;
        /// <summary>The stick is the last he lets go of and the first he asks for.</summary>
        private float Caned => !Stows || !Elder ? 0f : Mathf.Clamp01((_stow - Last) / (1f - Last));
        private float Early => Elder ? Mathf.Clamp01(_stow / Last) : _stow;
        private const float Last = 6.6f / 9.2f;
        private float StowTime => _blade != null ? 2.6f : Elder ? 9.2f : (_keeps.HasValue ? 1.4f : 0f) + (_hat != null ? 3.4f : 0f);
        /// <summary>The share of the way in which the hand has the thing.</summary>
        private const float Takes = 0.30f, Leaves = 0.74f;

        /// <summary>Where one stands to put it away: the sword goes to the wall by the head of the bed, the rest is done at the bedside.</summary>
        private Vector3 Shelf
        {
            get
            {
                if (_hat != null)
                {
                    // Beside the pillow, a step away from the bed: both feet stand on the ground.
                    var bed = Quaternion.Euler(0f, _perch.LieYaw, 0f);
                    var off = Vector3.Dot(_perch.Stance - _perch.Lie, bed * Vector3.right);
                    return _perch.Stance - bed * new Vector3(off - Mathf.Sign(off) * Mathf.Max(Mathf.Abs(off), _perch.Half + 0.33f), 0f, Elder ? 0.71f : 0.64f);
                }
                if (_blade == null) return _perch.Stance;
                return _perch.Stance + Quaternion.Euler(0f, _perch.LieYaw, 0f) * Vector3.forward * (0.62f * _scale);
            }
        }

        private float ShelfYaw => _hat != null ? _perch.LieYaw + 180f : _blade == null ? _perch.Yaw : _perch.LieYaw;

        private float Gait(Vector3 to, float yaw) => Mathf.Max(0.35f, Flat(to - transform.position).magnitude / 0.45f, Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, yaw)) / 105f + 0.2f);

        /// <summary>A new stretch of the way, from where the body is.</summary>
        private void Set(float time)
        {
            _from = transform.position;
            _fromYaw = transform.eulerAngles.y;
            _travel = 0f;
            _travelTime = time;
        }

        private bool Standing(float dt) => _soles[0].Step < 0f && _soles[1].Step < 0f || (_wait += dt) >= 0.7f;

        private bool Go(Vector3 to, float yaw, float dt)
        {
            if (_travel >= 1f) return true;
            _travel = Mathf.Min(1f, _travel + dt / _travelTime);
            Way(_from, to, Rise(_travel, 0f, 0.9f), _fromYaw, yaw, Rise(_travel, 0f, 0.92f));
            _speed = Mathf.MoveTowards(_speed, 0f, dt * 2.5f);
            return _travel >= 1f;
        }

        /// <summary>To bed: true while there is still something to put away.</summary>
        private bool Stowing(float dt)
        {
            if (!Stows || _stow >= 1f || _seated > 0f) return false;
            if (!Go(Shelf, ShelfYaw, dt) || !Standing(dt)) return true;
            _stow = Mathf.Min(1f, _stow + dt / StowTime);
            if (_stow < 1f) return true;
            _wait = 0f;
            Set(Gait(_perch.Stance, _perch.Yaw));
            return true;
        }

        /// <summary>Out of bed: true while there is still something to take back.</summary>
        private bool Taking(float dt)
        {
            if (!Stows || _stow <= 0f) return false;
            if (!_shelved) { _shelved = true; _wait = 0f; Set(Gait(Shelf, ShelfYaw)); }
            if (!Go(Shelf, ShelfYaw, dt) || !Standing(dt)) return true;
            _stow = Mathf.Max(0f, _stow - dt / StowTime);
            if (_stow > 0f) return true;
            _wait = 0f;
            return false;
        }

        private Transform _hat;
        /// <summary>Where a brim lies between the fingers, in the space of the right hand.</summary>
        private (Vector3 at, Quaternion turn) _nip;
        private Quaternion _hatRest;

        /// <summary>From the bone of a hat, in the axes of the head: the brim where the right hand takes it, and the inside of the crown.</summary>
        private (Vector3 brim, Vector3 crown) Rim => Definition.Id switch
        {
            "matinta" => (new Vector3(0.255f, -0.137f, 0.015f), new Vector3(0f, 0.030f, 0f)),
            "justino" => (new Vector3(0.130f, -0.043f, -0.134f), new Vector3(0f, 0.012f, -0.134f)),
            _ => (new Vector3(0.110f, -0.030f, 0f), new Vector3(0f, 0.060f, 0f))
        };

        /// <summary>Nobody sleeps in a hat: it comes off with the hand and hangs on the post by the pillow. The turn is that of whoever wears it.</summary>
        private (Vector3 at, Quaternion turn) Cap(float off)
        {
            var worn = _hat.parent.TransformPoint(_hatAt);
            var face = Facing;
            if (off <= Takes) return (worn, face);
            var bed = Quaternion.Euler(0f, _perch.LieYaw, 0f);
            var side = Mathf.Sign(Vector3.Dot(_perch.Stance - _perch.Lie, bed * Vector3.right));
            var post = _perch.Lie + bed * new Vector3(side * _perch.Half, 0f, -1.02f);
            post.y = _floor + _seatTop + 0.568f;
            // Its right side, where the hand has it, looks to whoever hung it there.
            var near = Flat(Shelf - post).normalized;
            var hung = Quaternion.LookRotation(Vector3.Cross(near, Vector3.up), Vector3.up) * Quaternion.Euler(4f, 0f, -7f);
            var there = post - hung * Rim.crown;
            if (off >= Leaves) return (there, hung);
            float a = Rise(off, Takes, 0.50f), b = Rise(off, 0.40f, Leaves);
            var up = worn + (Vector3.up * (Elder ? 0.15f : 0.19f) + Way(0.05f, 0f, 0.07f)) * (a * _scale);
            return (Vector3.Lerp(up, there, b) + (Vector3.up * 0.04f + Way(0.10f, 0f, 0.13f) * _scale) * Mathf.Sin(b * Mathf.PI), Quaternion.Slerp(face, hung, b));
        }

        private void Hat()
        {
            if (_hat == null) return;
            _hat.localRotation = _hatRest;
            _hat.localPosition = _hatAt;
            var off = Bare;
            if (off <= Takes) return;
            var (at, turn) = Cap(off);
            _hat.SetPositionAndRotation(at, turn * Quaternion.Inverse(Facing) * _hat.rotation);
        }

        private Vector3 _hatAt;

        private Quaternion Loin => _hips.rotation * _hipsFrame;
        private Quaternion Bib => _chest.rotation * _chestFrame;

        /// <summary>Where the thing of the hand waits for the morning.</summary>
        private (Vector3 at, Quaternion turn) Stowed(CampCraft.Prop kind)
        {
            switch (kind)
            {
                case CampCraft.Prop.Pipe:
                {
                    var loin = Loin;
                    return (_hips.position + loin * (new Vector3(0.085f, 0.085f, 0.158f) * _scale), loin * Quaternion.LookRotation(new Vector3(-0.9f, 0f, 0.35f), new Vector3(0.28f, 0.95f, 0.05f)));
                }
                case CampCraft.Prop.Lollipop:
                {
                    // Asleep it has slipped to the bottom of the pocket, away from his ear.
                    var bib = Bib;
                    return (_chest.position + bib * (new Vector3(0.030f, -0.045f - 0.16f * Rise(_abed, 0.85f, 1f), 0.128f - 0.02f * Rise(_abed, 0.85f, 1f)) * (_scale / 0.75f)), bib * Quaternion.LookRotation(Vector3.forward, new Vector3(0.14f, 0.98f, 0.05f)));
                }
                default:
                {
                    var bed = Quaternion.Euler(0f, _perch.LieYaw, 0f);
                    var side = Mathf.Sign(Vector3.Dot(_perch.Stance - _perch.Lie, bed * Vector3.right));
                    var at = _perch.Lie + bed * new Vector3(side * (_perch.Half - 0.10f), 0f, 0.42f);
                    at.y = _floor + _seatTop + 0.045f;
                    return (at, bed * Quaternion.LookRotation(Vector3.up, new Vector3(-side * 0.4f, 0f, 0.9f)));
                }
            }
        }

        /// <summary>The hand takes the thing to its place, leaves it and comes back.</summary>
        private void PutAway()
        {
            if (!Stows || _stow <= 0f || _stow >= 1f || Step == Phase.Settled) return;
            var (rest, hangs, elbow) = Hanging(_right);
            // From the side of the body straight to the thing and back, without a stop in the air.
            void Take(Vector3 at, Quaternion turn, Vector3 pole, float k)
            {
                (_right.Busy, _right.At, _right.Turn, _right.Pole) = (true, Vector3.Lerp(rest, at, k) + Way(0.05f, 0f, 0.05f) * Mathf.Sin(k * Mathf.PI), Quaternion.Slerp(hangs, turn, k), Vector3.Slerp(elbow, pole, k));
            }
            if (_blade != null)
            {
                var (at, turn) = Blade(_stow);
                var hilt = turn * Vector3.up;
                var there = at + hilt * 0.13f;
                var fist = Turned(hilt, Vector3.Slerp(Way(-0.75f, 0.2f, -0.5f), Way(-0.55f, 0f, 0.85f), Rise(_stow, Takes, 0.55f))) * Quaternion.Inverse(Slant);
                var bow = Vector3.Slerp(Way(0.75f, 0.55f, 0.55f), Way(0.85f, -0.8f, -0.2f), Rise(_stow, Takes, 0.55f));
                Take(there, fist, bow, Rise(_stow, 0f, Takes) * (1f - Rise(_stow, Leaves, 1f)));
                return;
            }
            var off = Bare;
            if (off >= 1f) return;
            if (off > 0f)
            {
                var (cap, worn) = Cap(off);
                // The hand arrives open, takes the brim, and lets go only when the hat hangs.
                _right.Pose = off > Takes - 0.07f && off < Leaves + 0.03f ? Fingers.Pinch : Fingers.Offer;
                // The body goes along to a post that is far.
                _bear.Lean += (Elder ? 9f : 3f) * Rise(off, 0.40f, Leaves) * (1f - Rise(off, Leaves, 1f));
                // Fingertips on the brim and the thumb under it, from beside the ear as from beside the post: one hold for the whole way.
                var (nip, lie) = _nip;
                // Low down the hand comes over the brim, or the wrist would break.
                var hand = worn * Turned(Vector3.back, Vector3.left) * Quaternion.AngleAxis(-30f * Rise(off, Takes, Leaves), Vector3.up) * Quaternion.Inverse(lie);
                Take(cap + worn * Rim.brim + hand * (_right.Fist - nip), hand * _right.Hold, Vector3.Slerp(Way(0.85f, -0.60f, 0.05f), Way(0.55f, -0.60f, -0.60f), Rise(off, Takes, Leaves)), Rise(off, 0f, Takes - 0.05f) * (1f - Rise(off, Leaves + 0.07f, 1f)));
                return;
            }
            if (!_keeps.HasValue) return;
            var (place, lies) = Stowed(_keeps.Value);
            Take(place, lies * Quaternion.Inverse(Set(_keeps.Value)), Way(0.85f, -0.75f, -0.35f), Rise(Kept, 0f, 0.46f) * (1f - Rise(Kept, 0.54f, 1f)));
        }

        private float _clear;

        /// <summary>A leg that goes back takes the point of the blade along: it stands off the thigh, and comes back slower than it went.</summary>
        private void Yield(float dt)
        {
            _clear = _snap ? 0f : _clear * Mathf.Exp(-0.9f * dt);
            var was = _clear;
            _clear = 0f;
            var (at, turn) = Blade(0f);
            Vector3 down = turn * Vector3.down, outward = turn * Vector3.back;
            var most = 0f;
            for (var s = 0.56f; s < 1.13f; s += 0.07f)
                for (var leg = 0; leg < 2; leg++)
                {
                    Vector3 p = at + down * s, a = _thigh[leg].position, along = _shin[leg].position - a;
                    var t = Mathf.Clamp01(Vector3.Dot(p - a, along) / along.sqrMagnitude);
                    var off = p - a - along * t;
                    var over = Vector3.Dot(off, outward);
                    var aside = Mathf.Max(0f, Vector3.ProjectOnPlane(off - outward * over, along).magnitude - 0.045f);
                    // Trousers and the tail of the coat between them.
                    var round = Mathf.Lerp(0.150f, 0.128f, t);
                    if (aside < round) most = Mathf.Max(most, (Mathf.Sqrt(round * round - aside * aside) - over) / (s - Strap));
                }
            _clear = Mathf.Max(was, Mathf.Min(Mathf.Atan(most) * Mathf.Rad2Deg, 16f));
        }

        /// <summary>On the back, off over the shoulder to the side, and against the wall.</summary>
        private (Vector3 at, Quaternion turn) Blade(float stow)
        {
            // The upper strap is sewn to the baldric and the lower one to the belt, so it lies along the back however he bends.
            Vector3 top = _chest.position + _chest.rotation * _bladeAt, low = _hips.position + _hips.rotation * _bladeLow;
            var body = Quaternion.Slerp(Loin, Bib, 0.5f);
            var behind = body * Vector3.back;
            // Hips and shoulders turn against each other at each step; the blade does not wag with them.
            var across = body * Vector3.right;
            low += across * (0.85f * (Vector3.Dot(top - low, across) - 0.57f * Vector3.ProjectOnPlane(top - low, across).magnitude));
            // Bent, the back is rounder than the blade is straight.
            var round = behind * Mathf.Clamp(0.075f * Mathf.Deg2Rad * Vector3.Angle(Loin * Vector3.up, Bib * Vector3.up), 0f, 0.022f);
            // The upper strap holds the blade to the shoulders; what the curve needs is given lower down.
            top += round * 0.25f;
            low += round;
            var slung = Quaternion.LookRotation(Vector3.ProjectOnPlane(-behind, top - low), top - low);
            if (stow <= Takes) slung = Quaternion.AngleAxis(_clear, slung * Vector3.right) * slung;
            var worn = top + slung * Vector3.up * Strap;
            if (stow <= Takes) return (worn, slung);
            var bed = Quaternion.Euler(0f, _perch.LieYaw, 0f);
            var side = Mathf.Sign(Vector3.Dot(_perch.Stance - _perch.Lie, bed * Vector3.right));
            var wall = _perch.Lie + bed * new Vector3(side * 0.50f, 0f, 1.42f);
            wall.y = _perch.Lie.y + 1.22f;
            var leant = bed * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-9f, 0f, 3f);
            if (stow >= Leaves) return (wall, leant);
            var aside = Here(0.46f, 1.40f, 0.06f);
            var upright = transform.rotation * Quaternion.Euler(0f, 90f, 0f);
            float a = Rise(stow, Takes, 0.56f), b = Rise(stow, 0.50f, Leaves);
            var at = Vector3.Lerp(worn, aside, a) + (Way(0.10f, 0.22f, -0.10f) * Mathf.Sin(a * Mathf.PI));
            return (Vector3.Lerp(at, wall, b), Quaternion.Slerp(Quaternion.Slerp(slung, upright, a), leant, b));
        }
    }
}
