using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    // Observe the final leg chain on a flat runway. Align each measured cycle
    // to the boot reaching the floor, independently of the source clip's clock.
    public sealed class KneeCycleTests
    {
        static readonly float[] Tilts = { 0.5f, 1f };

        [UnityTest]
        public IEnumerator ExtensionAndRoll([ValueSource(nameof(Tilts))] float tilt) =>
            HeroRunway.Run(tilt, false, (motor, rig) => Measure(motor, rig, tilt > 0.5f), 340);

        private sealed class Leg
        {
            readonly Transform _hip, _knee, _ankle;
            readonly (Transform bone, Vector3 local)[] _sole;
            readonly List<(float knee, float ankle, float pitch)> _samples = new();
            readonly List<int> _strikes = new();
            bool _raised;

            public Leg(CharacterRig rig, bool left)
            {
                _hip = left ? rig.LegL : rig.LegR;
                _knee = left ? rig.KneeL : rig.KneeR;
                _ankle = left ? rig.AnkleL : rig.AnkleR;
                var toes = left ? rig.ToesL : rig.ToesR;
                _sole = rig.Contacts.Where(c => c.bone == _ankle || c.bone == toes).ToArray();
            }

            public void Sample(float floor)
            {
                float clearance = float.PositiveInfinity;
                foreach (var (bone, local) in _sole)
                    clearance = Mathf.Min(clearance, bone.TransformPoint(local).y - floor);
                if (clearance > 0.03f) _raised = true;
                if (_raised && clearance <= 0.01f)
                {
                    _strikes.Add(_samples.Count);
                    _raised = false;
                }
                var shin = _ankle.position - _knee.position;
                float bend = Vector3.Angle(_knee.position - _hip.position, shin);
                // Boot pitch relative to the ground is distinct from flexion
                // relative to the shin. Both are positive when pointing down.
                float ankle = 90f - Vector3.Angle(shin, _ankle.forward);
                float pitch = Mathf.Atan2(-_ankle.forward.y, _ankle.forward.z) * Mathf.Rad2Deg;
                _samples.Add((bend, ankle, pitch));
            }

            public void Report(string side, bool jog)
            {
                Assert.That(_strikes.Count, Is.GreaterThanOrEqualTo(3), side + " missing complete strides.");
                var minima = new List<float>();
                var profile = new Vector3[10];
                for (int i = 1; i < _strikes.Count; i++)
                {
                    int start = _strikes[i - 1], frames = _strikes[i] - start;
                    Assert.That(frames, Is.GreaterThan(10), side + " spurious boot contact.");
                    minima.Add(_samples.GetRange(start, frames).Min(p => p.knee));
                    for (int j = 0; j < profile.Length; ++j)
                    {
                        var p = _samples[start + Mathf.RoundToInt(j * frames / 10f)];
                        profile[j] += new Vector3(p.knee, p.ankle, p.pitch);
                    }
                }
                string Series(int component) => string.Join(",", profile.Select(v =>
                    Mathf.RoundToInt(v[component] / minima.Count)));
                Debug.Log($"KneeCycle {(jog ? "jog" : "walk")} {side} count={minima.Count} " +
                    $"min={minima.Min():F1}..{minima.Max():F1} heel=0% every 10% " +
                    $"knee=[{Series(0)}] ankle=[{Series(1)}] pitch=[{Series(2)}]");
            }

            public void Check(string side, bool jog)
            {
                for (int i = 1; i < _strikes.Count; ++i)
                {
                    int start = _strikes[i - 1], frames = _strikes[i] - start;
                    var cycle = _samples.GetRange(start, frames);
                    float extension = cycle.Min(p => p.knee);
                    float load = cycle.Take(frames / 5).Max(p => p.knee);
                    float push = cycle.Skip(frames / 5).Take(frames / 4).Min(p => p.knee);
                    float recovery = cycle.Skip(frames / 2).Max(p => p.knee);
                    float ankleArc = cycle.Max(p => p.ankle) - cycle.Min(p => p.ankle);
                    // A single straight sample in flight must not mask flexed
                    // knees at touch-down and throughout the weight transfer.
                    Assert.That(extension, Is.InRange(jog ? 6f : 2f, jog ? 21f : 11f), side + " knee extension.");
                    Assert.That(cycle[0].knee, Is.LessThan(jog ? 33f : 17f), side + " crouched landing.");
                    Assert.That(load, Is.GreaterThan(cycle[0].knee + 4f), side + " no weight acceptance.");
                    Assert.That(push, Is.LessThan(jog ? 25f : 12f), side + " knee stayed bent during support.");
                    Assert.That(push, Is.LessThan(load - 4f), side + " knee did not extend after loading.");
                    Assert.That(recovery, Is.GreaterThan(jog ? 65f : 45f), side + " swing clearance.");
                    Assert.That(ankleArc, Is.GreaterThan(15f), side + " ankle locked to shin.");
                    Assert.That(cycle[0].pitch, Is.LessThan(6f), side + " toes down on arrival.");
                    Assert.That(cycle.Take(frames * 3 / 5).Max(p => p.pitch), Is.GreaterThan(20f), side + " heel did not rise.");
                }
            }
        }

        static IEnumerator Measure(PlayerMotor motor, CharacterRig rig, bool jog)
        {
            for (int i = 0; i < 60; ++i) yield return null;
            var left = new Leg(rig, true);
            var right = new Leg(rig, false);
            float floor = motor.transform.parent.position.y;
            for (int i = 0; i < 240; ++i)
            {
                yield return null;
                left.Sample(floor);
                right.Sample(floor);
            }
            left.Report("L", jog);
            right.Report("R", jog);
            left.Check("L", jog);
            right.Check("R", jog);
        }
    }
}
