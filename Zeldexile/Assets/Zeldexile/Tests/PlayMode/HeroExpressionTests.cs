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
    public sealed class HeroExpressionTests
    {
        /// <summary>
        /// The material that draws the acting: the old hero's only one (ZX_HERO), or the face among Kaya's three
        /// (ZX_FACE on kaya_rosto_cor). Both read the same _ZxFace and _ZxActing of HeroExpression.
        /// </summary>
        private static bool Acts(Material m, string model) => m != null && (model == HeroRunway.Meshy
            ? m.IsKeywordEnabled("ZX_HERO") : m.name.StartsWith("kaya_rosto_cor") && m.IsKeywordEnabled("ZX_FACE"));

        [UnityTest]
        public IEnumerator BlinkAtRestAndReactToSprint([Values(HeroRunway.Kaya, HeroRunway.Meshy)] string model) =>
            HeroRunway.Run(0f, false, (motor, rig) => Observe(motor, rig, model), maxFrames: 600, model: model);

        [UnityTest]
        public IEnumerator AimingTracksTheSightlineAndHurtTriggersAReflex([Values(HeroRunway.Kaya, HeroRunway.Meshy)] string model)
        {
            int rate = Time.captureFramerate;
            var root = new GameObject("Sightline");
            try
            {
                Time.captureFramerate = 60;
                var actor = root.AddComponent<CharacterAnimator>();
                actor.enabled = false; // Isolate eye movement from the upper-body pose.
                actor.Rig = CharacterRig.Build(root.transform, HeroRunway.Style(model));
                var expression = actor.Rig.GetComponentInChildren<HeroExpression>();
                Assert.That(expression, Is.Not.Null, model + " has no HeroExpression: his face does not act.");
                var skin = expression.GetComponent<SkinnedMeshRenderer>();
                var block = new MaterialPropertyBlock();
                int face = Shader.PropertyToID("_ZxFace"), acting = Shader.PropertyToID("_ZxActing");
                actor.Aiming = true;
                foreach (int side in new[] { 1, -1 })
                {
                    actor.Rig.Head.localRotation = Quaternion.Euler(0f, 12f * side, 0f);
                    actor.AimPitch = -15f * side;
                    for (int i = 0; i < 15; i++) yield return null;
                    skin.GetPropertyBlock(block);
                    var look = block.GetVector(face);
                    Assert.That(side * look.y, Is.LessThan(-0.45f), "Eyes should counter the head yaw.");
                    Assert.That(side * look.z, Is.GreaterThan(0.59f), "Eyes should follow the bow pitch.");
                    Assert.That(block.GetVector(acting).z, Is.GreaterThan(0.3f), "Sightline squint.");
                    Assert.That(block.GetVector(acting).x, Is.LessThan(0.02f), "Aiming at rest should not open the jaw.");
                }
                actor.Aiming = false;
                actor.Play(ActionKind.Hurt);
                for (int i = 0; i < 7; i++) yield return null;
                skin.GetPropertyBlock(block);
                Assert.That(block.GetVector(face).x, Is.GreaterThan(0.95f), "Reflex blink.");
                Assert.That(block.GetVector(acting).x, Is.GreaterThan(0.45f), "Jaw recoil.");
                for (int i = 0; i < 40; i++) yield return null;
                skin.GetPropertyBlock(block);
                Assert.That(block.GetVector(face).x, Is.LessThan(0.05f));
                Assert.That(block.GetVector(acting).x, Is.LessThan(0.03f));
            }
            finally
            {
                Time.captureFramerate = rate;
                Object.Destroy(root);
            }
        }

        /// <summary>
        /// The old hero's jaw: a blend shape of the chin alone. Returns its index, how many vertices it lowers and by
        /// how much. (Kaya's mouth is drawn by the face's shader, and his hair is a mesh of its own.)
        /// </summary>
        private static (int jaw, int chin, float drop) Jaw(Mesh mesh)
        {
            int jaw = mesh.GetBlendShapeIndex("JawOpen");
            Assert.That(jaw, Is.GreaterThanOrEqualTo(0), "A visible jaw shape is required.");
            var portrait = new List<Vector3>();
            mesh.GetUVs(2, portrait);
            Assert.That(portrait.Count, Is.EqualTo(mesh.vertexCount));
            var delta = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(jaw, 0, delta, null, null);
            float toMm = 1640f / mesh.bounds.size.y;
            float drop = 0f;
            int chin = 0;
            for (int i = 0; i < delta.Length; i++)
            {
                if (delta[i].sqrMagnitude == 0f) continue;
                var p = portrait[i];
                Assert.That(p.y, Is.InRange(1397f, 1432f), "The mouth moved an upper-face or neck vertex.");
                Assert.That(Mathf.Abs(p.x), Is.LessThan(40f));
                Assert.That(p.z, Is.Positive);
                float down = -delta[i].y * toMm;
                drop = Mathf.Max(drop, down);
                if (down > 3.8f) chin++;
            }
            Assert.That(chin, Is.GreaterThan(12));
            Assert.That(drop, Is.InRange(4.4f,7.4f));
            return (jaw, chin, drop);
        }

        private static IEnumerator Observe(PlayerMotor motor, CharacterRig rig, string model)
        {
            const int fps = 60, idle = 5 * fps, total = idle + 2 * fps;
            for (var i = 0; i < 5; i++) yield return null;
            var skin = rig.GetComponentsInChildren<SkinnedMeshRenderer>()
                .FirstOrDefault(r => r.enabled && r.sharedMaterials.Any(m => Acts(m, model)));
            Assert.That(skin, Is.Not.Null, model == HeroRunway.Meshy ? "The visible hero needs the ZX_HERO shader variant."
                : "Kaya's face needs the ZX_FACE shader variant on kaya_rosto_cor.");
            var block = new MaterialPropertyBlock();
            var faceId = Shader.PropertyToID("_ZxFace");
            var actingId = Shader.PropertyToID("_ZxActing");
            var mesh = skin.sharedMesh;
            var old = model == HeroRunway.Meshy;
            var (jaw, chin, drop) = old ? Jaw(mesh) : (-1, 0, 0f);
            var locks = old ? new[] { "LocksSide", "LocksLift", "LocksTrail" } : new string[0];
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
            float maxJaw = 0f, minJaw = 1f, archMin = 1f, archMax = -1f;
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
                Assert.That(block.HasVector(actingId), Is.True);
                var acting = block.GetVector(actingId);
                Assert.That(acting.x, Is.InRange(0f, 1f));
                Assert.That(acting.y, Is.InRange(-1f, 1f));
                Assert.That(acting.z, Is.InRange(0f, 1f));
                Assert.That(acting.w, Is.InRange(0f, 1f));
                if (old) Assert.That(skin.GetBlendShapeWeight(jaw), Is.EqualTo(100f * acting.x).Within(0.01f),
                    "Lip opening and jaw must be driven from the same breath.");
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
                    Assert.That(acting.x, Is.LessThan(0.02f));
                    archMin = Mathf.Min(archMin, acting.y);
                    archMax = Mathf.Max(archMax, acting.y);
                }
                if (frame >= total - fps)
                {
                    Assert.That(motor.IsGrounded && motor.Sprinting, Is.True);
                    Assert.That(rig.Direct.Current, Is.SameAs(rig.Sprint));
                    Assert.That(motor.Velocity.z, Is.GreaterThan(6f));
                    exertion += face.w / fps;
                    maxJaw = Mathf.Max(maxJaw, acting.x);
                    minJaw = Mathf.Min(minJaw, acting.x);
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
            Assert.That(maxJaw - minJaw, Is.GreaterThan(0.17f), "The jaw did not cycle during sprint.");
            Assert.That(archMax - archMin, Is.GreaterThan(0.015f), "Brows remained static.");
            if (old)
            {
                Assert.That(maximum[widest] - minimum[widest], Is.GreaterThan(0.1f), "Hair remained rigid.");
                // A moving weight on an empty shape would still leave the hair rigid.
                var offsets = new Vector3[mesh.vertexCount];
                mesh.GetBlendShapeFrameVertices(indices[widest], 0, offsets, null, null);
                Assert.That(offsets.Any(v => v.sqrMagnitude > 0f), Is.True, "No hair vertices move.");
            }

            // Check that breathing survives the stop, then settles rather than
            // snapping back to a closed mouth or continuing at a running pace.
            PlayerInputReader.ScriptedMove = Vector2.zero;
            PlayerInputReader.ScriptedSprint = false;
            for (int i = 0; i < 2*fps; i++)
            {
                yield return null;
                skin.GetPropertyBlock(block);
                if (i == fps / 2) Assert.That(block.GetVector(actingId).w, Is.GreaterThan(0.5f));
            }
            float remaining = block.GetVector(actingId).w;
            Assert.That(remaining, Is.LessThan(0.36f));
            Debug.Log($"Hero jaw: {chin} chin vertices, drop {drop:F2} mm, sprint {minJaw:P0}–{maxJaw:P0}, recovery {remaining:P0}");
        }
    }
}
