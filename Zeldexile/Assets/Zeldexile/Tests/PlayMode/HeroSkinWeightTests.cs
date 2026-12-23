using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Tests
{
    /// <summary>
    /// Locks the repaired body weights (<see cref="HeroSkinWeights"/>) on the game's hero. The generated left thigh
    /// reached 10 cm past the midline: raising it to 90 degrees dragged the right buttock and belt by 40 mm, and the
    /// two hips deformed differently (mirrored poses 18 mm apart at the 95th percentile). The repair keeps the UV
    /// seams closed, the collar on the shoulders when the head turns, the trousers under the hem on the thigh and
    /// the coat's skirt from tearing over a raised knee.
    /// </summary>
    public sealed class HeroSkinWeightTests
    {
        private static Quaternion X(float degrees) => Quaternion.AngleAxis(degrees, Vector3.right);
        private static Quaternion Y(float degrees) => Quaternion.AngleAxis(degrees, Vector3.up);
        private static Quaternion Z(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);

        /// <summary>The body bench's standing pose (-zxcorpo), mirrored side to side.</summary>
        internal static Pose Neutral() => new Pose
        {
            Hips = Quaternion.identity, Torso = Quaternion.identity, Head = Quaternion.identity, Jaw = Quaternion.identity,
            ArmL = Z(-8f), ArmR = Z(8f), ElbowL = X(-10f), ElbowR = X(-10f),
            WristL = Quaternion.identity, WristR = Quaternion.identity, FingersL = X(-18f), FingersR = X(-18f),
            LegL = Z(-2f), LegR = Z(2f), KneeL = X(3f), KneeR = X(3f), AnkleL = Y(-6f), AnkleR = Y(6f),
            ToesL = Quaternion.identity, ToesR = Quaternion.identity
        };

        [UnityTest]
        public IEnumerator ThighsKeepToTheirSideAndMirrorEachOther() =>
            HeroRunway.Run(0f, false, (motor, rig) => Flatten(Check(motor, rig)), maxFrames: 500, model: HeroRunway.Meshy);

        internal static IEnumerator Flatten(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext()) stack.Pop();
                else if (top.Current is IEnumerator inner) stack.Push(inner);
                else yield return top.Current;
            }
        }

        private static IEnumerator Check(PlayerMotor motor, CharacterRig rig)
        {
            var animator = motor.GetComponent<CharacterAnimator>();
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.That(animator, Is.Not.Null);
            Assert.That(skin, Is.Not.Null);
            var mesh = skin.sharedMesh;
            var bones = skin.bones;
            var weights = mesh.boneWeights;
            Assert.That(mesh.bindposes.Length, Is.EqualTo(bones.Length));
            foreach (var w in weights)
            {
                bool Valid(int index, float weight) => weight == 0f || weight > 0f && index >= 0 && index < bones.Length && bones[index] != null;
                if (!Valid(w.boneIndex0, w.weight0) || !Valid(w.boneIndex1, w.weight1) || !Valid(w.boneIndex2, w.weight2) ||
                    !Valid(w.boneIndex3, w.weight3) || Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.001f)
                    Assert.Fail("Invalid bone weights on the repaired hero");
            }
            var arm = bones.Select(b => b != null && (b.name.Contains("Arm") || b.name.Contains("Hand") || b.name.Contains("Shoulder"))).ToArray();
            float Arm(BoneWeight w) => (arm[w.boneIndex0] ? w.weight0 : 0f) + (arm[w.boneIndex1] ? w.weight1 : 0f)
                                     + (arm[w.boneIndex2] ? w.weight2 : 0f) + (arm[w.boneIndex3] ? w.weight3 : 0f);

            var root = motor.transform;
            var snapshot = new Mesh();
            Vector3[] Sample()
            {
                skin.BakeMesh(snapshot, true);
                var points = snapshot.vertices;
                var toHero = root.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                for (int i = 0; i < points.Length; ++i) points[i] = toHero.MultiplyPoint3x4(points[i]);
                return points;
            }
            var held = new Dictionary<string, Vector3[]>();
            IEnumerator Hold(string name, System.Func<Pose, Pose> shape)
            {
                animator.PreviewClip = MotionClip.Still(shape(Neutral()));
                animator.PreviewTime = 0f;
                for (var i = 0; i < 40; i++) yield return null;
                held[name] = Sample();
            }

            try
            {
                for (var i = 0; i < 30; i++) yield return null;
                yield return Hold("neutra", p => p);
                var pelvis = root.InverseTransformPoint(rig.Hips.position);
                var nape = root.InverseTransformPoint(rig.Neck.position);
                yield return Hold("joelho-alto-esq", p => { p.LegL = X(-90f); p.KneeL = X(90f); p.AnkleL = X(15f); p.FootFreeL = 1f; return p; });
                yield return Hold("joelho-alto-dir", p => { p.LegR = X(-90f); p.KneeR = X(90f); p.AnkleR = X(15f); p.FootFreeR = 1f; return p; });
                yield return Hold("coxa-tras-esq", p => { p.LegL = X(20f); p.KneeL = X(30f); p.FootFreeL = 1f; return p; });
                yield return Hold("abducao-esq", p => { p.LegL = Z(-45f); p.KneeL = X(2f); p.AnkleL = Quaternion.identity; p.FootFreeL = 1f; return p; });
                yield return Hold("abducao-dir", p => { p.LegR = Z(45f); p.KneeR = X(2f); p.AnkleR = Quaternion.identity; p.FootFreeR = 1f; return p; });
                yield return Hold("pescoco-60-dir", p => { p.Head = Y(60f); return p; });
                yield return Hold("pescoco-60-esq", p => { p.Head = Y(-60f); return p; });
                // The weight bench's squat (-zxpesos).
                yield return Hold("agachamento", p =>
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
                animator.PreviewClip = null;

                var neutral = held["neutra"];
                float hips = pelvis.y;
                // Raising a thigh leaves the other buttock, the belt and the other thigh where they were; so does the
                // other side of the gluteal cleft and the fly, above the crotch (dragged up to 34 mm by a seam both
                // thighs shared up to the belt). Swinging one thigh back leaves them too.
                foreach (var (pose, other) in new[] { ("joelho-alto-esq", 1f), ("joelho-alto-dir", -1f), ("coxa-tras-esq", 1f) })
                {
                    var moved = held[pose];
                    float worst = 0f, worstCleft = 0f;
                    int count = 0, cleft = 0;
                    for (int v = 0; v < neutral.Length; ++v)
                    {
                        var p = neutral[v];
                        if (p.x * other <= 0f || p.y > hips + 0.20f || Arm(weights[v]) > 0.01f) continue;
                        float drag = (moved[v] - p).magnitude;
                        if (p.x * other > 0.02f && p.y >= hips - 0.40f) { worst = Mathf.Max(worst, drag); count++; }
                        else if (p.x * other <= 0.02f && p.y >= hips - 0.11f) { worstCleft = Mathf.Max(worstCleft, drag); cleft++; }
                    }
                    Debug.Log($"Skin weights {pose}: {count} vertices on the other side, worst {worst * 1000f:F2} mm; " +
                              $"{cleft} by the midline above the crotch, worst {worstCleft * 1000f:F2} mm");
                    Assert.That(count, Is.GreaterThan(2000), pose);
                    Assert.That(worst, Is.LessThan(0.002f), pose + " drags the other side");
                    Assert.That(cleft, Is.GreaterThan(100), pose + " midline");
                    Assert.That(worstCleft, Is.LessThan(0.002f), pose + " drags the other side of the cleft");
                }

                // Mirrored poses deform the hips and thighs alike, down through the knees (the lower left thigh
                // was 3.9 mm off). Each left vertex is paired with the right vertex closest to its mirror image (the
                // halves differ in topology, so only near pairs count).
                var left = new List<int>();
                var right = new Dictionary<Vector3Int, List<int>>();
                Vector3Int Cell(Vector3 p) => Vector3Int.FloorToInt(p / 0.004f);
                for (int v = 0; v < neutral.Length; ++v)
                {
                    var p = neutral[v];
                    if (p.y < hips - 0.44f || p.y > hips + 0.14f || Mathf.Abs(p.x) <= 0.02f || Arm(weights[v]) > 0.01f) continue;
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
                    var cell = Cell(mirror);
                    int best = -1;
                    float near = 0.002f;
                    for (int x = -1; x <= 1; ++x)
                        for (int y = -1; y <= 1; ++y)
                            for (int z = -1; z <= 1; ++z)
                                if (right.TryGetValue(cell + new Vector3Int(x, y, z), out var list))
                                    foreach (var u in list)
                                    {
                                        float d = (neutral[u] - mirror).magnitude;
                                        if (d < near) { near = d; best = u; }
                                    }
                    if (best >= 0) pairs.Add((v, best));
                }
                Assert.That(pairs.Count, Is.GreaterThan(100), "mirror pairs");
                foreach (var pose in new[] { "joelho-alto", "abducao" })
                {
                    var l = held[pose + "-esq"];
                    var r = held[pose + "-dir"];
                    var deviation = pairs.Select(pair =>
                    {
                        var dl = l[pair.l] - neutral[pair.l];
                        var dr = r[pair.r] - neutral[pair.r];
                        return (dl - Vector3.Scale(dr, new Vector3(-1f, 1f, 1f))).magnitude;
                    }).OrderBy(d => d).ToArray();
                    float p95 = deviation[(int)(0.95f * (deviation.Length - 1))];
                    Debug.Log($"Skin weights {pose}: {pairs.Count} mirror pairs, p95 {p95 * 1000f:F2} mm, max {deviation[deviation.Length - 1] * 1000f:F2} mm");
                    Assert.That(p95, Is.LessThan(0.003f), pose + " is not symmetric");
                }

                // The copies of a point along a UV seam stay together: the collar's split by their texture colour
                // and tore up to 27 mm open when the head turned.
                var seams = Coincident(neutral);
                Assert.That(seams.Count, Is.GreaterThan(5000), "seam copies");
                foreach (var pose in held)
                {
                    float open = seams.Max(s => (pose.Value[s.a] - pose.Value[s.b]).magnitude);
                    Debug.Log($"Skin weights {pose.Key}: {seams.Count} seam copies, widest opening {open * 1000f:F3} mm");
                    Assert.That(open, Is.LessThan(0.0001f), pose.Key + " opens a seam");
                }

                // Turning the head leaves the collar on the shoulders. Its cloth is the outermost surface round the
                // sides and back of the neck just under its edge; it followed the head by 36 mm.
                var collar = new Dictionary<int, int>();
                for (int v = 0; v < neutral.Length; ++v)
                {
                    var q = neutral[v] - nape;
                    float around = Mathf.Atan2(q.x, q.z) * Mathf.Rad2Deg;
                    if (q.y < 0.049f || q.y > 0.067f || Mathf.Abs(around) < 60f) continue;
                    int bin = Mathf.FloorToInt(around / 10f);
                    float reach = new Vector2(q.x, q.z).magnitude;
                    if (!collar.TryGetValue(bin, out int u) || reach > new Vector2(neutral[u].x - nape.x, neutral[u].z - nape.z).magnitude)
                        collar[bin] = v;
                }
                Assert.That(collar.Count, Is.GreaterThan(20), "collar samples");
                foreach (var pose in new[] { "pescoco-60-dir", "pescoco-60-esq" })
                {
                    float drag = collar.Values.Max(v => (held[pose][v] - neutral[v]).magnitude);
                    Debug.Log($"Skin weights {pose}: collar dragged {drag * 1000f:F2} mm");
                    Assert.That(drag, Is.LessThan(0.003f), pose + " drags the collar");
                }

                // The trousers under the skirt's hem stay with the raised thigh: hung on the skirt panels they
                // stretched 4 times into a membrane between the hem and the knee.
                var triangles = mesh.triangles;
                foreach (var (pose, side) in new[] { ("joelho-alto-esq", -1f), ("joelho-alto-dir", 1f) })
                {
                    var moved = held[pose];
                    bool Hem(int v)
                    {
                        var q = neutral[v] - pelvis;
                        return q.y > -0.13f && q.y < -0.04f && q.x * side > 0.035f && Mathf.Atan2(Mathf.Abs(q.x), q.z) * Mathf.Rad2Deg >= 60f;
                    }
                    float worst = 0f;
                    int count = 0;
                    for (int t = 0; t < triangles.Length; ++t)
                    {
                        int a = triangles[t], b = triangles[t - t % 3 + (t + 1) % 3];
                        float rest = (neutral[a] - neutral[b]).magnitude;
                        if (rest < 0.0005f || !Hem(a) || !Hem(b)) continue;
                        worst = Mathf.Max(worst, (moved[a] - moved[b]).magnitude / rest);
                        count++;
                    }
                    Debug.Log($"Skin weights {pose}: {count} hem edges, worst stretch {worst:F2}");
                    Assert.That(count, Is.GreaterThan(1000), pose + " hem edges");
                    Assert.That(worst, Is.LessThan(3f), pose + " stretches the trousers under the hem");
                }

                // The coat's skirt keeps its cloth, and the cloth's seam with the lining under it, at most 1.5 times
                // long over the raised knee: at the hem's front corner they tore 1.5 and 1.56 times.
                var (coat, dark) = Paint(mesh);
                foreach (var pose in new[] { "joelho-alto-esq", "joelho-alto-dir" })
                {
                    var moved = held[pose];
                    bool Skirt(int v)
                    {
                        var q = neutral[v] - pelvis;
                        return q.y > -0.155f && q.y < 0.065f && new Vector2(q.x, q.z).magnitude < 0.25f && Arm(weights[v]) <= 0.01f;
                    }
                    float worst = 0f;
                    int count = 0;
                    for (int t = 0; t < triangles.Length; ++t)
                    {
                        int a = triangles[t], b = triangles[t - t % 3 + (t + 1) % 3];
                        if (!(coat[a] && coat[b] || coat[a] && dark[b] || dark[a] && coat[b]) || !Skirt(a) || !Skirt(b)) continue;
                        float rest = (neutral[a] - neutral[b]).magnitude;
                        if (rest < 0.0005f) continue;
                        worst = Mathf.Max(worst, (moved[a] - moved[b]).magnitude / rest);
                        count++;
                    }
                    Debug.Log($"Skin weights {pose}: {count} coat edges, worst stretch {worst:F3}");
                    Assert.That(count, Is.GreaterThan(1000), pose + " coat edges");
                    Assert.That(worst, Is.LessThanOrEqualTo(1.5f), pose + " stretches the coat's skirt");
                }

                // In a squat the crotch goes with both thighs: held to the pelvis above the shared seam, it hung
                // below the seat as a spike, its faces folded to a tenth of their area (1 in 100).
                {
                    var squat = held["agachamento"];
                    bool Crotch(int v)
                    {
                        var q = neutral[v] - pelvis;
                        return Mathf.Abs(q.x) < 0.03f && q.y > -0.20f && q.y < -0.11f;
                    }
                    var kept = new List<float>();
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                        if (!Crotch(a) || !Crotch(b) || !Crotch(c)) continue;
                        float rest = Vector3.Cross(neutral[b] - neutral[a], neutral[c] - neutral[a]).magnitude;
                        if (rest < 2e-8f) continue;
                        kept.Add(Vector3.Cross(squat[b] - squat[a], squat[c] - squat[a]).magnitude / rest);
                    }
                    kept.Sort();
                    Assert.That(kept.Count, Is.GreaterThan(300), "crotch faces");
                    float p1 = kept[(int)(0.01f * (kept.Count - 1))];
                    Debug.Log($"Skin weights agachamento: {kept.Count} crotch faces, 1st percentile of the area kept {p1:F3}, least {kept[0]:F3}");
                    Assert.That(p1, Is.GreaterThan(0.2f), "the squat folds the crotch");
                }
            }
            finally
            {
                animator.PreviewClip = null;
                Object.Destroy(snapshot);
            }
        }

        /// <summary>
        /// Vertices painted coat cloth (teal or gold trim) and dark (lining, trousers), by the body texture under
        /// them, read back through the GPU like the repair does (the imported texture is not CPU-readable).
        /// </summary>
        private static (bool[] coat, bool[] dark) Paint(Mesh mesh)
        {
            var texture = Resources.Load<Texture2D>("Models/Skinned/heroi_meshy_cor");
            Assert.That(texture, Is.Not.Null, "hero texture");
            int width = texture.width, height = texture.height;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var active = RenderTexture.active;
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            var texels = copy.GetPixels32();
            Object.Destroy(copy);
            var uv = mesh.uv;
            var coat = new bool[mesh.vertexCount];
            var dark = new bool[mesh.vertexCount];
            for (int v = 0; v < uv.Length && v < coat.Length; ++v)
            {
                int x = Mathf.Clamp((int)(Mathf.Repeat(uv[v].x, 1f) * width), 0, width - 1);
                int y = Mathf.Clamp((int)(Mathf.Repeat(uv[v].y, 1f) * height), 0, height - 1);
                Color.RGBToHSV(texels[y * width + x], out float hue, out float saturation, out float value);
                hue *= 360f;
                coat[v] = hue > 165f && hue < 215f && saturation > 0.25f || hue > 28f && hue < 60f && saturation > 0.4f && value > 0.45f;
                dark[v] = !coat[v] && value < 0.35f;
            }
            return (coat, dark);
        }

        /// <summary>Pairs of vertices on the same point (the copies a UV seam splits).</summary>
        internal static List<(int a, int b)> Coincident(Vector3[] points)
        {
            var cells = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Cell(Vector3 p) => Vector3Int.FloorToInt(p / 0.0001f);
            var pairs = new List<(int, int)>();
            for (int v = 0; v < points.Length; ++v)
            {
                var c = Cell(points[v]);
                for (int x = -1; x <= 1; ++x)
                    for (int y = -1; y <= 1; ++y)
                        for (int z = -1; z <= 1; ++z)
                            if (cells.TryGetValue(c + new Vector3Int(x, y, z), out var list))
                                foreach (var u in list)
                                    if ((points[u] - points[v]).sqrMagnitude < 1e-10f) pairs.Add((u, v));
                if (!cells.TryGetValue(c, out var own)) cells[c] = own = new List<int>();
                own.Add(v);
            }
            return pairs;
        }
    }
}
