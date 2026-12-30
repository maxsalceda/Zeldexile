using System;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Combat
{
    /// <summary>
    /// The Bugio Ruivo's way of fighting, with its staff. On guard it circles its target, always facing it; one of the
    /// band goes in while the others wait around, taunting; it vaults in from afar, never does the same form twice in a
    /// row and often leaves with a flip backwards. Pine cones are for whoever is far or out of reach. The forms
    /// themselves (time, ground, reach) are in <see cref="BugioStaff"/>; nothing here touches another creature.
    /// </summary>
    public sealed partial class EnemyBrain
    {
        /// <summary>Beyond this it throws or runs (m); the ring of whoever waits and of whoever is about to go in (m).</summary>
        private const float FarFrom = 6.8f, WaitRing = 4.3f, NearRing = 3.0f;
        /// <summary>How far one of the band still counts as fighting beside it (m).</summary>
        private const float BandNear = 12f;

        private bool _staff, _lead;
        private int _formHit, _formsLeft, _cones, _sinceFlip, _hurts;
        private float _formShare = 1f, _guardUntil, _nextTaunt, _nextWaitThrow, _restUntil, _turnSide;
        /// <summary>The last two forms it did, and the one it is walking in to do.</summary>
        private StaffForm _lastForm, _formBefore, _nextForm;
        private Vector3 _prowlFrom;

        /// <summary>The form it is in the middle of, and for how long (s). The body plays its clip on this clock.</summary>
        public StaffForm Form { get; private set; }
        public float FormClock { get; private set; }
        public bool InForm => Form != StaffForm.None;
        /// <summary>Raised when a form begins, and at each of its contacts (which one, whether somebody was hit).</summary>
        public event Action<StaffForm> FormBegan;
        public event Action<StaffContact, bool> Landed;

        /// <summary>Calm and busy with something where it stands: no stroll for this long (s).</summary>
        internal void StayPut(float seconds) => _nextStroll = Mathf.Max(_nextStroll, Time.time + seconds);
        /// <summary>Stands where its stroll took it, with no plan to leave.</summary>
        internal bool AtEase => !IsAware && !IsSleeping && Stride.sqrMagnitude < 0.0001f;

        /// <summary>A capture asks for one form, whatever the distance.</summary>
        internal void Perform(StaffForm form) => BeginForm(form, Target != null ? Flat(Target.position - transform.position).magnitude : 3f);

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void SetupStaff()
        {
            _staff = true;
            _thrower = true;
            // The howl, and the staff spun once before the guard.
            _noticeSeconds = 1.75f;
            _recoverSeconds = 0.6f;
            _strollPace = 0.3f;
            moveSpeed = BugioStaff.RunPace;
            aggroRange = 20f;
            attackRange = 2.5f;
            attackCooldown = 1.3f;
            BarHeight = 1.95f;
            Noticed += () =>
            {
                _cones = UnityEngine.Random.Range(1, 3);
                _guardUntil = 0f;
                _nextTaunt = Time.time + UnityEngine.Random.Range(3f, 7f);
                _nextWaitThrow = Time.time + UnityEngine.Random.Range(4f, 8f);
            };
        }

        private void BeginForm(StaffForm form, float distance)
        {
            Form = form;
            FormClock = 0f;
            _formHit = 0;
            _formShare = form == StaffForm.Vault ? BugioStaff.VaultShare(distance) : 1f;
            _throwing = false;
            var contacts = BugioStaff.Of(form).Contacts;
            _windupEnds = contacts.Count > 0 ? Time.time + contacts[0].At : -1f;
            FormBegan?.Invoke(form);
        }

        private void BreakForm()
        {
            Form = StaffForm.None;
            _windupEnds = -1f;
        }

        /// <summary>Struck between its own blows it gives a step; struck again and again it does not stand and take it.</summary>
        private void FeelStaff()
        {
            if (!_staff || _health.IsDead || _health.Current <= 0f) return;
            if (InForm && (IsWindingUp || Form == StaffForm.Flip)) return;
            if (InForm) BreakForm();
            if (++_hurts < 3) _guardUntil = Mathf.Max(_guardUntil, Time.time + 0.4f);
            else
            {
                _hurts = 0;
                _guardUntil = 0f;
                if (!IsStunned && !_health.IsFrozen && OpenBehind()) BeginForm(StaffForm.Flip, 0f);
            }
        }

        /// <summary>Each frame, before anything else: a stagger ends the form, ice holds it where it is.</summary>
        private void KeepForm()
        {
            if (!InForm) return;
            if (IsStunned)
            {
                BreakForm();
                _hurts = 0;
            }
            else if (_health.IsFrozen) Rewind();
        }

        /// <summary>The warning, the perfect dodge and the slow motion read the wind-up: it ends with the next contact.</summary>
        private void Rewind()
        {
            var contacts = BugioStaff.Of(Form).Contacts;
            _windupEnds = _formHit < contacts.Count ? Time.time + contacts[_formHit].At - FormClock : -1f;
        }

        /// <summary>A form goes on: it follows its target until the last instant, covers its ground and strikes.</summary>
        private Vector3 GoOn(Vector3 toTarget, float distance, bool sameLevel, float dt)
        {
            var move = BugioStaff.Of(Form);
            var before = FormClock;
            FormClock += dt;
            var next = _formHit < move.Contacts.Count ? move.Contacts[_formHit].At : -1f;
            if (distance > 0.01f && (move.Contacts.Count == 0 || next > 0f && before < next - BugioStaff.Commit))
            {
                var eased = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget, Vector3.up), 1f - Mathf.Exp(-6f * dt));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, eased, 210f * dt);
            }

            while (_formHit < move.Contacts.Count && FormClock >= move.Contacts[_formHit].At)
            {
                var contact = move.Contacts[_formHit++];
                var hit = distance <= contact.Reach && sameLevel && _targetHealth != null && Vector3.Angle(transform.forward, toTarget) <= contact.Arc;
                Landed?.Invoke(contact, hit);
                if (hit) Strike(contact.Force);
                // A perfect guard throws the staff back.
                if (!IsStunned) continue;
                BreakForm();
                return Vector3.zero;
            }

            var metres = (move.Advance(FormClock) - move.Advance(before)) * _formShare;
            // It closes in, it does not walk into whoever it strikes.
            if (metres > 0f && Vector3.Dot(transform.forward, toTarget) > 0f)
                metres = Mathf.Min(metres, Mathf.Max(0f, distance - (BugioStaff.Closest)));
            Rewind();
            if (FormClock >= move.Seconds) EndForm(distance);
            return dt > 0f ? transform.forward * (metres / dt) : Vector3.zero;
        }

        private void EndForm(float distance)
        {
            var done = Form;
            BreakForm();
            if (done == StaffForm.Taunt) return;
            if (done == StaffForm.Flip) _sinceFlip = 0;
            else
            {
                _formBefore = _lastForm;
                _lastForm = done;
                _sinceFlip++;
                _hurts = 0;
                if (--_formsLeft <= 0) PassLead();
                if (distance < 2.8f && (_sinceFlip > 2 || UnityEngine.Random.value < 0.5f) && OpenBehind())
                {
                    BeginForm(StaffForm.Flip, distance);
                    return;
                }
            }

            // The older ones breathe less between two forms.
            _guardUntil = Time.time + UnityEngine.Random.Range(0.7f, 1.4f) - 0.12f * (int)Tier;
            _cones = UnityEngine.Random.Range(0, 2);
        }

        /// <summary>One goes in at a time. It keeps the front for two or three forms and leaves it to the next.</summary>
        private bool Leads(float distance)
        {
            foreach (var ally in Active)
                if (ally != this && ally._lead && Beside(ally))
                    return _lead = false;
            if (_lead) return true;
            foreach (var ally in Active)
            {
                if (ally == this || !Beside(ally) || Time.time < ally._restUntil) continue;
                if (Time.time < _restUntil || Flat(ally.Target.position - ally.transform.position).magnitude < distance) return false;
            }

            _formsLeft = UnityEngine.Random.Range(2, 4);
            return _lead = true;
        }

        private bool Beside(EnemyBrain ally) => ally._staff && ally.Target == Target && !ally._health.IsDead && ally.IsAware && !ally.IsStunned &&
            !ally._health.IsFrozen && Flat(ally.Target.position - ally.transform.position).sqrMagnitude < BandNear * BandNear;

        private void PassLead()
        {
            _lead = false;
            _restUntil = Time.time + 2.5f;
        }

        /// <summary>Aware, and in no form: throw, run in, circle on guard or begin a form.</summary>
        private Vector3 Spar(Vector3 toTarget, float distance, bool sameLevel, out bool watch)
        {
            watch = true;
            var toward = toTarget / Mathf.Max(0.01f, distance);
            var clear = distance < ThrowRange && ClearShot();
            // Up on a rock or across a gap: the staff does not get there.
            if (!sameLevel || Mathf.Abs(Target.position.y - transform.position.y) > 2.2f)
            {
                if (clear && Time.time >= _nextAttack) return Throw();
                if (clear && distance < FarFrom) return Prowl(toward, distance, WaitRing);
                watch = false;
                return distance > 1.5f ? Weave(toward) * moveSpeed : Vector3.zero;
            }

            var leads = Leads(distance);
            if (distance > FarFrom)
            {
                if (leads && _cones > 0 && clear && Time.time >= _nextAttack)
                {
                    _cones--;
                    return Throw();
                }

                watch = false;
                return Weave(toward) * moveSpeed;
            }

            if (!leads)
            {
                if (distance > 5.6f)
                {
                    watch = false;
                    return Weave(toward) * moveSpeed;
                }

                if (distance > 3.4f && Time.time >= _nextTaunt)
                {
                    _nextTaunt = Time.time + UnityEngine.Random.Range(7f, 13f);
                    foreach (var ally in Active) if (ally != this && Beside(ally)) ally._nextTaunt = Mathf.Max(ally._nextTaunt, Time.time + 3.5f);
                    BeginForm(StaffForm.Taunt, distance);
                    return Vector3.zero;
                }

                if (clear && distance > 3.6f && Time.time >= _nextWaitThrow)
                {
                    _nextWaitThrow = Time.time + UnityEngine.Random.Range(7f, 12f);
                    return Throw();
                }

                return Prowl(toward, distance, WaitRing);
            }

            if (Time.time < _guardUntil) return Prowl(toward, distance, distance > WaitRing ? WaitRing : NearRing);
            // It strikes at what it faces.
            if (Vector3.Angle(transform.forward, toTarget) < 30f)
            {
                if (_nextForm == StaffForm.None || !BugioStaff.Within(_nextForm, distance, clear))
                    _nextForm = BugioStaff.Choose(distance, _lastForm, _formBefore, clear, UnityEngine.Random.value);
                if (_nextForm != StaffForm.None && BugioStaff.Suits(_nextForm, distance))
                {
                    var form = _nextForm;
                    _nextForm = StaffForm.None;
                    BeginForm(form, distance);
                    return Vector3.zero;
                }
            }

            if (distance > 4.2f)
            {
                watch = false;
                return Weave(toward) * moveSpeed;
            }

            return distance > 1.9f ? Weave(toward) * BugioStaff.StepPace : Vector3.zero;
        }

        private Vector3 Throw()
        {
            _throwing = true;
            BeginAttack();
            return Vector3.zero;
        }

        /// <summary>On guard: sideways round the target, eyes on it, a step nearer or farther to keep the distance.</summary>
        private Vector3 Prowl(Vector3 toward, float distance, float ring)
        {
            var move = Vector3.Cross(Vector3.up, toward) * (_side * 0.8f) + toward * Mathf.Clamp((distance - ring) * 1.2f, -1f, 1f);
            foreach (var ally in Active)
            {
                if (ally == this || ally._health.IsDead) continue;
                var apart = Flat(transform.position - ally.transform.position);
                var gap = apart.magnitude;
                if (gap > 2.4f || gap < 0.01f) continue;
                move += apart / gap * (2.4f - gap);
                if (Vector3.Dot(move, apart) < 0f && Time.time >= _turnSide) ChangeSide();
            }

            // A trunk in the way, or long enough on this side: the other way round.
            if (Time.time >= _turnSide && (Blocked(move.normalized, 0.9f) || Flat(transform.position - _prowlFrom).sqrMagnitude > 9f && UnityEngine.Random.value < 0.02f)) ChangeSide();
            return Vector3.ClampMagnitude(move, 1f) * BugioStaff.StepPace;
        }

        private void ChangeSide()
        {
            _side = -_side;
            _turnSide = Time.time + 0.9f;
            _prowlFrom = transform.position;
        }

        /// <summary>The way ahead, or the nearest one to it that passes beside the trunks.</summary>
        private Vector3 Weave(Vector3 way)
        {
            if (!Blocked(way, 1.9f)) return way;
            for (var turn = 28f; turn < 90f; turn += 28f)
            {
                var first = Quaternion.Euler(0f, turn * _side, 0f) * way;
                if (!Blocked(first, 1.9f)) return first;
                var second = Quaternion.Euler(0f, -turn * _side, 0f) * way;
                if (Blocked(second, 1.9f)) continue;
                _side = -_side;
                return second;
            }

            return way;
        }

        private static readonly RaycastHit[] Trunks = new RaycastHit[8];

        /// <summary>Something that is no creature stands this near in that way, at the height of its chest.</summary>
        private bool Blocked(Vector3 way, float metres)
        {
            if (way == Vector3.zero) return false;
            var count = Physics.SphereCastNonAlloc(transform.position + Vector3.up * 0.95f, 0.36f, way, Trunks, metres, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (Trunks[i].collider.GetComponentInParent<Health>() == null) return true;
            return false;
        }

        /// <summary>Room for the flip: nothing behind it, and ground to land on.</summary>
        private bool OpenBehind()
        {
            var far = -BugioStaff.Of(StaffForm.Flip).Travel;
            var back = -transform.forward;
            if (Blocked(back, far + 0.3f)) return false;
            foreach (var ally in Active)
            {
                if (ally == this || ally._health.IsDead) continue;
                if (Flat(ally.transform.position - (transform.position + back * far)).sqrMagnitude < 1.2f * 1.2f) return false;
            }

            return Physics.Raycast(transform.position + back * far + Vector3.up * 1.2f, Vector3.down, 2.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
    }
}
