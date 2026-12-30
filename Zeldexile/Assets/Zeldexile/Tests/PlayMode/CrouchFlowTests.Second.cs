using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>The second blade when something comes between: the bow, a jump, a blow or a step, at any moment of its way.</summary>
    public sealed partial class CrouchFlowTests
    {
        private enum Between { Bow, Jump, Blow, Step, Loss }
        /// <summary>Not cut at all: both blades already where they stay. And as far as the hand may go in a frame, in cm: the clip takes the right one 13.</summary>
        private const float Still = -1f, Leap = 14f, Rush = 18f, Jolt = 5f;

        [UnityTest] public IEnumerator SecondBladeDoesNotLeapWhenTheBowCutsIn() => Second(HeroRunway.Kaya, Between.Bow);
        [UnityTest] public IEnumerator SecondBladeDoesNotLeapWhenAJumpCutsIn() => Second(HeroRunway.Kaya, Between.Jump);
        [UnityTest] public IEnumerator SecondBladeDoesNotLeapWhenABlowCutsIn() => Second(HeroRunway.Kaya, Between.Blow);
        [UnityTest] public IEnumerator SecondBladeStaysDrawnWhenHeWalksOn() => Second(HeroRunway.Kaya, Between.Step);
        [UnityTest] public IEnumerator LeftArmDoesNotLeapWhenTheSecondBladeIsGone() => Second(HeroRunway.Kaya, Between.Loss);
        [UnityTest] public IEnumerator AnahisSecondBladeDoesNotLeapWhenTheBowCutsIn() => Second(Anahi, Between.Bow);
        [UnityTest] public IEnumerator AnahisSecondBladeDoesNotLeapWhenAJumpCutsIn() => Second(Anahi, Between.Jump);
        [UnityTest] public IEnumerator SecondBladeDoesNotLeapWhenTheBowCutsInLow() => Second(HeroRunway.Kaya, Between.Bow, true);
        [UnityTest] public IEnumerator SecondBladeDoesNotLeapWhenAJumpCutsInLow() => Second(HeroRunway.Kaya, Between.Jump, true);
        [UnityTest] public IEnumerator AnahisSecondBladeDoesNotLeapWhenTheBowCutsInLow() => Second(Anahi, Between.Bow, true);

        /// <summary>The bow goes from his back into the hand, though that hand was on its way to the second blade a moment ago.</summary>
        [UnityTest] public IEnumerator BowDoesNotLeapFromHisBackToTheOtherHip() => Aim(HeroRunway.Kaya, false);
        /// <summary>He lowers the bow and strikes at once, blow upon blow: the second blade comes to the hand meanwhile, and lands nothing before.</summary>
        [UnityTest] public IEnumerator SecondBladeComesWhileHeFights() => Aim(HeroRunway.Kaya, true);
        [UnityTest] public IEnumerator AnahisSecondBladeComesWhileSheFights() => Aim(Anahi, true);
        /// <summary>One heavy blow into the next, with no moment between them.</summary>
        [UnityTest] public IEnumerator SecondBladeComesWhileHeStrikesHard() => Aim(HeroRunway.Kaya, true, true);

        /// <summary>With a bow on his back every press of the button may be the start of an aim: quick taps still leave the hand its way to the hilt.</summary>
        [UnityTest] public IEnumerator SecondBladeComesUnderQuickTaps() => Tap(false);
        [UnityTest] public IEnumerator SecondBladeComesBetweenHeavyBlows() => Tap(true);

        private IEnumerator Tap(bool heavy)
        {
            Connect();
            _who = HeroRunway.Kaya;
            return HeroRunway.Run(0f, false, (motor, rig) => Tap(motor, rig, heavy), maxFrames: 1600, model: _who);
        }

        private IEnumerator Tap(PlayerMotor motor, CharacterRig rig, bool heavy)
        {
            var hero = motor.Character;
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            Wire(combat, presenter);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0)), true, true);
            var second = SecondBlade.Attach(presenter);
            for (var i = 0; i < 10; i++) yield return null;
            var other = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
            hero.GiveWeapon(other, false, true);
            hero.Equip(other, true);
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 30; i++) yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();
            void Press(bool on)
            {
                if (heavy) InputSystem.QueueStateEvent(_pad, new GamepadState { rightTrigger = on ? 1f : 0f });
                else InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right, on));
            }

            var told = new List<string>();
            try
            {
                foreach (var every in new[] { 10, 12, 15, 18 })
                {
                    if (combat.Sword == PlayerCombat.SwordState.Drawn) PlayerInputReader.ScriptedSheathePress = true;
                    for (var i = 0; i < 260 && (i < 130 || combat.ClipRunning); i++) yield return null;
                    Assert.That(second.InFist, Is.False);
                    var came = -1;
                    for (var i = 0; i < 180 && came < 0; i++)
                    {
                        if (i % every == 0) Press(true);
                        else if (i % every == 5) Press(false);
                        yield return null;
                        if (second.InFist) came = i;
                    }

                    Press(false);
                    told.Add($"every {every}: in the fist after {came} frames, clip {combat.CurrentClip}");
                    // The first sword takes 0.6 s to the hand and the second as long again; a heavy blow is 1.4 s.
                    Assert.That(came, Is.InRange(1, heavy ? 170 : 90), "The second blade never comes: " + told[told.Count - 1]);
                    for (var i = 0; i < 300 && (i < 60 || combat.ClipRunning || presenter.Animator.ActionPlaying); i++) yield return null;
                }
            }
            finally
            {
                Press(false);
                InputSystem.RemoveDevice(mouse);
            }

            Debug.Log($"SECOND {_who} taps {(heavy ? "heavy" : "light")}: " + string.Join("; ", told));
        }

        private IEnumerator Aim(string model, bool fights, bool heavy = false)
        {
            Connect();
            _who = model;
            return HeroRunway.Run(0f, false, (motor, rig) => Aim(motor, rig, fights, heavy), maxFrames: 2600, model: model);
        }

        private IEnumerator Aim(PlayerMotor motor, CharacterRig rig, bool fights, bool heavy)
        {
            var hero = motor.Character;
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            Wire(combat, presenter);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0)), true, true);
            var second = SecondBlade.Attach(presenter);
            for (var i = 0; i < 10; i++) yield return null;
            var other = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
            hero.GiveWeapon(other, false, true);
            hero.Equip(other, true);
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 30; i++) yield return null;
            PlayerInputReader.ScriptedAttackPress = true;
            for (var i = 0; i < 420 && (i < 200 || combat.ClipRunning); i++) yield return null;
            Assert.That(second.InFist, Is.True);
            var bow = presenter.GetComponentInChildren<HeroBow>(true);
            Assert.That(bow, Is.Not.Null);
            var body = rig.transform;
            var told = new List<string>();
            float first = 0f, worst = 0f, met = 0f;
            try
            {
                foreach (var wait in fights ? new[] { 0.05f, 0.15f } : new[] { -1f, 0.1f, 0.25f, 0.4f, 0.55f, 0.7f })
                {
                    if (!fights && wait > 0f)
                    {
                        // Down with it, and up again before the hand has the blade.
                        InputSystem.QueueStateEvent(_pad, default(GamepadState));
                        for (var i = 0; i < 40 && presenter.BowOut; i++) yield return null;
                        for (var i = 0; i < wait * 60f; i++) yield return null;
                    }

                    InputSystem.QueueStateEvent(_pad, new GamepadState { rightTrigger = 1f });
                    var most = 0f;
                    var at = 0;
                    var was = Vector3.zero;
                    for (var i = 0; i < 50; i++)
                    {
                        yield return null;
                        var on = bow.Reach > 0f; // Until then the copy on his back is the one that shows.
                        var now = on ? body.InverseTransformPoint(bow.transform.position) : Vector3.zero;
                        if (on && was != Vector3.zero && Vector3.Distance(now, was) is var step && step > most) (most, at) = (step, i);
                        was = now;
                    }

                    Assert.That(combat.Aiming, Is.True, "The bow is not up.");
                    told.Add($"{wait:F2}: bow {most * 100f:F1} cm at {at}");
                    if (wait < 0f) first = most;
                    else worst = Mathf.Max(worst, most);
                    if (!fights) continue;

                    InputSystem.QueueStateEvent(_pad, default(GamepadState));
                    for (var i = 0; i < 40 && presenter.BowOut; i++) yield return null;
                    for (var i = 0; i < wait * 60f; i++) yield return null;
                    var came = -1;
                    for (var i = 0; i < 150; i++)
                    {
                        if (i % 6 == 0 && heavy) PlayerInputReader.ScriptedHeavyPress = true;
                        else if (i % 6 == 0) PlayerInputReader.ScriptedAttackPress = true;
                        yield return null;
                        if (came >= 0 || !second.InFist) continue;
                        came = i;
                        met = Mathf.Max(met, Vector3.Distance(rig.WristL.TransformPoint(rig.HoldL.Value.position), second.Scabbard.position));
                    }

                    told.Add($"{wait:F2}: in the fist after {came} frames, {met * 1000f:F0} mm from the hilt, clip {combat.CurrentClip}");
                    // The last of the heavy blow falls 1.28 s into it.
                    Assert.That(came, Is.InRange(1, heavy ? 125 : 80), "He fights on with the second blade on his hip.");
                    for (var i = 0; i < 200 && (i < 60 || combat.ClipRunning); i++) yield return null;
                }
            }
            finally
            {
                InputSystem.QueueStateEvent(_pad, default(GamepadState));
            }

            Debug.Log($"SECOND {_who} {(heavy ? "strikes hard" : fights ? "fights" : "aims")}: " + string.Join("; ", told));
            if (fights) Assert.That(met, Is.LessThan(0.05f), "The left hand closes beside the hilt.");
            else Assert.That(worst, Is.LessThan(first + 0.06f), "The bow leaps.");
        }

        private IEnumerator Second(string model, Between what, bool low = false)
        {
            Connect();
            _who = model;
            return HeroRunway.Run(0f, false, (motor, rig) => Second(motor, rig, what, low), maxFrames: 5200, model: model);
        }

        private IEnumerator Second(PlayerMotor motor, CharacterRig rig, Between what, bool low)
        {
            var hero = motor.Character;
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            presenter.Crouching = () => motor.Crouching;
            Wire(combat, presenter);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            if (what == Between.Bow) hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0)), true, true);
            var second = SecondBlade.Attach(presenter);
            for (var i = 0; i < 10; i++) yield return null;
            var other = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
            hero.GiveWeapon(other, false, true);
            hero.Equip(other, true);
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 30; i++) yield return null;
            var told = new List<string>();
            var wrong = new List<string>();
            try
            {
                // Seconds from the grab of the first sword in the draw; from the press that puts them away in the sheathe.
                var cuts = what == Between.Step ? new[] { (false, 0.1f), (false, 0.3f) }
                    : what == Between.Loss ? new[] { (true, 0.45f), (true, 0.7f) }
                    // Low, at the hilt and with the point of the blade at the mouth, where the hand has it on its way round.
                    : low && what == Between.Jump ? new[] { (false, Still), (true, 0.45f), (true, 0.55f), (true, 0.7f), (false, 0.5f) }
                    : low ? new[] { (false, Still), (true, 0.84f), (true, 0.87f), (true, 0.9f), (false, 0.2f) }
                    : new[] { (false, Still), (true, 0.36f), (true, 0.48f), (true, 0.6f), (true, 0.75f), (false, 0.08f), (false, 0.2f), (false, 0.3f), (false, 0.5f), (false, 0.62f), (false, 0.72f) };
                float[] usual = null;
                // And what the blows do to that arm, by the frame of the clip: he strikes at another moment after each of these.
                var swings = new Dictionary<(PlayerCombat.ClipAction, int), (float far, float deg)>();
                foreach (var (draw, off) in cuts)
                {
                    if (combat.Sword == PlayerCombat.SwordState.Drawn == draw)
                    {
                        if (draw) PlayerInputReader.ScriptedSheathePress = true;
                        else PlayerInputReader.ScriptedAttackPress = true;
                        for (var i = 0; i < 420 && (i < 200 || combat.ClipRunning || presenter.Animator.ActionPlaying); i++) yield return null;
                    }

                    if (low && !motor.Crouching)
                    {
                        Keys(Key.LeftCtrl);
                        yield return null;
                        Keys();
                        for (var i = 0; i < 45; i++) yield return null;
                    }

                    Assert.That(motor.Crouching, Is.EqualTo(low));
                    Assert.That(combat.Sword, Is.EqualTo(draw ? PlayerCombat.SwordState.Sheathed : PlayerCombat.SwordState.Drawn));
                    Assert.That(second.Reach, Is.EqualTo(draw ? 0f : 1f), "The second blade is not where the first is.");
                    if (draw) PlayerInputReader.ScriptedAttackPress = true;
                    else if (what == Between.Step) for (var i = 0; i < 420 && combat.CurrentClip != PlayerCombat.ClipAction.Sheathe; i++) yield return null;
                    else if (off != Still) PlayerInputReader.ScriptedSheathePress = true;
                    var pressed = Time.time;
                    for (var i = 0; i < 160 && (draw ? combat.CurrentClip != PlayerCombat.ClipAction.Draw || Time.time - combat.ClipStart < presenter.DrawGrab + off : Time.time - pressed < off); i++) yield return null;

                    // As all of him has them: a leap or a turn takes them along. The scabbard goes with the hips, whatever they do.
                    var hips = rig.transform;
                    var named = $"{(draw ? "draw" : "sheathe")} {off:F2}".Replace(',', '.');
                    Vector3 Palm() => rig.WristL.TransformPoint(rig.HoldL.Value.position);
                    (Vector3 hilt, Quaternion way, Vector3 sheath, Vector3 palm, Quaternion fist) See() => (second.Blade == null ? Vector3.zero : hips.InverseTransformPoint(second.Blade.position), second.Blade == null ? Quaternion.identity : Quaternion.Inverse(hips.rotation) * second.Blade.rotation,
                        second.Scabbard == null ? Vector3.zero : rig.Hips.InverseTransformPoint(second.Scabbard.position), hips.InverseTransformPoint(Palm()), Quaternion.Inverse(hips.rotation) * rig.WristL.rotation);
                    var was = See();
                    yield return null;
                    var before = was;
                    was = See();
                    var most = new float[5];
                    // Quick is not a leap: the end of a blow unwinds his whole body. A leap is quick at once.
                    var (jolt, ran) = (0f, new[] { new List<float> { hips.TransformVector(was.hilt - before.hilt).magnitude * 100f }, new List<float> { hips.TransformVector(was.palm - before.palm).magnitude * 100f } });
                    // What this does to his arm with both blades at rest is its own: a landing, the bow coming up.
                    var own = new float[520];
                    var at = new int[5];
                    void Note(int frame)
                    {
                        var now = See();
                        var steps = new[] { hips.TransformVector(now.hilt - was.hilt).magnitude * 100f, Quaternion.Angle(now.way, was.way), rig.Hips.TransformVector(now.sheath - was.sheath).magnitude * 100f,
                            hips.TransformVector(now.palm - was.palm).magnitude * 100f, Quaternion.Angle(now.fist, was.fist) };
                        if (frame < own.Length) own[frame] = steps[3];
                        if (off != Still && usual != null)
                        {
                            var here = 0f;
                            for (var i = Mathf.Max(0, frame - 2); i <= frame + 2 && i < usual.Length; i++) here = Mathf.Max(here, usual[i]);
                            if (here > 9f) (steps[0], steps[3]) = (Mathf.Max(0f, steps[0] - here), Mathf.Max(0f, steps[3] - here));
                        }

                        if (combat.ClipRunning && combat.CurrentClip is PlayerCombat.ClipAction.Attack1 or PlayerCombat.ClipAction.Attack2)
                        {
                            var beat = Mathf.RoundToInt((Time.time - combat.ClipStart) * 60f);
                            if (off == Still) swings[(combat.CurrentClip, beat)] = (steps[3], steps[4]);
                            else
                            {
                                var (far, deg) = (0f, 0f);
                                for (var i = beat - 2; i <= beat + 2; i++)
                                    if (swings.TryGetValue((combat.CurrentClip, i), out var swing)) (far, deg) = (Mathf.Max(far, swing.far), Mathf.Max(deg, swing.deg));
                                if (far > 9f) (steps[0], steps[3]) = (Mathf.Max(0f, steps[0] - far), Mathf.Max(0f, steps[3] - far));
                                if (deg > 25f) (steps[1], steps[4]) = (Mathf.Max(0f, steps[1] - deg), Mathf.Max(0f, steps[4] - deg));
                            }
                        }

                        for (var k = 0; k < 2; k++)
                        {
                            var pace = ran[k];
                            pace.Add(steps[k * 3]);
                            if (pace.Count > 1 && pace[pace.Count - 1] > Leap) jolt = Mathf.Max(jolt, pace[pace.Count - 1] - pace[pace.Count - 2]);
                        }


                        for (var k = 0; k < 5; k++) if (steps[k] > most[k]) (most[k], at[k]) = (steps[k], frame);
                        was = now;
                    }

                    // He leaps up out of the crouch in one frame, the hand, the thigh and what hangs on it: there only the way counts.
                    var up = low && what == Between.Jump;
                    bool Leaps() => jolt > Jolt && !up || Mathf.Max(most[0], most[3]) > Rush;
                    switch (what)
                    {
                        case Between.Bow: InputSystem.QueueStateEvent(_pad, new GamepadState { rightTrigger = 1f }); break;
                        case Between.Jump: PlayerInputReader.ScriptedJump = true; break;
                        case Between.Blow: PlayerInputReader.ScriptedAttackPress = true; break;
                        case Between.Step: PlayerInputReader.ScriptedMove = Vector2.up * 0.5f; break;
                        case Between.Loss: hero.Unequip(other); break;
                    }

                    for (var i = 0; i < 60; i++)
                    {
                        yield return null;
                        if (i == 1) PlayerInputReader.ScriptedJump = false;
                        if (what == Between.Loss && hero.SecondWeapon == null)
                        {
                            // Only the arm is left to look at.
                            var now = See();
                            (now.hilt, now.way, now.sheath) = (was.hilt, was.way, was.sheath);
                            var step = hips.TransformVector(now.palm - was.palm).magnitude * 100f;
                            if (step > most[3]) (most[3], at[3]) = (step, i);
                            was = now;
                        }
                        else Note(i);
                    }

                    told.Add($"{named}: hilt {most[0]:F1} cm at {at[0]}, {most[1]:F0} deg at {at[1]}, sheath {most[2]:F1} cm at {at[2]}, palm {most[3]:F1} cm at {at[3]}, jolt {jolt:F1}, fist {most[4]:F0} deg at {at[4]}, reach {second.Reach:F2}, {combat.Sword}");
                    // Crouched, the scabbard rises to the hand.
                    var (turns, hangs) = (up ? 60f : 40f, up ? 5f : low ? 4f : 3f);
                    if (off == Still) usual = own;
                    else if (Leaps() || most[1] > turns || most[2] > hangs || most[4] > (low ? 75f : 55f)) wrong.Add(told[told.Count - 1]);
                    if (what == Between.Bow)
                    {
                        Assert.That(combat.Aiming, Is.True, "The bow is not up.");
                        Assert.That(second.Reach, Is.EqualTo(0f), "The bow hand still has a sword: " + named);
                    }

                    if (what == Between.Step) Assert.That(combat.Sword == PlayerCombat.SwordState.Drawn && second.Reach >= 1f, Is.True, "He puts them away on the walk: " + told[told.Count - 1]);
                    if (what == Between.Blow && !draw && off < 0.35f) Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Drawn), "The blow waits for the sheathe: " + named);
                    InputSystem.QueueStateEvent(_pad, default(GamepadState));
                    PlayerInputReader.ScriptedMove = Vector2.zero;
                    for (var i = 0; i < 420 && (i < 110 || combat.ClipRunning || presenter.Animator.ActionPlaying); i++)
                    {
                        yield return null;
                        if (what != Between.Loss) Note(100 + i);
                    }

                    if (off != Still && at.Max() >= 100 && (Leaps() || most[1] > turns || most[2] > hangs)) wrong.Add($"{named} after it: jolt {jolt:F1}, hilt {most[0]:F1} cm at {at[0]}, {most[1]:F0} deg at {at[1]}, sheath {most[2]:F1} cm at {at[2]}, palm {most[3]:F1} cm at {at[3]}");
                    if (what != Between.Loss) Assert.That(second.Reach, Is.EqualTo(combat.Sword == PlayerCombat.SwordState.Drawn ? 1f : 0f), "The two blades part: " + named);
                    else
                    {
                        hero.Equip(other, true);
                        for (var i = 0; i < 90; i++) yield return null;
                    }
                }
            }
            finally
            {
                PlayerInputReader.ScriptedJump = false;
                PlayerInputReader.ScriptedMove = Vector2.zero;
                InputSystem.QueueStateEvent(_pad, default(GamepadState));
            }

            Debug.Log($"SECOND {_who} {what}{(low ? " low" : "")}: " + string.Join("; ", told));
            Assert.That(wrong, Is.Empty, "Something leaps.");
        }
    }
}
