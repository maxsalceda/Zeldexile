using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Characters;

namespace Zeldexile.Tests
{
    /// <summary>Kaya, the hero in the game: whole, on the rig's conventions, dressed in pieces that come off, and with
    /// joints that bend without tearing the skin.</summary>
    public sealed class KayaTests
    {
        private GameObject _holder;
        private CharacterRig _rig;
        private KayaRig _kaya;

        [SetUp]
        public void Build()
        {
            _holder = new GameObject("Kaya em teste");
            _rig = CharacterRig.Build(_holder.transform, HeroRunway.Style(HeroRunway.Kaya));
            _kaya = _rig != null ? _rig.GetComponent<KayaRig>() : null;
            Assert.That(_kaya, Is.Not.Null, "Kaya has his rig.");
        }

        [TearDown]
        public void Clear() => Object.DestroyImmediate(_holder);

        private static List<Vector3> Baked(SkinnedMeshRenderer skin)
        {
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var points = new List<Vector3>();
            mesh.GetVertices(points);
            Object.DestroyImmediate(mesh);
            for (var i = 0; i < points.Count; i++) points[i] = skin.transform.TransformPoint(points[i]);
            return points;
        }

        [Test]
        public void SkeletonSocketsAndPiecesAreAllThere()
        {
            var data = KayaBody.Data();
            // The count is the one Blender wrote beside the model (kaya_rig.json): a bone lost on import shows here.
            var skeleton = _kaya.Bones["Hips"].GetComponentsInChildren<Transform>(true)
                .Count(t => _kaya.Bones.TryGetValue(t.name, out var bone) && bone == t);
            Assert.That(skeleton, Is.EqualTo(data.ossos), "Bones.");
            foreach (var name in data.nucleo) Assert.That(_kaya.Bones.ContainsKey(name), Is.True, "Core bone " + name);
            Assert.That(_kaya.HalfJoints, Is.EqualTo(data.meias.Length), "Half joints.");
            Assert.That(_kaya.TwistBones, Is.EqualTo(data.torcoes.Sum(t => t.niveis.Length)), "Twist bones.");
            foreach (var socket in data.encaixes)
            {
                var place = _kaya.Socket(socket.nome);
                Assert.That(place, Is.Not.Null, "Socket " + socket.nome);
                Assert.That(place.parent.name, Is.EqualTo(socket.osso), socket.nome + " hangs on its bone.");
            }

            foreach (var piece in data.pecas)
            {
                Assert.That(_kaya.Renderer(piece.id), Is.Not.Null, "Piece " + piece.id);
                Assert.That(_kaya.IsWorn(piece.id), Is.EqualTo(!piece.guardada), piece.id + " at the start.");
                foreach (var material in _kaya.Renderer(piece.id).sharedMaterials)
                    Assert.That(material != null && material.mainTexture != null, Is.True, piece.id + " has its textures.");
            }
        }

        [Test]
        public void StandsOnTheRigConventions()
        {
            Assert.That(_rig.ArmR.position.x, Is.GreaterThan(_rig.ArmL.position.x), "Right arm must be on +X.");
            Assert.That(_rig.LegR.position.x, Is.GreaterThan(_rig.LegL.position.x), "Right leg must be on +X.");
            Assert.That(_rig.Hips.localPosition.x, Is.EqualTo(0f).Within(0.001f), "Hips over the origin.");
            var body = Baked(_kaya.Renderer("corpo"));
            var hair = Baked(_kaya.Renderer("cabelo"));
            var sandals = Baked(_kaya.Renderer("alpercatas"));
            Assert.That(sandals.Min(p => p.y), Is.EqualTo(0f).Within(0.004f), "Soles on the ground.");
            Assert.That(hair.Max(p => p.y) - body.Min(p => p.y), Is.EqualTo(KayaBody.Data().altura).Within(0.015f), "Height.");
            var head = _kaya.Bones["Head"].position;
            Assert.That(_kaya.Socket("Encaixe_Rosto").position.z, Is.GreaterThan(head.z), "Face must look toward +Z.");
            foreach (var part in new[] { GearPart.SwordHand, GearPart.SwordBack, GearPart.ShieldHand, GearPart.ShieldBack })
                Assert.That(_rig.GetComponentsInChildren<Renderer>(true).Any(r => CharacterRig.Classify(r.name) == part), Is.True, $"Gear {part}.");
        }

        [Test]
        public void EveryVertexHangsOnBonesThatExist()
        {
            foreach (var id in _kaya.Pieces)
            {
                var skin = _kaya.Renderer(id);
                Assert.That(skin.bones.All(b => b != null), Is.True, id + " has every bone.");
                Assert.That(skin.bones.Length, Is.EqualTo(skin.sharedMesh.bindposes.Length), id + " bind poses.");
                var loose = skin.sharedMesh.boneWeights.Count(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.01f);
                Assert.That(loose, Is.Zero, id + " vertices without full weight.");
            }
        }

        [Test]
        public void ClothesHideTheSkinUnderThemAndComeOff()
        {
            var body = _kaya.Renderer("corpo").sharedMesh;
            long Drawn() => Enumerable.Range(0, body.subMeshCount).Sum(s => (long)body.GetIndexCount(s)) / 3;
            var dressed = Drawn();
            var under = _kaya.HiddenTriangles;
            Assert.That(under, Is.GreaterThan(10000), "The clothes hide skin.");
            Assert.That(_kaya.Sole, Is.GreaterThan(0.01f), "The sandals lift him.");

            _kaya.Wear("calca_de_algodao", false);
            Assert.That(_kaya.HiddenTriangles, Is.LessThan(under), "Without the trousers less is hidden.");
            foreach (var piece in KayaBody.Data().pecas) _kaya.Wear(piece.id, false);
            Assert.That(_kaya.HiddenTriangles, Is.Zero, "Bare, all the body is drawn.");
            Assert.That(Drawn(), Is.EqualTo(dressed + under), "No triangle is lost.");
            Assert.That(_kaya.Sole, Is.Zero);
            Assert.That(_kaya.IsWorn("corpo"), Is.True, "The body cannot be taken off.");

            foreach (var piece in KayaBody.Data().pecas) _kaya.Wear(piece.id, !piece.guardada);
            Assert.That(_kaya.HiddenTriangles, Is.EqualTo(under), "Dressed again as before.");
            Assert.That(Drawn(), Is.EqualTo(dressed));
        }

        [Test]
        public void HalfJointsTakeHalfTheBend([Values("LeftForeArm", "RightForeArm", "LeftLeg", "RightLeg")] string joint)
        {
            var half = _kaya.Bones[KayaBody.Data().meias.First(m => m.filho == joint).osso];
            var bone = _kaya.Bones[joint];
            _kaya.Solve();
            var before = half.localRotation;
            bone.localRotation = bone.localRotation * Quaternion.AngleAxis(100f, Vector3.right);
            _kaya.Solve();
            Assert.That(Quaternion.Angle(before, half.localRotation), Is.EqualTo(50f).Within(6f));
            Assert.That(Vector3.Distance(half.position, bone.position), Is.LessThan(0.0005f), "The half joint sits on the joint.");
        }

        /// <summary>A bend may stretch the skin over the joint, but no edge may run away from its neighbours.</summary>
        [Test]
        public void BendingDoesNotTearTheSkin([Values("LeftForeArm", "RightForeArm", "LeftLeg", "RightLeg")] string joint)
        {
            foreach (var piece in KayaBody.Data().pecas) _kaya.Wear(piece.id, false);
            var skin = _kaya.Renderer("corpo");
            var triangles = skin.sharedMesh.triangles;
            _kaya.Solve();
            var rest = Baked(skin);
            var bone = _kaya.Bones[joint];
            var child = _kaya.Bones[joint.Replace("ForeArm", "Hand") == joint ? joint.Replace("Leg", "Foot") : joint.Replace("ForeArm", "Hand")];
            // Elbows bring the hand forward and up, knees take the foot back and up.
            var axis = joint.EndsWith("ForeArm") ? Vector3.left : Vector3.right;
            var hand = child.position;
            bone.rotation = Quaternion.AngleAxis(115f, axis) * bone.rotation;
            _kaya.Solve();
            Assert.That(Vector3.Distance(hand, child.position), Is.GreaterThan(0.3f), "The joint bent.");
            var bent = Baked(skin);
            var worst = 0f;
            var long_ = 0;
            for (var i = 0; i < triangles.Length; i += 3)
                for (var k = 0; k < 3; k++)
                {
                    int a = triangles[i + k], b = triangles[i + (k + 1) % 3];
                    var was = Vector3.Distance(rest[a], rest[b]);
                    var now = Vector3.Distance(bent[a], bent[b]);
                    if (now - was > 0.012f) long_++;
                    worst = Mathf.Max(worst, now - was);
                }

            Debug.Log($"{joint}: worst edge grew {worst * 1000f:F1} mm, {long_} edges over 12 mm.");
            Assert.That(worst, Is.LessThan(0.020f), "Metres the worst edge grew.");
            Assert.That(long_, Is.LessThan(40), "Edges that grew more than 12 mm.");
        }
    }
}
