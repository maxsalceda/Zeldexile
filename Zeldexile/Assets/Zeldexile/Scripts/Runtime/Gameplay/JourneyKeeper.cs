using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;
using Zeldexile.World.Village;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// Keeps the journey: gathers what changed in the world, writes it by itself at the moments that matter, and puts
    /// everything back when the player continues. Only a session opened by the title screen is written; captures, tests
    /// and scenes opened straight from the editor leave the disk alone unless they ask for it.
    /// </summary>
    [DefaultExecutionOrder(900)]
    internal sealed class JourneyKeeper : MonoBehaviour
    {
        /// <summary>Between two saves asked by nobody, and between two saves of any kind that the game itself decides (s).</summary>
        private const float Every = 150f, Apart = 8f;
        /// <summary>A moment for the reward to reach the bag before it is written (s).</summary>
        private const float Settling = 1.5f;
        /// <summary>Things left on the ground that are remembered; the oldest go first.</summary>
        private const int MostDrops = 250;

        internal static JourneyKeeper Current { get; private set; }
        /// <summary>This session writes the journey.</summary>
        internal static bool Keeping { get; private set; }
        private static JourneyData _opening;

        /// <summary>When the last save finished (unscaled time), for the notice of the HUD.</summary>
        internal float SavedAt { get; private set; } = float.NegativeInfinity;
        /// <summary>Why the last save did not reach the disk, or null.</summary>
        internal string Trouble { get; private set; }
        /// <summary>Seconds this journey has been played.</summary>
        internal double Played => _played;

        private RegionWorld _world;
        private AtmosphereController _sky;
        private EnemyBrain[] _creatures;
        private TrialChest[] _chests;
        private Vector3 _spot;
        private float _heading, _nextLook, _due, _asked = float.PositiveInfinity, _lastSave, _complained = float.NegativeInfinity;
        private double _played;
        private Task<string> _writing;

        /// <summary>
        /// The next region to open belongs to this journey, or to a new one of this hero when there is none. The region
        /// builds the body before it takes the journey, so who is played is settled here.
        /// </summary>
        internal static void Begin(JourneyData journey, string hero = null)
        {
            _opening = journey;
            Keeping = true;
            Play(journey != null ? journey.hero.body : hero);
        }

        /// <summary>Back to a session that writes nothing (tests).</summary>
        internal static void Forget()
        {
            _opening = null;
            Keeping = false;
            Play(null);
        }

        /// <summary>Who was asked for on the command line comes first, then the journey's hero, then the first one.</summary>
        private static void Play(string hero)
        {
            Owner = Heroes.Find(hero).Id;
            Heroes.Pick(BuildCapture.Hero ?? hero);
        }

        /// <summary>Whose journey it is, whoever the command line put in its place for this session.</summary>
        internal static string Owner { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Forget();
            Current = null;
        }

        /// <summary>The journey this region continues, once.</summary>
        internal static JourneyData Take()
        {
            var journey = _opening;
            _opening = null;
            return journey;
        }

        internal static JourneyKeeper Attach(RegionWorld world, Transform root, JourneyData journey)
        {
            if (world.Player == null || world.Motor == null) return null;
            var keeper = root.gameObject.AddComponent<JourneyKeeper>();
            keeper._world = world;
            keeper._sky = AtmosphereController.Current;
            // Dead gelecas leave the list of active creatures at night: this one never changes.
            keeper._creatures = Everywhere<EnemyBrain>();
            keeper._chests = Everywhere<TrialChest>();
            keeper._spot = world.SpawnPoint;
            keeper._heading = world.Player.transform.eulerAngles.y;
            if (journey != null) keeper.Resume(journey);
            // A new journey from the title starts with the bracelet still wrapped.
            else if (Keeping && world.Village != null) world.Village.Quests.Witnessed(Story.Began);
            keeper._lastSave = Time.unscaledTime;
            keeper._due = Time.unscaledTime + Every;
            keeper.Listen();
            return keeper;
        }

        /// <summary>The things of one kind in every region that stands now.</summary>
        private static T[] Everywhere<T>() where T : Component
        {
            var all = new List<T>();
            foreach (var region in RegionWorld.All) all.AddRange(region.Root.GetComponentsInChildren<T>(true));
            return all.ToArray();
        }

        private void Awake() => Current = this;

        private void Listen()
        {
            // After a fall the game takes the hero back to the entrance at once; the place of the fall is not a place to return to.
            _world.Player.Health.Died += OnFell;
            if (!Keeping) return;
            TrialChest.Emptied += OnChest;
            CookingPot.Opened += OnFire;
            GoddessStatue.Opened += OnStatue;
            if (_world.Village == null) return;
            _world.Village.Rested += Ask;
            _world.Village.Combed += Ask;
            _world.Village.Quests.Moved += OnQuest;
            _world.Village.Quests.Learned += OnLearned;
        }

        private void OnDestroy()
        {
            TrialChest.Emptied -= OnChest;
            CookingPot.Opened -= OnFire;
            GoddessStatue.Opened -= OnStatue;
            if (Current == this) Current = null;
        }

        private void OnFell(Health _) => _spot = _world.SpawnPoint;
        private void OnChest(TrialChest _) => Ask();
        private void OnFire(CookingPot _) => Ask();
        private void OnStatue(GoddessStatue _) => Ask();
        private void OnQuest(QuestDefinition _, QuestState __) => Ask();
        private void OnLearned(string _) => Ask();

        /// <summary>Something worth keeping happened: write it as soon as it settles.</summary>
        internal void Ask() => _asked = Mathf.Min(_asked, Mathf.Max(Time.unscaledTime + Settling, _lastSave + Apart));

        // ------------------------------------------------------------------------------------------------ each frame

        private void Update()
        {
            var now = Time.unscaledTime;
            // Time in another window does not count.
            _played += Mathf.Min(Time.unscaledDeltaTime, 0.25f);
            if (now >= _nextLook)
            {
                _nextLook = now + 0.4f;
                Tread();
            }

            Finish();
            if (!Keeping || _writing != null) return;
            if (now >= _asked && Ready) Write();
            // Alone, it waits for a quiet moment; after a long fight it does not wait any more.
            else if (now >= _due && Ready && (!Danger || now >= _due + Every)) Write();
        }

        /// <summary>The last place where the hero stood on something: nobody wakes up in the air or in the middle of the lake.</summary>
        private void Tread()
        {
            var motor = _world.Motor;
            var hero = _world.Player;
            if (motor.Current != PlayerMotor.State.Grounded || !motor.IsGrounded || hero.Health.IsDead || Away) return;
            _spot = motor.Feet;
            _heading = hero.transform.eulerAngles.y;
        }

        /// <summary>The free camera carries the hero around, hidden.</summary>
        private bool Away => _world.Player.Health.Untouchable;

        private bool Ready => !_world.Player.Health.IsDead && (_world.Village == null || !_world.Village.Sleeping);

        private bool Danger
        {
            get
            {
                var at = _world.Player.transform.position;
                foreach (var swarm in AndiraSwarm.All) if (swarm.IsHunting) return true;
                foreach (var enemy in EnemyBrain.Active)
                    if (enemy != null && enemy.IsAware && !enemy.Health.IsDead && (enemy.transform.position - at).sqrMagnitude < 30f * 30f) return true;
                return false;
            }
        }

        // ------------------------------------------------------------------------------------------------ writing

        /// <summary>Gathers the journey now and writes it while the game goes on.</summary>
        internal void Write()
        {
            var json = Written();
            var folder = JourneyFile.Folder;
            _writing = Task.Run(() => JourneyFile.Write(json, folder));
        }

        /// <summary>Writes and only then returns: closing the game, the console, the tests. Null when it worked.</summary>
        internal string WriteNow()
        {
            if (_writing != null)
            {
                _writing.Wait();
                Finish();
            }
            var trouble = JourneyFile.Write(Written(), JourneyFile.Folder);
            Report(trouble);
            return trouble;
        }

        private string Written()
        {
            _asked = float.PositiveInfinity;
            _lastSave = Time.unscaledTime;
            _due = _lastSave + Every;
            return JsonUtility.ToJson(Collect(), true);
        }

        private void Finish()
        {
            if (_writing == null || !_writing.IsCompleted) return;
            var trouble = _writing.IsFaulted ? _writing.Exception?.GetBaseException().Message : _writing.Result;
            _writing = null;
            Report(trouble);
        }

        private void Report(string trouble)
        {
            Trouble = trouble;
            if (trouble == null)
            {
                SavedAt = Time.unscaledTime;
                return;
            }

            Debug.LogError("Não consegui salvar a jornada: " + trouble);
            // It tries again soon, but does not repeat the warning every time.
            _due = Time.unscaledTime + 20f;
            if (Time.unscaledTime < _complained + 120f) return;
            _complained = Time.unscaledTime;
            _world.Player.Announce("Não consegui salvar o jogo. Veja se há espaço no disco.");
        }

        private void OnApplicationFocus(bool here)
        {
            // Whoever leaves for another window may not come back.
            if (!here && Keeping && _world != null && _writing == null && Ready && Time.unscaledTime > _lastSave + 20f) Write();
        }

        private void OnApplicationQuit()
        {
            if (Keeping && _world != null) WriteNow();
        }

        // ------------------------------------------------------------------------------------------------ what is kept

        internal JourneyData Collect()
        {
            var journey = new JourneyData { savedAt = DateTime.UtcNow.ToString("o"), playedSeconds = _played, region = _world.Data.id };
            var player = _world.Player;
            player.Save(journey.hero);
            journey.hero.body = Owner;
            Tread();
            var spot = _spot;
            var heading = _heading;
            var cds = WorldCoords.FromEngine(spot.x, spot.y, spot.z, heading);
            journey.hero.x = cds.X;
            journey.hero.y = cds.Y;
            journey.hero.z = cds.Z ?? 0f;
            journey.hero.heading = cds.H ?? 0f;
            journey.place = PlaceName(spot);
            if (_sky != null) _sky.Save(journey.sky);

            var village = _world.Village;
            if (village != null)
            {
                journey.quests = village.Quests.Save();
                foreach (var person in village.People)
                {
                    if (person.Met) journey.met.Add(person.Definition.Id);
                    if (person.Forgot) journey.forgot.Add(person.Definition.Id);
                }
                journey.bells.AddRange(village.Found);
                journey.fruitDay = village.FruitDay + 1;
            }

            if (HiddenOutfit.Current != null) journey.hidden.AddRange(HiddenOutfit.Current.Found);
            if (StoneSword.Current != null && StoneSword.Current.Drawn) journey.drawn.Add(SwordInStone.Id);
            foreach (var region in RegionWorld.All) journey.gathered.AddRange(region.Gathered());
            foreach (var chest in _chests)
                if (chest != null && chest.Opened) journey.chests.Add(Place(chest.TrialName, chest.transform.position));
            foreach (var creature in _creatures)
                if (creature != null && creature.Health.IsDead) journey.fallen.Add(Place(creature.Family.ToString(), creature.Home));
            Drops(journey.drops);
            foreach (var one in Scarecrow.All)
            {
                var stands = Place("", one.transform.position);
                journey.scarecrows.Add(new SavedScarecrow { x = stands.x, y = stands.y, z = stands.z, seed = one.State.Seed, felledAt = one.State.FelledAt, rustAt = one.State.RustAt });
            }
            return journey;
        }

        private static SavedPlace Place(string kind, Vector3 at)
        {
            var cds = WorldCoords.FromEngine(at.x, at.y, at.z, 0f);
            return new SavedPlace { kind = kind, x = cds.X, y = cds.Y, z = cds.Z ?? 0f };
        }

        private static Vector3 Engine(float x, float y, float z)
        {
            var cds = new Cds(x, y);
            return new Vector3(WorldCoords.EngineX(cds), WorldCoords.EngineY(z), WorldCoords.EngineZ(cds));
        }

        /// <summary>What creatures and the hero left on the ground.</summary>
        private void Drops(List<SavedDrop> drops)
        {
            void Add(Vector3 at, Action<SavedDrop> what)
            {
                var place = Place("", at);
                var drop = new SavedDrop { x = place.x, y = place.y, z = place.z };
                what(drop);
                drops.Add(drop);
            }

            foreach (var thing in Interactable.Active)
                switch (thing)
                {
                    case WeaponPickup gear when gear.Weapon != null && !gear.Taken && !gear.Respawns:
                        Add(gear.transform.position, d => d.weapon = SavedWeapon.Of(gear.Weapon));
                        break;
                    case ArmorPickup cloth when cloth.Piece != null && !cloth.Taken:
                        Add(cloth.transform.position, d => d.armor = SavedArmor.Of(cloth.Piece));
                        break;
                    case FlaskPickup bottle when bottle.Flask != null && !bottle.Taken:
                        Add(bottle.transform.position, d => d.flask = SavedFlask.Of(bottle.Flask));
                        break;
                }
            foreach (var goods in MaterialPickup.Active)
                if (goods != null && !goods.Taken && goods.Material != null && !IsHarvest(goods))
                    Add(goods.transform.position, d => d.material = new SavedCount(goods.Material.Id, goods.Amount));
            if (drops.Count > MostDrops) drops.RemoveRange(0, drops.Count - MostDrops);
        }

        private static bool IsHarvest(MaterialPickup goods)
        {
            foreach (var region in RegionWorld.All) if (region.IsHarvest(goods)) return true;
            return false;
        }

        private static string PlaceName(Vector3 at)
        {
            var best = 150f * 150f;
            var region = RegionWorld.At(at);
            var name = region.Data.name;
            float u = at.x - region.Origin.x, v = at.z - region.Origin.z;
            foreach (var list in new[] { region.Data.landmarks, region.Data.pois })
                foreach (var poi in list)
                {
                    var far = (poi.u - u) * (poi.u - u) + (poi.v - v) * (poi.v - v);
                    if (far >= best) continue;
                    best = far;
                    name = poi.name;
                }
            return name;
        }

        // ------------------------------------------------------------------------------------------------ putting it back

        /// <summary>The hero's things came back right after the hero was born; this is the rest of the world.</summary>
        private void Resume(JourneyData journey)
        {
            _played = journey.playedSeconds;
            if (_sky != null) _sky.Restore(journey.sky);

            var village = _world.Village;
            if (village != null)
            {
                village.Quests.Restore(journey.quests);
                village.FruitDay = journey.fruitDay - 1;
                foreach (var person in village.People)
                {
                    person.Met = journey.met.Contains(person.Definition.Id);
                    person.Forgot = journey.forgot.Contains(person.Definition.Id);
                }
                foreach (var bell in village.Bells.ToArray())
                    if (journey.bells.Contains(bell.Id))
                    {
                        village.Bells.Remove(bell);
                        bell.StayFound();
                    }
            }

            if (HiddenOutfit.Current != null) HiddenOutfit.Current.Restore(journey.hidden);
            if (StoneSword.Current != null && journey.drawn != null && journey.drawn.Contains(SwordInStone.Id)) StoneSword.Current.StayEmpty();

            foreach (var place in journey.chests)
            {
                var chest = Closest(_chests, place, c => c.transform.position, c => !c.Opened && c.TrialName == place.kind);
                if (chest != null) chest.StayOpen();
            }

            foreach (var place in journey.fallen)
            {
                var creature = Closest(_creatures, place, c => c.Home, c => !c.Health.IsDead && c.Family.ToString() == place.kind);
                if (creature != null) creature.StayFallen();
            }

            var figures = Scarecrow.All.ToArray();
            foreach (var saved in journey.scarecrows)
            {
                var one = Closest(figures, new SavedPlace { x = saved.x, y = saved.y, z = saved.z }, s => s.transform.position, _ => true);
                if (one != null) one.Restore(saved);
            }

            Physics.SyncTransforms();
            foreach (var drop in journey.drops) Leave(drop);
            Stand(journey.hero);
        }

        /// <summary>The thing of a saved place, even if a new version of the map moved it a little.</summary>
        private static T Closest<T>(T[] all, SavedPlace place, Func<T, Vector3> where, Func<T, bool> fits) where T : Component
        {
            var at = Engine(place.x, place.y, place.z);
            T best = null;
            var near = 4f * 4f;
            foreach (var one in all)
            {
                if (one == null || !fits(one)) continue;
                var gap = (where(one) - at).sqrMagnitude;
                if (gap >= near) continue;
                near = gap;
                best = one;
            }
            return best;
        }

        private static void Leave(SavedDrop drop)
        {
            var at = Engine(drop.x, drop.y, drop.z);
            var weapon = drop.weapon?.Back();
            if (weapon != null)
            {
                WeaponPickup.Spawn(weapon, at);
                return;
            }

            var piece = drop.armor?.Back();
            if (piece != null)
            {
                ArmorPickup.Spawn(piece, at);
                return;
            }

            var flask = drop.flask?.Back();
            if (flask != null)
            {
                FlaskPickup.Spawn(flask, at);
                return;
            }

            var material = MaterialCatalog.Find(drop.material?.id ?? "");
            if (material != null && drop.material.count > 0) MaterialPickup.Spawn(material, at, drop.material.count);
        }

        /// <summary>Back to where the hero stood. If the map changed there, to the open ground above, or to the entrance.</summary>
        private void Stand(SavedHero hero)
        {
            var feet = Engine(hero.x, hero.y, hero.z);
            var yaw = WorldCoords.EngineYaw(hero.heading);
            if (!Floor(feet, out var firm) && !Open(hero, out firm)) firm = _world.SpawnPoint;
            _world.Motor.StandAt(firm, yaw);
            _spot = firm;
            _heading = yaw;
            var view = FindAnyObjectByType<ThirdPersonCamera>();
            if (view != null) view.Face(yaw);
        }

        /// <summary>Something to stand on at that height, with room for the body; a step to the side if a new thing is in the way.</summary>
        private bool Floor(Vector3 feet, out Vector3 firm)
        {
            firm = feet;
            for (var i = 0; i < 13; i++)
            {
                var a = i * 2.4f;
                var at = feet + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (i == 0 ? 0f : 0.5f + i * 0.12f);
                if (!Below(at, out var ground)) continue;
                at.y = Mathf.Max(ground, i == 0 && Mathf.Abs(ground - feet.y) < 0.06f ? feet.y : ground);
                if (!_world.Motor.FitsAt(at)) continue;
                firm = at;
                return true;
            }
            return false;
        }

        private static bool Below(Vector3 at, out float ground)
        {
            ground = float.MinValue;
            foreach (var hit in Physics.RaycastAll(at + Vector3.up * 0.7f, Vector3.down, 1.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!(hit.collider is CharacterController) && hit.normal.y > 0.5f) ground = Mathf.Max(ground, hit.point.y);
            return ground > float.MinValue;
        }

        private bool Open(SavedHero hero, out Vector3 feet)
        {
            if (!_world.TryPlace(new Cds(hero.x, hero.y), out feet)) return false;
            var water = WaterVolume.At(feet + Vector3.down * 0.3f);
            return water == null && Floor(feet, out feet);
        }
    }
}
