using UnityEngine;
using Zeldexile.Combat;

namespace Zeldexile.Player
{
    /// <summary>
    /// Lock-on. A tap of the guard button holds the view and the hero's shoulders on one creature until it falls, gets
    /// away or the button is tapped again. Held down, the button raises the shield and locks only while it is held. A
    /// flick of the mouse or of the right stick passes the lock to the creature on that side; when the locked one falls,
    /// the next that is fighting takes its place. With nobody to lock, the view goes back behind the hero.
    /// </summary>
    public sealed class PlayerTargeting : MonoBehaviour
    {
        public PlayerInputReader Input;
        public Camera ViewCamera;

        [SerializeField] private float acquireRange = 22f;
        [SerializeField] private float loseRange = 34f;
        [SerializeField] private float maxAngle = 70f;

        /// <summary>Closer than this (m), a creature that is fighting can be locked even from behind.</summary>
        private const float Beset = 6f;
        /// <summary>A creature that is already fighting can be locked from this far (m): the great ones notice the hero before he is in reach.</summary>
        private const float FightRange = 28f;
        /// <summary>How far (m) the lock jumps by itself after a kill, and how long it stays on the fall first.</summary>
        private const float NextRange = 14f, FallSeconds = 0.45f;
        /// <summary>A target behind a wall or a hill is kept this long.</summary>
        private const float HiddenSeconds = 2.5f;
        /// <summary>A tap this soon after the lock moved on by itself was meant for the lock before it.</summary>
        private const float HandedSeconds = 0.35f;
        /// <summary>A moment on a wall or under the glider does not end the fight.</summary>
        private const float AwaySeconds = 0.4f;
        private const float Beat = 0.2f;

        public EnemyBrain Target { get; private set; }
        /// <summary>
        /// The hero can turn to the target. One that clings to him turns with him: following it, he and the view would spin.
        /// One that goes under the ground is lost from sight, and passes right below him: the lock waits for it to come out.
        /// </summary>
        public bool Faced => Target != null && !Target.IsLatched && !Target.IsBuried;
        /// <summary>The target has just fallen and the lock is about to move on: the hero is still in the fight.</summary>
        internal bool Passing => _next >= 0f && (_motor == null || !_motor.BowAiming);
        /// <summary>Who the button would lock right now.</summary>
        public EnemyBrain Candidate { get; private set; }
        /// <summary>There is somebody else in sight to pass the lock to.</summary>
        public bool HasOthers { get; private set; }
        /// <summary>Seconds since this target was locked.</summary>
        public float Age { get; private set; }

        private readonly RaycastHit[] _hits = new RaycastHit[12];
        private PlayerMotor _motor;
        private PlayerCombat _combat;
        // What letting go of the button does to the lock, settled as it goes down: a tap ends a lock that was there, a hold
        // ends only the one it made. The wait for the next creature counts as a lock that is there.
        private bool _pressed, _tapEnds, _holdEnds, _handed;
        // A sweep made while the blow button is down waits to know whether that was a blow or the bow.
        private int _shift;
        private float _hidden, _away, _beat, _next = -1f;

        /// <summary>Where the eyes and the first aim of the bow go: the middle of the body.</summary>
        public static Vector3 Chest(EnemyBrain e) => e.transform.position + Vector3.up * (e.BarHeight * 0.55f);

        private Vector3 Eyes => transform.position + Vector3.up * 1.5f;

        private void Update()
        {
            var dt = PlayerInputReader.PresentationDelta;
            Age += dt;
            if (_motor == null) TryGetComponent(out _motor);
            if (_combat == null) TryGetComponent(out _combat);
            var free = CanLock();
            _away = free ? 0f : _away + dt;
            if (_away > AwaySeconds) _next = -1f;
            // With the bow drawn the player is the one who aims.
            var aiming = _motor != null && _motor.BowAiming;

            if (Target != null)
            {
                if (Target.Health.IsDead)
                {
                    Target = null;
                    _next = FallSeconds;
                }
                else if (_away > AwaySeconds || !Target.isActiveAndEnabled || (Target.transform.position - transform.position).sqrMagnitude > loseRange * loseRange)
                    Target = null;
            }

            if (Input.LockPressed)
            {
                var fresh = Target == null;
                _pressed = true;
                _tapEnds = !fresh && !(_handed && Age < HandedSeconds);
                // Pressed while the lock was moving on, it moves on now, and that is still the lock that was there.
                if (fresh && free && _next >= 0f) Take(Nearest(NextRange, 115f, true));
                _next = -1f;
                _holdEnds = fresh && Target == null;
                if (_holdEnds && free) Take(Nearest(acquireRange, maxAngle, false));
                if (fresh && Target == null && _motor != null && _motor.CameraRig != null) _motor.CameraRig.Recenter();
            }

            if (Input.LockReleased && _pressed)
            {
                _pressed = false;
                if (Input.LockTapped ? _tapEnds : _holdEnds)
                {
                    Target = null;
                    _next = -1f;
                }
            }

            if (_next >= 0f && !aiming && free && (_next -= dt) < 0f && Target == null)
            {
                Take(Nearest(NextRange, 115f, true));
                _handed = Target != null;
            }

            // The sweep that was already turning the view must not pass the lock on, nor the one that aims the bow.
            if (Input.LockShift != 0 && Age > 0.25f) _shift = Input.LockShift;
            if (Target == null || aiming || _combat != null && _combat.Aiming) _shift = 0;
            if (_shift != 0 && (_combat == null || !_combat.DrawingBow))
            {
                var side = _shift;
                _shift = 0;
                Take(Beside(side));
            }

            if ((_beat -= dt) > 0f) return;
            _beat = Beat;
            Candidate = Target == null && free && _next < 0f ? Nearest(acquireRange, maxAngle, false) : null;
            HasOthers = Target != null && (Beside(-1) != null || Beside(1) != null);
            if (Target == null) return;
            _hidden = Seen(Target) ? 0f : _hidden + Beat;
            if (_hidden >= HiddenSeconds) Target = null;
        }

        /// <summary>On a wall, in the air under the glider or swimming there is no fight to face.</summary>
        private bool CanLock()
        {
            if (_motor == null) return true;
            if (_motor.Character != null && _motor.Character.Health != null && _motor.Character.Health.IsDead) return false;
            return _motor.Current == PlayerMotor.State.Grounded || _motor.Current == PlayerMotor.State.Airborne;
        }

        private void Take(EnemyBrain enemy)
        {
            if (enemy == null || enemy == Target) return;
            Target = enemy;
            Age = _hidden = _beat = 0f;
            _next = -1f;
            _handed = false;
        }

        /// <summary>The hero was put somewhere else: he woke up at the start, or the console moved him.</summary>
        internal void Release()
        {
            Target = Candidate = null;
            _pressed = HasOthers = false;
            _shift = 0;
            _next = -1f;
        }

        private Vector3 Forward()
        {
            var forward = ViewCamera != null ? ViewCamera.transform.forward : transform.forward;
            forward.y = 0f;
            return forward;
        }

        private EnemyBrain Nearest(float range, float angleLimit, bool fighting)
        {
            EnemyBrain best = null;
            var bestScore = float.MaxValue;
            var forward = Forward();
            foreach (var enemy in EnemyBrain.Active)
            {
                if (enemy.Health.IsDead || fighting && !enemy.IsAware) continue;
                var to = enemy.transform.position - transform.position;
                var distance = to.magnitude;
                if (distance > (enemy.IsAware && !fighting ? Mathf.Max(range, FightRange) : range)) continue;
                // Whatever clings to the hero is shaken off, not faced.
                if (enemy.IsLatched || enemy.IsBuried) continue;
                to.y = 0f;
                var angle = Vector3.Angle(forward, to);
                if (angle > angleLimit && !(enemy.IsAware && distance < Beset)) continue;
                var score = distance + angle * 0.15f - (enemy.IsAware ? 4f : 0f);
                if (score >= bestScore || !Seen(enemy)) continue;
                bestScore = score;
                best = enemy;
            }

            return best;
        }

        /// <summary>The next creature to the left (-1) or to the right (+1) of the locked one, as the camera sees them.</summary>
        private EnemyBrain Beside(int side)
        {
            EnemyBrain best = null;
            var bestScore = float.MaxValue;
            var eye = ViewCamera != null ? ViewCamera.transform.position : transform.position;
            var axis = Target.transform.position - eye;
            axis.y = 0f;
            foreach (var enemy in EnemyBrain.Active)
            {
                if (enemy == Target || enemy.Health.IsDead) continue;
                var distance = (enemy.transform.position - transform.position).magnitude;
                if (distance > (enemy.IsAware ? Mathf.Max(acquireRange, FightRange) : acquireRange) || enemy.IsLatched || enemy.IsBuried) continue;
                var to = enemy.transform.position - eye;
                to.y = 0f;
                var angle = Vector3.SignedAngle(axis, to, Vector3.up) * side;
                if (angle < 0.5f || angle > 100f) continue;
                var score = angle + distance * 1.5f + (enemy.IsAware ? 0f : 25f);
                if (score >= bestScore || !Seen(enemy)) continue;
                bestScore = score;
                best = enemy;
            }

            return best;
        }

        /// <summary>Nothing solid between the hero's eyes, or the camera, and the creature. Other creatures do not count.</summary>
        private bool Seen(EnemyBrain enemy)
        {
            var chest = Chest(enemy);
            return Clear(Eyes, chest) || ViewCamera != null && Clear(ViewCamera.transform.position, chest);
        }

        private bool Clear(Vector3 from, Vector3 to)
        {
            var line = to - from;
            var length = line.magnitude;
            if (length < 0.01f) return true;
            var count = Physics.RaycastNonAlloc(from, line / length, _hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (_hits[i].collider.GetComponentInParent<Health>() == null) return false;
            return true;
        }
    }
}
