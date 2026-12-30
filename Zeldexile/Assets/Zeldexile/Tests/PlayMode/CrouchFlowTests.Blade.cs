using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
    /// <summary>The way of the blades in and out of the sheath, crouched and on his feet: in at its mouth, never through him.</summary>
    public sealed partial class CrouchFlowTests
    {
        /// <summary>The second hero: a shorter arm, wider hips, the same clips.</summary>
        private const string Anahi = "anahi";

        [UnityTest] public IEnumerator BladeStaysOutOfAnahiWaiting() => Sheathe(Blade.Sword, 0f, 0, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiStanding() => Sheathe(Blade.Sword, 0f, 0, standing: true, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiWithBothHands() => Sheathe(Blade.BigBlade, 0f, 0, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiStandingWithBothHands() => Sheathe(Blade.BigBlade, 0f, 0, standing: true, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiWithTwoSwords() => Sheathe(Blade.TwoSwords, 0f, 0, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiStandingWithTwoSwords() => Sheathe(Blade.TwoSwords, 0f, 0, standing: true, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiWithASpear() => Sheathe(Blade.Spear, 0f, 0, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiStandingWithASpear() => Sheathe(Blade.Spear, 0f, 0, standing: true, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiWithAnAxe() => Sheathe(Blade.Axe, 0f, 0, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiStandingWithAnAxe() => Sheathe(Blade.Axe, 0f, 0, standing: true, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiBehindTheShield() => Sheathe(Blade.WithShield, 0f, 0, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiStandingBehindTheShield() => Sheathe(Blade.WithShield, 0f, 0, standing: true, model: Anahi);
        [UnityTest] public IEnumerator BladeStaysOutOfAnahiStalking() => Sheathe(Blade.Sword, 1f, 0, model: Anahi);
        [UnityTest] public IEnumerator SwordsHangOutsideAnahisThighs() => Hang(Anahi);

        private enum Blade { Sword, WithShield, BigBlade, Spear, TwoSwords, Leather, Stick, Axe }

        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyWaiting() => Sheathe(Blade.Sword, 0f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyBehindTheShield() => Sheathe(Blade.WithShield, 0f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStandingBehindTheShield() => Sheathe(Blade.WithShield, 0f, 0, standing: true);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyWithBothHands() => Sheathe(Blade.BigBlade, 0f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyWithASpear() => Sheathe(Blade.Spear, 0f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyWithTwoSwords() => Sheathe(Blade.TwoSwords, 0f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyWithAnAxe() => Sheathe(Blade.Axe, 0f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStandingWithAnAxe() => Sheathe(Blade.Axe, 0f, 0, standing: true);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyInLeather() => Sheathe(Blade.Leather, 0f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyAfterAHeavyBlow() => Sheathe(Blade.WithShield, 0f, 0, heavy: true);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyCreeping() => Sheathe(Blade.Sword, 0.44f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStalking() => Sheathe(Blade.Sword, 1f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStalkingOnTheOtherFoot() => Sheathe(Blade.WithShield, 1f, 14);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStanding() => Sheathe(Blade.Sword, 0f, 0, standing: true);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyWithAStick() => Sheathe(Blade.Stick, 0f, 0);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStandingWithAStick() => Sheathe(Blade.Stick, 0f, 0, standing: true);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStandingWithASpear() => Sheathe(Blade.Spear, 0f, 0, standing: true);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStandingWithBothHands() => Sheathe(Blade.BigBlade, 0f, 0, standing: true);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyStandingWithTwoSwords() => Sheathe(Blade.TwoSwords, 0f, 0, standing: true);

        private string _who;

        /// <summary>On a fast screen and on a slow one the arms go the same way.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator BladeStaysOutOfTheBodyWithTwoSwordsOnAFastScreen() => Sheathe(Blade.TwoSwords, 0f, 0, fps: 144);
        [UnityTest] public IEnumerator BladeStaysOutOfTheBodyWithTwoSwordsOnASlowScreen() => Sheathe(Blade.TwoSwords, 0f, 0, fps: 30);

        private int _fps = 60;

        private IEnumerator Sheathe(Blade carry, float tilt, int late, bool heavy = false, bool standing = false, string model = HeroRunway.Kaya, int fps = 60)
        {
            _fps = fps;
            Connect();
            _who = model;
            return HeroRunway.Run(0f, false, (motor, rig) => Sheathe(motor, rig, carry, tilt, late, heavy, standing), maxFrames: 1400 * Mathf.Max(60, fps) / 60, model: model);
        }

        private IEnumerator Sheathe(PlayerMotor motor, CharacterRig rig, Blade carry, float tilt, int late, bool heavy, bool standing)
        {
            var hero = motor.Character;
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            presenter.Crouching = () => motor.Crouching;
            Wire(combat, presenter);
            var kaya = rig.GetComponent<KayaRig>();
            // On his feet the hand that sheathes passes behind the board: that sword always has the shield with it.
            if (carry == Blade.WithShield || carry == Blade.Sword && standing) hero.TakeUpArms();
            var kind = carry is Blade.BigBlade or Blade.Axe ? WeaponClass.TwoHanded : carry == Blade.Spear ? WeaponClass.Spear : WeaponClass.OneHanded;
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(kind, carry == Blade.Stick ? 0 : kind == WeaponClass.Spear || carry == Blade.Axe ? 1 : 2)), true, true);
            Assert.That(hero.Weapon.Definition.IsWood, carry == Blade.Stick ? Is.True : carry is Blade.Spear or Blade.Axe ? Is.Not.Null : Is.False);
            if (carry == Blade.Leather)
                foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot))) hero.GiveArmor(new ArmorPiece(ArmorCatalog.Find("vaqueiro"), slot), true);
            SecondBlade second = null;
            if (carry == Blade.TwoSwords)
            {
                second = SecondBlade.Attach(presenter);
                for (var i = 0; i < 10; i++) yield return null;
                var other = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
                hero.GiveWeapon(other, false, true);
                hero.Equip(other, true);
            }

            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 30; i++) yield return null;
            if (!standing)
            {
                Keys(Key.LeftCtrl);
                yield return null;
                Keys();
                for (var i = 0; i < 45; i++) yield return null;
            }

            Time.captureFramerate = _fps;
            var name = $"{(_fps == 60 ? "" : _fps + "fps-")}{_who} {carry}-{tilt:F2}-{late}{(heavy ? "-heavy" : "")}{(standing ? "-standing" : "")}".Replace(',', '.');
            var many = Mathf.Max(60, _fps) / 60f;
            var touch = new BladeAndBody(rig, kaya, presenter, second, name);
            try
            {
                for (var round = 0; round < (tilt > 0f ? 3 : 1); round++)
                {
                    // The press draws and strikes; the blow ends before anything else is asked.
                    PlayerInputReader.ScriptedAttackPress = true;
                    for (var i = 0; i < 300 * many && (i < 3 || combat.ClipRunning || presenter.Animator.ActionPlaying); i++)
                    {
                        yield return null;
                        if (combat.CurrentClip == PlayerCombat.ClipAction.Draw || second != null && second.OnTheWay) touch.Look("draw" + round, combat);
                        else if (i % 2 == 0) touch.Blow("blow" + round, i);
                    }

                    if (heavy)
                    {
                        PlayerInputReader.ScriptedHeavyPress = true;
                        for (var i = 0; i < 300 * many && (i < 3 || combat.ClipRunning || presenter.Animator.ActionPlaying); i++)
                        {
                            yield return null;
                            if (i % 2 == 0) touch.Blow("heavy" + round, i);
                        }
                    }

                    Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Drawn));
                    if (second != null) Assert.That(second.Reach, Is.EqualTo(1f), "The second blade is not in his hand.");
                    PlayerInputReader.ScriptedMove = Vector2.up * tilt;
                    // The runway is short: there and back, each time from another point of the step.
                    if (round % 2 == 1) PlayerInputReader.ScriptedMove *= -1f;
                    for (var i = 0; i < (tilt > 0f ? 34 + late + round * 9 : heavy ? 0 : _fps / 2); i++) yield return null;
                    PlayerInputReader.ScriptedSheathePress = true;
                    var began = false;
                    for (var i = 0; i < 160 * many; i++)
                    {
                        yield return null;
                        if (combat.CurrentClip != PlayerCombat.ClipAction.Sheathe)
                        {
                            if (began) break;
                            continue;
                        }

                        began = true;
                        touch.Look("sheathe" + round, combat);
                    }

                    Assert.That(began, Is.True, "He did not put the weapon away.");
                    Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Sheathed));
                    if (second != null) Assert.That(second.Reach, Is.EqualTo(0f), "The second blade is not in its scabbard.");
                    Assert.That(motor.Crouching, Is.EqualTo(!standing));
                    PlayerInputReader.ScriptedMove = Vector2.zero;
                    for (var i = 0; i < 12; i++) yield return null;
                }

                touch.Check();
            }
            finally
            {
                touch.Drop();
            }
        }

        /// <summary>Put away, both swords and their sheaths hang clear of him: still, walking, running and crouched, where the thighs come up to the hilts.</summary>
        [UnityTest] public IEnumerator SwordsHangOutsideTheThighs() => Hang(HeroRunway.Kaya);

        private IEnumerator Hang(string model)
        {
            Connect();
            _who = model;
            return HeroRunway.Run(0f, false, Hang, maxFrames: 1400, model: model);
        }

        private IEnumerator Hang(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var presenter = motor.GetComponent<HeroPresenter>();
            presenter.Crouching = () => motor.Crouching;
            Wire(motor.GetComponent<PlayerCombat>(), presenter);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            var second = SecondBlade.Attach(presenter);
            for (var i = 0; i < 10; i++) yield return null;
            var other = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
            hero.GiveWeapon(other, false, true);
            hero.Equip(other, true);
            var touch = new BladeAndBody(rig, rig.GetComponent<KayaRig>(), presenter, second, _who + " Hanging");
            try
            {
                foreach (var (what, move, sprint, frames) in new[]
                {
                    ("still", Vector2.zero, false, 70), ("walking", Vector2.up * 0.5f, false, 100), ("back", Vector2.down * 0.5f, false, 80), ("running", Vector2.up, true, 100),
                    ("stopping", Vector2.zero, false, 50), ("crouched", Vector2.zero, false, 80), ("creeping", Vector2.down, false, 140)
                })
                {
                    if (what == "crouched")
                    {
                        Keys(Key.LeftCtrl);
                        yield return null;
                        Keys();
                    }

                    (PlayerInputReader.ScriptedMove, PlayerInputReader.ScriptedSprint) = (move, sprint);
                    for (var i = 0; i < frames; i++)
                    {
                        yield return null;
                        if (i > 20 && i % 3 == 0) touch.Hanging(what, i);
                    }

                    Assert.That(motor.Crouching, Is.EqualTo(what == "crouched" || what == "creeping"));
                }

                touch.Check();
            }
            finally
            {
                PlayerInputReader.ScriptedSprint = false;
                touch.Drop();
            }
        }

        [UnityTest] public IEnumerator SwordDoesNotLeapWhenAJumpCutsTheDraw() => CutShort((true, 0.03f), (true, 0.1f), (true, 0.2f), (true, 0.29f));
        [UnityTest] public IEnumerator SwordDoesNotLeapWhenAJumpCutsTheSheathe() => CutShort((false, -0.68f), (false, -0.3f), (false, -0.15f), (false, -0.05f));

        /// <summary>The bow sends the sword home in the middle of a clip and ends it: the sheath has nobody at it, and hangs still.</summary>
        [UnityTest] public IEnumerator SheathHangsStillWhenTheBowCutsIn()
        {
            Connect();
            return HeroRunway.Run(0f, false, (motor, rig) => BowCutsIn(motor), maxFrames: 3000, model: HeroRunway.Kaya);
        }

        private IEnumerator BowCutsIn(PlayerMotor motor)
        {
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            Wire(combat, presenter);
            motor.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.TwoHanded, 2)), true, true);
            motor.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0)), true, true);
            for (var i = 0; i < 30; i++) yield return null;
            var sheath = presenter.Scabbard.transform;
            var hips = sheath.parent.parent;
            var rest = hips.InverseTransformPoint(sheath.position);
            var told = new List<string>();
            try
            {
                foreach (var (draw, off) in new[] { (true, -0.5f), (true, -0.25f), (false, -0.9f), (false, -0.6f) })
                {
                    if (draw) PlayerInputReader.ScriptedAttackPress = true;
                    else
                    {
                        PlayerInputReader.ScriptedAttackPress = true;
                        for (var i = 0; i < 300 && (i < 3 || combat.ClipRunning || presenter.Animator.ActionPlaying); i++) yield return null;
                        PlayerInputReader.ScriptedSheathePress = true;
                    }

                    var clip = draw ? PlayerCombat.ClipAction.Draw : PlayerCombat.ClipAction.Sheathe;
                    var at = (draw ? presenter.DrawGrab : presenter.SheatheRelease) + off;
                    for (var i = 0; i < 160 && !(combat.CurrentClip == clip && Time.time - combat.ClipStart >= at); i++) yield return null;
                    Assert.That(combat.CurrentClip, Is.EqualTo(clip));
                    InputSystem.QueueStateEvent(_pad, new GamepadState { rightTrigger = 1f });
                    for (var i = 0; i < 40 && !combat.Aiming; i++) yield return null;
                    Assert.That(combat.Aiming, Is.True, "The bow did not cut into the clip.");
                    yield return null;
                    Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.None), "He aims with the arms at the sheath.");
                    float step = 0f, off2 = 0f;
                    var last = hips.InverseTransformPoint(sheath.position);
                    for (var i = 0; i < 80; i++)
                    {
                        yield return null;
                        var now = hips.InverseTransformPoint(sheath.position);
                        step = Mathf.Max(step, hips.TransformVector(now - last).magnitude);
                        if (i > 24) off2 = Mathf.Max(off2, hips.TransformVector(now - rest).magnitude);
                        last = now;
                    }

                    told.Add($"{clip} {off:F2}: {step * 1000f:F0} mm in a frame, {off2 * 1000f:F0} mm off its place after");
                    Assert.That(step < 0.03f && off2 < 0.03f, Is.True, "The sheath goes about by itself: " + told[told.Count - 1]);
                    InputSystem.QueueStateEvent(_pad, default(GamepadState));
                    for (var i = 0; i < 60 || combat.ClipRunning; i++) yield return null;
                    if (combat.Sword == PlayerCombat.SwordState.Sheathed) continue;
                    PlayerInputReader.ScriptedSheathePress = true;
                    for (var i = 0; i < 150; i++) yield return null;
                }
            }
            finally
            {
                InputSystem.QueueStateEvent(_pad, default(GamepadState));
            }

            Debug.Log("BLADE and the bow: " + string.Join("; ", told));
        }

        private IEnumerator CutShort(params (bool draw, float off)[] cuts)
        {
            Connect();
            return HeroRunway.Run(0f, false, (motor, rig) => CutShort(motor, cuts), maxFrames: 3000, model: HeroRunway.Kaya);
        }

        private IEnumerator CutShort(PlayerMotor motor, (bool draw, float off)[] cuts)
        {
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            Wire(combat, presenter);
            motor.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            for (var i = 0; i < 30; i++) yield return null;
            var told = new List<string>();
            var worst = 0f;
            try
            {
                foreach (var (draw, off) in cuts)
                {
                    if (!draw && combat.Sword == PlayerCombat.SwordState.Sheathed)
                    {
                        PlayerInputReader.ScriptedAttackPress = true;
                        for (var i = 0; i < 300 && (i < 3 || combat.ClipRunning || presenter.Animator.ActionPlaying); i++) yield return null;
                    }

                    if (draw) PlayerInputReader.ScriptedAttackPress = true;
                    else PlayerInputReader.ScriptedSheathePress = true;
                    var clip = draw ? PlayerCombat.ClipAction.Draw : PlayerCombat.ClipAction.Sheathe;
                    var at = (draw ? presenter.DrawGrab : presenter.SheatheRelease) + off;
                    for (var i = 0; i < 120 && !(combat.CurrentClip == clip && Time.time - combat.ClipStart >= at); i++) yield return null;
                    Assert.That(combat.CurrentClip, Is.EqualTo(clip));
                    var blade = presenter.EquippedMesh.transform;
                    // As his chest sees it: the leap turns all of him.
                    Quaternion Way() => Quaternion.Inverse(motor.transform.rotation) * blade.rotation;
                    var last = Way();
                    var before = 0f;
                    for (var i = 0; i < 4; i++)
                    {
                        yield return null;
                        (before, last) = (Mathf.Max(before, Quaternion.Angle(last, Way())), Way());
                    }

                    PlayerInputReader.ScriptedJump = true;
                    var most = 0f;
                    for (var i = 0; i < 16; i++)
                    {
                        yield return null;
                        if (i == 1) PlayerInputReader.ScriptedJump = false;
                        (most, last) = (Mathf.Max(most, Quaternion.Angle(last, Way())), Way());
                    }

                    told.Add($"{clip} {off:F2}: {most:F0} ({before:F0} before)");
                    worst = Mathf.Max(worst, most);
                    Assert.That(combat.CurrentClip, Is.Not.EqualTo(clip), "The jump did not cut the clip.");
                    for (var i = 0; i < 90 || combat.ClipRunning; i++) yield return null;
                    if (combat.Sword == PlayerCombat.SwordState.Sheathed) continue;
                    PlayerInputReader.ScriptedSheathePress = draw;
                    for (var i = 0; i < 130 && draw; i++) yield return null;
                }
            }
            finally
            {
                PlayerInputReader.ScriptedJump = false;
            }

            Debug.Log("BLADE cut short, degrees in a frame: " + string.Join("; ", told));
            Assert.That(worst, Is.LessThan(28f), "The sword leaps when a jump cuts its way short: " + string.Join("; ", told));
        }

        /// <summary>The visible part of the blades, against the whole body as skinned and dressed.</summary>
        private sealed class BladeAndBody
        {
            private readonly CharacterRig _rig;
            private readonly KayaRig _kaya;
            private readonly HeroPresenter _presenter;
            private readonly SecondBlade _second;
            private readonly string _name;
            private readonly GameObject _stand = new GameObject("Corpo medido");
            private readonly MeshCollider _collider;
            private readonly Mesh _baked = new Mesh(), _solid = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            private readonly List<Vector3> _points = new List<Vector3>(), _more = new List<Vector3>();
            private readonly Dictionary<Mesh, List<Vector3>> _outline = new Dictionary<Mesh, List<Vector3>>();
            private readonly List<(string where, string blade, string part, float deep, int points)> _seen = new List<(string, string, string, float, int)>();
            private readonly Vector3[] _ways;
            private int[] _faces;
            private string[] _partOf;
            private int _looks, _frame;
            private (float deep, string at) _dirt, _strap;
            private readonly List<string> _cuts = new List<string>(), _boards = new List<string>();
            private Quaternion[] _ways0;
            private (float deg, string at) _turned;
            private Transform _board;
            private const float Brush = 0.008f;
            /// <summary>An arm across the belly lies on it, and flesh gives.</summary>
            private const float Soft = 0.012f;
            /// <summary>Running, a hand may brush the hilt that hangs beside it as it swings past. That is not a thigh.</summary>
            private const float HandBrush = 0.015f;
            private bool _hanging;

            public BladeAndBody(CharacterRig rig, KayaRig kaya, HeroPresenter presenter, SecondBlade second, string name)
            {
                (_rig, _kaya, _presenter, _second, _name) = (rig, kaya, presenter, second, name);
                _collider = _stand.AddComponent<MeshCollider>();
                _collider.cookingOptions = MeshColliderCookingOptions.None;
                _collider.enabled = false;
                // Evenly round a ball.
                _ways = new Vector3[14];
                for (var i = 0; i < _ways.Length; i++)
                {
                    var y = 1f - (i + 0.5f) * 2f / _ways.Length;
                    var r = Mathf.Sqrt(1f - y * y);
                    _ways[i] = new Vector3(Mathf.Cos(i * 2.39996f) * r, y, Mathf.Sin(i * 2.39996f) * r);
                }
            }

            public void Drop()
            {
                Object.Destroy(_stand);
                Object.Destroy(_arm);
                foreach (var limb in new[] { _left, _right }) if (limb.Others != null) Object.Destroy(limb.Others);
                Object.Destroy(_baked);
                Object.Destroy(_solid);
            }

            private List<Vector3> Outline(Mesh mesh)
            {
                if (_outline.TryGetValue(mesh, out var points)) return points;
                points = new List<Vector3>();
                var known = new HashSet<Vector3Int>();
                var v = mesh.vertices;
                var t = mesh.triangles;
                for (var i = 0; i < t.Length; i++)
                {
                    Vector3 a = v[t[i]], b = v[t[i % 3 == 2 ? i - 2 : i + 1]];
                    var steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.01f));
                    for (var s = 0; s <= steps; s++)
                    {
                        var p = Vector3.Lerp(a, b, s / (float)steps);
                        if (known.Add(Vector3Int.RoundToInt(p / 0.012f))) points.Add(p);
                    }
                }

                return _outline[mesh] = points;
            }

            private void Take(SkinnedMeshRenderer skin, Matrix4x4 toBody, List<int> faces, List<string> partOf)
            {
                skin.BakeMesh(_baked, true);
                _baked.GetVertices(_more);
                var first = _points.Count;
                var there = toBody * skin.transform.localToWorldMatrix;
                foreach (var p in _more) _points.Add(there.MultiplyPoint3x4(p));
                if (faces == null) return;
                var names = skin.bones.Select(b => b.name).ToArray();
                var weights = skin.sharedMesh.boneWeights;
                var t = skin.sharedMesh.triangles;
                for (var i = 0; i < t.Length; i += 3)
                {
                    faces.Add(t[i] + first);
                    faces.Add(t[i + 1] + first);
                    faces.Add(t[i + 2] + first);
                    partOf.Add(names[weights[t[i]].boneIndex0]);
                }
            }

            public void Look(string where, PlayerCombat combat)
            {
                // The left hand may still be at it when the first blow starts.
                var struck = combat.CurrentClip is PlayerCombat.ClipAction.Attack1 or PlayerCombat.ClipAction.None;
                var draw = struck || combat.CurrentClip == PlayerCombat.ClipAction.Draw;
                if (!struck) _began = combat.ClipStart;
                var since = Time.time - _began - (draw ? _presenter.DrawGrab : _presenter.SheatheRelease);
                // The second blade is put away before the clip begins.
                if (since < (draw ? -0.3f : _second != null ? -1.95f : -0.98f) || since > (draw ? _second != null ? 2f : 0.8f : 0.36f)) return;
                _looks++;
                if (!struck) Follow(where, Time.time - _began);
                var first = _presenter.GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == "Arma equipada");
                var second = _second != null ? _second.Blade.GetComponent<MeshFilter>() : null;
                bool one = !struck && combat.SwordInHand && Near(first),
                    // Back in its scabbard it hangs as the belt has it.
                    two = second != null && _second.Reach > 0f && Vector3.Distance(second.transform.position, _second.Scabbard.position) > 0.03f && Near(second);
                var time = Time.time - _began;
                Dirt(where, time);
                Pose();
                Straps(where, "first", _presenter.Scabbard.transform, time);
                if (_second != null) Straps(where, "second", _second.Scabbard, time);
                if (one) Measure(where, "first", first, time);
                if (two) Measure(where, "second", second, time);
                _collider.enabled = false;
                if (_second != null) LeftHand(where, time);
            }

            /// <summary>The second blade never moves without the hand on its hilt, and the arm that brings it does not go through him.</summary>
            private void LeftHand(string where, float time)
            {
                var at = $"{where}@{time.ToString("F2", CultureInfo.InvariantCulture)}";
                var palm = _rig.WristL.TransformPoint(_rig.HoldL.Value.position);
                var hilt = _second.Blade.position;
                var away = Vector3.Distance(hilt, _second.Scabbard.position);
                if (away > 0.012f && !_second.InFist) _alone.Add($"{at} {away * 100f:F0} cm");
                if (_second.InFist)
                {
                    if (!_wasInFist) _met = Mathf.Max(_met, Vector3.Distance(palm, hilt));
                    if (Vector3.Distance(palm, hilt) is var slip && slip > _slip.far) _slip = (slip, at);
                    // The hilt lies in the fist as a hand holds it.
                    var axis = _rig.WristL.rotation * (_rig.HoldL.Value.rotation * Vector3.up);
                    if (Vector3.Angle(axis, _second.Blade.forward) is var bent && bent > _bent.deg) _bent = (bent, at);
                }

                _wasInFist = _second.InFist;
                var body = _rig.transform;
                var seen = body.InverseTransformPoint(palm);
                // A blow swings that arm as it likes.
                if (_palmFrame == Time.frameCount - 1 && _presenter.Combat.CurrentClip != PlayerCombat.ClipAction.Attack1 && body.TransformVector(seen - _palm).magnitude * Mathf.Min(1f, Time.captureFramerate / 60f) is var step && step > _step.far) _step = (step, at);
                (_palm, _palmFrame) = (seen, Time.frameCount);

                // Until the clip begins only the trunk turns to the other hip: the feet stay on the ground.
                if (where.StartsWith("sheathe") && time < 0f)
                {
                    var feet = new[] { _rig.AnkleL, _rig.AnkleR };
                    _stood ??= feet.Select(f => (f.position, f.rotation)).ToArray();
                    for (var i = 0; i < 2; i++)
                    {
                        _feet.far = Mathf.Max(_feet.far, Vector3.Distance(feet[i].position, _stood[i].position));
                        _feet.deg = Mathf.Max(_feet.deg, Quaternion.Angle(feet[i].rotation, _stood[i].rotation));
                    }
                }

                // The first blade is in the other fist all this while.
                if (_presenter.Combat.SwordInHand)
                {
                    var one = Edge(_presenter);
                    if (Apart(one, (_rig.ElbowL.position, palm)) is var by && by < _close.arm) (_close.arm, _close.armAt) = (by, at);
                    if (_second.InFist && (_second.Reach < 1f || time < 0f || !where.StartsWith("draw")) && Apart(one, Edge(_second)) is var between && between < _close.blade) (_close.blade, _close.bladeAt) = (between, at);
                }

                Press(_left, "Left", at);
                Press(_right, "Right", at);
            }

            /// <summary>One arm, and all of him that is not that arm.</summary>
            private sealed class Limb
            {
                public Mesh Others;
                public List<string> Parts;
                public int[] Mine;
                public readonly List<(string at, string part, float deep, int points)> Pressed = new List<(string, string, float, int)>();
            }

            private readonly Limb _left = new Limb(), _right = new Limb(), _bare = new Limb();

            /// <summary>How deep the forearm and the hand are in the rest of him.</summary>
            private void Press(Limb limb, string side, string at)
            {
                Without(limb, side);
                var found = new Dictionary<string, (float deep, int points)>();
                foreach (var v in limb.Mine)
                {
                    var least = Deep(_limb, limb.Parts, _arm.transform.TransformPoint(_points[v]), out var part);
                    if (least <= 0f) continue;
                    found.TryGetValue(part, out var so);
                    found[part] = (Mathf.Max(so.deep, least), so.points + 1);
                }

                foreach (var f in found) limb.Pressed.Add((at, f.Key, f.Value.deep, f.Value.points));
                _limb.enabled = false;
            }

            /// <summary>Puts him before the rays as he stands, less the arm of this side, or of both.</summary>
            private void Without(Limb limb, params string[] sides)
            {
                if (_limb == null)
                {
                    _limb = _arm.AddComponent<MeshCollider>();
                    _limb.cookingOptions = MeshColliderCookingOptions.None;
                }

                if (limb.Others == null)
                {
                    var half = _partOf.Length;
                    var faces = new List<int>();
                    limb.Parts = new List<string>();
                    for (var turned = 0; turned < 2; turned++)
                        for (var i = 0; i < half; i++)
                        {
                            if (sides.Any(side => new[] { "Hand", "ForeArm", "Arm", "Shoulder", "Elbow", "Wrist" }.Any(p => _partOf[i].StartsWith(side + p)))) continue;
                            for (var k = 0; k < 3; k++) faces.Add(_faces[(turned * half + i) * 3 + k]);
                            if (turned == 0) limb.Parts.Add(_partOf[i]);
                        }

                    var mine = new HashSet<int>();
                    for (var i = 0; i < half; i++)
                        if (sides.Any(side => _partOf[i].StartsWith(side + "Hand") || _partOf[i].StartsWith(side + "ForeArm")))
                            for (var k = 0; k < 3; k++) mine.Add(_faces[i * 3 + k]);
                    limb.Mine = mine.Where((_, i) => i % 3 == 0).ToArray();
                    limb.Others = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    limb.Others.SetVertices(_points);
                    limb.Others.SetTriangles(faces, 0);
                }

                limb.Others.SetVertices(_points);
                _arm.transform.SetPositionAndRotation(_stand.transform.position, _stand.transform.rotation);
                _arm.transform.localScale = _stand.transform.localScale;
                _limb.enabled = true;
                _limb.sharedMesh = null;
                _limb.sharedMesh = limb.Others;
                Physics.SyncTransforms();
            }

            private readonly GameObject _arm = new GameObject("Corpo sem o braço");
            private MeshCollider _limb;
            private bool _wasInFist;
            private float _began;
            private (Vector3 position, Quaternion rotation)[] _stood;
            private (float far, float deg) _feet;
            private (float arm, string armAt, float blade, string bladeAt) _close = (9f, "", 9f, "");
            private float _met;
            private Vector3 _palm;
            private int _palmFrame = -10;
            private (float far, string at) _slip, _step;
            private (float deg, string at) _bent;
            private readonly List<string> _alone = new List<string>();

            /// <summary>The point of the sheath in the ground, in metres.</summary>
            private void Dirt(string where, float time)
            {
                var sheath = _presenter.Scabbard.transform;
                var tip = sheath.TransformPoint(0f, 0f, _presenter.Scabbard.sharedMesh.bounds.max.z);
                if (!Physics.Raycast(tip + Vector3.up, Vector3.down, out var ground, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
                if (1f - ground.distance > _dirt.deep) _dirt = (1f - ground.distance, $"{where}@{time:F2}");
            }

            /// <summary>How deep in the trousers the face of a strap is that should lie over them, below the waistband.</summary>
            private void Straps(string where, string side, Transform sheath, float time)
            {
                // On the back it hangs from no belt.
                if (side == "first" && _presenter.Slung) return;
                var mesh = sheath.GetComponentsInChildren<MeshFilter>().Single(m => m.name.StartsWith("Suspensão"));
                var points = mesh.sharedMesh.vertices;
                var holds = mesh.sharedMesh.uv2;
                var bare = false;
                for (var i = 0; i < points.Length; i++)
                {
                    if (holds[i].x <= 0.02f || holds[i].x > 0.95f || holds[i].y < 0.001f) continue;
                    var deep = Depth(mesh.transform.TransformPoint(points[i]), out var part);
                    // The arm that comes to the hilt passes over them.
                    if (deep <= _strap.deep || part.Contains("Arm") || part.Contains("Hand") || part.Contains("Wrist")) continue;
                    // Under a forearm that lies on the thigh a strap is all round in him, however well it lies on the cloth: without the arms it is measured again.
                    if (!bare) Without(_bare, "Left", "Right");
                    bare = true;
                    var alone = Deep(_limb, _bare.Parts, mesh.transform.TransformPoint(points[i]), out part);
                    if (alone > _strap.deep) _strap = (alone, $"{side} {part} {where}@{time:F2}");
                }

                if (bare) _limb.enabled = false;
            }

            /// <summary>The empty sheaths while he strikes and the thigh comes up under their straps.</summary>
            public void Blow(string where, float frame)
            {
                Pose();
                Straps(where, "first", _presenter.Scabbard.transform, frame);
                if (_second != null && _second.Scabbard != null) Straps(where, "second", _second.Scabbard, frame);
                _collider.enabled = false;
            }

            /// <summary>The weapons in their sheaths, whole, with their hilts.</summary>
            public void Hanging(string where, float frame)
            {
                _looks++;
                _hanging = true;
                Pose();
                Measure(where, "first", _presenter.EquippedMesh, frame, false);
                if (_second != null) Measure(where, "second", _second.Blade.GetComponent<MeshFilter>(), frame, false);
                Measure(where, "first sheath", _presenter.Scabbard, frame, false);
                if (_second != null) Measure(where, "second sheath", _second.Scabbard.GetComponent<MeshFilter>(), frame, false);
                Straps(where, "first", _presenter.Scabbard.transform, frame);
                if (_second != null) Straps(where, "second", _second.Scabbard, frame);
                _collider.enabled = false;
            }

            /// <summary>The body as it stands in this frame, for the rays.</summary>
            private void Pose()
            {
                var skin = _kaya.Renderer("corpo");
                var toBody = skin.transform.worldToLocalMatrix;
                var toWorld = skin.transform.localToWorldMatrix;
                _points.Clear();
                var faces = _faces == null ? new List<int>() : null;
                var partOf = _faces == null ? new List<string>() : null;
                foreach (var id in _kaya.Pieces.Where(id => id == "corpo" || _kaya.Renderer(id).enabled && (id == KayaBody.Trousers || id.EndsWith("_perneira"))))
                    Take(_kaya.Renderer(id), toBody, faces, partOf);
                if (faces != null)
                {
                    var both = new int[faces.Count * 2];
                    for (var i = 0; i < faces.Count; i++)
                    {
                        both[i] = faces[i];
                        both[faces.Count + i] = faces[i - i % 3 + 2 - i % 3];
                    }

                    _faces = both;
                    _partOf = partOf.ToArray();
                }

                _solid.SetVertices(_points);
                if (_solid.GetIndexCount(0) == 0) _solid.SetTriangles(_faces, 0);
                _stand.transform.SetPositionAndRotation(toWorld.GetPosition(), toWorld.rotation);
                _stand.transform.localScale = toWorld.lossyScale;
                _collider.enabled = true;
                _collider.sharedMesh = null;
                _collider.sharedMesh = _solid;
                Physics.SyncTransforms();
                // A gauge that sees nothing would pass everything.
                foreach (var (hip, knee) in new[] { (_rig.LegL, _rig.KneeL), (_rig.LegR, _rig.KneeR) })
                    Assert.That(new[] { 0.5f, 0.42f, 0.58f }.Any(t => Depth(Vector3.Lerp(hip.position, knee.position, t), out _) is > 0.03f and < 0.2f), Is.True, "The middle of a thigh is inside him.");
            }

            /// <summary>What no skin can tell: a blade cut short away from the mouth, a leap, a hand through the shield.</summary>
            private void Follow(string where, float time)
            {
                var at = $"{where}@{time.ToString("F2", CultureInfo.InvariantCulture)}";
                var first = _presenter.EquippedMesh;
                Cut(at, "first", first, _presenter.Scabbard.transform);
                if (_second != null) Cut(at, "second", _second.Blade.GetComponent<MeshFilter>(), _second.Scabbard);

                // Seen from his hips: walking and turning are not the sword's motion.
                var hips = Quaternion.Inverse(_rig.Hips.rotation);
                var ways = new[] { hips * first.transform.rotation, _second != null ? hips * _second.Blade.rotation : Quaternion.identity };
                if (_ways0 != null && Time.frameCount == _frame + 1)
                    for (var i = 0; i < 2; i++)
                        if (Quaternion.Angle(_ways0[i], ways[i]) is var turn && turn > _turned.deg) _turned = (turn, at + (i == 0 ? " first" : " second"));
                (_ways0, _frame) = (ways, Time.frameCount);

                if (_second != null || !_presenter.Animator.ShieldInHand || _presenter.Combat.CurrentClip != PlayerCombat.ClipAction.Sheathe) return;
                _board ??= _presenter.GetComponentsInChildren<Transform>(true).First(b => b.name == "Encaixe do escudo");
                var sheath = _presenter.Scabbard.transform;
                foreach (var (what, point) in new[]
                {
                    ("fist", _rig.WristR.TransformPoint(_rig.HoldR.Value.position)), ("pommel", first.transform.TransformPoint(0f, 0f, -0.1f)),
                    ("guard", first.transform.TransformPoint(0.085f, 0f, 0.12f)), ("guard", first.transform.TransformPoint(-0.085f, 0f, 0.12f)),
                    ("locket", sheath.TransformPoint(0f, 0f, 0.13f)), ("locket", sheath.TransformPoint(0f, 0f, 0.2f))
                })
                {
                    var off = point - _board.position;
                    var depth = Vector3.Dot(off, _board.forward);
                    if (Mathf.Abs(depth) < 0.03f && (off - _board.forward * depth).magnitude < HeroShield.Rim * 0.001f) _boards.Add($"{at} {what} {depth * 1000f:F0} mm");
                }
            }

            private void Cut(string at, string blade, MeshFilter mesh, Transform sheath)
            {
                var shown = Shown(mesh);
                if (shown >= mesh.sharedMesh.bounds.max.z - 0.02f) return;
                var off = Vector3.Distance(mesh.transform.TransformPoint(0f, 0f, shown), sheath.TransformPoint(0f, 0f, 0.118f));
                if (off > 0.045f) _cuts.Add($"{at} {blade} {off * 100f:F0} cm");
            }

            private static float Shown(MeshFilter mesh)
            {
                var block = new MaterialPropertyBlock();
                mesh.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                var shown = block.GetFloat("_Revealed");
                return Mathf.Min(shown > 0f ? shown : 2f, mesh.sharedMesh.bounds.max.z);
            }

            /// <summary>No part of him is thicker than this about its bones: a blade further from all of them needs no skin.</summary>
            private bool Near(MeshFilter mesh)
            {
                var run = Shown(mesh);
                foreach (var bone in _kaya.Renderer("corpo").bones)
                    for (var z = 0.06f; ; z += 0.05f)
                    {
                        if ((mesh.transform.TransformPoint(0f, 0f, Mathf.Min(z, run)) - bone.position).sqrMagnitude < 0.09f) return true;
                        if (z >= run) break;
                    }

                return false;
            }

            /// <summary>How deep in him a point is, and in which part. Zero outside.</summary>
            private float Depth(Vector3 at, out string part) => Deep(_collider, _partOf, at, out part);

            private float Deep(MeshCollider body, IReadOnlyList<string> parts, Vector3 at, out string part)
            {
                int inside = 0, outside = 0;
                var least = float.MaxValue;
                part = "";
                foreach (var way in _ways)
                {
                    // Inside of a closed body the cloth is all round: four ways out settle it.
                    if (outside > 3) return 0f;
                    if (!body.Raycast(new Ray(at, way), out var hit, 2f) || hit.triangleIndex < parts.Count)
                    {
                        outside++;
                        continue;
                    }

                    inside++;
                    if (hit.distance >= least) continue;
                    least = hit.distance;
                    part = parts[hit.triangleIndex - parts.Count];
                }

                return inside < 11 ? 0f : least;
            }

            private void Measure(string where, string blade, MeshFilter mesh, float time, bool held = true)
            {
                var shown = Shown(mesh);
                var found = new Dictionary<string, (float deep, int points)>();
                foreach (var p in Outline(mesh.sharedMesh))
                {
                    // The fist hides the handle; the guard and the blade are what shows.
                    if (p.z > shown || held && p.z <= 0.06f) continue;
                    var at = mesh.transform.TransformPoint(p);
                    var least = Depth(at, out var part);
                    if (least <= 0f) continue;
                    // The fist and the forearm that hold it.
                    if (blade == "first" ? part.StartsWith("RightHand") || part.StartsWith("RightForeArm") : part.StartsWith("LeftHand") || part.StartsWith("LeftForeArm")) continue;
                    found.TryGetValue(part, out var so);
                    found[part] = (Mathf.Max(so.deep, least), so.points + 1);
                }

                foreach (var f in found) _seen.Add((where + "@" + time.ToString("F2", CultureInfo.InvariantCulture), blade, f.Key, f.Value.deep, f.Value.points));
            }

            /// <summary>
            /// A fold of cloth or the edge of a finger may brush the flat of a blade for a frame. A blade in the flesh is deeper.
            /// </summary>
            public void Check()
            {
                Assert.That(_looks, Is.GreaterThan(80 * Mathf.Min(60, Time.captureFramerate) / 60), "The blades were not measured.");
                var through = _seen.Where(s => s.deep > (_hanging && (s.part.Contains("Hand") || s.part.Contains("Wrist")) ? HandBrush : Brush)).GroupBy(s => $"{s.where.Substring(0, s.where.IndexOf('@'))} {s.blade} {s.part}")
                    .Select(g => $"{g.Key} from {g.First().where.Substring(g.First().where.IndexOf('@') + 1)} s, {g.Count()} frames, {g.Max(s => s.deep) * 1000f:F0} mm").ToList();
                Debug.Log($"BLADE {_name}: turns up to {_turned.deg:F0} degrees in a frame at {_turned.at}; {_cuts.Count} cuts; {_boards.Count} through the shield; {through.Count} through him {string.Join(" | ", through)}; straps {_strap.deep * 1000f:F0} mm in at {_strap.at}; point {_dirt.deep * 1000f:F0} mm in the ground at {_dirt.at}");
                if (_second != null && !_hanging)
                {
                    List<string> Told(Limb limb) => limb.Pressed.Where(p => p.deep > Soft).GroupBy(p => $"{p.at.Substring(0, p.at.IndexOf('@'))} {p.part}")
                        .Select(g => $"{g.Key} from {g.First().at.Substring(g.First().at.IndexOf('@') + 1)} s, {g.Count()} frames, {g.Max(p => p.deep) * 1000f:F0} mm").ToList();
                    var pressed = Told(_left);
                    Debug.Log($"BLADE {_name} LEFT HAND: met the hilt at {_met * 1000f:F0} mm, slips {_slip.far * 1000f:F0} mm at {_slip.at}, bent {_bent.deg:F0} degrees at {_bent.at}, palm {_step.far * 100f:F1} cm in a frame at {_step.at}; the feet slide {_feet.far * 1000f:F0} mm and turn {_feet.deg:F0} degrees; the first blade {_close.arm * 100f:F0} cm from the arm at {_close.armAt} and {_close.blade * 100f:F0} from the second at {_close.bladeAt}; {_alone.Count} frames alone {string.Join(", ", _alone.Take(6))}; pressed {string.Join(" | ", pressed)}; the right arm {string.Join(" | ", Told(_right))}");
                    Assert.That(_alone, Is.Empty, $"{_name}: the second blade goes about without the hand.");
                    Assert.That(_met, Is.LessThan(0.02f), $"{_name}: the left hand closes beside the hilt.");
                    Assert.That(_slip.far, Is.LessThan(0.02f), $"{_name}: the hilt is not in the left fist at {_slip.at}.");
                    Assert.That(_step.far, Is.LessThan(0.14f), $"{_name}: the left hand leaps at {_step.at}.");
                    Assert.That(pressed, Is.Empty, $"{_name}: the left arm goes through him.");
                    if (_name.EndsWith("standing")) Assert.That(_feet.far < 0.02f && _feet.deg < 5f, Is.True, $"{_name}: the feet turn with the hips.");
                    Assert.That(_close.blade, Is.LessThan(9f), $"{_name}: the second blade was never in his hand.");
                    Assert.That(_turned.deg, Is.LessThan(40f * 60f / Mathf.Min(60, Time.captureFramerate)), $"{_name}: a sword spins at {_turned.at}.");
                    Assert.That(_bent.deg, Is.LessThan(35f), $"{_name}: the blade is not where the left fist points at {_bent.at}.");
                    Assert.That(_close.arm > 0.05f && _close.blade > 0.05f, Is.True, $"{_name}: the first blade cuts across the left hand's way.");
                }

                Assert.That(through, Is.Empty, $"{_name}: a blade goes through him.");
                Assert.That(_cuts, Is.Empty, $"{_name}: a blade ends short of the mouth of its sheath, in the open.");
                Assert.That(_boards, Is.Empty, $"{_name}: the hand, the sword or the sheath go through the shield.");
                Assert.That(_strap.deep, Is.LessThan(0.015f), $"{_name}: a strap of the sheath sinks into the trousers at {_strap.at}.");
                Assert.That(_dirt.deep, Is.LessThan(0.01f), $"{_name}: the point of the sheath is in the ground at {_dirt.at}.");
            }
        }
    }
}
