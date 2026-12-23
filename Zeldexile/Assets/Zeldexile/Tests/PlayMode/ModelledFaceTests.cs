using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Object = UnityEngine.Object;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The modelled face on a small mesh made here: a front with two almond eyes, a chin and a nose, two balls and the 52 shapes. The
    /// real face is proved by the capture "-zxrosto"; here what must hold for any face.
    /// </summary>
    public sealed class ModelledFaceTests
    {
        private const float Frame = 1f / 60f, Ball = 0.0135f;
        private static readonly string[] Arkit = (
            "eyeBlinkLeft eyeBlinkRight eyeLookDownLeft eyeLookDownRight eyeLookInLeft eyeLookInRight eyeLookOutLeft eyeLookOutRight eyeLookUpLeft eyeLookUpRight " +
            "eyeSquintLeft eyeSquintRight eyeWideLeft eyeWideRight jawForward jawLeft jawRight jawOpen mouthClose mouthFunnel mouthPucker mouthLeft mouthRight " +
            "mouthSmileLeft mouthSmileRight mouthFrownLeft mouthFrownRight mouthDimpleLeft mouthDimpleRight mouthStretchLeft mouthStretchRight mouthRollLower mouthRollUpper " +
            "mouthShrugLower mouthShrugUpper mouthPressLeft mouthPressRight mouthLowerDownLeft mouthLowerDownRight mouthUpperUpLeft mouthUpperUpRight browDownLeft " +
            "browDownRight browInnerUp browOuterUpLeft browOuterUpRight cheekPuff cheekSquintLeft cheekSquintRight noseSneerLeft noseSneerRight tongueOut").Split(' ');

        private GameObject _root;
        private Transform _head;
        private SkinnedMeshRenderer _skin, _balls;
        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        private static readonly EyeData[] Limits =
        {
            new EyeData { osso = "LeftEye", raio = Ball, fora = 26f, dentro = 22f, cima = 14f, baixo = 17f },
            new EyeData { osso = "RightEye", raio = Ball, fora = 25f, dentro = 23f, cima = 13f, baixo = 18f }
        };

        [TearDown]
        public void Clear()
        {
            if (_root == null) return;
            Object.DestroyImmediate(_skin.sharedMesh);
            Object.DestroyImmediate(_root);
            _bones.Clear();
        }

        /// <summary>The head stands turned and away from the origin, and the bones of the eyes rest at odd angles: nothing may count on either.</summary>
        private ModelledFace Build(params string[] without)
        {
            Clear();
            _root = new GameObject("Rosto de teste");
            _root.transform.SetPositionAndRotation(new Vector3(31f, 4f, -12f), Quaternion.Euler(0f, 137f, 0f));
            _head = Child("Head", _root.transform, new Vector3(0f, 1.5f, 0f), Quaternion.Euler(3f, 20f, 8f));
            var turn = _root.transform.rotation;
            var eyes = new Dictionary<string, Vector3> { ["LeftEye"] = new Vector3(-0.031f, 1.57f, 0.055f), ["RightEye"] = new Vector3(0.031f, 1.57f, 0.055f) };
            foreach (var eye in eyes)
            {
                var bone = Child(eye.Key, _head, Vector3.zero, Quaternion.Euler(-90f, 0f, eye.Value.x > 0f ? 180f : 0f));
                bone.position = _root.transform.TransformPoint(eye.Value);
            }

            var points = new List<Vector3>();
            var faces = new List<int>();
            var lids = new List<(int at, int side, bool upper, float y)>();
            for (var side = 0; side < 2; side++)
            {
                var centre = eyes[side == 0 ? "LeftEye" : "RightEye"];
                for (var row = 0; row < 4; row++)
                    for (var i = -4; i <= 4; i++)
                    {
                        // Rows, top to bottom: the brow, the upper edge, the lower edge, the cheek.
                        var x = i * 0.25f;
                        var arch = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x));
                        var y = row == 0 ? 1.3f : row == 1 ? 0.52f * arch : row == 2 ? -0.60f * arch : -1.3f;
                        if (row == 1 || row == 2) lids.Add((points.Count, side, row == 1, y));
                        points.Add(centre + new Vector3(x, y, Mathf.Sqrt(Mathf.Max(0.1f, 1.1f - 0.6f * x * x - 0.5f * y * y))) * Ball);
                    }

                var first = side * 36;
                foreach (var row in new[] { 0, 2 })
                    for (var i = 0; i < 8; i++)
                    {
                        var a = first + row * 9 + i;
                        faces.AddRange(new[] { a, a + 1, a + 9, a + 1, a + 10, a + 9 });
                    }
            }

            var rest = points.Count;
            points.AddRange(new[]
            {
                new Vector3(-0.069f, 1.57f, 0.02f), new Vector3(0.069f, 1.57f, 0.02f), new Vector3(0f, 1.468f, 0.06f), new Vector3(0f, 1.535f, 0.092f)
            });
            faces.AddRange(new[] { rest, rest + 1, rest + 2, rest, rest + 3, rest + 1 });
            var bind = _head.worldToLocalMatrix * _root.transform.localToWorldMatrix;
            var mesh = new Mesh { name = "Teste_Rosto", vertices = points.ToArray(), triangles = faces.ToArray() };
            mesh.bindposes = new[] { bind };
            mesh.boneWeights = points.Select(_ => new BoneWeight { boneIndex0 = 0, weight0 = 1f }).ToArray();
            foreach (var name in Arkit)
            {
                if (without.Contains(name)) continue;
                var moves = new Vector3[points.Count];
                moves[rest + 2] = Vector3.down * 0.0001f;
                foreach (var (at, side, upper, y) in lids)
                {
                    if (!name.EndsWith(side == 0 ? "Left" : "Right")) continue;
                    var full = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((points[at].x - (side == 0 ? -0.031f : 0.031f)) / Ball, 2f)));
                    var shut = -0.42f * full;
                    float move = 0f;
                    if (name.StartsWith("eyeBlink")) move = shut - y;
                    else if (name.StartsWith("eyeSquint")) move = (upper ? -0.10f : 0.13f) * full;
                    else if (name.StartsWith("eyeWide")) move = (upper ? 0.16f : -0.05f) * full;
                    else if (name.StartsWith("eyeLookUp")) move = (upper ? 0.15f : 0.04f) * full;
                    else if (name.StartsWith("eyeLookDown")) move = (upper ? -0.30f : -0.06f) * full;
                    moves[at] = Vector3.up * (move * Ball);
                }

                mesh.AddBlendShapeFrame(name, 100f, moves, null, null);
            }

            _skin = new GameObject("rosto").AddComponent<SkinnedMeshRenderer>();
            _skin.transform.SetParent(_root.transform, false);
            _skin.sharedMesh = mesh;
            _skin.bones = new[] { _head };
            _skin.sharedMaterial = new Material(Shader.Find("Zeldexile/ToonOutlineTextured"));
            _balls = new GameObject("olhos").AddComponent<SkinnedMeshRenderer>();
            _balls.transform.SetParent(_root.transform, false);
            return ModelledFace.Fit(_root.transform, _skin, _balls, _bones, Limits);
        }

        private Transform Child(string name, Transform parent, Vector3 at, Quaternion turn)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent, false);
            bone.localPosition = at;
            bone.localRotation = turn;
            return _bones[name] = bone;
        }

        private FaceCue Cue(float time) => new FaceCue { Dt = Frame, Time = time, BlinkAge = 9f, Effort = -0.6f, Stray = 1f, State = Locomotion.Grounded };

        /// <summary>Where a ball looks, degrees to her right and up, read from its bone against the rest pose.</summary>
        private Vector2 Gaze(string eye, Quaternion rest)
        {
            // What was ahead of the body when the bone rested, now.
            var ahead = _bones[eye].rotation * (Quaternion.Inverse(rest) * _root.transform.forward);
            var d = Quaternion.Inverse(_root.transform.rotation) * ahead;
            return new Vector2(Mathf.Atan2(d.x, d.z), Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f))) * Mathf.Rad2Deg;
        }

        [Test]
        public void TheShapesAreArkitsAndPairsStandTogether()
        {
            Assert.That(ModelledFace.Names, Is.EquivalentTo(Arkit));
            Assert.That(ModelledFace.Shapes, Is.EqualTo(52));
            for (var i = 0; i < ModelledFace.Shapes; i++)
                if (ModelledFace.Names[i].EndsWith("Left") && ModelledFace.Names.Contains(ModelledFace.Names[i].Replace("Left", "Right")))
                    Assert.That(ModelledFace.Names[i + 1], Is.EqualTo(ModelledFace.Names[i].Replace("Left", "Right")));
            // The lids find their side by the parity of the shape.
            foreach (var shape in new[] { FaceShape.eyeBlinkLeft, FaceShape.eyeSquintLeft, FaceShape.eyeWideLeft }) Assert.That((int)shape & 1, Is.Zero);
            foreach (var (name, face) in FaceCapture.Expressions())
                foreach (var shape in face.Shapes)
                {
                    Assert.That(Arkit, Does.Contain(shape.Key), name);
                    Assert.That(shape.Value, Is.InRange(0f, 1f), name + " " + shape.Key);
                }
        }

        [Test]
        public void AMissingShapeIsNamedAndTheRestActs()
        {
            var face = Build("mouthSmileLeft", "eyeSquintRight");
            Assert.That(face.Missing, Is.EquivalentTo(new[] { "mouthSmileLeft", "eyeSquintRight" }));
            Assert.That(face.HasEyes, Is.True);
            face.Hold(FaceCapture.Expressions()[2].face);
            Assert.That(_skin.GetBlendShapeWeight(_skin.sharedMesh.GetBlendShapeIndex("mouthSmileRight")), Is.EqualTo(68f).Within(0.01f));
            Assert.That(Build().Missing, Is.Empty);
        }

        [Test]
        public void TheBallsTurnTheRightWayAndStopAtTheirLimits()
        {
            var face = Build();
            Quaternion left = _bones["LeftEye"].rotation, right = _bones["RightEye"].rotation;
            for (var way = 0; way < 16; way++)
            {
                var angle = way * Mathf.PI / 8f;
                var asked = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                face.Hold(new FaceHold { Look = asked * 9f });
                Assert.That(Vector2.Distance(Gaze("LeftEye", left), asked * 9f), Is.LessThan(0.3f), "left, way " + way);
                Assert.That(Vector2.Distance(Gaze("RightEye", right), asked * 9f), Is.LessThan(0.3f), "right, way " + way);
                face.Hold(new FaceHold { Look = asked * 80f });
                Vector2 l = Gaze("LeftEye", left), r = Gaze("RightEye", right);
                Assert.That(l.x, Is.InRange(-26.1f, 22.1f));
                Assert.That(l.y, Is.InRange(-17.1f, 14.1f));
                Assert.That(r.x, Is.InRange(-23.1f, 25.1f));
                Assert.That(r.y, Is.InRange(-18.1f, 13.1f));
                Assert.That(l.magnitude, Is.GreaterThan(11f), "It gives up before its limit.");
            }

            // The lids go along.
            face.Hold(new FaceHold { Look = new Vector2(0f, -80f) });
            Assert.That(face.WeightOf(FaceShape.eyeLookDownLeft), Is.EqualTo(1f).Within(0.01f));
            face.Hold(new FaceHold { Look = new Vector2(80f, 0f) });
            Assert.That(face.WeightOf(FaceShape.eyeLookInLeft), Is.GreaterThan(0.9f));
            Assert.That(face.WeightOf(FaceShape.eyeLookOutRight), Is.GreaterThan(0.8f));
            Assert.That(face.WeightOf(FaceShape.eyeLookOutLeft) + face.WeightOf(FaceShape.eyeLookInRight), Is.Zero);
        }

        [Test]
        public void TheBlinkShutsFastAndOpensSlowlyAndTheLidsMeet()
        {
            Assert.That(ModelledFace.Blink(-0.01f), Is.Zero);
            Assert.That(ModelledFace.Blink(0.075f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(ModelledFace.Blink(0.4f), Is.Zero.Within(0.001f));
            float shutting = 0f, opening = 0f;
            for (var t = 0f; t < 0.4f; t += 0.001f)
            {
                var w = ModelledFace.Blink(t);
                if (w <= 0.05f || w >= 0.95f) continue;
                if (t < 0.08f) shutting += 0.001f;
                else opening += 0.001f;
            }

            Assert.That(opening, Is.GreaterThan(2f * shutting));

            var face = Build();
            Assert.That(face.Measured, Is.True, "The edges of the lids were not found.");
            face.Hold(new FaceHold());
            Assert.That(face.LidGap(true), Is.EqualTo(1.12f).Within(0.02f));
            face.Hold(FaceCapture.Expressions()[1].face);
            Assert.That(face.LidGap(true), Is.Zero.Within(0.02f));
            Assert.That(face.LidGap(false), Is.Zero.Within(0.02f));
        }

        [Test]
        public void NoMixtureOfDeedsBreaksTheFace()
        {
            var face = Build();
            var dice = new System.Random(7);
            float Roll() => (float)dice.NextDouble();
            var actions = (ActionKind[])Enum.GetValues(typeof(ActionKind));
            var states = (Locomotion[])Enum.GetValues(typeof(Locomotion));
            var moods = (Mood[])Enum.GetValues(typeof(Mood));
            var cue = Cue(0f);
            var blink = 9f;
            for (var frame = 0; frame < 6000; frame++)
            {
                if (frame % 20 == 0)
                {
                    cue.Hurt = Roll() < 0.15f;
                    cue.Aiming = Roll() < 0.2f;
                    cue.Guarding = Roll() < 0.2f;
                    cue.Intent = Roll() < 0.3f;
                    cue.Diving = Roll() < 0.1f;
                    cue.Acting = Roll() < 0.4f;
                    cue.Restful = Roll() < 0.3f;
                    cue.Flash = Roll() < 0.1f;
                    cue.Listening = Roll() < 0.2f;
                    cue.Action = actions[dice.Next(actions.Length)];
                    cue.State = states[dice.Next(states.Length)];
                    cue.Heard = moods[dice.Next(moods.Length)];
                    cue.Rise = Roll() * 30f - 18f;
                    cue.Effort = Roll() * 2f - 1f;
                    cue.Rain = Roll();
                    cue.Flush = Roll();
                    cue.Opening = Roll();
                    cue.Prayer = Roll() < 0.1f ? 1f : 0f;
                    cue.Glance = new Vector2(Roll() * 2f - 1f, Roll() * 2f - 1f);
                    cue.Fixed = Roll() < 0.5f;
                    cue.Point = _head.position + UnityEngine.Random.onUnitSphere * (0.1f + 5f * Roll());
                    if (Roll() < 0.2f) face.Feel(moods[dice.Next(moods.Length)], Roll() * 2f, 1f);
                    if (Roll() < 0.3f) blink = 0f;
                }

                blink += Frame;
                cue.BlinkAge = blink;
                cue.Time = frame * Frame;
                cue.Progress = frame % 20 / 20f;
                cue.Inhale = 0.5f + 0.5f * Mathf.Sin(cue.Time * 5f);
                face.Act(cue);
                for (var i = 0; i < ModelledFace.Shapes; i++)
                    if (!(_skin.GetBlendShapeWeight(i) >= 0f && _skin.GetBlendShapeWeight(i) <= 100.001f)) Assert.Fail(Arkit[i] + " = " + _skin.GetBlendShapeWeight(i));
                foreach (var left in new[] { true, false })
                {
                    Assert.That(face.LidGap(left), Is.InRange(-0.12f, 1.45f), "Lids through each other, or torn open, at frame " + frame);
                    if (ModelledFace.Blink(blink) > 0.99f) Assert.That(face.LidGap(left), Is.LessThan(0.08f), "A blink that does not shut, at frame " + frame);
                }

                Assert.That(face.WeightOf(FaceShape.mouthClose), Is.LessThanOrEqualTo(face.WeightOf(FaceShape.jawOpen) + 0.01f));
                Assert.That(Mathf.Min(face.WeightOf(FaceShape.mouthSmileLeft), face.WeightOf(FaceShape.mouthFrownLeft)), Is.LessThan(0.35f));
            }
        }

        [Test]
        public void TheEyesHoldTheirPlaceWhileTheHeadSwaysAndMeetOnWhatIsNear()
        {
            var face = Build();
            Quaternion left = _bones["LeftEye"].rotation, right = _bones["RightEye"].rotation;
            var stand = _head.localRotation;
            var between = (_bones["LeftEye"].position + _bones["RightEye"].position) * 0.5f;
            var cue = Cue(0f);
            cue.Fixed = true;
            cue.Point = between + _root.transform.rotation * new Vector3(0.5f, 0.2f, 3f);
            for (var frame = 0; frame < 240; frame++)
            {
                cue.Time = frame * Frame;
                _head.localRotation = Quaternion.Euler(4f * Mathf.Sin(cue.Time * 12f), 5f * Mathf.Sin(cue.Time * 7f), 0f) * stand;
                face.Act(cue);
                if (frame < 30) continue;
                var to = Quaternion.Inverse(_root.transform.rotation) * (cue.Point - (_bones["LeftEye"].position + _bones["RightEye"].position) * 0.5f);
                var want = new Vector2(Mathf.Atan2(to.x, to.z), Mathf.Asin(to.normalized.y)) * Mathf.Rad2Deg;
                var gaze = (Gaze("LeftEye", left) + Gaze("RightEye", right)) * 0.5f;
                Assert.That(Vector2.Distance(gaze, want), Is.LessThan(1.6f), "The eyes swim with the head at frame " + frame);
            }

            _head.localRotation = stand;
            float Cross()
            {
                for (var frame = 0; frame < 60; frame++) face.Act(cue);
                return Gaze("LeftEye", left).x - Gaze("RightEye", right).x;
            }

            cue.Point = between + _root.transform.forward * 20f;
            Assert.That(Cross(), Is.LessThan(0.6f));
            cue.Point = between + _root.transform.forward * 0.4f;
            Assert.That(Cross(), Is.InRange(7f, 10f));
        }

        [Test]
        public void AGlanceIsAJumpAndItIsShort()
        {
            var face = Build();
            var cue = Cue(0f);
            for (var frame = 0; frame < 60; frame++) face.Act(cue);
            cue.Time = 5f;
            cue.Glance = new Vector2(0.8f, 0f);
            var frames = 0;
            while (face.TurnOf(false).x < 11f && frames++ < 60) face.Act(cue);
            Assert.That(frames, Is.InRange(1, 6), "A saccade of 12 degrees takes some 60 ms.");
        }

        [Test]
        public void AMoodComesAndGoes()
        {
            var face = Build();
            var cue = Cue(0f);
            for (var frame = 0; frame < 60; frame++) face.Act(cue);
            Assert.That(face.WeightOf(FaceShape.mouthSmileLeft), Is.LessThan(0.2f), "At rest she hardly smiles.");
            face.Feel(Mood.Joy, 1.5f, 1f);
            for (var frame = 0; frame < 80; frame++) face.Act(cue);
            Assert.That(face.WeightOf(FaceShape.mouthSmileLeft), Is.GreaterThan(0.55f));
            for (var frame = 0; frame < 120; frame++) face.Act(cue);
            Assert.That(face.WeightOf(FaceShape.mouthSmileLeft), Is.LessThan(0.2f));
            Assert.That(face.WeightOf(FaceShape.jawOpen), Is.LessThan(0.05f), "Nobody rests with an open mouth.");
        }

        [UnityTest]
        public IEnumerator KayaKeepsHisDrawnFace()
        {
            var rate = Time.captureFramerate;
            var root = new GameObject("Kaya");
            try
            {
                Time.captureFramerate = 60;
                foreach (var texture in new[] { "kaya_rosto_cor", "kaya_corpo_cor", "kaya_olhos_cor", "kaya_cabelo_cor" })
                    Assert.That(HeroMaterials.Of(HeroModel.Kaya, texture, null), Is.Null, texture);
                var actor = root.AddComponent<CharacterAnimator>();
                actor.enabled = false;
                actor.Rig = CharacterRig.Build(root.transform, HeroRunway.Style(HeroRunway.Kaya));
                var expression = actor.Rig.GetComponentInChildren<HeroExpression>();
                Assert.That(expression.Modelled, Is.Null);
                var skin = expression.GetComponent<SkinnedMeshRenderer>();
                expression.Feel(Mood.Laugh, 5f);
                var block = new MaterialPropertyBlock();
                for (var i = 0; i < 40; i++) yield return null;
                skin.GetPropertyBlock(block);
                Assert.That(block.HasVector("_ZxFace") && block.HasVector("_ZxActing"), Is.True);
                Assert.That(block.HasVector("_ZxHeadAt"), Is.False, "The frame of a modelled head would change his shadow.");
                foreach (var material in actor.Rig.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null && m.shader.name == "Zeldexile/ToonOutlineTextured"))
                {
                    Assert.That(material.IsKeywordEnabled("ZX_MODELLED_FACE") || material.IsKeywordEnabled("ZX_FACE_DETAIL"), Is.False, material.name);
                    Assert.That(material.GetFloat("_ShadowPull"), Is.GreaterThanOrEqualTo(0f), material.name);
                    // The numbers that were written in the shader before the hair had colours of its own.
                    Assert.That(material.GetColor("_HairTone"), Is.EqualTo(new Color(0.158f, 0.116f, 0.103f, 1f)));
                    Assert.That(material.GetColor("_HairTip"), Is.EqualTo(new Color(0.205f, 0.154f, 0.132f, 1f)));
                    Assert.That(material.GetColor("_HairLock"), Is.EqualTo(new Color(0.455f, 0.355f, 0.250f, 0.55f)));
                    Assert.That(material.GetColor("_HairDeep"), Is.EqualTo(new Color(0.098f, 0.070f, 0.066f, 1f)));
                    Assert.That(material.GetColor("_HairRing"), Is.EqualTo(new Color(0.058f, 0.048f, 0.042f, 1f)));
                    Assert.That(material.GetVector("_HairStrokes"), Is.EqualTo(new Vector4(0.134f, 0.88f, 1.12f, 0f)));
                    Assert.That(material.GetColor("_HairSheen"), Is.EqualTo(new Color(0f, 0f, 0f, 1f)));
                }
            }
            finally
            {
                Time.captureFramerate = rate;
                Object.Destroy(root);
            }
        }

        /// <summary>The acting of the hero's own component, on a walking body that has no face to move: what it asks for is read.</summary>
        [UnityTest]
        public IEnumerator TheDeedsOfTheBodyReachTheFace() => HeroRunway.Run(0f, false, Live, maxFrames: 1500, model: HeroRunway.Kaya);

        private static IEnumerator Live(PlayerMotor motor, CharacterRig rig)
        {
            var body = rig.GetComponent<KayaRig>();
            foreach (var name in new[] { "LeftEye", "RightEye" })
            {
                var eye = new GameObject(name).transform;
                eye.SetParent(body.Bones["Head"], false);
                eye.position = rig.Head.position + rig.transform.rotation * new Vector3(name == "LeftEye" ? -0.031f : 0.031f, 0.07f, 0.08f);
                ((Dictionary<string, Transform>)body.Bones)[name] = eye;
            }

            var drawn = rig.GetComponentInChildren<HeroExpression>();
            var skin = drawn.GetComponent<SkinnedMeshRenderer>();
            Object.DestroyImmediate(drawn);
            HeroExpression.FitModelled(rig, skin, body, Limits);
            var face = skin.GetComponent<HeroExpression>().Modelled;
            Assert.That(face, Is.Not.Null);
            var animator = rig.GetComponentInParent<CharacterAnimator>();
            float Of(FaceShape shape) => face.WeightOf(shape);
            IEnumerator Watch(int frames, Action each)
            {
                for (var i = 0; i < frames; i++)
                {
                    yield return null;
                    each();
                }
            }

            int blinks = 0;
            bool shut = false;
            float left = 0f, right = 0f, jaw = 0f, brow = 0f, smile = 0f;
            for (var w = Watch(600, () =>
                 {
                     var now = Of(FaceShape.eyeBlinkLeft) > 0.9f;
                     if (now && !shut) blinks++;
                     shut = now;
                     left = Mathf.Min(left, face.TurnOf(true).x);
                     right = Mathf.Max(right, face.TurnOf(true).x);
                     jaw = Mathf.Max(jaw, Of(FaceShape.jawOpen));
                     brow = Mathf.Max(brow, Of(FaceShape.browDownLeft));
                     smile = Mathf.Max(smile, Of(FaceShape.mouthSmileLeft));
                 }); w.MoveNext();) yield return w.Current;
            Assert.That(blinks, Is.InRange(2, 6), "Blinks in ten seconds at rest.");
            Assert.That(right - left, Is.GreaterThan(4f), "The eyes do not wander.");
            Assert.That(jaw, Is.LessThan(0.06f), "She rests with her mouth open.");
            Assert.That(brow, Is.LessThan(0.15f), "She frowns at nothing.");
            Assert.That(smile, Is.InRange(0.03f, 0.45f));

            PlayerInputReader.ScriptedMove = Vector2.up;
            PlayerInputReader.ScriptedSprint = true;
            float breath = 0f;
            for (var w = Watch(150, () => { breath = Mathf.Max(breath, Of(FaceShape.jawOpen)); brow = Mathf.Max(brow, Of(FaceShape.browDownLeft)); }); w.MoveNext();) yield return w.Current;
            Assert.That(breath, Is.InRange(0.05f, 0.4f), "Breath of a run.");
            Assert.That(brow, Is.GreaterThan(0.15f));
            PlayerInputReader.ScriptedMove = Vector2.zero;
            PlayerInputReader.ScriptedSprint = false;
            for (var w = Watch(60, () => { }); w.MoveNext();) yield return w.Current;

            PlayerInputReader.ScriptedJump = true;
            var wide = 0f;
            for (var w = Watch(80, () => wide = Mathf.Max(wide, Of(FaceShape.eyeWideLeft))); w.MoveNext();) yield return w.Current;
            Assert.That(wide, Is.GreaterThan(0.12f), "Open eyes in the air.");

            animator.Play(ActionKind.SlashHeavy);
            float teeth = 0f, frown = 0f;
            for (var w = Watch(100, () => { teeth = Mathf.Max(teeth, Of(FaceShape.mouthLowerDownLeft)); frown = Mathf.Max(frown, Of(FaceShape.browDownLeft)); }); w.MoveNext();) yield return w.Current;
            Assert.That(teeth, Is.GreaterThan(0.2f), "Clenched teeth.");
            Assert.That(frown, Is.GreaterThan(0.45f));

            animator.Play(ActionKind.Hurt);
            float squint = 0f, closed = 0f;
            for (var w = Watch(120, () => { squint = Mathf.Max(squint, Of(FaceShape.cheekSquintLeft)); closed = Mathf.Max(closed, Of(FaceShape.eyeBlinkLeft)); }); w.MoveNext();) yield return w.Current;
            Assert.That(closed, Is.GreaterThan(0.95f), "Reflex blink.");
            Assert.That(squint, Is.GreaterThan(0.35f));

            // The presenter would put the bow down again.
            rig.GetComponentInParent<HeroPresenter>().enabled = false;
            animator.Aiming = true;
            for (var w = Watch(90, () => { }); w.MoveNext();) yield return w.Current;
            Assert.That(Of(FaceShape.eyeSquintLeft), Is.GreaterThan(Of(FaceShape.eyeSquintRight) + 0.2f), "One eye narrows along the arrow.");
            animator.Aiming = false;
        }

        [Test]
        public void HerFaceAndHairHaveMaterialsOfTheirOwn()
        {
            var her = HeroModel.Of("anahi");
            Assert.That(her, Is.Not.Null);
            var keywords = new Dictionary<string, string>
            {
                ["anahi_rosto_cor"] = "ZX_MODELLED_FACE", ["anahi_tracos_cor"] = "ZX_FACE_DETAIL", ["anahi_boca_cor"] = "ZX_FACE_DETAIL", ["anahi_cabelo_cor"] = "ZX_HAIR"
            };
            foreach (var pair in keywords)
            {
                var material = HeroMaterials.Of(her, pair.Key, Texture2D.whiteTexture);
                Assert.That(material.shader.name, Is.EqualTo("Zeldexile/ToonOutlineTextured"), pair.Key);
                Assert.That(material.IsKeywordEnabled(pair.Value), Is.True, pair.Key);
                Assert.That(material.name, Is.EqualTo(pair.Key));
            }

            Assert.That(HeroMaterials.Of(her, "anahi_olhos_cor", Texture2D.whiteTexture).shader.name, Is.EqualTo("Zeldexile/HeroEye"));
            Assert.That(HeroMaterials.Of(her, "anahi_corpo_cor", Texture2D.whiteTexture), Is.Null, "Skin and clothes go the common way.");
        }

        [Test]
        public void TheShadersCompile([Values("Zeldexile/ToonOutlineTextured", "Zeldexile/HeroEye")] string name)
        {
            var shader = Shader.Find(name);
            Assert.That(shader, Is.Not.Null, name);
            Assert.That(shader.isSupported, Is.True, name);
            // Without it the eyes would be missing from the depth the water, the corners and the shadows read.
            var casts = new Material(shader);
            Assert.That(casts.FindPass("ShadowCaster"), Is.GreaterThanOrEqualTo(0), name);
            Object.DestroyImmediate(casts);
#if UNITY_EDITOR
            var keywords = name.EndsWith("HeroEye") ? new[] { "" } : new[] { "", "ZX_ENAMEL", "ZX_HERO", "ZX_FACE", "ZX_HAIR", "ZX_MODELLED_FACE", "ZX_FACE_DETAIL" };
            foreach (var keyword in keywords)
            {
                var material = new Material(shader);
                if (keyword != "") material.EnableKeyword(keyword);
                for (var pass = 0; pass < material.passCount; pass++) UnityEditor.ShaderUtil.CompilePass(material, pass, true);
                Object.DestroyImmediate(material);
            }

            var messages = UnityEditor.ShaderUtil.GetShaderMessages(shader);
            Assert.That(messages.Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Select(m => m.message + " " + m.file + ":" + m.line), Is.Empty);
            Assert.That(UnityEditor.ShaderUtil.ShaderHasError(shader), Is.False, name);
            foreach (var m in messages) Debug.Log(name + ": " + m.message + " " + m.file + ":" + m.line);
#endif
        }
    }
}
