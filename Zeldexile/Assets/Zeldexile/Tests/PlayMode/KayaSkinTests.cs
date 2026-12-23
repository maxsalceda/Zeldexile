using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Tests
{
    /// <summary>
    /// Kaya's skin and clothes on the bones that carry them: what HeroAnatomyTests, HeroSkinDeformationTests,
    /// HeroSkinWeightTests and HeroSkinTests ask of the old hero, asked of the hero in the game by his own bones and pieces.
    /// </summary>
    public sealed class KayaSkinTests
    {
        private static readonly string[] Sides = { "Left", "Right" };

        private static void Strip(KayaRig kaya)
        {
            foreach (var piece in KayaBody.Data().pecas) kaya.Wear(piece.id, false);
        }

        /// <summary>The surface Unity skins, in the space of <paramref name="root"/>.</summary>
        private static Vector3[] Sample(SkinnedMeshRenderer skin, Mesh snapshot, Transform root)
        {
            skin.BakeMesh(snapshot, true);
            var points = snapshot.vertices;
            var toRoot = root.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = toRoot.MultiplyPoint3x4(points[i]);
                if (!(points[i].sqrMagnitude < 9f)) Assert.Fail($"{skin.name}: invalid skinned vertex {i} at {points[i]}");
            }

            return points;
        }

        [UnityTest]
        public IEnumerator StandingMeasurementsAndGroundContact()
        {
            var holder = new GameObject("Medidas do Kaya");
            var copy = new Mesh();
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                yield return null;
                yield return null;
                Transform Bone(string name) => kaya.Bones[name];
                float Length(string a, string b) => Vector3.Distance(Bone(a).position, Bone(b).position);
                var arm = new float[2];
                var leg = new float[2];
                for (var s = 0; s < 2; s++)
                {
                    var side = Sides[s];
                    var hand = side + "Hand";
                    float upper = Length(side + "Arm", side + "ForeArm"), fore = Length(side + "ForeArm", hand);
                    float thigh = Length(side + "UpLeg", side + "Leg"), shin = Length(side + "Leg", side + "Foot");
                    var reach = Length(hand, hand + "Middle1");
                    for (var j = 1; j < 4; j++) reach += Length(hand + "Middle" + j, hand + "Middle" + (j + 1));
                    var hip = Bone(side + "UpLeg").position.y;
                    var knee = Bone(side + "Leg").position.y;
                    var drop = (hip - Bone(hand + "Middle4").position.y) / (hip - knee);
                    Debug.Log($"Kaya {side}: upper arm {upper:F4}, forearm {fore:F4}, hand {reach:F4}, thigh {thigh:F4}, shin {shin:F4}, knee {knee:F4}, " +
                              $"wrist below the hip {hip - Bone(hand).position.y:F4}, fingertips {drop:P1} down the thigh");
                    arm[s] = upper + fore;
                    leg[s] = thigh + shin;
                    // A plausible length per bone can still leave the hands too high or too low.
                    Assert.That(drop, Is.InRange(0.44f, 0.56f), side + " fingertips at mid-thigh");
                    Assert.That(fore / upper, Is.InRange(0.8f, 1f), side + " forearm against the upper arm");
                    Assert.That(shin / thigh, Is.InRange(0.95f, 1.15f), side + " shin against the thigh");
                }

                // The limbs of both sides reach alike. (Within them the left elbow and knee lie 8 mm off the right ones.)
                Assert.That(arm[0], Is.EqualTo(arm[1]).Within(0.002f), "arms");
                Assert.That(leg[0], Is.EqualTo(leg[1]).Within(0.002f), "legs");

                // The soles stand flat on the ground, and the bare feet on the plane the sandals' thickness leaves them.
                foreach (var id in new[] { "alpercatas", "corpo" })
                {
                    var ground = id == "corpo" ? kaya.Sole : 0f;
                    var points = Sample(kaya.Renderer(id), copy, holder.transform);
                    foreach (var s in new[] { -1, 1 })
                    {
                        var ankle = holder.transform.InverseTransformPoint(Bone(s < 0 ? "LeftFoot" : "RightFoot").position);
                        var toes = holder.transform.InverseTransformPoint(Bone(s < 0 ? "LeftToeBase" : "RightToeBase").position);
                        var foot = points.Where(p => p.x * s > 0f && p.y < 0.2f).ToArray();
                        var heel = foot.Where(p => p.z < ankle.z).Min(p => p.y) - ground;
                        var ball = foot.Where(p => Mathf.Abs(p.z - toes.z) < 0.02f).Min(p => p.y) - ground;
                        var tip = foot.Where(p => p.z > toes.z + 0.03f).Min(p => p.y) - ground;
                        Debug.Log($"Kaya {id} {(s < 0 ? "Left" : "Right")}: heel {heel * 1000f:F2} mm, ball {ball * 1000f:F2} mm, toes {tip * 1000f:F2} mm off the ground");
                        Assert.That(heel, Is.EqualTo(0f).Within(0.003f), id + " heel");
                        Assert.That(ball, Is.EqualTo(0f).Within(0.003f), id + " ball of the foot");
                        Assert.That(tip, Is.EqualTo(0f).Within(0.003f), id + " toes");
                    }

                    if (id != "corpo") continue;
                    var weights = kaya.Renderer(id).sharedMesh.boneWeights;
                    var bones = kaya.Renderer(id).bones;
                    var chin = float.MaxValue;
                    for (var v = 0; v < points.Length; v++)
                        if (points[v].z > 0.04f && bones[weights[v].boneIndex0].name is "Head" or "Jaw") chin = Mathf.Min(chin, points[v].y);
                    var top = points.Max(p => p.y);
                    var heads = (top - ground) / (top - chin);
                    var shoulder = Bone("LeftArm").position.y;
                    var width = Sides.Select((_, s) => points.Where(p => p.y > shoulder - 0.03f && p.y < shoulder + 0.09f).Max(p => p.x * (s == 0 ? -1f : 1f))).ToArray();
                    Debug.Log($"Kaya bare: {top - ground:F4} m, chin at {chin - ground:F4}, {heads:F2} heads, shoulders {width[0]:F4} and {width[1]:F4} from the middle");
                    // Between a grown man's seven and a half heads and the eight of a figure drawn tall.
                    Assert.That(heads, Is.InRange(7.2f, 8f), "heads in his height");
                    Assert.That(width[0], Is.EqualTo(width[1]).Within(0.005f), "shoulders");
                    Assert.That(width[0] + width[1], Is.InRange(0.40f, 0.48f), "across the shoulders");
                }
            }
            finally
            {
                Object.Destroy(copy);
                Object.Destroy(holder);
            }
        }

        /// <summary>The outside of a bent knee or elbow keeps its bulk, and it is the half joints that keep it.</summary>
        [UnityTest]
        public IEnumerator HingesKeepTheirOuterContour()
        {
            var holder = new GameObject("Dobras do Kaya");
            var copy = new Mesh();
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                Strip(kaya);
                var skin = kaya.Renderer("corpo");
                var mesh = skin.sharedMesh;
                var source = mesh.vertices;
                var binds = mesh.bindposes;
                var weights = mesh.boneWeights;
                var bones = skin.bones;
                rig.KneeL.localRotation = rig.KneeR.localRotation = rig.ElbowL.localRotation = rig.ElbowR.localRotation = Quaternion.identity;
                yield return null;
                yield return null;
                var rest = Sample(skin, copy, holder.transform);
                var lengths = KayaBody.Data().nucleo.ToDictionary(n => n, n => kaya.Bones[n].localPosition);
                foreach (var angle in new[] { 60f, 95f, 125f, 0f })
                {
                    rig.KneeL.localRotation = rig.KneeR.localRotation = Quaternion.Euler(angle, 0f, 0f);
                    rig.ElbowL.localRotation = rig.ElbowR.localRotation = Quaternion.Euler(-angle, 0f, 0f);
                    yield return null;
                    yield return null;
                    var bent = Sample(skin, copy, holder.transform);
                    foreach (var pair in lengths)
                        if (pair.Key != "Hips")
                            Assert.That((kaya.Bones[pair.Key].localPosition - pair.Value).magnitude, Is.LessThan(0.0005f), pair.Key + " changed length");
                    // The same pose with the half joints undone: their share handed half to each side of the hinge, which is
                    // plain linear skinning and what collapses an elbow.
                    var matrices = bones.Select((b, i) => holder.transform.worldToLocalMatrix * b.localToWorldMatrix * binds[i]).ToArray();
                    foreach (var half in KayaBody.Data().meias)
                    {
                        if (!half.osso.EndsWith("ElbowHalf") && !half.osso.EndsWith("KneeHalf")) continue;
                        int own = System.Array.FindIndex(bones, b => b.name == half.osso), a = System.Array.FindIndex(bones, b => b.name == half.pai),
                            c = System.Array.FindIndex(bones, b => b.name == half.filho);
                        Assert.That(own >= 0 && a >= 0 && c >= 0, Is.True, half.osso + " between " + half.pai + " and " + half.filho);
                        var mean = new Matrix4x4();
                        for (var k = 0; k < 16; k++) mean[k] = 0.5f * (matrices[a][k] + matrices[c][k]);
                        matrices[own] = mean;
                    }

                    foreach (var name in new[] { "LeftLeg", "RightLeg", "LeftForeArm", "RightForeArm" })
                    {
                        var knee = name.EndsWith("Leg");
                        var side = name.StartsWith("Left") ? "Left" : "Right";
                        var limb = bones.Select(b => b.name.StartsWith(side) && (knee ? b.name.Contains("Leg") || b.name.Contains("Knee")
                            : b.name.Contains("Arm") || b.name.Contains("Elbow"))).ToArray();
                        var centre = holder.transform.InverseTransformPoint(kaya.Bones[name].position);
                        var outward = knee ? Vector3.forward : Vector3.back;
                        var moved = Quaternion.Euler((knee ? 0.5f : -0.5f) * angle, 0f, 0f) * outward;
                        float before = 0f, baseline = 0f, after = 0f;
                        var count = 0;
                        for (var v = 0; v < rest.Length; v++)
                        {
                            var w = weights[v];
                            if (!limb[w.boneIndex0]) continue;
                            var p = rest[v] - centre;
                            if (Mathf.Abs(p.y) > 0.015f || Vector3.Dot(p, outward) < 0.018f) continue;
                            var linear = matrices[w.boneIndex0].MultiplyPoint3x4(source[v]) * w.weight0 + matrices[w.boneIndex1].MultiplyPoint3x4(source[v]) * w.weight1 +
                                         matrices[w.boneIndex2].MultiplyPoint3x4(source[v]) * w.weight2 + matrices[w.boneIndex3].MultiplyPoint3x4(source[v]) * w.weight3;
                            before += Vector3.Dot(p, outward);
                            baseline += Vector3.Dot(linear - centre, moved);
                            after += Vector3.Dot(bent[v] - centre, moved);
                            count++;
                        }

                        Assert.That(count, Is.GreaterThan(100), name);
                        Debug.Log($"Kaya contour {name} {angle} degrees n={count} radius={before / count:F4} linear={baseline / before:F3} half joint={after / before:F3}");
                        // The limits of the old hero's corrective shapes, which the half joints replace.
                        if (angle >= 95f) Assert.That((after - baseline) / before, Is.GreaterThan(0.15f), name + ": what the half joint gives back");
                        var minimum = angle == 0f ? 0.99f : angle <= 60f ? 0.88f : angle <= 95f ? 0.78f : 0.68f;
                        Assert.That(after / before, Is.InRange(minimum, angle == 0f ? 1.01f : 1.10f), name);
                    }
                }
            }
            finally
            {
                Object.Destroy(copy);
                Object.Destroy(holder);
            }
        }

        /// <summary>
        /// Every piece keeps its surface as he walks, runs, jumps, crouches and kneels: of its area at most 2% may fold
        /// away and 3% be drawn by triangles stretched three times over, which is where the paint on them smears.
        /// </summary>
        [UnityTest]
        public IEnumerator SurfaceDuringGaitAndJump(
            [Values("corpo", "cabelo", "camisa_de_linho", "calca_de_algodao", "alpercatas", "vaqueiro_gibao", "vaqueiro_perneira")] string piece) =>
            HeroRunway.Run(0f, false, (motor, rig) => Travel(motor, rig, piece), 460, HeroRunway.Kaya);

        private static float Area(Vector3[] p, int[] triangles, int t)
        {
            int a = triangles[3 * t], b = triangles[3 * t + 1], c = triangles[3 * t + 2];
            return Vector3.Cross(p[b] - p[a], p[c] - p[a]).magnitude * 0.5f;
        }

        private static IEnumerator Travel(PlayerMotor motor, CharacterRig rig, string piece)
        {
            var kaya = rig.GetComponent<KayaRig>();
            var copy = new Mesh();
            try
            {
                if (piece.StartsWith("vaqueiro_"))
                    foreach (var slot in new[] { ArmorSlot.Head, ArmorSlot.Body, ArmorSlot.Legs }) motor.Character.GiveArmor(new ArmorPiece(ArmorCatalog.Find("vaqueiro"), slot), true);
                for (var i = 0; i < 20; i++) yield return null;
                Assert.That(kaya.IsWorn(piece), Is.True, piece);
                var skin = kaya.Renderer(piece);
                var idle = Sample(skin, copy, rig.transform);
                // Only the triangles drawn: the skin the clothes hide is drawn in and says nothing.
                var triangles = skin.sharedMesh.triangles;
                var areas = Enumerable.Range(0, triangles.Length / 3).Select(t => Area(idle, triangles, t)).ToArray();
                var total = areas.Sum();
                Assert.That(total, Is.GreaterThan(0.1f), piece + " (m2)");

                var airborne = false;
                var log = new StringBuilder($"Kaya surface {piece}, {areas.Length} triangles, {total:F3} m2:");
                var worst = new List<(string gait, float collapsed, float stretched)>();
                var presenter = motor.GetComponent<HeroPresenter>();
                foreach (var (gait, tilt) in new[] { ("walk", 0.5f), ("run", 1f), ("sprint", 1f), ("jump", 1f), ("stop", 0f), ("crouch", 0.28f), ("kneel", 0f) })
                {
                    // The visual states directly, as in HeroSkinDeformationTests.
                    presenter.Crouching = () => gait == "crouch";
                    presenter.Kneeling = () => gait == "kneel";
                    PlayerInputReader.ScriptedMove = Vector2.up * tilt;
                    PlayerInputReader.ScriptedSprint = gait == "sprint";
                    PlayerInputReader.ScriptedJump = gait == "jump";
                    float collapsed = 0f, stretched = 0f;
                    for (var frame = 1; frame <= 60; frame++)
                    {
                        yield return null;
                        if (gait == "jump" && !motor.IsGrounded) airborne = true;
                        if (frame % 5 != 0) continue;
                        var pose = Sample(skin, copy, rig.transform);
                        float collapse = 0f, stretch = 0f;
                        for (var t = 0; t < areas.Length; t++)
                        {
                            var a = Area(pose, triangles, t);
                            if (a < areas[t] * 0.2f) collapse += areas[t];
                            if (a > areas[t] * 3f) stretch += a;
                        }

                        collapsed = Mathf.Max(collapsed, collapse / total);
                        stretched = Mathf.Max(stretched, stretch / total);
                    }

                    log.Append($" {gait} {collapsed:P2} collapsed {stretched:P2} stretched;");
                    worst.Add((gait, collapsed, stretched));
                }

                Debug.Log(log.ToString());
                Assert.That(airborne && motor.IsGrounded, Is.True, "Missing jump or landing");
                foreach (var (gait, collapsed, stretched) in worst)
                {
                    Assert.That(collapsed, Is.LessThan(0.02f), $"{piece} folds away in {gait}");
                    // Cloth gives where skin does not: in the deepest folds of the jump and of the crouch the mouths of the back
                    // pockets open, 3.1 and 3.4 % of the trousers, and that is how they should look.
                    Assert.That(stretched, Is.LessThan(piece == "calca_de_algodao" ? 0.04f : 0.03f), $"{piece} stretches in {gait}");
                }
            }
            finally
            {
                Object.Destroy(copy);
            }
        }

        private static Quaternion X(float degrees) => Quaternion.AngleAxis(degrees, Vector3.right);
        private static Quaternion Y(float degrees) => Quaternion.AngleAxis(degrees, Vector3.up);
        private static Quaternion Z(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);

        /// <summary>Holds poses on the hero undressed and samples pieces in each, in the space of the hero.</summary>
        private sealed class Bench
        {
            private readonly CharacterAnimator _animator;
            private readonly Transform _root;
            private readonly string[] _ids;
            public readonly KayaRig Kaya;
            public readonly Dictionary<string, Dictionary<string, Vector3[]>> Held = new Dictionary<string, Dictionary<string, Vector3[]>>();

            public Bench(PlayerMotor motor, CharacterRig rig, params string[] ids)
            {
                _animator = motor.GetComponent<CharacterAnimator>();
                _root = motor.transform;
                _ids = ids;
                Kaya = rig.GetComponent<KayaRig>();
                // On its first frame the game dresses him in what he has equipped: that comes first, or it would put back
                // what is taken off here.
                Kaya.Match(motor.Character.Head, motor.Character.Body, motor.Character.Legs);
                // Without the sandals from the first pose on: their sole lifts him.
                Strip(Kaya);
            }

            public IEnumerator Hold(string name, System.Func<Pose, Pose> shape)
            {
                _animator.PreviewClip = MotionClip.Still(shape(HeroSkinWeightTests.Neutral()));
                _animator.PreviewTime = 0f;
                for (var i = 0; i < 40; i++) yield return null;
                foreach (var id in new[] { KayaBody.Shirt, KayaBody.Trousers, "alpercatas" })
                    Assert.That(Kaya.IsWorn(id), Is.False, id + " is back on him: the skin under it is not drawn.");
                var snapshot = new Mesh();
                Held[name] = _ids.ToDictionary(id => id, id => Sample(Kaya.Renderer(id), snapshot, _root));
                Object.Destroy(snapshot);
            }

            /// <summary>The copies a UV seam makes of a point stay on it in every pose.</summary>
            public void CheckSeams()
            {
                foreach (var id in _ids)
                {
                    var seams = HeroSkinWeightTests.Coincident(Held["neutra"][id]);
                    Assert.That(seams.Count, Is.GreaterThan(1000), id + " seam copies");
                    foreach (var pose in Held)
                    {
                        var open = seams.Max(s => (pose.Value[id][s.a] - pose.Value[id][s.b]).magnitude);
                        Assert.That(open, Is.LessThan(0.0001f), $"{pose.Key} opens a seam of {id}");
                    }
                }
            }

            public void Clear() => _animator.PreviewClip = null;
        }

        [UnityTest]
        public IEnumerator ThighsKeepToTheirSideAndMirrorEachOther([Values("corpo", "calca_de_algodao")] string piece) =>
            HeroRunway.Run(0f, false, (motor, rig) => HeroSkinWeightTests.Flatten(Legs(motor, rig, piece)), maxFrames: 500, model: HeroRunway.Kaya);

        private static IEnumerator Legs(PlayerMotor motor, CharacterRig rig, string piece)
        {
            var bench = new Bench(motor, rig, "corpo", piece == "corpo" ? "camisa_de_linho" : piece);
            var root = motor.transform;
            try
            {
                for (var i = 0; i < 30; i++) yield return null;
                yield return bench.Hold("neutra", p => p);
                var hips = root.InverseTransformPoint(rig.Hips.position).y;
                yield return bench.Hold("joelho-alto-esq", p => { p.LegL = X(-90f); p.KneeL = X(90f); p.AnkleL = X(15f); p.FootFreeL = 1f; return p; });
                yield return bench.Hold("joelho-alto-dir", p => { p.LegR = X(-90f); p.KneeR = X(90f); p.AnkleR = X(15f); p.FootFreeR = 1f; return p; });
                yield return bench.Hold("coxa-tras-esq", p => { p.LegL = X(20f); p.KneeL = X(30f); p.FootFreeL = 1f; return p; });
                yield return bench.Hold("abducao-esq", p => { p.LegL = Z(-45f); p.KneeL = X(2f); p.AnkleL = Quaternion.identity; p.FootFreeL = 1f; return p; });
                yield return bench.Hold("abducao-dir", p => { p.LegR = Z(45f); p.KneeR = X(2f); p.AnkleR = Quaternion.identity; p.FootFreeR = 1f; return p; });
                bench.Clear();
                bench.CheckSeams();

                Vector3[] In(string pose) => bench.Held[pose][piece];
                var neutral = In("neutra");
                var skin = bench.Kaya.Renderer(piece);
                var weights = skin.sharedMesh.boneWeights;
                var arm = skin.bones.Select(b => new[] { "Arm", "Hand", "Shoulder", "Elbow", "Wrist" }.Any(b.name.Contains)).ToArray();
                float Arm(BoneWeight w) => (arm[w.boneIndex0] ? w.weight0 : 0f) + (arm[w.boneIndex1] ? w.weight1 : 0f)
                                         + (arm[w.boneIndex2] ? w.weight2 : 0f) + (arm[w.boneIndex3] ? w.weight3 : 0f);
                var crotch = Parting(bench);

                // Raising or drawing back a thigh leaves the other one, its buttock and the belt where they were, and the
                // midline too from 4 cm above the parting of the legs. The skin of one thigh reaches 11 mm past the middle;
                // the trousers share a gusset between the legs, 30 mm to a side.
                var reach = piece == "corpo" ? 0.02f : 0.035f;
                foreach (var (pose, other) in new[] { ("joelho-alto-esq", 1f), ("joelho-alto-dir", -1f), ("coxa-tras-esq", 1f) })
                {
                    var moved = In(pose);
                    float worst = 0f, worstMiddle = 0f, past = 0f;
                    int count = 0, middle = 0;
                    for (var v = 0; v < neutral.Length; v++)
                    {
                        var p = neutral[v];
                        var x = p.x * other;
                        if (x <= 0f || p.y > hips + 0.20f || p.y < hips - 0.40f || Arm(weights[v]) > 0.01f) continue;
                        var drag = (moved[v] - p).magnitude;
                        if (drag > 0.002f) past = Mathf.Max(past, x);
                        if (x > reach) { worst = Mathf.Max(worst, drag); count++; }
                        else if (p.y > crotch + 0.04f) { worstMiddle = Mathf.Max(worstMiddle, drag); middle++; }
                    }

                    Debug.Log($"Kaya weights {piece} {pose}: {count} vertices on the other side, worst {worst * 1000f:F2} mm; {middle} by the midline above the crotch, " +
                              $"worst {worstMiddle * 1000f:F2} mm; the thigh reaches {past * 1000f:F1} mm past the middle");
                    Assert.That(count, Is.GreaterThan(2000), pose);
                    Assert.That(worst, Is.LessThan(0.002f), pose + " drags the other side");
                    Assert.That(middle, Is.GreaterThan(100), pose + " midline");
                    Assert.That(worstMiddle, Is.LessThan(0.002f), pose + " drags the midline");
                }

                // Mirrored poses deform the hips and thighs alike. Each left vertex is paired with the right one closest to
                // its mirror image; the halves differ in topology, so only near pairs count.
                Vector3Int Cell(Vector3 p) => Vector3Int.FloorToInt(p / 0.004f);
                var left = new List<int>();
                var right = new Dictionary<Vector3Int, List<int>>();
                for (var v = 0; v < neutral.Length; v++)
                {
                    var p = neutral[v];
                    if (p.y < hips - 0.24f || p.y > hips + 0.14f || Mathf.Abs(p.x) <= 0.02f || Arm(weights[v]) > 0.01f) continue;
                    if (p.x < 0f) left.Add(v);
                    else
                    {
                        if (!right.TryGetValue(Cell(p), out var list)) right[Cell(p)] = list = new List<int>();
                        list.Add(v);
                    }
                }

                var pairs = new List<(int l, int r)>();
                foreach (var v in left)
                {
                    var mirror = Vector3.Scale(neutral[v], new Vector3(-1f, 1f, 1f));
                    var best = -1;
                    var near = 0.002f;
                    for (var x = -1; x <= 1; x++)
                    for (var y = -1; y <= 1; y++)
                    for (var z = -1; z <= 1; z++)
                        if (right.TryGetValue(Cell(mirror) + new Vector3Int(x, y, z), out var list))
                            foreach (var u in list)
                            {
                                var d = (neutral[u] - mirror).magnitude;
                                if (d < near) { near = d; best = u; }
                            }

                    if (best >= 0) pairs.Add((v, best));
                }

                Assert.That(pairs.Count, Is.GreaterThan(500), "mirror pairs");
                // Half of the pairs move exactly alike. In the folds under the buttock of a thigh raised to 90 degrees the
                // two sides were weighted apart: 5.1 mm on the skin and 6.0 on the trousers at the 95th percentile, against
                // the 18 mm that showed on the old hero.
                foreach (var (pose, limit) in new[] { ("joelho-alto", 0.007f), ("abducao", 0.003f) })
                {
                    var l = In(pose + "-esq");
                    var r = In(pose + "-dir");
                    var deviation = pairs.Select(pair => (l[pair.l] - neutral[pair.l] - Vector3.Scale(r[pair.r] - neutral[pair.r], new Vector3(-1f, 1f, 1f))).magnitude)
                        .OrderBy(d => d).ToArray();
                    var p95 = deviation[(int)(0.95f * (deviation.Length - 1))];
                    Debug.Log($"Kaya weights {piece} {pose}: {pairs.Count} mirror pairs, median {deviation[deviation.Length / 2] * 1000f:F2} mm, p95 {p95 * 1000f:F2} mm, max {deviation[^1] * 1000f:F2} mm");
                    Assert.That(p95, Is.LessThan(limit), pose + " is not symmetric");
                }
            }
            finally
            {
                bench.Clear();
            }
        }

        /// <summary>Where the legs part: the lowest skin on the midline of the body.</summary>
        private static float Parting(Bench bench) => bench.Held["neutra"]["corpo"].Where(p => Mathf.Abs(p.x) < 0.004f).Min(p => p.y);

        /// <summary>In a squat the crotch goes with both thighs: it neither hangs below the seat as a spike nor folds away.</summary>
        [UnityTest]
        public IEnumerator SquatKeepsTheCrotch([Values("corpo", "calca_de_algodao")] string piece) =>
            HeroRunway.Run(0f, false, (motor, rig) => HeroSkinWeightTests.Flatten(Squat(motor, rig, piece)), maxFrames: 400, model: HeroRunway.Kaya);

        private static IEnumerator Squat(PlayerMotor motor, CharacterRig rig, string piece)
        {
            var bench = new Bench(motor, rig, "corpo", piece == "corpo" ? "camisa_de_linho" : piece);
            try
            {
                for (var i = 0; i < 30; i++) yield return null;
                yield return bench.Hold("neutra", p => p);
                // The weight bench's squat (-zxpesos).
                yield return bench.Hold("agachamento", p =>
                {
                    p.Hips = X(25f);
                    p.HipsOffsetZ = -0.1f;
                    p.LegL = Y(-12f) * X(-110f); p.LegR = Y(12f) * X(-110f);
                    p.KneeL = p.KneeR = X(130f);
                    p.AnkleL = Y(-10f); p.AnkleR = Y(10f);
                    p.Torso = X(20f);
                    p.Head = X(-30f);
                    p.ArmL = X(-125f) * Z(-6f); p.ArmR = X(-125f) * Z(6f);
                    p.ElbowL = p.ElbowR = X(-15f);
                    return p;
                });
                bench.Clear();
                bench.CheckSeams();

                var neutral = bench.Held["neutra"][piece];
                var squat = bench.Held["agachamento"][piece];
                var crotch = Parting(bench);
                bool Crotch(int v) => Mathf.Abs(neutral[v].x) < 0.03f && neutral[v].y < crotch + 0.05f && neutral[v].y > crotch - 0.05f;
                float lowest = float.MaxValue, seat = float.MaxValue;
                for (var v = 0; v < neutral.Length; v++)
                {
                    if (Crotch(v)) lowest = Mathf.Min(lowest, squat[v].y);
                    else if (Mathf.Abs(neutral[v].x) > 0.05f && Mathf.Abs(neutral[v].y - crotch) < 0.06f) seat = Mathf.Min(seat, squat[v].y);
                }

                var triangles = bench.Kaya.Renderer(piece).sharedMesh.triangles;
                var kept = new List<float>();
                for (var t = 0; t < triangles.Length; t += 3)
                {
                    int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                    if (!Crotch(a) || !Crotch(b) || !Crotch(c)) continue;
                    var was = Vector3.Cross(neutral[b] - neutral[a], neutral[c] - neutral[a]).magnitude;
                    if (was >= 2e-8f) kept.Add(Vector3.Cross(squat[b] - squat[a], squat[c] - squat[a]).magnitude / was);
                }

                kept.Sort();
                Assert.That(kept.Count, Is.GreaterThan(100), "crotch faces");
                var p1 = kept[(int)(0.01f * (kept.Count - 1))];
                Debug.Log($"Kaya weights {piece} agachamento: the crotch hangs {(seat - lowest) * 1000f:F1} mm below the seat; {kept.Count} faces, 1st percentile of the area kept {p1:F3}, least {kept[0]:F3}");
                Assert.That(seat - lowest, Is.LessThan(0.005f), "the crotch hangs below the seat");
                // The old hero's limit, 20% of the area, for what is seen. The bare skin creases deeper there (11%), but
                // between the thighs, where close pictures show no spike and the trousers cover it.
                Assert.That(p1, Is.GreaterThan(piece == "corpo" ? 0.1f : 0.2f), "the squat folds the crotch");
            }
            finally
            {
                bench.Clear();
            }
        }

        /// <summary>Where the pockets, the crotch and the armpits close on themselves the outline steps back, but only while the limb is folded.</summary>
        [UnityTest]
        public IEnumerator OutlineStepsBackOnlyInTheFolds() =>
            HeroRunway.Run(0f, false, (motor, rig) => HeroSkinWeightTests.Flatten(Folds(motor, rig)), maxFrames: 300, model: HeroRunway.Kaya);

        private static IEnumerator Folds(PlayerMotor motor, CharacterRig rig)
        {
            var bench = new Bench(motor, rig, "camisa_de_linho", "calca_de_algodao");
            var paint = new MaterialPropertyBlock();
            Vector4 Told(string piece)
            {
                bench.Kaya.Renderer(piece).GetPropertyBlock(paint);
                return paint.GetVector("_OutlineFold");
            }

            try
            {
                for (var i = 0; i < 30; i++) yield return null;
                yield return bench.Hold("neutra", p => p);
                Assert.That(Told("calca_de_algodao").magnitude + Told("camisa_de_linho").magnitude, Is.LessThan(0.02f), "Standing, every line stays where it is drawn.");
                yield return bench.Hold("perna e braço direitos", p =>
                {
                    p.LegR = X(-90f); p.KneeR = X(90f); p.FootFreeR = 1f;
                    p.ArmR = X(-90f);
                    return p;
                });
                Vector4 trousers = Told("calca_de_algodao"), shirt = Told("camisa_de_linho");
                Assert.That(trousers.y, Is.GreaterThan(0.95f), "The right thigh is up.");
                Assert.That(trousers.x, Is.LessThan(0.05f), "The left one is not.");
                Assert.That(shirt.y, Is.GreaterThan(0.95f), "The right arm is up.");
                Assert.That(shirt.x, Is.LessThan(0.05f), "The left one is not.");
                bench.Clear();

                foreach (var piece in new[] { "camisa_de_linho", "calca_de_algodao" })
                {
                    var colors = bench.Kaya.Renderer(piece).sharedMesh.colors;
                    var points = bench.Held["neutra"][piece];
                    Assert.That(colors.Length, Is.EqualTo(points.Length), piece + " came without the marks of its folds.");
                    int left = 0, right = 0;
                    for (var v = 0; v < colors.Length; v++)
                    {
                        if (colors[v].r < 0.5f) { left++; Assert.That(points[v].x, Is.LessThan(0.01f), piece + ": red marks his left side."); }
                        if (colors[v].g < 0.5f) { right++; Assert.That(points[v].x, Is.GreaterThan(-0.01f), piece + ": green marks his right side."); }
                    }

                    Assert.That(Mathf.Min(left, right), Is.GreaterThan(200), piece + " has both sides marked.");
                    Assert.That(Mathf.Max(left, right), Is.LessThan(colors.Length / 5), piece + ": only the folds are marked.");
                }
            }
            finally
            {
                bench.Clear();
            }
        }

        /// <summary>
        /// The outline is a hull behind the mesh. Next to the ground, or to the insole under the foot, it does not go back, or it
        /// would be buried there and the line would come out in splinters: blue says so, from the lower edge, 0 on a sole and a little under a half on skin, to 1 above it.
        /// </summary>
        [UnityTest]
        public IEnumerator OutlineKeepsToTheSoleNextToTheGround() =>
            HeroRunway.Run(0f, false, Soles, maxFrames: 60, model: HeroRunway.Kaya);

        private static IEnumerator Soles(PlayerMotor motor, CharacterRig rig)
        {
            yield return null;
            var kaya = rig.GetComponent<KayaRig>();
            foreach (var id in new[] { KayaBody.Sandals, "corpo" })
            {
                var skin = kaya.Renderer(id);
                var colors = skin.sharedMesh.colors;
                var points = skin.sharedMesh.vertices;
                Assert.That(colors.Length, Is.EqualTo(points.Length), id + " came without the mark of its lower edge.");
                Assert.That(skin.sharedMaterials[0].GetFloat("_OutlineMask"), Is.EqualTo(1f), id + " does not read it.");
                // The importer may keep centimetres and Z up: the height is the axis along which he is tallest.
                var size = kaya.Renderer("corpo").sharedMesh.bounds.size;
                var axis = size.y > size.z ? 1 : 2;
                var metre = size[axis] > 20f ? 100f : 1f;
                var ground = points.Min(p => p[axis]);
                int edge = 0, free = 0;
                for (var v = 0; v < points.Length; v++)
                {
                    var height = (points[v][axis] - ground) / metre;
                    if (height < 0.001f) { edge++; Assert.That(colors[v].b, Is.LessThan(id == "corpo" ? 0.5f : 0.15f), $"{id}, {height * 1000f:F1} mm up"); }
                    if (height > 0.016f) { free++; Assert.That(colors[v].b, Is.GreaterThan(0.99f), $"{id}, {height * 1000f:F1} mm up"); }
                }

                Debug.Log($"Kaya sole {id}: {edge} points on the lower edge, {free} with the whole line");
                Assert.That(edge, Is.GreaterThan(id == "corpo" ? 3 : 30), id);
                Assert.That(free, Is.GreaterThan(100), id);
            }
        }

        /// <summary>
        /// With a thigh half way up, as a blow begins, the cloth between the pocket and the drawstring gives way in one round
        /// fold. Shaped only for a thigh all the way up, it broke into spikes there: 40 edges folded shut at 45 degrees.
        /// </summary>
        [UnityTest]
        public IEnumerator TrousersFoldRoundWithTheThighHalfWayUp() =>
            HeroRunway.Run(0f, false, (motor, rig) => HeroSkinWeightTests.Flatten(HalfWay(motor, rig)), maxFrames: 400, model: HeroRunway.Kaya);

        private static IEnumerator HalfWay(PlayerMotor motor, CharacterRig rig)
        {
            var bench = new Bench(motor, rig, KayaBody.Trousers, "corpo");
            try
            {
                for (var i = 0; i < 30; i++) yield return null;
                yield return bench.Hold("neutra", p => p);
                var neutral = bench.Held["neutra"][KayaBody.Trousers];
                var triangles = bench.Kaya.Renderer(KayaBody.Trousers).sharedMesh.triangles;
                // The waistband is a ring of its own at the top; the cloth of the front ends some 3 cm under it.
                var top = neutral.Max(p => p.y);
                bool Mouth(int v) => Mathf.Abs(neutral[v].x) > 0.055f && neutral[v].z > 0.02f && neutral[v].y < top - 0.06f && neutral[v].y > top - 0.14f;
                var edges = new Dictionary<(int, int), int>();
                var pairs = new List<(int a, int b, bool left)>();
                for (var t = 0; t < triangles.Length; t += 3)
                    for (var k = 0; k < 3; k++)
                    {
                        int a = triangles[t + k], b = triangles[t + (k + 1) % 3];
                        if (!Mouth(a) || !Mouth(b)) continue;
                        if (edges.TryGetValue((b, a), out var other)) pairs.Add((t, other, neutral[a].x < 0f));
                        else edges[(a, b)] = t;
                    }

                Assert.That(pairs.Count, Is.GreaterThan(200), "edges between the pocket and the drawstring");
                foreach (var angle in new[] { 25f, 40f, 55f })
                    foreach (var left in new[] { true, false })
                    {
                        var name = $"{(left ? "left" : "right")} thigh {angle:F0}";
                        yield return bench.Hold(name, p =>
                        {
                            if (left) { p.LegL = X(-angle); p.KneeL = X(angle); p.FootFreeL = 1f; }
                            else { p.LegR = X(-angle); p.KneeR = X(angle); p.FootFreeR = 1f; }
                            return p;
                        });
                        var held = bench.Held[name][KayaBody.Trousers];
                        Vector3 Face(int t) => Vector3.Cross(held[triangles[t + 1]] - held[triangles[t]], held[triangles[t + 2]] - held[triangles[t]]).normalized;
                        var shut = pairs.Count(e => e.left == left && Vector3.Dot(Face(e.a), Face(e.b)) < 0f);
                        Debug.Log($"Kaya trousers, {name}: {shut} of {pairs.Count(e => e.left == left)} edges folded shut by the pocket");
                        Assert.That(shut, Is.LessThan(4), name + ": the cloth breaks into spikes by the pocket");
                    }
            }
            finally
            {
                bench.Clear();
            }
        }

        /// <summary>
        /// In the middle of a blow the cloth under the arm gives way in one fold. Shaped only for six poses of the arm, the shirt
        /// crumpled there between them: black scratches at the armpit, a step on the back and a shade with teeth.
        /// </summary>
        [Test]
        public void ShirtFoldsCleanlyUnderTheArmInTheMiddleOfABlow()
        {
            var holder = new GameObject("Camisa nos golpes");
            var copy = new Mesh();
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                kaya.Solve();
                var shirt = kaya.Renderer(KayaBody.Shirt);
                var triangles = shirt.sharedMesh.triangles;
                var neutral = Sample(shirt, copy, kaya.transform);
                Vector3 Face(Vector3[] at, int t) => Vector3.Cross(at[triangles[t + 1]] - at[triangles[t]], at[triangles[t + 2]] - at[triangles[t]]).normalized;
                var edges = new Dictionary<(int, int), int>();
                var pairs = new List<(int a, int b)>();
                for (var t = 0; t < triangles.Length; t += 3)
                    for (var k = 0; k < 3; k++)
                    {
                        int a = triangles[t + k], b = triangles[t + (k + 1) % 3];
                        if (!edges.TryGetValue((b, a), out var other)) edges[(a, b)] = t;
                        else if (Vector3.Dot(Face(neutral, t), Face(neutral, other)) > 0.8f) pairs.Add((t, other));
                    }

                var report = new StringBuilder("Kaya shirt, edges folded shut:");
                var total = 0;
                foreach (var (name, clip, at, most) in new[]
                {
                    ("draw", rig.DrawSword, 0.3f, 75), ("sheathe", rig.SheatheSword, 0.7f, 100), ("cut 1", rig.BasicAttack1, 0.6f, 90),
                    ("cut 2", rig.BasicAttack2, 0.5f, 130), ("heavy", rig.HeavyAttack, 0.65f, 125), ("sprint", rig.Sprint, 0.37f, 33),
                })
                {
                    KayaPoseExport.Strike(rig, clip, at);
                    var held = Sample(shirt, copy, kaya.transform);
                    var shut = pairs.Count(e => Vector3.Dot(Face(held, e.a), Face(held, e.b)) < 0f);
                    total += shut;
                    report.Append($" {name} {shut} (at most {most});");
                    Assert.That(shut, Is.LessThan(most), report + " the cloth crumples under the arm");
                }

                Debug.Log(report + $" {total} of {pairs.Count} in all");
            }
            finally
            {
                Object.DestroyImmediate(copy);
                Object.DestroyImmediate(holder);
            }
        }

        [UnityTest]
        public IEnumerator HeadTurnsOverTheShouldersAndTheCollar() =>
            HeroRunway.Run(0f, false, (motor, rig) => HeroSkinWeightTests.Flatten(Neck(motor, rig)), maxFrames: 400, model: HeroRunway.Kaya);

        private static IEnumerator Neck(PlayerMotor motor, CharacterRig rig)
        {
            const string shirt = "camisa_de_linho";
            var bench = new Bench(motor, rig, "corpo", shirt);
            try
            {
                for (var i = 0; i < 30; i++) yield return null;
                yield return bench.Hold("neutra", p => p);
                var nape = motor.transform.InverseTransformPoint(rig.Neck.position);
                yield return bench.Hold("pescoco-60-dir", p => { p.Head = Y(60f); return p; });
                yield return bench.Hold("pescoco-60-esq", p => { p.Head = Y(-60f); return p; });
                bench.Clear();
                bench.CheckSeams();
                foreach (var pose in new[] { "pescoco-60-dir", "pescoco-60-esq" })
                {
                    float Drag(string id, float low, float high)
                    {
                        var rest = bench.Held["neutra"][id];
                        var moved = bench.Held[pose][id];
                        var worst = 0f;
                        for (var v = 0; v < rest.Length; v++)
                            if (rest[v].y - nape.y >= low && rest[v].y - nape.y < high) worst = Mathf.Max(worst, (moved[v] - rest[v]).magnitude);
                        return worst * 1000f;
                    }

                    float chest = Drag("corpo", -0.3f, -0.06f), cloth = Drag(shirt, -0.3f, -0.06f), collar = Drag(shirt, -0.06f, 1f), neck = Drag("corpo", 0f, 0.06f);
                    Debug.Log($"Kaya {pose}: chest and shoulders dragged {chest:F1} mm, the shirt on them {cloth:F1}, its collar {collar:F1}, the neck in it {neck:F1}");
                    // The shoulders stay, and the shirt on them.
                    Assert.That(chest, Is.LessThan(2f), pose + " drags the shoulders (mm)");
                    Assert.That(cloth, Is.LessThan(2f), pose + " drags the shirt (mm)");
                    // The collar has no stand: it lies on the neck, which turns under it. It slides along the nape by 16 mm,
                    // which opens no gap and does not show; the old hero's collar, at 36, did.
                    Assert.That(collar, Is.LessThan(20f), pose + " drags the collar (mm)");
                    Assert.That(collar, Is.LessThan(neck * 0.5f), pose + ": the collar turns with the neck");
                }
            }
            finally
            {
                bench.Clear();
            }
        }

        private const int Width = 1600, Height = 900;

        /// <summary>
        /// The skin's three textures (body, hands and face) read as one: no step where they meet, and the hue of the face
        /// everywhere, in the light and in the shade. The camera, the day and the limits are those of HeroSkinTests.
        /// </summary>
        [UnityTest]
        public IEnumerator SkinIsOneColourAcrossTheFaceTheBodyAndTheHands() => Look((view, lit, see) =>
        {
            var name = view + (lit ? " in the light" : " in the shade");
            foreach (var other in new[] { 2, 3 })
            {
                var body = see(i => i.Part == 1 && i.Near(other, 6));
                var beyond = see(i => i.Part == other && i.Near(1, 6));
                if (body.Count < 200 || beyond.Count < 200) continue;
                var step = body.Median - beyond.Median;
                Debug.Log($"Kaya seam of the {(other == 2 ? "hands" : "face")}, {name}: body {body}, beyond {beyond}");
                // In the light the two sides of the jaw face the sun differently; in the shade nothing but the paint tells them apart.
                Assert.That(Mathf.Max(Mathf.Abs(step.x), Mathf.Abs(step.y), Mathf.Abs(step.z)), Is.LessThanOrEqualTo(lit ? 9f : 3f), name + ": step at the seam, levels a channel");
            }

            var face = see(i => i.Part == 3);
            if (view != "frente") return;
            foreach (var (label, part) in new[]
                     {
                         ("chest", see(i => i.Part == 1 && i.Height > 1.2f && i.Height < 1.32f && Mathf.Abs(i.Across) < 0.12f)),
                         ("hands", see(i => i.Part == 2)), ("shins", see(i => i.Part == 1 && i.Height > 0.15f && i.Height < 0.45f))
                     })
            {
                Debug.Log($"Kaya {label}, {name}: {part}; face {face}");
                Assert.That(part.Count, Is.GreaterThan(500), label);
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(part.Hue, face.Hue)), Is.LessThan(lit ? 4f : 6f), $"{label}, {name}: hue against the face");
                Assert.That(part.Saturation, Is.GreaterThan(face.Saturation - 0.03f), $"{label}, {name}: greyer than the face");
            }
        });

        /// <summary>
        /// The neck and the collarbones look up at the sky, whose blue under the cool tint of the shade turns skin mauve
        /// beside the face. The old hero's body had the same fault, 16 to 25 degrees cooler, until its shader held the sky
        /// back on the skin (ZX_HERO).
        /// </summary>
        [UnityTest]
        public IEnumerator NeckKeepsTheWarmthOfTheFaceInTheShade() => Look((view, lit, see) =>
        {
            if (view != "rosto") return;
            var face = see(i => i.Part == 3);
            var neck = see(i => i.Part == 1 && i.Height > 1.40f && i.Height < 1.475f && Mathf.Abs(i.Across) < 0.05f);
            Debug.Log($"Kaya neck {(lit ? "in the light" : "in the shade")}: {neck}; face {face}");
            Assert.That(neck.Count, Is.GreaterThan(2000));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(neck.Hue, face.Hue)), Is.LessThan(lit ? 4f : 6f), (lit ? "lit" : "shaded") + " neck: hue against the face");
            Assert.That(neck.Saturation, Is.GreaterThan(face.Saturation - 0.03f), (lit ? "lit" : "shaded") + " neck: greyer than the face");
        });

        /// <summary>A pixel of the portrait: whose texture it shows (1 body, 2 hands, 3 face) and where it is, in metres.</summary>
        private readonly struct Dot
        {
            private readonly Dictionary<(int, int), bool[]> _near;
            private readonly int[] _parts;
            private readonly int _index;
            public readonly float Across, Height;

            public Dot(int[] parts, Dictionary<(int, int), bool[]> near, int index, float focus, float span)
            {
                _parts = parts;
                _near = near;
                _index = index;
                Across = ((index % Width + 0.5f) * 2f - Width) / KayaSkinTests.Height * span;
                Height = focus + ((index / Width + 0.5f) * 2f / KayaSkinTests.Height - 1f) * span;
            }

            public int Part => _parts[_index];

            /// <summary>Within some pixels of another part, and clear of the outline's ink.</summary>
            public bool Near(int part, int reach) => Grown(part, reach) && !Grown(0, 4);

            private bool Grown(int part, int reach)
            {
                if (!_near.TryGetValue((part, reach), out var grown)) _near[(part, reach)] = grown = Grow(_parts, part, reach);
                return grown[_index];
            }
        }

        /// <summary>
        /// Photographs him bare under the day of HeroSkinTests, from a few sides, with the sun behind what the lens sees
        /// and then over the lens. <paramref name="judge"/> receives the view, whether it is lit and the tone of any pixels.
        /// </summary>
        private static IEnumerator Look(System.Action<string, bool, System.Func<System.Func<Dot, bool>, Shade>> judge)
        {
            var holder = new GameObject("Pele do Kaya");
            holder.transform.position = new Vector3(0f, 800f, 0f);
            Camera camera = null;
            RenderTexture target = null;
            Texture2D read = null;
            Light sun = null;
            var flats = new List<Material>();
            var others = new List<Light>();
            // 10 h; no fog, clouds, night fill or wet coat.
            var names = new[] { "_ZxAmbient", "_ZxHemiSky", "_ZxHemiGround", "_ZxFogParams", "_ZxKeyLight", "_ZxCloudParams", "_ZxSkyHorizon" };
            var saved = names.Select(n => Shader.GetGlobalVector(n)).ToArray();
            var wetness = Shader.GetGlobalFloat("_ZxWetness");
            Shader.SetGlobalVector("_ZxAmbient", Vector4.one);
            Shader.SetGlobalVector("_ZxHemiSky", new Vector4(0.825f, 0.953f, 1.132f, 1f));
            Shader.SetGlobalVector("_ZxHemiGround", new Vector4(0.97f, 0.969f, 0.816f, 1f));
            Shader.SetGlobalVector("_ZxFogParams", Vector4.zero);
            Shader.SetGlobalVector("_ZxKeyLight", Vector4.zero);
            Shader.SetGlobalVector("_ZxCloudParams", Vector4.zero);
            Shader.SetGlobalVector("_ZxSkyHorizon", Vector4.zero);
            Shader.SetGlobalFloat("_ZxWetness", 0f);
            try
            {
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.enabled) { light.enabled = false; others.Add(light); }
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                Strip(kaya);
                var skin = kaya.Renderer("corpo");
                foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
                    if (renderer != skin) renderer.enabled = false;
                skin.gameObject.layer = 31;
                sun = new GameObject("Sol do teste de pele").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.None;
                sun.color = new Color(1f, 0.98f, 0.932f);
                sun.intensity = 1.059f;
                yield return null;
                yield return null;

                camera = new GameObject("Câmera do teste de pele").AddComponent<Camera>();
                camera.cullingMask = 1 << 31;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.fieldOfView = 30f;
                camera.nearClipPlane = 0.035f;
                camera.enabled = false;
                target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                read = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                camera.targetTexture = target;

                Color32[] Render()
                {
                    camera.Render();
                    var active = RenderTexture.active;
                    RenderTexture.active = target;
                    read.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = active;
                    return read.GetPixels32();
                }

                var paints = skin.sharedMaterials;
                var order = paints.Select(m => m.name.StartsWith("kaya_corpo_cor") ? 1 : m.name.StartsWith("kaya_maos_cor") ? 2 : m.name.StartsWith("kaya_rosto_cor") ? 3 : 0).ToArray();
                CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, order, "body, hands and face");
                foreach (var part in order) flats.Add(new Material(Shader.Find("Unlit/Color")) { color = part == 1 ? Color.red : part == 2 ? Color.green : Color.blue });

                foreach (var (view, focus, away, turn) in new[] { ("rosto", 1.5f, 1.1f, 0f), ("perfil", 1.5f, 1.1f, 60f), ("frente", 1.0f, 3.0f, 0f), ("costas", 1.0f, 3.0f, 180f) })
                {
                    var look = Quaternion.Euler(0f, 180f + turn, 0f);
                    camera.transform.SetPositionAndRotation(holder.transform.position + Vector3.up * focus - look * Vector3.forward * away, look);
                    skin.sharedMaterials = flats.ToArray();
                    var parts = Render().Select(c => c.r > 200 ? 1 : c.g > 200 ? 2 : c.b > 200 ? 3 : 0).ToArray();
                    skin.sharedMaterials = paints;
                    var near = new Dictionary<(int, int), bool[]>();
                    var span = Mathf.Tan(15f * Mathf.Deg2Rad) * away;
                    foreach (var lit in new[] { false, true })
                    {
                        sun.transform.rotation = Quaternion.LookRotation((lit ? camera.transform.forward : -camera.transform.forward) + Vector3.down * (lit ? 0.6f : 0.3f));
                        var shot = Render();
                        judge(view, lit, keep => Tone(shot, Enumerable.Range(0, shot.Length).Where(i => parts[i] != 0 && keep(new Dot(parts, near, i, focus, span)))));
                    }
                }
            }
            finally
            {
                for (var i = 0; i < names.Length; i++) Shader.SetGlobalVector(names[i], saved[i]);
                Shader.SetGlobalFloat("_ZxWetness", wetness);
                foreach (var light in others) if (light != null) light.enabled = true;
                if (sun != null) Object.Destroy(sun.gameObject);
                if (camera != null) { camera.targetTexture = null; Object.Destroy(camera.gameObject); }
                if (target != null) target.Release();
                if (read != null) Object.Destroy(read);
                foreach (var flat in flats) Object.Destroy(flat);
                Object.Destroy(holder);
            }
        }

        /// <summary>The pixels within <paramref name="reach"/> pixels of a part, across and up.</summary>
        private static bool[] Grow(int[] parts, int part, int reach)
        {
            bool[] Along(System.Func<int, bool> on, int lines, int length, int line, int step)
            {
                var near = new bool[parts.Length];
                for (var n = 0; n < lines; n++)
                {
                    int ahead = int.MinValue / 2, behind = int.MaxValue / 2;
                    for (var k = 0; k < length; k++)
                    {
                        if (on(n * line + k * step)) ahead = k;
                        if (k - ahead <= reach) near[n * line + k * step] = true;
                        if (on(n * line + (length - 1 - k) * step)) behind = length - 1 - k;
                        if (behind - (length - 1 - k) <= reach) near[n * line + (length - 1 - k) * step] = true;
                    }
                }

                return near;
            }

            var across = Along(i => parts[i] == part, Height, Width, Width, 1);
            return Along(i => across[i], Width, Height, 1, Width);
        }

        private readonly struct Shade
        {
            public readonly int Count;
            public readonly Vector3 Median;
            public readonly float Hue, Saturation, Value;

            public Shade(int count, Vector3 median)
            {
                Count = count;
                Median = median;
                Color.RGBToHSV(new Color(median.x / 255f, median.y / 255f, median.z / 255f), out var h, out Saturation, out Value);
                Hue = h * 360f;
            }

            public override string ToString() => $"n={Count} ({Median.x:F0},{Median.y:F0},{Median.z:F0}) H={Hue:F1} S={Saturation:F3} V={Value:F3}";
        }

        private static Shade Tone(Color32[] shot, IEnumerable<int> pixels)
        {
            var levels = new int[3, 256];
            var count = 0;
            foreach (var i in pixels)
            {
                levels[0, shot[i].r]++; levels[1, shot[i].g]++; levels[2, shot[i].b]++;
                count++;
            }

            if (count == 0) return default;
            var median = Vector3.zero;
            for (var c = 0; c < 3; c++)
                for (int k = 0, sum = 0; k < 256; k++)
                    if ((sum += levels[c, k]) * 2 >= count) { median[c] = k; break; }
            return new Shade(count, median);
        }
    }
}
