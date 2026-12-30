using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.World.Village;

namespace Zeldexile.Tests
{
    /// <summary>The two bodies every new human is made on (Docs/Padroes/personagens-humanos.md).</summary>
    public sealed class HumanBaseTests
    {
        private GameObject _made;

        [TearDown]
        public void Clear()
        {
            if (_made != null) Object.DestroyImmediate(_made);
        }

        private HumanBase Make(string body, params VillagerGarment[] wears) => Make(VillagerLook.Bare(body, wears));

        private HumanBase Make(VillagerLook look)
        {
            Clear();
            var prefab = Resources.Load<GameObject>("Models/Skinned/Moradores/" + look.Body);
            Assert.IsNotNull(prefab, "falta " + look.Body + ".fbx");
            _made = Object.Instantiate(prefab);
            return new HumanBase(_made, look, look.Body, null);
        }

        [Test]
        public void SameSkeletonAsAnahiWithoutHerHair([Values(VillagerLook.Woman, VillagerLook.Man)] string body)
        {
            var hers = Resources.Load<GameObject>("Models/Skinned/anahi").GetComponentsInChildren<Transform>(true).First(t => t.name == "Hips")
                .GetComponentsInChildren<Transform>(true).Select(t => t.name).Where(n => !n.StartsWith("Cabelo")).ToList();
            var own = Make(body).Rig.Bones["Hips"].GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();
            CollectionAssert.AreEquivalent(hers, own);
            Assert.AreEqual(463, own.Count);
        }

        [Test]
        public void PeopleOfTheValleyMoveIt([Values(VillagerLook.Woman, VillagerLook.Man)] string body)
        {
            Make(body);
            var animator = _made.GetComponent<Animator>();
            Assert.IsTrue(animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman, "sem avatar humano");
            foreach (var bone in new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightToes, HumanBodyBones.LeftIndexProximal })
                Assert.IsNotNull(animator.GetBoneTransform(bone), bone + " sem osso");
            Assert.AreEqual("LeftForeArm", animator.GetBoneTransform(HumanBodyBones.LeftLowerArm).name);
            Assert.AreEqual("RightLeg", animator.GetBoneTransform(HumanBodyBones.RightLowerLeg).name);
        }

        [Test]
        public void EveryPieceHasItsDistances([Values(VillagerLook.Woman, VillagerLook.Man)] string body)
        {
            var made = Make(body);
            foreach (var id in made.Rig.Pieces)
            {
                var triangles = made.Rig.Levels(id).Select(s => Enumerable.Range(0, s.sharedMesh.subMeshCount).Sum(i => (int)s.sharedMesh.GetIndexCount(i))).ToArray();
                Assert.AreEqual(4, triangles.Length, id);
                for (var i = 1; i < 4; i++) Assert.Less(triangles[i], triangles[i - 1], id + " não emagrece no nível " + i);
            }

            Assert.AreEqual(4, made.Distances.lodCount);
        }

        [Test]
        public void TheSkinIsClosedAtTheNeck([Values(VillagerLook.Woman, VillagerLook.Man)] string body)
        {
            // The ring where the head ends lies on the body at every distance, point by point, or light would come through.
            var made = Make(body);
            var heads = made.Rig.Levels("rosto").ToArray();
            var bodies = Resources.Load<GameObject>("Models/Skinned/Moradores/" + body).GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.name.Contains("_Corpo")).OrderBy(s => s.name).ToArray();
            for (var level = 0; level < 4; level++)
            {
                Mesh head = heads[level].sharedMesh, trunk = bodies[level].sharedMesh;
                var ring = Rim(head);
                Assert.Greater(ring.Count, 5, "nível " + level);
                var size = trunk.bounds.size.magnitude > 20f ? 100f : 1f;
                var skin = trunk.vertices;
                foreach (var p in ring) Assert.Less(skin.Min(v => (v - p).sqrMagnitude), 1e-7f * size * size, "nível " + level + ": o pescoço abriu");
            }

            static List<Vector3> Rim(Mesh mesh)
            {
                var points = mesh.vertices;
                var same = new Dictionary<Vector3Int, int>();
                var scale = mesh.bounds.size.magnitude > 20f ? 1e3f : 1e5f;
                var own = points.Select(p => { var key = Vector3Int.RoundToInt(p * scale); if (!same.TryGetValue(key, out var i)) same[key] = i = same.Count; return i; }).ToArray();
                var edges = new Dictionary<(int, int), (int count, int a, int b)>();
                var tris = mesh.triangles;
                for (var i = 0; i < tris.Length; i++)
                {
                    int a = tris[i], b = tris[i % 3 == 2 ? i - 2 : i + 1];
                    var key = own[a] < own[b] ? (own[a], own[b]) : (own[b], own[a]);
                    edges[key] = edges.TryGetValue(key, out var e) ? (e.count + 1, a, b) : (1, a, b);
                }

                return edges.Values.Where(e => e.count == 1).Select(e => points[e.a]).ToList();
            }
        }

        [Test]
        public void EveryModelledSetFitsTheBaseOfItsShape([Values(VillagerLook.Woman, VillagerLook.Man)] string body)
        {
            foreach (var set in new[] { "basica" }.Concat(BaseTrial.Outfits(body)).ToArray())
            {
                var wears = BaseTrial.Outfit(body, set);
                var made = Make(body, wears);
                foreach (var garment in wears) Assert.IsTrue(made.Rig.IsWorn(garment.Piece), set + ": " + garment.Piece);
                foreach (var id in made.Rig.Pieces)
                    if (made.Rig.PlaceOf(id) == KayaRig.UnderBottom) Assert.IsFalse(made.Rig.Renderer(id).enabled, set + ": a roupa de baixo aparece sob a calça");
            }
        }

        /// <summary>The clips of the people of the valley reach the base bodies as they were recorded: the way each limb points, twelve times a clip.</summary>
        [Test]
        public void ClipsReachTheBaseAsRecorded([Values("andar", "parado", "prosa", "colher")] string motion)
        {
            const string folder = "Models/Skinned/Moradores/";
            var clip = Resources.LoadAll<AnimationClip>(folder + "clipes_moradores").First(c => c.name.EndsWith(motion));
            (HumanBodyBones, HumanBodyBones)[] limbs =
            {
                (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg), (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
                (HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm), (HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm), (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm),
                (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand), (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand), (HumanBodyBones.Hips, HumanBodyBones.Neck)
            };
            Vector3[][] Sample(string body)
            {
                Clear();
                _made = Object.Instantiate(Resources.Load<GameObject>(folder + body));
                var animator = _made.GetComponent<Animator>();
                var poses = new Vector3[limbs.Length][];
                for (var i = 0; i < limbs.Length; i++) poses[i] = new Vector3[12];
                for (var k = 0; k < 12; k++)
                {
                    clip.SampleAnimation(_made, clip.length * k / 12f);
                    for (var i = 0; i < limbs.Length; i++) poses[i][k] = (animator.GetBoneTransform(limbs[i].Item2).position - animator.GetBoneTransform(limbs[i].Item1).position).normalized;
                }

                return poses;
            }

            // The arms come out as they were recorded; the legs lose the bent knees of that skeleton's rest, as in the other people.
            var own = Sample("clipes_moradores");
            foreach (var body in new[] { VillagerLook.Woman, VillagerLook.Man })
            {
                var pose = Sample(body);
                for (var i = 0; i < limbs.Length; i++)
                {
                    var bone = limbs[i].Item1;
                    if (bone is HumanBodyBones.LeftShoulder or HumanBodyBones.RightShoulder) continue; // sculpted lower: VillagerActor.Shouldered
                    var far = Enumerable.Range(0, 12).Max(k => Vector3.Angle(own[i][k], pose[i][k]));
                    Assert.Less(far, bone.ToString().Contains("Leg") ? 28f : 9f, body + ": " + bone + " em " + motion);
                }
            }
        }

        [Test]
        public void ClothesOfTheHeroesPutNoWeightOnTheirHair([Values("kaya", "anahi")] string hero)
        {
            // The base has none of those bones, so KayaRig.Lent lets the clothes that list them hold on to the head.
            var checkedOnes = 0;
            foreach (var model in Resources.LoadAll<GameObject>("Models/Skinned").Where(m => m.name == hero || m.name.StartsWith(hero + "_")))
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var hair = new HashSet<int>(skin.bones.Select((b, i) => (b, i)).Where(p => p.b != null && p.b.name.StartsWith("Cabelo")).Select(p => p.i));
                    if (hair.Count == 0 || skin.name.Contains("Cabelo") || skin.name.Contains("_Corpo") || skin.name.Contains("_Rosto")) continue;
                    var worst = 0f;
                    foreach (var w in skin.sharedMesh.GetAllBoneWeights()) if (hair.Contains(w.boneIndex)) worst = Mathf.Max(worst, w.weight);
                    Assert.Less(worst, 0.01f, model.name + "/" + skin.name + " pende do cabelo");
                    checkedOnes++;
                }

            Assert.Greater(checkedOnes, 2);
        }

        [Test]
        public void UnderclothesComeBackWhenTheClothesGo()
        {
            var made = Make(VillagerLook.Woman, new VillagerGarment(null, KayaBody.Shirt));
            var top = made.Rig.Pieces.First(id => made.Rig.PlaceOf(id) == KayaRig.UnderTop);
            var bottom = made.Rig.Pieces.First(id => made.Rig.PlaceOf(id) == KayaRig.UnderBottom);
            Assert.IsFalse(made.Rig.Renderer(top).enabled);
            Assert.IsTrue(made.Rig.Renderer(bottom).enabled);
            made.Rig.Wear(KayaBody.Shirt, false);
            Assert.IsTrue(made.Rig.Levels(top).All(s => s.enabled));
        }

        [Test]
        public void EachPersonHasAColourOfTheirOwn()
        {
            float Red(float[] skin) => Make(new VillagerLook(VillagerLook.Man, skin, null, null)).Rig.Renderer("corpo").sharedMaterials[0].color.r;
            Assert.AreEqual(0.46f / 0.86f, Red(new[] { 0.46f, 0.30f, 0.22f }), 0.01f);
            Assert.AreEqual(0.90f / 0.86f, Red(new[] { 0.90f, 0.69f, 0.55f }), 0.01f);
        }

        [Test]
        public void NobodyOfTheValleyIsLeftWithoutFaceOrColour()
        {
            foreach (var who in Villagers.All)
                if (who.Look != null) Assert.IsNull(who.Look.Missing, who.Id + " está sem " + who.Look.Missing);
        }

        [UnityTest]
        public IEnumerator MusclesFollowThePose([Values(VillagerLook.Woman, VillagerLook.Man)] string body)
        {
            var made = Make(body);
            Object.DestroyImmediate(_made.GetComponent<Animator>());
            var bones = made.Rig.Bones;
            Transform biceps = bones["LeftArmBiceps"], elbow = bones["LeftForeArm"], twist = bones["LeftFoot"];
            made.Rig.Solve();
            var rest = biceps.localPosition;
            elbow.rotation = Quaternion.AngleAxis(-100f, Vector3.right) * elbow.rotation;
            made.Rig.Solve();
            Assert.Greater(Vector3.Distance(rest, biceps.localPosition) * biceps.parent.lossyScale.x, 0.001f, "o bíceps não enche com o cotovelo dobrado");
            Assert.IsNotNull(twist);
            yield return null;
        }
    }
}
