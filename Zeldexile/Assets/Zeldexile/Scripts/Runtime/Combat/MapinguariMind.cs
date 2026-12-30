using System;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Region;

namespace Zeldexile.Combat
{
    /// <summary>
    /// How the Mapinguari behaves: it stands guard on the northern mesa, roars at whoever climbs it and fights with blade, shield, foot and the split ray of its eye. The blade hurts where it really
    /// passes: the hits are read from the pose, not from a distance.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class MapinguariMind : BossMind
    {
        public enum Stage { Rest, Rise, Fight, Blow, Charge, Guard, Gather, Ray, Doom, Down, Return }

        /// <summary>The boss the HUD shows; null when there is none in the region.</summary>
        public static MapinguariMind Current { get; private set; }

        private const float WalkSpeed = 0.62f * MapinguariFight.Scale, ChargeSpeed = 1.70f * MapinguariFight.Scale;
        private const float HeroRadius = 0.32f, BladeRadius = 0.42f, RingSpeed = 11f, RingReach = 9f;
        private const float GatherSeconds = 1.4f, BreathSeconds = 1.3f, DownSeconds = 4.5f, PoiseLimit = 160f;
        private const int Skin = 4, Bare = 0, Guarded = 12;

        private EnemyBrain _brain;
        private MapinguariActor _actor;
        private PrismBeams _beams;
        private PlayerMotor _motor;
        private Health _life;
        private IDamageInterceptor _shield;
        private Rect _ground;
        private float _homeYaw;

        private float _clock, _pause, _sinceRay, _sinceCharge, _poise, _lost, _raySip, _guardUntil, _pain;
        private float _ring = -1f;
        private bool _ringHit, _ringFell;
        private Vector3 _ringFrom;
        private GiantBlow _blow;
        private GiantMove? _last, _next, _forced;
        private PrismDance _dance = PrismDance.Cross;
        private PrismDance? _forcedDance;
        private bool _struck, _fell, _hasBlade, _furious;
        private Vector3 _bladeFoot, _bladeTip;
        private int _words;
        private float _side = 1f;
        private float _rayYaw, _rayAim;
        private float _doom;
        private bool _doomLit, _doomed;
        private Vector3 _doomAt;

        public Stage Now { get; private set; } = Stage.Rest;
        public override bool Fighting => Now >= Stage.Rise && Now <= Stage.Down && !_brain.Health.IsDead;
        public bool Furious => _furious;
        public GiantMove Move => _blow.Move;
        public PrismDance Dance => _dance;
        public PrismBeams Beams => _beams;
        public override EnemyBrain Brain => _brain;
        internal override string Title => "Mapinguari, o Guardião do Sol";
        /// <summary>A ray is touching the hero in this frame.</summary>
        public bool RayOnHim { get; private set; }

        /// <summary>A blow or a ray reached the hero (true when his shield took it).</summary>
        public event Action<string, bool> Reached;

        private float Tempo => _furious ? 1.16f : 1f;

        internal void Setup(EnemyBrain brain, MapinguariActor actor, Rect ground, float homeYaw)
        {
            _brain = brain;
            _actor = actor;
            _ground = ground;
            _homeYaw = homeYaw;
            _beams = PrismBeams.Build(transform);
            brain.Mind = this;
            brain.Health.Defense = Skin;
            brain.Health.Unfreezable = true;
            brain.Health.Damaged += OnHurt;
            brain.Health.Died += OnDied;
            brain.Revived += Forget;
        }

        private void OnEnable() => Current = this;

        private void OnDisable()
        {
            if (Current == this) Current = null;
            if (_beams != null) _beams.Hide();
        }

        /// <summary>A capture asks for a blow; it comes as soon as the giant is free.</summary>
        internal void Ask(GiantMove move)
        {
            _forced = move;
            _pause = 0f;
        }

        internal void Ask(PrismDance dance)
        {
            _forcedDance = dance;
            _pause = 0f;
        }

        /// <summary>Holds the mind of its own choices: only what is asked for happens.</summary>
        internal bool Obeying { get; set; }

        // ---------------------------------------------------------------- thought

        internal override Vector3 Think(float dt)
        {
            _actor.Turning = 0f;
            _actor.Tempo = Tempo;
            var target = _brain.Target;
            if (target == null) return Vector3.zero;
            Know(target);
            _clock += dt * Tempo;
            _pause -= dt;
            _sinceRay += dt;
            _sinceCharge += dt;
            _pain = Mathf.Max(0f, _pain - dt * 0.8f);
            _poise = Mathf.Max(0f, _poise - dt * 3f);
            _brain.Health.Defense = Now == Stage.Guard ? Guarded : Now == Stage.Down ? Bare : Skin;

            var to = target.position - transform.position;
            var drop = to.y;
            to.y = 0f;
            var distance = to.magnitude;
            var fromHome = target.position - _brain.Home;
            var gone = _life == null || _life.IsDead || _life.Untouchable ||
                       new Vector2(fromHome.x, fromHome.z).magnitude > MapinguariFight.Leash || Mathf.Abs(drop) > 12f;

            if (Fighting)
            {
                _brain.Heed(3f);
                _lost = gone ? _lost + dt : 0f;
                var over = _life != null && _life.IsDead;
                if (_lost > (over ? 0.8f : 3f) && Now != Stage.Blow && Now != Stage.Doom && Now != Stage.Down)
                {
                    Say(over ? MapinguariFight.Won : MapinguariFight.Fled);
                    if (over) _actor.Play(MapinguariActor.Motion.Mock, 0.3f);
                    _pause = over ? 4f : 0f;
                    Go(Stage.Return);
                }
            }

            switch (Now)
            {
                case Stage.Rest: return Rest(to, distance, gone, dt);
                case Stage.Rise:
                    Turn(to, 60f, dt);
                    if (_clock >= 3.3f) Go(Stage.Fight);
                    return Vector3.zero;
                case Stage.Fight: return Fight(to, distance, dt);
                case Stage.Blow: return Strike(to, dt);
                case Stage.Charge: return Charge(to, distance, dt);
                case Stage.Guard:
                    Turn(to, 80f, dt);
                    if (Time.time < _guardUntil) return Vector3.zero;
                    _actor.Release();
                    Begin(distance < 4f ? GiantMove.Bash : GiantMove.Spin);
                    return Vector3.zero;
                case Stage.Gather:
                case Stage.Ray: return Cast(to, dt);
                case Stage.Doom: return Vector3.zero;
                case Stage.Down:
                    if (_clock < DownSeconds * Tempo) return Vector3.zero;
                    _actor.Release();
                    _pause = 0.8f;
                    Go(Stage.Fight);
                    return Vector3.zero;
                default: return GoHome(to, distance, gone, dt);
            }
        }

        private void Know(Transform target)
        {
            if (_life != null) return;
            _life = target.GetComponent<Health>();
            _shield = target.GetComponent<IDamageInterceptor>();
            _motor = target.GetComponent<PlayerMotor>();
        }

        private void Go(Stage stage)
        {
            if (Now == Stage.Ray || Now == Stage.Gather || Now == Stage.Doom) _beams.Hide();
            if (Now == Stage.Guard || Now == Stage.Ray || Now == Stage.Gather || Now == Stage.Doom) _actor.Release();
            _brain.WindDown();
            Now = stage;
            _clock = 0f;
        }

        private Vector3 Rest(Vector3 to, float distance, bool gone, float dt)
        {
            Face(_homeYaw, 45f, dt);
            if (!gone && distance < MapinguariFight.Notice && !(Obeying && !_forced.HasValue && !_forcedDance.HasValue)) Meet();
            return Vector3.zero;
        }

        /// <summary>Whoever comes gets a roar and a fight.</summary>
        private void Meet()
        {
            Say(MapinguariFight.Greet(_words++));
            _brain.Heed(3f);
            _actor.Play(MapinguariActor.Motion.Notice, 0.18f);
            _sinceRay = 6f;
            _sinceCharge = 3f;
            _lost = 0f;
            Go(Stage.Rise);
        }

        private Vector3 Fight(Vector3 to, float distance, float dt)
        {
            if (!_furious && _brain.Health.Current < _brain.Health.Max * 0.5f)
            {
                _furious = true;
                Say(MapinguariFight.Furious);
                _actor.Play(MapinguariActor.Motion.Notice, 0.18f);
                _sinceRay = 99f;
                Go(Stage.Rise);
                return Vector3.zero;
            }

            var angle = Vector3.Angle(transform.forward, to);
            if (_pause <= 0f)
            {
                if (_forcedDance.HasValue || !Obeying && _sinceRay > (_furious ? 10f : 15f) || !Obeying && distance > 11f && _sinceRay > (_furious ? 7f : 10f))
                {
                    Gather();
                    return Vector3.zero;
                }

                if (_forced.HasValue)
                {
                    if (angle < 8f)
                    {
                        Begin(_forced.Value);
                        _forced = null;
                        return Vector3.zero;
                    }
                }
                else if (!Obeying)
                {
                    if (_pain > 3f && angle < 70f && distance < 7f)
                    {
                        _pain = 0f;
                        _guardUntil = Time.time + 1.7f;
                        _actor.Hold(MapinguariActor.Motion.Guard, 0.16f);
                        Go(Stage.Guard);
                        return Vector3.zero;
                    }

                    if (distance > 10f && distance < 26f && angle < 25f && _sinceCharge > 8f && Clear(to, distance - 2f))
                    {
                        Go(Stage.Charge);
                        return Vector3.zero;
                    }

                    var behind = angle > 100f;
                    if (behind || angle < 32f)
                    {
                        var choice = MapinguariFight.Choose(distance, behind, _last, UnityEngine.Random.value);
                        if (choice.HasValue)
                        {
                            Begin(choice.Value);
                            return Vector3.zero;
                        }
                    }
                }
            }

            var way = Obeying || distance < 4.2f ? to : Way(to, distance);
            Turn(way, _furious ? 75f : 58f, dt);
            if (Obeying || distance < 4.2f || Vector3.Angle(transform.forward, way) > 60f) return Vector3.zero;
            return Inside(transform.forward * (WalkSpeed * Tempo), dt);
        }

        private void Begin(GiantMove move)
        {
            Go(Stage.Blow);
            _blow = MapinguariFight.Blow(move);
            _last = move == GiantMove.CutBack ? GiantMove.Cut : move;
            _struck = _fell = _hasBlade = false;
            // The second cut answers the first, without a pause, as often as not.
            _next = move == GiantMove.Cut && !Obeying && UnityEngine.Random.value < (_furious ? 0.85f : 0.55f) ? GiantMove.CutBack : (GiantMove?)null;
            _brain.WindUp(_blow.From / Tempo);
            _actor.Play(MapinguariActor.For(move), 0.12f);
        }

        private Vector3 Strike(Vector3 to, float dt)
        {
            // It follows him with the wind-up and commits a moment before the blow falls: that is the time to dodge.
            if (_clock < _blow.From - 0.22f) Turn(to, 85f, dt);
            if (_clock >= _blow.From && !_fell)
            {
                _fell = true;
                _brain.WindDown();
                if (_blow.Move == GiantMove.Stomp) Quake(_actor.LeftFoot, true);
                else if (_blow.Move != GiantMove.Overhead) _actor.Whoosh();
            }

            var end = _next.HasValue ? _blow.To + 0.22f : _blow.Seconds - 0.12f;
            if (_clock < end) return Vector3.zero;
            if (_next.HasValue)
            {
                Begin(_next.Value);
                return Vector3.zero;
            }

            _pause = _furious ? 0.35f : 0.8f;
            Go(Stage.Fight);
            return Vector3.zero;
        }

        private Vector3 Charge(Vector3 to, float distance, float dt)
        {
            Turn(to, 48f, dt);
            _sinceCharge = 0f;
            var step = Inside(transform.forward * (ChargeSpeed * Tempo), dt);
            var passed = Vector3.Dot(to, transform.forward) < 0f;
            if (distance < 4.6f && !passed) Begin(GiantMove.Bash);
            else if (passed || _clock > 4.5f || step == Vector3.zero)
            {
                _pause = 0.7f;
                Go(Stage.Fight);
            }

            return step;
        }

        // ---------------------------------------------------------------- the ray

        private void Gather()
        {
            Go(Stage.Gather);
            _dance = _forcedDance ?? (PrismDance)(((int)_dance + 1) % 3);
            _forcedDance = null;
            _raySip = 0f;
            _actor.Hold(MapinguariActor.Motion.Gather, 0.14f);
            _brain.WindUp(GatherSeconds / Tempo);
        }

        private Vector3 Cast(Vector3 to, float dt)
        {
            if (Now == Stage.Gather)
            {
                Turn(to, 60f, dt);
                _rayYaw = transform.eulerAngles.y;
                _rayAim = Mathf.Clamp(to.magnitude, PrismPattern.NearAim, PrismPattern.FarAim);
                if (_clock < GatherSeconds) return Vector3.zero;
                Go(Stage.Ray);
                _sinceRay = 0f;
                _actor.Hold(MapinguariActor.Motion.Ray, 0.06f);
                GameFeel.AddTrauma(0.25f * Near(30f));
                return Vector3.zero;
            }

            _sinceRay = 0f;
            // The middle of the sweep leans slowly after him, in direction and distance: standing still is never safe.
            _rayYaw = Mathf.MoveTowardsAngle(_rayYaw, Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : transform.forward).eulerAngles.y, 9f * dt);
            _rayAim = Mathf.MoveTowards(_rayAim, Mathf.Clamp(to.magnitude, PrismPattern.NearAim, PrismPattern.FarAim), PrismPattern.AimSpeed * dt);
            Face(_rayYaw, 30f, dt);
            _actor.Turning = 0f;
            if (_clock < PrismPattern.Seconds) return Vector3.zero;
            _pause = BreathSeconds;
            Go(Stage.Fight);
            return Vector3.zero;
        }

        /// <summary>After the pose of the frame is known: the eye is where the ray starts.</summary>
        private void Shine()
        {
            RayOnHim = false;
            if (Now != Stage.Gather && Now != Stage.Ray) return;
            var live = Now == Stage.Ray;
            if (!live && _clock < 0.45f) return;
            var k = live ? Mathf.Clamp01(_clock / PrismPattern.Seconds) : 0f;
            var fade = live ? Mathf.Clamp01((PrismPattern.Seconds - _clock) / 0.35f) : Mathf.Clamp01((_clock - 0.45f) / 0.5f);
            _beams.Show(_actor.Eye.position, Quaternion.Euler(0f, _rayYaw, 0f), _brain.Home.y, _dance, _furious, k, _rayAim, live, fade, transform, _brain.Target);
            if (!live || fade < 0.5f || _life == null || _life.IsDead) return;
            var feet = Feet;
            if (!_beams.Touches(feet + Vector3.up * 0.25f, feet + Vector3.up * 1.55f, HeroRadius + 0.18f)) return;
            RayOnHim = true;
            // A channel: it drinks while it touches him and stops when he gets out. No armor helps and nothing throws him.
            _raySip += Time.deltaTime * MapinguariFight.RayPerSecond;
            while (_raySip >= MapinguariFight.RaySip)
            {
                _raySip -= MapinguariFight.RaySip;
                if (_life.Drain(MapinguariFight.RaySip) <= 0f) continue;
                GameFeel.AddTrauma(0.05f);
                Effects.Flash(feet + Vector3.up * 0.9f, 0.7f, new Color(1f, 0.25f, 0.16f));
                Reached?.Invoke("raio", false);
            }
        }

        // ---------------------------------------------------------------- the sword of the stone

        /// <summary>Somebody pulls at the sword. Whatever it was doing, even down on one knee, it ends him with a single ray.</summary>
        internal void Condemn()
        {
            if (_brain == null || _brain.Health.IsDead || _brain.Target == null || Now == Stage.Doom) return;
            Know(_brain.Target);
            Say(MapinguariFight.Theft);
            _brain.Heed(3f);
            _ring = -1f;
            _lost = _doom = 0f;
            _doomLit = _doomed = false;
            Go(Stage.Doom);
            _actor.Hold(MapinguariActor.Motion.Gather, 0.08f);
        }

        /// <summary>Runs after the pose and not with the thought, so that nothing that stuns it saves him.</summary>
        private void Execute()
        {
            _doom += Time.deltaTime;
            if (!_doomed) _doomAt = Feet + Vector3.up * 1.15f;
            _actor.Regard = _doomAt;
            var eye = _actor.Eye.position;
            var way = _doomAt - transform.position;
            way.y = 0f;
            if (way.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 420f * Time.deltaTime);
            if (_doom < MapinguariFight.DoomWarning)
            {
                _beams.Strike(eye, _doomAt, false, Mathf.Clamp01(_doom / (MapinguariFight.DoomWarning * 0.8f)));
                return;
            }

            if (!_doomLit)
            {
                _doomLit = true;
                _actor.Hold(MapinguariActor.Motion.Ray, 0.05f);
                GameFeel.AddTrauma(0.5f);
            }

            const float end = MapinguariFight.DoomWarning + MapinguariFight.DoomBurn;
            _beams.Strike(eye, _doomAt, true, Mathf.Clamp01((end + MapinguariFight.DoomFade - _doom) / MapinguariFight.DoomFade));
            if (!_doomed && _doom >= end)
            {
                _doomed = true;
                Effects.Flash(_doomAt, 1.6f, new Color(1f, 0.25f, 0.16f));
                if (_life.Slay(_doomAt - eye)) Reached?.Invoke("condenação", false);
            }

            if (_doom < end + MapinguariFight.DoomFade) return;
            _sinceRay = 0f;
            _pause = 4f;
            Say(MapinguariFight.Won);
            Go(Stage.Return);
            _actor.Play(MapinguariActor.Motion.Mock, 0.3f);
        }

        // ---------------------------------------------------------------- blows

        private Vector3 Feet => _motor != null ? _motor.Feet : _brain.Target.position;

        private void LateUpdate()
        {
            if (_brain == null || _brain.Target == null || _actor == null) return;
            RunRing();
            if (_brain.Health.IsDead || _life == null) return;
            if (Now == Stage.Doom)
            {
                Execute();
                return;
            }

            _actor.Regard = Now == Stage.Ray || Now == Stage.Gather && _clock > 1.1f ? _beams.Focus
                : Fighting ? _brain.Target.position + Vector3.up * 1.4f : (Vector3?)null;
            Shine();
            if (Now != Stage.Blow) return;

            var foot = _actor.BladeFoot;
            var tip = _actor.BladeTip;
            if (_blow.Move == GiantMove.Overhead && !_ringFell && _clock >= 1.30f)
            {
                _ringFell = true;
                Quake(Vector3.Lerp(foot, tip, 0.72f), false);
            }

            if (_clock < 1f) _ringFell = false;
            var cuts = MapinguariFight.IsSword(_blow.Move);
            if (_clock >= _blow.From && _clock <= _blow.To && !_struck)
            {
                var low = Feet + Vector3.up * 0.25f;
                var high = Feet + Vector3.up * 1.55f;
                if (cuts)
                {
                    // The blade crosses metres between two frames: walk through what it swept.
                    for (var i = _hasBlade ? 1 : 6; i <= 6 && !_struck; i++)
                    {
                        var k = i / 6f;
                        var a = _hasBlade ? Vector3.Lerp(_bladeFoot, foot, k) : foot;
                        var b = _hasBlade ? Vector3.Lerp(_bladeTip, tip, k) : tip;
                        if (PrismBeams.Gap(a, b, low, high) > BladeRadius + HeroRadius) continue;
                        _struck = true;
                        Hit(_blow.Move, transform.position, _blow.Move == GiantMove.Spin ? 13f : 9f);
                    }
                }
                else if (_blow.Move == GiantMove.Bash)
                {
                    var disc = _actor.Shield.position;
                    if (PrismBeams.Gap(disc, disc + Vector3.down * 2.4f + transform.forward * 0.6f, low, high) < 1.35f + HeroRadius)
                    {
                        _struck = true;
                        Hit(GiantMove.Bash, transform.position, 15f);
                    }
                }
            }

            _bladeFoot = foot;
            _bladeTip = tip;
            _hasBlade = true;
        }

        /// <summary>Damage to the hero, through his shield first. A perfect guard shakes the giant.</summary>
        private void Hit(GiantMove move, Vector3 from, float push)
        {
            var attack = MapinguariFight.AttackOf(move, _brain.Attack, _life.Defense);
            var guarded = false;
            if (_shield != null && _shield.TryIntercept(attack, from, out var through, out var perfect))
            {
                guarded = true;
                attack = through;
                if (perfect) Shake(40f);
            }

            var before = _life.Current + _life.Temporary + _life.Ward.Current;
            var way = _brain.Target.position - from;
            way.y = 0f;
            way = way.sqrMagnitude > 0.01f ? way.normalized : transform.forward;
            if (attack > 0) _life.TakeDamage(attack, Element.None, direction: way);
            var hurt = _life.Current + _life.Temporary + _life.Ward.Current < before;
            if (!hurt && !guarded) return;
            if (_motor != null) _motor.AddImpulse(way * (guarded ? push * 0.5f : push));
            if (hurt) GameFeel.AddTrauma(0.35f);
            Reached?.Invoke(move.ToString(), guarded);
        }

        /// <summary>The ground answers: dust, a shake and, under the foot, a wave that a jump clears.</summary>
        private void Quake(Vector3 at, bool wave)
        {
            at.y = Ground(at);
            GameFeel.AddTrauma((wave ? 0.5f : 0.6f) * Near(34f));
            _actor.Slam();
            Effects.Flash(at + Vector3.up * 0.05f, wave ? 3.2f : 2.4f, new Color(0.62f, 0.56f, 0.44f));
            for (var i = 0; i < 6; i++)
                LooseProps.Dust(at + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 1.1f + Vector3.up * 0.15f, new Color(0.60f, 0.54f, 0.43f, 0.7f), 1.6f);
            if (!wave) return;
            _ring = 0f;
            _ringFrom = at;
            _ringHit = false;
        }

        private void RunRing()
        {
            if (_ring < 0f) return;
            var was = _ring;
            _ring += RingSpeed * Time.deltaTime;
            // Puffs along the wave, so the eye can time the jump.
            if (Mathf.FloorToInt(was / 1.1f) != Mathf.FloorToInt(_ring / 1.1f))
                for (var i = 0; i < 10; i++)
                {
                    var p = _ringFrom + Quaternion.Euler(0f, i * 36f + _ring * 23f, 0f) * Vector3.forward * _ring;
                    p.y = Ground(p) + 0.12f;
                    LooseProps.Dust(p, new Color(0.62f, 0.56f, 0.45f, 0.55f), 1.0f);
                }

            var to = _brain.Target.position - _ringFrom;
            to.y = 0f;
            var gap = to.magnitude;
            var low = _motor == null || _motor.IsGrounded;
            if (!_ringHit && _life != null && !_life.IsDead && gap >= was - 0.35f && gap <= _ring + 0.35f && low && Mathf.Abs(Feet.y - _ringFrom.y) < 1.5f)
            {
                _ringHit = true;
                Hit(GiantMove.Stomp, _ringFrom, 7f);
            }

            if (_ring > RingReach) _ring = -1f;
        }

        private static readonly RaycastHit[] Under = new RaycastHit[8];

        private float Ground(Vector3 at)
        {
            var count = Physics.RaycastNonAlloc(at + Vector3.up * 3f, Vector3.down, Under, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var best = float.MinValue;
            for (var i = 0; i < count; i++)
                if (Under[i].point.y > best && Under[i].collider.GetComponentInParent<Health>() == null) best = Under[i].point.y;
            return best > float.MinValue ? best : _brain.Home.y;
        }

        private float Near(float reach) => Mathf.Clamp01(1.15f - Vector3.Distance(_brain.Target.position, transform.position) / reach);

        // ---------------------------------------------------------------- body and life

        /// <summary>Things that stun others only add up on it, until it goes down on one knee.</summary>
        internal override bool Staggers(ref float seconds)
        {
            Shake(seconds * 12f);
            return false;
        }

        private void Shake(float amount)
        {
            if (!Fighting || Now == Stage.Down || Now == Stage.Rise || Now == Stage.Doom) return;
            _poise += amount;
            if (_poise < PoiseLimit) return;
            _poise = 0f;
            Go(Stage.Down);
            _actor.Hold(MapinguariActor.Motion.Stun, 0.22f);
            _brain.Daze(DownSeconds);
            GameFeel.AddTrauma(0.3f * Near(25f));
        }

        private void OnHurt(Health health, float amount, Element element)
        {
            if (health.IsDead || health.Current <= 0f) return;
            _pain += 1f;
            Shake(2f + amount * 0.12f);
            if (Now == Stage.Rest) Meet();
        }

        private void OnDied(Health _)
        {
            Say(MapinguariFight.Fallen);
            _beams.Hide();
            _ring = -1f;
            Now = Stage.Rest;
        }

        /// <summary>The Blood Moon brings it back as it was before anyone came.</summary>
        private void Forget()
        {
            _furious = false;
            _poise = _pain = _pause = 0f;
            _last = null;
            Go(Stage.Rest);
            transform.rotation = Quaternion.Euler(0f, _homeYaw, 0f);
        }

        private Vector3 GoHome(Vector3 to, float distance, bool gone, float dt)
        {
            if (_pause > 0f) return Vector3.zero;
            // He came back before it was home: the fight goes on, with the wounds of both.
            if (!gone && distance < MapinguariFight.Notice * 0.8f)
            {
                _lost = 0f;
                Go(Stage.Fight);
                return Vector3.zero;
            }

            var home = _brain.Home - transform.position;
            home.y = 0f;
            if (home.magnitude < 1f || _clock > 60f)
            {
                _brain.Health.HealFully();
                _furious = false;
                Go(Stage.Rest);
                return Vector3.zero;
            }

            home = Way(home, home.magnitude + 2f);
            Turn(home, 60f, dt);
            return Vector3.Angle(transform.forward, home) > 40f ? Vector3.zero : Inside(transform.forward * WalkSpeed, dt);
        }

        private void Turn(Vector3 toward, float speed, float dt)
        {
            if (toward.sqrMagnitude > 0.01f) Face(Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg, speed, dt);
        }

        private void Face(float yaw, float speed, float dt)
        {
            var now = transform.eulerAngles.y;
            var gap = Mathf.DeltaAngle(now, yaw);
            // Eases into the heading instead of stopping dead.
            var pace = Mathf.Min(speed, Mathf.Abs(gap) * 4f);
            var turned = Mathf.MoveTowardsAngle(now, yaw, pace * dt);
            transform.rotation = Quaternion.Euler(0f, turned, 0f);
            _actor.Turning = Mathf.Abs(gap) > 2f ? pace : 0f;
        }

        /// <summary>Straight at him, or around the pillar or rock that stands between them.</summary>
        private Vector3 Way(Vector3 to, float distance)
        {
            var reach = Mathf.Min(distance - 2f, 5f);
            if (Clear(to, reach)) return to;
            for (var turn = 30f; turn <= 120f; turn += 30f)
            {
                var way = Quaternion.Euler(0f, turn * _side, 0f) * to;
                if (Clear(way, reach)) return way;
                way = Quaternion.Euler(0f, -turn * _side, 0f) * to;
                if (!Clear(way, reach)) continue;
                // It keeps to the side it chose, so that it does not sway in front of the stone.
                _side = -_side;
                return way;
            }

            return to;
        }

        private static readonly RaycastHit[] Ahead = new RaycastHit[8];

        /// <summary>Whether its body fits all the way. The hero (layer 2) is never in the way.</summary>
        private bool Clear(Vector3 to, float reach)
        {
            if (reach <= 0.5f) return true;
            var at = transform.position;
            if (StoneSword.InTheWay(at, to.normalized * reach, 1.9f)) return false;
            var count = Physics.CapsuleCastNonAlloc(at + Vector3.up * 2.2f, at + Vector3.up * 4.4f, 0.98f, to.normalized, Ahead, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (!Ahead[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        /// <summary>The steps it may take without leaving the top of the mesa.</summary>
        private Vector3 Inside(Vector3 step, float dt)
        {
            var next = transform.position + step * Mathf.Max(dt, 0.1f);
            if (next.x < _ground.xMin && step.x < 0f || next.x > _ground.xMax && step.x > 0f) step.x = 0f;
            if (next.z < _ground.yMin && step.z < 0f || next.z > _ground.yMax && step.z > 0f) step.z = 0f;
            return step.sqrMagnitude < 0.25f ? Vector3.zero : step;
        }
    }
}
