using System.Collections;
using System.Collections.Generic;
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

namespace Zeldexile.Tests
{
    /// <summary>Crouched, the thighs come up to where the arms hang: the hands go round them, never through.</summary>
    public sealed partial class CrouchFlowTests
    {
        private enum Carry { Nothing, Sword, Shield, Leather, Locked, Duel, BigBlade, TwoSwords, Bow, Struck }

        [UnityTest] public IEnumerator HandsStayOutOfTheThighsWaiting() => Hands(Carry.Nothing, 0f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsCreeping() => Hands(Carry.Nothing, 0.44f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsStalking() => Hands(Carry.Nothing, 1f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsUphill() => Hands(Carry.Nothing, 1f, 12f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsDownhill() => Hands(Carry.Nothing, 1f, -12f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsTurning() => Hands(Carry.Nothing, 1f, 0f, 100f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsWithASword() => Hands(Carry.Sword, 1f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsInLeather() => Hands(Carry.Leather, 1f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsBehindTheShield() => Hands(Carry.Shield, 1f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsWithATargetLocked() => Hands(Carry.Locked, 1f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsInADuel() => Hands(Carry.Duel, 1f, 0f);

        [UnityTest] public IEnumerator HandsStayOutOfTheThighsWithABigBlade() => Hands(Carry.BigBlade, 1f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsWithTwoSwords() => Hands(Carry.TwoSwords, 1f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsAimingTheBow() => Hands(Carry.Bow, 0.6f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsStruckFromBehind() => Hands(Carry.Struck, 1f, 0f);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsDroppingFromARun() => OnTheMove(1f, true);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsRisingAtAWalk() => OnTheMove(0.44f, false);

        // Every blow there is from down there, and the sword on its way in and out of the sheath.
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsSwingingASword() => Blows(WeaponClass.OneHanded);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsSwingingWithBothHands() => Blows(WeaponClass.TwoHanded);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsWithASpear() => Blows(WeaponClass.Spear);
        [UnityTest] public IEnumerator HandsStayOutOfTheThighsBoxing() => Blows(null);

        private IEnumerator Blows(WeaponClass? weapon)
        {
            Connect();
            return HeroRunway.Run(0f, false, (motor, rig) => Blows(motor, rig, weapon), maxFrames: 900, model: HeroRunway.Kaya);
        }

        private IEnumerator Blows(PlayerMotor motor, CharacterRig rig, WeaponClass? weapon)
        {
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            presenter.Crouching = () => motor.Crouching;
            Wire(combat, presenter);
            if (weapon.HasValue) motor.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(weapon.Value, 0)), true, true);
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 20; i++) yield return null;
            Keys(Key.LeftCtrl);
            yield return null;
            Keys();
            for (var i = 0; i < 40; i++) yield return null;
            var touch = new HandsAndLegs(rig, rig.GetComponent<KayaRig>());
            try
            {
                var seen = new HashSet<string>();
                var blade = rig.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Empunhadura");
                Vector3 Hilt() => rig.transform.InverseTransformPoint(blade.position);
                var (hilt, held, jump, busy) = (Hilt(), false, 0f, 0);
                // Drawing is the right hand's: the chest turns to the hilt and takes the left one along, still on guard.
                var chest = rig.ArmL.parent;
                Vector3 Guard() => Quaternion.Inverse(chest.rotation) * (rig.WristL.position - chest.position);
                var (guard, stray) = (Guard(), 0f);
                var heavy = false;
                for (var i = 0; i < 620; i++)
                {
                    if (i == 2 || i % 14 == 0 && i < 200) PlayerInputReader.ScriptedAttackPress = true;
                    // Pressed in the middle of a combo of both hands it is lost, as in the game.
                    if (i >= 270 && !heavy && !combat.ClipRunning && !presenter.Animator.ActionPlaying) heavy = PlayerInputReader.ScriptedHeavyPress = true;
                    // The spear and the big blade go back to the belt as the sword does.
                    if (weapon.HasValue && i > 380 && !combat.ClipRunning) PlayerInputReader.ScriptedSheathePress = true;
                    yield return null;
                    touch.Follow();
                    var playing = combat.ClipRunning ? combat.CurrentClip.ToString() : presenter.Animator.ActionPlaying ? presenter.Animator.CurrentAction.ToString() : "still";
                    seen.Add(playing);
                    if (playing == "Draw") stray = Mathf.Max(stray, Vector3.Distance(Guard(), guard));
                    // A blow crosses a leg in two frames: every one of them counts, and those of the way back.
                    busy = playing != "still" ? 20 : busy - 1;
                    if (busy > 0 || i % 6 == 0) touch.Look(playing + i);
                    // Between the sheath and the fist the sword changes hands where it is.
                    var at = Hilt();
                    if (weapon.HasValue && combat.SwordInHand != held) jump = Mathf.Max(jump, Vector3.Distance(at, hilt));
                    (hilt, held) = (at, combat.SwordInHand);
                    if (i > 380 && combat.Sword == PlayerCombat.SwordState.Sheathed && !combat.ClipRunning) break;
                }

                touch.Check($"Blows {(weapon.HasValue ? weapon.ToString() : "bare")} ({string.Join(" ", seen)}) hilt {jump * 1000f:F0} mm, guard {stray * 1000f:F0} mm");
                Assert.That(motor.Crouching, Is.True);
                foreach (var name in !weapon.HasValue ? new[] { "Punch" } : weapon == WeaponClass.OneHanded ? new[] { "Draw", "Attack1", "Attack2", "Heavy", "Sheathe" }
                             : weapon == WeaponClass.TwoHanded ? new[] { "Draw", "SlashHeavy", "Heavy", "Sheathe" } : new[] { "Draw", "Thrust", "Sheathe" })
                    Assert.That(seen, Does.Contain(name), "The blow did not play.");
                Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Sheathed));
                Assert.That(jump, Is.LessThan(0.03f), "The hand closes on the air: the sword leaps between the sheath and the fist.");
                Assert.That(stray, Is.LessThan(0.12f), "The left hand leaves its guard and comes back while the right one draws.");
            }
            finally
            {
                touch.Drop();
            }
        }

        /// <summary>What the world connects when it builds the hero (PrototypeWorld): the blows reach the animator.</summary>
        private static void Wire(PlayerCombat combat, HeroPresenter presenter)
        {
            var animator = presenter.Animator;
            combat.Acted += kind => animator.Play(kind);
            combat.HeavyHitTimes = animator.HeavyStrikeTimes;
            combat.HeavyDuration = () => animator.HeavyDuration();
            combat.ActionSeconds = () => animator.ActionSeconds;
            combat.KickHitTime = animator.KickStrikeTime;
            combat.DrawGrabTime = () => presenter.DrawGrab;
            combat.SheatheReleaseTime = () => presenter.SheatheRelease;
        }

        private IEnumerator OnTheMove(float tilt, bool sprint)
        {
            Connect();
            return HeroRunway.Run(tilt, sprint, OnTheMove, maxFrames: 400, model: HeroRunway.Kaya);
        }

        /// <summary>Down and up again without stopping: the arms go from one gait to the other, with no jolt.</summary>
        private IEnumerator OnTheMove(PlayerMotor motor, CharacterRig rig)
        {
            motor.GetComponent<HeroPresenter>().Crouching = () => motor.Crouching;
            Wire(motor.GetComponent<PlayerCombat>(), motor.GetComponent<HeroPresenter>());
            for (var i = 0; i < 70; i++) yield return null;
            var touch = new HandsAndLegs(rig, rig.GetComponent<KayaRig>());
            try
            {
                foreach (var down in new[] { true, false })
                {
                    PlayerInputReader.ScriptedSprint = false;
                    Keys(Key.LeftCtrl);
                    yield return null;
                    Keys();
                    for (var i = 0; i < 56; i++)
                    {
                        yield return null;
                        // The sprint is a recorded clip, and hands the arms over in its own time.
                        touch.Follow(rig.Direct.Weight <= 0f);
                        if (i % 2 == 0) touch.Look((down ? "down" : "up") + i);
                    }

                    Assert.That(motor.Crouching, Is.EqualTo(down));
                    Assert.That(motor.IsGrounded, Is.True);
                }

                touch.Check("On the move");
            }
            finally
            {
                touch.Drop();
            }
        }

        private IEnumerator Hands(Carry carry, float tilt, float degrees, float turn = 0f)
        {
            Connect();
            return HeroRunway.Run(0f, false, (motor, rig) => Hands(motor, rig, carry, tilt, degrees, turn), maxFrames: 1000, model: HeroRunway.Kaya);
        }

        private IEnumerator Hands(PlayerMotor motor, CharacterRig rig, Carry carry, float tilt, float degrees, float turn)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            presenter.Crouching = () => motor.Crouching;
            Wire(combat, presenter);
            if (carry == Carry.Leather)
                foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot))) hero.GiveArmor(new ArmorPiece(ArmorCatalog.Find("vaqueiro"), slot), true);
            if (carry == Carry.Sword || carry == Carry.Shield || carry == Carry.Duel) hero.TakeUpArms();
            if (carry == Carry.BigBlade) hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.TwoHanded, 1)), true, true);
            if (carry == Carry.Bow) hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0)), true, true);
            var second = carry == Carry.TwoSwords ? SecondBlade.Attach(presenter) : null;
            if (second != null)
            {
                for (var i = 0; i < 10; i++) yield return null;
                var other = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2));
                hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 3)), true, true);
                hero.GiveWeapon(other, false, true);
                hero.Equip(other, true);
            }

            if (degrees != 0f) Ramp(motor.transform.parent, degrees);
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 36; i++) yield return null;
            var armed = carry == Carry.Sword || carry == Carry.Duel || carry == Carry.BigBlade || carry == Carry.TwoSwords;
            if (armed)
            {
                // The first press draws and strikes.
                PlayerInputReader.ScriptedAttackPress = true;
                for (var i = 0; i < 40; i++) yield return null;
                for (var i = 0; i < 200 && (combat.ClipRunning || presenter.Animator.ActionPlaying); i++) yield return null;
            }

            if (carry == Carry.Bow)
            {
                InputSystem.QueueStateEvent(_pad, new GamepadState { rightTrigger = 1f });
                for (var i = 0; i < 50; i++) yield return null;
            }

            var locked = carry == Carry.Locked || carry == Carry.Duel;
            EnemyBrain enemy = null;
            PlayerTargeting tracker = null;
            if (carry == Carry.Shield || locked)
            {
                if (locked) tracker = Oppose(motor, out enemy);
                InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.LeftShoulder));
                for (var i = 0; i < 3; i++) yield return null;
                if (locked)
                {
                    InputSystem.QueueStateEvent(_pad, default(GamepadState));
                    for (var i = 0; i < 20; i++) yield return null;
                    Assert.That(tracker.Target, Is.SameAs(enemy));
                }
                else for (var i = 0; i < 20; i++) yield return null;
            }

            // Nothing but the stance moves the arms: there is no reason for a jolt.
            var calm = !armed && carry != Carry.Shield && carry != Carry.Bow && carry != Carry.Struck;
            var animator = presenter.Animator;
            void Expect()
            {
                Assert.That(motor.Crouching && motor.IsGrounded, Is.True);
                Assert.That(animator.Armed, Is.EqualTo(armed), "The weapon is not in his hand.");
                // Left alone for a while he puts them away, and the second goes first (SecondBlade).
                var away = combat.ClipRunning && combat.CurrentClip == PlayerCombat.ClipAction.Sheathe;
                Assert.That(combat.Guarding && animator.ShieldInHand || second != null && (second.Reach >= 1f || away), Is.EqualTo(carry == Carry.Shield || second != null));
                Assert.That(combat.Aiming && animator.Aiming, Is.EqualTo(carry == Carry.Bow));
                if (locked) Assert.That(tracker.Target == enemy && animator.Tracking, Is.True, "He lost his target.");
                if (carry == Carry.Leather) Assert.That(new[] { "vaqueiro_perneira", "vaqueiro_luvas", "vaqueiro_gibao" }.All(id => kaya.Pieces.Contains(id) && kaya.Renderer(id).enabled), Is.True);
            }

            var touch = new HandsAndLegs(rig, kaya);
            try
            {
                Keys(Key.LeftCtrl);
                yield return null;
                Keys();
                for (var i = 0; i < 30; i++)
                {
                    yield return null;
                    touch.Follow(calm);
                    if (i % 2 == 0) touch.Look("down" + i);
                }

                Expect();
                var apart = float.MaxValue;
                for (var i = 0; i < 240; i++)
                {
                    // Once ahead of a step of each foot.
                    if (carry == Carry.Struck && i % 47 == 20) animator.Impacts.Hit(animator, motor.transform.forward, 60f, Element.None);
                    // Facing someone he goes round him: ahead, to one side, to the other and back.
                    var way = Quaternion.Euler(0f, 0f, locked ? new[] { 0f, -90f, 90f, 180f }[Mathf.Min(i / 50, 3)] : turn * i / 60f) * Vector2.up;
                    PlayerInputReader.ScriptedMove = i < 200 ? (Vector2)way * tilt : Vector2.zero;
                    yield return null;
                    touch.Follow(calm);
                    if (i % (carry == Carry.Struck ? 2 : tilt > 0f ? 4 : 10) == 0) touch.Look((i < 200 ? "go" : "halt") + i);
                    if (second != null) apart = Mathf.Min(apart, Apart(Edge(presenter), Edge(second)));
                    if (i == 100) Expect();
                }

                Expect();
                if (second != null) Debug.Log($"HANDS blades apart by {apart * 1000f:F0} mm");
                Keys(Key.LeftCtrl);
                yield return null;
                Keys();
                for (var i = 0; i < 30; i++)
                {
                    yield return null;
                    touch.Follow(calm);
                    if (i % 2 == 0) touch.Look("up" + i);
                }

                // On his feet the arms hang by the thighs and sway as he breathes: one whole breath.
                Assert.That(motor.Crouching, Is.False);
                if (carry == Carry.Nothing && tilt == 0f || carry == Carry.Leather)
                    for (var i = 0; i < 260; i++)
                    {
                        yield return null;
                        touch.Follow(calm);
                        if (i % 10 == 0) touch.Look("stand" + i);
                    }

                touch.Check($"{carry} tilt {tilt:F2} up {degrees:F0} turn {turn:F0}");
                if (second != null) Assert.That(apart, Is.GreaterThan(0.12f), "The two blades cross in front of him (m).");
            }
            finally
            {
                touch.Drop();
            }
        }

        private static (Vector3 hilt, Vector3 point) Edge(HeroPresenter presenter)
        {
            var blade = presenter.GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == "Arma equipada");
            return (blade.transform.position, blade.transform.TransformPoint(Vector3.forward * blade.sharedMesh.bounds.max.z));
        }

        private static (Vector3 hilt, Vector3 point) Edge(SecondBlade second) =>
            (second.Blade.position, second.Blade.TransformPoint(Vector3.forward * second.Blade.GetComponent<MeshFilter>().sharedMesh.bounds.max.z));

        private static float Apart((Vector3 hilt, Vector3 point) a, (Vector3 hilt, Vector3 point) b)
        {
            var nearest = float.MaxValue;
            for (var i = 0; i <= 20; i++)
            {
                var p = Vector3.Lerp(a.hilt, a.point, i / 20f);
                var along = b.point - b.hilt;
                nearest = Mathf.Min(nearest, Vector3.Distance(p, b.hilt + along * Mathf.Clamp01(Vector3.Dot(p - b.hilt, along) / along.sqrMagnitude)));
            }

            return nearest;
        }

        /// <summary>His hands and forearms, as skinned and gloved, against the legs and what he wears on them.</summary>
        private sealed class HandsAndLegs
        {
            private readonly CharacterRig _rig;
            private readonly KayaRig _kaya;
            private readonly GameObject _stand = new GameObject("Pernas medidas");
            private readonly MeshCollider _collider;
            private readonly Mesh _baked = new Mesh(), _solid = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            private readonly Dictionary<string, List<(int vertex, int side, bool hand, string bone)>> _arms = new Dictionary<string, List<(int, int, bool, string)>>();
            private readonly List<(Vector3 at, int side, bool hand, string bone)> _samples = new List<(Vector3, int, bool, string)>();
            private readonly int[] _legSkin;
            private readonly List<(string where, int side, bool hand, float deep, int points, string bone)> _seen = new List<(string, int, bool, float, int, string)>();
            private readonly Vector3[] _last = new Vector3[2], _speed = new Vector3[2];
            private readonly float[] _jerk = new float[2], _fast = new float[2], _jolt = new float[2];
            private readonly int[] _when = new int[2];
            private float _closest = float.MaxValue;
            private int _near;
            private readonly List<Vector3> _points = new List<Vector3>(), _more = new List<Vector3>();
            private SkinnedMeshRenderer _cloth;
            private int[] _legs;
            private int _frames, _body;

            public HandsAndLegs(CharacterRig rig, KayaRig kaya)
            {
                _rig = rig;
                _kaya = kaya;
                _collider = _stand.AddComponent<MeshCollider>();
                _collider.cookingOptions = MeshColliderCookingOptions.None;
                _collider.enabled = false;
                var skin = kaya.Renderer("corpo");
                var weights = skin.sharedMesh.boneWeights;
                var names = skin.bones.Select(b => b.name).ToArray();
                var leg = new bool[weights.Length];
                for (var i = 0; i < weights.Length; i++)
                {
                    // Bones come heaviest first.
                    var name = names[weights[i].boneIndex0];
                    leg[i] = name.Contains("Leg") || name.Contains("Knee");
                }

                var triangles = skin.sharedMesh.triangles;
                var kept = new List<int>();
                for (var t = 0; t < triangles.Length; t += 3)
                    if (leg[triangles[t]] && leg[triangles[t + 1]] && leg[triangles[t + 2]])
                        kept.AddRange(new[] { triangles[t], triangles[t + 1], triangles[t + 2] });
                _legSkin = kept.ToArray();
                Assert.That(ArmOf(skin, "corpo").Count(a => a.hand), Is.GreaterThan(500));
                Assert.That(_legSkin.Length, Is.GreaterThan(3000));
            }

            /// <summary>One in eight of the points that a piece has on the forearms and the hands.</summary>
            private List<(int vertex, int side, bool hand, string bone)> ArmOf(SkinnedMeshRenderer skin, string id)
            {
                if (_arms.TryGetValue(id, out var points)) return points;
                points = new List<(int, int, bool, string)>();
                var weights = skin.sharedMesh.boneWeights;
                var names = skin.bones.Select(b => b.name).ToArray();
                for (var i = 0; i < weights.Length; i += 8)
                {
                    var name = names[weights[i].boneIndex0];
                    var hand = name.Contains("Hand") || name.Contains("Wrist");
                    if (hand || name.Contains("ForeArm") || name.Contains("Elbow")) points.Add((i, name.StartsWith("Left") ? 0 : 1, hand, id == "corpo" ? name : id + ":" + name));
                }

                return _arms[id] = points;
            }

            private void Sample(SkinnedMeshRenderer skin, string id, List<Vector3> points)
            {
                var toWorld = skin.transform.localToWorldMatrix;
                foreach (var (vertex, side, hand, bone) in ArmOf(skin, id)) _samples.Add((toWorld.MultiplyPoint3x4(points[vertex]), side, hand, bone));
            }

            public void Drop()
            {
                Object.Destroy(_stand);
                Object.Destroy(_baked);
                Object.Destroy(_solid);
            }

            private void Bake(SkinnedMeshRenderer skin, List<Vector3> into)
            {
                skin.BakeMesh(_baked, true);
                _baked.GetVertices(into);
            }

            /// <summary>Every triangle twice, wound both ways: the second half answers from inside.</summary>
            private static int[] BothWays(IReadOnlyList<int> triangles, int first)
            {
                var both = new int[triangles.Count * 2];
                for (var t = 0; t < triangles.Count; t += 3)
                    for (var k = 0; k < 3; k++)
                    {
                        both[t + k] = triangles[t + k] + first;
                        both[triangles.Count + t + k] = triangles[t + 2 - k] + first;
                    }
                return both;
            }

            /// <summary>How the wrists travel, seen from the chest: a correction that jumps shows here.</summary>
            public void Follow(bool calm = false)
            {
                for (var k = 0; k < 2; k++)
                {
                    var wrist = k == 0 ? _rig.WristL : _rig.WristR;
                    var at = Quaternion.Inverse(_rig.transform.rotation) * (wrist.position - _rig.transform.position);
                    if (_frames > 0)
                    {
                        var speed = (at - _last[k]) / Time.deltaTime;
                        _fast[k] = Mathf.Max(_fast[k], speed.magnitude);
                        if (_frames > 1) _jerk[k] = Mathf.Max(_jerk[k], (speed - _speed[k]).magnitude);
                        if (_frames > 1 && calm && (speed - _speed[k]).magnitude > _jolt[k]) (_jolt[k], _when[k]) = ((speed - _speed[k]).magnitude, _frames);
                        _speed[k] = speed;
                    }

                    _last[k] = at;
                }

                _frames++;
            }

            public void Look(string where)
            {
                var skin = _kaya.Renderer("corpo");
                Bake(skin, _points);
                _samples.Clear();
                Sample(skin, "corpo", _points);
                // Everything in the space of the body's renderer; only the arms' points are needed in the world's.
                var toWorld = skin.transform.localToWorldMatrix;
                var toBody = skin.transform.worldToLocalMatrix;
                foreach (var id in _kaya.Pieces.Where(id => _kaya.Renderer(id).enabled && (id.EndsWith("_luvas") || id.EndsWith("_gibao"))))
                {
                    Bake(_kaya.Renderer(id), _more);
                    Sample(_kaya.Renderer(id), id, _more);
                }

                foreach (var id in _kaya.Pieces.Where(id => _kaya.Renderer(id).enabled && (id == KayaBody.Trousers || id.EndsWith("_perneira"))))
                {
                    skin = _kaya.Renderer(id);
                    if (_cloth != skin)
                    {
                        _cloth = skin;
                        _body = _points.Count;
                        var legs = BothWays(_legSkin, 0);
                        var cloth = BothWays(skin.sharedMesh.triangles, _body);
                        // Out, out, in, in.
                        _legs = legs.Take(legs.Length / 2).Concat(cloth.Take(cloth.Length / 2)).Concat(legs.Skip(legs.Length / 2)).Concat(cloth.Skip(cloth.Length / 2)).ToArray();
                        _solid.Clear();
                    }

                    Bake(skin, _more);
                    var there = toBody * skin.transform.localToWorldMatrix;
                    foreach (var p in _more) _points.Add(there.MultiplyPoint3x4(p));
                }

                _solid.SetVertices(_points);
                if (_solid.GetIndexCount(0) == 0) _solid.SetTriangles(_legs, 0);
                _stand.transform.SetPositionAndRotation(toWorld.GetPosition(), toWorld.rotation);
                _stand.transform.localScale = toWorld.lossyScale;
                // Solid only while it is measured, or it would push him about.
                _collider.enabled = true;
                _collider.sharedMesh = null;
                _collider.sharedMesh = _solid;
                Physics.SyncTransforms();

                var bones = new[] { (_rig.LegL.position, _rig.KneeL.position), (_rig.KneeL.position, _rig.AnkleL.position), (_rig.LegR.position, _rig.KneeR.position), (_rig.KneeR.position, _rig.AnkleR.position) };
                // The gauge itself: from inside each thigh the cloth is found all round, and from outside there is nothing.
                foreach (var k in new[] { 0, 2 })
                {
                    var (a, b) = bones[k];
                    var middle = (a + b) * 0.5f;
                    var side = Vector3.Cross(b - a, Vector3.up).normalized;
                    for (var turn = 0; turn < 4; turn++)
                    {
                        var away = Quaternion.AngleAxis(90f * turn, b - a) * side;
                        Assert.That(Inside(middle, away), Is.InRange(0.03f, 0.18f), "The gauge does not find the thigh from inside.");
                    }

                    side *= k == 0 ? Mathf.Sign(Vector3.Dot(side, a - bones[2].Item1)) : Mathf.Sign(Vector3.Dot(side, a - bones[0].Item1));
                    Assert.That(Inside(middle + side * 0.25f, side), Is.EqualTo(0f), "The gauge finds a thigh where there is none.");
                }

                var deep = new float[4];
                var count = new int[4];
                var bone = new string[4];
                foreach (var (p, side, hand, name) in _samples)
                {
                    var near = float.MaxValue;
                    var way = Vector3.zero;
                    foreach (var (a, b) in bones)
                    {
                        var on = a + (b - a) * Mathf.Clamp01(Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                        if ((p - on).magnitude >= near) continue;
                        near = (p - on).magnitude;
                        way = p - on;
                    }

                    if (near > 0.2f || near < 1e-4f) continue;
                    way /= near;
                    _near++;
                    if (_collider.Raycast(new Ray(p, -way), out var face, near) && face.triangleIndex < _legs.Length / 6) _closest = Mathf.Min(_closest, face.distance);
                    var tilt = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                    var depth = Inside(p, way);
                    if (depth <= 0f) continue;
                    for (var k = 0; k < 4; k++)
                    {
                        var other = Inside(p, (way + Quaternion.AngleAxis(90f * k, way) * tilt * 0.8f).normalized);
                        if (other > 0f) depth = Mathf.Min(depth, other);
                        else depth = 0f;
                    }

                    var slot = side * 2 + (hand ? 0 : 1);
                    if (depth > 0.002f) count[slot]++;
                    if (depth <= deep[slot]) continue;
                    deep[slot] = depth;
                    bone[slot] = name;
                }

                _collider.enabled = false;
                for (var slot = 0; slot < 4; slot++) _seen.Add((where, slot / 2, slot % 2 == 0, deep[slot] * 1000f, count[slot], bone[slot]));
            }

            /// <summary>How far that way to the cloth over the point, or nothing if the cloth there faces it.</summary>
            private float Inside(Vector3 p, Vector3 way)
            {
                if (!_collider.Raycast(new Ray(p, way), out var hit, 0.25f)) return 0f;
                if (hit.triangleIndex >= _legs.Length / 6) return hit.distance;
                // Leather has a lining that faces the leg: right behind it is the side the world sees.
                var past = hit.distance + 0.0002f;
                return _collider.Raycast(new Ray(p + way * past, way), out hit, 0.012f) && hit.triangleIndex >= _legs.Length / 6 ? past + hit.distance : 0f;
            }

            public void Check(string what)
            {
                var worst = 0f;
                foreach (var side in new[] { 0, 1 })
                    foreach (var hand in new[] { true, false })
                    {
                        var all = _seen.Where(s => s.side == side && s.hand == hand).ToArray();
                        var bad = all.Where(s => s.deep > 2f).OrderByDescending(s => s.deep).ToArray();
                        worst = Mathf.Max(worst, all.Max(s => s.deep));
                        Debug.Log($"HANDS {what} | {(side == 0 ? "left" : "right")} {(hand ? "hand" : "forearm")}: inside in {bad.Length} of {all.Length}, deepest {all.Max(s => s.deep):F1} mm; " +
                            string.Join(" ", bad.Take(12).Select(s => $"{s.where}={s.deep:F0}mm/{s.points}@{s.bone}")));
                    }

                Debug.Log($"HANDS {what} | wrists: left up to {_fast[0]:F2} m/s, {_jerk[0]:F2} m/s in a frame; right {_fast[1]:F2}, {_jerk[1]:F2}; " +
                    $"nearest {(_near > 0 ? (_closest * 1000f).ToString("F0") : "over 200")} mm in {_seen.Count / 4} looks; jolts {_jolt[0]:F2} at {_when[0]}, {_jolt[1]:F2} at {_when[1]}");
                Assert.That(worst, Is.LessThan(3f), "A hand goes through a leg (mm).");
                Assert.That(Mathf.Max(_jolt[0], _jolt[1]), Is.LessThan(2.5f), "The arms jolt (m/s from one frame to the next).");
            }
        }
    }
}
