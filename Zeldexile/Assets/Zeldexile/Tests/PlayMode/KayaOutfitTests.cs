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
    /// Armour that shows on the body: every set with a model of its own (Resources/Models/Skinned/kaya_&lt;set&gt;.fbx) goes on
    /// and comes off with the item, comes back with a saved journey, and lets no skin or cloth through as he moves.
    /// </summary>
    public sealed class KayaOutfitTests
    {
        private const string Leather = "vaqueiro";
        private const string Hat = Leather + "_chapeu", Jacket = Leather + "_gibao", Chaps = Leather + "_perneira";

        private static ArmorPiece Item(string set, ArmorSlot slot) => new ArmorPiece(ArmorCatalog.Find(set), slot);

        private static void WearAll(PlayerCharacter hero, string set)
        {
            foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot))) hero.GiveArmor(Item(set, slot), true);
        }

        /// <summary>The pieces drawn now, his body aside.</summary>
        private static string[] Drawn(KayaRig kaya) => kaya.Pieces.Where(id => id != "corpo" && kaya.Renderer(id).enabled).OrderBy(id => id).ToArray();

        private static string[] Sorted(params string[] ids) => ids.OrderBy(id => id).ToArray();

        [UnityTest]
        public IEnumerator EachPieceGoesOnInItsPlaceAndComesOff() => HeroRunway.Run(0f, false, OnAndOff, 200, HeroRunway.Kaya);

        private static IEnumerator OnAndOff(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            var basic = Sorted("cabelo", KayaBody.Shirt, KayaBody.Trousers, "alpercatas");
            Assert.That(Drawn(kaya), Is.EqualTo(basic), "He starts in his basic clothes.");
            var hidden = kaya.HiddenTriangles;

            hero.GiveArmor(Item(Leather, ArmorSlot.Head));
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya), Is.EqualTo(basic), "In the bag it does not show.");

            hero.Wear(hero.Wardrobe.Last());
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya), Is.EqualTo(Sorted(Hat, Leather + "_cabelo", KayaBody.Shirt, KayaBody.Trousers, "alpercatas")), "The hat brings the hair pressed under it.");

            hero.GiveArmor(Item(Leather, ArmorSlot.Body), true);
            hero.GiveArmor(Item(Leather, ArmorSlot.Legs), true);
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya), Is.EqualTo(Sorted(Hat, Leather + "_cabelo", Jacket, Chaps, "alpercatas")), "The leather takes the place of shirt and trousers.");
            Assert.That(kaya.HiddenTriangles, Is.GreaterThan(hidden), "Long sleeves and long legs hide more skin.");
            Assert.That(kaya.SleeveBulk, Is.GreaterThan(0.003f), "The shield's straps make room for the sleeve.");

            kaya.Wear(KayaBody.Strap, true);
            Assert.That(Drawn(kaya), Does.Contain(Leather + "_correia").And.Not.Contains(KayaBody.Strap), "Over the jacket the strap is the one laid on it.");
            Assert.That(kaya.BackBulk, Is.LessThan(-0.002f), "The leather holds the strap closer to his back, and the catch goes with it.");
            hero.TakeOff(ArmorSlot.Body);
            hero.Wear(hero.Wardrobe.First(p => p.Set.Id != Leather && p.Slot == ArmorSlot.Body));
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya), Does.Contain(KayaBody.Shirt).And.Not.Contains(Jacket), "His own shirt again.");
            kaya.Wear(KayaBody.Strap, true);
            Assert.That(Drawn(kaya), Does.Contain(KayaBody.Strap).And.Not.Contains(Leather + "_correia"));
            Assert.That(kaya.BackBulk, Is.Zero);
            kaya.Wear(KayaBody.Strap, false);

            hero.TakeOff(ArmorSlot.Head);
            hero.Wear(hero.Wardrobe.First(p => p.Set.Id != Leather && p.Slot == ArmorSlot.Legs));
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya), Is.EqualTo(basic), "Dressed as he started.");
            Assert.That(kaya.HiddenTriangles, Is.EqualTo(hidden));
            Assert.That(kaya.SleeveBulk, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ASavedJourneyDressesHimAgain() => HeroRunway.Run(0f, false, Journey, 200, HeroRunway.Kaya);

        private static IEnumerator Journey(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            WearAll(hero, Leather);
            yield return null;
            yield return null;
            var worn = Drawn(kaya);
            Assert.That(worn, Does.Contain(Jacket));
            var saved = new SavedHero();
            hero.Save(saved);
            var text = JsonUtility.ToJson(saved);

            foreach (var piece in hero.Wardrobe.Where(p => p.Set.Id != Leather).ToArray()) hero.Wear(piece);
            hero.TakeOff(ArmorSlot.Head);
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya), Does.Not.Contain(Jacket));

            hero.Restore(JsonUtility.FromJson<SavedHero>(text));
            yield return null;
            yield return null;
            Assert.That(Drawn(kaya), Is.EqualTo(worn), "The clothes of the saved journey are on him.");
        }

        [Test]
        public void ALaidPieceIsWhereHeReachesForIt()
        {
            foreach (var set in new[] { Leather, ArmorCatalog.OldClothes.Id })
                foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot)))
                {
                    if (KayaBody.Garment(slot, Item(set, slot)) == null) continue;
                    var root = new GameObject("Item em teste").transform;
                    try
                    {
                        root.position = new Vector3(3f, 2f, -5f);
                        ClothingArt.Lay(root, Item(set, slot));
                        var drawn = root.GetComponentInChildren<MeshRenderer>().bounds;
                        // PickupFlight carries the root's first child: its place, its turn and its size.
                        Assert.That((root.GetChild(0).position - root.position).magnitude, Is.LessThan(0.001f), set + " " + slot);
                        Assert.That(Vector3.ProjectOnPlane(drawn.center - root.position, Vector3.up).magnitude, Is.LessThan(0.01f), set + " " + slot + ": beside its item.");
                        Assert.That(Mathf.Abs(drawn.center.y - root.position.y), Is.LessThan(0.2f), set + " " + slot + ": off the ground.");
                    }
                    finally
                    {
                        Object.DestroyImmediate(root.gameObject);
                    }
                }
        }

        [Test]
        public void MatchPutsBackWhatWearTookOff()
        {
            var holder = new GameObject("Guarda-roupa em teste");
            try
            {
                var kaya = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya)).GetComponent<KayaRig>();
                kaya.Match(null, Item(Leather, ArmorSlot.Body), Item(Leather, ArmorSlot.Legs));
                kaya.Wear(KayaBody.Shirt, true);
                kaya.Wear(KayaBody.Trousers, true);
                Assert.That(kaya.IsWorn(Jacket) || kaya.IsWorn(Chaps), Is.False);
                kaya.Match(null, Item(Leather, ArmorSlot.Body), Item(Leather, ArmorSlot.Legs));
                Assert.That(kaya.IsWorn(Jacket) && kaya.IsWorn(Chaps), Is.True);
                Assert.That(kaya.IsWorn(KayaBody.Shirt) || kaya.IsWorn(KayaBody.Trousers), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [UnityTest]
        public IEnumerator ASetWithoutAModelKeepsHisClothes() => HeroRunway.Run(0f, false, Plain, 300, HeroRunway.Kaya);

        private static IEnumerator Plain(PlayerMotor motor, CharacterRig rig)
        {
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            foreach (var set in ArmorCatalog.All)
            {
                WearAll(motor.Character, set.Id);
                yield return null;
                yield return null;
                var drawn = Drawn(kaya);
                Assert.That(drawn.Any(id => id == KayaBody.Shirt || (KayaBody.Outfit(set.Id)?.pecas.Any(p => p.id == id && p.lugar == "tronco") ?? false)), Is.True, set.Id + ": nothing on the chest.");
                if (KayaBody.Outfit(set.Id) == null)
                    Assert.That(drawn, Is.EqualTo(Sorted("cabelo", KayaBody.Shirt, KayaBody.Trousers, "alpercatas")), set.Id + " has no model yet.");
            }
        }

        // ---------------------------------------------------------------- the meshes

        [Test]
        public void MeshesArriveWhole()
        {
            var holder = new GameObject("Armadura em teste");
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                var checkedSets = 0;
                foreach (var set in ArmorCatalog.All)
                {
                    var outfit = KayaBody.Outfit(set.Id);
                    if (outfit == null) continue;
                    checkedSets++;
                    Assert.That(kaya.Hang(set.Id), Is.True, set.Id);
                    foreach (var piece in outfit.pecas)
                    {
                        var skin = kaya.Renderer(piece.id);
                        Assert.That(skin, Is.Not.Null, piece.id);
                        Assert.That(skin.enabled, Is.False, piece.id + " is hung, not worn.");
                        Assert.That(skin.bones.All(b => b != null && kaya.Bones[b.name] == b), Is.True, piece.id + " hangs on his own bones.");
                        var mesh = skin.sharedMesh;
                        Assert.That(mesh.boneWeights.Count(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.01f), Is.Zero, piece.id + " vertices without full weight.");
                        foreach (var material in skin.sharedMaterials) Assert.That(material != null && material.mainTexture != null, Is.True, piece.id + " has its textures.");
                        if (piece.lugar == "tronco" || piece.lugar == "pernas")
                            Assert.That(skin.sharedMaterials[0].mainTexture.name, Does.StartWith(set.Id == "vaqueiro" ? "kaya_vq_" : set.Id == "jacaranda" ? "kaya_ja_" : "kaya_co_"), piece.id + ": icons and items on the ground take the first submesh.");
                        if (piece.tinta != null && piece.tinta.Length == 3)
                            Assert.That(skin.sharedMaterials[1].color, Is.EqualTo(new Color(piece.tinta[0], piece.tinta[1], piece.tinta[2])), piece.id + ": the cloth under the leather is dyed.");

                        // The light is read off the normals: they came once at right angles to the leather, and it looked like camouflage.
                        var points = mesh.vertices;
                        var normals = mesh.normals;
                        var triangles = mesh.triangles;
                        float along = 0f, area = 0f;
                        for (var t = 0; t < triangles.Length; t += 3)
                        {
                            var face = Vector3.Cross(points[triangles[t + 1]] - points[triangles[t]], points[triangles[t + 2]] - points[triangles[t]]);
                            along += Vector3.Dot(face, (normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]]).normalized);
                            area += face.magnitude;
                        }

                        Assert.That(along / area, Is.GreaterThan(0.95f), piece.id + ": the normals do not stand on the surface.");
                    }
                }

                Assert.That(kaya.Renderer(KayaBody.Trousers).sharedMaterial.color, Is.EqualTo(Color.white), "The dye stays on the armour's own cloth.");
                Assert.That(checkedSets, Is.GreaterThanOrEqualTo(1), "No set with a model.");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        // ---------------------------------------------------------------- nothing shows through

        /// <summary>Lays rays from what is under a leather piece to the leather: where the leather is behind, it shows through.</summary>
        private sealed class Cover
        {
            /// <summary>How deep leather is looked for under what is seen, and how far over it another fold of the same leather still hides it.</summary>
            private const float Reach = 0.03f, Fold = 0.012f;
            private readonly KayaRig _kaya;
            private readonly string[] _over;
            private readonly GameObject _stand = new GameObject("Couro medido");
            private readonly MeshCollider _collider, _around;
            private readonly Mesh _baked = new Mesh(), _solid = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 },
                _clothes = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            private bool _dressed;
            private readonly int[] _whole;
            private int[] _border;
            private readonly Dictionary<string, (int[] leather, int[] cloth)> _outer = new Dictionary<string, (int[], int[])>();
            public readonly List<(string where, float skin, float cloth, string at)> Seen = new List<(string, float, float, string)>();

            /// <summary>Call before he wears the leather: the bare body tells its linings and turned hems, which face it, from what is seen.</summary>
            public Cover(KayaRig kaya, params string[] over)
            {
                _kaya = kaya;
                _over = over.Length > 0 ? over : new[] { Jacket, Chaps };
                _collider = _stand.AddComponent<MeshCollider>();
                _collider.cookingOptions = MeshColliderCookingOptions.None;
                _around = _stand.AddComponent<MeshCollider>();
                _around.cookingOptions = MeshColliderCookingOptions.None;
                if (kaya.Renderer(_over[0]) == null) Assert.That(kaya.Hang(Leather), Is.True);
                var worn = kaya.Pieces.Where(kaya.IsWorn).ToArray();
                foreach (var id in worn) kaya.Wear(id, false);
                var body = kaya.Renderer("corpo").sharedMesh;
                _whole = body.GetTriangles(Skin);
                var metre = body.bounds.size.y > 20f ? 100f : 1f;
                Stand(body.vertices, body.triangles);
                foreach (var id in _over)
                {
                    var mesh = kaya.Renderer(id).sharedMesh;
                    var points = mesh.vertices;
                    int[] Outer(int part) => part >= mesh.subMeshCount ? new int[0] : Corners(mesh.GetTriangles(part), (a, b, c) =>
                    {
                        // What faces him has his skin in front of it nearer than behind it.
                        Vector3 p = points[a], n = Vector3.Cross((points[b] - p) * 1000f, (points[c] - p) * 1000f).normalized, at = (p + points[b] + points[c]) / 3f;
                        if (n == Vector3.zero) return false;
                        float To(Vector3 way) => _collider.Raycast(new Ray(at, way), out var hit, 0.06f * metre) ? hit.distance : float.MaxValue;
                        return To(-n) <= To(n);
                    });
                    _outer[id] = (Outer(0), Outer(1));
                }

                foreach (var id in worn) kaya.Wear(id, true);
            }

            /// <summary>The hands and the face have materials of their own and rest on things; the skin under clothes is the body's.</summary>
            private int Skin
            {
                get
                {
                    var part = System.Array.FindIndex(_kaya.Renderer("corpo").sharedMaterials, m => m.mainTexture.name.StartsWith("kaya_corpo"));
                    Assert.That(part, Is.GreaterThanOrEqualTo(0));
                    return part;
                }
            }

            private static int[] Corners(int[] triangles, System.Func<int, int, int, bool> keep)
            {
                var kept = new List<int>(triangles.Length);
                for (var t = 0; t < triangles.Length; t += 3)
                {
                    if (!keep(triangles[t], triangles[t + 1], triangles[t + 2])) continue;
                    kept.Add(triangles[t]);
                    kept.Add(triangles[t + 1]);
                    kept.Add(triangles[t + 2]);
                }

                return kept.ToArray();
            }

            private void Stand(Vector3[] points, int[] triangles)
            {
                _solid.Clear();
                _solid.vertices = points;
                _solid.triangles = triangles;
                _collider.sharedMesh = null;
                _collider.sharedMesh = _solid;
            }

            public void Drop()
            {
                Object.Destroy(_stand);
                Object.Destroy(_baked);
                Object.Destroy(_solid);
                Object.Destroy(_clothes);
            }

            private Vector3[] Points(SkinnedMeshRenderer skin)
            {
                skin.BakeMesh(_baked, true);
                var points = _baked.vertices;
                var to = _kaya.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                for (var i = 0; i < points.Length; i++) points[i] = to.MultiplyPoint3x4(points[i]);
                return points;
            }

            /// <summary>Everything that is drawn of him, his clothes from both sides, on the second stand; once a pose.</summary>
            private void StandClothes()
            {
                if (_dressed) return;
                _dressed = true;
                var points = new List<Vector3>();
                var both = new List<int>();
                foreach (var id in _kaya.Pieces.Where(id => _kaya.Renderer(id).enabled))
                {
                    var skin = _kaya.Renderer(id);
                    var first = points.Count;
                    points.AddRange(Points(skin));
                    var triangles = skin.sharedMesh.triangles;
                    for (var t = 0; t < triangles.Length; t += 3)
                    {
                        int a = first + triangles[t], b = first + triangles[t + 1], c = first + triangles[t + 2];
                        both.AddRange(new[] { a, b, c });
                        if (id != "corpo") both.AddRange(new[] { a, c, b });
                    }
                }

                _clothes.Clear();
                _clothes.SetVertices(points);
                _clothes.SetTriangles(both, 0);
                _around.sharedMesh = null;
                _around.sharedMesh = _clothes;
            }

            /// <summary>
            /// Square millimetres of skin taken away with nothing over it, along the edge of what is left: there one would
            /// look into a hollow body.
            /// </summary>
            private float Hollow(Vector3[] skin, int[] drawn, Mesh rest, ref string where)
            {
                if (_border == null)
                {
                    var kept = new HashSet<(int, int, int)>();
                    var edge = new HashSet<int>();
                    for (var t = 0; t < drawn.Length; t += 3) kept.Add((drawn[t], drawn[t + 1], drawn[t + 2]));
                    foreach (var corner in drawn) edge.Add(corner);
                    var border = new List<int>();
                    for (var t = 0; t < _whole.Length; t += 3)
                        if (!kept.Contains((_whole[t], _whole[t + 1], _whole[t + 2])) && (edge.Contains(_whole[t]) || edge.Contains(_whole[t + 1]) || edge.Contains(_whole[t + 2])))
                            border.AddRange(new[] { _whole[t], _whole[t + 1], _whole[t + 2] });
                    _border = border.ToArray();
                    Assert.That(_border.Length, Is.GreaterThan(300), "What he wears hides no skin.");
                }

                StandClothes();
                var total = 0f;
                var spots = new Dictionary<Vector3Int, float>();
                var home = rest.vertices;
                var metre = rest.bounds.size.y > 20f ? 100f : 1f;
                for (var t = 0; t < _border.Length; t += 3)
                {
                    Vector3 a = skin[_border[t]], b = skin[_border[t + 1]], c = skin[_border[t + 2]];
                    var face = Vector3.Cross(b - a, c - a);
                    if (face.magnitude < 1e-10f) continue;
                    Vector3 at = (a + b + c) / 3f, n = face / face.magnitude;
                    // Skin that would stand out of the leather leaves the leather in its place.
                    if (!InSight(at, n) || _around.Raycast(new Ray(at, -n), out _, 0.02f)) continue;
                    total += face.magnitude * 0.5e6f;
                    // Where on him, as he is modelled: two centimetres a cell.
                    var cell = Vector3Int.RoundToInt(home[_border[t]] / metre * 50f);
                    spots[cell] = (spots.TryGetValue(cell, out var before) ? before : 0f) + face.magnitude * 0.5e6f;
                }

                foreach (var spot in spots.OrderByDescending(x => x.Value).Take(5)) where += $" {((Vector3)spot.Key / 50f).ToString("F2")}={spot.Value:F0}";
                return total;
            }

            /// <summary>
            /// Whether anyone could see that point: a pleat that folds into him passes through the leather too, but inside his
            /// clothes. Some way out of the surface, up to 60 degrees off its normal, has to leave him and everything he wears.
            /// </summary>
            private bool InSight(Vector3 at, Vector3 n)
            {
                StandClothes();
                var side = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                for (var ring = 0; ring < 3; ring++)
                    for (var turn = 0; turn < (ring == 0 ? 1 : 8); turn++)
                    {
                        var way = Quaternion.AngleAxis(turn * 45f, n) * Quaternion.AngleAxis(ring * 30f, side) * n;
                        if (!_around.Raycast(new Ray(at + n * 0.001f, way), out _, 1.5f)) return true;
                    }

                return false;
            }

            /// <summary>Square millimetres of <paramref name="triangles"/> outside the leather now on the stand.</summary>
            private float Outside(Vector3[] p, int[] triangles, Mesh rest, int[] leather, Mesh leatherRest, ref string where)
            {
                Vector3[] home = rest.vertices, leatherHome = leatherRest.vertices;
                var metre = leatherRest.bounds.size.y > 20f ? 100f : 1f;
                static Vector3 Middle(Vector3[] v, int[] tris, int t) => (v[tris[t]] + v[tris[t + 1]] + v[tris[t + 2]]) / 3f;

                var total = 0f;
                var spots = new Dictionary<Vector3Int, float>();
                var deepest = 0f;
                var over = Vector3.zero;
                var near = _collider.bounds;
                near.Expand(0.03f);
                for (var t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 a = p[triangles[t]], b = p[triangles[t + 1]], c = p[triangles[t + 2]], at = (a + b + c) / 3f;
                    if (!near.Contains(at)) continue;
                    var face = Vector3.Cross(b - a, c - a);
                    var area = face.magnitude * 0.5f;
                    if (area < 1e-10f) continue;
                    var n = face / face.magnitude; // "normalized" gives up under ten square millimetres
                    if (!_collider.Raycast(new Ray(at, -n), out var under, Reach) || Vector3.Dot(under.normal, n) < 0.5f || under.distance < 0.0002f) continue;
                    // A hand on the belly or a thigh on its calf is one limb against another, not leather that fails to cover what it lies on.
                    if ((Middle(home, triangles, t) - Middle(leatherHome, leather, 3 * under.triangleIndex)).magnitude > 0.035f * metre) continue;
                    // Behind another fold of the same leather it is not seen.
                    if (_collider.Raycast(new Ray(at + n * Fold, -n), out _, Fold - 0.0001f)) continue;
                    if (!InSight(at, n)) continue;
                    total += area * 1e6f;
                    // Where on the clothes, as they are modelled: two centimetres a cell.
                    var cell = Vector3Int.RoundToInt(Middle(home, triangles, t) / metre * 50f);
                    spots[cell] = (spots.TryGetValue(cell, out var before) ? before : 0f) + area * 1e6f;
                    if (under.distance <= deepest) continue;
                    deepest = under.distance;
                    over = Middle(leatherHome, leather, 3 * under.triangleIndex) / metre;
                }

                foreach (var spot in spots.OrderByDescending(x => x.Value).Take(2)) where += $" {((Vector3)spot.Key / 50f).ToString("F2")}={spot.Value:F0}";
                if (deepest > 0f) where += $" up to {deepest * 1000f:F1} mm over {over.ToString("F3")}";

                return total;
            }

            public void Look(string where)
            {
                _dressed = false;
                var body = _kaya.Renderer("corpo");
                // The mesh is mirrored in x: his left foot is on its negative side.
                var skin = Points(body);
                var bare = body.sharedMesh.GetTriangles(Skin);
                var hole = "";
                Seen.Add((where + " corpo", Hollow(skin, bare, body.sharedMesh, ref hole), 0f, hole));
                foreach (var id in _over)
                {
                    var leather = _kaya.Renderer(id);
                    var points = Points(leather);
                    Stand(points, _outer[id].leather);
                    var at = "";
                    var mesh = leather.sharedMesh;
                    float bareSeen = Outside(skin, bare, body.sharedMesh, _outer[id].leather, mesh, ref at), clothSeen = Outside(points, _outer[id].cloth, mesh, _outer[id].leather, mesh, ref at);
                    Seen.Add((where + " " + id, bareSeen, clothSeen, at));
                }
            }

            /// <summary>Limits in square millimetres: what a close look at the captures does not find.</summary>
            public void Check(float skin, float cloth, float hollow)
            {
                var log = new StringBuilder($"Kaya under {string.Join(", ", _over)} (mm2 of skin, of cloth):");
                foreach (var (where, s, c, at) in Seen) if (s + c > 1f) log.Append($"\n{where} {s:F0} {c:F0}{at}");
                Debug.Log(log.ToString());
                foreach (var (where, s, c, at) in Seen)
                {
                    if (where.EndsWith("corpo")) Assert.That(s, Is.LessThan(hollow), where + ": a hole where skin was taken away (mm2)");
                    else Assert.That(s, Is.LessThan(skin), where + ": skin through what covers it (mm2)");
                    Assert.That(c, Is.LessThan(cloth), where + ": cloth through the leather (mm2)");
                }
            }
        }

        // The cloth that is left is the fold that comes out between the two straps when a deep crouch closes the gap under the belt.
        // The hollow that is left is a thread inside the waistband or the collar, seen from right above it.
        private const float SkinLimit = 60f, ClothLimit = 140f, HollowLimit = 100f;

        /// <summary>
        /// The plain shirt's sleeves are short and wide: from right below one looks up them, past where his arm's skin is
        /// taken away six centimetres in, at the lining.
        /// </summary>
        private const float SleeveLimit = 2100f;

        [UnityTest]
        public IEnumerator NothingShowsThroughInTheExtremePoses() =>
            HeroRunway.Run(0f, false, (motor, rig) => HeroSkinWeightTests.Flatten(Poses(motor, rig, false)), 1600, HeroRunway.Kaya);

        /// <summary>The plain shirt too: with his arms up or out in front it sank into them, and the skin came out by the armpit.</summary>
        [UnityTest]
        public IEnumerator NoSkinShowsThroughHisShirtInTheExtremePoses() =>
            HeroRunway.Run(0f, false, (motor, rig) => HeroSkinWeightTests.Flatten(Poses(motor, rig, true)), 1600, HeroRunway.Kaya);

        private static IEnumerator Poses(PlayerMotor motor, CharacterRig rig, bool plain)
        {
            var kaya = rig.GetComponent<KayaRig>();
            var animator = motor.GetComponent<CharacterAnimator>();
            var cover = plain ? new Cover(kaya, KayaBody.Shirt) : new Cover(kaya);
            try
            {
                if (!plain) WearAll(motor.Character, Leather);
                for (var i = 0; i < 40; i++) yield return null;
                Assert.That(plain ? kaya.IsWorn(KayaBody.Shirt) : kaya.IsWorn(Jacket) && kaya.IsWorn(Chaps), Is.True);
                Assert.That(Physics.Raycast(motor.transform.position + Vector3.up, Vector3.down, out var ground, 3f), Is.True);
                var legs = motor.gameObject.AddComponent<BodyBenchLegs>();
                legs.Rig = rig;
                legs.FloorY = ground.point.y;
                foreach (var name in BodyBench.PoseNames)
                {
                    if (name.StartsWith("mao-a") || name.StartsWith("mao-r") || name == "punho-fechado" || name.StartsWith("pegada")) continue; // only the fingers
                    BodyBench.TryGetPose(name, out var pose);
                    animator.PreviewClip = MotionClip.Still(pose);
                    animator.PreviewTime = 0f;
                    legs.Held = pose;
                    for (var i = 0; i < 40; i++) yield return null;
                    cover.Look(name);
                }

                cover.Check(SkinLimit, ClothLimit, plain ? SleeveLimit : HollowLimit);
            }
            finally
            {
                animator.PreviewClip = null;
                cover.Drop();
            }
        }

        [UnityTest]
        public IEnumerator NothingShowsThroughAsHeMoves() =>
            HeroRunway.Run(0f, false, (motor, rig) => Move(motor, rig), 700, HeroRunway.Kaya);

        private static IEnumerator Move(PlayerMotor motor, CharacterRig rig)
        {
            var kaya = rig.GetComponent<KayaRig>();
            var presenter = motor.GetComponent<HeroPresenter>();
            var cover = new Cover(kaya);
            try
            {
                WearAll(motor.Character, Leather);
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
                        if (frame % 6 == 0) cover.Look(gait + frame);
                    }
                }

                cover.Check(SkinLimit, ClothLimit, HollowLimit);
            }
            finally
            {
                cover.Drop();
            }
        }

        [Test]
        public void NothingShowsThroughInTheSwordClips([Values(false, true)] bool plain)
        {
            var holder = new GameObject("Golpes em teste");
            Cover cover = null;
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                cover = plain ? new Cover(kaya, KayaBody.Shirt) : new Cover(kaya);
                if (!plain) kaya.Match(Item(Leather, ArmorSlot.Head), Item(Leather, ArmorSlot.Body), Item(Leather, ArmorSlot.Legs));
                Assert.That(plain ? kaya.IsWorn(KayaBody.Shirt) : kaya.IsWorn(Jacket) && kaya.IsWorn(Chaps), Is.True);
                var skeleton = rig.Direct.Skeleton;
                var rotations = new Quaternion[skeleton.Bones.Count];
                foreach (var (name, clip) in new[] { ("sprint", rig.Sprint), ("draw", rig.DrawSword), ("sheathe", rig.SheatheSword), ("first cut", rig.BasicAttack1), ("second cut", rig.BasicAttack2), ("third cut", rig.BasicAttack3), ("leap", rig.LeapAttack), ("heavy", rig.HeavyAttack) })
                {
                    Assert.That(clip, Is.Not.Null, name);
                    const int samples = 20;
                    for (var i = 0; i < samples; i++)
                    {
                        for (var b = 0; b < rotations.Length; b++) rotations[b] = skeleton.Bones[b].localRotation;
                        clip.Sample(clip.Duration * (i + 0.5f) / samples, false, rotations, out _);
                        for (var b = 0; b < rotations.Length; b++) skeleton.Bones[b].localRotation = rotations[b];
                        kaya.Solve();
                        cover.Look(name + i);
                    }
                }

                // The low turn bends deeper than any other clip: a little more of the thread inside the waistband, and of the
                // trousers in the fold of the chaps at the groin (157 mm2, nothing of it in sight: -zxroupa vaqueiro -zxpesado -zxcombo).
                cover.Check(SkinLimit, plain ? ClothLimit : ClothLimit + 20f, plain ? SleeveLimit : HollowLimit + 10f);
            }
            finally
            {
                cover?.Drop();
                Object.DestroyImmediate(holder);
            }
        }
    }
}
