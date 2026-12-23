using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The poses his clothes really take in the game, for Tools/Kaya/junta_poses.py: blows, gaits, and the extreme poses of the
    /// body bench. Run it again after changing the skeleton or the clips; the shirt is shaped over all of them at once.
    /// </summary>
    [Explicit("Writes Builds/kaya/poses for Tools/Kaya/junta_poses.py. Run it by name.")]
    public sealed class KayaPoseExport
    {
        private static string Folder => Path.Combine(Application.dataPath, "..", "..", "Builds", "kaya", "poses");

        private static string F(float x) => x.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Each bone's skinning matrix and each shape's weight, one per line.</summary>
        private static void Save(KayaRig kaya, string name)
        {
            var lines = new List<string>();
            var shirt = kaya.Renderer(KayaBody.Shirt);
            var toRoot = kaya.transform.worldToLocalMatrix;
            foreach (var r in new[] { kaya.Renderer("corpo"), shirt })
                for (var i = 0; i < r.bones.Length; i++)
                {
                    var m = toRoot * r.bones[i].localToWorldMatrix * r.sharedMesh.bindposes[i];
                    lines.Add("osso " + r.bones[i].name + " " + string.Join(" ", Enumerable.Range(0, 16).Select(k => F(m[k / 4, k % 4]))));
                }

            for (var i = 0; i < shirt.sharedMesh.blendShapeCount; i++)
                lines.Add("forma " + shirt.sharedMesh.GetBlendShapeName(i) + " " + F(shirt.GetBlendShapeWeight(i)));
            Directory.CreateDirectory(Folder);
            File.WriteAllLines(Path.Combine(Folder, name + ".txt"), lines);
        }

        [UnityTest]
        public IEnumerator Extremes() => HeroRunway.Run(0f, false, (motor, rig) => HeroSkinWeightTests.Flatten(Hold(motor, rig)), 1600, HeroRunway.Kaya);

        private static IEnumerator Hold(PlayerMotor motor, CharacterRig rig)
        {
            var kaya = rig.GetComponent<KayaRig>();
            var animator = motor.GetComponent<CharacterAnimator>();
            for (var i = 0; i < 20; i++) yield return null;
            Physics.Raycast(motor.transform.position + Vector3.up, Vector3.down, out var ground, 3f);
            var legs = motor.gameObject.AddComponent<BodyBenchLegs>();
            legs.Rig = rig;
            legs.FloorY = ground.point.y;
            foreach (var name in BodyBench.PoseNames)
            {
                if (name.StartsWith("mao-a") || name.StartsWith("mao-r") || name == "punho-fechado" || name.StartsWith("pegada")) continue;
                BodyBench.TryGetPose(name, out var pose);
                animator.PreviewClip = MotionClip.Still(pose);
                animator.PreviewTime = 0f;
                legs.Held = pose;
                for (var i = 0; i < 40; i++) yield return null;
                Save(kaya, "p_" + name);
            }

            animator.PreviewClip = null;
        }

        [UnityTest]
        public IEnumerator Gaits() => HeroRunway.Run(0f, false, Move, 700, HeroRunway.Kaya);

        private static IEnumerator Move(PlayerMotor motor, CharacterRig rig)
        {
            var kaya = rig.GetComponent<KayaRig>();
            var presenter = motor.GetComponent<HeroPresenter>();
            for (var i = 0; i < 20; i++) yield return null;
            foreach (var (gait, tilt) in new[] { ("walk", 0.5f), ("run", 1f), ("sprint", 1f), ("jump", 1f), ("stop", 0f), ("crouch", 0.28f) })
            {
                presenter.Crouching = () => gait == "crouch";
                PlayerInputReader.ScriptedMove = Vector2.up * tilt;
                PlayerInputReader.ScriptedSprint = gait == "sprint";
                PlayerInputReader.ScriptedJump = gait == "jump";
                for (var frame = 1; frame <= 60; frame++)
                {
                    yield return null;
                    if (frame % 10 == 0) Save(kaya, "m_" + gait + frame.ToString("00"));
                }
            }
        }

        [Test]
        public void Clips()
        {
            var holder = new GameObject("Golpes");
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                foreach (var (name, clip, at) in new[]
                {
                    ("sprint", rig.Sprint, new[] { 0.12f, 0.37f, 0.62f, 0.87f }),
                    ("draw", rig.DrawSword, new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f }),
                    ("sheathe", rig.SheatheSword, new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f }),
                    ("cut1", rig.BasicAttack1, new[] { 0.03f, 0.15f, 0.3f, 0.4f, 0.5f, 0.6f, 0.75f, 0.9f }),
                    ("cut2", rig.BasicAttack2, new[] { 0.05f, 0.2f, 0.3f, 0.42f, 0.5f, 0.6f, 0.75f, 0.9f }),
                    ("heavy", rig.HeavyAttack, new[] { 0.1f, 0.2f, 0.33f, 0.45f, 0.55f, 0.65f, 0.8f, 0.92f }),
                })
                    foreach (var t in at)
                    {
                        Strike(rig, clip, t);
                        Save(kaya, "c_" + name + Mathf.RoundToInt(t * 100).ToString("00"));
                    }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        /// <summary>Puts him at a moment (0 to 1) of a clip, as the game does, without waiting for a frame.</summary>
        internal static void Strike(CharacterRig rig, DirectClip clip, float at)
        {
            var skeleton = rig.Direct.Skeleton;
            var turns = skeleton.Bones.Select(b => b.localRotation).ToArray();
            clip.Sample(clip.Duration * at, false, turns, out _);
            for (var b = 0; b < turns.Length; b++) skeleton.Bones[b].localRotation = turns[b];
            rig.GetComponent<KayaRig>().Solve();
        }
    }
}
