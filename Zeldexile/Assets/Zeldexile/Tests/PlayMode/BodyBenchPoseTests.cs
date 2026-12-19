using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The body bench (-zxcorpo) holds its own pose table through <see cref="MotionClip.Still"/> and its leg hold
    /// (<see cref="BodyBenchLegs"/>). These checks run that table on the game's hero: every pose shows the angles it
    /// asks for, lands on the side and sign its name says, keeps the planted boots on the floor and the hero in place,
    /// the neutral stance has straight knees, and the animator lets go afterwards. The stage seats the hero on his
    /// controller's skin like the game, and the closes keep their regions inside the frame.
    /// </summary>
    public sealed class BodyBenchPoseTests
    {
        [UnityTest]
        public IEnumerator BenchPosesShowWhatTheirNamesSay() =>
            HeroRunway.Run(0f, false, (motor, rig) => Flatten(Bench(motor, rig)), maxFrames: 2600);

        /// <summary>
        /// The bench stage seats the hero like the game: dropped from 0.13 m, the controller rests on its skin, the
        /// rig's ground plane meets the floor and the animator's own neutral legs stand straight. Put inside the skin
        /// (0.06 m, the first bench stage) the capsule stays there and the rig sinks, which bends both knees.
        /// </summary>
        [UnityTest]
        public IEnumerator BenchStageSeatsTheHeroOnTheFloor() =>
            HeroRunway.Run(0f, false, (motor, rig) => Flatten(Stage(motor, rig)), maxFrames: 600);

        /// <summary>
        /// Every close keeps its region whole in the open stance the bench shoots them in: the boot from the sole to
        /// the trouser seam above the folded cuff, knees, hips, trunk, nape, shoulders, elbows, forearms and hands.
        /// </summary>
        [UnityTest]
        public IEnumerator CloseFramingsKeepTheirRegionsWhole() =>
            HeroRunway.Run(0f, false, (motor, rig) => Flatten(Framing(motor, rig)), maxFrames: 400);

        [Test]
        public void UnknownPoseNamesAreRejected()
        {
            Assert.That(BodyBench.TryGetPose("nao-existe", out _), Is.False);
            Assert.That(BodyBench.PoseNames, Has.Count.GreaterThanOrEqualTo(30));
            foreach (var name in BodyBench.PoseNames) Assert.That(BodyBench.TryGetPose(name, out _), Is.True, name);
        }

        /// <summary>The runway steps one enumerator per LateUpdate; this walks the nested holds inside it.</summary>
        private static IEnumerator Flatten(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext()) stack.Pop();
                else if (top.Current is IEnumerator inner) stack.Push(inner);
                else yield return top.Current;
            }
        }

        private static IEnumerator Framing(PlayerMotor motor, CharacterRig rig)
        {
            var animator = motor.GetComponent<CharacterAnimator>();
            for (var i = 0; i < 40; i++) yield return null;
            Assert.That(Physics.Raycast(motor.transform.position + Vector3.up, Vector3.down, out var ground, 3f), Is.True, "No runway under the hero.");
            var legs = motor.gameObject.AddComponent<BodyBenchLegs>();
            legs.Rig = rig;
            legs.FloorY = ground.point.y;
            var stance = BodyBench.Stance();
            animator.PreviewClip = MotionClip.Still(stance);
            animator.PreviewTime = 0f;
            legs.Held = stance;
            for (var i = 0; i < 50; i++) yield return null;

            var camera = new GameObject("Bench framing camera").AddComponent<Camera>();
            camera.enabled = false;
            try
            {
                var framings = BodyBench.Framings(rig, camera, motor.transform.eulerAngles.y, false);
                Assert.That(framings.Count, Is.GreaterThanOrEqualTo(30), "Closes without kept points.");
                Assert.That(framings.Exists(f => f.group == "bota"), Is.True);
                foreach (var (group, view, margin) in framings)
                    Assert.That(margin, Is.GreaterThan(0.035f), $"{group} ({view}) leaves its region at {margin:F3} of the frame.");
            }
            finally
            {
                Object.Destroy(camera.gameObject);
            }

            animator.PreviewClip = null;
            legs.Held = null;
            yield return null;
        }

        private static IEnumerator Stage(PlayerMotor motor, CharacterRig rig)
        {
            var animator = motor.GetComponent<CharacterAnimator>();
            for (var i = 0; i < 40; i++) yield return null;
            var root = motor.transform;
            Assert.That(Physics.Raycast(root.position + Vector3.up, Vector3.down, out var ground, 3f), Is.True, "No runway under the hero.");
            var floor = ground.point;
            Assert.That(Mathf.Abs(BodyBench.SupportGap(rig, floor.y)), Is.LessThan(0.003f), "The runway does not seat the hero on its skin.");
            Assert.That(BodyBench.TryGetPose("neutra", out var neutral), Is.True);
            animator.PreviewClip = MotionClip.Still(neutral);
            animator.PreviewTime = 0f;
            float Knee(Transform leg, Transform knee, Transform ankle) =>
                Vector3.Angle(knee.position - leg.position, ankle.position - knee.position);

            BodyBench.Seat(motor, floor, root.rotation, 0.06f);
            for (var i = 0; i < 45; i++) yield return null;
            var sunk = BodyBench.SupportGap(rig, floor.y);
            var bent = Knee(rig.LegL, rig.KneeL, rig.AnkleL);
            BodyBench.Seat(motor, floor, root.rotation);
            for (var i = 0; i < 45; i++) yield return null;
            var gap = BodyBench.SupportGap(rig, floor.y);
            var kneeL = Knee(rig.LegL, rig.KneeL, rig.AnkleL);
            var kneeR = Knee(rig.LegR, rig.KneeR, rig.AnkleR);
            Debug.Log($"Bench stage: inside the skin the rig plane sits {sunk * 1000f:F1} mm from the floor (left knee {bent:F1}); " +
                      $"dropped from 0.13 m, {gap * 1000f:F1} mm (knees {kneeL:F1}/{kneeR:F1})");
            Assert.That(sunk, Is.LessThan(-0.01f), "Inside the skin the capsule was expected to stay where it was put.");
            Assert.That(Mathf.Abs(gap), Is.LessThan(0.003f), "Dropped from 0.13 m the capsule should rest on its skin.");
            Assert.That(kneeL, Is.LessThan(10f));
            Assert.That(kneeR, Is.LessThan(10f));
            animator.PreviewClip = null;
            yield return null;
        }

        private static IEnumerator Bench(PlayerMotor motor, CharacterRig rig)
        {
            var animator = motor.GetComponent<CharacterAnimator>();
            Assert.That(animator, Is.Not.Null);
            for (var i = 0; i < 40; i++) yield return null;
            var root = motor.transform;
            var home = root.position;
            Assert.That(Physics.Raycast(root.position + Vector3.up, Vector3.down, out var ground, 3f), Is.True, "No runway under the hero.");
            var floor = ground.point.y;
            var standing = rig.Hips.position.y - floor;
            var legs = motor.gameObject.AddComponent<BodyBenchLegs>();
            legs.Rig = rig;
            legs.FloorY = floor;

            float Right(Vector3 v) => Vector3.Dot(v, root.right);
            float Up(Vector3 v) => Vector3.Dot(v, root.up);
            float Ahead(Vector3 v) => Vector3.Dot(v, root.forward);
            float Sole(Transform ankle, Transform toes)
            {
                var low = float.MaxValue;
                foreach (var (bone, local) in rig.Contacts)
                    if (bone == ankle || bone == toes) low = Mathf.Min(low, bone.TransformPoint(local).y - floor);
                return low;
            }
            float Yaw(Vector3 direction) => Vector3.SignedAngle(root.forward, Vector3.ProjectOnPlane(direction, root.up), root.up);
            // The finger joint sits on the wrist; the hand runs where the wrist carries the forearm's rest line.
            Vector3 Hand() => (rig.WristR.rotation * Quaternion.Inverse(rig.ElbowR.rotation) * (rig.WristR.position - rig.ElbowR.position)).normalized;
            // The chest's tilt off the pelvis' up axis toward a pelvis direction (forward: flexion, right: lean).
            float Trunk(Vector3 toward) =>
                Mathf.Atan2(Vector3.Dot(rig.Chest.up, toward), Vector3.Dot(rig.Chest.up, rig.Hips.up)) * Mathf.Rad2Deg;
            var ankle = float.NaN;

            foreach (var name in BodyBench.PoseNames)
            {
                Assert.That(BodyBench.TryGetPose(name, out var pose), Is.True, name);
                animator.PreviewClip = MotionClip.Still(pose);
                animator.PreviewTime = 0f;
                legs.Held = pose;
                for (var i = 0; i < 50; i++) yield return null;

                var drift = root.position - home;
                drift.y = 0f;
                Assert.That(drift.magnitude, Is.LessThan(0.01f), name + ": the pose moved the hero.");
                Assert.That(motor.IsGrounded, Is.True, name + ": the pose lifted the hero off the floor.");
                var want = BodyBench.Requested(rig, pose);
                var got = BodyBench.Measured(rig);
                foreach (var (part, asked, read) in new[]
                         {
                             ("knee L", want.KneeL, got.KneeL), ("knee R", want.KneeR, got.KneeR),
                             ("elbow L", want.ElbowL, got.ElbowL), ("elbow R", want.ElbowR, got.ElbowR),
                             ("thigh flexion L", want.ThighFlexL, got.ThighFlexL), ("thigh flexion R", want.ThighFlexR, got.ThighFlexR),
                             ("thigh abduction L", want.ThighAbdL, got.ThighAbdL), ("thigh abduction R", want.ThighAbdR, got.ThighAbdR),
                             ("thigh turn L", want.ThighTurnL, got.ThighTurnL), ("thigh turn R", want.ThighTurnR, got.ThighTurnR),
                             ("wrist flexion L", want.WristFlexL, got.WristFlexL), ("wrist flexion R", want.WristFlexR, got.WristFlexR),
                             ("wrist deviation L", want.WristDevL, got.WristDevL), ("wrist deviation R", want.WristDevR, got.WristDevR)
                         })
                    Assert.That(Mathf.Abs(Mathf.DeltaAngle(asked, read)), Is.LessThan(5f), $"{name}: {part} {read:F1}, asked {asked:F1}");
                // A planted boot stays on the floor (the tiptoe stance stands on its ball).
                var soleL = Sole(rig.AnkleL, rig.ToesL);
                var soleR = Sole(rig.AnkleR, rig.ToesR);
                if (pose.FootFreeL < 0.5f) Assert.That(soleL, Is.InRange(-0.012f, 0.02f), name + ": the left boot left the floor.");
                if (pose.FootFreeR < 0.5f) Assert.That(soleR, Is.InRange(-0.012f, 0.02f), name + ": the right boot left the floor.");

                switch (name)
                {
                    case "neutra":
                        Debug.Log($"Bench neutral: knees {got.KneeL:F1}/{got.KneeR:F1} held, {legs.AnimatorKneeL:F1}/{legs.AnimatorKneeR:F1} from the animator; hips {rig.Hips.position.y - floor:F3} held, {legs.AnimatorHipsY:F3} from the animator");
                        Assert.That(got.KneeL, Is.LessThan(10f));
                        Assert.That(got.KneeR, Is.LessThan(10f));
                        ankle = rig.AnkleR.position.y - floor;
                        break;
                    case "bracos-t":
                        // +Z opens the right arm to the hero's right, -Z the left to his left, both level.
                        var armR = rig.ElbowR.position - rig.ArmR.position;
                        var armL = rig.ElbowL.position - rig.ArmL.position;
                        Assert.That(Right(armR), Is.GreaterThan(0.2f));
                        Assert.That(Right(armL), Is.LessThan(-0.2f));
                        Assert.That(Mathf.Abs(Up(armR)), Is.LessThan(0.08f));
                        Assert.That(Mathf.Abs(Up(armL)), Is.LessThan(0.08f));
                        break;
                    case "bracos-acima-170":
                        Assert.That(rig.ElbowR.position.y, Is.GreaterThan(rig.ArmR.position.y + 0.2f));
                        Assert.That(rig.ElbowL.position.y, Is.GreaterThan(rig.ArmL.position.y + 0.2f));
                        break;
                    case "bracos-frente-90":
                        Assert.That(Ahead(rig.ElbowR.position - rig.ArmR.position), Is.GreaterThan(0.2f));
                        Assert.That(Ahead(rig.ElbowL.position - rig.ArmL.position), Is.GreaterThan(0.2f));
                        break;
                    case "umero-rotacao-interna-70":
                        // Turned in, the right forearm points across the body; turned out, away from it.
                        Assert.That(Right(rig.WristR.position - rig.ElbowR.position), Is.LessThan(-0.1f));
                        break;
                    case "umero-rotacao-externa-70":
                        Assert.That(Right(rig.WristR.position - rig.ElbowR.position), Is.GreaterThan(0.1f));
                        break;
                    case "agachamento":
                        Assert.That(got.KneeL, Is.InRange(120f, 140f));
                        Assert.That(got.KneeR, Is.InRange(120f, 140f));
                        Assert.That(rig.Hips.position.y - floor, Is.LessThan(standing - 0.3f));
                        break;
                    case "joelho-alto-dir":
                    case "joelho-alto-esq":
                        var right = name.EndsWith("dir");
                        var thigh = right ? rig.KneeR.position - rig.LegR.position : rig.KneeL.position - rig.LegL.position;
                        Assert.That(Ahead(thigh), Is.GreaterThan(0.3f));
                        Assert.That(Mathf.Abs(Up(thigh)), Is.LessThan(0.12f));
                        Assert.That(right ? soleR : soleL, Is.GreaterThan(0.25f), name + ": the raised boot is not up.");
                        break;
                    case "abducao-quadril-45":
                        Assert.That(Right(rig.KneeR.position - rig.LegR.position), Is.GreaterThan(0.2f));
                        break;
                    case "coxa-rotacao-externa-45":
                        Assert.That(Yaw(rig.ToesR.position - rig.AnkleR.position), Is.InRange(25f, 100f));
                        break;
                    case "coxa-rotacao-interna-45":
                        Assert.That(Yaw(rig.ToesR.position - rig.AnkleR.position), Is.InRange(-100f, -10f));
                        break;
                    case "tronco-fletido-40":
                        // Only the spine above the lumbar joint bends, so the check is the chest's angle to the pelvis.
                        Assert.That(Trunk(rig.Hips.forward), Is.InRange(35f, 45f));
                        Assert.That(Ahead(rig.Neck.position - rig.Hips.position), Is.GreaterThan(0.08f));
                        break;
                    case "tronco-torcido-40":
                        Assert.That(Yaw(rig.Chest.forward), Is.InRange(25f, 55f));
                        break;
                    case "tronco-inclinado-dir-25":
                        Assert.That(Trunk(rig.Hips.right), Is.InRange(20f, 30f));
                        Assert.That(Right(rig.Neck.position - rig.Hips.position), Is.GreaterThan(0.05f));
                        break;
                    case "pescoco-girado-60":
                        Assert.That(Yaw(rig.Head.forward), Is.InRange(45f, 72f));
                        break;
                    case "punho-flexao-60":
                        // Pronated forearm: flexion takes the hand down, toward the palm; the bench's signed reading agrees.
                        Assert.That(Up(Hand()), Is.LessThan(-0.5f));
                        Assert.That(got.WristFlexR, Is.InRange(50f, 70f));
                        Assert.That(got.WristFlexL, Is.InRange(50f, 70f));
                        break;
                    case "punho-extensao-60":
                        Assert.That(Up(Hand()), Is.GreaterThan(0.5f));
                        Assert.That(got.WristFlexR, Is.InRange(-70f, -50f));
                        Assert.That(got.WristFlexL, Is.InRange(-70f, -50f));
                        break;
                    case "punho-desvio-radial-20":
                        // Forearm level, thumb up: radial deviation lifts the hand toward the thumb, ulnar drops it.
                        Assert.That(Up(Hand()), Is.GreaterThan(0.2f));
                        Assert.That(got.WristDevR, Is.InRange(-28f, -12f));
                        Assert.That(got.WristDevL, Is.InRange(-28f, -12f));
                        break;
                    case "punho-desvio-ulnar-30":
                        Assert.That(Up(Hand()), Is.LessThan(-0.3f));
                        Assert.That(got.WristDevR, Is.InRange(22f, 38f));
                        Assert.That(got.WristDevL, Is.InRange(22f, 38f));
                        break;
                    case "ponta-dos-pes":
                        // Heels off the floor: the ankles rise well above their height in the neutral stance.
                        Assert.That(rig.AnkleR.position.y - floor, Is.GreaterThan(ankle + 0.04f));
                        Assert.That(rig.AnkleL.position.y - floor, Is.GreaterThan(ankle + 0.04f));
                        break;
                }
            }

            // Let go: the standing idle takes the arms back down and the legs return to the animator.
            animator.PreviewClip = null;
            legs.Held = null;
            for (var i = 0; i < 60; i++) yield return null;
            var hang = rig.ElbowR.position - rig.ArmR.position;
            Assert.That(Up(hang), Is.LessThan(-0.2f), "The animator kept the last held pose.");
        }
    }
}
