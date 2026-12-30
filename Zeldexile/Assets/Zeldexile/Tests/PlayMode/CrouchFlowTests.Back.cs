using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>What takes both hands is carried on the back, clear of him in every pace, and the hip has its own sheath back afterwards.</summary>
    public sealed partial class CrouchFlowTests
    {
        [UnityTest] public IEnumerator BigSwordHangsOnTheBack([Values(HeroRunway.Kaya, Anahi)] string model) => OnTheBack(model, WeaponCatalog.ForTier(WeaponClass.TwoHanded, 2));
        [UnityTest] public IEnumerator OathSwordHangsOnTheBack([Values(HeroRunway.Kaya, Anahi)] string model) => OnTheBack(model, WeaponCatalog.SunOath);
        [UnityTest] public IEnumerator SpearHangsOnTheBack([Values(HeroRunway.Kaya, Anahi)] string model) => OnTheBack(model, WeaponCatalog.ForTier(WeaponClass.Spear, 1));
        [UnityTest] public IEnumerator AxeHangsOnTheBack([Values(HeroRunway.Kaya, Anahi)] string model) => OnTheBack(model, WeaponCatalog.ForTier(WeaponClass.TwoHanded, 1));
        [UnityTest] public IEnumerator LogHangsOnTheBack([Values(HeroRunway.Kaya, Anahi)] string model) => OnTheBack(model, WeaponCatalog.ForTier(WeaponClass.TwoHanded, 0));

        private IEnumerator OnTheBack(string model, WeaponDefinition what)
        {
            Connect();
            _who = model;
            return HeroRunway.Run(0f, false, (motor, rig) => OnTheBack(motor, rig, what), maxFrames: 1500, model: model);
        }

        private IEnumerator OnTheBack(PlayerMotor motor, CharacterRig rig, WeaponDefinition what)
        {
            Assert.That(what.OnBack, Is.True);
            var hero = motor.Character;
            var combat = motor.GetComponent<PlayerCombat>();
            var presenter = motor.GetComponent<HeroPresenter>();
            presenter.Crouching = () => motor.Crouching;
            Wire(combat, presenter);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            for (var i = 0; i < 20; i++) yield return null;
            var sheath = presenter.Scabbard.transform;
            Assert.That(presenter.Slung, Is.False);
            var hips = sheath.parent.parent;
            Vector3 hip = hips.InverseTransformPoint(sheath.position), run = hips.InverseTransformDirection(sheath.forward);

            hero.GiveWeapon(new WeaponInstance(what), true, true);
            for (var i = 0; i < 20; i++) yield return null;
            Assert.That(presenter.Slung, Is.True);
            Assert.That(sheath.parent.parent, Is.Not.SameAs(hips));
            var body = rig.transform;
            var blade = presenter.EquippedMesh;
            var middle = body.InverseTransformPoint(blade.transform.TransformPoint(blade.sharedMesh.bounds.center));
            var shoulder = body.InverseTransformPoint(rig.ArmR.position);
            Assert.That(middle.z, Is.LessThan(shoulder.z - 0.06f), "It is not behind him.");
            Assert.That(Mathf.Abs(middle.x), Is.LessThan(0.2f), "It is not across his back.");

            var touch = new BladeAndBody(rig, rig.GetComponent<KayaRig>(), presenter, null, _who + " Back " + what.Id);
            try
            {
                foreach (var (pace, move, sprint, frames) in new[]
                {
                    ("still", Vector2.zero, false, 60), ("walking", Vector2.up * 0.5f, false, 80), ("trotting", Vector2.down, false, 80), ("running", Vector2.up, true, 90),
                    ("stopping", Vector2.zero, false, 45), ("crouched", Vector2.zero, false, 60), ("creeping", Vector2.down, false, 90)
                })
                {
                    if (pace == "crouched")
                    {
                        Keys(Key.LeftCtrl);
                        yield return null;
                        Keys();
                    }

                    (PlayerInputReader.ScriptedMove, PlayerInputReader.ScriptedSprint) = (move, sprint);
                    for (var i = 0; i < frames; i++)
                    {
                        yield return null;
                        if (i > 14 && i % 3 == 0) touch.Hanging(pace, i);
                    }
                }

                (PlayerInputReader.ScriptedMove, PlayerInputReader.ScriptedSprint) = (Vector2.zero, false);
                Keys(Key.LeftCtrl);
                yield return null;
                Keys();
                for (var i = 0; i < 40; i++) yield return null;
                Assert.That(motor.Crouching, Is.False);

                // It comes to the hand and goes home without a leap, and he may walk meanwhile.
                PlayerInputReader.ScriptedMove = Vector2.up * 0.5f;
                for (var round = 0; round < 2; round++)
                {
                    var draw = round == 0;
                    if (draw) PlayerInputReader.ScriptedAttackPress = true;
                    else PlayerInputReader.ScriptedSheathePress = true;
                    float leap = 0f, spin = 0f, off = float.MaxValue;
                    Vector3 last = default;
                    Quaternion way = default;
                    var went = false;
                    for (var i = 0; i < 200; i++)
                    {
                        yield return null;
                        if (!combat.ArmsOnly)
                        {
                            if (went) break;
                            continue;
                        }

                        var at = body.InverseTransformPoint(blade.transform.position);
                        var now = Quaternion.Inverse(body.rotation) * blade.transform.rotation;
                        if (went) (leap, spin) = (Mathf.Max(leap, Vector3.Distance(at, last)), Mathf.Max(spin, Quaternion.Angle(way, now)));
                        (went, last, way) = (true, at, now);
                        // How near the fist gets to the line of the weapon while it still hangs.
                        var to = rig.WristR.TransformPoint(rig.HoldR.Value.position) - blade.transform.position;
                        if (!combat.SwordInHand) off = Mathf.Min(off, Vector3.Cross(blade.transform.forward, to).magnitude);
                        Assert.That(motor.Velocity.magnitude, Is.GreaterThan(0.5f), "He stops walking for it.");
                    }

                    Debug.Log($"BACK {_who} {what.Id} {(draw ? "draw" : "sheathe")}: {leap * 100f:F1} cm and {spin:F0} degrees in a frame, the fist {off * 1000f:F0} mm from it");
                    Assert.That(went, Is.True, draw ? "He did not take it." : "He did not put it back.");
                    Assert.That(leap, Is.LessThan(0.11f), "It leaps.");
                    Assert.That(spin, Is.LessThan(24f), "It spins.");
                    Assert.That(off, Is.LessThan(0.045f), "The hand does not get to it.");
                    Assert.That(presenter.OutOfBack, Is.EqualTo(draw ? 1f : 0f).Within(0.08f));
                    if (!draw) break;
                    PlayerInputReader.ScriptedMove = Vector2.zero;
                    for (var i = 0; i < 300 && (i < 3 || combat.ClipRunning || presenter.Animator.ActionPlaying); i++) yield return null;
                    PlayerInputReader.ScriptedMove = Vector2.down * 0.5f;
                    for (var i = 0; i < 40; i++) yield return null;
                }

                PlayerInputReader.ScriptedMove = Vector2.zero;
                hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1)), true, true);
                for (var i = 0; i < 40; i++) yield return null;
                Assert.That(presenter.Slung, Is.False);
                Assert.That(sheath.parent.parent, Is.SameAs(hips));
                Assert.That(Vector3.Distance(hips.InverseTransformPoint(sheath.position), hip) * hips.lossyScale.x, Is.LessThan(0.03f), "The hip does not have its sheath back.");
                Assert.That(Vector3.Angle(hips.InverseTransformDirection(sheath.forward), run), Is.LessThan(8f));
                touch.Check();
            }
            finally
            {
                (PlayerInputReader.ScriptedMove, PlayerInputReader.ScriptedSprint) = (Vector2.zero, false);
                touch.Drop();
            }
        }
    }
}
