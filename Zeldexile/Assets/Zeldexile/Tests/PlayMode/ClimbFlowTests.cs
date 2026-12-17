using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class ClimbFlowTests
    {
        [UnityTest]
        public IEnumerator PullsOntoAnOpenLedgeWithoutTeleporting() =>
            HeroRunway.Run(1f, false, (motor, rig) => Top(motor, rig, false), maxFrames: 360);

        [UnityTest]
        public IEnumerator LowCeilingPreventsThePullUp() =>
            HeroRunway.Run(1f, false, (motor, rig) => Top(motor, rig, true), maxFrames: 360);

        [UnityTest]
        public IEnumerator TraversePauseAndClimbBackDown() =>
            HeroRunway.Run(1f, false, Traverse, maxFrames: 480);

        [UnityTest]
        public IEnumerator JumpSpendsStaminaAndClimbsAcrossSeveralFrames() =>
            HeroRunway.Run(1f, false, Boost, maxFrames: 240);

        [UnityTest]
        public IEnumerator FollowsAnInclinedWallWithoutGainingSpeed() =>
            HeroRunway.Run(1f, false, Incline, maxFrames: 260);

        private const float Face = 2.5f;
        private const float MaxStep = 0.18f; // 10.8 m/s at the runway's fixed 60 Hz.

        private sealed class Wall
        {
            public int Vaults, Jumps, Samples, Left, Right, Either, PlantedL, PlantedR;
            private Vector3 _previousL, _previousR;
            public float ToeClearance = float.PositiveInfinity;
            public float PeakStep, PeakHead, Highest, Spent;
            private readonly PlayerMotor _motor;
            private readonly CharacterRig _rig;
            private Vector3 _body, _head;
            private float _minGap = float.PositiveInfinity, _maxGap = float.NegativeInfinity;

            public Wall(PlayerMotor motor, CharacterRig rig, float height, bool ceiling = false, float lean = 0f)
            {
                _motor = motor;
                _rig = rig;
                _body = motor.transform.position;
                _head = rig.Head.position;
                void Slab(string name, float bottom, float thickness)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(motor.transform.parent, false);
                    go.transform.localRotation = Quaternion.Euler(lean, 0, 0);
                    go.transform.localPosition = Vector3.forward * Face +
                        go.transform.localRotation * new Vector3(0f, bottom + thickness * 0.5f, 4f);
                    go.AddComponent<BoxCollider>().size = new Vector3(9f, thickness, 8f);
                }
                Slab("Climbing test ledge", 0f, height);
                // The lip is reachable, but the space above it cannot fit a standing capsule.
                if (ceiling) Slab("Low roof", height + 0.85f, 0.5f);
                Physics.SyncTransforms();
                var animator = motor.GetComponent<CharacterAnimator>();
                motor.Vaulted += () => { Vaults++; animator.Play(ActionKind.Vault); };
                motor.ClimbJumped += () => { Jumps++; animator.Play(ActionKind.ClimbJump); };
            }

            private bool Touches(Transform wrist, Transform fingers)
            {
                var gap = Face - Mathf.Max(wrist.position.z, fingers != null ? fingers.position.z : wrist.position.z);
                _minGap = Mathf.Min(_minGap, gap);
                _maxGap = Mathf.Max(_maxGap, gap);
                return gap >= -0.10f && gap <= 0.14f;
            }

            public void Sample()
            {
                var body = _motor.transform;
                PeakStep = Mathf.Max(PeakStep, Vector3.Distance(body.position, _body));
                PeakHead = Mathf.Max(PeakHead, Vector3.Distance(_rig.Head.position, _head));
                Highest = Mathf.Max(Highest, body.localPosition.y);
                var stamina = _motor.Character.Stamina;
                Spent = Mathf.Max(Spent, stamina.Max - stamina.Current);
                _body = body.position;
                _head = _rig.Head.position;
                // Only count the uninterrupted vertical face. Exclude the grab and the lip.
                if (_motor.Current != PlayerMotor.State.Climbing || body.localPosition.y < 0.45f ||
                    body.localPosition.y > 2.3f || Vaults != 0 || Jumps != 0) return;
                var left = Touches(_rig.WristL, _rig.FingersL);
                var right = Touches(_rig.WristR, _rig.FingersR);
                bool Fixed(Transform wrist, ref Vector3 previous)
                {
                    var change = Vector3.Distance(wrist.position, previous);
                    previous = wrist.position;
                    return change < 0.12f * Time.deltaTime && Mathf.Abs(Face - wrist.position.z) < 0.078f;
                }
                if (Fixed(_rig.WristL, ref _previousL)) PlantedL++;
                if (Fixed(_rig.WristR, ref _previousR)) PlantedR++;
                ToeClearance = Mathf.Min(ToeClearance, Face - Mathf.Max(_rig.ToesL.position.z, _rig.ToesR.position.z));
                Samples++;
                if (left) Left++;
                if (right) Right++;
                if (left || right) Either++;
            }

            public void Report(string phase)
            {
                Debug.Log($"Climb {phase} max height={Highest:F2} m step/body={PeakStep:F3} m head={PeakHead:F3} m, stamina={Spent:F1}, hands L/R/either={Left}/{Right}/{Either} of {Samples}, gap={_minGap:F3}..{_maxGap:F3} m, planted={PlantedL}/{PlantedR}, toes={ToeClearance:F3} m, jumps={Jumps} vaults={Vaults}");
            }
        }

        private static IEnumerator Top(PlayerMotor motor, CharacterRig rig, bool ceiling)
        {
            const float height = 4f;
            var wall = new Wall(motor, rig, height, ceiling);
            var body = motor.transform;
            var health = motor.Character.Health.Current;
            for (var i = 0; i < 295; i++)
            {
                yield return null;
                wall.Sample();
                if (motor.IsGrounded && body.localPosition.y >= height - 0.1f) break;
            }
            wall.Report(ceiling ? "roof" : "ledge");
            Assert.That(wall.Highest, Is.GreaterThan(height - 1.55f), "The climber never approached the lip.");
            Assert.That(wall.Spent, Is.GreaterThan(60f), "The ascent was free.");
            if (ceiling)
            {
                Assert.That(wall.Vaults, Is.Zero, "A blocked mantle was announced.");
                Assert.That(wall.Highest, Is.LessThan(height), "The capsule entered the low gap.");
                Assert.That(body.position.z, Is.LessThan(Face));
                yield break;
            }

            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 30; i++) { yield return null; wall.Sample(); }
            Assert.That(wall.Vaults, Is.EqualTo(1));
            Assert.That(wall.PeakStep, Is.LessThan(MaxStep), "The ledge transfer skipped part of its path.");
            Assert.That(motor.IsGrounded && motor.GetComponent<CharacterController>().isGrounded, Is.True);
            Assert.That(body.localPosition.y, Is.EqualTo(height).Within(0.16f));
            Assert.That(body.position.z, Is.GreaterThan(Face + 0.15f), "The capsule never crossed the lip.");
            Assert.That(motor.Character.Health.Current, Is.EqualTo(health));
            Assert.That(wall.Samples, Is.GreaterThan(20));
            Assert.That(Mathf.Min(wall.Left, wall.Right), Is.GreaterThan(3), "A hand never reached the wall.");
            Assert.That(wall.Either, Is.GreaterThan(wall.Samples / 3), "Both hands spent too long off the wall.");
            Assert.That(Mathf.Min(wall.PlantedL, wall.PlantedR), Is.GreaterThan(wall.Samples / 5),
                "Either hand slid continuously instead of bearing weight.");
            Assert.That(wall.ToeClearance, Is.GreaterThan(-0.025f), "A boot went through the wall.");
        }

        private static IEnumerator Incline(PlayerMotor motor, CharacterRig rig)
        {
            var wall = new Wall(motor, rig, 8f, lean: 12f);
            var body = motor.transform;
            for (var i = 0; i < 110 && body.localPosition.y < 1f; i++) { yield return null; wall.Sample(); }
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Climbing));
            var start = body.position;
            for (var i = 0; i < 60; i++) { yield return null; wall.Sample(); }
            var d = body.position - start;
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 15; i++) yield return null;
            var hold = body.position;
            for (var i = 0; i < 35; i++) yield return null;
            var drift = Vector3.Distance(body.position, hold);
            Debug.Log($"Climb inclined displacement in 1 s={d:F3} m, resting drift={drift:F4} m");
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Climbing));
            Assert.That(d.y, Is.EqualTo(2f).Within(0.10f));
            Assert.That(d.z, Is.EqualTo(d.y * Mathf.Tan(12f * Mathf.Deg2Rad)).Within(0.06f));
            Assert.That(drift, Is.LessThan(0.035f));
        }

        private static IEnumerator Traverse(PlayerMotor motor, CharacterRig rig)
        {
            var wall = new Wall(motor, rig, 7f);
            var body = motor.transform;
            var stamina = motor.Character.Stamina;
            for (var i = 0; i < 155 && body.localPosition.y < 2.1f; i++) { yield return null; wall.Sample(); }
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Climbing));
            Assert.That(body.localPosition.y, Is.GreaterThan(2f));
            var start = body.position;
            var before = stamina.Current;
            PlayerInputReader.ScriptedMove = Vector2.right;
            for (var i = 0; i < 52; i++) { yield return null; wall.Sample(); }
            var side = body.position - start;
            var sidewaysCost = before - stamina.Current;
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 18; i++) { yield return null; wall.Sample(); }
            var pause = body.position;
            var held = stamina.Current;
            for (var i = 0; i < 48; i++) { yield return null; wall.Sample(); }
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Climbing));
            Assert.That(Vector3.Distance(pause, body.position), Is.LessThan(0.06f), "Drifted while hanging still.");
            Assert.That(stamina.Current, Is.EqualTo(held).Within(0.1f), "Hanging still should be free.");
            PlayerInputReader.ScriptedMove = Vector2.down;
            var downCost = 0f;
            for (var i = 0; i < 150 && !motor.IsGrounded; i++)
            {
                yield return null;
                wall.Sample();
                downCost = Mathf.Max(downCost, held - stamina.Current);
            }
            wall.Report("traverse");
            Debug.Log($"Climb side={side:F3} m, lateral cost={sidewaysCost:F1}, descent cost={downCost:F1}");
            Assert.That(side.x, Is.GreaterThan(0.8f));
            Assert.That(Mathf.Abs(side.y), Is.LessThan(0.35f));
            Assert.That(sidewaysCost, Is.InRange(10f, 75f));
            Assert.That(downCost, Is.GreaterThan(10f), "The hero dropped instead of climbing down.");
            Assert.That(motor.IsGrounded && body.localPosition.y < 0.2f, Is.True);
            Assert.That(wall.PeakStep, Is.LessThan(MaxStep));
        }

        private static IEnumerator Boost(PlayerMotor motor, CharacterRig rig)
        {
            var wall = new Wall(motor, rig, 9f);
            var body = motor.transform;
            for (var i = 0; i < 130 && body.localPosition.y < 1.4f; i++) { yield return null; wall.Sample(); }
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Climbing));
            var energy = motor.Character.Stamina.Current;
            var start = body.position.y;
            PlayerInputReader.ScriptedJump = true;
            for (var i = 0; i < 36; i++) { yield return null; wall.Sample(); }
            var rise = body.position.y - start;
            var spent = energy - motor.Character.Stamina.Current;
            wall.Report("jump");
            Debug.Log($"Climb jump rise={rise:F3} m in 0.6 s, cost={spent:F1}");
            Assert.That(wall.Jumps, Is.EqualTo(1));
            Assert.That(wall.Vaults, Is.Zero);
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Climbing));
            Assert.That(spent, Is.GreaterThan(110f));
            Assert.That(rise, Is.GreaterThan(1.25f), "The boost never overtook a regular ascent.");
            Assert.That(wall.PeakStep, Is.LessThan(MaxStep), "A climb jump teleported the capsule.");
        }
    }
}
