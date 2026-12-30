using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// The people of the valley: sends each one to the post of the hour, opens doors for them, takes them in from the rain
    /// and from danger, and keeps what the hero was asked to do. Whoever is far from the hero waits at the post, unseen.
    /// </summary>
    [DefaultExecutionOrder(44)]
    internal sealed class VillageLife : MonoBehaviour
    {
        /// <summary>From here on nobody is simulated (m).</summary>
        private const float Awake_ = 118f, Asleep_ = 132f;
        /// <summary>Inside a house whose rooms are not drawn, neither are its people.</summary>
        private const float RoomReach = 36f;

        internal static VillageLife Current { get; private set; }
        internal static Material PropPaint { get; private set; }

        internal readonly List<VillagerActor> People = new List<VillagerActor>();
        internal readonly List<Guizo> Bells = new List<Guizo>();
        /// <summary>Ids of the little bells already found.</summary>
        internal readonly HashSet<string> Found = new HashSet<string>();
        internal VillagePaths Paths { get; private set; }
        internal QuestLog Quests { get; private set; }
        /// <summary>The conversation on the screen, or null.</summary>
        internal Conversation Talk { get; private set; }
        /// <summary>Raised when somebody starts to talk with the hero.</summary>
        internal event Action<Conversation> Met;
        /// <summary>Raised when the hero wakes up from a night's rest.</summary>
        internal event Action Rested;

        /// <summary>The day of the world, and the last one when Cosme gave a fruit away.</summary>
        internal int Today => _sky != null ? _sky.Clock.Day : 0;
        internal int FruitDay = -1;

        /// <summary>Captures: this one waits at the shelter whatever the weather.</summary>
        internal VillagerActor Posed;

        private RegionWorld _world;
        private readonly Dictionary<Post, Spot> _spots = new Dictionary<Post, Spot>();
        private readonly Dictionary<House, float> _doors = new Dictionary<House, float>();
        private readonly Dictionary<VillagerActor, float> _alarm = new Dictionary<VillagerActor, float>();
        private List<ScatterInstance> _fruit;
        private IReadOnlyList<ScatterLayer> _layers;
        private AtmosphereController _sky;
        private double _lastHour = double.NaN;
        private float _wet = -1f, _nextLook;
        private bool _raining;

        // ------------------------------------------------------------------------------------------------ building

        internal static VillageLife Build(RegionWorld world, Transform root)
        {
            if (world.Data.id != "vale_inicial" || world.Houses == null || world.Houses.Count == 0 || world.Player == null) return null;
            var go = new GameObject("Moradores");
            go.transform.SetParent(root, false);
            var life = go.AddComponent<VillageLife>();
            life._world = world;
            life.Quests = new QuestLog(id => world.Player.Count(MaterialCatalog.Find(id)));
            life.Quests.Moved += life.OnQuestMoved;
            PropPaint = new Material(Shader.Find("Zeldexile/Camp")) { name = "Coisas dos moradores" };
            PropPaint.SetFloat("_Hearth", 0f);
            life.Paths = VillagePaths.Build(world, root);
            foreach (var who in Zeldexile.Domain.Villagers.All)
            {
                var actor = VillagerActor.Build(who, life.Paths, go.transform);
                if (actor == null) continue;
                actor.Hero = world.Player.transform;
                life.People.Add(actor);
                if (who.Nook != null) actor.Hang(life.SpotOf(who.Nook), go.transform);
            }

            // Walkers go around the hero.
            var block = world.Player.gameObject.AddComponent<NavMeshObstacle>();
            block.shape = NavMeshObstacleShape.Capsule;
            block.radius = 0.32f;
            block.height = 1.8f;
            block.center = Vector3.up * 0.9f;
            block.carving = false;
            Guizo.Hide(life, world, go.transform);
            return life;
        }

        private void Awake() => Current = this;

        private void OnEnable()
        {
            EnemyBrain.Killed += OnKilled;
            EchoBell.Tolled += OnBell;
            RestSpot.Opened += OnBed;
        }

        private void OnDisable()
        {
            EnemyBrain.Killed -= OnKilled;
            EchoBell.Tolled -= OnBell;
            RestSpot.Opened -= OnBed;
            if (_sky != null) _sky.BloodMoonRose -= OnBloodMoon;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (PropPaint != null) Destroy(PropPaint);
        }

        internal VillagerActor Find(string id)
        {
            foreach (var p in People) if (p.Definition.Id == id) return p;
            return null;
        }

        // ------------------------------------------------------------------------------------------------ posts

        /// <summary>Where a post stands in the world.</summary>
        internal Spot SpotOf(Post post)
        {
            if (_spots.TryGetValue(post, out var spot)) return spot;
            if (post.House != null) spot = InHouse(post);
            else if (post.Tree >= 0) spot = ByTree(post);
            else
            {
                var at = _world.WorldAt(post.U, post.V);
                // Boards and pavements stand over the ground.
                var high = Mathf.Max(at.y, _world.Origin.y) + (post.Roof ? 0.7f : 2f);
                if (Physics.Raycast(new Vector3(at.x, high, at.z), Vector3.down, out var hit, 3.4f, ~(1 << 2), QueryTriggerInteraction.Ignore) && post.Seat <= 0f) at.y = hit.point.y;
                spot = new Spot(at, post.Yaw, post.Seat, null, post.Quilt != null ? new Color(post.Quilt[0], post.Quilt[1], post.Quilt[2], 0.6f) : default, post.Quilt != null ? 0.48f : 0f);
            }
            return _spots[post] = spot;
        }

        private Spot InHouse(Post post)
        {
            foreach (var house in _world.Houses)
            {
                if (house.Site.Id != post.House) continue;
                if (!house.Perches.TryGetValue(post.Perch, out var perch)) throw new KeyNotFoundException($"{post.House} não tem lugar para {post.Perch}");
                return new Spot(house.transform.TransformPoint(perch.At), house.Site.Yaw + perch.Yaw, perch.Seat, house, perch.Quilt, perch.Half);
            }
            throw new KeyNotFoundException("Casa desconhecida: " + post.House);
        }

        /// <summary>Under the crown of a fruit tree, clear of bushes and rocks, with the basket at hand.</summary>
        private Spot ByTree(Post post)
        {
            var layers = _layers ??= ScatterCatalog.Default();
            if (_fruit == null)
            {
                _fruit = new List<ScatterInstance>();
                foreach (var inst in _world.Scatter)
                    if (layers[inst.Layer].Id == ScatterCatalog.OrangeTree || layers[inst.Layer].Id == ScatterCatalog.PearTree) _fruit.Add(inst);
            }
            float Far(ScatterInstance i) => (i.U - post.U) * (i.U - post.U) + (i.V - post.V) * (i.V - post.V);
            _fruit.Sort((a, b) => Far(a).CompareTo(Far(b)));
            var tree = _fruit[Mathf.Min(post.Tree, _fruit.Count - 1)];
            var home = new Vector2(post.U - tree.U, post.V - tree.V).normalized;
            var reach = 1.05f + 0.22f * tree.Scale;
            var level = _world.Field.Height(tree.U, tree.V);
            var best = float.MinValue;
            var side = Vector2.up;
            for (var k = 0; k < 16; k++)
            {
                var a = k * Mathf.PI / 8f;
                var way = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                Vector2 at = new Vector2(tree.U, tree.V) + way * reach;
                var room = 1.6f;
                foreach (var other in _world.Scatter)
                {
                    float du = other.U - at.x, dv = other.V - at.y;
                    if (du * du + dv * dv > 6f || other.U == tree.U && other.V == tree.V) continue;
                    var id = layers[other.Layer].Id;
                    if (id == ScatterCatalog.Pebble || id == ScatterCatalog.FlowerWhite || id == ScatterCatalog.FlowerYellow) continue;
                    room = Mathf.Min(room, Mathf.Sqrt(du * du + dv * dv));
                }
                var worth = room + 0.25f * Vector2.Dot(way, home) - 1.5f * Mathf.Abs(_world.Field.Height(at.x, at.y) - level);
                if (worth <= best) continue;
                best = worth;
                side = way;
            }

            var foot = side * reach;
            var yaw = Mathf.Atan2(-side.x, -side.y) * Mathf.Rad2Deg + 34f;
            var spot = new Spot(_world.WorldAt(tree.U + foot.x, tree.V + foot.y), yaw, 0f, null);
            var basket = foot + new Vector2(-side.y, side.x) * 0.72f;
            Basket(_world.WorldAt(tree.U + basket.x, tree.V + basket.y, -0.02f), yaw, layers[tree.Layer].Id == ScatterCatalog.PearTree);
            return spot;
        }

        /// <summary>The basket stays under the tree: whoever picks there comes back to it.</summary>
        private void Basket(Vector3 at, float yaw, bool pears)
        {
            var go = new GameObject("Cesto do pomar") { layer = 2 };
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = CampCraft.PropMesh(pears ? CampCraft.Prop.Pears : CampCraft.Prop.Oranges);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = PropPaint;
            go.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.010f, new Renderer[] { renderer }) });
        }

        /// <summary>Every change of the day that cannot be walked, for the tests and the captures.</summary>
        internal List<string> BrokenWays()
        {
            var broken = new List<string>();
            foreach (var who in Zeldexile.Domain.Villagers.All)
            {
                var round = new List<Post>();
                foreach (var stop in who.Day) round.AddRange(stop.Posts);
                for (var i = 0; i < round.Count; i++)
                    foreach (var to in new[] { round[(i + 1) % round.Count], who.Shelter, who.Nook })
                    {
                        if (to == null || ReferenceEquals(to, round[i])) continue;
                        Vector3 a = SpotOf(round[i]).At, b = SpotOf(to).At;
                        if (Paths.Way(a, b) >= 0f) continue;
                        var house = SpotOf(round[i]).House ?? SpotOf(to).House;
                        var end = Paths.End(a, b);
                        broken.Add($"{who.Id}: {round[i].Key} -> {to.Key}, até {(house != null ? house.transform.InverseTransformPoint(end) : end)}");
                    }
            }
            return broken;
        }

        // ------------------------------------------------------------------------------------------------ each frame

        private void Update()
        {
            if (_sky == null)
            {
                _sky = AtmosphereController.Current;
                if (_sky == null) return;
                _sky.BloodMoonRose += OnBloodMoon;
                // A journey opened under the rain finds them already at home.
                _raining = _sky.IsRaining;
            }

            var hour = _sky.Clock.TotalHours;
            // The clock jumped (a night in bed): everybody is already where they should be.
            var jumped = double.IsNaN(_lastHour) || hour < _lastHour || hour - _lastHour > 0.25;
            _lastHour = hour;
            Shelter();
            if (Time.time >= _nextLook)
            {
                _nextLook = Time.time + 0.4f;
                WatchForDanger();
                WatchTheLake();
            }

            var hero = _world.Player.transform.position;
            var cam = Camera.main;
            var eye = cam != null ? cam.transform.position : hero;
            if (cam != null) GeometryUtility.CalculateFrustumPlanes(cam, _sight);
            foreach (var actor in People)
            {
                var post = Wanted(actor);
                // What they wear goes with the hour, not with where the rain sends them.
                var night = VillagerActor.ByNight(actor.Definition.PostAt(_sky.Clock.Hour).Duty);
                var spot = SpotOf(post);
                var away = Mathf.Min(Flat(hero, actor.Goal != null ? actor.transform.position : spot.At), Flat(hero, spot.At));
                away = Mathf.Min(away, Flat(eye, actor.Goal != null ? actor.transform.position : spot.At));
                var dormant = away > (actor.Dormant ? Awake_ : Asleep_);
                if (dormant)
                {
                    actor.Rest(true);
                    actor.Dress(night);
                    if (!ReferenceEquals(actor.Goal, post) || actor.Step != VillagerActor.Phase.Settled) actor.Put(post, spot);
                    continue;
                }

                if (actor.Dormant || actor.Goal == null || (jumped || actor == Posed) && actor.Goal != post)
                {
                    actor.Rest(false);
                    actor.Dress(night);
                    actor.Put(post, spot);
                }
                else if (!_alarm.ContainsKey(actor) && (Talk == null || Talk.Who != actor) && actor.MustChange(night)) actor.Send(actor.Definition.Nook, SpotOf(actor.Definition.Nook), 0);
                else actor.Send(post, spot, _alarm.ContainsKey(actor) ? 2 : _raining && !actor.Definition.PostAt(_sky.Clock.Hour).Covered ? 1 : 0);
                actor.Show(Seen(actor, eye));
                var gap = Mathf.Min(Flat(hero, actor.transform.position), Flat(eye, actor.transform.position));
                actor.StandStill(Spares && gap > actor.Earshot && actor.MayStandStill && !(actor.Shown && InView(actor.transform.position)), gap > 42f);
                actor.KeepPace(Spares ? Flat(eye, actor.transform.position) : 0f);
            }

            Pair();
            Doors(hero);
            Talk?.Tick(PlayerInputReader.PresentationDelta);
            Blink(PlayerInputReader.PresentationDelta);
            Night(PlayerInputReader.PresentationDelta);
        }

        /// <summary>The captures of the people look at them with cameras of their own, and the tests from anywhere: there nobody stands still.</summary>
        private static readonly bool Spares = !Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-zxatores") < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-zxmoradores") < 0;
        private readonly Plane[] _sight = new Plane[6];

        /// <summary>With room to spare on every side, so that a quick turn of the camera finds everybody already moving.</summary>
        private bool InView(Vector3 at)
        {
            at.y += 0.9f;
            foreach (var plane in _sight) if (plane.GetDistanceToPoint(at) < -5f) return false;
            return true;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        private Post Wanted(VillagerActor actor)
        {
            var post = actor.Definition.PostAt(_sky.Clock.Hour);
            if (actor.Goal != null && Talk != null && Talk.Who == actor) return actor.Goal;
            if (actor == Posed || _alarm.ContainsKey(actor) || _raining && !post.Covered) return actor.Definition.Shelter;
            return post;
        }

        /// <summary>Rain sends people in after a moment, and lets them out a while after it stops.</summary>
        private void Shelter()
        {
            if (_sky.IsRaining == _raining) { _wet = -1f; return; }
            if (_wet < 0f) _wet = Time.time + (_raining ? 14f : 3f);
            if (Time.time < _wet) return;
            _raining = _sky.IsRaining;
            _wet = -1f;
        }

        private bool Seen(VillagerActor actor, Vector3 eye)
        {
            foreach (var house in _world.Houses)
                if (house.Room.Depth(actor.transform.position + Vector3.up) > 0f)
                    return Flat(eye, house.transform.position) < RoomReach + house.Site.Width * 0.5f || house.Site.Kind == BuildingKind.Barn;
            return true;
        }

        /// <summary>An angry creature nearby: whoever is out runs home until it is quiet again.</summary>
        private void WatchForDanger()
        {
            foreach (var actor in People)
            {
                if (actor.Dormant) { _alarm.Remove(actor); continue; }
                foreach (var enemy in EnemyBrain.Active)
                {
                    if (enemy == null || !enemy.IsAware || enemy.Health.IsDead) continue;
                    if ((enemy.transform.position - actor.transform.position).sqrMagnitude > 17f * 17f) continue;
                    _alarm[actor] = Time.time + 14f;
                    if (Talk != null && Talk.Who == actor) Leave();
                    break;
                }
                if (_alarm.TryGetValue(actor, out var until) && Time.time > until) _alarm.Remove(actor);
            }
        }

        /// <summary>Two people whose posts face each other take turns to talk.</summary>
        private void Pair()
        {
            foreach (var a in People) a.Partner = null;
            for (var i = 0; i < People.Count; i++)
            {
                var a = People[i];
                if (!Chatting(a) || a.Partner != null) continue;
                for (var k = i + 1; k < People.Count; k++)
                {
                    var b = People[k];
                    if (!Chatting(b) || (a.transform.position - b.transform.position).sqrMagnitude > 6f) continue;
                    a.Partner = b;
                    b.Partner = a;
                    a.Speaker = Mathf.Repeat(Time.time + i * 3.7f, 15f) < 7.5f;
                    b.Speaker = !a.Speaker;
                    break;
                }
            }
        }

        private static bool Chatting(VillagerActor a) =>
            !a.Dormant && !a.IsTalking && a.Step == VillagerActor.Phase.Settled && a.Goal != null && a.Goal.Duty == Duty.Chat;

        /// <summary>Opens the door in front of whoever crosses it, and closes it behind them. What the hero left open stays open.</summary>
        private void Doors(Vector3 hero)
        {
            foreach (var house in _world.Houses)
            {
                var door = house.Door;
                if (door == null) continue;
                var sill = door.transform.position;
                var crossing = false;
                foreach (var actor in People)
                {
                    if (actor.Dormant || actor.Step == VillagerActor.Phase.Settled) continue;
                    var gap = Flat(actor.transform.position, sill);
                    if (gap > 2.4f || Mathf.Abs(actor.transform.position.y - sill.y) > 2f) continue;
                    var inside = house.transform.InverseTransformPoint(actor.transform.position).z < house.Site.Depth * 0.5f - 0.35f;
                    var bound = actor.At.House == house && house.Room.Depth(actor.At.At + Vector3.up) > 0f;
                    // Close to the sill it counts as crossing until the far side is reached.
                    if (inside != bound && gap < 1.9f || gap < 0.75f) { crossing = true; break; }
                }

                if (crossing)
                {
                    if (!door.Open) door.Swing(true);
                    else if (!_doors.ContainsKey(house)) continue;
                    _doors[house] = Time.time + 0.9f;
                }
                else if (_doors.TryGetValue(house, out var close) && Time.time > close && Flat(hero, sill) > 1.7f)
                {
                    door.Swing(false);
                    _doors.Remove(house);
                }
            }
        }

        // ------------------------------------------------------------------------------------------------ the hero

        internal void Meet(VillagerActor who, PlayerCharacter hero)
        {
            if (who.Veiled)
            {
                hero.Tell(who.Definition.Name, "Está trocando de roupa. Espere um instante.");
                return;
            }
            if (who.IsSleeping)
            {
                hero.Tell(who.Definition.Name, "Dorme a sono solto. Melhor voltar de dia.");
                return;
            }
            Leave();
            Talk = new Conversation(this, who, hero, _sky != null ? _sky.Clock.Hour : 12f);
            who.Attend(hero.transform);
            PortraitShot.On(_world.Motor.CameraRig);
            Met?.Invoke(Talk);
        }

        internal void Leave()
        {
            if (Talk == null) return;
            var over = Talk;
            Talk = null;
            if (over.Who != null) over.Who.Attend(null);
            over.End();
        }

        private void OnBed(RestSpot bed)
        {
            var name = bed.House == Encampment.HeroBed ? Encampment.HeroTent : "";
            foreach (var land in RegionWorld.All)
                if (land.Houses != null)
                    foreach (var house in land.Houses) if (house.Site.Id == bed.House) name = house.Site.Name;
            Leave();
            Talk = new Conversation(this, bed, _world.Player, name);
            Met?.Invoke(Talk);
        }

        /// <summary>An awake enemy close to the hero: nobody sleeps.</summary>
        internal bool Danger
        {
            get
            {
                foreach (var enemy in EnemyBrain.Active)
                    if (enemy != null && enemy.IsAware && !enemy.Health.IsDead &&
                        (enemy.transform.position - _world.Player.transform.position).sqrMagnitude < 30f * 30f) return true;
                return false;
            }
        }

        // ------------------------------------------------------------------------------------------------ a night's rest

        private const float Closing = 1.1f, Dark = 0.9f, Opening = 1.4f;
        private float _night = -1f, _until;
        private bool _slept;

        /// <summary>0 awake .. 1 eyes closed, for the veil of the HUD.</summary>
        internal float Veil => _night < 0f ? _blink < 0f ? 0f : Mathf.Clamp01(Mathf.Min(_blink / Shut, (Shut + Unseen + Reopen - _blink) / Reopen)) : _night < Closing ? Mathf.SmoothStep(0f, 1f, _night / Closing)
            : _night < Closing + Dark ? 1f : Mathf.SmoothStep(1f, 0f, (_night - Closing - Dark) / Opening);
        internal bool Sleeping => _night >= 0f;

        private const float Shut = 0.24f, Unseen = 0.12f, Reopen = 0.34f;
        private float _blink = -1f;
        private System.Action _unseen;
        /// <summary>The eyes are closing, or opening again, over a change of place.</summary>
        internal bool Blinking => _blink >= 0f;

        /// <summary>Closes the eyes for an instant and does something nobody should see being done.</summary>
        internal void Blink(System.Action unseen)
        {
            _unseen?.Invoke();
            _unseen = unseen;
            _blink = 0f;
        }

        private void Blink(float dt)
        {
            if (_blink < 0f) return;
            // The first time a head of hair is hung is a long frame: it does not eat the opening.
            _blink += Mathf.Min(dt, 0.05f);
            if (_blink >= Shut && _unseen != null)
            {
                var act = _unseen;
                _unseen = null;
                act();
            }
            if (_blink > Shut + Unseen + Reopen) _blink = -1f;
        }

        /// <summary>The hero has another hairstyle, and keeps it.</summary>
        internal event System.Action Combed;
        internal void Kept() => Combed?.Invoke();

        /// <summary>Is she where the mirror is?</summary>
        internal bool AtTheMirror(VillagerActor who) => Flat(who.transform.position, MirrorSpot) < 5f;
        private Vector3 MirrorSpot
        {
            get
            {
                var (u, v, _) = Encampment.Braider.At(Encampment.BraidShow.right, Encampment.BraidShow.front);
                return _world.WorldAt(u, v, 0.06f);
            }
        }

        /// <summary>Stands the hero in the light before the tent of Chiquinha, looking away from it, or back to somebody.</summary>
        internal void StandByTheMirror(Transform towards = null)
        {
            var at = MirrorSpot;
            var way = towards != null ? Vector3.ProjectOnPlane(towards.position - at, Vector3.up) : Quaternion.Euler(0f, Encampment.Braider.Yaw, 0f) * Vector3.forward;
            _world.Motor.StandAt(at, Quaternion.LookRotation(way).eulerAngles.y);
        }

        internal Player.ThirdPersonCamera View => _world.Motor.CameraRig;
        internal float WakeHour => _until;

        /// <summary>Closes the eyes, lets the hours pass until the given one, and wakes up healed.</summary>
        internal void Sleep(float untilHour)
        {
            if (Sleeping) return;
            _until = untilHour;
            _night = 0f;
            _slept = false;
        }

        private void Night(float dt)
        {
            if (_night < 0f) return;
            _night += dt;
            if (!_slept && _night > Closing + 0.15f)
            {
                _slept = true;
                var hours = Mathf.Repeat(_until - _sky.Clock.Hour, 24f);
                _sky.Sleep(hours < 0.5f ? hours + 24f : hours);
                var hero = _world.Player;
                hero.Health.HealFully();
                hero.RefillFlasks();
                hero.AddLog("Você descansou.");
            }
            if (_night <= Closing + Dark + Opening) return;
            _night = -1f;
            Rested?.Invoke();
        }

        private void OnQuestMoved(QuestDefinition quest, QuestState state)
        {
            var hero = _world.Player;
            if (state == QuestState.Done) hero.Announce("Missão cumprida: " + quest.Name);
            else if (state == QuestState.Ready) hero.Announce($"{quest.Name}: volte a falar com {Zeldexile.Domain.Villagers.Find(quest.Giver).Name}");
            else if (Quests.Progress(quest) > 0) hero.AddLog($"{quest.Name}: {Quests.Describe(quest)}");
        }

        private void OnKilled(EnemyBrain enemy)
        {
            if (enemy != null && enemy.TryGetComponent<Characters.GoblinActor>(out _)) Quests.Defeated(QuestCatalog.Goblin);
        }

        private void OnBell(string sight) => Quests.Witnessed(sight);

        /// <summary>Mestre Raimundo's barge: seen by whoever dives down to it.</summary>
        private void WatchTheLake()
        {
            if (_world.Motor == null || !_world.Motor.Diving) return;
            var p = _world.Player.transform.position - _world.Origin;
            float u = p.x - 726f, v = p.z - 371f;
            if (u * u + v * v > 13f * 13f || p.y > _world.Field.Height(726f, 371f) + 9f) return;
            if (Quests.Witnessed(QuestCatalog.Wreck))
                _world.Player.Tell("Batelão afundado", "O casco está inteiro. A carga virou casa de peixe, e no costado ainda se lê um nome: Benedita.");
        }

        /// <summary>The moon counts everybody again: whoever is written in it forgets the hero.</summary>
        private void OnBloodMoon()
        {
            foreach (var p in People)
            {
                if (!p.Definition.Counted || !p.Met) continue;
                p.Met = false;
                p.Forgot = true;
            }
        }
    }
}
