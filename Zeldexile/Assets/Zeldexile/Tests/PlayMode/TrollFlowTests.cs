using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The Troll da Lapa in the valley: who lives in the den of the cave, one troll from its sleep to the dust, and the
    /// two of the den, that never do the same thing in the same breath. The tests that need the body are skipped while
    /// the model is not in Resources.
    /// </summary>
    public sealed class TrollFlowTests
    {
        private RegionWorld _world;
        private PlayerMotor _motor;
        private GameObject _root;
        private EnemyBrain _troll;
        private TrollActor _actor;
        private List<SavedCount> _kills;
        private HashSet<Object> _lying;
        private float? _loudness;
        private List<EnemyBrain> _den;
        private bool? _unseen;

        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            if (RegionWorld.Current == null)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
                for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            }

            _world = RegionWorld.Current;
            _motor = _world.Motor;
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            Time.captureFramerate = 60;
            AtmosphereController.Current.Set(10f, WeatherKind.Clear);
            _kills = _world.Player.World.Save();
            _lying = null;
            _loudness = null;
            _den = null;
            _unseen = null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Rest()
        {
            PlayerInputReader.ScriptedMove = null;
            Time.captureFramerate = 0;
            if (_world == null) yield break;
            if (_root != null) Object.Destroy(_root);
            _root = null;
            // What the fallen troll left on the doorstep goes with it: the next test finds the valley as it was.
            if (_lying != null)
                foreach (var left in Dropped())
                    if (!_lying.Contains(left)) Object.Destroy(left.gameObject);
            _lying = null;
            var hero = _world.Player;
            if (_den != null)
            {
                // The two of the den go back to where they sleep, the way every other test finds them. A moment with
                // nobody to see first: whoever was after him forgets him.
                hero.Health.Untouchable = true;
                foreach (var troll in _den)
                {
                    if (troll == null) continue;
                    if (troll.Health.IsDead) troll.Revive();
                    troll.enabled = true;
                }

                yield return null;
                yield return null;
                foreach (var troll in _den)
                {
                    if (troll == null) continue;
                    troll.enabled = false;
                    Home(troll);
                }

                if (_world.Cave.DenWatch != null) _world.Cave.DenWatch.Restart();
                _den = null;
            }

            if (_unseen.HasValue) hero.Health.Untouchable = _unseen.Value;
            _unseen = null;
            hero.World.Restore(_kills);
            if (_loudness.HasValue) hero.Health.Loudness = _loudness.Value;
            if (!hero.Health.IsDead) hero.Health.HealFully();
            AtmosphereController.Current.Set(10f, WeatherKind.Clear);
            _motor.StandAt(_world.SpawnPoint, 0f);
            yield return null;
        }

        private static bool HasBody => Resources.Load<GameObject>("Models/Skinned/troll") != null;

        private static void NeedsTheBody()
        {
            if (!HasBody) Assert.Ignore("The troll model is not in Resources/Models/Skinned yet.");
        }

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }

        private static float Life(Health life) => life.Current + life.Temporary + life.Ward.Current;

        /// <summary>Everything a creature can leave on the ground.</summary>
        private static List<Component> Dropped()
        {
            var all = new List<Component>(MaterialPickup.Active);
            all.AddRange(Object.FindObjectsByType<WeaponPickup>());
            all.AddRange(Object.FindObjectsByType<FlaskPickup>());
            all.AddRange(Object.FindObjectsByType<ArmorPickup>());
            return all;
        }

        /// <summary>
        /// A point of the doorstep of the cave, east of where the troll of the test stands. The ground there is level
        /// and kept free of trees, and its two lamp posts stand well to the south of this line.
        /// </summary>
        private Vector3 Doorstep(float east, float lift) => _world.WorldAt(LapaSite.MouthU - 4.5f + east, LapaSite.MouthV - 6f, lift);

        /// <summary>A troll of the test's own facing east, and the hero in front of it, looking at it.</summary>
        private IEnumerator Stage(float hour, float gap, bool hunts = true)
        {
            AtmosphereController.Current.Set(hour, WeatherKind.Clear);
            _motor.StandAt(Doorstep(gap, 0.05f), 270f);
            _root = new GameObject("Troll stage");
            _troll = TrollDen.Spawn(_root.transform, Doorstep(0f, 0.02f), 90f, hunts ? _motor.transform : null, EnemyTier.Red);
            Assert.That(_troll, Is.Not.Null, "The model is in Resources and the troll was not born.");
            _actor = _troll.GetComponent<TrollActor>();
            Assert.That(_actor, Is.Not.Null, "The troll has no body.");
            Assert.That(_actor.Head, Is.Not.Null, "The model has no bone called cabeca.");
            yield return null;
        }

        private float HeadUp => _actor.Head.position.y - _troll.transform.position.y;

        private float Gap() => Flat(_motor.transform.position - _troll.transform.position);

        private static void Home(EnemyBrain troll)
        {
            var body = troll.GetComponent<CharacterController>();
            var solid = body.enabled;
            body.enabled = false;
            troll.transform.SetPositionAndRotation(troll.Home, troll.HomeFacing);
            body.enabled = solid;
        }

        /// <summary>
        /// The place of the den where somebody standing is least in the way of the two: the farthest there is from
        /// where they sleep, stand and walk, with room and air for a hero.
        /// </summary>
        private Vector3 Aside()
        {
            var cave = _world.Cave;
            var watch = cave.DenWatch;
            var fire = cave.DenFire;
            var best = fire;
            var most = -1f;
            for (var bearing = 0f; bearing < 360f; bearing += 10f)
            for (var metres = 3f; metres <= 12f; metres += 0.5f)
            {
                var a = bearing * Mathf.Deg2Rad;
                var probe = new Vector3(fire.x + Mathf.Sin(a) * metres, fire.y + 0.2f, fire.z + Mathf.Cos(a) * metres);
                var floor = cave.FloorY(probe, 1.4f);
                // FloorY gives the height back untouched where no rock lies under the point.
                if (Mathf.Abs(floor - probe.y) < 0.001f || Mathf.Abs(floor - fire.y) > 0.9f) continue;
                var feet = new Vector3(probe.x, floor, probe.z);
                if (!cave.Air(feet + Vector3.up * 0.9f) || !cave.Air(feet + Vector3.up * 1.8f) || !_motor.FitsAt(feet + Vector3.up * 0.05f)) continue;
                var room = watch.Clearance(feet);
                if (room <= most) continue;
                most = room;
                best = feet;
            }

            Assert.That(most, Is.GreaterThan(1.2f), "The den has a corner out of the way of the two (m from the nearest of their ways).");
            return best + Vector3.up * 0.05f;
        }

        /// <summary>
        /// The two of the den at an hour of the day, minding their own business: the hero stands in a corner, where
        /// nothing sees or hears him.
        /// </summary>
        private IEnumerator Den(float hour)
        {
            var cave = _world.Cave;
            Assert.That(cave.Trolls.Count, Is.EqualTo(2));
            Assert.That(cave.DenWatch, Is.Not.Null, "Somebody keeps the day of the two.");
            Assert.That(cave.DenWatch.Ready(), Is.True, "Their places are within walking of one another. " + cave.DenWatch.Trouble);
            _den = new List<EnemyBrain>(cave.Trolls);
            var hero = _world.Player.Health;
            _unseen = hero.Untouchable;
            hero.Untouchable = true;
            AtmosphereController.Current.Set(hour, WeatherKind.Clear);
            foreach (var troll in _den) Home(troll);
            Physics.SyncTransforms();
            _motor.StandAt(Aside(), 0f);
            foreach (var troll in _den) troll.enabled = true;
            cave.DenWatch.Restart();
            yield return null;
        }

        /// <summary>At the post the day gives it now, turned to what it keeps from there, and standing still.</summary>
        private bool Posted(EnemyBrain troll)
        {
            var at = _world.Cave.DenWatch.PostOf(troll, out var faces);
            var to = faces - troll.transform.position;
            to.y = 0f;
            return Flat(troll.transform.position - at) < 0.4f && Vector3.Angle(troll.transform.forward, to) < 12f && troll.Stride.sqrMagnitude < 0.01f;
        }

        private IEnumerator BothPosted(float seconds)
        {
            var limit = Time.time + seconds;
            while (Time.time < limit && !(Posted(_den[0]) && Posted(_den[1]))) yield return null;
        }

        /// <summary>How far it sits from where it sleeps. One of them has its bed a step from its place by the fire: if it kept the fire, it sits down there.</summary>
        private float FromBed(EnemyBrain troll)
        {
            var post = _world.Cave.DenWatch.FirePost(troll);
            var off = Flat(troll.transform.position - troll.Home);
            return Flat(post - troll.Home) < 0.5f ? Mathf.Min(off, Flat(troll.transform.position - post)) : off;
        }

        private static bool SoundAsleep(EnemyBrain troll) => troll.IsSleeping && troll.GetComponent<TrollActor>().Current == TrollActor.Motion.Sleep;

        /// <summary>True with or without the model: the goblins left the cave, and nothing bodiless took their place.</summary>
        [UnityTest]
        public IEnumerator TheCaveHoldsNoGoblinAndNoTrollWithoutABody()
        {
            var cave = _world.Cave;
            Assert.That(cave, Is.Not.Null, "The valley has its cave.");
            foreach (var troll in cave.Trolls) Assert.That(troll != null, Is.True, "A troll that could not be born is not in the den at all.");
            var kin = 0;
            foreach (var brain in Object.FindObjectsByType<EnemyBrain>(FindObjectsInactive.Include))
            {
                if (brain.Family == EnemyFamily.Troll) kin++;
                if (brain.Family != EnemyFamily.Goblin) continue;
                Assert.That(cave.Air(brain.Home + Vector3.up), Is.False, brain.DisplayName + " lives inside the cave.");
                Assert.That(cave.Air(brain.transform.position + Vector3.up), Is.False, brain.DisplayName + " is inside the cave.");
            }

            Assert.That(cave.Trolls.Count, Is.EqualTo(HasBody ? 2 : 0), "Two trolls keep the den; without the model, nobody does.");
            Assert.That(kin, Is.EqualTo(cave.Trolls.Count), "Every troll of the valley is one of the den.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TwoTrollsLiveByTheFireOfTheDen()
        {
            NeedsTheBody();
            var cave = _world.Cave;
            Assert.That(cave.Trolls.Count, Is.EqualTo(2));
            foreach (var troll in cave.Trolls)
            {
                Assert.That(troll.Family, Is.EqualTo(EnemyFamily.Troll));
                Assert.That(troll.GetComponent<TrollActor>(), Is.Not.Null, "It has a body.");
                Assert.That(troll.DisplayName, Does.StartWith("Troll da Lapa"));
                Assert.That(troll.Health.Max, Is.EqualTo((float)EnemyStats.HealthOf(EnemyFamily.Troll, troll.Tier)));
                Assert.That(troll.Attack, Is.EqualTo(EnemyStats.AttackOf(EnemyFamily.Troll, troll.Tier)));
                Assert.That(troll.Group, Is.Not.Zero, "Whoever wakes one wakes the other.");
                Assert.That(troll.Group, Is.EqualTo(cave.Trolls[0].Group));

                // Where it was born, not where it is: by day it strolls around its place.
                var home = troll.Home;
                Assert.That(Flat(home - cave.DenFire), Is.InRange(1.5f, 6f), "It lives by the fire of the den.");
                Assert.That(Mathf.Abs(home.y - cave.DenFire.y), Is.LessThan(1.2f), "It lives on the level of the fire.");
                Assert.That(cave.Air(home + Vector3.up * 1.3f), Is.True, "It was born in the open of the den, not inside the rock.");
                var probe = home + Vector3.up * 0.5f;
                var floor = cave.FloorY(probe);
                // FloorY gives the height back untouched where no rock lies under the point.
                Assert.That(floor, Is.LessThan(probe.y - 0.01f), "There is rock under it.");
                Assert.That(home.y - floor, Is.InRange(-0.1f, 0.4f), "It was born on the floor of the den.");
            }

            Assert.That(Flat(cave.Trolls[0].Home - cave.Trolls[1].Home), Is.GreaterThan(TrollDen.Radius * 2f), "Each has its own place.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AsleepItDoesNotWalk()
        {
            NeedsTheBody();
            // Six metres in front of it: awake it would see him; asleep it only hears a step right beside it.
            yield return Stage(22f, 6f);
            var from = _troll.transform.position;
            var facing = _troll.transform.rotation;
            var noticed = false;
            _troll.Noticed += () => noticed = true;
            yield return new WaitForSeconds(3f);
            Assert.That(_troll.IsSleeping, Is.True, "It is night and nobody woke it.");
            Assert.That(noticed, Is.False, "A sleeper does not see who stands in front of it.");
            Assert.That(Flat(_troll.transform.position - from), Is.LessThan(0.05f), "Asleep it does not walk.");
            Assert.That(Quaternion.Angle(_troll.transform.rotation, facing), Is.LessThan(1f), "Nor turn.");
            Assert.That(_actor.Current, Is.EqualTo(TrollActor.Motion.Sleep), "It sleeps sitting.");
        }

        [UnityTest]
        public IEnumerator WokenItGetsUpAndRoarsBeforeItWalks()
        {
            NeedsTheBody();
            yield return Stage(22f, 6f);
            yield return new WaitForSeconds(1.5f);
            Assert.That(_actor.Current, Is.EqualTo(TrollActor.Motion.Sleep));
            var seated = HeadUp;
            var from = _troll.transform.position;
            var noticedAt = -1f;
            _troll.Noticed += () =>
            {
                if (noticedAt < 0f) noticedAt = Time.time;
            };

            // One step from it: that much even a sleeper hears, of a hero as loud as anybody. Quiet clothes that another
            // test may have left on him would let him stand there unheard, which is how they are meant to work.
            _loudness = _world.Player.Health.Loudness;
            _world.Player.Health.Loudness = 1f;
            _motor.StandAt(from + Vector3.right * 1.15f, 270f);
            float gotUpAt = -1f, walkedAt = -1f, highest = seated;
            bool rose = false, roared = false, backed = false;
            var limit = Time.time + 10f;
            while (Time.time < limit && walkedAt < 0f)
            {
                yield return null;
                if (noticedAt < 0f) continue;
                if (!backed)
                {
                    // Away again, still in front of it: it has to walk to reach him.
                    backed = true;
                    _motor.StandAt(from + Vector3.right * 8f, 270f);
                }

                if (_troll.IsWaking) gotUpAt = Time.time;
                rose |= _actor.Current == TrollActor.Motion.Wake;
                roared |= _actor.Current == TrollActor.Motion.Notice;
                highest = Mathf.Max(highest, HeadUp);
                if (Flat(_troll.transform.position - from) > 0.05f) walkedAt = Time.time;
            }

            Assert.That(noticedAt, Is.GreaterThan(0f), "A step right beside it wakes it.");
            Assert.That(gotUpAt - noticedAt, Is.InRange(1.8f, 2.2f), "Getting up takes its 2 s.");
            Assert.That(rose, Is.True, "It gets up from where it sat.");
            Assert.That(roared, Is.True, "On its feet, it roars.");
            Assert.That(highest, Is.GreaterThan(seated + 0.3f), "Standing, its head is well above where it slept.");
            Assert.That(walkedAt, Is.GreaterThan(0f), "Then it comes.");
            Assert.That(walkedAt - noticedAt, Is.InRange(4.2f, 4.9f), "No step before it is up (2 s) and has roared (2.4 s).");
        }

        [UnityTest]
        public IEnumerator ItsBlowTakesLifeAndThrowsTheHeroBack()
        {
            NeedsTheBody();
            // By day it is up and sees him at once, standing inside its reach.
            yield return Stage(10f, 2.3f);
            var hero = _world.Player.Health;
            hero.HealFully();
            // Counted from one frame to the next: an energy shield that recharges meanwhile must not hide the blow.
            float last = Life(hero), lost = 0f;
            float raisedAt = -1f, landedAt = -1f, gap = Gap();
            var fromAbove = false;
            var limit = Time.time + 9f;
            while (Time.time < limit && landedAt < 0f)
            {
                yield return null;
                if (_troll.IsWindingUp)
                {
                    if (raisedAt < 0f) raisedAt = Time.time;
                    gap = Gap();
                    fromAbove |= _actor.Current == TrollActor.Motion.Smash;
                }

                var now = Life(hero);
                if (now < last - 0.5f)
                {
                    landedAt = Time.time;
                    lost = last - now;
                }

                last = now;
            }

            Assert.That(raisedAt, Is.GreaterThan(0f), "It raises the club.");
            Assert.That(landedAt, Is.GreaterThan(0f), "The blow takes life from a hero who stands in its reach.");
            Assert.That(landedAt - raisedAt, Is.InRange(0.95f, 1.2f), "The club arrives 1.05 s after it went up.");
            Assert.That(fromAbove, Is.True, "Its first blow comes from above.");
            Assert.That(lost, Is.InRange(0.5f, (float)_troll.Attack), "It costs what the troll hits for, less the armor.");
            yield return new WaitForSeconds(1f);
            Assert.That(Gap(), Is.GreaterThan(gap + 0.8f), "The club throws him back.");
        }

        [UnityTest]
        public IEnumerator KilledItFallsTurnsToDustAndLeavesATusk()
        {
            NeedsTheBody();
            // It hunts nobody here: it only has to stand, fall and go.
            yield return Stage(10f, 6f, false);
            yield return new WaitForSeconds(0.5f);
            var head = _actor.Head;
            var standing = HeadUp;
            Assert.That(standing, Is.InRange(1.4f, 3.2f), "Standing, the head of a 2.6 m troll is up there.");
            _lying = new HashSet<Object>(Dropped());
            var where = _troll.transform.position;
            _troll.Health.TakeDamage(99999f, Element.None, true);
            yield return new WaitForSeconds(TrollActor.FallAt + 0.6f);
            Assert.That(_actor.Current, Is.EqualTo(TrollActor.Motion.Death));
            Assert.That(HeadUp, Is.LessThan(standing * 0.5f), "The body lies on the ground.");
            Assert.That(_actor.IsDust, Is.False, "It rests there for a while first.");
            bool Tusk(float within)
            {
                var found = false;
                foreach (var pickup in MaterialPickup.Active)
                    found |= !_lying.Contains(pickup) && pickup.Material != null && pickup.Material.Id == "presa_de_troll" && Flat(pickup.transform.position - where) < within;
                return found;
            }

            Assert.That(Tusk(50f), Is.False, "What it leaves stays with the body: no tusk lies at the feet of a troll that has only just fallen.");
            Assert.That(_actor.Owes, Is.True, "The body still owes what it leaves.");

            yield return new WaitForSeconds(TrollActor.RestSeconds + TrollActor.DustSeconds - TrollActor.FallAt);
            Assert.That(_actor.IsDust, Is.True);
            Assert.That(head.gameObject.activeInHierarchy, Is.False, "Nothing of the body is left.");
            Assert.That(_actor.Owes, Is.False);
            Assert.That(Tusk(2.5f), Is.True, "It always leaves a tusk, where the body lay, once the dust has taken it.");

            // The Blood Moon brings it back whole.
            _troll.Revive();
            yield return new WaitForSeconds(0.5f);
            Assert.That(head.gameObject.activeInHierarchy, Is.True);
            Assert.That(_troll.Health.Current, Is.EqualTo(_troll.Health.Max));
            Assert.That(HeadUp, Is.GreaterThan(standing * 0.8f));
        }

        [UnityTest]
        public IEnumerator AtNightfallItSitsDownAndInTheMorningItGetsUpByItself()
        {
            NeedsTheBody();
            // It hunts nobody here: it only keeps its own hours.
            yield return Stage(12f, 6f, false);
            yield return new WaitForSeconds(1f);
            var standing = HeadUp;
            var from = _troll.transform.position;
            Assert.That(_troll.IsSleeping, Is.False, "By day it is up.");
            Assert.That(standing, Is.InRange(1.4f, 3.2f));

            // Night: it sits down with its body (the getting up, backwards), it does not drop into the pose.
            AtmosphereController.Current.Set(22f, WeatherKind.Clear);
            float began = Time.time, last = Time.time, before = standing, drop = 0f, seatedAt = -1f;
            var folded = false;
            while (Time.time < began + 5f && seatedAt < 0f)
            {
                yield return null;
                var passed = Mathf.Max(0.001f, Time.time - last);
                last = Time.time;
                drop = Mathf.Max(drop, (before - HeadUp) / passed);
                before = HeadUp;
                folded |= _actor.Current == TrollActor.Motion.Wake;
                if (_actor.Current == TrollActor.Motion.Sleep) seatedAt = Time.time - began;
            }

            Assert.That(_troll.IsSleeping, Is.True, "It is night and nothing keeps it up.");
            Assert.That(folded, Is.True, "It folds down the way it gets up.");
            Assert.That(seatedAt, Is.InRange(1.8f, 3.4f), "Sitting down takes two or three seconds.");
            Assert.That(drop, Is.LessThan(2.2f), "The head comes down with the body, it does not fall (m/s).");
            yield return new WaitForSeconds(1f);
            var seated = HeadUp;
            Assert.That(seated, Is.LessThan(standing - 0.3f), "Asleep it sits.");

            // Morning: nobody wakes it, and it gets up before anything else, where it sat.
            AtmosphereController.Current.Set(6f, WeatherKind.Clear);
            began = last = Time.time;
            before = seated;
            float rise = 0f, upAt = -1f, slid = 0f;
            bool woke = false, rose = false;
            while (Time.time < began + 3f)
            {
                yield return null;
                var passed = Mathf.Max(0.001f, Time.time - last);
                last = Time.time;
                rise = Mathf.Max(rise, (HeadUp - before) / passed);
                before = HeadUp;
                woke |= _troll.IsWaking;
                rose |= _actor.Current == TrollActor.Motion.Wake;
                if (_troll.IsWaking) slid = Mathf.Max(slid, Flat(_troll.transform.position - from));
                if (upAt < 0f && HeadUp > seated + 0.6f) upAt = Time.time - began;
            }

            Assert.That(woke && rose, Is.True, "It gets up by itself, with its body.");
            Assert.That(upAt, Is.InRange(0.6f, 2.2f), "Its head is up again within the 2 s of getting up.");
            Assert.That(rise, Is.LessThan(2.2f), "A body of that weight does not spring to its feet (m/s).");
            Assert.That(slid, Is.LessThan(0.05f), "It does not move from its place while it gets up.");
            Assert.That(_troll.IsSleeping, Is.False);
            Assert.That(HeadUp, Is.GreaterThan(standing * 0.9f), "And stands as tall as the day before.");
        }

        [UnityTest]
        public IEnumerator KilledWhereItSleepsItTumblesWithoutStandingUp()
        {
            NeedsTheBody();
            yield return Stage(22f, 6f, false);
            yield return new WaitForSeconds(1.5f);
            Assert.That(_actor.Current, Is.EqualTo(TrollActor.Motion.Sleep));
            var seated = HeadUp;
            _lying = new HashSet<Object>(Dropped());
            _troll.Health.TakeDamage(99999f, Element.None, true);
            Vector3 grip = _actor.Club.position, clubHead = _actor.ClubHead.position;
            float struck = Time.time, peak = seated, downAt = -1f, slid = 0f, under = 0f;
            while (Time.time < struck + 2.5f)
            {
                yield return null;
                peak = Mathf.Max(peak, HeadUp);
                if (downAt < 0f && HeadUp < 0.7f) downAt = Time.time - struck;
                slid = Mathf.Max(slid, Mathf.Max(Flat(_actor.Club.position - grip), Flat(_actor.ClubHead.position - clubHead)));
                under = Mathf.Max(under, _troll.transform.position.y - _actor.Club.position.y);
            }

            Assert.That(slid, Is.LessThan(0.12f), "The hand opens and the club stays where it lay.");
            Assert.That(under, Is.LessThan(0.05f), "Nor does it go through the floor on the way.");
            Assert.That(_actor.Club.position.y, Is.LessThan(grip.y - 0.02f), "With no hand under it the handle comes down.");
            Assert.That(_actor.Current, Is.EqualTo(TrollActor.Motion.Death));
            Assert.That(peak, Is.LessThan(seated + 0.25f), "It does not stand up to die: its head never goes above where it slept.");
            Assert.That(downAt, Is.InRange(0.15f, 1.5f), "From where it sat, the ground is near.");
            Assert.That(HeadUp, Is.LessThan(0.7f), "The body lies on the ground.");
            Assert.That(_actor.IsDust, Is.False, "It rests there for a while first.");
        }

        [UnityTest]
        public IEnumerator ItComesRoundInsteadOfSpinningOnItsHeels()
        {
            NeedsTheBody();
            // By day it is up and sees him at once, eight metres ahead: it roars and comes.
            yield return Stage(10f, 8f);
            var from = _troll.transform.position;
            var limit = Time.time + 14f;
            while (Time.time < limit && Flat(_troll.transform.position - from) < 3f) yield return null;
            Assert.That(Flat(_troll.transform.position - from), Is.GreaterThanOrEqualTo(3f), "It comes for him.");

            // Now he stands behind its back, where it stood at first.
            _motor.StandAt(from, 90f);
            float turnedAt = Time.time, yaw = _troll.transform.eulerAngles.y, fastest = 0f, skid = 0f, facedAt = -1f;
            limit = Time.time + 6f;
            while (Time.time < limit && facedAt < 0f)
            {
                yield return null;
                var now = _troll.transform.eulerAngles.y;
                if (Time.deltaTime > 0.0001f) fastest = Mathf.Max(fastest, Mathf.Abs(Mathf.DeltaAngle(yaw, now)) / Time.deltaTime);
                yaw = now;
                if (_troll.Stride.sqrMagnitude > 0.01f) skid = Mathf.Max(skid, Vector3.Angle(_troll.Stride, _troll.transform.forward));
                var to = _motor.transform.position - _troll.transform.position;
                to.y = 0f;
                if (Vector3.Angle(_troll.transform.forward, to) < 20f) facedAt = Time.time;
            }

            Assert.That(facedAt, Is.GreaterThan(0f), "It comes round to face him.");
            Assert.That(facedAt - turnedAt, Is.GreaterThan(0.9f), "Half a turn takes a body of that size a second or more.");
            Assert.That(fastest, Is.LessThan(150f * 1.08f), "It never turns faster than 150 degrees a second.");
            Assert.That(skid, Is.LessThan(5f), "It only steps the way it faces.");
        }

        [UnityTest]
        public IEnumerator PressedAgainstItsBellyItStepsBackBeforeItRaisesTheClub()
        {
            NeedsTheBody();
            // By day it is up and sees him at once, four metres ahead: it roars and comes.
            yield return Stage(10f, 4f);
            var limit = Time.time + 10f;
            while (Time.time < limit && _troll.Stride.sqrMagnitude < 0.01f) yield return null;
            Assert.That(_troll.Stride.sqrMagnitude, Is.GreaterThan(0.01f), "It comes for him.");
            Assert.That(_troll.IsWindingUp, Is.False);

            // He steps right up against it, where a club that long has no room to come down.
            var at = _troll.transform.position + _troll.transform.forward * 1.2f;
            at.y = _motor.transform.position.y;
            _motor.StandAt(at, _troll.transform.eulerAngles.y + 180f);
            _world.Player.Health.HealFully();
            var from = _troll.transform.position;
            float raisedAt = -1f, backed = 0f, skid = 0f;
            bool stepped = false, cornered = false;
            limit = Time.time + 8f;
            while (Time.time < limit && raisedAt < 0f)
            {
                yield return null;
                if (_troll.IsBackingOff)
                {
                    stepped = true;
                    if (_troll.Stride.sqrMagnitude > 0.01f) skid = Mathf.Max(skid, Vector3.Angle(_troll.Stride, -_troll.transform.forward));
                }

                backed = Mathf.Max(backed, Vector3.Dot(from - _troll.transform.position, _troll.transform.forward));
                if (!_troll.IsWindingUp) continue;
                raisedAt = Gap();
                cornered = _troll.BlowCornered;
            }

            Assert.That(stepped, Is.True, "With him against its belly it steps back first.");
            Assert.That(backed, Is.GreaterThan(0.2f), "A real step, straight back (m).");
            Assert.That(skid, Is.LessThan(5f), "It steps back the way its back faces, still looking at him.");
            Assert.That(raisedAt, Is.GreaterThan(1.65f), "The club only goes up with room for it to come down (m).");
            Assert.That(cornered, Is.False, "On open ground nothing holds its back.");
        }

        [UnityTest]
        public IEnumerator PressedWithAnotherBehindItTheOtherMakesRoom()
        {
            NeedsTheBody();
            // Two of them in a row, he ahead of both: the one in front comes for him with the other at its back.
            yield return Stage(10f, 7f);
            var front = TrollDen.Spawn(_root.transform, Doorstep(2.6f, 0.02f), 90f, _motor.transform, EnemyTier.Red);
            Assert.That(front, Is.Not.Null, "The second troll of the test was born.");
            yield return null;
            var limit = Time.time + 10f;
            while (Time.time < limit && front.Stride.sqrMagnitude < 0.01f) yield return null;
            Assert.That(front.Stride.sqrMagnitude, Is.GreaterThan(0.01f), "The one in front comes for him.");

            // He steps right up against its belly.
            var at = front.transform.position + front.transform.forward * 1.2f;
            at.y = _motor.transform.position.y;
            _motor.StandAt(at, front.transform.eulerAngles.y + 180f);
            var hero = _world.Player.Health;
            hero.HealFully();
            Vector3 from = front.transform.position, behind = _troll.transform.position, away = -front.transform.forward;
            float raisedAt = -1f, backed = 0f, gave = 0f, apart = float.MaxValue;
            limit = Time.time + 8f;
            while (Time.time < limit && raisedAt < 0f)
            {
                yield return null;
                hero.HealFully();
                backed = Mathf.Max(backed, Vector3.Dot(from - front.transform.position, front.transform.forward));
                // Only what it gives backwards counts: a step to the side or towards him makes no room.
                gave = Mathf.Max(gave, Vector3.Dot(_troll.transform.position - behind, away));
                apart = Mathf.Min(apart, Flat(_troll.transform.position - front.transform.position));
                if (front.IsWindingUp) raisedAt = Flat(_motor.transform.position - front.transform.position);
            }

            Assert.That(backed, Is.GreaterThan(0.2f), "It steps back even with the other behind it (m).");
            Assert.That(raisedAt, Is.GreaterThan(1.65f), "And the club only goes up with room for it to come down (m).");
            Assert.That(gave, Is.GreaterThan(0.1f), "The other makes room for it, stepping back too (m).");
            Assert.That(apart, Is.GreaterThan(TrollDen.Radius * 2f + 0.1f), "Without the two rubbing shoulders (m between their middles).");
        }

        [UnityTest]
        public IEnumerator TwoOfThemComeFromTwoSidesAndStrikeInTurns()
        {
            NeedsTheBody();
            // By day both are up and see him at once. One stands between him and the other: the one behind has to
            // come round to his side instead of following in a heap.
            yield return Stage(10f, 7f);
            var front = TrollDen.Spawn(_root.transform, Doorstep(2.6f, 0.02f), 90f, _motor.transform, EnemyTier.Red);
            Assert.That(front, Is.Not.Null, "The second troll of the test was born.");
            yield return null;
            var hero = _world.Player.Health;
            var stood = _motor.transform.position;
            var blows = new int[2];
            int longest = 0, running = 0, lastOne = -1;
            void Raised(int which)
            {
                blows[which]++;
                var other = which == 0 ? front : _troll;
                // Only blows struck with the other at hand count: alone in front of him, one goes on by itself.
                var close = Flat(other.transform.position - _motor.transform.position) < 5f && !other.IsStunned;
                running = lastOne == which && close ? running + 1 : 1;
                lastOne = which;
                longest = Mathf.Max(longest, running);
            }

            _troll.Attacked += () => Raised(0);
            front.Attacked += () => Raised(1);
            float apart = float.MaxValue, round = 0f, last = Life(hero);
            int both = 0, sided = 0, together = 0, huddled = 0;
            var limit = Time.time + 45f;
            while (Time.time < limit && (blows[0] < 2 || blows[1] < 2))
            {
                yield return null;
                // Thrown back by a blow, he walks back to where he stood: they have to move for him again and again.
                var now = Life(hero);
                if (now < last && Flat(_motor.transform.position - stood) > 5f) _motor.StandAt(stood, 270f);
                hero.HealFully();
                last = Life(hero);
                Vector3 one = _troll.transform.position, two = front.transform.position, him = _motor.transform.position;
                var gap = Flat(one - two);
                apart = Mathf.Min(apart, gap);
                together++;
                if (gap < 2f) huddled++;
                if (_troll.IsWindingUp && front.IsWindingUp) both++;
                if (Flat(one - him) > 4.5f || Flat(two - him) > 4.5f) continue;
                Vector3 first = one - him, second = two - him;
                first.y = second.y = 0f;
                round += Vector3.Angle(first, second);
                sided++;
            }

            Assert.That(blows[0] >= 2 && blows[1] >= 2, Is.True, $"Both get their blows in ({blows[0]} and {blows[1]}).");
            Assert.That(both, Is.Zero, "Only one club is on its way at a time (frames with both raised).");
            Assert.That(longest, Is.LessThan(3), "And the turn passes from one to the other (blows in a row by the same one).");
            Assert.That(apart, Is.GreaterThan(TrollDen.Radius * 2f + 0.1f), "They never rub shoulders (m between their middles).");
            Assert.That(huddled * 100f / together, Is.LessThan(15f), "Nor stay in a heap (% of the time nearer than 2 m).");
            Assert.That(sided, Is.GreaterThan(0), "Both come within reach of him.");
            Assert.That(round / sided, Is.GreaterThan(30f), "Seen from him they stand well apart, one at each side (degrees, on average).");
        }

        [UnityTest]
        public IEnumerator HavingStruckItLeavesTheFrontWithoutTurningItsBack()
        {
            NeedsTheBody();
            yield return Stage(10f, 7f);
            var front = TrollDen.Spawn(_root.transform, Doorstep(2.6f, 0.02f), 90f, _motor.transform, EnemyTier.Red);
            Assert.That(front, Is.Not.Null, "The second troll of the test was born.");
            yield return null;
            var hero = _world.Player.Health;
            var two = new[] { _troll, front };
            var raised = new bool[2];
            var landedAt = new[] { -9f, -9f };
            var from = new Vector3[2];
            var gave = new float[2];
            var limit = Time.time + 45f;
            while (Time.time < limit && Mathf.Max(gave[0], gave[1]) < 0.5f)
            {
                yield return null;
                hero.HealFully();
                for (var i = 0; i < 2; i++)
                {
                    var troll = two[i];
                    if (raised[i] && !troll.IsWindingUp)
                    {
                        // The blow is down and has thrown him: he is back in front of whoever struck, near enough to be in its way.
                        landedAt[i] = Time.time;
                        from[i] = troll.transform.position;
                        var at = from[i] + troll.transform.forward * 2.1f;
                        at.y = _motor.transform.position.y;
                        _motor.StandAt(at, troll.transform.eulerAngles.y + 180f);
                    }

                    raised[i] = troll.IsWindingUp;
                    if (Time.time > landedAt[i] + 3.3f || !troll.IsBackingOff) continue;
                    var to = _motor.transform.position - troll.transform.position;
                    to.y = 0f;
                    Assert.That(Vector3.Angle(troll.transform.forward, to), Is.LessThan(61f), "Giving ground it keeps its eyes on him (degrees).");
                    gave[i] = Mathf.Max(gave[i], Flat(troll.transform.position - from[i]));
                }
            }

            Assert.That(Mathf.Max(gave[0], gave[1]), Is.GreaterThanOrEqualTo(0.5f), "With the other waiting for its turn, whoever struck steps back from him (m).");
        }

        [UnityTest]
        public IEnumerator WaitingForItsTurnItDaresHimAndDropsItWhenHeComesClose()
        {
            NeedsTheBody();
            yield return Stage(10f, 7f);
            var front = TrollDen.Spawn(_root.transform, Doorstep(2.6f, 0.02f), 90f, _motor.transform, EnemyTier.Red);
            Assert.That(front, Is.Not.Null, "The second troll of the test was born.");
            yield return null;
            var hero = _world.Player.Health;
            var actors = new[] { _actor, front.GetComponent<TrollActor>() };
            var two = new[] { _troll, front };
            var dares = -1;
            var limit = Time.time + 75f;
            while (Time.time < limit && dares < 0)
            {
                yield return null;
                hero.HealFully();
                for (var i = 0; i < 2; i++)
                    if (actors[i].Current == TrollActor.Motion.Taunt) dares = i;
            }

            Assert.That(dares, Is.GreaterThanOrEqualTo(0), "Whoever waits for its turn beats the floor and calls him.");
            Assert.That(two[dares].IsWindingUp, Is.False, "It dares him instead of striking.");
            Assert.That(two[dares].Stride.sqrMagnitude, Is.LessThan(0.01f), "With its feet planted.");

            // He takes the dare, and comes right up to it: it lets go of the gesture before the end.
            var began = actors[dares].BeganAt(TrollActor.Motion.Taunt);
            var at = two[dares].transform.position + two[dares].transform.forward * 1.4f;
            at.y = _motor.transform.position.y;
            _motor.StandAt(at, two[dares].transform.eulerAngles.y + 180f);
            limit = Time.time + 3f;
            while (Time.time < limit && actors[dares].Current == TrollActor.Motion.Taunt)
            {
                yield return null;
                hero.HealFully();
            }

            Assert.That(Time.time - began, Is.LessThan(2.2f), "With him upon it the gesture is dropped, not finished (s).");
        }

        [UnityTest]
        public IEnumerator WhoeverKeepsTheFireStirsItsEmbers()
        {
            NeedsTheBody();
            yield return Den(10f);
            yield return BothPosted(40f);
            Assert.That(Posted(_den[0]) && Posted(_den[1]), Is.True, "By day each is at its post.");
            var cave = _world.Cave;
            var watch = cave.DenWatch;
            for (var shift = 0; shift < 2; shift++)
            {
                if (shift > 0)
                {
                    var before = watch.OnWatch;
                    watch.Relieve();
                    var until = Time.time + 70f;
                    while (Time.time < until && !(watch.OnWatch != null && watch.OnWatch != before && Posted(_den[0]) && Posted(_den[1]))) yield return null;
                }

                var keeper = watch.OnWatch == _den[0] ? _den[1] : _den[0];
                var name = keeper == _den[0] ? "the first" : "the second";
                var actor = keeper.GetComponent<TrollActor>();
                var stirred = watch.Stirred;
                var pokes = 0;
                float farthest = 0f, highest = 0f;
                var limit = Time.time + 32f;
                while (Time.time < limit && pokes < 3)
                {
                    yield return null;
                    if (watch.Stirred == stirred) continue;
                    pokes += watch.Stirred - stirred;
                    stirred = watch.Stirred;
                    if (actor.Current != TrollActor.Motion.Stoke) continue;
                    var head = actor.ClubHead.position;
                    farthest = Mathf.Max(farthest, Flat(head - cave.DenFire));
                    highest = Mathf.Max(highest, head.y - cave.FloorY(new Vector3(head.x, cave.DenFire.y + 0.3f, head.z), 1.2f));
                }

                Assert.That(pokes, Is.GreaterThanOrEqualTo(3), $"Keeping the fire, {name} pokes the embers with its club, more than once.");
                Assert.That(farthest, Is.LessThan(0.75f), $"The club of {name} reaches the embers, inside the stones (m from the middle of the fire).");
                Assert.That(highest, Is.LessThan(0.6f), $"And goes down into them, not into the pot (m above the floor): {name}.");
                Assert.That(Flat(keeper.transform.position - watch.FirePost(keeper)), Is.LessThan(0.2f), "It does that from its place by the fire.");
            }
        }

        [UnityTest]
        public IEnumerator AtSixFramesASecondItStillTurnsAndStepsLikeItself()
        {
            NeedsTheBody();
            // By day it is up and sees him at once, eight metres ahead: it roars and comes.
            yield return Stage(10f, 8f);
            // A machine with too much to do: six frames a second from here on.
            Time.captureFramerate = 6;
            var from = _troll.transform.position;
            float yaw = _troll.transform.eulerAngles.y, fastest = 0f, skid = 0f;
            void Watch()
            {
                var now = _troll.transform.eulerAngles.y;
                if (Time.deltaTime > 0.0001f) fastest = Mathf.Max(fastest, Mathf.Abs(Mathf.DeltaAngle(yaw, now)) / Time.deltaTime);
                yaw = now;
                if (_troll.Stride.sqrMagnitude < 0.01f) return;
                // Making room for a blow it steps straight back.
                var ahead = _troll.IsBackingOff ? -_troll.transform.forward : _troll.transform.forward;
                skid = Mathf.Max(skid, Vector3.Angle(_troll.Stride, ahead));
            }

            var limit = Time.time + 16f;
            while (Time.time < limit && Flat(_troll.transform.position - from) < 3f)
            {
                yield return null;
                Watch();
            }

            Assert.That(Flat(_troll.transform.position - from), Is.GreaterThanOrEqualTo(3f), "It comes for him.");

            // Now he stands behind its back, where it stood at first: it comes round, walks back and raises the club.
            _motor.StandAt(from, 90f);
            limit = Time.time + 16f;
            while (Time.time < limit && !_troll.IsWindingUp)
            {
                yield return null;
                Watch();
            }

            Assert.That(_troll.IsWindingUp, Is.True, "It comes round, walks back to him and raises the club.");
            Assert.That(fastest, Is.LessThan(150f * 1.08f), "However long the frame, it never turns faster than 150 degrees a second.");
            Assert.That(skid, Is.LessThan(5f), "However long the frame, it only steps the way it faces.");

            // With the club up he runs round to its side, still inside its reach: it may only follow him so far.
            var raised = _troll.transform.eulerAngles.y;
            var side = _troll.transform.position + _troll.transform.right * 2.2f;
            side.y = _motor.transform.position.y;
            _motor.StandAt(side, 0f);
            _world.Player.Health.HealFully();
            limit = Time.time + 3f;
            while (Time.time < limit && _troll.IsWindingUp) yield return null;
            var followed = Mathf.Abs(Mathf.DeltaAngle(raised, _troll.transform.eulerAngles.y));
            Assert.That(followed, Is.GreaterThan(5f), "With the club up it still follows him a little.");
            Assert.That(followed, Is.LessThan(45f * (1.05f - 0.35f) + 3f),
                "And no further than 45 degrees a second for all but the last 0.35 s of the wind-up, however long the frames.");
        }

        [UnityTest]
        public IEnumerator TheTwoOfTheDenAreNotOneTrollTwice()
        {
            NeedsTheBody();
            var cave = _world.Cave;
            Assert.That(cave.Trolls.Count, Is.EqualTo(2));
            var first = cave.Trolls[0].GetComponent<TrollActor>();
            var second = cave.Trolls[1].GetComponent<TrollActor>();
            Assert.That(first.LeftHanded, Is.False);
            Assert.That(second.LeftHanded, Is.True, "The second holds the club in its left hand.");
            Assert.That(second.Visual.localScale.y / first.Visual.localScale.y, Is.InRange(0.9f, 0.97f), "And is a little smaller.");

            // Standing with the club at its side, each has it on its own hand.
            // Far from the hero their bodies only take a pose a few times a second: long enough for one to be there.
            first.Held = second.Held = (TrollActor.Motion.Idle, 0.15f);
            yield return new WaitForSeconds(0.8f);
            float Side(TrollActor actor) => actor.transform.InverseTransformPoint(actor.ClubHead.position).x;
            float right = Side(first), left = Side(second);
            first.Held = second.Held = null;
            Assert.That(right, Is.GreaterThan(0.15f), "The club of the first is on its right (m).");
            Assert.That(left, Is.LessThan(-0.15f), "The club of the second is on its left (m).");

            var watch = cave.DenWatch;
            Assert.That(watch, Is.Not.Null);
            Assert.That(watch.Ready(), Is.True, "Their places are within walking of one another. " + watch.Trouble);
            foreach (var troll in cave.Trolls)
            {
                Assert.That(Flat(watch.FirePost(troll) - watch.WatchPost), Is.GreaterThan(3f), "The fire and the watch are two different places.");
                // Killed in its sleep it falls back from where it sits: nothing but floor there.
                Assert.That(troll.GetComponent<TrollActor>().RoomBehind(troll.Home, troll.HomeFacing), Is.GreaterThan(2.29f),
                    "Behind where it sleeps the floor is free of rock for the body to fall on (m).");
            }
        }

        [UnityTest]
        public IEnumerator ByDayOneKeepsTheWayInAndTheOtherTheFireAndTheyChangePlaces()
        {
            NeedsTheBody();
            yield return Den(10f);
            var watch = _world.Cave.DenWatch;
            yield return BothPosted(40f);
            Assert.That(Posted(_den[0]) && Posted(_den[1]), Is.True, "By day each walks to its post and turns to what it keeps from there.");
            var first = watch.OnWatch;
            Assert.That(first, Is.Not.Null, "One of them keeps watch.");
            var other = first == _den[0] ? _den[1] : _den[0];
            Assert.That(Flat(first.transform.position - watch.WatchPost), Is.LessThan(0.4f), "At the way in.");
            Assert.That(Flat(other.transform.position - watch.FirePost(other)), Is.LessThan(0.4f), "The other keeps the fire.");
            Assert.That(SoundAsleep(first) || SoundAsleep(other), Is.False, "By day both are up.");

            // The watch changes hands: whoever kept it goes back to the fire, and only then does the other leave for the way in.
            watch.Relieve();
            float apart = float.MaxValue, relievedAt = -1f, leftAt = -1f, skid = 0f, hearth = float.MaxValue;
            var swapped = false;
            var limit = Time.time + 70f;
            while (Time.time < limit && !swapped)
            {
                yield return null;
                apart = Mathf.Min(apart, Flat(first.transform.position - other.transform.position));
                foreach (var troll in _den)
                {
                    if (troll.Stride.sqrMagnitude > 0.01f) skid = Mathf.Max(skid, Vector3.Angle(troll.Stride, troll.transform.forward));
                    hearth = Mathf.Min(hearth, Flat(troll.transform.position - _world.Cave.DenFire));
                }

                if (relievedAt < 0f && Flat(first.transform.position - watch.FirePost(first)) < 0.4f) relievedAt = Time.time;
                if (leftAt < 0f && Flat(other.transform.position - watch.FirePost(other)) > 1.5f) leftAt = Time.time;
                swapped = watch.OnWatch == other && Posted(first) && Posted(other);
            }

            Assert.That(swapped, Is.True, "They change places, and each ends turned to what it keeps.");
            Assert.That(relievedAt, Is.GreaterThan(0f), "Whoever kept watch goes to the fire.");
            Assert.That(leftAt, Is.GreaterThanOrEqualTo(relievedAt - 0.05f), "The other only leaves the fire once the first is back at it.");
            Assert.That(apart, Is.GreaterThan(1.7f), "They pass each other without touching (m between their middles).");
            Assert.That(skid, Is.LessThan(5f), "Each only steps the way it faces.");
            Assert.That(hearth, Is.GreaterThan(TrollWatch.Hearth - 0.15f), "And walks round the fire, never over its stones (m from the middle of it).");
        }

        [UnityTest]
        public IEnumerator AtNightfallAndInTheMorningTheTwoDoNotMoveAsOne()
        {
            NeedsTheBody();
            yield return Den(10f);
            yield return BothPosted(40f);
            Assert.That(Posted(_den[0]) && Posted(_den[1]), Is.True, "By day each is at its post.");
            var actors = new[] { _den[0].GetComponent<TrollActor>(), _den[1].GetComponent<TrollActor>() };

            // Night: both go back to where they sleep and sit down, the second a while after the first.
            AtmosphereController.Current.Set(22f, WeatherKind.Clear);
            var limit = Time.time + 70f;
            var hearth = float.MaxValue;
            while (Time.time < limit && !(SoundAsleep(_den[0]) && SoundAsleep(_den[1])))
            {
                yield return null;
                foreach (var troll in _den) hearth = Mathf.Min(hearth, Flat(troll.transform.position - _world.Cave.DenFire));
            }

            Assert.That(SoundAsleep(_den[0]) && SoundAsleep(_den[1]), Is.True, "At night both sleep sitting.");
            for (var i = 0; i < 2; i++)
            {
                Assert.That(FromBed(_den[i]), Is.LessThan(0.3f), "Each sleeps in its own place.");
                Assert.That(Quaternion.Angle(_den[i].transform.rotation, _den[i].HomeFacing), Is.LessThan(8f), "Turned the way it was set down there.");
                Assert.That(actors[i].SatAt, Is.GreaterThan(0f));
            }

            Assert.That(Mathf.Abs(actors[0].SatAt - actors[1].SatAt), Is.GreaterThan(TrollWatch.SitGapFrom - 0.1f),
                "The second only begins to sit down a while after the first (s).");

            // Morning: one gets up, the other lies in a little longer; then each goes to its post. Whoever keeps watch
            // crosses the den; whoever slept a step from its place by the fire only takes that step.
            var watch = _world.Cave.DenWatch;
            var slept = new[] { _den[0].transform.position, _den[1].transform.position };
            var wokeAt = new[] { -1f, -1f };
            var gone = new float[2];
            AtmosphereController.Current.Set(6f, WeatherKind.Clear);
            bool There(int i) => wokeAt[i] >= 0f && !_den[i].IsWaking && !_den[i].IsSleeping && Posted(_den[i]) &&
                                 (gone[i] > 2f || _den[i] != watch.OnWatch && Flat(slept[i] - watch.FirePost(_den[i])) < 1f);
            limit = Time.time + 70f;
            var settled = false;
            while (Time.time < limit && !settled)
            {
                yield return null;
                for (var i = 0; i < 2; i++)
                {
                    if (wokeAt[i] < 0f && _den[i].IsWaking) wokeAt[i] = Time.time;
                    gone[i] = Mathf.Max(gone[i], Flat(_den[i].transform.position - slept[i]));
                    hearth = Mathf.Min(hearth, Flat(_den[i].transform.position - _world.Cave.DenFire));
                }

                settled = There(0) && There(1);
            }

            Assert.That(wokeAt[0] >= 0f && wokeAt[1] >= 0f, Is.True, "In the morning both get up by themselves.");
            Assert.That(Mathf.Abs(wokeAt[0] - wokeAt[1]), Is.InRange(TrollWatch.LieInFrom - 0.15f, TrollWatch.LieInTo + 0.5f),
                "One lies in a little longer than the other (s).");
            Assert.That(settled, Is.True, "Then each goes to its post of the day and turns to what it keeps from there.");
            Assert.That(Mathf.Max(gone[0], gone[1]), Is.GreaterThan(2f), "Whoever keeps watch really walks there (m).");
            Assert.That(hearth, Is.GreaterThan(TrollWatch.Hearth - 0.15f),
                "On the way to bed and back to its post each walks round the fire, never over its stones (m from the middle of it).");
        }

        [UnityTest]
        public IEnumerator AfterHimItGoesRoundTheFireNotThroughIt()
        {
            NeedsTheBody();
            yield return Den(10f);
            yield return BothPosted(40f);
            Assert.That(Posted(_den[0]) && Posted(_den[1]), Is.True, "By day each is at its post.");
            var cave = _world.Cave;
            var watch = cave.DenWatch;
            var fire = cave.DenFire;

            // He shows up right across the flames from whoever keeps the fire. Across from the place of one of them there
            // is only rock: then it is the turn of the other.
            EnemyBrain keeper = null;
            var feet = fire;
            var room = false;
            for (var shift = 0; shift < 2 && !room; shift++)
            {
                if (shift > 0)
                {
                    var before = watch.OnWatch;
                    watch.Relieve();
                    var until = Time.time + 70f;
                    while (Time.time < until && !(watch.OnWatch != null && watch.OnWatch != before && Posted(_den[0]) && Posted(_den[1]))) yield return null;
                }

                keeper = watch.OnWatch == _den[0] ? _den[1] : _den[0];
                var over = fire - watch.FirePost(keeper);
                over.y = 0f;
                foreach (var aside in new[] { 0f, 12f, -12f, 24f, -24f, 36f, -36f })
                {
                    // A real floor under him and nothing but air from there to the fire: inside the rock there is room too.
                    var probe = fire + Quaternion.Euler(0f, aside, 0f) * over.normalized * 3.3f + Vector3.up * 1.4f;
                    if (!Physics.Raycast(probe, Vector3.down, out var ground, 2.2f, ~0, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.7f) continue;
                    feet = ground.point;
                    room = Mathf.Abs(feet.y - fire.y) < 0.5f && !Physics.Linecast(fire + Vector3.up * 2f, feet + Vector3.up * 1.6f, ~0, QueryTriggerInteraction.Ignore) &&
                           _motor.FitsAt(feet + Vector3.up * 0.05f);
                    if (room) break;
                }
            }

            Assert.That(room, Is.True, "Across the fire from one of them there is room for him.");
            var hero = _world.Player.Health;
            _loudness = hero.Loudness;
            hero.Loudness = 1f;
            _motor.StandAt(feet + Vector3.up * 0.05f, 0f);
            hero.HealFully();
            hero.Untouchable = false;
            float hearth = float.MaxValue, nearest = float.MaxValue;
            var walked = 0f;
            var was = keeper.transform.position;
            var limit = Time.time + 16f;
            while (Time.time < limit && nearest > 3f)
            {
                yield return null;
                hero.HealFully();
                var at = keeper.transform.position;
                walked += Flat(at - was);
                was = at;
                hearth = Mathf.Min(hearth, Flat(at - fire));
                nearest = Mathf.Min(nearest, Flat(at - _motor.transform.position));
            }

            // Out of it before more clubs arrive.
            hero.Untouchable = true;
            Assert.That(nearest, Is.LessThan(3.05f), "It comes for him, all the way round (m from him at its nearest).");
            Assert.That(walked, Is.GreaterThan(2f), "On its feet (m).");
            Assert.That(hearth, Is.GreaterThan(TrollWatch.Hearth - 0.2f), "And round the fire, never over its stones (m from the middle of it).");
        }

        [UnityTest]
        public IEnumerator TheNeighbourWakesToTheRoarOfTheFirst()
        {
            NeedsTheBody();
            yield return Den(22f);
            var limit = Time.time + 45f;
            while (Time.time < limit && !(SoundAsleep(_den[0]) && SoundAsleep(_den[1]))) yield return null;
            Assert.That(SoundAsleep(_den[0]) && SoundAsleep(_den[1]), Is.True, "At night both sleep sitting.");
            yield return new WaitForSeconds(1f);

            var actors = new[] { _den[0].GetComponent<TrollActor>(), _den[1].GetComponent<TrollActor>() };
            var noticedAt = new[] { -1f, -1f };
            _den[0].Noticed += () =>
            {
                if (noticedAt[0] < 0f) noticedAt[0] = Time.time;
            };
            _den[1].Noticed += () =>
            {
                if (noticedAt[1] < 0f) noticedAt[1] = Time.time;
            };

            // A hero as loud as anybody steps right behind the first of them: that much even a sleeper hears.
            var hero = _world.Player.Health;
            _loudness = hero.Loudness;
            hero.Loudness = 1f;
            hero.HealFully();
            var corner = _motor.transform.position;
            var behind = _den[0].Home - _den[0].HomeFacing * Vector3.forward * 1.35f;
            behind.y = _den[0].transform.position.y + 0.05f;
            _motor.StandAt(behind, _den[0].HomeFacing.eulerAngles.y);
            hero.Untouchable = false;
            var began = Time.time;
            var roaredAt = new[] { -1f, -1f };
            var back = false;
            limit = Time.time + 14f;
            while (Time.time < limit && (roaredAt[0] < 0f || roaredAt[1] < 0f))
            {
                yield return null;
                if (noticedAt[0] >= 0f && !back)
                {
                    // Away again, to his corner: they have to get up and come.
                    back = true;
                    _motor.StandAt(corner, 0f);
                }

                for (var i = 0; i < 2; i++)
                    if (roaredAt[i] < 0f && actors[i].BeganAt(TrollActor.Motion.Notice) >= began) roaredAt[i] = actors[i].BeganAt(TrollActor.Motion.Notice);
            }

            // Out of it before the clubs arrive.
            hero.Untouchable = true;
            Assert.That(noticedAt[0], Is.GreaterThan(0f), "A step right behind it wakes the first.");
            Assert.That(noticedAt[1], Is.GreaterThan(0f), "The other wakes too.");
            Assert.That(noticedAt[1] - noticedAt[0], Is.GreaterThan(0.3f), "Not in the same breath: it is the roar of the first that wakes it (s).");
            Assert.That(roaredAt[0], Is.GreaterThan(0f), "On its feet, the first roars.");
            Assert.That(roaredAt[1], Is.GreaterThan(0f), "And then the other.");
            Assert.That(noticedAt[1], Is.GreaterThan(roaredAt[0] + TrollActor.RoarAt - 0.05f), "The neighbour only stirs once the mouth of the first is open.");
            Assert.That(roaredAt[1] - roaredAt[0], Is.GreaterThan(TrollWatch.RoarApart - 0.05f), "Two roars never begin as one (s).");
        }

        /// <summary>
        /// Waits for its next blow of the kind asked for and, with the club already on its way and the body no longer
        /// following, sets the hero down at an angle from straight ahead of it, well inside its reach. Tells what the
        /// blow cost him, or not a number if the blow never came.
        /// </summary>
        private IEnumerator Blow(TrollActor.Motion kind, float angle, System.Action<float> cost)
        {
            var hero = _world.Player.Health;
            var limit = Time.time + 40f;
            while (Time.time < limit)
            {
                while (Time.time < limit && !_troll.IsWindingUp) yield return null;
                if (!_troll.IsWindingUp) break;
                // The body crosses over to the blow in a tenth of a second or so: only then does it tell which one it is.
                var raisedAt = Time.time;
                while (_troll.IsWindingUp && Time.time < raisedAt + 0.4f &&
                       _actor.Current != TrollActor.Motion.Smash && _actor.Current != TrollActor.Motion.Sweep) yield return null;
                if (_actor.Current != kind)
                {
                    // Not the one asked for: it lands, he takes it and waits for the next.
                    while (_troll.IsWindingUp) yield return null;
                    yield return new WaitForSeconds(0.2f);
                    hero.HealFully();
                    continue;
                }

                while (_troll.IsWindingUp && Time.time < raisedAt + 0.8f) yield return null;
                Assert.That(_troll.IsWindingUp, Is.True, "The club takes over a second to arrive.");
                var at = _troll.transform.position + Quaternion.Euler(0f, angle, 0f) * _troll.transform.forward * 2.2f;
                at.y = _motor.transform.position.y;
                _motor.StandAt(at, 0f);
                hero.HealFully();
                var yaw = _troll.transform.eulerAngles.y;
                float last = Life(hero), lost = 0f;
                for (var frame = 0; _troll.IsWindingUp || frame < 12; frame += _troll.IsWindingUp ? 0 : 1)
                {
                    yield return null;
                    // Counted from one frame to the next: an energy shield that recharges meanwhile must not hide the blow.
                    var now = Life(hero);
                    if (now < last) lost += last - now;
                    last = now;
                }

                Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, _troll.transform.eulerAngles.y)), Is.LessThan(1f),
                    "For the last of the wind-up, and with the club down, it does not turn after him.");
                cost(lost);
                yield break;
            }

            cost(float.NaN);
        }

        [UnityTest]
        public IEnumerator TheBlowFromAboveMissesWhoeverStepsAside()
        {
            NeedsTheBody();
            // By day it is up and sees him at once, standing inside its reach.
            yield return Stage(10f, 2.3f);
            var lost = -1f;
            yield return Blow(TrollActor.Motion.Smash, 90f, cost => lost = cost);
            Assert.That(lost, Is.Not.NaN, "It raises the club over its head.");
            Assert.That(Gap(), Is.LessThan(2.6f * 1.25f), "He stood inside its reach.");
            Assert.That(lost, Is.LessThan(0.01f), "The club came down where he had been: beside it, he is not hit.");
        }

        [UnityTest]
        public IEnumerator TheSweepReachesBesideItButNotBehindItsBack()
        {
            NeedsTheBody();
            yield return Stage(10f, 2.3f);
            var lost = -1f;
            yield return Blow(TrollActor.Motion.Sweep, -70f, cost => lost = cost);
            Assert.That(lost, Is.Not.NaN, "After the blow from above comes the one across.");
            Assert.That(lost, Is.GreaterThan(0.5f), "The club goes across almost its whole front: beside it, he is hit.");
            lost = -1f;
            yield return Blow(TrollActor.Motion.Sweep, 160f, cost => lost = cost);
            Assert.That(lost, Is.Not.NaN, "It sweeps again.");
            Assert.That(lost, Is.LessThan(0.01f), "Behind its back the club does not reach him.");
        }

        [UnityTest]
        public IEnumerator HeardBehindItsBackItComesRoundBeforeItRoars()
        {
            NeedsTheBody();
            // By day, on its feet and alone: it faces east and has nobody to see yet.
            yield return Stage(10f, 12f, false);
            yield return new WaitForSeconds(0.5f);
            // He turns up right behind its back, near enough to be heard.
            _motor.StandAt(Doorstep(-2.4f, 0.05f), 90f);
            var noticedAt = -1f;
            _troll.Noticed += () =>
            {
                if (noticedAt < 0f) noticedAt = Time.time;
            };
            _troll.Target = _motor.transform;
            float roarAt = -1f, yaw = _troll.transform.eulerAngles.y, fastest = 0f, off = 999f;
            var from = _troll.transform.position;
            var limit = Time.time + 9f;
            while (Time.time < limit && roarAt < 0f)
            {
                yield return null;
                var now = _troll.transform.eulerAngles.y;
                if (Time.deltaTime > 0.0001f) fastest = Mathf.Max(fastest, Mathf.Abs(Mathf.DeltaAngle(yaw, now)) / Time.deltaTime);
                yaw = now;
                if (_actor.Current != TrollActor.Motion.Notice) continue;
                roarAt = Time.time;
                var to = _motor.transform.position - _troll.transform.position;
                to.y = 0f;
                off = Vector3.Angle(_troll.transform.forward, to);
            }

            Assert.That(noticedAt, Is.GreaterThan(0f), "It hears a step right behind it.");
            Assert.That(roarAt, Is.GreaterThan(0f), "It roars.");
            Assert.That(off, Is.LessThan(25f), "It roars at him, not at the wall it was looking at.");
            Assert.That(roarAt - noticedAt, Is.InRange(0.8f, 2.6f), "Coming round half a turn takes a body of that size a second or so, and the roar waits for it.");
            Assert.That(fastest, Is.LessThan(150f * 1.08f), "It never turns faster than 150 degrees a second.");
            Assert.That(Flat(_troll.transform.position - from), Is.LessThan(0.3f), "It comes round where it stands.");

            // Roaring, its feet are planted: it does not turn after him any more.
            yaw = _troll.transform.eulerAngles.y;
            _motor.StandAt(Doorstep(0f, 0.05f) + _troll.transform.right * 2.4f, 0f);
            yield return new WaitForSeconds(1.2f);
            Assert.That(_actor.Current, Is.EqualTo(TrollActor.Motion.Notice), "The roar is a long one.");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, _troll.transform.eulerAngles.y)), Is.LessThan(1f), "Roaring, it stays as it is.");
        }
    }
}
