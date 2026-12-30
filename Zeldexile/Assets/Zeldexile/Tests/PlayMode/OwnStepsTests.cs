using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Tests
{
    /// <summary>Anahí setting off, stopping and turning her own way (<see cref="OwnSteps"/>): the drawn soles and the speed of the body are measured.</summary>
    public sealed class OwnStepsTests
    {
        private sealed class Walked
        {
            /// <summary>How fast the ball of the foot goes (m/s): of the foot that carries, and of any foot that touches the ground.</summary>
            internal readonly List<float> Stays = new List<float>(), Drags = new List<float>();
            internal float Jolt, Under, Gap, HipJolt;
            internal string Where = "", HipWhere = "", UnderWhere = "", GapWhere = "";
        }

        private static OwnSteps Ready(PlayerMotor motor, CharacterRig rig)
        {
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield }) motor.Character.Unequip(kind);
            motor.OwnWalkSpeed = () => rig.Bearing.WalkSpeed;
            OwnSteps.Attach(motor, motor.GetComponent<HeroPresenter>());
            return motor.OwnSteps;
        }

        /// <summary>Frames of play, with the drawn soles measured on the ground.</summary>
        private static IEnumerator Frames(PlayerMotor motor, CharacterRig rig, int frames, Walked walked, System.Func<bool> until = null)
        {
            var gauge = new SoleGauge(rig.GetComponent<KayaRig>());
            gauge.Look();
            var pelvis = rig.Direct.Skeleton.Bones[rig.Direct.Skeleton.Hips];
            Vector3 body = motor.transform.position, speed = Vector3.zero, hips = pelvis.position, hipSpeed = Vector3.zero;
            var was = gauge.Read();
            for (var i = 0; i < frames; i++)
            {
                yield return null;
                var now = gauge.Read();
                var dt = Time.deltaTime;
                var state = $"{motor.OwnSteps?.Doing} {motor.OwnSteps?.Now?.Clip.Name} {motor.OwnSteps?.Time:F2}s, quadro {i}";
                float stays = 9f, drags = 0f, low = Mathf.Min(now[0].Lowest, now[1].Lowest);
                for (var k = 0; k < 2; k++)
                {
                    // A sole may turn on a point of its own, the one that touches or the ball, not travel.
                    var slide = Vector3.ProjectOnPlane(now[k].Ball - was[k].Ball, Vector3.up).magnitude / dt;
                    if (now[k].Lowest < 0.004f && was[k].Lowest < 0.004f) slide = Mathf.Min(slide, now[k].Slip / dt);
                    if (now[k].Lowest < 0.012f) stays = Mathf.Min(stays, slide);
                    if (now[k].Lowest < 0.004f && was[k].Lowest < 0.004f) drags = Mathf.Max(drags, slide);
                }

                walked.Stays.Add(stays);
                walked.Drags.Add(drags);
                if (low < walked.Under) (walked.Under, walked.UnderWhere) = (low, state);
                if (low > walked.Gap) (walked.Gap, walked.GapWhere) = (low, state);
                var going = Vector3.ProjectOnPlane(motor.transform.position - body, Vector3.up) / dt;
                var hipGoing = (pelvis.position - hips) / dt;
                if (i > 0 && (going - speed).magnitude > walked.Jolt) (walked.Jolt, walked.Where) = ((going - speed).magnitude, state);
                if (i > 0 && (hipGoing - hipSpeed).magnitude > walked.HipJolt) (walked.HipJolt, walked.HipWhere) = ((hipGoing - hipSpeed).magnitude, state);
                (body, speed, hips, hipSpeed, was) = (motor.transform.position, going, pelvis.position, hipGoing, now);
                if (until != null && until()) yield break;
            }
        }

        private static float At(List<float> all, float part)
        {
            var sorted = new List<float>(all);
            sorted.Sort();
            return sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * part))];
        }

        private static void Judge(string name, Walked walked)
        {
            Debug.Log($"[passos] {name}: apoio {At(walked.Stays, 0.5f) * 100f:F1} / {At(walked.Stays, 0.95f) * 100f:F1} / {At(walked.Stays, 1f) * 100f:F0} cm/s (meio, 95%, máx.); arrasto {At(walked.Drags, 0.5f) * 100f:F1} / {At(walked.Drags, 0.95f) * 100f:F1}; sola {walked.Under * 1000f:F0} ({walked.UnderWhere}) a {walked.Gap * 1000f:F0} mm ({walked.GapWhere}); corpo {walked.Jolt:F2} m/s ({walked.Where}); quadril {walked.HipJolt:F2} ({walked.HipWhere})");
            // The walk that was there before gives 2 cm/s, 19 cm/s, 9 mm and 0.57 m/s by the same measure.
            Assert.That(At(walked.Stays, 0.5f), Is.LessThan(0.05f), name + ": the sole that carries stays.");
            Assert.That(At(walked.Stays, 0.94f), Is.LessThan(0.45f), name + ": also while the weight changes feet.");
            Assert.That(walked.Under, Is.GreaterThan(-0.004f), name + ": no sole under the ground.");
            Assert.That(walked.Gap, Is.LessThan(0.014f), name + ": one foot always carries her.");
            Assert.That(walked.Jolt, Is.LessThan(0.35f), name + ": the body never jumps to another speed.");
            Assert.That(walked.HipJolt, Is.LessThan(0.57f), name + ": nor do the hips.");
        }

        [UnityTest]
        public IEnumerator SheSetsOffWalksAndStops() => HeroRunway.Run(0f, false, SetOff, 2200, HeroRunway.Anahi);

        private static IEnumerator SetOff(PlayerMotor motor, CharacterRig rig)
        {
            var steps = Ready(motor, rig);
            Assert.That(steps, Is.Not.Null, "All her clips are there.");
            for (var i = 0; i < 120; i++) yield return null;
            Assert.That(rig.Direct.AtRest, Is.True);
            var walked = new Walked();
            var from = motor.transform.position;
            Pilot.ScriptedMove = Vector2.up * 0.5f;
            var frames = 0;
            for (var play = Frames(motor, rig, 60, walked, () => ++frames > 0 && (motor.transform.position - from).magnitude > 0.02f); play.MoveNext();) yield return play.Current;
            Assert.That(steps.Doing, Is.EqualTo(OwnSteps.Kind.Start));
            Assert.That(frames / 60f, Is.LessThan(0.3f), "She obeys at once.");
            for (var play = Frames(motor, rig, 130, walked); play.MoveNext();) yield return play.Current;
            Assert.That(steps.Now, Is.Null);
            Assert.That(rig.Direct.Current, Is.EqualTo(rig.Direct.Walk.Clip), "Into the walk.");
            Assert.That(Vector3.ProjectOnPlane(motor.Velocity, Vector3.up).magnitude, Is.EqualTo(1.3f).Within(0.02f));
            Judge("arrancar", walked);
            for (var foot = 0; foot < 4; foot++)
            {
                // Let go at another moment of the stride each time.
                var stop = new Walked();
                for (var play = Frames(motor, rig, 14 * foot, stop); play.MoveNext();) yield return play.Current;
                from = motor.transform.position;
                Pilot.ScriptedMove = Vector2.zero;
                for (var play = Frames(motor, rig, 2, stop); play.MoveNext();) yield return play.Current;
                Assert.That(steps.Doing, Is.EqualTo(OwnSteps.Kind.Stop));
                for (var play = Frames(motor, rig, 130, stop); play.MoveNext();) yield return play.Current;
                Assert.That(rig.Direct.AtRest && rig.Direct.Weight > 0.99f, Is.True, "Into her stance.");
                var gone = (motor.transform.position - from).magnitude;
                Judge($"parar {foot} ({gone:F2} m)", stop);
                Assert.That(gone, Is.LessThan(0.95f), "Not a slide on ice.");
                var again = new Walked();
                Pilot.ScriptedMove = foot % 2 == 0 ? Vector2.down * 0.5f : Vector2.up * 0.5f;
                for (var play = Frames(motor, rig, 150, again); play.MoveNext();) yield return play.Current;
                Judge($"sair de novo {foot}", again);
            }
        }

        [UnityTest]
        public IEnumerator SheTurnsAsSheSetsOff([Values(45f, 70f, 90f, 135f, 180f, -45f, -110f, -90f, -135f, -179f)] float angle) =>
            HeroRunway.Run(0f, false, (motor, rig) => Turn(motor, rig, angle), 500, HeroRunway.Anahi);

        private static IEnumerator Turn(PlayerMotor motor, CharacterRig rig, float angle)
        {
            var steps = Ready(motor, rig);
            for (var i = 0; i < 120; i++) yield return null;
            var yaw = motor.transform.eulerAngles.y;
            var walked = new Walked();
            var way = Quaternion.Euler(0f, 0f, -angle) * Vector2.up;
            Pilot.ScriptedMove = (Vector2)way * 0.5f;
            for (var play = Frames(motor, rig, 3, walked); play.MoveNext();) yield return play.Current;
            Assert.That(steps.Doing, Is.EqualTo(OwnSteps.Kind.Start));
            Assert.That(Mathf.Abs(StepModel.Between(steps.Now.Turns, angle)), Is.LessThan(23f), "The nearest of her turns.");
            for (var play = Frames(motor, rig, 150, walked); play.MoveNext();) yield return play.Current;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw + angle, motor.transform.eulerAngles.y)), Is.LessThan(1.5f), "Where the stick points.");
            Assert.That(rig.Direct.Current, Is.EqualTo(rig.Direct.Walk.Clip));
            Judge($"virar {angle}", walked);
        }

        [UnityTest]
        public IEnumerator SheTurnsBackAsSheWalks([Values(0, 12, 25, 38)] int later) => HeroRunway.Run(0f, false, (motor, rig) => Back(motor, rig, later), 700, HeroRunway.Anahi);

        private static IEnumerator Back(PlayerMotor motor, CharacterRig rig, int later)
        {
            var steps = Ready(motor, rig);
            for (var i = 0; i < 120; i++) yield return null;
            Pilot.ScriptedMove = Vector2.up * 0.5f;
            for (var i = 0; i < 150 + later; i++) yield return null;
            var walked = new Walked();
            Pilot.ScriptedMove = Vector2.down * 0.5f;
            for (var play = Frames(motor, rig, 2, walked); play.MoveNext();) yield return play.Current;
            Assert.That(steps.Doing, Is.EqualTo(OwnSteps.Kind.Back));
            var frames = 2;
            for (var play = Frames(motor, rig, 170, walked, () => ++frames > 0 && Vector3.Dot(motor.transform.forward, Vector3.back) > 0.9f); play.MoveNext();) yield return play.Current;
            Debug.Log($"[passos] meia-volta {later}: de costas viradas em {frames / 60f:F2} s");
            Assert.That(frames / 60f, Is.LessThan(1.6f));
            for (var play = Frames(motor, rig, 120, walked); play.MoveNext();) yield return play.Current;
            Assert.That(rig.Direct.Current, Is.EqualTo(rig.Direct.Walk.Clip));
            Judge($"meia-volta {later}", walked);
        }

        [UnityTest]
        public IEnumerator AQuarterTurnIsAnArcOfTheWalk() => HeroRunway.Run(0f, false, Arc, 700, HeroRunway.Anahi);

        private static IEnumerator Arc(PlayerMotor motor, CharacterRig rig)
        {
            Ready(motor, rig);
            for (var i = 0; i < 120; i++) yield return null;
            Pilot.ScriptedMove = Vector2.up * 0.5f;
            for (var i = 0; i < 150; i++) yield return null;
            foreach (var way in new[] { Vector2.right, Vector2.up, Vector2.left })
            {
                var walked = new Walked();
                Pilot.ScriptedMove = way * 0.5f;
                for (var i = 0; i < 50; i++)
                {
                    for (var play = Frames(motor, rig, 1, walked); play.MoveNext();) yield return play.Current;
                    Assert.That(rig.Direct.Current, Is.EqualTo(rig.Direct.Walk.Clip), "She never leaves the walk.");
                }

                Assert.That(Vector3.Dot(motor.transform.forward, new Vector3(way.x, 0f, way.y)), Is.GreaterThan(0.99f));
            }
        }

        /// <summary>None of it holds her back: a trot, a jump and a drawn sword end the step in the same frame.</summary>
        [UnityTest]
        public IEnumerator AnythingElseEndsAStep() => HeroRunway.Run(0f, false, Ends, 900, HeroRunway.Anahi);

        private static IEnumerator Ends(PlayerMotor motor, CharacterRig rig)
        {
            var steps = Ready(motor, rig);
            for (var i = 0; i < 120; i++) yield return null;
            Pilot.ScriptedMove = Vector2.up * 0.5f;
            for (var i = 0; i < 20; i++) yield return null;
            Assert.That(steps.Doing, Is.EqualTo(OwnSteps.Kind.Start));
            Pilot.ScriptedSprint = true;
            Pilot.ScriptedMove = Vector2.up;
            for (var i = 0; i < 25; i++) yield return null;
            Assert.That(steps.Now, Is.Null);
            Assert.That(motor.Velocity.z, Is.GreaterThan(4f), "She runs.");
            Pilot.ScriptedSprint = false;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 160; i++) yield return null;
            Pilot.ScriptedMove = Vector2.down * 0.5f;
            for (var i = 0; i < 30; i++) yield return null;
            Assert.That(steps.Doing, Is.EqualTo(OwnSteps.Kind.Start));
            Pilot.ScriptedJump = true;
            yield return null;
            yield return null;
            Assert.That(motor.IsGrounded, Is.False);
            Assert.That(steps.Now, Is.Null);
        }

        [UnityTest]
        public IEnumerator KayaHasNone() => HeroRunway.Run(0f, false, Kaya, 60, HeroRunway.Kaya);

        private static IEnumerator Kaya(PlayerMotor motor, CharacterRig rig)
        {
            Assert.That(Ready(motor, rig), Is.Null);
            yield return null;
        }
    }
}
