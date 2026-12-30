using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Characters;

namespace Zeldexile.Tests
{
    /// <summary>
    /// Anahí's fine skeleton (Tools/Anahi/a58_ossos.py): the muscles answer the pose and give everything back at rest, the bones of the
    /// face make her expressions, and the skin stays whole where the meshes meet.
    /// </summary>
    public sealed class AnahiBonesTests
    {
        private GameObject _holder;
        private CharacterRig _rig;
        private KayaRig _body;

        [SetUp]
        public void Build()
        {
            _holder = new GameObject("Anahí em teste");
            _rig = CharacterRig.Build(_holder.transform, HeroRunway.Style(HeroRunway.Anahi));
            _body = _rig != null ? _rig.GetComponent<KayaRig>() : null;
            Assert.That(_body, Is.Not.Null);
        }

        [TearDown]
        public void Clear() => Object.DestroyImmediate(_holder);

        private ModelledFace Face => _body.Renderer(KayaBody.Face).GetComponent<HeroExpression>().Modelled;

        private static Vector3[] Baked(SkinnedMeshRenderer skin)
        {
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var points = mesh.vertices;
            Object.DestroyImmediate(mesh);
            for (var i = 0; i < points.Length; i++) points[i] = skin.transform.TransformPoint(points[i]);
            return points;
        }

        private void Turn(string bone, Vector3 axis, float degrees)
        {
            var t = _body.Bones[bone];
            t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }

        private float Moved(string muscle)
        {
            for (var i = 0; i < _body.Muscles.Count; i++)
                if (_body.Muscles.Bone(i).name == muscle) return _body.Muscles.Moved(i);
            Assert.Fail("Falta o músculo " + muscle);
            return 0f;
        }

        [Test]
        public void SkeletonIsAsFineAsTheOneAskedFor()
        {
            var data = KayaBody.Data(_body.Hero);
            Assert.That(_body.SkeletonBones, Is.EqualTo(data.ossos));
            var hair = _body.Bones["Hips"].GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Cabelo"));
            Assert.That(_body.SkeletonBones - hair, Is.GreaterThanOrEqualTo(462), "Fora o cabelo.");
            Assert.That(_body.Muscles.Count, Is.EqualTo(data.musculos.Length).And.GreaterThanOrEqualTo(80));
            Assert.That(Face.FaceBones, Is.EqualTo(data.rostoOssos.Length).And.GreaterThanOrEqualTo(190));
            Assert.That(Face.Measured, Is.True, "The lids are still found on the mesh.");
            foreach (var id in _body.Pieces)
            {
                var skin = _body.Renderer(id);
                Assert.That(skin.bones.All(b => b != null), Is.True, id);
                Assert.That(skin.sharedMesh.boneWeights.Count(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.01f), Is.Zero, id);
            }
        }

        [Test]
        public void KayaHasNoneOfThem()
        {
            var holder = new GameObject("Kaya em teste");
            try
            {
                Assert.That(CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya)).GetComponent<KayaRig>().Muscles, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void MusclesAnswerTheirOwnLimbAndGiveItBack()
        {
            _body.Solve();
            for (var i = 0; i < _body.Muscles.Count; i++) Assert.That(_body.Muscles.Moved(i), Is.LessThan(0.0015f), _body.Muscles.Bone(i).name + " with the arms down.");
            var rest = _body.Bones.Values.Where(t => t != null).ToDictionary(t => t, t => t.localRotation);
            var before = Enumerable.Range(0, _body.Muscles.Count).Select(i => _body.Muscles.Bone(i).localPosition).ToArray();

            Vector3 arm = _body.Bones["LeftHand"].position - _body.Bones["LeftForeArm"].position;
            Turn("LeftForeArm", Vector3.Cross(arm, Vector3.forward).normalized, 110f);
            Turn("RightUpLeg", Vector3.right, -95f);
            Turn("RightLeg", Vector3.right, 115f);
            _body.Solve();
            Assert.That(_body.Muscles.Of(BodySign.cotovelo, false), Is.GreaterThan(0.85f));
            Assert.That(_body.Muscles.Of(BodySign.cotovelo, true), Is.LessThan(0.05f));
            Assert.That(_body.Muscles.Of(BodySign.quadril_flete, true), Is.GreaterThan(0.8f));
            Assert.That(_body.Muscles.Of(BodySign.quadril_estende, true), Is.Zero);
            Assert.That(_body.Muscles.Of(BodySign.quadril_flete, false), Is.LessThan(0.05f));
            Assert.That(_body.Muscles.Of(BodySign.joelho, true), Is.GreaterThan(0.8f));
            Assert.That(Moved("LeftArmBiceps"), Is.InRange(0.004f, 0.016f));
            Assert.That(Moved("RightArmBiceps"), Is.LessThan(0.001f));
            Assert.That(Moved("RightKneeCap"), Is.InRange(0.002f, 0.01f));
            Assert.That(Moved("LeftKneeCap"), Is.LessThan(0.001f));

            foreach (var turn in rest) turn.Key.localRotation = turn.Value;
            _body.Solve();
            for (var i = 0; i < before.Length; i++) Assert.That((_body.Muscles.Bone(i).localPosition - before[i]).magnitude, Is.LessThan(1e-6f), _body.Muscles.Bone(i).name);
        }

        [Test]
        public void TheWholeBodyMayTurnWithoutStirringAMuscle()
        {
            _body.Solve();
            _holder.transform.SetPositionAndRotation(new Vector3(140f, 32f, -75f), Quaternion.Euler(0f, 133f, 0f));
            _body.Solve();
            for (var i = 0; i < _body.Muscles.Count; i++) Assert.That(_body.Muscles.Moved(i), Is.LessThan(0.0015f), _body.Muscles.Bone(i).name);
        }

        [Test]
        public void NeckStaysOneSkinWithTheArmsUpAndTheHeadTurned()
        {
            var body = _body.Renderer("corpo");
            var face = _body.Renderer(KayaBody.Face);
            Vector3[] a = Baked(body), b = Baked(face);
            var near = new Dictionary<Vector3Int, int>();
            for (var i = 0; i < a.Length; i++) near[Vector3Int.RoundToInt(a[i] * 5000f)] = i;
            var pairs = new List<(int body, int face)>();
            for (var i = 0; i < b.Length; i++)
                if (near.TryGetValue(Vector3Int.RoundToInt(b[i] * 5000f), out var other) && (a[other] - b[i]).magnitude < 0.0001f) pairs.Add((other, i));
            Assert.That(pairs.Count, Is.GreaterThan(80), "The two meshes meet at the neck.");

            foreach (var (side, sign) in new[] { ("Left", 1f), ("Right", -1f) })
            {
                Turn(side + "Shoulder", Vector3.forward, -20f * sign);
                Turn(side + "Arm", Vector3.forward, -120f * sign);
            }

            Turn("Head", Vector3.up, 50f);
            _body.Solve();
            Assert.That(_body.Muscles.Of(BodySign.braco_alto, false), Is.GreaterThan(0.6f));
            a = Baked(body);
            b = Baked(face);
            Assert.That(pairs.Max(p => (a[p.body] - b[p.face]).magnitude), Is.LessThan(0.0003f));
        }

        [Test]
        public void BonesOfTheFaceMakeTheExpressions()
        {
            var face = Face;
            var bones = _body.Bones;
            var still = new FaceHold();
            face.Hold(still);
            var rest = KayaBody.Data(_body.Hero).rostoOssos.ToDictionary(n => n, n => bones[n].localPosition);
            float Went(string bone) => bones[bone].parent.TransformVector(bones[bone].localPosition - rest[bone]).magnitude;
            var skin = _body.Renderer(KayaBody.Face);
            var neutral = Baked(skin);

            face.Hold(new FaceHold().With("jawOpen", 1f));
            Assert.That(Went("FaceChin"), Is.GreaterThan(0.010f), "The chin goes down with the jaw.");
            Assert.That(Went("FaceTeethLow"), Is.GreaterThan(0.005f));
            Assert.That(Went("FaceForeheadC1"), Is.LessThan(0.001f));
            var open = Baked(skin);
            Assert.That(open.Select((p, i) => (p - neutral[i]).magnitude).Max(), Is.InRange(0.022f, 0.034f), "As far as the shape was modelled.");

            face.Hold(new FaceHold().With("eyeBlinkLeft", 1f));
            Assert.That((bones["FaceLidL02"].position - bones["FaceLidL06"].position).magnitude, Is.LessThan(0.45f * (bones["FaceLidR02"].position - bones["FaceLidR06"].position).magnitude),
                "The left lids meet and the right ones do not.");

            face.Hold(still);
            foreach (var name in rest.Keys) Assert.That(Went(name), Is.LessThan(1e-5f), name + " comes back.");
            var again = Baked(skin);
            Assert.That(again.Select((p, i) => (p - neutral[i]).magnitude).Max(), Is.LessThan(0.00002f));
        }

        [Test]
        public void CostsNextToNothing()
        {
            _body.Solve();
            var clock = Stopwatch.StartNew();
            for (var i = 0; i < 500; i++) _body.Muscles.Solve();
            var each = clock.Elapsed.TotalMilliseconds / 500.0;
            TestContext.WriteLine($"[ossos] músculos: {each * 1000.0:F0} us por quadro");
            Assert.That(each, Is.LessThan(0.25));
        }
    }
}
