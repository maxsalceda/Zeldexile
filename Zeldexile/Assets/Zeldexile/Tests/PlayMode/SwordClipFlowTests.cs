using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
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
        private PrototypeWorld _world;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Clear the previous circuit and its player before driving the island.
            UnityEngine.SceneManagement.SceneManager.LoadScene("Prototype");
            yield return null;
            _world = Object.FindAnyObjectByType<PrototypeWorld>();
            Assert.That(_world, Is.Not.Null);
            yield return new WaitForSeconds(1f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PlayerInputReader.ScriptedMove = null;
            PlayerInputReader.ScriptedSprint = false;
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

        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Largest angle between the hero's bones and the clip's pose at the layer's current time.</summary>
        private static float PoseError(CharacterRig rig)
        {
            var direct = rig.Direct;
            var skeleton = direct.Skeleton;
            var rotations = new Quaternion[skeleton.Bones.Count];
            for (var i = 0; i < rotations.Length; i++) rotations[i] = skeleton.Bones[i].localRotation;
            direct.Current.Sample(direct.Time, direct.Current == rig.Sprint, rotations, out _);
            var worst = 0f;
            for (var i = 0; i < rotations.Length; i++)
                worst = Mathf.Max(worst, Quaternion.Angle(rotations[i], skeleton.Bones[i].localRotation));
            return worst;
        }

        /// <summary>
        /// The heavy attack plays the capture bone for bone, its steps really move the hero, and the foot under the
        /// first cut stays planted. A basic swing pressed meanwhile follows it.
        /// </summary>
        [UnityTest]
        public IEnumerator HeavyStepsIntoTheCutOnPlantedFeet()
        {
            var combat = _world.Player.GetComponent<PlayerCombat>();
            var rig = combat.Rig;
            Assert.That(rig.HeavyAttack, Is.Not.Null);
            Assert.That(rig.HeavyAttack.Strikes.Count, Is.EqualTo(2), "a falling cut and a backhand");
            PlayerInputReader.ScriptedHeavyPress = PlayerInputReader.ScriptedHeavyRelease = true;
            var limit = Time.time + 6f;
            while (combat.CurrentClip != PlayerCombat.ClipAction.Heavy && Time.time < limit) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Heavy), "the heavy follows the draw");

            var from = combat.transform.position;
            var ahead = combat.transform.forward;
            var cut = rig.HeavyAttack.Strikes[0];
            Vector3? planted = null;
            float slip = 0f, error = 0f;
            var pressed = false;
            while (combat.CurrentClip == PlayerCombat.ClipAction.Heavy && Time.time < limit + 4f)
            {
                // Read what the last frame drew, before this frame's clips run.
                var t = rig.Direct.Current == rig.HeavyAttack ? rig.Direct.Time : 0f;
                if (t > 0.3f && rig.Direct.Weight >= 1f) error = Mathf.Max(error, PoseError(rig));
                if (t > cut - 0.03f && t < cut + 0.15f)
                {
                    var toes = rig.ToesL.position;
                    planted ??= toes;
                    slip = Mathf.Max(slip, Vector3.ProjectOnPlane(toes - planted.Value, Vector3.up).magnitude);
                }
                if (!pressed && t > cut + 0.3f) pressed = PlayerInputReader.ScriptedAttackPress = true;
                yield return null;
            }

            var walked = Vector3.Dot(combat.transform.position - from, ahead);
            Debug.Log($"Heavy: {F(rig.HeavyAttack.Duration)} s, cuts {string.Join(" ", rig.HeavyAttack.Strikes.Select(F))}, walked {F(walked)} m, slip {F(slip)} m, pose {F(error)} deg");
            Assert.That(error, Is.LessThan(0.05f), "heavy bones are the clip's");
            Assert.That(planted, Is.Not.Null);
            Assert.That(slip, Is.LessThan(0.06f), "the lead foot holds under the cut");
            Assert.That(walked, Is.InRange(0.8f, 1.9f), "the steps of the capture move the hero");
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Attack1), "the queued swing follows the heavy");
        }

        /// <summary>A jump out of the heavy attack takes the boots along and cancels the cuts still to come.</summary>
        [UnityTest]
        public IEnumerator JumpLeavesTheHeavyWithBothFeet()
        {
            var combat = _world.Player.GetComponent<PlayerCombat>();
            var rig = combat.Rig;
            PlayerInputReader.ScriptedHeavyPress = PlayerInputReader.ScriptedHeavyRelease = true;
            var limit = Time.time + 6f;
            while (combat.CurrentClip != PlayerCombat.ClipAction.Heavy && Time.time < limit) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Heavy));
            yield return new WaitForSeconds(0.75f);
            var ground = Mathf.Min(rig.AnkleL.position.y, rig.AnkleR.position.y);
            PlayerInputReader.ScriptedJump = true;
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
            yield return null;
            var sprintError = PoseError(rig);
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
            var lastBlade = blade.position;
            var biggestJump = 0f;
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
                    var err = PoseError(rig);
                    Assert.That(err, Is.LessThan(0.05f), "draw bones are the clip's");
                }

                var shield = ShieldPosition();
                biggestTransfer = Mathf.Max(biggestTransfer, Vector3.Distance(shield, previousShield));
                previousShield = shield;
                biggestTwist = Mathf.Max(biggestTwist, Quaternion.Angle(previousBlade, blade.rotation));
                previousBlade = blade.rotation;
                biggestJump = Mathf.Max(biggestJump, (blade.position - lastBlade).magnitude);
                lastBlade = blade.position;
                yield return null;
            }
            Assert.That(sampledDraw, Is.Positive, "draw must reach its authored pose");

            log.AppendLine($"draw: grab at {F(combat.DrawGrabTime())} s, biggest blade step per frame {F(biggestJump)} m");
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
            var attackError = PoseError(rig);
            log.AppendLine($"attack 2: pose error {F(attackError)} deg");
            Assert.That(attackError, Is.LessThan(0.05f));
            yield return new WaitForSeconds(rig.BasicAttack2.Duration);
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
