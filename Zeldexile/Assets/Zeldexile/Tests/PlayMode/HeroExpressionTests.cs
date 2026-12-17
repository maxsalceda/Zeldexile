using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class HeroExpressionTests
    {
        [UnityTest]
        public IEnumerator BlinkAtRestAndReactToSprint() =>
            HeroRunway.Run(0f, false, Observe, maxFrames: 450);

        private static IEnumerator Observe(PlayerMotor motor, CharacterRig rig)
        {
            const int fps = 60, idle = 5 * fps, total = idle + 2 * fps;
            for (var i = 0; i < 5; i++) yield return null;
            var skin = rig.GetComponentsInChildren<SkinnedMeshRenderer>()
                .FirstOrDefault(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.IsKeywordEnabled("ZX_HERO"));
            Assert.That(skin, Is.Not.Null, "The visible hero needs the ZX_HERO shader variant.");
            var block = new MaterialPropertyBlock();
            var faceId = Shader.PropertyToID("_ZxFace");
            var mesh = skin.sharedMesh;
            var locks = new[] { "LocksSide", "LocksLift", "LocksTrail" };
            var indices = locks.Select(mesh.GetBlendShapeIndex).ToArray();
            var minimum = new float[locks.Length];
            var maximum = new float[locks.Length];
            for (var i = 0; i < locks.Length; i++)
            {
                Assert.That(indices[i], Is.GreaterThanOrEqualTo(0), locks[i]);
                minimum[i] = float.PositiveInfinity;
                maximum[i] = float.NegativeInfinity;
            }

            var low = Vector4.one * float.PositiveInfinity;
            var high = Vector4.one * float.NegativeInfinity;
            var opened = false;
            var closed = false;
            var blinks = 0;
            float resting = 0f, exertion = 0f;
            for (var frame = 0; frame < total; frame++)
            {
                if (frame == idle)
                {
                    PlayerInputReader.ScriptedMove = Vector2.up;
                    PlayerInputReader.ScriptedSprint = true;
                }
                yield return null;
                // HeroRunway resumes after the last pose, including the bone-for-bone sprint.
                skin.GetPropertyBlock(block);
                Assert.That(block.HasVector(faceId), Is.True, "Missing per-renderer _ZxFace.");
                var face = block.GetVector(faceId);
                Assert.That(face.x, Is.InRange(0f, 1f), "Blink");
                for (var axis = 1; axis < 4; axis++)
                    Assert.That(face[axis], Is.InRange(-1f, 1f), "Gaze or effort outside its signed range.");
                low = Vector4.Min(low, face);
                high = Vector4.Max(high, face);
                if (face.x <= 0.1f)
                {
                    if (closed) blinks++;
                    opened = true;
                    closed = false;
                }
                else if (opened && face.x >= 0.92f) closed = true;

                // Compare steady states, leaving the launch and expression blend out of the averages.
                if (frame >= idle - fps && frame < idle)
                {
                    Assert.That(motor.IsGrounded && !motor.Sprinting, Is.True);
                    resting += face.w / fps;
                }
                if (frame >= total - fps)
                {
                    Assert.That(motor.IsGrounded && motor.Sprinting, Is.True);
                    Assert.That(rig.Direct.Current, Is.SameAs(rig.Sprint));
                    Assert.That(motor.Velocity.z, Is.GreaterThan(6f));
                    exertion += face.w / fps;
                }
                for (var i = 0; i < indices.Length; i++)
                {
                    var weight = skin.GetBlendShapeWeight(indices[i]);
                    Assert.That(weight, Is.InRange(-100f, 100f), locks[i]);
                    minimum[i] = Mathf.Min(minimum[i], weight);
                    maximum[i] = Mathf.Max(maximum[i], weight);
                }
            }

            Debug.Log($"Hero face blinks={blinks}, range={low:F3}..{high:F3}, mean effort idle={resting:F3} sprint={exertion:F3}");
            var widest = 0;
            for (var i = 0; i < locks.Length; i++)
            {
                Debug.Log($"Hero hair {locks[i]} weight={minimum[i]:F2}..{maximum[i]:F2}");
                if (maximum[i] - minimum[i] > maximum[widest] - minimum[widest]) widest = i;
            }
            Assert.That(blinks, Is.Positive, "No complete open-close-open blink.");
            Assert.That(resting, Is.Negative);
            Assert.That(exertion, Is.Positive);
            Assert.That(maximum[widest] - minimum[widest], Is.GreaterThan(0.1f), "Hair remained rigid.");
            // A moving weight on an empty shape would still leave the hair rigid.
            var offsets = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(indices[widest], 0, offsets, null, null);
            Assert.That(offsets.Any(v => v.sqrMagnitude > 0f), Is.True, "No hair vertices move.");
        }
    }
}
