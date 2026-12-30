using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Tests
{
    /// <summary>Run the actual proximity scan and interact button through the player's inventory.
    /// All pickups belong to the elevated runway, including any still present after a failed test.</summary>
    public sealed class PickupFlowTests
    {
        private Keyboard _keyboard, _previousKeyboard;
        private Gamepad _pad, _previousPad;
        private int _uses;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _routing;
        private InputSettings.BackgroundBehavior _background;
#endif

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            _routing = settings.editorInputBehaviorInPlayMode;
            _background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _previousKeyboard = Keyboard.current;
            _previousPad = Gamepad.current;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();
            _uses = 0;
        }

        [TearDown]
        public void TearDown()
        {
            if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            if (_previousPad != null && _previousPad.added) _previousPad.MakeCurrent();
            if (_previousKeyboard != null && _previousKeyboard.added) _previousKeyboard.MakeCurrent();
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _routing;
            InputSystem.settings.backgroundBehavior = _background;
#endif
        }

        private PlayerInteractor Connect(PlayerMotor motor)
        {
            PlayerInputReader.ScriptedMove = null;
            var interactor = motor.gameObject.AddComponent<PlayerInteractor>();
            interactor.Character = motor.Character;
            interactor.Input = motor.Input;
            interactor.Interacted += () => _uses++;
            return interactor;
        }

        private static T OnRunway<T>(PlayerMotor motor, T pickup) where T : Component
        {
            pickup.transform.SetParent(motor.transform.parent, true);
            return pickup;
        }

        /// <summary>Fruit floats with half of its flesh under water.</summary>
        private static float Floats(MaterialDefinition fruit)
        {
            Assert.That(FruitModels.TryFind(fruit.Id, out var model), Is.True, fruit.Id);
            return Mathf.Min(0.124f, model.Middle);
        }

        [Test]
        public void EveryFruitHasAModelOfItsOwnSize()
        {
            foreach (var goods in MaterialCatalog.All)
                if (goods.Category == MaterialCategory.Fruit)
                {
                    Assert.That(FruitModels.TryFind(goods.Id, out var model), Is.True, goods.Id);
                    Assert.That(model.Mesh.bounds.min.y, Is.EqualTo(0f).Within(0.001f), goods.Id);
                    Assert.That(model.Middle, Is.InRange(0.015f, model.Mesh.bounds.max.y), goods.Id);
                }
            var last = 0f;
            foreach (var id in new[] { "maca", "fruta_raio", "banana", "abobora", "melancia" })
            {
                FruitModels.TryFind(id, out var model);
                Assert.That(model.Spread, Is.GreaterThan(last), id);
                last = model.Spread;
            }
        }

        private static bool Gone(Component pickup) => pickup == null || !pickup.gameObject.activeInHierarchy;

        private static BoxCollider Box(Transform floor, Vector3 position, Vector3 size, bool trigger)
        {
            var go = new GameObject("Drop support");
            go.transform.SetParent(floor, false);
            go.transform.localPosition = position;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = trigger;
            return box;
        }

        [UnityTest] public IEnumerator AirborneLootStopsAtThinDeckAboveFloor() => HeroRunway.Run(0f, false, Deck);

        private static IEnumerator Deck(PlayerMotor motor, CharacterRig rig)
        {
            var floor = motor.transform.parent;
            var size = new Vector3(5f, 0.025f, 3f);
            Box(floor, new Vector3(0f, 3.5f, 5f), size, true);
            var actor = new GameObject("Passing actor");
            actor.transform.SetParent(floor, false);
            actor.transform.localPosition = new Vector3(0.8f, 2.5f, 5f);
            actor.AddComponent<CharacterController>();
            Physics.SyncTransforms();
            var above = floor.position + Vector3.forward * 5f + Vector3.up * 6f;
            var sword = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2));
            var weapon = OnRunway(motor, WeaponPickup.Spawn(sword, above - Vector3.right));
            var part = OnRunway(motor, MaterialPickup.Spawn(MaterialCatalog.Find("chifre_cascudo"), above + Vector3.right * 0.8f));
            for (int i = 0; i < 9; i++) yield return null;
            Assert.That(weapon.transform.position.y, Is.LessThan(above.y - 0.05f));
            Assert.That(part.transform.position.y, Is.LessThan(above.y - 0.05f));

            // A thin floor added during flight must intercept both drops, even
            // though the distance travelled per frame exceeds its thickness.
            var deck = Box(floor, new Vector3(0f, 1.25f, 5f), size, false);
            Physics.SyncTransforms();
            var y = deck.bounds.max.y;
            var placed = new Vector3(1.8f, y + 0.35f, 5f);
            var low = OnRunway(motor, MaterialPickup.Spawn(MaterialCatalog.Find("maca"), placed));
            var end = Time.time + 1.1f;
            while (Time.time < end)
            {
                yield return null;
                Assert.That(weapon.transform.position.y, Is.GreaterThanOrEqualTo(y - 0.002f));
                Assert.That(part.transform.position.y, Is.GreaterThanOrEqualTo(y - 0.002f));
            }
            Assert.That(weapon.transform.position.y, Is.EqualTo(y).Within(0.01f));
            Assert.That(part.transform.position.y, Is.EqualTo(y).Within(0.01f));
            Assert.That(Vector3.Distance(low.transform.position, placed), Is.LessThan(0.001f));
            Assert.That(weapon.GetComponent<GroundDrop>() == null && part.GetComponent<GroundDrop>() == null, Is.True);
            Assert.That(weapon.Weapon, Is.SameAs(sword));
            Assert.That(weapon.Taken || part.Taken || motor.Character.Gear.Contains(sword), Is.False);
        }

        [UnityTest] public IEnumerator WaterSupportsLootAndTakingCancelsMotion() => HeroRunway.Run(0f, false, Pool);

        private static IEnumerator Pool(PlayerMotor motor, CharacterRig rig)
        {
            var floor = motor.transform.parent;
            var box = Box(floor, new Vector3(0f, 1f, 6f), new Vector3(4f, 2f, 3f), true);
            var water = box.gameObject.AddComponent<WaterVolume>();
            Physics.SyncTransforms();
            var surface = water.SurfaceY;
            var fruit = MaterialCatalog.Find("maca");
            var apple = OnRunway(motor, MaterialPickup.Spawn(fruit, box.transform.position + Vector3.up * 3f));
            var bow = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0));
            var floating = OnRunway(motor, WeaponPickup.Spawn(bow, box.transform.position + Vector3.right));

            var hero = motor.Character;
            var hand = motor.transform.position + Vector3.up;
            var toTake = OnRunway(motor, MaterialPickup.Spawn(fruit, hand + Vector3.right * 0.3f));
            var shield = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Shield, 1));
            var gear = OnRunway(motor, WeaponPickup.Spawn(shield, hand - Vector3.right * 0.6f));
            var fall = toTake.GetComponent<GroundDrop>();
            var drop = gear.GetComponent<GroundDrop>();
            Assert.That(fall != null && drop != null, Is.True);
            yield return null;
            var before = hero.Count(fruit);
            MaterialPickup.CollectAround(hero, 1.3f);
            gear.Interact(hero);
            Assert.That(hero.Count(fruit), Is.EqualTo(before + 1));
            Assert.That(hero.Gear.Contains(shield), Is.True);
            yield return null;
            yield return null;
            Assert.That(fall == null || !fall.isActiveAndEnabled, Is.True);
            Assert.That(drop == null || !drop.isActiveAndEnabled, Is.True);
            var end = Time.time + 1.2f;
            while (Time.time < end) yield return null;
            Assert.That(apple.transform.position.y, Is.EqualTo(surface - 0.124f).Within(0.002f));
            Assert.That(apple.transform.GetChild(0).position.y, Is.EqualTo(surface - Floats(fruit)).Within(0.002f));
            var swimmer = new Vector3(apple.transform.position.x + 0.24f, surface - 1.4f, apple.transform.position.z);
            Assert.That(Vector3.Distance(swimmer, apple.transform.position), Is.LessThanOrEqualTo(1.3f));
            Assert.That(floating.transform.position.y, Is.EqualTo(surface).Within(0.08f));
            Assert.That(apple.GetComponent<GroundDrop>() == null && floating.GetComponent<GroundDrop>() == null, Is.True);
            Assert.That(hero.Gear.Contains(bow) || apple.Taken || floating.Taken, Is.False);
        }

        [UnityTest] public IEnumerator BothHandsReachOnTheMove() => HeroRunway.Run(0.5f, false, Hands);

        private static IEnumerator Hands(PlayerMotor motor, CharacterRig rig)
        {
            for (int i = 0; i < 36; i++) yield return null;
            var hero = motor.Character;
            var fruit = MaterialCatalog.Find("maca");
            foreach (int side in new[] { -1, 1 })
            {
                var at = motor.transform.position + new Vector3(0.38f * side, -0.06f, 1.18f);
                var apple = OnRunway(motor, MaterialPickup.Spawn(fruit, at));
                var wrist = side < 0 ? rig.WristL : rig.WristR;
                var before = hero.Count(fruit);
                MaterialPickup.CollectAround(hero, 1.3f);
                float near = float.PositiveInfinity, held = 0f;
                for (int i = 0; i < 68; i++)
                {
                    yield return null;
                    near = Mathf.Min(near, Vector3.Distance(wrist.position, at));
                    if (!Gone(apple))
                    {
                        var art = apple.transform.GetChild(0);
                        if (art.position.y - at.y > 0.12f && Vector3.Distance(wrist.position, art.position) < 0.20f)
                            held += Time.deltaTime;
                    }
                    Assert.That(motor.Velocity.z, Is.EqualTo(1.6f).Within(0.02f));
                }
                Debug.Log($"Pickup side={side} nearest={near:F3} held={held:F3}");
                Assert.That(held, Is.GreaterThan(0.065f));
                Assert.That(near, Is.LessThan(0.56f));
                Assert.That(hero.Count(fruit), Is.EqualTo(before + 1));
                Assert.That(Gone(apple), Is.True);
            }
        }

        [UnityTest] public IEnumerator JumpInterruptsWhileKeepingTheItem() => HeroRunway.Run(0.5f, false, Jump);

        private static IEnumerator Jump(PlayerMotor motor, CharacterRig rig)
        {
            for (int i = 0; i < 36; i++) yield return null;
            var hero = motor.Character;
            var fruit = MaterialCatalog.Find("maca");
            var at = motor.transform.position + new Vector3(0.3f, 0f, 1.2f);
            var apple = OnRunway(motor, MaterialPickup.Spawn(fruit, at));
            var before = hero.Count(fruit);
            MaterialPickup.CollectAround(hero, 1.3f);
            for (int i = 0; i < 19; i++) yield return null;
            // Shares of the standing hips: 0.83 and 0.85 m on the older hero, whose hips stood at 0.955 m.
            Assert.That((rig.Hips.position.y - motor.transform.position.y) / rig.HipsHeight, Is.LessThan(0.869f));
            PlayerInputReader.ScriptedJump = true;
            for (int i = 0; i < 8; i++) yield return null;
            Assert.That(motor.IsGrounded, Is.False);
            for (int i = 0; i < 68; i++) yield return null;
            Assert.That(motor.IsGrounded, Is.True);
            Assert.That(hero.Count(fruit), Is.EqualTo(before + 1));
            Assert.That(Gone(apple), Is.True);
            Assert.That((rig.Hips.position.y - motor.transform.position.y) / rig.HipsHeight, Is.GreaterThan(0.885f));
        }

        [UnityTest] public IEnumerator SeveralStacksTransferOnceInTheSameFrame() => HeroRunway.Run(0f, false, Stacks);

        private IEnumerator Stacks(PlayerMotor motor, CharacterRig rig)
        {
            Connect(motor);
            for (int i = 0; i < 12; i++) yield return null;
            var hero = motor.Character;
            var at = motor.transform.position;
            var fruit = MaterialCatalog.Find("maca");
            var gem = MaterialCatalog.Find("ambar");
            var apples = hero.Count(fruit);
            var amber = hero.Count(gem);
            var a = OnRunway(motor, MaterialPickup.Spawn(fruit, at + Vector3.left * 0.65f, 2));
            var b = OnRunway(motor, MaterialPickup.Spawn(fruit, at + Vector3.right, 3));
            var c = OnRunway(motor, MaterialPickup.Spawn(gem, at + Vector3.forward * 0.9f));
            var far = OnRunway(motor, MaterialPickup.Spawn(fruit, at + Vector3.back * 1.65f, 12));

            MaterialPickup.CollectAround(hero, 1.3f);
            Assert.That(a.Taken && b.Taken && c.Taken, Is.True);
            Assert.That(hero.Count(fruit), Is.EqualTo(apples + 5));
            Assert.That(hero.Count(gem), Is.EqualTo(amber + 1));
            // A second scan before Destroy or any animation tick must find nothing.
            MaterialPickup.CollectAround(hero, 1.3f);
            Assert.That(hero.Count(fruit), Is.EqualTo(apples + 5));
            Assert.That(hero.Count(gem), Is.EqualTo(amber + 1));
            var finish = Time.time + 1.05f;
            while (Time.time < finish) yield return null;
            Assert.That(Gone(a) && Gone(b) && Gone(c), Is.True);
            Assert.That(!Gone(far) && !far.Taken, Is.True);
            Assert.That(hero.Count(fruit), Is.EqualTo(apples + 5));
            Assert.That(hero.Count(gem), Is.EqualTo(amber + 1));
            Assert.That(_uses, Is.Zero);
        }

        [UnityTest] public IEnumerator WalkThroughFruitAndPressFForNearest() => HeroRunway.Run(0f, false, Walk);

        private IEnumerator Walk(PlayerMotor motor, CharacterRig rig)
        {
            var interactor = Connect(motor);
            var hero = motor.Character;
            var fruit = MaterialCatalog.Find("maca");
            var before = hero.Count(fruit);
            var walk = new KeyboardState(Key.W);
            var collect = new KeyboardState(Key.W, PlayerInputReader.InteractKey);
            InputSystem.QueueStateEvent(_keyboard, walk);
            for (int i = 0; i < 36; i++) yield return null;
            var start = motor.transform.position;
            var pace = motor.Velocity.z;
            Assert.That(pace, Is.InRange(1.4f, 1.8f));
            var apple = OnRunway(motor, MaterialPickup.Spawn(fruit, start + Vector3.forward * 2f));
            var bow = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0));
            var first = OnRunway(motor, WeaponPickup.Spawn(bow, start + Vector3.forward * 2.9f));
            var shield = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Shield, 1));
            var other = OnRunway(motor, WeaponPickup.Spawn(shield, start + new Vector3(0.6f, 0f, 3.1f)));
            var last = start;
            var observed = false;
            for (int i = 0; i < 112; i++)
            {
                // Crossing into range with F already held is not a new press.
                if (i == 0 || i == 36 || i == 46) InputSystem.QueueStateEvent(_keyboard, collect);
                if (i == 30 || i == 41 || i == 61) InputSystem.QueueStateEvent(_keyboard, walk);
                yield return null;
                var p = motor.transform.position;
                Assert.That(p.z - last.z, Is.EqualTo(pace * Time.deltaTime).Within(0.005f), $"Stride at frame {i}");
                Assert.That(motor.IsGrounded, Is.True);
                last = p;
                if (i == 34)
                {
                    Assert.That(interactor.Current, Is.SameAs(first));
                    Assert.That(interactor.Goods, Is.SameAs(apple));
                    Assert.That(hero.Count(fruit), Is.EqualTo(before), "Walking over fruit takes nothing.");
                    Assert.That(hero.Gear.Contains(bow), Is.False);
                    Assert.That(_uses, Is.Zero);
                }
                if (!observed && hero.Gear.Contains(bow))
                {
                    observed = true;
                    Assert.That(i, Is.InRange(46, 48));
                    Assert.That(hero.Count(fruit), Is.EqualTo(before + 1));
                    Assert.That(hero.Bow, Is.SameAs(bow));
                    Assert.That(first.Taken, Is.True);
                    Assert.That(Interactable.Active.Contains(first), Is.False);
                    Assert.That(Interactable.Nearest(p), Is.SameAs(other));
                    first.Interact(hero);
                    Assert.That(hero.Gear.Items(GearKind.Bow).Count, Is.EqualTo(1));
                }
            }
            InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
            Assert.That(observed, Is.True);
            Assert.That(_uses, Is.EqualTo(1));
            Assert.That(Gone(first) && Gone(apple), Is.True);
            Assert.That(hero.Count(fruit), Is.EqualTo(before + 1));
            Assert.That(other.Taken || hero.Gear.Contains(shield), Is.False);
            Assert.That(interactor.Current, Is.SameAs(other));
        }

        [UnityTest] public IEnumerator OnlyTheUseKeyTakesItems() => HeroRunway.Run(0f, false, Shared);

        private IEnumerator Shared(PlayerMotor motor, CharacterRig rig)
        {
            var interactor = Connect(motor);
            var input = motor.Input;
            var hero = motor.Character;
            var fruit = MaterialCatalog.Find("maca");
            var before = hero.Count(fruit);
            var apple = OnRunway(motor, MaterialPickup.Spawn(fruit, motor.transform.position + Vector3.forward));
            int drinks = 0;
            IEnumerator Press(Key key)
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
                for (int i = 0; i < 10; i++)
                {
                    yield return null;
                    if (input.RightFlaskPressed) drinks++;
                }
                InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
                for (int i = 0; i < 4; i++) yield return null;
            }

            for (int i = 0; i < 12; i++) yield return null;
            Assert.That(interactor.Prompt, Is.EqualTo("Pegar " + fruit.Name));
            for (var step = Press(Key.E); step.MoveNext();) yield return null;
            Assert.That(apple.Taken || hero.Count(fruit) != before, Is.False, "The key of the right flask takes nothing.");
            Assert.That(drinks, Is.EqualTo(1), "An item in reach does not get in the way of the right flask.");
            for (var step = Press(PlayerInputReader.InteractKey); step.MoveNext();) yield return null;
            Assert.That(hero.Count(fruit), Is.EqualTo(before + 1));
            Assert.That(drinks, Is.EqualTo(1));
            Assert.That(interactor.Prompt, Is.Null);
        }

        [UnityTest] public IEnumerator SouthButtonRetriesAfterFreeingAPouchSlot() => HeroRunway.Run(0f, false, Full);

        private IEnumerator Full(PlayerMotor motor, CharacterRig rig)
        {
            var interactor = Connect(motor);
            var hero = motor.Character;
            hero.TakeUpArms();
            var original = hero.Weapon;
            var capacity = hero.Gear.Slots(GearKind.Weapon);
            var items = hero.Gear.Items(GearKind.Weapon);
            for (var i = items.Count; i < capacity; i++)
                Assert.That(hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1)), silent: true), Is.True);
            var spear = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Spear, 1));
            var pickup = OnRunway(motor, WeaponPickup.Spawn(spear, motor.transform.position + Vector3.forward));
            for (int i = 0; i < 12; i++) yield return null;
            Assert.That(interactor.Current, Is.SameAs(pickup));
            var press = new GamepadState(GamepadButton.South);
            var messages = hero.Log.Count;
            InputSystem.QueueStateEvent(_pad, press);
            yield return null;
            InputSystem.QueueStateEvent(_pad, default(GamepadState));
            for (int i = 0; i < 6; i++) yield return null;
            Assert.That(hero.Log.Count, Is.GreaterThan(messages), "The bag must actually reject the request.");
            Assert.That(_uses, Is.Zero, "A refused pickup must not start a pickup gesture.");
            Assert.That(pickup.Taken || hero.Gear.Contains(spear), Is.False);
            Assert.That(items.Count, Is.EqualTo(capacity));
            Assert.That(Interactable.Nearest(motor.transform.position), Is.SameAs(pickup));
            Assert.That(pickup.GetComponent<Collider>().enabled, Is.True);

            hero.RemoveWeapon(items[capacity - 1]);
            yield return null;
            Assert.That(items.Count, Is.EqualTo(capacity - 1));
            InputSystem.QueueStateEvent(_pad, press);
            yield return null;
            InputSystem.QueueStateEvent(_pad, default(GamepadState));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(_uses, Is.EqualTo(1));
            Assert.That(items.Count, Is.EqualTo(capacity));
            Assert.That(items.Count(w => w == spear), Is.EqualTo(1));
            Assert.That(hero.Weapon, Is.SameAs(original));
            Assert.That(interactor.Current == null, Is.True);
        }

        [UnityTest] public IEnumerator RespawnCreatesOneFreshCopyAndCanBeCollectedAgain() =>
            HeroRunway.Run(0f, false, Respawn);

        private IEnumerator Respawn(PlayerMotor motor, CharacterRig rig)
        {
            var interactor = Connect(motor);
            var hero = motor.Character;
            var items = hero.Gear.Items(GearKind.Weapon);
            var count = items.Count;
            var old = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2))
            {
                Modifier = WeaponModifier.AttackUp,
                ModifierValue = 4
            };
            var at = motor.transform.position + Vector3.forward * 1.1f;
            var pickup = OnRunway(motor, WeaponPickup.Spawn(old, at, respawns: true));
            for (int i = 0; i < 12; i++) yield return null;
            Assert.That(interactor.Current, Is.SameAs(pickup));
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(PlayerInputReader.InteractKey));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
            var finish = Time.time + 1.05f;
            while (Time.time < finish) yield return null;
            Assert.That(_uses, Is.EqualTo(1));
            Assert.That(pickup != null && pickup.Taken, Is.True);
            Assert.That(Interactable.Active.Contains(pickup), Is.False);
            Assert.That(items.Count(w => w == old), Is.EqualTo(1));
            old.Strike();
            var remaining = old.Durability;
            Assert.That(remaining, Is.LessThan(old.MaxDurability));

            pickup.Respawn();
            var fresh = pickup.Weapon;
            Assert.That(pickup.Taken, Is.False);
            Assert.That(fresh, Is.Not.Null.And.Not.SameAs(old));
            Assert.That(fresh.Definition, Is.SameAs(old.Definition));
            Assert.That(fresh.Modifier, Is.EqualTo(old.Modifier));
            Assert.That(fresh.ModifierValue, Is.EqualTo(old.ModifierValue));
            Assert.That(fresh.Durability, Is.EqualTo(fresh.MaxDurability));
            Assert.That(old.Durability, Is.EqualTo(remaining));
            pickup.Respawn();
            yield return null;
            Assert.That(pickup.Weapon, Is.SameAs(fresh));
            Assert.That(Interactable.Active.Count(p => p == pickup), Is.EqualTo(1));
            Assert.That(interactor.Current, Is.SameAs(pickup));
            Assert.That(pickup.GetComponent<Collider>().enabled, Is.True);
            Assert.That(pickup.GetComponentsInChildren<Renderer>().Any(r => r.enabled), Is.True);

            InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.South));
            yield return null;
            InputSystem.QueueStateEvent(_pad, default(GamepadState));
            for (int i = 0; i < 6; i++) yield return null;
            Assert.That(_uses, Is.EqualTo(2));
            Assert.That(items.Count, Is.EqualTo(count + 2));
            Assert.That(items.Count(w => w == fresh), Is.EqualTo(1));
            Assert.That(items.Count(w => w == old), Is.EqualTo(1));
            Assert.That(pickup.Taken, Is.True);
            Assert.That(Interactable.Active.Contains(pickup), Is.False);
        }
    }
}
