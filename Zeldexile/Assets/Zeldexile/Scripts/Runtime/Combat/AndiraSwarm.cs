using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Combat
{
    /// <summary>
    /// A swarm of Andirás-lume. The swarm thinks, each bat only flies: they hang from the ceiling of the cave or drift
    /// over their haunt at night, wake when the hero comes near, gather in front of him with their eyes lit and dive in
    /// waves. A raised shield stops the whole wave and leaves it dazed within reach of the sword.
    /// </summary>
    public sealed class AndiraSwarm : MonoBehaviour
    {
        public enum Mood { Away, Calm, Wake, Hunt, Gather, Dive, Leave }
        internal enum Wing { Hang, Fly, Dive, Dazed, Fall, Gone }

        internal sealed class Bat
        {
            internal Transform Body;
            internal Health Health;
            internal SphereCollider Shell;
            internal Wing State;
            internal Vector3 At, Speed, Roost, Aim;
            internal Quaternion Facing;
            internal float Clock, Wait, Phase, Beat, Wide, Fold, Lit, Dust, Shade, Orbit, Rise, Reach, Pace;
            internal bool Bitten;
        }

        public static readonly List<AndiraSwarm> All = new List<AndiraSwarm>();
        /// <summary>Set by captures and tests of other things: the bats stay where they are and hunt nobody.</summary>
        public static bool Quiet;

        private const float Size = 0.92f, BodyRadius = 0.27f, DiveSpeed = 10.5f, Awake = 85f;
        private static readonly int Flight = Shader.PropertyToID("_Flight"), Fate = Shader.PropertyToID("_Fate");

        private readonly List<Bat> _bats = new List<Bat>();
        private readonly List<Bat> _wave = new List<Bat>();
        private Matrix4x4[] _where;
        private Vector4[] _flight, _fate;
        private MaterialPropertyBlock _block;
        private AndiraVoice _voice;
        private RegionWorld _world;
        private Transform _hero;
        private Health _heroHealth;
        private IDamageInterceptor _shield;
        private Vector3 _home, _cloud, _side;
        private float _clock, _flap;
        private int _night = -1, _waves;
        private bool _blocked, _landed;

        public AndiraHaunt Haunt { get; private set; }
        public Mood Now { get; private set; } = Mood.Away;
        public int Alive { get; private set; }
        public int Dazed { get; private set; }
        public Vector3 Home => _home;
        internal IReadOnlyList<Bat> Bats => _bats;
        /// <summary>After the hero: the journey is not saved in the middle of it.</summary>
        public bool IsHunting => Now >= Mood.Wake && Now <= Mood.Dive;
        /// <summary>A wave reached the hero: how many bit, and whether the shield stopped it.</summary>
        public event Action<int, bool> Met;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hush()
        {
            All.Clear();
            var args = Environment.GetCommandLineArgs();
            Quiet = Array.IndexOf(args, "-zxshot") >= 0 && Array.IndexOf(args, "-zxandira") < 0;
        }

        /// <summary>The swarms of a region. After the cave and the hero exist.</summary>
        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Player == null || !AndiraMesh.Load()) return;
            var total = 0;
            foreach (var haunt in AndiraSites.Of(world.Data.id))
            {
                if (haunt.Cave && CaveWorld.Current == null) continue;
                Raise(world, root, haunt);
                total += haunt.Count;
            }

            Debug.Log($"Andirá: {total} em {All.Count} bandos.");
        }

        internal static AndiraSwarm Raise(RegionWorld world, Transform root, AndiraHaunt haunt)
        {
            var go = new GameObject("Bando de andirás-lume: " + haunt.Id);
            go.transform.SetParent(root, false);
            var swarm = go.AddComponent<AndiraSwarm>();
            swarm.Setup(world, haunt);
            return swarm;
        }

        private void Setup(RegionWorld world, AndiraHaunt haunt)
        {
            _world = world;
            Haunt = haunt;
            _hero = world.Player.transform;
            _heroHealth = world.Player.Health;
            _shield = _hero.GetComponent<IDamageInterceptor>();
            _home = haunt.Cave ? world.Origin + new Vector3(haunt.U, haunt.Y, haunt.V) : world.WorldAt(haunt.U, haunt.V, 5f);
            transform.position = _home;
            _voice = new AndiraVoice(gameObject);
            _block = new MaterialPropertyBlock();
            _where = new Matrix4x4[haunt.Count];
            _flight = new Vector4[haunt.Count];
            _fate = new Vector4[haunt.Count];
            var random = new System.Random(haunt.Id.Length * 7919 + (int)haunt.U);
            float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (var i = 0; i < haunt.Count; i++)
            {
                var body = new GameObject("Andirá-lume").transform;
                body.SetParent(transform, false);
                var shell = body.gameObject.AddComponent<SphereCollider>();
                shell.isTrigger = true;
                shell.radius = BodyRadius;
                var bat = new Bat
                {
                    Body = body, Shell = shell, Health = body.gameObject.AddComponent<Health>(), Facing = Quaternion.identity,
                    Phase = R(0f, 6.28f), Beat = R(17f, 23f), Shade = R(0.86f, 1.16f), Orbit = R(0f, 6.28f), Rise = R(-1f, 1f), Reach = R(0.65f, 1.35f), Pace = R(0.85f, 1.15f)
                };
                bat.Health.Died += _ => Strike(bat);
                bat.Roost = haunt.Cave ? Ceiling(R) : _home + new Vector3(R(-5f, 5f), R(-0.5f, 3f), R(-5f, 5f));
                _bats.Add(bat);
                Put(bat, Wing.Gone);
            }
        }

        /// <summary>A place to hang near the home: rock above, open air below it.</summary>
        private Vector3 Ceiling(Func<float, float, float> random)
        {
            var best = _home;
            for (var k = 0; k < 24; k++)
            {
                var spread = 2.2f + k * 0.12f;
                var from = _home + new Vector3(random(-spread, spread), 0f, random(-spread, spread));
                if (!CaveWorld.Current.Air(from)) continue;
                if (!Physics.Raycast(from, Vector3.up, out var hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y > -0.35f) continue;
                best = hit.point - Vector3.up * 0.13f;
                var free = true;
                foreach (var other in _bats) free &= (other.Roost - best).sqrMagnitude > 0.38f * 0.38f;
                if (free) return best;
            }

            return best;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        // ---------------------------------------------------------------- the swarm

        private void Go(Mood mood)
        {
            Now = mood;
            _clock = 0f;
        }

        private void Put(Bat bat, Wing state)
        {
            bat.State = state;
            bat.Clock = 0f;
            var solid = state != Wing.Fall && state != Wing.Gone;
            if (bat.Shell.enabled != solid) bat.Shell.enabled = solid;
        }

        /// <summary>All of them again, at home.</summary>
        internal void Gather()
        {
            foreach (var bat in _bats)
            {
                bat.Health.SetMax(AndiraSites.Life, true);
                bat.Health.Revive();
                bat.Dust = bat.Lit = 0f;
                bat.At = bat.Roost;
                bat.Speed = Vector3.zero;
                bat.Fold = Haunt.Cave ? 1f : 0f;
                bat.Facing = Hanging(bat);
                Put(bat, Haunt.Cave ? Wing.Hang : Wing.Fly);
            }

            // In the valley they come down out of the dark sky.
            if (!Haunt.Cave) foreach (var bat in _bats) bat.At += Vector3.up * 14f;
            _waves = 0;
            Go(Mood.Calm);
        }

        private static Quaternion Hanging(Bat bat) => Quaternion.Euler(0f, bat.Orbit * Mathf.Rad2Deg, 0f) * Quaternion.Euler(84f, 0f, 0f);

        private Vector3 Chest => _hero.position + Vector3.up * 1.15f;

        private bool Welcome
        {
            get
            {
                if (_heroHealth.IsDead || _heroHealth.Untouchable) return false;
                var room = Indoors.Around(_hero.position + Vector3.up);
                // They do not follow him into a house, nor out of the cave and into the light of day.
                return Haunt.Cave ? room != null && room.Cave : room == null || room.Cave;
            }
        }

        private void Update()
        {
            var sky = AtmosphereController.Current;
            if (sky == null || _hero == null) return;
            var dt = Time.deltaTime;
            var cam = Camera.main;
            var eye = cam != null ? cam.transform.position : _hero.position;
            var heroGap = Vector3.Distance(_hero.position, _home);
            var near = Mathf.Min((eye - _home).magnitude, heroGap) < Awake || IsHunting;
            var night = AndiraSites.NightOf(sky.Clock);
            var isOut = AndiraSites.IsOut(Haunt, sky.Clock);

            if (Now == Mood.Away)
            {
                // Whole again on a new night, never in front of the hero.
                if (!isOut || !near || night == _night && Alive == 0 || Haunt.Cave && _night >= 0 && heroGap < 24f) return;
                _night = night;
                Gather();
            }
            else if (!isOut && Now != Mood.Leave) Go(Mood.Leave);
            else if (!near) { Vanish(); return; }

            _clock += dt;
            Alive = Dazed = 0;
            foreach (var bat in _bats)
            {
                if (bat.State != Wing.Fall && bat.State != Wing.Gone) Alive++;
                if (bat.State == Wing.Dazed) Dazed++;
            }

            Think(dt, heroGap);
            var some = false;
            foreach (var bat in _bats)
            {
                if (bat.State == Wing.Gone) continue;
                some = true;
                Fly(bat, dt);
            }

            if (!some) { Vanish(); return; }
            if (Now >= Mood.Wake && Now <= Mood.Dive && (_flap -= dt) < 0f)
            {
                _flap = 0.26f;
                _voice.Say(AndiraVoice.Line.Wings);
            }

            transform.position = _cloud == Vector3.zero ? _home : _cloud;
            Draw(eye);
        }

        private void Vanish()
        {
            foreach (var bat in _bats) Put(bat, Wing.Gone);
            Go(Mood.Away);
            // Flown away, not destroyed: they are here again when he comes back.
            if (Alive > AndiraSites.Coward) _night = -1;
            else Alive = 0;
        }

        private void Think(float dt, float heroGap)
        {
            var chest = Chest;
            if (IsHunting && (Alive <= AndiraSites.Coward || !Welcome || heroGap > AndiraSites.Leash))
            {
                if (Alive <= AndiraSites.Coward) Spoils();
                Go(Alive <= AndiraSites.Coward ? Mood.Leave : Mood.Calm);
                return;
            }

            switch (Now)
            {
                case Mood.Calm:
                    _cloud = _home;
                    if (Quiet || _clock < 1.5f || !Welcome) return;
                    var gap = _hero.position - _home;
                    var flat = new Vector2(gap.x, gap.z).magnitude;
                    if (flat > AndiraSites.Notice || Haunt.Cave && Mathf.Abs(gap.y) > 13f) return;
                    Rouse();
                    return;
                case Mood.Wake:
                    _cloud = Vector3.Lerp(_cloud, Ahead(chest, 5.5f, 2.4f), 1f - Mathf.Exp(-2.2f * dt));
                    if (_clock > 1.1f) Go(Mood.Hunt);
                    return;
                case Mood.Hunt:
                    // A breath between waves, whirling a little farther off.
                    _cloud = Vector3.Lerp(_cloud, Ahead(chest, 6.4f, 2.5f), 1f - Mathf.Exp(-2.6f * dt));
                    if (_clock < (_waves == 0 ? 0.3f : 1.5f)) return;
                    Choose();
                    if (_wave.Count == 0) return;
                    Go(Mood.Gather);
                    _voice.Say(AndiraVoice.Line.Dive);
                    return;
                case Mood.Gather:
                    _cloud = Vector3.Lerp(_cloud, chest + _side * 4.6f + Vector3.up * 0.7f, 1f - Mathf.Exp(-5f * dt));
                    if (_clock < AndiraSites.GatherSeconds) return;
                    _blocked = _landed = false;
                    for (var i = 0; i < _wave.Count; i++)
                    {
                        if (_wave[i].State != Wing.Fly) continue;
                        Put(_wave[i], Wing.Dive);
                        _wave[i].Wait = i * 0.055f;
                        _wave[i].Bitten = false;
                    }

                    _waves++;
                    Go(Mood.Dive);
                    return;
                case Mood.Dive:
                    var diving = false;
                    foreach (var bat in _wave) diving |= bat.State == Wing.Dive;
                    if (!diving || _clock > 2f) Go(Mood.Hunt);
                    return;
                case Mood.Leave:
                    if (_clock > 4f) Vanish();
                    return;
            }
        }

        /// <summary>A point before the hero, on the side he looks at, so that he sees them come.</summary>
        private Vector3 Ahead(Vector3 chest, float metres, float up)
        {
            var cam = Camera.main;
            var look = cam != null ? cam.transform.forward : _hero.forward;
            look.y = 0f;
            look = look.sqrMagnitude > 0.01f ? look.normalized : _hero.forward;
            return Open(chest, chest + look * metres + Vector3.up * (up - 1.15f));
        }

        /// <summary>Not through rock or walls: the last open point of the way.</summary>
        private static Vector3 Open(Vector3 from, Vector3 to)
        {
            var way = to - from;
            return Physics.SphereCast(from, 0.35f, way.normalized, out var hit, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Health>() == null
                ? from + way.normalized * Mathf.Max(1.2f, hit.distance - 0.3f) : to;
        }

        internal void Rouse()
        {
            if (Now != Mood.Calm) return;
            foreach (var bat in _bats)
                if (bat.State == Wing.Hang)
                {
                    Put(bat, Wing.Fly);
                    bat.Speed = Vector3.down * 2.5f + bat.Facing * Vector3.up * -0.6f;
                }

            _voice.Say(AndiraVoice.Line.Wake);
            Go(Mood.Wake);
        }

        private void Choose()
        {
            _wave.Clear();
            _side = Ahead(Chest, 4.6f, 1.15f) - Chest;
            _side.y = 0f;
            _side = _side.sqrMagnitude > 0.01f ? _side.normalized : _hero.forward;
            foreach (var bat in _bats)
            {
                if (bat.State != Wing.Fly) continue;
                _wave.Add(bat);
                if (_wave.Count >= AndiraSites.WaveSize) return;
            }
        }

        /// <summary>The swarm is broken: what one creature gives to the flasks, and something it had gathered.</summary>
        private void Spoils()
        {
            var part = MaterialCatalog.Find("ambar");
            if (part != null) MaterialPickup.Spawn(part, Ground(_hero.position + _side * 1.4f));
            _world.Player.LifeFlask.Gain(FlaskModel.KillCharge);
            _world.Player.ManaFlask.Gain(FlaskModel.KillCharge);
            _world.Player.AddLog("O bando de andirás se desfez.");
        }

        private Vector3 Ground(Vector3 at)
        {
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) at.y = hit.point.y + 0.05f;
            return at;
        }

        // ---------------------------------------------------------------- blows

        private int _chain;

        /// <summary>A bat was struck down. The ones that fly against it go with it.</summary>
        private void Strike(Bat bat)
        {
            if (bat.State == Wing.Fall || bat.State == Wing.Gone) return;
            var push = bat.Health.LastHitDirection;
            Put(bat, Wing.Fall);
            bat.Speed = push * 4.5f + Vector3.up * 1.6f + UnityEngine.Random.insideUnitSphere * 1.2f;
            _voice.Say(AndiraVoice.Line.Fall, 0.05f);
            if (Now == Mood.Calm) Rouse();
            if (_chain > 0) return;
            _chain++;
            foreach (var other in _bats)
                if (other != bat && other.State != Wing.Fall && other.State != Wing.Gone && other.State != Wing.Hang && (other.At - bat.At).sqrMagnitude < AndiraSites.Cleave * AndiraSites.Cleave)
                    other.Health.TakeDamage(99f, Element.None, true, push.sqrMagnitude > 0.01f ? push : other.At - bat.At);
            _chain--;
        }

        private void Daze(Bat bat, float seconds)
        {
            Put(bat, Wing.Dazed);
            bat.Wait = seconds;
            // Thrown off the shield, to sword's reach before it and no farther.
            var front = _hero.forward;
            var side = Vector3.Cross(Vector3.up, front);
            bat.Aim = front * Mathf.Lerp(1.05f, 1.55f, bat.Reach - 0.5f) + side * (Mathf.Sin(bat.Orbit) * 0.6f) + Vector3.up * (bat.Rise * 0.28f - 0.08f);
            // Only the ones already at the shield bounce; the others are still coming.
            if ((bat.At - Chest).sqrMagnitude < 1.6f * 1.6f) bat.Speed = front * 3f + Vector3.up * 0.8f;
        }

        private void Bite(Bat bat)
        {
            bat.Bitten = true;
            if (_blocked)
            {
                Daze(bat, AndiraSites.DazeSeconds);
                return;
            }

            if (_heroHealth.IsInvulnerable) return;
            var attack = AndiraSites.Bite;
            if (_shield != null && _shield.TryIntercept(attack, _hero.position + _side * 2f, out var through, out var perfect))
            {
                // One shield, one blow for the whole wave.
                _blocked = true;
                var seconds = perfect ? AndiraSites.PerfectDazeSeconds : AndiraSites.DazeSeconds;
                foreach (var other in _bats)
                    if (other.State == Wing.Dive || perfect && other.State == Wing.Fly) Daze(other, seconds + (other.Orbit % 1f) * 0.4f);
                if (!_landed) Met?.Invoke(0, true);
                _landed = true;
                attack = through;
                if (attack <= 0) return;
            }

            _heroHealth.TakeDamage(attack, Element.None, direction: bat.Speed);
            Met?.Invoke(1, false);
            _landed = true;
        }

        // ---------------------------------------------------------------- the wings

        private void Fly(Bat bat, float dt)
        {
            bat.Clock += dt;
            var chest = Chest;
            float wide = 1f, fold = 0f, lit = 0f;
            var roll = 0f;
            switch (bat.State)
            {
                case Wing.Hang:
                    // Asleep: a slow breath, and now and then a wing that settles.
                    bat.At = bat.Roost;
                    bat.Facing = Hanging(bat) * Quaternion.Euler(2.5f * Mathf.Sin(Time.time * 0.9f + bat.Orbit * 3f), 0f, 3f * Mathf.Sin(Time.time * 0.6f + bat.Orbit));
                    fold = 1f - 0.05f * Mathf.Max(0f, Mathf.Sin(Time.time * 0.7f + bat.Orbit * 5f));
                    wide = 0f;
                    break;
                case Wing.Fly:
                {
                    var gathering = Now == Mood.Gather && _wave.Contains(bat);
                    var radius = Now == Mood.Calm ? 5.5f : gathering ? 1.05f : 2.7f;
                    var spin = Now == Mood.Calm ? 0.75f : gathering ? 4.2f : 2.6f;
                    bat.Orbit += spin * bat.Pace * dt;
                    var ring = new Vector3(Mathf.Cos(bat.Orbit), 0f, Mathf.Sin(bat.Orbit)) * (radius * bat.Reach);
                    var goal = (Now == Mood.Leave ? bat.At + Vector3.up * 8f + ring : _cloud + ring) + Vector3.up * (bat.Rise * (gathering ? 0.45f : 1.1f) + 0.35f * Mathf.Sin(Time.time * 2.1f + bat.Reach * 9f));
                    if (Now == Mood.Calm && Haunt.Cave)
                    {
                        goal = bat.Roost - Vector3.up * 0.3f;
                        if ((goal - bat.At).sqrMagnitude < 0.5f) { Put(bat, Wing.Hang); return; }
                    }

                    var top = Now == Mood.Calm ? 5f : 8.5f;
                    var want = Vector3.ClampMagnitude((goal - bat.At) * 3.2f, top);
                    bat.Speed = Vector3.Lerp(bat.Speed, want, 1f - Mathf.Exp(-(gathering ? 7f : 4.5f) * dt));
                    // The jitter of a bat: it never flies straight.
                    bat.Speed += new Vector3(Mathf.Sin(Time.time * 6.1f * bat.Pace + bat.Rise * 8f), Mathf.Sin(Time.time * 7.7f + bat.Reach * 11f), Mathf.Cos(Time.time * 5.3f + bat.Rise * 5f)) * (7f * dt);
                    lit = gathering ? Mathf.Clamp01(_clock / 0.7f) : 0f;
                    Move(bat, dt, true);
                    if (Now == Mood.Leave)
                    {
                        bat.Dust = Mathf.Clamp01((_clock - 1.2f) / 1.6f);
                        if (bat.Dust >= 1f) { Put(bat, Wing.Gone); return; }
                    }

                    break;
                }
                case Wing.Dive:
                    lit = 1f;
                    if ((bat.Wait -= dt) > 0f)
                    {
                        // Drawn back like a string, for an instant.
                        bat.Speed = Vector3.Lerp(bat.Speed, _side * 1.5f, 1f - Mathf.Exp(-10f * dt));
                        Move(bat, dt, true);
                        break;
                    }

                    var to = chest + Vector3.Cross(Vector3.up, _side) * (Mathf.Sin(bat.Reach * 40f) * 0.28f) + Vector3.up * (bat.Rise * 0.24f) - bat.At;
                    if (!bat.Bitten && to.magnitude > 1.6f) bat.Aim = to.normalized;
                    bat.Speed = Vector3.Lerp(bat.Speed, bat.Aim * DiveSpeed, 1f - Mathf.Exp(-9f * dt));
                    wide = 0.35f;
                    fold = 0.28f;
                    var before = bat.At;
                    Move(bat, dt, false);
                    if (!bat.Bitten && Close(before, bat.At, chest)) Bite(bat);
                    // Past him, or lost: up and around again.
                    if (bat.State == Wing.Dive && bat.Clock > (bat.Bitten ? 0.75f : 1.25f)) Put(bat, Wing.Fly);
                    break;
                case Wing.Dazed:
                {
                    var goal = chest + bat.Aim + Vector3.up * (0.10f * Mathf.Sin(Time.time * 5f + bat.Orbit));
                    bat.Speed = Vector3.Lerp(bat.Speed, Vector3.ClampMagnitude((goal - bat.At) * 7f, 8f), 1f - Mathf.Exp(-6f * dt));
                    Move(bat, dt, true);
                    roll = 38f * Mathf.Sin(bat.Clock * 9f + bat.Orbit);
                    wide = 0.65f;
                    if (bat.Clock > bat.Wait) Put(bat, Wing.Fly);
                    break;
                }
                case Wing.Fall:
                    bat.Speed += Vector3.down * (15f * dt);
                    bat.At += bat.Speed * dt;
                    bat.Facing = Quaternion.AngleAxis(720f * dt * bat.Pace, new Vector3(bat.Rise, 0.4f, 1f - Mathf.Abs(bat.Rise))) * bat.Facing;
                    wide = 0.15f;
                    fold = 0.45f;
                    bat.Dust = Mathf.Clamp01((bat.Clock - 0.22f) / 0.55f);
                    if (bat.Dust >= 1f) { Put(bat, Wing.Gone); return; }
                    break;
            }

            if (bat.State != Wing.Hang && bat.State != Wing.Fall)
            {
                // Nose along the flight, banking into the turn; the dazed keep looking at him.
                var nose = bat.State == Wing.Dazed ? -_side + Vector3.up * 0.2f : bat.Speed;
                if (nose.sqrMagnitude > 0.04f)
                {
                    nose = nose.normalized;
                    nose.y = Mathf.Clamp(nose.y, -0.75f, 0.6f);
                    var turn = Vector3.Dot(bat.Facing * Vector3.right, nose);
                    bat.Facing = Quaternion.Slerp(bat.Facing, Quaternion.LookRotation(nose) * Quaternion.Euler(-12f, 0f, roll - turn * 45f), 1f - Mathf.Exp(-9f * dt));
                }
            }

            var ease = 1f - Mathf.Exp(-9f * dt);
            bat.Wide = Mathf.Lerp(bat.Wide, wide, ease);
            bat.Fold = Mathf.Lerp(bat.Fold, fold, ease);
            bat.Lit = Mathf.Lerp(bat.Lit, lit, ease);
            bat.Phase += bat.Beat * (bat.State == Wing.Dazed ? 1.25f : 0.8f + 0.25f * Mathf.Clamp01(bat.Speed.y * 0.3f)) * dt;
            bat.Body.SetPositionAndRotation(bat.At, bat.Facing);
        }

        private static bool Close(Vector3 from, Vector3 to, Vector3 chest) =>
            PrismBeams.Gap(from, to, chest - Vector3.up * 0.55f, chest + Vector3.up * 0.40f) < 0.55f;

        /// <summary>One step that never enters rock, ground or a wall.</summary>
        private void Move(Bat bat, float dt, bool soft)
        {
            var step = bat.Speed * dt;
            var length = step.magnitude;
            if (length < 1e-5f) return;
            if (Physics.Raycast(bat.At, step / length, out var hit, length + 0.22f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Health>() == null)
            {
                bat.Speed = Vector3.Reflect(bat.Speed, hit.normal) * 0.7f + hit.normal * 0.8f;
                if (!soft) Put(bat, Wing.Fly);
                return;
            }

            bat.At += step;
            if (Haunt.Cave) return;
            var floor = _world.Field.Height(bat.At.x - _world.Origin.x, bat.At.z - _world.Origin.z) + _world.Origin.y + 0.45f;
            if (bat.At.y < floor) bat.At.y = floor;
        }

        private void Draw(Vector3 eye)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            int near = 0, far = _bats.Count;
            foreach (var bat in _bats)
            {
                if (bat.State == Wing.Gone) continue;
                // The near ones fill the arrays from the start and the far ones from the end.
                var close = (bat.At - eye).sqrMagnitude < 15f * 15f;
                var i = close ? near++ : --far;
                _where[i] = Matrix4x4.TRS(bat.At, bat.Facing, Vector3.one * (Size * (0.92f + 0.10f * bat.Reach)));
                _flight[i] = new Vector4(bat.Phase, bat.Wide, bat.Fold, bat.Shade);
                _fate[i] = new Vector4(bat.Dust, bat.Lit, bat.Reach, 0f);
            }

            Batch(AndiraMesh.Near, 0, near);
            Batch(AndiraMesh.Far, far, _bats.Count - far);
        }

        private Matrix4x4[] _some = new Matrix4x4[0];
        private Vector4[] _someFlight, _someFate;

        private void Batch(Mesh mesh, int from, int count)
        {
            if (count <= 0) return;
            if (_some.Length == 0)
            {
                _some = new Matrix4x4[_where.Length];
                _someFlight = new Vector4[_where.Length];
                _someFate = new Vector4[_where.Length];
            }

            Array.Copy(_where, from, _some, 0, count);
            Array.Copy(_flight, from, _someFlight, 0, count);
            Array.Copy(_fate, from, _someFate, 0, count);
            _block.SetVectorArray(Flight, _someFlight);
            _block.SetVectorArray(Fate, _someFate);
            Graphics.DrawMeshInstanced(mesh, 0, AndiraMesh.Skin, _some, count, _block, ShadowCastingMode.On, false, 0, null, LightProbeUsage.Off);
        }
    }
}
