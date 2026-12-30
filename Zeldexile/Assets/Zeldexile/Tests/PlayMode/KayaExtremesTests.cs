using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The gloves and the boots (Resources/Models/Skinned/kaya_extremos.fbx): they go on and come off with the item, his sandals
    /// come back without boots, a saved journey brings them back, each pair is laid out for its picture and for the ground, and
    /// neither the boot comes through the chaps nor the sleeve through the glove as he moves.
    /// </summary>
    public sealed class KayaExtremesTests
    {
        private static readonly string[] Sets = { "vaqueiro", "basico", "frio" };

        private static ArmorPiece Item(string set, ArmorSlot slot) => new ArmorPiece(ArmorCatalog.Find(set), slot);

        private static string[] Drawn(KayaRig kaya, string place) =>
            kaya.Pieces.Where(id => kaya.Renderer(id).enabled && (place == "maos" ? id.EndsWith("_luvas") : id == KayaBody.Sandals || id.Contains("_botas"))).ToArray();

        [UnityTest]
        public IEnumerator TheyGoOnAndComeOffWithTheItem() => HeroRunway.Run(0f, false, OnAndOff, 300, HeroRunway.Kaya);

        private static IEnumerator OnAndOff(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            hero.TakeOff(ArmorSlot.Hands);
            hero.TakeOff(ArmorSlot.Feet);
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya, "maos"), Is.Empty, "Bare hands without gloves.");
            Assert.That(Drawn(kaya, "pes"), Is.EqualTo(new[] { KayaBody.Sandals }), "Sandals without boots.");
            int bare = kaya.HiddenTriangles;
            var sandal = kaya.Sole;
            foreach (var set in Sets)
            {
                hero.GiveArmor(Item(set, ArmorSlot.Hands), true);
                yield return null;
                yield return null;
                Assert.That(Drawn(kaya, "maos"), Is.EqualTo(new[] { set + "_luvas" }), set);
                Assert.That(Drawn(kaya, "pes"), Is.EqualTo(new[] { KayaBody.Sandals }), set + ": gloves change nothing on his feet.");
                var gloved = kaya.HiddenTriangles;
                Assert.That(gloved, Is.GreaterThan(bare + 5000), set + ": the skin under the gloves is put away.");
                hero.GiveArmor(Item(set, ArmorSlot.Feet), true);
                yield return null;
                yield return null;
                Assert.That(Drawn(kaya, "pes"), Is.EqualTo(new[] { set + "_botas" }), set + ": boots in the place of the sandals.");
                Assert.That(kaya.HiddenTriangles, Is.GreaterThan(gloved + 5000), set);
                Assert.That(kaya.Sole, Is.EqualTo(0.020f).Within(0.0005f), set + ": he stands on the boots' sole.");

                hero.GiveArmor(Item("vaqueiro", ArmorSlot.Legs), true);
                yield return null;
                yield return null;
                Assert.That(Drawn(kaya, "pes"), Is.EqualTo(new[] { set + "_botas_curta" }), set + ": under the chaps, the boots that fit in them.");
                hero.TakeOff(ArmorSlot.Legs);
                yield return null;
                yield return null;
                Assert.That(Drawn(kaya, "pes"), Is.EqualTo(new[] { set + "_botas" }), set);
                hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Legs));
                hero.TakeOff(ArmorSlot.Hands);
                hero.TakeOff(ArmorSlot.Feet);
                yield return null;
                yield return null;
                Assert.That(Drawn(kaya, "maos"), Is.Empty, set);
                Assert.That(Drawn(kaya, "pes"), Is.EqualTo(new[] { KayaBody.Sandals }), set);
                Assert.That(kaya.HiddenTriangles, Is.EqualTo(bare), set + ": all his skin is back.");
                Assert.That(kaya.Sole, Is.EqualTo(sandal));
            }

            // The set made for her has no model for him: it changes nothing on him.
            hero.GiveArmor(Item("araraazul", ArmorSlot.Hands), true);
            hero.GiveArmor(Item("araraazul", ArmorSlot.Feet), true);
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya, "maos"), Is.Empty);
            Assert.That(Drawn(kaya, "pes"), Is.EqualTo(new[] { KayaBody.Sandals }));
        }

        [UnityTest]
        public IEnumerator ASavedJourneyBringsThemBack() => HeroRunway.Run(0f, false, Journey, 200, HeroRunway.Kaya);

        private static IEnumerator Journey(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            hero.GiveArmor(Item("basico", ArmorSlot.Hands), true);
            hero.GiveArmor(Item("frio", ArmorSlot.Feet), true);
            yield return null;
            yield return null;
            var saved = new SavedHero();
            hero.Save(saved);
            var text = JsonUtility.ToJson(saved);
            hero.TakeOff(ArmorSlot.Hands);
            hero.TakeOff(ArmorSlot.Feet);
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya, "maos"), Is.Empty);
            hero.Restore(JsonUtility.FromJson<SavedHero>(text));
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya, "maos"), Is.EqualTo(new[] { "basico_luvas" }));
            Assert.That(Drawn(kaya, "pes"), Is.EqualTo(new[] { "frio_botas" }));
        }

        [Test]
        public void EachPairIsLaidOut()
        {
            foreach (var set in Sets)
                foreach (var slot in new[] { ArmorSlot.Hands, ArmorSlot.Feet })
                {
                    var what = set + " " + slot;
                    var root = new GameObject("Par em teste").transform;
                    try
                    {
                        Assert.That(KayaBody.LayOut(root, Item(set, slot)), Is.True, what);
                        var picture = root.GetComponentInChildren<MeshRenderer>().bounds.size;
                        Assert.That(root.GetComponentInChildren<MeshRenderer>().sharedMaterial.mainTexture, Is.Not.Null, what);
                        // Seen from above: the pair side by side, the tips of the fingers and the mouths of the boots away from the viewer.
                        Assert.That(picture.x, Is.InRange(0.2f, 0.45f), what + ": the pair side by side.");
                        Assert.That(picture.z, Is.InRange(0.15f, 0.40f), what + ": its height.");
                        Object.DestroyImmediate(root.GetChild(0).gameObject);

                        root.position = new Vector3(3f, 2f, -5f);
                        ClothingArt.Lay(root, Item(set, slot));
                        var laid = root.GetComponentInChildren<MeshRenderer>().bounds;
                        Assert.That(laid.min.y, Is.EqualTo(root.position.y).Within(0.012f), what + ": on the ground.");
                        if (slot == ArmorSlot.Feet) Assert.That(laid.size.y, Is.GreaterThan(0.17f), what + ": boots stand.");
                        else Assert.That(laid.size.y, Is.LessThan(0.10f), what + ": gloves lie flat.");
                    }
                    finally
                    {
                        Object.DestroyImmediate(root.gameObject);
                    }
                }
        }

        // ---------------------------------------------------------------- one thing inside another

        /// <summary>
        /// Square millimetres of what should be inside a garment that stand out of it: nothing of it over them, and it right behind.
        /// Without the second half, looking up the leg of the chaps at the boot in it would count too.
        /// </summary>
        private sealed class Inside
        {
            private readonly KayaRig _kaya;
            private readonly MeshCollider _outer;
            private readonly Mesh _baked = new Mesh(), _solid = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            private readonly Dictionary<string, int[]> _watched = new Dictionary<string, int[]>();
            private readonly StringBuilder _log = new StringBuilder("Kaya, one garment through another (mm2):");
            public readonly List<(string where, float area)> Seen = new List<(string, float)>();

            public Inside(KayaRig kaya)
            {
                _kaya = kaya;
                _outer = new GameObject("Peça medida").AddComponent<MeshCollider>();
                _outer.cookingOptions = MeshColliderCookingOptions.None;
            }

            public void Drop()
            {
                Object.DestroyImmediate(_outer.gameObject);
                Object.DestroyImmediate(_baked);
                Object.DestroyImmediate(_solid);
            }

            /// <summary>The boot from a centimetre and a half over the hem of the chaps; the end of the sleeve, from a centimetre inside the glove.</summary>
            private static bool Covered(Vector3 p, bool boot)
            {
                if (boot) return p.z > 0.100f;
                // Along the forearm, elbow to wrist (Tools/Kaya/ex_luvas.py), in metres.
                var along = ((Mathf.Abs(p.x) - 0.276f) * 0.122f - (p.z - 1.152f) * 0.197f) / 0.2317f;
                return along > 0.170f && along < 0.25f && Mathf.Abs(p.x) > 0.3f;
            }

            private Vector3[] Points(SkinnedMeshRenderer skin)
            {
                skin.BakeMesh(_baked, true);
                var points = _baked.vertices;
                var to = _kaya.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                for (var i = 0; i < points.Length; i++) points[i] = to.MultiplyPoint3x4(points[i]);
                return points;
            }

            public void Look(string where, string inner, string outer, bool boot)
            {
                Assert.That(_kaya.Renderer(inner).enabled && _kaya.Renderer(outer).enabled, Is.True, inner + " and " + outer + " are worn.");
                Seen.Add((where + " " + inner, Measure(where, inner, outer, boot)));
            }

            public float Measure(string where, string inner, string outer, bool boot)
            {
                if (!_watched.TryGetValue(inner, out var watched))
                {
                    var mesh = _kaya.Renderer(inner).sharedMesh;
                    var metre = _kaya.Renderer("corpo").sharedMesh.bounds.size.z > 20f ? 100f : 1f;
                    var rest = mesh.vertices;
                    var triangles = mesh.triangles;
                    var kept = new List<int>();
                    for (var t = 0; t < triangles.Length; t += 3)
                        if (Covered((rest[triangles[t]] + rest[triangles[t + 1]] + rest[triangles[t + 2]]) / (3f * metre), boot)) kept.AddRange(new[] { triangles[t], triangles[t + 1], triangles[t + 2] });
                    Assert.That(kept.Count, Is.GreaterThan(600), inner + ": nothing of it goes inside " + outer + ".");
                    _watched[inner] = watched = kept.ToArray();
                }

                var points = Points(_kaya.Renderer(inner));
                _solid.Clear();
                _solid.vertices = Points(_kaya.Renderer(outer));
                // From both sides: the lining goes only a little way in from the hems, and a ray does not see the back of a face.
                var front = _kaya.Renderer(outer).sharedMesh.triangles;
                var both = new int[front.Length * 2];
                front.CopyTo(both, 0);
                for (var i = 0; i < front.Length; i++) both[front.Length + i] = front[front.Length - 1 - i];
                _solid.triangles = both;
                _outer.sharedMesh = null;
                _outer.sharedMesh = _solid;
                var limbs = new List<(Vector3 from, Vector3 to)>();
                foreach (var side in new[] { "Left", "Right" })
                {
                    Vector3 Bone(string name) => _kaya.transform.InverseTransformPoint(_kaya.Bones[side + name].position);
                    limbs.Add(boot ? (Bone("Leg"), Bone("Foot")) : (Bone("ForeArm"), Bone("Hand")));
                }

                var area = 0f;
                var spots = new Dictionary<Vector3Int, float>();
                var home = _kaya.Renderer(inner).sharedMesh.vertices;
                var size = _kaya.Renderer("corpo").sharedMesh.bounds.size.z > 20f ? 100f : 1f;
                for (var t = 0; t < watched.Length; t += 3)
                {
                    Vector3 a = points[watched[t]], b = points[watched[t + 1]], c = points[watched[t + 2]], at = (a + b + c) / 3f;
                    var face = Vector3.Cross(b - a, c - a);
                    if (face.magnitude < 1e-10f) continue;
                    // Away from the limb it is on: only what faces that way could be seen.
                    var away = Vector3.positiveInfinity;
                    foreach (var (from, to) in limbs)
                    {
                        var off = Vector3.ProjectOnPlane(at - from, (to - from).normalized);
                        if (off.magnitude < away.magnitude) away = off;
                    }

                    away.Normalize();
                    if (Vector3.Dot(face / face.magnitude, away) < 0.3f || _outer.Raycast(new Ray(at, away), out _, 0.04f) || !_outer.Raycast(new Ray(at, -away), out _, 0.02f)) continue;
                    area += face.magnitude * 0.5e6f;
                    // Where on it, as it was modelled: a centimetre a cell.
                    var cell = Vector3Int.RoundToInt((home[watched[t]] + home[watched[t + 1]] + home[watched[t + 2]]) / (3f * size) * 100f);
                    spots[cell] = (spots.TryGetValue(cell, out var before) ? before : 0f) + face.magnitude * 0.5e6f;
                }

                if (area > 1f) _log.Append($"\n{where}: {inner} {area:F0}{string.Concat(spots.OrderByDescending(s => s.Value).Take(4).Select(s => $" {((Vector3)s.Key / 100f).ToString("F2")}={s.Value:F0}"))}");
                return area;
            }

            public void Check(float limit)
            {
                Debug.Log(_log.ToString());
                foreach (var (where, area) in Seen) Assert.That(area, Is.LessThan(limit), where + " (mm2)");
            }
        }

        private const float Limit = 60f;

        [Test]
        public void NothingComesThroughInTheSwordClips()
        {
            var holder = new GameObject("Golpes em teste");
            Inside inside = null;
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                inside = new Inside(kaya);
                var skeleton = rig.Direct.Skeleton;
                var rest = skeleton.Bones.Select(b => b.localRotation).ToArray();
                foreach (var set in Sets)
                {
                    kaya.Match(null, Item("vaqueiro", ArmorSlot.Body), Item("vaqueiro", ArmorSlot.Legs), Item(set, ArmorSlot.Hands), Item(set, ArmorSlot.Feet));
                    foreach (var (name, clip) in new[] { ("sprint", rig.Sprint), ("draw", rig.DrawSword), ("first cut", rig.BasicAttack1), ("second cut", rig.BasicAttack2), ("heavy", rig.HeavyAttack) })
                    {
                        const int samples = 8;
                        for (var i = 0; i < samples; i++)
                        {
                            var pose = (Quaternion[])rest.Clone();
                            clip.Sample(clip.Duration * (i + 0.5f) / samples, false, pose, out _);
                            for (var b = 0; b < pose.Length; b++) skeleton.Bones[b].localRotation = pose[b];
                            kaya.Solve();
                            inside.Look(set + " " + name + i, set + "_botas_curta", "vaqueiro_perneira", true);
                            inside.Look(set + " " + name + i, "vaqueiro_gibao", set + "_luvas", false);
                        }
                    }

                    // The measure sees what it is for: the whole boot, not worn under the chaps, does come through them.
                    Assert.That(inside.Measure(set + " whole boot", set + "_botas", "vaqueiro_perneira", true), Is.GreaterThan(5f * Limit), set);
                }

                inside.Check(Limit);
            }
            finally
            {
                inside?.Drop();
                Object.DestroyImmediate(holder);
            }
        }

        [UnityTest]
        public IEnumerator NothingComesThroughAsHeMoves() => HeroRunway.Run(0f, false, Move, 700, HeroRunway.Kaya);

        private static IEnumerator Move(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            var presenter = motor.GetComponent<HeroPresenter>();
            var inside = new Inside(kaya);
            try
            {
                foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot))) hero.GiveArmor(Item("vaqueiro", slot), true);
                for (var i = 0; i < 20; i++) yield return null;
                foreach (var (gait, tilt) in new[] { ("walk", 0.5f), ("run", 1f), ("sprint", 1f), ("jump", 1f), ("stop", 0f), ("crouch", 0.28f), ("kneel", 0f) })
                {
                    presenter.Crouching = () => gait == "crouch";
                    presenter.Kneeling = () => gait == "kneel";
                    PlayerInputReader.ScriptedMove = Vector2.up * tilt;
                    PlayerInputReader.ScriptedSprint = gait == "sprint";
                    PlayerInputReader.ScriptedJump = gait == "jump";
                    for (var frame = 1; frame <= 60; frame++)
                    {
                        yield return null;
                        if (frame % 10 != 0) continue;
                        inside.Look(gait + frame, "vaqueiro_botas_curta", "vaqueiro_perneira", true);
                        inside.Look(gait + frame, "vaqueiro_gibao", "vaqueiro_luvas", false);
                    }
                }

                inside.Check(Limit);
            }
            finally
            {
                inside.Drop();
            }
        }
    }
}
