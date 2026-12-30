using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The bone-for-bone clips in play on the island: the sprint while the run button is held, the sword drawn from
    /// the waist before the first swing, the two-swing basic combo chained by pressing again, and the sword put back.
    /// While a clip owns the body the bones must be exactly the clip's pose.
    /// </summary>
    public sealed class SwordClipFlowTests
    {
        [DefaultExecutionOrder(3000)]
        private sealed class FinishedFrame : MonoBehaviour
        {
            public System.Action Seen;

            private void LateUpdate() => Seen?.Invoke();
        }

        private PrototypeWorld _world;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Clear the previous circuit and its player before driving the island.
            UnityEngine.SceneManagement.SceneManager.LoadScene("Prototype");
            yield return null;
            _world = Object.FindAnyObjectByType<PrototypeWorld>();
            Assert.That(_world, Is.Not.Null);
            // The hero starts with empty hands: put the sword and the shield of the bag on him.
            _world.Player.TakeUpArms();
            yield return new WaitForSeconds(1f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PlayerInputReader.ScriptedMove = null;
            PlayerInputReader.ScriptedSprint = PlayerInputReader.ScriptedHeavyPress = false;
            Time.captureFramerate = 0;
            var ours = new[]
            {
                "Zeldexile", "Mundo", "Jogador", "Câmera", "HUD", "Efeitos", "Loot", "Sol", "Corrente de ar",
                "Plataforma de gelo", "Projétil", "Arco", "Atmosfera", "Game feel", "Grama densa", "Clima", "Raio"
            };
            foreach (var go in Object.FindObjectsByType<GameObject>())
                if (go != null && go.transform.parent == null &&
                    (ours.Contains(go.name) || go.name.StartsWith("Arma:") || go.name.StartsWith("Material:")))
                    Object.Destroy(go);
            yield return null;
        }

        /// <summary>The bone of the last <see cref="PoseError"/>, for the message of a failure.</summary>
        private static string _worstBone;

        private static readonly string[] Legs = { "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot" };

        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>
        /// Largest angle between the hero's bones and the clip's pose at the layer's current time. What the gear decides
        /// after the clip is not the clip's: the fist round the shield's handle, and the sword hand while it rolls to pass
        /// a leg (<see cref="LegClearance"/>).
        /// </summary>
        private static float PoseError(CharacterRig rig, bool shieldUp = false)
        {
            var direct = rig.Direct;
            var skeleton = direct.Skeleton;
            var rotations = new Quaternion[skeleton.Bones.Count];
            for (var i = 0; i < rotations.Length; i++) rotations[i] = skeleton.Bones[i].localRotation;
            direct.Current.Sample(direct.Time, direct.Current == rig.Sprint, rotations, out _);
            var worst = 0f;
            // Running on Kaya, the arms open to pass the hilt at the waist and the rim on the back (HeroPresenter.ClearHilt,
            // ClearRim): never by more than those allow.
            var opens = direct.Current == rig.Sprint && rig.GetComponent<KayaRig>() != null;
            var presenter = rig.GetComponentInParent<HeroPresenter>();
            var rolled = presenter.SwordRoll > 0f;
            // Round the grab, the right arm leaves the clip to close on the hilt where it hangs (HeroPresenter.ReachHilt), and
            // the wrist keeps the blade on the mouth of the sheath until its point is out (HeroPresenter.AimHand): only then.
            // The draw test checks that it gets there.
            var reaches = direct.Current == rig.DrawSword && direct.Time - presenter.DrawGrab is > -0.27f and < 0.5f;
            // On Kaya the fist round the shield's handle goes with the forearm, not with the clip: see ShieldFistError.
            var fist = shieldUp && rig.ShieldLocksWrist ? skeleton.IndexOf("LeftHand") : -1;
            // The run finds the ground with the legs and leans with it (DirectLayer.Ground).
            var strides = direct.Current == rig.Sprint;
            for (var i = 0; i < rotations.Length; i++)
            {
                if (strides && Legs.Contains(skeleton.Names[i]) && Quaternion.Angle(rotations[i], skeleton.Bones[i].localRotation) < 30f) continue;
                if (direct.ShieldGrip > 0f && skeleton.Names[i].StartsWith("LeftHand")) continue;
                if (i == fist) continue;
                if (rolled && skeleton.Names[i] == "RightHand") continue;
                var off = Quaternion.Angle(rotations[i], skeleton.Bones[i].localRotation);
                if (opens && off < 30f && (skeleton.Names[i] == "LeftArm" || skeleton.Names[i] == "RightArm")) continue;
                // While the sword still hangs at the waist, the left arm keeps clear of it, and of the guard that
                // comes out to the hand (HeroPresenter.ClearHilt: 26 degrees at most); and it holds the shield that lands on it
                // off the sheath (HeroPresenter.CarryShield).
                if (direct.Current == rig.DrawSword && off < 27f && skeleton.Names[i] is ("LeftArm" or "LeftForeArm" or "LeftHand")) continue;
                if (reaches && skeleton.Names[i] is ("RightArm" or "RightForeArm" or "RightHand")) continue;
                if (off <= worst) continue;
                worst = off;
                _worstBone = $"{skeleton.Names[i]} at {F(direct.Time)} s";
            }

            return worst;
        }

        /// <summary>Degrees between the fist that holds the shield and its forearm, on a rig where the shield locks the wrist.</summary>
        private static float ShieldFistError(CharacterRig rig) =>
            rig.ShieldLocksWrist ? Quaternion.Angle(rig.WristL.rotation, rig.ElbowL.rotation) : 0f;

        /// <summary>
        /// The leap plays the capture bone for bone and really carries the hero, and once he lands the foot under the
        /// cut stays planted. A basic swing pressed meanwhile follows it.
        /// </summary>
        [UnityTest]
        public IEnumerator LeapCarriesTheHeroAndLandsOnPlantedFeet()
        {
            var combat = _world.Player.GetComponent<PlayerCombat>();
            var rig = combat.Rig;
            Assert.That(rig.LeapAttack, Is.Not.Null);
            Assert.That(rig.LeapAttack.Strikes.Count, Is.EqualTo(1), "one falling cut");
            PlayerInputReader.ScriptedHeavyPress = true;
            var limit = Time.time + 6f;
            while (combat.CurrentClip != PlayerCombat.ClipAction.Heavy && Time.time < limit) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Heavy), "the heavy follows the draw");

            var from = combat.transform.position;
            var ahead = combat.transform.forward;
            var cut = rig.LeapAttack.Strikes[0];
            Vector3? planted = null;
            float slip = 0f, error = 0f, fist = 0f;
            var pressed = false;
            while (combat.CurrentClip == PlayerCombat.ClipAction.Heavy && Time.time < limit + 4f)
            {
                // Read what the last frame drew, before this frame's clips run.
                var t = rig.Direct.Current == rig.LeapAttack ? rig.Direct.Time : 0f;
                if (t > 0.3f && rig.Direct.Weight >= 1f)
                {
                    error = Mathf.Max(error, PoseError(rig, true));
                    fist = Mathf.Max(fist, ShieldFistError(rig));
                }
                if (t > cut + 0.16f && t < cut + 0.5f)
                {
                    var toes = rig.ToesL.position;
                    planted ??= toes;
                    slip = Mathf.Max(slip, Vector3.ProjectOnPlane(toes - planted.Value, Vector3.up).magnitude);
                }
                if (!pressed && t > cut + 0.3f) pressed = PlayerInputReader.ScriptedAttackPress = true;
                yield return null;
            }

            var walked = Vector3.Dot(combat.transform.position - from, ahead);
            Debug.Log($"Heavy: {F(rig.LeapAttack.Duration)} s, cuts {string.Join(" ", rig.LeapAttack.Strikes.Select(F))}, walked {F(walked)} m, slip {F(slip)} m, pose {F(error)} deg, shield fist {F(fist)} deg");
            Assert.That(error, Is.LessThan(0.05f), "heavy bones are the clip's");
            Assert.That(fist, Is.LessThan(0.05f), "the shield does not turn on the fist");
            Assert.That(planted, Is.Not.Null);
            Assert.That(slip, Is.LessThan(0.06f), "the lead foot holds under the cut");
            Assert.That(walked, Is.InRange(2.6f, 3.8f), "the steps of the capture move the hero");
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Attack1), "the queued swing follows the heavy");
        }

        /// <summary>
        /// The button hammered with the stick held: each heavy runs to its end and the next one eases out of its last
        /// pose, with no jump back to the first frame.
        /// </summary>
        [UnityTest]
        public IEnumerator HammeredHeavyEndsBeforeTheNextAndNeverSnaps()
        {
            Time.captureFramerate = 60;
            var combat = _world.Player.GetComponent<PlayerCombat>();
            var rig = combat.Rig;
            PlayerInputReader.ScriptedHeavyPress = true;
            for (var i = 0; i < 360 && combat.CurrentClip != PlayerCombat.ClipAction.Heavy; i++) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Heavy));
            PlayerInputReader.ScriptedMove = Vector2.up;
            var serial = combat.ClipSerial;
            var started = combat.ClipStart;
            var bones = rig.Direct.Skeleton.Bones;
            var last = bones.Select(b => b.localRotation).ToArray();
            var since = 0;
            float shortest = float.MaxValue, snap = 0f;
            var repeats = 0;
            for (var i = 0; i < 900 && repeats < 2; i++)
            {
                if (i % 5 == 0) PlayerInputReader.ScriptedHeavyPress = true;
                yield return null;
                if (combat.ClipSerial != serial)
                {
                    Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Heavy));
                    shortest = Mathf.Min(shortest, combat.ClipStart - started);
                    started = combat.ClipStart;
                    serial = combat.ClipSerial;
                    repeats++;
                    since = 0;
                }
                // Bones hold what the previous frame drew; the restart shows on the next two.
                if (repeats > 0 && since++ < 4)
                    for (var b = 0; b < last.Length; b++)
                        snap = Mathf.Max(snap, Quaternion.Angle(last[b], bones[b].localRotation));
                for (var b = 0; b < last.Length; b++) last[b] = bones[b].localRotation;
            }
            Debug.Log($"Hammered heavy: shortest {F(shortest)} of {F(rig.LeapAttack.Duration)} s, restart step {F(snap)} deg");
            Assert.That(repeats, Is.EqualTo(2), "the blow repeats while hammered");
            Assert.That(shortest, Is.GreaterThan(rig.LeapAttack.Duration - 0.02f), "each blow ends first");
            Assert.That(snap, Is.LessThan(30f), "the next blow eases in");
        }

        /// <summary>Left mouse button: the heavy attack. Right button, tapped: the basic swing.</summary>
        [UnityTest]
        public IEnumerator MouseButtonsPickTheirBlow()
        {
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            var routing = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var previous = Mouse.current;
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var combat = _world.Player.GetComponent<PlayerCombat>();
                foreach (var (button, blow) in new[] { (MouseButton.Left, PlayerCombat.ClipAction.Heavy), (MouseButton.Right, PlayerCombat.ClipAction.Attack1) })
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    var limit = Time.time + 4f;
                    while (combat.CurrentClip is PlayerCombat.ClipAction.None or PlayerCombat.ClipAction.Draw && Time.time < limit) yield return null;
                    Assert.That(combat.CurrentClip, Is.EqualTo(blow), button.ToString());
                    while (combat.CurrentClip != PlayerCombat.ClipAction.None && Time.time < limit + 4f) yield return null;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                if (previous != null && previous.added) previous.MakeCurrent();
#if UNITY_EDITOR
                settings.editorInputBehaviorInPlayMode = routing;
                settings.backgroundBehavior = background;
#endif
            }
        }

        /// <summary>An empty wheel leaves only the walk, until it is full again.</summary>
        [UnityTest]
        public IEnumerator EmptyWheelOnlyWalksUntilFull()
        {
            var motor = _world.Player.GetComponent<PlayerMotor>();
            var stamina = motor.Character.Stamina;
            PlayerInputReader.ScriptedMove = Vector2.up * 0.5f;
            yield return new WaitForSeconds(0.6f);
            var walk = motor.RequestedGroundSpeed;
            PlayerInputReader.ScriptedMove = Vector2.up;
            PlayerInputReader.ScriptedSprint = true;
            stamina.Drain(5000f);
            yield return new WaitForSeconds(0.6f);
            var paces = 0;
            var deadline = Time.time + 30f;
            while (stamina.Exhausted && Time.time < deadline)
            {
                Assert.That(motor.Sprinting, Is.False);
                if (motor.IsGrounded) Assert.That(motor.RequestedGroundSpeed, Is.EqualTo(walk).Within(0.01f));
                // Back and forth, to stay on open ground.
                paces++;
                PlayerInputReader.ScriptedMove = (int)Time.time % 2 == 0 ? Vector2.up : Vector2.down;
                yield return null;
            }
            Assert.That(stamina.Current, Is.GreaterThan(stamina.Max - 30f), "full again; the sprint may already be spending");
            yield return null;
            yield return null;
            Debug.Log($"Exhausted walk {F(walk)} m/s for {paces} frames, then {F(motor.RequestedGroundSpeed)} m/s");
            Assert.That(motor.Sprinting, Is.True);
        }

        /// <summary>A jump out of the heavy attack takes the boots along and cancels the cuts still to come.</summary>
        [UnityTest]
        public IEnumerator JumpLeavesTheHeavyWithBothFeet()
        {
            var combat = _world.Player.GetComponent<PlayerCombat>();
            var rig = combat.Rig;
            PlayerInputReader.ScriptedHeavyPress = true;
            var limit = Time.time + 6f;
            while (combat.CurrentClip != PlayerCombat.ClipAction.Heavy && Time.time < limit) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Heavy));
            yield return new WaitForSeconds(0.75f);
            PlayerInputReader.ScriptedJump = true;
            yield return new WaitForSeconds(0.1f);
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Heavy), "the leap is not cut in the air");
            Assert.That(combat.Motor.IsGrounded, Is.True);
            var ground = 0f;
            while (combat.Motor.IsGrounded && Time.time < limit)
            {
                ground = Mathf.Min(rig.AnkleL.position.y, rig.AnkleR.position.y);
                yield return null;
            }

            yield return new WaitForSeconds(0.22f);
            Assert.That(combat.Motor.IsGrounded, Is.False);
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.None));
            Assert.That(Mathf.Min(rig.AnkleL.position.y, rig.AnkleR.position.y) - ground, Is.GreaterThan(0.25f), "no boot stays behind");
            while (!combat.Motor.IsGrounded && Time.time < limit + 4f) yield return null;
            yield return new WaitForSeconds(0.5f);
            Assert.That(rig.Direct.Weight, Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator SprintDrawComboAndSheathe()
        {
            // Steps are measured per frame: a busy machine must not make them longer. The hand itself draws at 9 m/s.
            Time.captureFramerate = 240;
            var combat = _world.Player.GetComponent<PlayerCombat>();
            var motor = combat.Motor;
            var rig = combat.Rig;
            var log = new StringBuilder();
            Assert.That(rig.Direct, Is.Not.Null);
            Assert.That(combat.UsesSheath, Is.True, "the hero has the draw and sheathe clips");
            Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Sheathed));
            var blade = rig.GetComponentsInChildren<Transform>(true).First(t => t.name == "Empunhadura");
            Assert.That(blade.parent.name, Is.EqualTo("Bainha"), "the sword starts in the waist sheath");
            // Where the sheathed sword sits on the body (character space: x right, y up, z forward, meters from the feet).
            var body = combat.transform;
            var parts = blade.GetComponentsInChildren<MeshFilter>(true);
            var hiltAt = body.InverseTransformPoint(blade.position);
            var far = hiltAt;
            foreach (var mf in parts)
            {
                var b = mf.sharedMesh.bounds;
                for (var c = 0; c < 8; c++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    var p = body.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if ((p - hiltAt).sqrMagnitude > (far - hiltAt).sqrMagnitude) far = p;
                }
            }

            log.AppendLine($"sheathed: hilt ({F(hiltAt.x)}, {F(hiltAt.y)}, {F(hiltAt.z)}) tip ({F(far.x)}, {F(far.y)}, {F(far.z)}) m");

            // Sprint.
            PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
            PlayerInputReader.ScriptedSprint = true;
            yield return new WaitForSeconds(1.2f);
            Assert.That(motor.Sprinting, Is.True);
            Assert.That(rig.Direct.Current, Is.EqualTo(rig.Sprint));
            Assert.That(rig.Direct.Weight, Is.EqualTo(1f));
            // The clip itself, without the swing of its own that LooseLimbs gives the arms over it (LooseLimbsTests), nor what they open for the body (HandRoomTests).
            LooseLimbs.Still = HeroPresenter.BareArms = true;
            yield return null;
            yield return null;
            var sprintError = PoseError(rig);
            LooseLimbs.Still = HeroPresenter.BareArms = false;
            log.AppendLine($"sprint: pose error {F(sprintError)} deg");
            Assert.That(sprintError, Is.LessThan(0.05f), "sprint bones are the clip's");
            PlayerInputReader.ScriptedMove = null;
            PlayerInputReader.ScriptedSprint = false;
            yield return new WaitForSeconds(1.2f);
            Assert.That(rig.Direct.Weight, Is.EqualTo(0f), "stopping hands the body back");

            // First press: the draw, then the first swing by itself.
            PlayerInputReader.ScriptedAttackPress = true;
            yield return null;
            yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Draw));
            Assert.That(rig.Direct.Current, Is.EqualTo(rig.DrawSword));
            var shields = rig.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.Contains("Escudo") && r.name.Contains("Aro")).ToArray();
            Assert.That(shields.Length, Is.EqualTo(2), "both shield anchors are available");
            Vector3 ShieldPosition() => shields.Single(r => r.enabled).transform.position;
            var previousShield = ShieldPosition();
            var biggestTransfer = 0f;
            var biggestTwist = 0f;
            var previousBlade = blade.rotation;
            // A coroutine resumes between Update and LateUpdate, when the arm is back on the clip: the hand that reaches
            // for the hilt is only there in the finished frame, the one on screen.
            var lastBlade = blade.position;
            var biggestJump = 0f;
            var handGap = float.PositiveInfinity;
            var finished = combat.gameObject.AddComponent<FinishedFrame>();
            finished.Seen = () =>
            {
                biggestJump = Mathf.Max(biggestJump, (blade.position - lastBlade).magnitude);
                lastBlade = blade.position;
                if (rig.HoldR.HasValue && rig.Direct.Time <= combat.DrawGrabTime())
                    handGap = Vector3.Distance(rig.WristR.TransformPoint(rig.HoldR.Value.position), blade.position);
            };
            var drawStart = Time.time;
            var sampledDraw = 0;
            // Check the current pose before yielding: the next Update can already
            // have selected Attack1 while the last rendered pose is still Draw.
            while (combat.CurrentClip == PlayerCombat.ClipAction.Draw && Time.time - drawStart < 5f)
            {
                if (rig.Direct.Weight >= 1f)
                {
                    Assert.That(rig.Direct.Current, Is.SameAs(rig.DrawSword));
                    sampledDraw++;
                    var err = PoseError(rig, true);
                    Assert.That(err, Is.LessThan(0.05f), "draw bones are the clip's: " + _worstBone);
                }

                var shield = ShieldPosition();
                biggestTransfer = Mathf.Max(biggestTransfer, Vector3.Distance(shield, previousShield));
                previousShield = shield;
                biggestTwist = Mathf.Max(biggestTwist, Quaternion.Angle(previousBlade, blade.rotation));
                previousBlade = blade.rotation;
                yield return null;
            }
            Object.Destroy(finished);
            Assert.That(sampledDraw, Is.Positive, "draw must reach its authored pose");
            Debug.Log($"Sword draw: biggest blade step {biggestJump * 1000f:F1} mm a frame at 240 a second, palm {handGap * 1000f:F1} mm from the hilt at the grab");

            log.AppendLine($"draw: grab at {F(combat.DrawGrabTime())} s, biggest blade step per frame {F(biggestJump)} m, palm {F(handGap)} m from the hilt at the grab");
            Assert.That(biggestJump, Is.LessThan(0.05f), "the sword never leaps into the hand");
            Assert.That(handGap, Is.LessThan(0.02f), "the palm closes on the hilt where it hangs");
            log.AppendLine($"draw: biggest shield step {F(biggestTransfer)} m, blade angle {F(biggestTwist)} deg");
            Assert.That(biggestTransfer, Is.LessThan(0.4f), "shield should travel around the shoulder");
            Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Drawn));
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Attack1), "the queued swing follows the draw");
            Assert.That(blade.parent.name, Is.Not.EqualTo("Bainha"), "the sword is in the hand");
            Assert.That(motor.Rooted(), Is.True, "the hero stands while the swing plays");

            // Press again during the first swing: the second follows it.
            yield return new WaitForSeconds(0.4f);
            PlayerInputReader.ScriptedAttackPress = true;
            yield return new WaitForSeconds(rig.BasicAttack1.Duration - 0.2f);
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Attack2));
            yield return new WaitForSeconds(0.3f);
            Assert.That(rig.Direct.Current, Is.EqualTo(rig.BasicAttack2));
            var attackError = PoseError(rig, true);
            log.AppendLine($"attack 2: pose error {F(attackError)} deg");
            Assert.That(attackError, Is.LessThan(0.05f));
            // And again: the third, the last one.
            PlayerInputReader.ScriptedAttackPress = true;
            yield return new WaitForSeconds(rig.BasicAttack2.Duration);
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Attack3));
            Assert.That(rig.Direct.Current, Is.EqualTo(rig.BasicAttack3));
            attackError = PoseError(rig, true);
            log.AppendLine($"attack 3: pose error {F(attackError)} deg");
            Assert.That(attackError, Is.LessThan(0.05f));
            yield return new WaitForSeconds(rig.BasicAttack3.Duration);
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.None), "no press, the combo ends");

            // The sheathe button puts the sword back.
            yield return new WaitForSeconds(0.3f);
            PlayerInputReader.ScriptedSheathePress = true;
            yield return null;
            yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Sheathe));
            yield return new WaitForSeconds(rig.SheatheSword.Duration + 0.2f);
            Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Sheathed));
            Assert.That(blade.parent.name, Is.EqualTo("Bainha"));
            log.AppendLine($"sheathe: release at {F(combat.SheatheReleaseTime())} s");

            var folder = Path.Combine(Application.dataPath, "..", "Logs", "animacoes");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "fluxo.txt"), log.ToString());
        }
    }
}
