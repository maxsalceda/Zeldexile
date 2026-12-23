using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The arms of the trot (2.8 m/s) and the run (4 m/s): a runner's swing, the same on both sides, opposite the
    /// legs, the elbow opening behind the back and folding in front, the shoulders turning and rising with the arms
    /// and against the pelvis, and the fist clear of the hilt at the left hip and of the satchel at the right; with
    /// the sword in hand, the sword arm swings against the free fist; steps of the stick change the arms over several
    /// frames, never at once. Limits come from the Windows build (GaitBench, "-zxgait", with
    /// "-zxarmado -zxsemescudo" for the sword) before and after the swing was rebuilt; see each assert.
    /// </summary>
    public sealed class RunningArmsTests
    {
        private static readonly float[] Tilts = { 0.75f, 1f };

        [UnityTest]
        public IEnumerator SwingLikeARunner([ValueSource(nameof(Tilts))] float tilt) =>
            HeroRunway.Run(tilt, false, (motor, rig) => Measure(motor, rig, tilt), maxFrames: 320);

        // Steps of the stick, the common case in play: the speed crosses the blend from the walking arms to the
        // runner's in two frames, and the arms must not change pose at once.
        [UnityTest]
        public IEnumerator StepsOfTheStickKeepTheArmsWhole() => HeroRunway.Run(0.5f, false, Steps, maxFrames: 900);

        // A run that ends on a wall: the runner's arms must be gone when the hero is back on his feet.
        [UnityTest]
        public IEnumerator LettingGoOfAWallDropsTheArms() => HeroRunway.Run(1f, false, LetGo, maxFrames: 900);

        // The sword drawn and the shield put away: the left fist runs free beside the carried sword.
        [UnityTest]
        public IEnumerator SwordInHandSwingsWithTheFreeFist()
        {
            var attack = PlayerInputReader.ScriptedAttackPress;
            try
            {
                yield return HeroRunway.Run(1f, false, Armed, maxFrames: 900);
            }
            finally
            {
                PlayerInputReader.ScriptedAttackPress = attack;
            }
        }

        private sealed class Arm
        {
            public readonly List<float> Pitch = new(), Swing = new(), Thigh = new(), Elbow = new(), Reach = new(), Clavicle = new();
            public float Midline = float.MaxValue, Hilt = float.MaxValue, Satchel = float.MaxValue;
            public string Closest = "";
            public readonly Transform Collar, Shoulder, Joint, Wrist, Leg, Knee;
            public readonly Transform[] Hand;
            public readonly float Sign;

            public Arm(CharacterRig rig, bool left)
            {
                Sign = left ? -1f : 1f;
                Collar = left ? rig.ClavicleL : rig.ClavicleR;
                Shoulder = left ? rig.ArmL : rig.ArmR;
                Joint = left ? rig.ElbowL : rig.ElbowR;
                Wrist = left ? rig.WristL : rig.WristR;
                Leg = left ? rig.LegL : rig.LegR;
                Knee = left ? rig.KneeL : rig.KneeR;
                var skeleton = rig.Direct.Skeleton;
                var prefix = left ? "Left" : "Right";
                Hand = new[] { Wrist, skeleton.Bones[skeleton.IndexOf(prefix + "HandMiddle1")],
                    skeleton.Bones[skeleton.IndexOf(prefix + "HandMiddle4")] };
            }

            public float Span(List<float> values) => values.Max() - values.Min();
        }

        // Positive when the right shoulder leads, seen from above in the heading frame.
        private static float ShoulderLine(CharacterRig rig, Vector3 fwd, Vector3 side)
        {
            var d = rig.ArmR.position - rig.ArmL.position;
            return Mathf.Atan2(Vector3.Dot(d, fwd), Vector3.Dot(d, side)) * Mathf.Rad2Deg;
        }

        private static float Pitch(Transform shoulder, Transform elbow, Vector3 fwd)
        {
            var upper = elbow.position - shoulder.position;
            return Mathf.Atan2(Vector3.Dot(upper, fwd), -upper.y) * Mathf.Rad2Deg;
        }

        private static float Correlation(IReadOnlyList<float> a, IReadOnlyList<float> b)
        {
            float ma = a.Average(), mb = b.Average();
            float ab = 0f, aa = 0f, bb = 0f;
            for (var i = 0; i < a.Count; i++)
            {
                ab += (a[i] - ma) * (b[i] - mb);
                aa += (a[i] - ma) * (a[i] - ma);
                bb += (b[i] - mb) * (b[i] - mb);
            }
            return ab / Mathf.Sqrt(aa * bb);
        }

        // Share of the stride the elbow spends within 5 degrees of its deepest fold.
        private static float Folded(Arm arm)
        {
            float top = arm.Elbow.Max() - 5f;
            return arm.Elbow.Count(e => e > top) / (float)arm.Elbow.Count;
        }

        private static IEnumerator Armed(PlayerMotor motor, CharacterRig rig)
        {
            var animator = motor.GetComponent<CharacterAnimator>();
            var combat = motor.GetComponent<PlayerCombat>();
            // He starts with empty hands.
            motor.Character.TakeUpArms();
            motor.Character.Unequip(GearKind.Shield);
            for (var i = 0; i < 10; i++) yield return null;
            PlayerInputReader.ScriptedAttackPress = true;
            // The draw and the swing after it root the hero; then he runs with the sword in hand.
            for (var i = 0; i < 400 && (combat.CurrentClip != PlayerCombat.ClipAction.None || !animator.Armed); i++)
                yield return null;
            Assert.That(animator.Armed, Is.True, "The sword was not drawn.");
            for (var i = 0; i < 100; i++) yield return null;
            float speed = new Vector2(motor.Velocity.x, motor.Velocity.z).magnitude;
            Assert.That(speed, Is.EqualTo(4f).Within(0.2f));
            List<float> sword = new(), free = new(), line = new();
            for (var i = 0; i < 170; i++)
            {
                yield return null;
                Assert.That(animator.Armed && !animator.ShieldInHand, Is.True, "The sword must stay in hand, the shield away.");
                var fwd = Vector3.ProjectOnPlane(motor.transform.forward, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up, fwd);
                sword.Add(Pitch(rig.ArmR, rig.ElbowR, fwd));
                free.Add(Pitch(rig.ArmL, rig.ElbowL, fwd));
                line.Add(ShoulderLine(rig, fwd, side));
            }
            float opposed = Correlation(sword, free), turned = Correlation(line, sword);
            Debug.Log($"Running with the sword ({speed:F2} m/s): sword arm [{sword.Min():F1};{sword.Max():F1}]" +
                      $" free fist [{free.Min():F1};{free.Max():F1}] r(sword, free) {opposed:F3} r(shoulder line, sword) {turned:F3}");
            // Build: -0.973 (with the carried sword still on the capture's clock: -0.376, a fifth of a stride off
            // the free fist).
            Assert.That(opposed, Is.LessThan(-0.9f), "The sword arm swings against the free fist.");
            // Build: 0.987 (on the capture's clock: 0.428, the shoulders 117 ms ahead of the sword arm).
            Assert.That(turned, Is.GreaterThan(0.95f), "The shoulders turn with the sword arm.");
        }

        private static IEnumerator LetGo(PlayerMotor motor, CharacterRig rig)
        {
            var wall = new GameObject("Running arms wall");
            wall.transform.SetParent(motor.transform.parent, false);
            wall.transform.localPosition = new Vector3(0f, 4.5f, 10f);
            wall.AddComponent<BoxCollider>().size = new Vector3(9f, 9f, 8f);
            Physics.SyncTransforms();
            float Elbow(Transform shoulder, Transform elbow, Transform wrist) =>
                Vector3.Angle(elbow.position - shoulder.position, wrist.position - elbow.position);
            float running = 0f;
            for (var i = 0; i < 300 && motor.Current != PlayerMotor.State.Climbing; i++)
            {
                running = Mathf.Max(running, new Vector2(motor.Velocity.x, motor.Velocity.z).magnitude);
                yield return null;
            }
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Climbing));
            Assert.That(running, Is.GreaterThan(3.5f), "He must reach the wall at a run.");
            for (var i = 0; i < 45; i++) yield return null;
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 30; i++) yield return null;
            Object.Destroy(wall);
            for (var i = 0; i < 200 && motor.Current != PlayerMotor.State.Grounded; i++) yield return null;
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Grounded));
            float first = 0f, worst = 0f;
            for (var i = 0; i < 24; i++)
            {
                float bend = Mathf.Max(Elbow(rig.ArmL, rig.ElbowL, rig.WristL), Elbow(rig.ArmR, rig.ElbowR, rig.WristR));
                if (i == 0) first = bend;
                worst = Mathf.Max(worst, bend);
                yield return null;
            }
            Debug.Log($"Letting go of the wall after a run at {running:F1} m/s: elbow {first:F1} on landing, at most {worst:F1} degrees after");
            // Frozen at the share of the run up, the arms folded back up on landing before they dropped.
            Assert.That(worst, Is.LessThan(first + 8f), "The arms rose into the runner's pose on standing still.");
        }

        private static IEnumerator Steps(PlayerMotor motor, CharacterRig rig)
        {
            motor.transform.parent.GetComponent<BoxCollider>().size = new Vector3(16f, 1f, 150f);
            var joints = new[] { rig.ClavicleL, rig.ArmL, rig.ElbowL, rig.WristL, rig.ClavicleR, rig.ArmR, rig.ElbowR, rig.WristR };
            // The first animated frame leaves the bind pose: start counting after it.
            yield return null;
            var last = joints.Select(j => j.localRotation).ToArray();
            // Stick tilt and frames held: walk (1.6 m/s), trot (2.8), run (4), stop, 2.4 m/s (inside the blend),
            // stop, the run straight from rest, stop.
            var program = new (float tilt, int frames)[]
                { (0.5f, 120), (0.75f, 90), (1f, 90), (0f, 60), (0.667f, 120), (0f, 60), (1f, 90), (0f, 60) };
            float overall = 0f;
            string at = "";
            foreach (var (tilt, frames) in program)
            {
                PlayerInputReader.ScriptedMove = Vector2.up * tilt;
                float worst = 0f;
                string which = "";
                for (var i = 0; i < frames; i++)
                {
                    yield return null;
                    for (var j = 0; j < joints.Length; j++)
                    {
                        float turn = Quaternion.Angle(last[j], joints[j].localRotation);
                        last[j] = joints[j].localRotation;
                        if (turn > worst) (worst, which) = (turn, $"{joints[j].name} frame {i}");
                    }
                }
                Debug.Log($"Step to tilt {tilt:F3}: the arm joints turn at most {worst:F2} degrees a frame ({which})");
                if (worst > overall) (overall, at) = (worst, $"stepping to tilt {tilt:F3}, {which}");
            }
            // Build (GaitBench): 7.2 degrees a frame at worst, from rest into the run; 6.2 to 6.5 from the walk to
            // the trot and 4.5 to 5.2 into a stop (before: 13.6 from the walk to the trot, 12.0 and 13.3 into a stop,
            // as the walking arms and the runner's traded places in two frames; 10.8 before the runner's arms existed).
            Assert.That(overall, Is.LessThan(12f), $"An arm joint jumped {overall:F1} degrees in one frame, {at}.");
        }

        // Vertices of the stowed sword (hilt and scabbard) or of the satchel, read once in their own frames.
        private static List<(Transform frame, Vector3[] points)> Gear(CharacterRig rig, bool sword)
        {
            var found = new List<(Transform, Vector3[])>();
            foreach (var filter in rig.GetComponentsInChildren<MeshFilter>(false))
            {
                var renderer = filter.GetComponent<Renderer>();
                if (filter.sharedMesh == null || renderer == null || !renderer.enabled
                    || filter.name.Contains("Fita") || filter.name.Contains("Suspens")) continue;
                bool match = false;
                for (var node = filter.transform; node != null && node != rig.transform; node = node.parent)
                    match |= sword ? node.name == "Bainha" || node.name == "Arma equipada"
                        : node.name.Contains("Bolsa");
                // The hidden parts of the imported body carry no CPU copy; the gear is built at runtime.
                if (match && filter.sharedMesh.isReadable) found.Add((filter.transform, filter.sharedMesh.vertices));
            }
            return found;
        }

        private static float Gap(List<(Transform frame, Vector3[] points)> gear, Transform[] hand, out int joint, out Vector3 point)
        {
            float best = float.MaxValue;
            joint = 0;
            point = Vector3.zero;
            foreach (var (frame, points) in gear)
            foreach (var v in points)
            {
                var p = frame.TransformPoint(v);
                for (var j = 0; j < hand.Length; j++)
                {
                    float d = (p - hand[j].position).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    joint = j;
                    point = p;
                }
            }
            return Mathf.Sqrt(best);
        }

        // Where the fist came closest, in the pelvis frame (x right, y up, z ahead), for the log.
        private static string Where(CharacterRig rig, Arm arm, int joint, Vector3 point) =>
            System.FormattableString.Invariant(
                $"arm {arm.Pitch[^1]:F1} {(arm.Pitch.Count > 1 && arm.Pitch[^1] < arm.Pitch[^2] ? "going back" : "coming forward")} elbow {arm.Elbow[^1]:F1} {(joint == 0 ? "wrist" : joint == 1 ? "knuckle" : "fingertip")} at {rig.Hips.InverseTransformPoint(arm.Hand[joint].position):F3} gear {rig.Hips.InverseTransformPoint(point):F3}");

        private static IEnumerator Measure(PlayerMotor motor, CharacterRig rig, float tilt)
        {
            Assert.That(rig.Direct, Is.Not.Null);
            // He starts with nothing on him: the fists are measured against the sword he would carry.
            motor.Character.TakeUpArms();
            var arms = new[] { new Arm(rig, true), new Arm(rig, false) };
            // He starts with empty hands; the sword hangs at the hip once it is his.
            motor.Character.TakeUpArms();
            // Reach the speed and let the opening stride settle; then about four strides.
            for (var i = 0; i < 100; i++) yield return null;
            var sword = Gear(rig, true);
            var satchel = Gear(rig, false);
            Assert.That(sword, Is.Not.Empty, "The stowed sword hangs at the left hip.");
            // Only a body with a satchel (the old one) has it at the right hip; Kaya starts without accessories.
            Assert.That(satchel.Count > 0, Is.EqualTo(rig.Bag != null), "The satchel hangs at the right hip.");
            float speed = new Vector2(motor.Velocity.x, motor.Velocity.z).magnitude;
            var line = new List<float>();
            List<float> hips = new(), chest = new();
            for (var i = 0; i < 170; i++)
            {
                yield return null;
                var body = motor.transform;
                var fwd = Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up, fwd);
                var shoulders = (rig.ArmL.position + rig.ArmR.position) * 0.5f;
                var pelvis = rig.Hips.position;
                line.Add(ShoulderLine(rig, fwd, side));
                float Turn(Transform t) => Mathf.DeltaAngle(0f, (Quaternion.Inverse(body.rotation) * t.rotation).eulerAngles.y);
                hips.Add(Turn(rig.Hips));
                chest.Add(Turn(rig.Chest));
                foreach (var arm in arms)
                {
                    var upper = arm.Joint.position - arm.Shoulder.position;
                    var lower = arm.Wrist.position - arm.Joint.position;
                    var thigh = arm.Knee.position - arm.Leg.position;
                    arm.Clavicle.Add(Mathf.DeltaAngle(0f, arm.Collar.localEulerAngles.z));
                    arm.Pitch.Add(Mathf.Atan2(Vector3.Dot(upper, fwd), -upper.y) * Mathf.Rad2Deg);
                    arm.Swing.Add(Mathf.Asin(Mathf.Clamp(Vector3.Dot(upper.normalized, fwd), -1f, 1f)) * Mathf.Rad2Deg);
                    arm.Thigh.Add(Mathf.Atan2(Vector3.Dot(thigh, fwd), -thigh.y) * Mathf.Rad2Deg);
                    arm.Elbow.Add(Vector3.Angle(upper, lower));
                    arm.Reach.Add(Vector3.Dot(arm.Wrist.position - arm.Leg.position, fwd));
                    foreach (var joint in arm.Hand)
                    {
                        // Distance from the body's midline on the hand's own side: negative once crossed.
                        float h = Mathf.InverseLerp(pelvis.y, shoulders.y, joint.position.y);
                        var axis = Vector3.LerpUnclamped(pelvis, shoulders, h);
                        arm.Midline = Mathf.Min(arm.Midline, Vector3.Dot(joint.position - axis, side) * arm.Sign);
                    }
                }
                float hilt = Gap(sword, arms[0].Hand, out var jl, out var pl);
                if (hilt < arms[0].Hilt) (arms[0].Hilt, arms[0].Closest) = (hilt, Where(rig, arms[0], jl, pl));
                float bag = Gap(satchel, arms[1].Hand, out var jr, out var pr);
                if (bag < arms[1].Satchel) (arms[1].Satchel, arms[1].Closest) = (bag, Where(rig, arms[1], jr, pr));
            }

            var running = tilt >= 1f;
            var left = arms[0];
            var right = arms[1];
            foreach (var arm in arms)
            {
                string name = arm.Sign < 0f ? "left" : "right";
                float swing = arm.Span(arm.Pitch), bend = arm.Elbow.Average();
                int back = arm.Pitch.IndexOf(arm.Pitch.Min()), ahead = arm.Pitch.IndexOf(arm.Pitch.Max());
                Debug.Log($"Running arms {tilt:F2} ({speed:F2} m/s) {name}: swing {swing:F1} [{arm.Pitch.Min():F1};{arm.Pitch.Max():F1}]" +
                          $" elbow {bend:F1} ({arm.Elbow.Min():F1}..{arm.Elbow.Max():F1}) behind {arm.Elbow[back]:F1} ahead {arm.Elbow[ahead]:F1}" +
                          $" folded {Folded(arm):P0} clavicle {arm.Span(arm.Clavicle):F1}" +
                          $" wrist [{arm.Reach.Min():F3};{arm.Reach.Max():F3}] r(thigh) {Correlation(arm.Pitch, arm.Thigh):F3}" +
                          $" midline {arm.Midline:F3} " + (arm.Sign < 0f ? $"hilt {arm.Hilt:F3}" : $"satchel {arm.Satchel:F3}") + $" ({arm.Closest})");
            }
            Debug.Log($"Running arms {tilt:F2}: r(shoulder line, right arm) {Correlation(line, arms[1].Pitch):F3}" +
                      $" r(chest, pelvis) {Correlation(chest, hips):F3} pelvis [{hips.Min():F1};{hips.Max():F1}]");
            foreach (var arm in arms)
            {
                string name = arm.Sign < 0f ? "left" : "right";
                float bend = arm.Elbow.Average(), breath = arm.Span(arm.Elbow);
                int back = arm.Pitch.IndexOf(arm.Pitch.Min()), ahead = arm.Pitch.IndexOf(arm.Pitch.Max());
                // Build: 96.5 and 96.7 degrees on average at 4 m/s, 74 to 109 (before: the right elbow stayed
                // within 86-94); 92.1 and 92.3 at 2.8 m/s, 66 to 104.
                Assert.That(bend, Is.InRange(running ? 75f : 55f, running ? 105f : 95f), $"Mean {name} elbow.");
                // Build: 35 degrees per stride at 4 m/s and 38 at 2.8 (before: 8 and 12 on the right).
                Assert.That(breath, Is.GreaterThan(20f), $"The {name} elbow must breathe through the stride.");
                Assert.That(arm.Elbow[back] + 20f, Is.LessThan(arm.Elbow[ahead]), $"The {name} elbow opens behind, folds ahead.");
                // Build: -0.974 and -0.975 at 4 m/s, -0.955 and -0.958 at 2.8 m/s; the arm swings against its own thigh.
                Assert.That(Correlation(arm.Pitch, arm.Thigh), Is.LessThan(-0.85f), $"The {name} arm moves with its own leg.");
                // Build: the wrist goes 7.3 and 7.4 cm behind the hip joint at 4 m/s, 6.2 and 6.0 at 2.8 (before,
                // the right one never got behind it at 4 m/s), and 36 to 42 cm ahead.
                Assert.That(arm.Reach.Min(), Is.LessThan(running ? -0.05f : -0.03f), $"The {name} fist passes behind the hip.");
                Assert.That(arm.Reach.Max(), Is.GreaterThan(0.25f), $"The {name} fist rises ahead.");
                // Build: the fist stops 4.0 to 4.3 cm short of the midline.
                Assert.That(arm.Midline, Is.GreaterThan(0f), $"The {name} hand crossed the midline.");
                // Build: within 5 degrees of its fold for 36 to 42 % of the stride (before: 63 to 68 %, a plateau
                // ahead broken only by the opening behind).
                Assert.That(Folded(arm), Is.LessThan(0.55f), $"The {name} elbow holds still ahead.");
                // Build: the clavicle rises at both ends of the swing and settles as the arm passes the hip, over
                // 6 degrees (before: 1.4 to 1.6, still).
                Assert.That(arm.Span(arm.Clavicle), Is.GreaterThan(4f), $"The {name} shoulder never rises or settles.");
            }
            // Build: 0.999 at 2.8 m/s and 0.998 at 4 (with the chest on the capture's clock: 0.880 and 0.706, the
            // shoulders 50 and 83 ms behind the fist).
            Assert.That(Correlation(line, right.Pitch), Is.GreaterThan(0.95f), "The shoulders turn with the arms.");
            // Build: -1.000 at 2.8 m/s and -0.996 at 4, the pelvis turning with the forward thigh on the arms' clock
            // (on the stride's own phase: -0.60 and -0.46, the pelvis 117 ms behind the chest).
            Assert.That(Correlation(chest, hips), Is.LessThan(-0.9f), "The chest turns against the pelvis.");
            // Build: the swings differ by 0.1-0.2 % (before: 12 to 14 %, the two arms swinging about centres 8
            // to 23 degrees apart).
            // Measured fore and aft only: the left arm also opens sideways to pass the hilt at the waist.
            Assert.That(Mathf.Abs(left.Span(left.Swing) - right.Span(right.Swing)) / Mathf.Max(left.Span(left.Swing), right.Span(right.Swing)),
                Is.LessThan(0.1f), "Both arms swing alike.");
            Assert.That(Mathf.Abs(left.Swing.Average() - right.Swing.Average()), Is.LessThan(5f), "Both arms swing about the same angle.");
            // Build: 2.5 cm from the hilt at the closest at 2.8 m/s and 3.5 at 4, passing over the pommel (before:
            // 0.2 cm, the fist ran over it); 11 to 15 cm from the satchel.
            Assert.That(left.Hilt, Is.GreaterThan(0.015f), "The left fist hits the stowed sword.");
            Assert.That(right.Satchel, Is.GreaterThan(0.05f), "The right fist hits the satchel.");
        }
    }
}
