using System;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.Combat
{
    /// <summary>
    /// How the Ipupiara behaves. It waits in the deep; somebody on the sand brings it in, fin first, walking up from the sea to
    /// the edge of the water, where it goes under the ground. From then on it hunts from below: the sand rises over it, trembles
    /// under him and bursts. Above the ground it bites, lunges and sweeps with its tail; when it tires of that it goes under
    /// again, to come out below him or, in the air, before his eyes. Whoever is out of its reach finds nothing to strike at:
    /// it stays under, and in the end goes back to the sea and heals.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed partial class IpupiaraMind : BossMind
    {
        public enum Stage { Hidden, Swim, Rise, Wade, Dive, Tunnel, Tremble, Burst, Breach, Rage, Fight, Blow, Down, Away }

        /// <summary>Height of the line between back and fin (m): swimming, what is above it breaks the surface, of the sea or of the sand.</summary>
        private const float Draught = 3.05f;
        private const int Skin = 2;
        /// <summary>How far under the ground nothing of it is left to see (m).</summary>
        private const float Deep = 5.2f;
        private const float HeroRadius = 0.32f;
        /// <summary>Cheated of its prey, it does not come back at the first step on the sand (s).</summary>
        private const float Sulks = 25f;

        private EnemyBrain _brain;
        private IpupiaraActor _actor;
        private CharacterController _controller;
        private RegionWorld _world;
        private PlayerMotor _motor;
        private CharacterController _heroBody;
        private Health _life;
        private IDamageInterceptor _shield;

        private float _clock, _pause, _above, _poise, _lost, _unreached, _pace, _side = 1f, _hurry, _calmUntil;
        private bool _furious, _leaving, _met;
        private int _chain;
        private DeepBlow _blow;
        private DeepPlan? _last, _asked, _next;
        private bool _show;
        // Under the ground: where it is, which way it goes, how fast and how deep.
        private Vector3 _at, _way = Vector3.back;
        private float _swim, _dip;
        // Where it comes out, and the way it leaps.
        private Vector3 _hole, _leap = Vector3.forward;
        private bool _settled;
        private float _lunge;

        public Stage Now { get; private set; } = Stage.Hidden;
        public override EnemyBrain Brain => _brain;
        public override bool Fighting => Now >= Stage.Rise && Now != Stage.Away && !_brain.Health.IsDead;
        /// <summary>It is after him, from the moment it leaves the deep.</summary>
        private bool Hunting => Now != Stage.Hidden && Now != Stage.Away;
        internal override string Title => "Ipupiara, o Demônio d'Água";
        internal override bool Carries => !_controller.enabled;
        internal override bool Buried => Now <= Stage.Swim || Now == Stage.Tunnel || Now == Stage.Tremble || Now == Stage.Away || Now == Stage.Dive && _clock > 1.3f;
        public bool Furious => _furious;
        public DeepMove Move => _blow.Move;
        public IpupiaraActor Body => _actor;
        /// <summary>The place it is coming out of, or came out of last.</summary>
        public Vector3 Hole => _hole;
        /// <summary>Holds it to what it is asked for: it makes no choice of its own.</summary>
        internal bool Obeying { get; set; }

        /// <summary>Something of it reached the hero (true when his shield took it).</summary>
        public event Action<string, bool> Reached;

        private float Tempo => _furious ? 1.14f : 1f;

        internal void Setup(EnemyBrain brain, IpupiaraActor actor, RegionWorld world)
        {
            _brain = brain;
            _actor = actor;
            _world = world;
            _controller = brain.GetComponent<CharacterController>();
            brain.Mind = this;
            brain.Health.Defense = Skin;
            brain.Health.Unfreezable = true;
            brain.Health.Damaged += OnHurt;
            brain.Health.Died += OnDied;
            brain.Revived += Forget;
            Hide();
        }

        /// <summary>A capture asks for something; it comes as soon as the beast is free.</summary>
        internal void Ask(DeepPlan plan)
        {
            _asked = plan;
            _pause = 0f;
        }

        /// <summary>A capture puts it on its feet, calm or furious, without the way there.</summary>
        internal void Stand(Vector3 feet, float yaw, bool furious)
        {
            Go(Stage.Fight);
            _met = true;
            _furious = furious;
            _above = _pause = _pace = _hurry = _lost = _unreached = 0f;
            _chain = 0;
            _asked = _next = _last = null;
            _leaving = false;
            feet.y = Floor(feet);
            Ground(feet, Quaternion.Euler(0f, yaw, 0f));
            _actor.Stop(0f);
            _actor.Shown = true;
            _actor.Snap();
        }

        // ---------------------------------------------------------------- places

        private float Floor(Vector3 at) => _world.GroundY(at);
        private float Over(Vector3 at) => Floor(at) - _world.Origin.y;
        private Vector3 Spot(float u, float v)
        {
            var at = _world.Origin + new Vector3(u, 0f, v);
            at.y = Floor(at);
            return at;
        }

        private bool InArena(Vector3 at, float margin) => IpupiaraFight.InArena(at.x - _world.Origin.x, at.z - _world.Origin.z, margin);

        /// <summary>Sand it can stand on: inside its beach, neither up the dune nor out of its depth.</summary>
        private bool Good(Vector3 at, float margin)
        {
            var over = Over(at);
            return InArena(at, margin) && over <= IpupiaraFight.Highest && over >= -IpupiaraFight.Deepest;
        }

        private static readonly Collider[] Things = new Collider[12];

        /// <summary>Room for its body between trees, rocks and the wreck.</summary>
        private bool Fits(Vector3 at, Vector3 way)
        {
            var up = Vector3.up * 1.9f;
            var count = Physics.OverlapCapsuleNonAlloc(at + up - way * 1.6f, at + up + way * 2.8f, 1.05f, Things, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (!Things[i].transform.IsChildOf(transform) && Things[i].GetComponentInParent<EnemyBrain>() == null && Things[i].bounds.max.y > at.y + 0.9f && !Things[i].name.StartsWith("Setor")) return false;
            return true;
        }

        private Vector3 Feet => _motor != null ? _motor.Feet : _brain.Target.position;

        /// <summary>He stands on its beach, on the ground itself: not swimming out, not up a rock or on the wreck.</summary>
        private bool Reachable()
        {
            var at = _brain.Target.position;
            if (!InArena(at, -2.5f) || Over(at) > IpupiaraFight.Highest + 0.8f || Over(at) < -1.7f) return false;
            if (_motor == null) return true;
            return !(_motor.IsGrounded || _motor.Current == PlayerMotor.State.Climbing) || Feet.y - Floor(at) < 1.1f;
        }

        private void Ground(Vector3 at, Quaternion facing)
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(at, facing);
            _controller.enabled = true;
            _actor.Solid = true;
            _actor.Afloat = 0f;
        }

        /// <summary>Its body is moved by the mind alone, through water and ground.</summary>
        private void Loose(bool solid)
        {
            _controller.enabled = false;
            _actor.Solid = solid;
        }

        private void Hide()
        {
            Now = Stage.Hidden;
            Loose(false);
            _actor.Shown = false;
            _actor.Turning = 0f;
            _actor.Fury = 0f;
            _actor.Tempo = 1f;
            _actor.Stop(0f);
            _actor.Wet = 1f;
            _actor.Sand = 0f;
            _brain.WindDown();
            _brain.Health.HealFully();
            _furious = _leaving = _met = false;
            _above = _pause = _poise = _lost = _unreached = _hurry = 0f;
            _chain = 0;
            _asked = _next = _last = null;
            transform.SetPositionAndRotation(_brain.Home, Quaternion.Euler(0f, IpupiaraFight.RiseYaw, 0f));
        }

        private void Go(Stage stage)
        {
            _brain.WindDown();
            Now = stage;
            _clock = 0f;
        }

        // ---------------------------------------------------------------- thought

        internal override Vector3 Think(float dt)
        {
            _actor.Turning = 0f;
            _actor.Tempo = Tempo;
            var target = _brain.Target;
            if (target == null) return Vector3.zero;
            Know(target);
            var before = _clock;
            _clock += dt * Tempo;
            _pause -= dt;
            _poise = Mathf.Max(0f, _poise - dt * 2.5f);
            _hurry = Mathf.Max(0f, _hurry - dt);
            _brain.Health.Defense = Now == Stage.Down ? 0 : Skin;
            var to = target.position - transform.position;
            to.y = 0f;
            var distance = to.magnitude;

            _brain.Health.Untouchable = Buried;
            if (Hunting)
            {
                _brain.Heed(3f);
                var fromMiddle = target.position - Spot(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV);
                var gone = _life == null || _life.IsDead || _life.Untouchable || new Vector2(fromMiddle.x, fromMiddle.z).magnitude > IpupiaraFight.Leash;
                _lost = gone ? _lost + dt : 0f;
                _unreached = Reachable() ? 0f : _unreached + dt;
                if (!_leaving && !Obeying && (_lost > (_life != null && _life.IsDead ? 2.2f : 5f) || Now == Stage.Tunnel && _unreached > 12f)) _leaving = true;
            }

            var fury = _furious ? 1f : Now == Stage.Rise || Now == Stage.Rage || Now == Stage.Burst || Now == Stage.Breach ? 0.75f : Now == Stage.Blow ? 0.4f : 0.12f;
            _actor.Fury = Mathf.MoveTowards(_actor.Fury, fury, dt * 1.6f);
            _actor.Regard = Fighting && !Buried ? Feet + Vector3.up * 1.2f : (Vector3?)null;
            switch (Now)
            {
                case Stage.Hidden: return Wait();
                case Stage.Swim: return Swim(dt);
                case Stage.Rise:
                    _actor.Drip(1f - _clock / IpupiaraFight.RoarSeconds);
                    if (before < IpupiaraFight.RoarAt && _clock >= IpupiaraFight.RoarAt) Bellow();
                    if (_clock >= IpupiaraFight.RoarSeconds - 0.25f) Go(Stage.Wade);
                    return Vector3.zero;
                case Stage.Wade: return Wade(dt);
                case Stage.Dive: return Dive(before);
                case Stage.Tunnel: return Tunnel(dt);
                case Stage.Tremble: return Tremble(before, dt);
                case Stage.Burst: return Burst(before);
                case Stage.Breach: return Breach(before);
                case Stage.Rage:
                    Turn(to, 60f, dt);
                    if (before < IpupiaraFight.RoarAt && _clock >= IpupiaraFight.RoarAt) Bellow();
                    if (_clock < IpupiaraFight.RoarSeconds - 0.3f) return Vector3.zero;
                    // Furious, it goes under at once, and comes out twice in a row.
                    _chain = 2;
                    _show = false;
                    GoUnder();
                    return Vector3.zero;
                case Stage.Fight: return Fight(to, distance, dt);
                case Stage.Blow: return Strike(to, distance, before, dt);
                case Stage.Down:
                    if (_clock < IpupiaraFight.DazedSeconds * Tempo) return Vector3.zero;
                    _actor.Release();
                    _pause = 0.5f;
                    _above = 99f;
                    Go(Stage.Fight);
                    return Vector3.zero;
                default: return Away(dt);
            }
        }

        private void Know(Transform target)
        {
            if (_life != null) return;
            _life = target.GetComponent<Health>();
            _shield = target.GetComponent<IDamageInterceptor>();
            _motor = target.GetComponent<PlayerMotor>();
            _heroBody = target.GetComponent<CharacterController>();
        }

        // ---------------------------------------------------------------- out of the sea

        private Vector3 Wait()
        {
            if (Obeying || Time.time < _calmUntil || _life == null || _life.IsDead || _life.Untouchable) return Vector3.zero;
            var from = _brain.Target.position - Spot(IpupiaraFight.DiveU, IpupiaraFight.DiveV);
            if (new Vector2(from.x, from.z).magnitude > IpupiaraFight.Notice || Over(_brain.Target.position) > 9f || _motor != null && _motor.IsGrounded && Feet.y - Floor(Feet) > 1.1f) return Vector3.zero;
            Come();
            return Vector3.zero;
        }

        /// <summary>It heard steps on the sand.</summary>
        internal void Come()
        {
            _brain.Heed(3f);
            _met = false;
            _swim = 2f;
            Go(Stage.Swim);
            Loose(false);
            transform.SetPositionAndRotation(_brain.Home + Vector3.down * 3f, Quaternion.Euler(0f, IpupiaraFight.RiseYaw, 0f));
            _actor.Afloat = 1f;
            _actor.Stop(0f);
            _actor.Shown = true;
            _actor.Snap();
        }

        private Vector3 Swim(float dt)
        {
            var goal = Spot(IpupiaraFight.RiseU, IpupiaraFight.RiseV);
            var way = goal - transform.position;
            way.y = 0f;
            var gap = way.magnitude;
            var speed = Mathf.Lerp(IpupiaraFight.WalkSpeed, IpupiaraFight.SwimSpeed, Mathf.InverseLerp(1.5f, 13f, gap));
            _swim = Mathf.MoveTowards(_swim, speed, dt * 4f);
            Turn(gap > 3f ? way : Quaternion.Euler(0f, IpupiaraFight.RiseYaw, 0f) * Vector3.forward, 40f, dt);
            var step = gap > 0.01f ? way / gap * Mathf.Min(gap, _swim * dt) : Vector3.zero;
            var at = transform.position + step;
            var floor = Floor(at);
            SandBlast.DepthAt(new Vector3(at.x, floor, at.z), out var surface);
            // Only the fin at first; the back comes out as the bottom rises under it.
            var under = Mathf.Lerp(1.5f, 0f, Mathf.SmoothStep(0f, 1f, _clock / 2.6f));
            var height = Mathf.Max(surface - Draught - under, floor - 0.35f * Mathf.InverseLerp(2f, 14f, gap));
            at.y = Mathf.Lerp(transform.position.y, height, 1f - Mathf.Exp(-4f * dt));
            transform.position = at;
            _actor.Afloat = Mathf.Max(Mathf.InverseLerp(1.2f, 8f, gap), Mathf.InverseLerp(0.1f, 0.7f, at.y - floor));
            _actor.Break(_swim, dt);
            if (_leaving)
            {
                Go(Stage.Away);
                return Vector3.zero;
            }

            if (gap > 0.5f) return transform.forward * _swim;
            Loose(true);
            _actor.Afloat = 0f;
            _actor.Play(IpupiaraActor.Motion.Roar, 0.3f);
            SandBlast.Surge(transform.position + transform.forward * 0.6f, transform.forward, 7.5f, surface, 1.15f);
            _actor.Voice.Noise(IpupiaraVoice.Line.Splash, _actor.Head, 0.9f);
            Go(Stage.Rise);
            return Vector3.zero;
        }

        private void Bellow()
        {
            GameFeel.AddTrauma(0.55f * _actor.Near(48f));
            var mouth = _actor.Mouth;
            var floor = Floor(mouth);
            if (SandBlast.DepthAt(new Vector3(mouth.x, floor, mouth.z), out var surface) > 0.1f) SandBlast.Surge(transform.position + transform.forward * 1.2f, transform.forward, 6f, surface, 0.8f);
            else SandBlast.Gush(mouth, transform.forward * 4f, 0.9f, 12, 3);
        }

        private Vector3 Wade(float dt)
        {
            var facing = Quaternion.Euler(0f, IpupiaraFight.DiveYaw, 0f);
            var goal = Spot(IpupiaraFight.DiveU, IpupiaraFight.DiveV) - facing * Vector3.forward * IpupiaraFight.DiveAhead;
            var way = goal - transform.position;
            way.y = 0f;
            var gap = way.magnitude;
            // Struck, it does not turn on whoever struck it: it hurries to the sand.
            var speed = gap < 1.2f ? IpupiaraFight.WalkSpeed : _hurry > 0f ? 5.4f : IpupiaraFight.WalkSpeed * 1.3f;
            _pace = Mathf.MoveTowards(_pace, speed, dt * 5f);
            Turn(gap > 2.5f ? way : facing * Vector3.forward, 40f, dt);
            _actor.Turning = 0f;
            if (gap > 0.01f)
            {
                var at = transform.position + way / gap * Mathf.Min(gap, _pace * dt);
                at.y = Floor(at);
                transform.position = at;
            }

            if (_actor.Soaked > 0.15f) _actor.Break(_pace, dt);
            if (gap > 0.25f || Vector3.Angle(transform.forward, facing * Vector3.forward) > 6f) return transform.forward * _pace;
            _pace = 0f;
            _show = false;
            GoUnder();
            return Vector3.zero;
        }

        // ---------------------------------------------------------------- under the sand

        private void GoUnder()
        {
            Loose(true);
            _pace = 0f;
            var at = transform.position;
            at.y = Floor(at);
            transform.position = at;
            _hole = at + transform.forward * IpupiaraFight.DiveAhead;
            _hole.y = Floor(_hole);
            _actor.Play(IpupiaraActor.Motion.Dive, 0.16f);
            Go(Stage.Dive);
        }

        private bool Passed(float before, float moment) => before < moment && _clock >= moment;

        private Vector3 Dive(float before)
        {
            if (Passed(before, IpupiaraFight.DiveBreaks))
            {
                SandBlast.Burst(_hole, -transform.forward * 0.5f, 0.62f);
                _actor.Voice.Noise(IpupiaraVoice.Line.Dig, _hole, 1f);
                _actor.Voice.Noise(IpupiaraVoice.Line.Slam, _hole, 0.55f);
                GameFeel.AddTrauma(0.35f * _actor.Near(30f));
                _actor.Sand = Mathf.Max(_actor.Sand, 0.5f);
            }

            // It kicks the sand out behind it as it goes.
            if (_clock > IpupiaraFight.DiveBreaks && _clock < IpupiaraFight.DiveGone && Mathf.Floor(before / 0.07f) != Mathf.Floor(_clock / 0.07f))
                SandBlast.Gush(_hole + Side(0.9f), -transform.forward * 3.4f, 0.8f, 7, 5);
            if (_clock < IpupiaraFight.DiveGone) return Vector3.zero;
            Loose(false);
            _at = _hole;
            _way = transform.forward;
            _swim = 3f;
            _dip = Deep;
            _actor.Stop(0f);
            _actor.Afloat = 1f;
            _actor.Sand = 1f;
            _met = true;
            Follow();
            _actor.Snap();
            Go(Stage.Tunnel);
            return Vector3.zero;
        }

        private Vector3 Side(float most) => transform.right * UnityEngine.Random.Range(-most, most) + transform.forward * UnityEngine.Random.Range(-most, most) * 0.6f;

        /// <summary>The body goes under the ridge: only the tip of the fin cuts the sand.</summary>
        private void Follow()
        {
            _at.y = Floor(_at);
            transform.SetPositionAndRotation(_at + Vector3.down * _dip, Quaternion.LookRotation(_way));
            _actor.Shown = _dip < Deep - 0.05f;
        }

        private Vector3 Tunnel(float dt)
        {
            if (_leaving)
            {
                Go(Stage.Away);
                return Vector3.zero;
            }

            var hero = _brain.Target.position;
            var middle = Spot(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV);
            var open = Reachable() && (_life == null || !_life.IsDead);
            Vector3 goal;
            if (!open)
            {
                // He is where it cannot come out: it goes round and round, waiting.
                var turn = Time.time * 0.55f * _side;
                goal = middle + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * 13f;
            }
            else if (_show)
            {
                // The place of the great leap is chosen as it goes, before his eyes.
                if (!Staged(hero)) _show = false;
                goal = _hole;
            }
            else goal = hero;

            var to = goal - _at;
            to.y = 0f;
            var gap = to.magnitude;
            var top = IpupiaraFight.TunnelSpeed(_furious);
            _swim = Mathf.MoveTowards(_swim, open ? Mathf.Min(top, 3.5f + gap * 1.4f) : top * 0.6f, dt * 11f);
            if (gap > 0.05f) _way = Vector3.RotateTowards(_way, to / gap, 2.9f * dt, 0f).normalized;
            _at += _way * (_swim * dt);
            var near = open && gap < (_show ? 1.6f : 2.2f);
            // Up to its fin in the open; near him it sinks, and only the ridge is left, then only the tremor.
            _dip = Mathf.MoveTowards(_dip, near || gap < 4.2f && open ? Deep : Draught - 0.18f, dt * (near ? 7f : 3.2f));
            Follow();
            SandBlast.Plough(_at + _way * (near ? 0.6f : 2.5f), _way, near ? 0.5f : 1f);
            _actor.Voice.Rumble(0.55f + 0.3f * Mathf.InverseLerp(16f, 3f, gap));
            GameFeel.AddTrauma(0.012f * _actor.Near(14f));
            // Never the first instant: he sees the furrow come. And never without end.
            if (open && _clock > 0.9f && (near || _clock > 7f))
            {
                _hole = _show ? _hole : hero;
                _hole.y = Floor(_hole);
                _settled = false;
                Go(Stage.Tremble);
                _brain.WindUp((_show ? IpupiaraFight.BreachTrembles : IpupiaraFight.Trembles(_furious)) + IpupiaraFight.BurstBreaks);
            }

            return _way * _swim;
        }

        /// <summary>
        /// Where it leaps from so as to come down in front of him, facing him: the hole and the way of the leap. The nearer to
        /// where the player looks, the better: it is done to be seen.
        /// </summary>
        private bool Staged(Vector3 hero)
        {
            var view = Camera.main != null ? Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized : _brain.Target.forward;
            var best = float.MinValue;
            for (var i = 0; i < 24; i++)
            {
                var from = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                var land = hero + from * IpupiaraFight.BreachStops;
                var hole = land + from * IpupiaraFight.BreachBehind;
                if (!Good(land, 1f) || !InArena(hole, -4f) || Over(hole) > IpupiaraFight.Highest + 1f || Over(hole) < -1.8f || !Fits(land, -from)) continue;
                var score = Vector3.Dot(view, from) * 2f - (hole - _at).magnitude * 0.03f + (Vector3.Dot(from, -_leap) > 0.95f ? 0.6f : 0f);
                if (score <= best) continue;
                best = score;
                _hole = hole;
                _leap = -from;
            }

            return best > float.MinValue;
        }

        private Vector3 Tremble(float before, float dt)
        {
            var seconds = (_show ? IpupiaraFight.BreachTrembles : IpupiaraFight.Trembles(_furious)) * Tempo;
            var left = seconds - _clock;
            if (!_show && left > IpupiaraFight.Settles)
            {
                var hero = _brain.Target.position;
                hero.y = _hole.y;
                if (Good(hero, -2.5f)) _hole = Vector3.MoveTowards(_hole, hero, IpupiaraFight.TremorSpeed * dt);
            }
            else if (!_settled)
            {
                _settled = true;
                if (!_show) Aim();
            }

            _hole.y = Floor(_hole);
            _at = _hole;
            _dip = Deep;
            Follow();
            var rise = Mathf.Clamp01(_clock / seconds);
            // The sand hops, more and more, and the ground hums under his feet.
            if (Mathf.Floor(before / 0.06f) != Mathf.Floor(_clock / 0.06f))
            {
                var at = _hole + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * (UnityEngine.Random.Range(0.1f, 1f) * IpupiaraFight.BurstReach);
                SandBlast.Gush(at, Vector3.up * (0.6f + 1.6f * rise), 0.28f + 0.42f * rise, 3 + (int)(4f * rise), 2 + (int)(5f * rise));
            }

            _actor.Voice.Rumble(0.8f + 0.5f * rise);
            GameFeel.AddTrauma(dt * (0.6f + 1.4f * rise) * Mathf.Clamp01(1.3f - Vector3.Distance(_brain.Target.position, _hole) / 16f));
            if (_clock < seconds) return Vector3.zero;
            Leap();
            return Vector3.zero;
        }

        /// <summary>Which way it goes on after breaking out under him: along his run if there is room, never into a tree or out to sea.</summary>
        private void Aim()
        {
            var run = _motor != null ? Vector3.ProjectOnPlane(_motor.Velocity, Vector3.up) : Vector3.zero;
            var middle = Spot(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV) - _hole;
            middle.y = 0f;
            var wish = run.sqrMagnitude > 1f ? run.normalized : middle.sqrMagnitude > 4f ? middle.normalized : _way;
            var best = float.MinValue;
            for (var i = 0; i < 16; i++)
            {
                var way = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                var land = _hole + way * IpupiaraFight.BurstBehind;
                var score = Vector3.Dot(way, wish) + (Good(land, 1.5f) ? 0f : -6f) + (Fits(land, way) ? 0f : -4f) + UnityEngine.Random.value * 0.3f;
                if (score <= best) continue;
                best = score;
                _leap = way;
            }
        }

        private void Leap()
        {
            var land = _hole + _leap * (_show ? IpupiaraFight.BreachBehind : IpupiaraFight.BurstBehind);
            land.y = Floor(land);
            Go(_show ? Stage.Breach : Stage.Burst);
            transform.SetPositionAndRotation(land, Quaternion.LookRotation(_leap));
            _actor.Afloat = 0f;
            _actor.Shown = true;
            _actor.Play(_show ? IpupiaraActor.Motion.Breach : IpupiaraActor.Motion.Burst, 0f);
            _actor.Snap();
            _actor.Sand = 1f;
            _actor.Voice.Rumble(0f);
            _above = 0f;
        }

        private Vector3 Burst(float before)
        {
            _actor.Voice.Rumble(0f);
            if (Passed(before, IpupiaraFight.BurstBreaks)) Erupt(1f, true);
            if (Passed(before, IpupiaraFight.BurstSnaps)) _actor.Voice.Noise(IpupiaraVoice.Line.Snap, _actor.Mouth, 1f);
            if (Passed(before, IpupiaraFight.BurstLands)) Land(false);
            if (_clock < IpupiaraFight.BurstSeconds - 0.45f) return Vector3.zero;
            // He is behind it, or beside it: the tail finds him first.
            _next = DeepPlan.Tail;
            Rejoin(_chain > 1 ? 0.1f : 0f);
            return Vector3.zero;
        }

        private Vector3 Breach(float before)
        {
            _actor.Voice.Rumble(0f);
            if (Passed(before, IpupiaraFight.BreachBreaks)) Erupt(1.35f, false);
            if (Passed(before, IpupiaraFight.BreachLands)) Land(true);
            if (Passed(before, IpupiaraFight.BreachRoars)) Bellow();
            if (_clock < IpupiaraFight.BreachSeconds - 0.3f) return Vector3.zero;
            _next = null;
            Rejoin(0f);
            return Vector3.zero;
        }

        /// <summary>Back on its feet, on the sand.</summary>
        private void Rejoin(float pause)
        {
            _show = false;
            Go(Stage.Fight);
            Ground(transform.position, transform.rotation);
            _pause = pause;
            _pace = 0f;
            if (_chain > 0) _chain--;
        }

        // ---------------------------------------------------------------- on the sand

        private Vector3 Fight(Vector3 to, float distance, float dt)
        {
            _above += dt;
            if (!_furious && !Obeying && _brain.Health.Current < _brain.Health.Max * 0.5f)
            {
                _furious = true;
                _actor.Play(IpupiaraActor.Motion.Roar, 0.2f);
                Go(Stage.Rage);
                return Vector3.zero;
            }

            var angle = Vector3.Angle(transform.forward, to);
            if (!Obeying && (_leaving || _chain > 0 || _unreached > 2.5f) && _pause <= 0f)
            {
                Under(dt);
                return Vector3.zero;
            }

            if (_pause <= 0f && !_leaving)
            {
                DeepPlan? plan = null;
                if (_asked.HasValue) plan = Ready(_asked.Value, distance, angle) ? _asked : null;
                else if (_next.HasValue)
                {
                    plan = distance < 8f ? _next : null;
                    _next = null;
                }

                if (!plan.HasValue && !_asked.HasValue && !Obeying) plan = IpupiaraFight.Choose(distance, angle, _last, _above, _furious, UnityEngine.Random.value);
                if (plan.HasValue)
                {
                    _show = plan == DeepPlan.Breach;
                    var move = IpupiaraFight.MoveOf(plan.Value);
                    if (move.HasValue) Begin(move.Value);
                    else if (!Under(dt)) return Vector3.zero;
                    _last = plan;
                    _asked = null;
                    return Vector3.zero;
                }
            }

            var chase = !Obeying && Reachable();
            var way = distance < 5f || !chase ? to : Way(to, distance);
            var off = Vector3.Angle(transform.forward, way);
            var want = !chase || off > 75f ? 0f : distance > 8.6f ? IpupiaraFight.RunSpeed * (off > 35f ? 0.4f : 1f) : distance > 5.0f ? IpupiaraFight.WalkSpeed * 1.35f : 0f;
            _pace = Mathf.MoveTowards(_pace, want, dt * (want < _pace ? 14f : 9f));
            Turn(way, (_furious ? 98f : 80f) * (_pace > 4f ? 1.25f : 1f), dt);
            return Inside(transform.forward * _pace, dt);
        }

        private bool Ready(DeepPlan plan, float distance, float angle) => plan switch
        {
            DeepPlan.Bite => angle < 10f,
            DeepPlan.Lunge => angle < 6f,
            _ => true
        };

        /// <summary>It goes under where it stands, if the sand ahead lets it (true); otherwise it turns to where it can.</summary>
        private bool Under(float dt)
        {
            var hole = transform.position + transform.forward * IpupiaraFight.DiveAhead;
            var over = Over(hole);
            if (over > IpupiaraFight.Highest + 1.5f || over < -1.9f)
            {
                _pace = 0f;
                Turn(Spot(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV) - transform.position, 90f, dt);
                return false;
            }

            GoUnder();
            return true;
        }

        private void Begin(DeepMove move)
        {
            Go(Stage.Blow);
            _blow = IpupiaraFight.Blow(move);
            Unstrike();
            _pace = 0f;
            _lunge = -1f;
            _brain.WindUp(_blow.From / Tempo);
            _actor.Play(IpupiaraActor.For(move), 0.12f);
        }

        private Vector3 Strike(Vector3 to, float distance, float before, float dt)
        {
            var move = _blow.Move;
            var stride = Vector3.zero;
            if (Passed(before, _blow.From)) _brain.WindDown();
            switch (move)
            {
                case DeepMove.Bite:
                    // It follows him with the wind-up and commits a moment before the jaws fall: that is the time to dodge.
                    if (_clock < _blow.From - 0.12f)
                    {
                        Turn(to, 110f, dt);
                        if (distance > 4.7f) stride = transform.forward * 2.6f;
                    }

                    if (Passed(before, 0.72f)) _actor.Voice.Noise(IpupiaraVoice.Line.Snap, _actor.Mouth, 1f);
                    break;
                case DeepMove.Lunge:
                    if (_clock < IpupiaraFight.LungeLeaves - 0.14f) Turn(to, 120f, dt);
                    if (Passed(before, IpupiaraFight.LungeLeaves))
                    {
                        _lunge = Mathf.Clamp(distance - IpupiaraFight.LungeMouth + 0.35f, 0.6f, IpupiaraFight.LungeFarthest) / (IpupiaraFight.LungeLands - IpupiaraFight.LungeLeaves);
                        for (var s = -1; s <= 1; s += 2) SandBlast.Gush(transform.position - transform.forward * 0.6f + transform.right * (1.5f * s), -transform.forward * 4f, 0.9f, 9, 7);
                        _actor.Voice.Noise(IpupiaraVoice.Line.Dig, transform.position, 0.6f);
                    }

                    if (_clock >= IpupiaraFight.LungeLeaves && _clock < IpupiaraFight.LungeLands) stride = transform.forward * (_lunge * Tempo);
                    if (Passed(before, IpupiaraFight.LungeLands - 0.04f))
                    {
                        _actor.Voice.Noise(IpupiaraVoice.Line.Snap, _actor.Mouth, 1f);
                        Thud(0.35f, 0.8f);
                    }

                    break;
                default:
                    // Winding up, it backs into him until the tail reaches.
                    if (_clock < _blow.From && distance > 3.9f && distance < 9f) stride = to / distance * Mathf.Min(5.2f, (distance - 3.9f) * 5f);
                    for (var lap = 0; lap < (move == DeepMove.TailTwice ? 2 : 1); lap++)
                        if (Passed(before, _blow.From + 0.06f + lap * 0.44f)) _actor.Voice.Noise(IpupiaraVoice.Line.Swing, _actor.TailAt(5), 1f);
                    break;
            }

            if (_clock < _blow.Seconds - 0.22f) return stride == Vector3.zero ? stride : Inside(stride, dt);
            _pause = _furious ? 0.2f : 0.6f;
            Go(Stage.Fight);
            return Vector3.zero;
        }

        // ---------------------------------------------------------------- away

        private Vector3 Away(float dt)
        {
            _actor.Voice.Rumble(_clock < 1.5f ? 0.5f : 0f);
            var home = Spot(IpupiaraFight.HomeU, IpupiaraFight.HomeV) - transform.position;
            home.y = 0f;
            if (!_met)
            {
                // It turned back before it ever touched the sand: the fin sinks where it was.
                transform.position += Vector3.down * (1.6f * dt) + transform.forward * (_swim * 0.4f * dt);
                _actor.Break(2f, dt);
            }
            else
            {
                _way = Vector3.RotateTowards(_way, home.normalized, 2.4f * dt, 0f).normalized;
                _at += _way * (IpupiaraFight.TunnelSpeed(true) * dt);
                _dip = Mathf.MoveTowards(_dip, _clock < 1.8f ? Draught - 0.18f : Deep, dt * 4f);
                Follow();
                if (Over(_at) > -0.6f) SandBlast.Plough(_at + _way * 2.5f, _way, 0.8f);
                else if (_dip < Deep) _actor.Break(6f, dt);
            }

            if (_clock < 4.5f) return _way * 6f;
            _calmUntil = Time.time + Sulks;
            Hide();
            return Vector3.zero;
        }

        /// <summary>The Blood Moon brings it back to the deep as it was before anyone came.</summary>
        private void Forget() => Hide();

        // ---------------------------------------------------------------- steps

        private void Turn(Vector3 toward, float speed, float dt)
        {
            if (toward.sqrMagnitude < 0.01f) return;
            var now = transform.eulerAngles.y;
            var gap = Mathf.DeltaAngle(now, Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg);
            // Eases into the heading instead of stopping dead.
            var pace = Mathf.Min(speed, Mathf.Abs(gap) * 4f);
            transform.rotation = Quaternion.Euler(0f, now + Mathf.Clamp(gap, -pace * dt, pace * dt), 0f);
            _actor.Turning = Mathf.Abs(gap) > 2f ? pace * Mathf.Sign(gap) : 0f;
        }

        private static readonly RaycastHit[] Ahead = new RaycastHit[8];

        /// <summary>Straight at him, or around the wreck or the tree that stands between them.</summary>
        private Vector3 Way(Vector3 to, float distance)
        {
            var reach = Mathf.Min(distance - 2f, 7f);
            if (Clear(to, reach)) return to;
            for (var turn = 25f; turn <= 125f; turn += 25f)
            {
                var way = Quaternion.Euler(0f, turn * _side, 0f) * to;
                if (Clear(way, reach)) return way;
                way = Quaternion.Euler(0f, -turn * _side, 0f) * to;
                if (!Clear(way, reach)) continue;
                // It keeps to the side it chose, so that it does not sway in front of the hull.
                _side = -_side;
                return way;
            }

            return to;
        }

        private bool Clear(Vector3 to, float reach)
        {
            if (reach <= 0.5f) return true;
            var at = transform.position;
            var count = Physics.CapsuleCastNonAlloc(at + Vector3.up * 1.7f, at + Vector3.up * 2.4f, 1.05f, to.normalized, Ahead, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (!Ahead[i].transform.IsChildOf(transform) && Ahead[i].normal.y < 0.6f && Ahead[i].collider.GetComponentInParent<EnemyBrain>() == null) return false;
            return true;
        }

        /// <summary>The steps it may take without leaving its beach: along the edge, if not across it.</summary>
        private Vector3 Inside(Vector3 step, float dt)
        {
            if (step.sqrMagnitude < 0.01f) return Vector3.zero;
            var at = transform.position;
            var ahead = step.normalized * 1.2f;
            if (Good(at + ahead, 0f) || !Good(at, 0f) && (Spot(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV) - at - ahead).sqrMagnitude < (Spot(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV) - at).sqrMagnitude) return step;
            for (var s = 1; s >= -1; s -= 2)
            {
                var along = Quaternion.Euler(0f, 60f * s * _side, 0f) * step * 0.5f;
                if (Good(at + along.normalized * 1.2f, 0f)) return along;
            }

            return Vector3.zero;
        }
    }
}
