using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;
using Object = UnityEngine.Object;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The bow takes shape in his hand when he aims and is gone when he is done, whatever cuts in: in no frame is there one on his
    /// back, two of them, one away from the hand or one left behind.
    /// </summary>
    public sealed class BowMagicTests
    {
        private Gamepad _pad, _previous;
        private PlayerMotor _motor;
        private CharacterRig _rig;
        private PlayerCombat _combat;
        private HeroBow _bow;
        private WeaponInstance _mine;
        private int _idle, _called;

        [TearDown]
        public void CleanUp()
        {
            foreach (var shot in Object.FindObjectsByType<Projectile>()) Object.Destroy(shot.gameObject);
            if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
            if (_previous != null && _previous.added) _previous.MakeCurrent();
        }

        private static readonly string[] Heroes = { HeroRunway.Kaya, HeroRunway.Anahi };

        [UnityTest] public IEnumerator ComesAndGoesAgainAndAgain([ValueSource(nameof(Heroes))] string hero) => Run(hero, Flicker);
        [UnityTest] public IEnumerator WhateverCutsInLeavesNoneBehind([ValueSource(nameof(Heroes))] string hero) => Run(hero, Cuts);
        [UnityTest] public IEnumerator ShootsAsSoonAsHeAims([ValueSource(nameof(Heroes))] string hero) => Run(hero, Quick);
        [UnityTest] public IEnumerator FreesTheHandForTheRock([ValueSource(nameof(Heroes))] string hero) => Run(hero, Climb);
        [UnityTest] public IEnumerator FreesTheHandForTheWater([ValueSource(nameof(Heroes))] string hero) => Run(hero, Swim);

        private IEnumerator Run(string hero, Func<IEnumerator> drive)
        {
            _previous = Gamepad.current;
            _pad = InputSystem.AddDevice<Gamepad>();
            return HeroRunway.Run(0f, false, (motor, rig) => Begin(motor, rig, drive), maxFrames: 4800, model: hero);
        }

        private IEnumerator Begin(PlayerMotor motor, CharacterRig rig, Func<IEnumerator> drive)
        {
            PlayerInputReader.ScriptedMove = null;
            _motor = motor;
            _rig = rig;
            _combat = motor.GetComponent<PlayerCombat>();
            var animator = motor.GetComponent<CharacterAnimator>();
            _combat.Acted += kind => animator.Play(kind);
            _idle = _called = 0;
            _mine = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0));
            Assert.That(motor.Character.GiveWeapon(_mine, true, true), Is.True);
            for (var i = 0; i < 30; i++) yield return null;
            _bow = rig.GetComponentInChildren<HeroBow>(true);
            Assert.That(_bow, Is.Not.Null);
            var steps = drive();
            while (steps.MoveNext()) yield return steps.Current;
        }

        private void Watch()
        {
            var seen = 0;
            foreach (var part in _rig.GetComponentsInChildren<Renderer>(true))
            {
                if (!part.enabled || !part.gameObject.activeInHierarchy) continue;
                var kind = CharacterRig.Classify(part.name);
                Assert.That(kind, Is.Not.EqualTo(GearPart.BowBack), "A bow hangs on his back.");
                if (kind == GearPart.BowHand) seen++;
            }

            Assert.That(seen, Is.EqualTo(_bow.Reach > 0f ? 1 : 0), $"bows seen with {_bow.Reach:F2} of it made");
            if (seen > 0)
                Assert.That(Vector3.Distance(_bow.transform.position, _rig.WristL.TransformPoint(_rig.BowGrip)), Is.LessThan(0.012f), "It left his hand.");
            _idle = _bow.Called ? 0 : _idle + 1;
            _called = _bow.Called ? _called + 1 : 0;
            if (_idle > 22) Assert.That(seen, Is.Zero, "It stays after he is done.");
            if (_idle > 70) Assert.That(_bow.Magic.Count, Is.Zero, "Its light stays after he is done.");
            if (_called > 45) Assert.That(_bow.Reach, Is.EqualTo(1f), "It never got whole.");
            if (_called > 60) Assert.That(_bow.Settled, Is.True, "It goes on shining.");
        }

        private IEnumerator Hold(int frames, GamepadState state, Vector2 stick = default, params GamepadButton[] buttons)
        {
            state.leftStick = stick;
            foreach (var button in buttons) state = state.WithButton(button);
            for (var i = 0; i < frames; i++)
            {
                InputSystem.QueueStateEvent(_pad, state);
                yield return null;
                Watch();
            }
        }

        private static GamepadState Up => new GamepadState { rightTrigger = 1f };
        private static GamepadState Down => default;

        private IEnumerator Aim(Vector2 stick = default)
        {
            for (var i = 0; i < 40 && !_bow.Called; i++)
            {
                var one = Hold(1, Up, stick);
                while (one.MoveNext()) yield return null;
            }

            Assert.That(_bow.Called, Is.True, "Aiming did not call the bow.");
        }

        private IEnumerator Flicker()
        {
            for (var i = 1; i < 20; i++)
            {
                for (var step = Aim(); step.MoveNext();) yield return null;
                for (var step = Hold(i, Up); step.MoveNext();) yield return null;
                for (var step = Hold(20 - i, Down); step.MoveNext();) yield return null;
            }

            for (var step = Hold(90, Down); step.MoveNext();) yield return null;
            Assert.That(_bow.Reach, Is.Zero);
        }

        private IEnumerator Quick()
        {
            var hero = _motor.Character;
            for (var step = Aim(); step.MoveNext();) yield return null;
            var whole = 0;
            for (; whole < 30 && _bow.Reach < 1f; whole++)
                for (var step = Hold(1, Up); step.MoveNext();) yield return null;
            Assert.That(whole, Is.LessThanOrEqualTo(15), "It is ready later than when he fetched it from his back.");
            for (var step = Hold(60, Down); step.MoveNext();) yield return null;

            var arrows = hero.Arrows;
            for (var step = Aim(); step.MoveNext();) yield return null;
            for (var step = Hold(3, Up, default, GamepadButton.West); step.MoveNext();) yield return null;
            Assert.That(hero.Arrows, Is.EqualTo(arrows - 1), "The shot waited for the bow.");
            Assert.That(_bow.Reach, Is.EqualTo(1f), "The arrow left half a bow.");
            for (var step = Hold(90, Down); step.MoveNext();) yield return null;
        }

        private IEnumerator Cuts()
        {
            var hero = _motor.Character;
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 0)), true, true);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Shield, 0)), true, true);
            var cuts = new (string name, Func<IEnumerator> then)[]
            {
                ("sword", () => Hold(3, Down, default, GamepadButton.West)),
                ("shield", () => Hold(20, Down, default, GamepadButton.LeftShoulder)),
                ("jump", () => Hold(3, Up, default, GamepadButton.North)),
                ("dodge", () => Hold(3, Up, Vector2.right, GamepadButton.East)),
                ("walk", () => Hold(20, Up, Vector2.left * 0.5f)),
                ("crouch", () => Hold(3, Up, default, GamepadButton.LeftStick)),
                ("hurt", () => Do(() => hero.Health.TakeDamage(1f, Element.None, direction: Vector3.back))),
                ("taken off", () => Do(() => hero.Unequip(_mine))),
                ("changed", () => Do(() => hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 1)), true, true))),
                ("broken", () => Do(() => hero.OnWeaponBroke(hero.Bow)))
            };
            foreach (var (name, then) in cuts)
                foreach (var at in new[] { 4, 30 })
                {
                    if (hero.Bow == null) hero.Equip(_mine);
                    for (var step = Hold(10, Down); step.MoveNext();) yield return null;
                    for (var step = Aim(); step.MoveNext();) yield return null;
                    for (var step = Hold(at, Up); step.MoveNext();) yield return null;
                    if (at == 30)
                        Assert.That(_rig.WristL.position.y - _rig.Hips.position.y, Is.GreaterThan(0.25f),
                            $"before {name} he holds the bow up without aiming it: clip {_combat.CurrentClip}, motor {_motor.Current}, act {_motor.GetComponent<CharacterAnimator>().CurrentAction}");
                    for (var step = then(); step.MoveNext();) yield return null;
                    for (var step = Hold(110, Down); step.MoveNext();) yield return null;
                    Assert.That(_bow.Reach, Is.Zero, name + " left a bow behind.");
                }

            IEnumerator Do(Action what)
            {
                what();
                return Hold(6, hero.Bow != null ? Up : Down);
            }
        }

        private IEnumerator Climb()
        {
            var wall = new GameObject("Bow test wall");
            wall.transform.SetParent(_motor.transform.parent, false);
            wall.transform.localPosition = new Vector3(0f, 4f, 6.5f);
            wall.AddComponent<BoxCollider>().size = new Vector3(9f, 8f, 8f);
            Physics.SyncTransforms();
            for (var step = Aim(); step.MoveNext();) yield return null;
            for (var step = Hold(20, Up); step.MoveNext();) yield return null;
            for (var i = 0; i < 200 && _motor.Current != PlayerMotor.State.Climbing; i++)
                for (var step = Hold(1, Down, Vector2.up); step.MoveNext();) yield return null;
            Assert.That(_motor.Current, Is.EqualTo(PlayerMotor.State.Climbing));
            for (var i = 0; i < 40; i++)
            {
                for (var step = Hold(1, Up); step.MoveNext();) yield return null;
                if (_motor.Current == PlayerMotor.State.Climbing && i > 10) Assert.That(_bow.Reach, Is.Zero, "A bow in the hand that holds the rock.");
            }
        }

        private IEnumerator Swim()
        {
            for (var step = Aim(); step.MoveNext();) yield return null;
            for (var step = Hold(30, Up); step.MoveNext();) yield return null;
            var water = new GameObject("Bow test pool");
            water.transform.SetParent(_motor.transform.parent, false);
            var volume = water.AddComponent<BoxCollider>();
            volume.center = new Vector3(0f, 0.8f, 10f);
            volume.size = new Vector3(8f, 3f, 30f);
            water.AddComponent<WaterVolume>();
            Physics.SyncTransforms();
            for (var i = 0; i < 60 && _motor.Current != PlayerMotor.State.Swimming; i++)
                for (var step = Hold(1, Up); step.MoveNext();) yield return null;
            Assert.That(_motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
            for (var step = Hold(12, Up); step.MoveNext();) yield return null;
            for (var i = 0; i < 90; i++)
            {
                for (var step = Hold(1, Up); step.MoveNext();) yield return null;
                Assert.That(_bow.Reach, Is.Zero, "He swims with a bow in his hand.");
            }
        }
    }
}
