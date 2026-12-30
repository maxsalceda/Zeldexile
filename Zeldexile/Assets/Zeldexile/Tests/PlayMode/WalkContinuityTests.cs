using System.Collections;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>Measure the rendered gait including the IK corrections, across multiple loop seams.</summary>
    public sealed class WalkContinuityTests
    {
        const int Hz = 60;
        static readonly float[] Tilts = { 0.20f, 0.38f, 0.50f, 0.75f, 1f };

        [UnityTest]
        public IEnumerator Overground([ValueSource(nameof(Tilts))] float tilt)
            => HeroRunway.Run(tilt, false, (m, r) => Measure(m, r, tilt), 340);

        sealed class Limb
        {
            float _angle, _rate;
            int _flat;
            Vector3 _ankle, _wrist, _footVelocity, _handVelocity;
            public float KneeDelta, FootDelta, HandDelta, KneePeak, PeakPhase;
            public int Plateau;

            public void Sample(int frame, float phase, float angle, Vector3 ankle, Vector3 wrist)
            {
                // Keep the sign of the angular speed. A reversal can be a snap
                // even when its absolute speed is unchanged between frames.
                float rate = (angle - _angle) * Hz;
                var foot = (ankle - _ankle) * Hz;
                var hand = (wrist - _wrist) * Hz;
                if (frame > 0)
                {
                    _flat = angle < 13f && Mathf.Abs(rate) < 6f ? _flat + 1 : 0;
                    Plateau = Mathf.Max(Plateau, _flat);
                    KneePeak = Mathf.Max(KneePeak, Mathf.Abs(rate));
                }
                if (frame > 1)
                {
                    float delta = Mathf.Abs(rate - _rate);
                    if (delta > KneeDelta) { KneeDelta = delta; PeakPhase = phase; }
                    FootDelta = Mathf.Max(FootDelta, (foot - _footVelocity).magnitude);
                    HandDelta = Mathf.Max(HandDelta, (hand - _handVelocity).magnitude);
                }
                _angle = angle;
                _rate = rate;
                _ankle = ankle;
                _wrist = wrist;
                _footVelocity = foot;
                _handVelocity = hand;
            }
        }

        [UnityTest]
        public IEnumerator WalkToRest()
            => HeroRunway.Run(0f, false, Edges, 990);

        static IEnumerator Edges(PlayerMotor motor, CharacterRig rig)
        {
            for (int i = 0; i < 30; i++) yield return null;
            float worst = 0f, maxTravel = 0f;
            var boots = new[] {rig.AnkleL, rig.AnkleR};
            var thighs = new[] {rig.LegL, rig.LegR};
            var knees = new[] {rig.KneeL, rig.KneeR};
            // Release the input at six different points in the stride.
            for (int step = 0; step < 6; step++)
            {
                var last = new float[2];
                var feet = new Vector3[2];
                int duration = 62 + step * 10;
                for (int i = 0; i < duration + 40; i++)
                {
                    PlayerInputReader.ScriptedMove = i < duration ? Vector2.up * 0.5f : Vector2.zero;
                    yield return null;
                    for (int k = 0; k < 2; k++)
                    {
                        float angle = Vector3.Angle(knees[k].position - thighs[k].position, boots[k].position - knees[k].position);
                        if (i > 0)
                        {
                            float delta = Mathf.Abs(angle - last[k]);
                            float travel = Vector3.Distance(feet[k], boots[k].position);
                            worst = Mathf.Max(worst, delta);
                            maxTravel = Mathf.Max(maxTravel, travel);
                        }
                        last[k] = angle;
                        feet[k] = boots[k].position;
                    }
                }
            }
            Debug.Log($"WalkEdge peak={worst:F2} distance={maxTravel:F3}");
            Assert.That(worst, Is.LessThan(15f), "Knee popped at the start or end of a walk.");
            Assert.That(maxTravel, Is.LessThan(0.12f), "Ankle jumped at a change of input.");
        }

        static IEnumerator Measure(PlayerMotor motor, CharacterRig r, float tilt)
        {
            for (int i = 0; i < Hz; i++) yield return null;
            var animator = motor.GetComponent<CharacterAnimator>();
            var left = new Limb();
            var right = new Limb();
            var origin = motor.transform.parent.position;
            var tag = System.Environment.GetEnvironmentVariable("ZX_TAG");
            var trace = string.IsNullOrWhiteSpace(tag) ? null : new StringBuilder();
            trace?.AppendLine("frame,phase,side,rootZ,hipX,hipY,hipZ,hipYaw,chestYaw,headY,thighPitch,knee,ankleX,ankleY,ankleZ,bootPitch,sole,armPitch,elbow,wristX,wristY,wristZ");
            float hipDelta = 0;
            var previous = Vector3.zero;
            var velocity = Vector3.zero;
            for (int i = 0; i < 4 * Hz; i++)
            {
                yield return null;
                float phase = animator.StrideClock;
                var pelvis = r.Hips.position - origin;
                var delta = (pelvis - previous) * Hz;
                if (i > 1) hipDelta = Mathf.Max(hipDelta, (delta - velocity).magnitude);
                velocity = delta;
                previous = pelvis;

                void Read(Limb limb, string side, Transform hip, Transform knee, Transform ankle, Transform toes,
                    Transform arm, Transform elbow, Transform wrist)
                {
                    var thigh = knee.position - hip.position;
                    float bend = Vector3.Angle(thigh, ankle.position - knee.position);
                    limb.Sample(i, phase, bend, ankle.position, wrist.position);
                    if (trace == null) return;
                    var upper = elbow.position - arm.position;
                    var foot = ankle.position - origin;
                    var hand = wrist.position - origin;
                    float sole = float.PositiveInfinity;
                    foreach (var (joint, local) in r.Contacts)
                        if (joint == ankle || joint == toes) sole = Mathf.Min(sole, joint.TransformPoint(local).y - origin.y);
                    float Pitch(Vector3 v) => Mathf.Atan2(v.z, -v.y) * Mathf.Rad2Deg;
                    float Yaw(Transform t) => Mathf.DeltaAngle(0f, t.eulerAngles.y);
                    trace.AppendLine(System.FormattableString.Invariant(
                        $"{i},{phase:F5},{side},{motor.transform.position.z-origin.z:F5},{pelvis.x:F5},{pelvis.y:F5},{pelvis.z:F5},{Yaw(r.Hips):F2},{Yaw(r.Chest):F2},{r.Head.position.y-origin.y:F5},{Pitch(thigh):F2},{bend:F2},{foot.x:F5},{foot.y:F5},{foot.z:F5},{Mathf.DeltaAngle(0f, ankle.eulerAngles.x):F2},{sole:F5},{Pitch(upper):F2},{Vector3.Angle(upper, wrist.position-elbow.position):F2},{hand.x:F5},{hand.y:F5},{hand.z:F5}"));
                }
                Read(left, "L", r.LegL, r.KneeL, r.AnkleL, r.ToesL, r.ArmL, r.ElbowL, r.WristL);
                Read(right, "R", r.LegR, r.KneeR, r.AnkleR, r.ToesR, r.ArmR, r.ElbowR, r.WristR);
            }

            if (trace != null)
            {
                var dir = Path.Combine(Application.dataPath, "..", "Logs");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, $"{Path.GetFileName(tag)}-walk-{Mathf.RoundToInt(tilt * 100)}.csv"), trace.ToString());
            }
            var peak = left.KneeDelta >= right.KneeDelta ? left : right;
            Debug.Log(System.FormattableString.Invariant(
                $"Continuity {tilt:F2} plateauL/R={left.Plateau}/{right.Plateau}frames kneePeak={Mathf.Max(left.KneePeak,right.KneePeak):F0} delta={peak.KneeDelta:F0}deg/s phase={peak.PeakPhase:F3} dvFoot={Mathf.Max(left.FootDelta,right.FootDelta):F3} dvHand={Mathf.Max(left.HandDelta,right.HandDelta):F3} dvPelvis={hipDelta:F3}m/s"));
            // A run includes a flight interval and a faster reversal at landing. The recorded jog brakes the foot in five frames
            // (2.6 m/s in the hardest) and throws the fists (1.5).
            bool running = tilt > 0.5f;
            Assert.That(peak.KneeDelta, Is.LessThan(running ? 740f : 310f), "Knee reversed or snapped within a frame.");
            Assert.That(Mathf.Max(left.Plateau, right.Plateau), Is.LessThan(4), "Knee stayed locked.");
            Assert.That(Mathf.Max(left.FootDelta, right.FootDelta), Is.LessThan(running ? 2.8f : 1.12f), "Ankle snapped between samples.");
            Assert.That(Mathf.Max(left.HandDelta, right.HandDelta), Is.LessThan(running ? 1.8f : 0.32f), "Wrist snapped between samples.");
        }
    }
}
