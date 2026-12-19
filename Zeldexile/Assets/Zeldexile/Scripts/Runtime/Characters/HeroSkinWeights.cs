using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Repairs the Meshy hero's generated skin weights on the fitted mesh copy, by rules in the standing rest space
    /// (metres, soles on y = 0, the hero's left on -x). The FBX and the head (face and hair) keep their weights.
    /// Pelvis and thighs, down through the knees: the left half takes the right half's weights mirrored, the
    /// opposite leg never reaches across the midline, both thighs share the crotch seam evenly and the cleft above
    /// it stays with the pelvis. The coat skirt hangs on panels (<see cref="HeroSkirt"/>). The collar rides the
    /// chest instead of the neck and head. The boot bends over a short band at the ball of the foot.
    /// </summary>
    internal static class HeroSkinWeights
    {
        // Each repaired mesh and the index of its first skirt panel bone (appended after the importer's bones).
        private static readonly Dictionary<Mesh, int> Repaired = new();

        /// <summary>Repairs the shared fitted mesh once, then hangs this renderer's skirt panels.</summary>
        internal static void Apply(Transform root, Dictionary<string, Transform> bones, SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            foreach (var name in new[] { "Hips", "Spine2", "Neck", "Head", "LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg" })
                if (!bones.ContainsKey(name)) return;
            var joints = skin.bones;
            if (!Repaired.TryGetValue(mesh, out int first))
            {
                if (mesh.bindposes.Length != joints.Length) return;
                first = joints.Length;
                var panels = HeroSkirt.Hang(bones);
                Repair(root, bones, mesh, joints, panels);
                Repaired[mesh] = first;
                Attach(root, bones, skin, joints, panels);
            }
            else if (joints.Length == first) Attach(root, bones, skin, joints, HeroSkirt.Hang(bones));
        }

        private static void Attach(Transform root, Dictionary<string, Transform> bones, SkinnedMeshRenderer skin,
            Transform[] joints, Transform[] panels)
        {
            var all = new Transform[joints.Length + panels.Length];
            joints.CopyTo(all, 0);
            panels.CopyTo(all, joints.Length);
            skin.bones = all;
            skin.gameObject.AddComponent<HeroSkirt>().Bind(root, bones, panels);
        }

        private static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private sealed class Field
        {
            public Vector3[] Rest;
            public float[,] W;
            public int Bones;
            public int[] Mirror;
            public float[] Arm;
        }

        internal static void Repair(Transform root, Dictionary<string, Transform> bones, Mesh mesh, Transform[] joints, Transform[] panels)
        {
            var binds = mesh.bindposes;
            int n = mesh.vertexCount, nj = joints.Length, nb = nj + panels.Length;
            var toBody = new Matrix4x4[nb];
            for (int i = 0; i < nj; ++i)
                toBody[i] = joints[i] != null ? root.worldToLocalMatrix * joints[i].localToWorldMatrix * binds[i] : Matrix4x4.identity;
            // The panels hang from the pelvis: binding them like the pelvis keeps the rest shape.
            var hipsBone = bones["Hips"];
            int hipsIndex = System.Array.IndexOf(joints, hipsBone);
            if (hipsIndex < 0) return;
            var allBinds = new Matrix4x4[nb];
            binds.CopyTo(allBinds, 0);
            for (int k = 0; k < panels.Length; ++k)
            {
                allBinds[nj + k] = panels[k].worldToLocalMatrix * hipsBone.localToWorldMatrix * binds[hipsIndex];
                toBody[nj + k] = toBody[hipsIndex];
            }

            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var f = new Field { Rest = new Vector3[n], W = new float[n, nb], Bones = nb, Mirror = new int[nb], Arm = new float[n] };

            var names = new Dictionary<Transform, string>();
            foreach (var pair in bones) names[pair.Value] = pair.Key;
            int Index(string name) => bones.TryGetValue(name, out var t) ? System.Array.IndexOf(joints, t) : -1;
            var arm = new bool[nb];
            for (int i = 0; i < nb; ++i)
            {
                f.Mirror[i] = i;
                if (i >= nj || joints[i] == null || !names.TryGetValue(joints[i], out var name)) continue;
                var other = name.StartsWith("Left") ? "Right" + name.Substring(4) : name.StartsWith("Right") ? "Left" + name.Substring(5) : name;
                int j = Index(other);
                if (j >= 0) f.Mirror[i] = j;
                arm[i] = name.Contains("Shoulder") || name.Contains("Arm") || name.Contains("Hand");
            }
            for (int k = 0; k < panels.Length; ++k) f.Mirror[nj + k] = k < 4 ? nj + (k ^ 2) : nj + k;
            int crotch = panels.Length > 4 ? nj + 4 : -1;

            var before = new Matrix4x4[n];
            for (int v = 0; v < n; ++v)
            {
                var w = weights[v];
                before[v] = Blend(toBody, w);
                f.Rest[v] = before[v].MultiplyPoint3x4(vertices[v]);
                f.W[v, w.boneIndex0] += w.weight0;
                f.W[v, w.boneIndex1] += w.weight1;
                f.W[v, w.boneIndex2] += w.weight2;
                f.W[v, w.boneIndex3] += w.weight3;
                for (int i = 0; i < nj; ++i)
                    if (arm[i]) f.Arm[v] += f.W[v, i];
            }

            var triangles = mesh.triangles;
            var surface = new Surface(vertices, f.Rest, triangles);
            var paint = Paint(mesh);
            Pelvis(f, triangles, Index, surface, paint, crotch);
            Skirt(f, surface, paint, triangles, Index, nj, crotch);
            Collar(f, surface, paint, Index);
            Forefoot(f, root, bones, Index);
            Weld(f, surface);

            // A vertex whose weights moved between bones of different shape keeps its rest place and normal:
            // the fitted bones scale the body differently, so the vertex is re-expressed in its new blend.
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var changed = new List<(int v, Matrix4x4 undo)>();
            for (int v = 0; v < n; ++v)
            {
                var w = Strongest(f.W, v, nb);
                if (Same(w, weights[v])) continue;
                weights[v] = w;
                var after = Blend(toBody, w);
                var undo = after.inverse * before[v];
                vertices[v] = undo.MultiplyPoint3x4(vertices[v]);
                if (normals.Length == n) normals[v] = undo.MultiplyVector(normals[v]).normalized;
                if (tangents.Length == n)
                {
                    var t = undo.MultiplyVector(tangents[v]).normalized;
                    tangents[v] = new Vector4(t.x, t.y, t.z, tangents[v].w);
                }
                changed.Add((v, undo));
            }
            var bounds = mesh.bounds;
            mesh.vertices = vertices;
            if (normals.Length == n) mesh.normals = normals;
            if (tangents.Length == n) mesh.tangents = tangents;
            Reshape(mesh, changed);
            mesh.bindposes = allBinds;
            mesh.boneWeights = weights;
            mesh.bounds = bounds;
        }

        private static Matrix4x4 Blend(Matrix4x4[] toBody, BoneWeight w)
        {
            var m = new Matrix4x4();
            void Add(int i, float x)
            {
                if (x == 0f) return;
                var b = toBody[i];
                for (int k = 0; k < 16; ++k) m[k] += b[k] * x;
            }
            Add(w.boneIndex0, w.weight0);
            Add(w.boneIndex1, w.weight1);
            Add(w.boneIndex2, w.weight2);
            Add(w.boneIndex3, w.weight3);
            m.m33 = 1f;
            return m;
        }

        private static bool Same(BoneWeight a, BoneWeight b)
        {
            float Of(BoneWeight w, int i) => (w.boneIndex0 == i ? w.weight0 : 0f) + (w.boneIndex1 == i ? w.weight1 : 0f)
                                           + (w.boneIndex2 == i ? w.weight2 : 0f) + (w.boneIndex3 == i ? w.weight3 : 0f);
            foreach (var i in new[] { a.boneIndex0, a.boneIndex1, a.boneIndex2, a.boneIndex3, b.boneIndex0, b.boneIndex1, b.boneIndex2, b.boneIndex3 })
                if (Mathf.Abs(Of(a, i) - Of(b, i)) > 1e-4f) return false;
            return true;
        }

        /// <summary>Carries the blend shape offsets of the re-expressed vertices into their new blend.</summary>
        private static void Reshape(Mesh mesh, List<(int v, Matrix4x4 undo)> changed)
        {
            int count = mesh.blendShapeCount, n = mesh.vertexCount;
            if (count == 0 || changed.Count == 0) return;
            var shapes = new List<(string name, float weight, Vector3[] dv, Vector3[] dn, Vector3[] dt)>();
            bool touched = false;
            for (int s = 0; s < count; ++s)
                for (int k = 0; k < mesh.GetBlendShapeFrameCount(s); ++k)
                {
                    var dv = new Vector3[n];
                    var dn = new Vector3[n];
                    var dt = new Vector3[n];
                    mesh.GetBlendShapeFrameVertices(s, k, dv, dn, dt);
                    foreach (var (v, undo) in changed)
                    {
                        if (dv[v] == Vector3.zero && dn[v] == Vector3.zero && dt[v] == Vector3.zero) continue;
                        touched = true;
                        dv[v] = undo.MultiplyVector(dv[v]);
                        dn[v] = undo.MultiplyVector(dn[v]);
                        dt[v] = undo.MultiplyVector(dt[v]);
                    }
                    shapes.Add((mesh.GetBlendShapeName(s), mesh.GetBlendShapeFrameWeight(s, k), dv, dn, dt));
                }
            if (!touched) return;
            mesh.ClearBlendShapes();
            foreach (var (name, weight, dv, dn, dt) in shapes) mesh.AddBlendShapeFrame(name, weight, dv, dn, dt);
        }

        /// <summary>The four strongest influences, normalised (the importer's limit).</summary>
        private static BoneWeight Strongest(float[,] w, int v, int nb)
        {
            int a = -1, b = -1, c = -1, d = -1;
            for (int i = 0; i < nb; ++i)
            {
                float x = w[v, i];
                if (x < 0.001f) continue;
                if (a < 0 || x > w[v, a]) { d = c; c = b; b = a; a = i; }
                else if (b < 0 || x > w[v, b]) { d = c; c = b; b = i; }
                else if (c < 0 || x > w[v, c]) { d = c; c = i; }
                else if (d < 0 || x > w[v, d]) d = i;
            }
            float W(int i) => i >= 0 ? w[v, i] : 0f;
            float sum = W(a) + W(b) + W(c) + W(d);
            if (sum <= 0f) return new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            return new BoneWeight
            {
                boneIndex0 = Mathf.Max(a, 0), weight0 = W(a) / sum,
                boneIndex1 = Mathf.Max(b, 0), weight1 = W(b) / sum,
                boneIndex2 = Mathf.Max(c, 0), weight2 = W(c) / sum,
                boneIndex3 = Mathf.Max(d, 0), weight3 = W(d) / sum
            };
        }

        // Pelvis and thighs, from just below the knees to the belt: the knees blended differently too (the left
        // lower thigh deformed 3.9 mm off its mirror at the 95th percentile with the knee raised).
        private const float PelvisLow = 0.44f, PelvisHigh = 1.12f, PelvisFade = 0.04f;
        // Below the pelvis, between the thighs, skin belongs to a thigh rather than to the pelvis.
        private const float CrotchTop = 0.84f, CrotchFade = 0.04f, CrotchSide = 0.04f;
        // Half width of the crotch seam both thighs share. The bench's standing pose spreads the legs 2 degrees,
        // which moves the seam about 6 mm outwards; the shared band stays inside 2 cm of the midline.
        private const float Seam = 0.012f;
        // The seam is shared only in the crotch, up to SeamTop (handing over across SeamFade). Above it, in the
        // gluteal cleft and the fly, each thigh lets go of the midline: its share fades into the pelvis over
        // PinBack behind and PinFront in front, which stays inside the coat's front opening.
        private const float SeamTop = 0.83f, SeamFade = 0.05f, PinBack = 0.10f, PinFront = 0.05f;

        private static void Pelvis(Field f, int[] triangles, System.Func<string, int> index, Surface surface, byte[] paint, int crotch)
        {
            int n = f.Rest.Length, nb = f.Bones;
            int hips = index("Hips");
            var chain = new Dictionary<int, int[]>();
            foreach (var side in new[] { -1, 1 })
            {
                var prefix = side < 0 ? "Left" : "Right";
                var list = new List<int>();
                foreach (var link in new[] { "UpLeg", "Leg", "Foot", "ToeBase", "Toe_End" })
                {
                    int i = index(prefix + link);
                    if (i >= 0) list.Add(i);
                }
                chain[side] = list.ToArray();
            }

            var zone = new float[n];
            for (int v = 0; v < n; ++v)
            {
                float y = f.Rest[v].y;
                zone[v] = f.Arm[v] > 1e-4f ? 0f : Smooth(PelvisLow, PelvisLow + PelvisFade, y) * (1f - Smooth(PelvisHigh - PelvisFade, PelvisHigh, y));
            }

            // The generated left thigh reaches 10 cm past the midline (and the right one 3 cm): raising one leg
            // dragged the other buttock and the belt. A leg only pulls skin on its own side; the pelvis keeps the
            // rest, except between the thighs, where the skin goes to its own thigh.
            int[] thighs = { index("LeftUpLeg"), index("RightUpLeg") };
            if (thighs[0] < 0 || thighs[1] < 0) return;
            for (int v = 0; v < n; ++v)
            {
                if (zone[v] <= 0f) continue;
                var p = f.Rest[v];
                bool right = p.x > 0f;
                var across = chain[right ? -1 : 1];
                float moved = 0f;
                foreach (var i in across)
                {
                    float take = f.W[v, i] * zone[v];
                    f.W[v, i] -= take;
                    moved += take;
                }
                float between = (1f - Smooth(CrotchTop, CrotchTop + CrotchFade, p.y)) * (1f - Smooth(CrotchSide, CrotchSide + 0.02f, Mathf.Abs(p.x)));
                f.W[v, thighs[right ? 1 : 0]] += moved * between;
                f.W[v, hips] += moved * (1f - between);
            }

            // The right half deforms evenly (it never pulled the other side): the left half copies it, mirrored.
            // The two halves differ in topology, so each left vertex samples the closest point of the mirrored
            // right surface.
            var source = new List<int>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                var centre = (f.Rest[a] + f.Rest[b] + f.Rest[c]) / 3f;
                if (centre.x > -0.002f && centre.y > PelvisLow - 0.05f && centre.y < PelvisHigh + 0.05f &&
                    f.Arm[a] < 1e-4f && f.Arm[b] < 1e-4f && f.Arm[c] < 1e-4f)
                    source.Add(t);
            }
            var grid = new TriangleGrid(f.Rest, triangles, source, 0.02f);
            var copy = new List<(int v, float[] w)>();
            var scratch = new float[nb];
            for (int v = 0; v < n; ++v)
            {
                if (zone[v] <= 0f || f.Rest[v].x >= 0f) continue;
                var p = f.Rest[v];
                if (!grid.Closest(new Vector3(-p.x, p.y, p.z), out int tri, out var bary)) continue;
                var w = new float[nb];
                Sample(f, triangles, tri, bary, scratch);
                for (int i = 0; i < nb; ++i) w[f.Mirror[i]] += scratch[i];
                copy.Add((v, w));
            }
            foreach (var (v, w) in copy)
                for (int i = 0; i < nb; ++i) f.W[v, i] = Mathf.Lerp(f.W[v, i], w[i], zone[v]);

            // The crotch seam: both thighs pull the line equally, each taking over its own side within the seam, so
            // the stretch of a raised leg is shared and nothing beyond the seam follows the other leg. The seam
            // starts at the crotch; lower down the inner thighs are separate surfaces. Shared higher up, it dragged
            // the other buttock's side of the cleft by 34 mm: there the midline lets go of both thighs, and turns
            // with the swing they share instead (HeroSkirt's crotch), so a squat still carries it. The coat's
            // cloth stays with the pelvis: the skirt panels carry it.
            var cloth = new bool[surface.Count];
            if (paint != null)
                for (int v = 0; v < n; ++v)
                    if (paint[v] == Cloth) cloth[surface.Group[v]] = true;
            float apex = float.MaxValue;
            for (int v = 0; v < n; ++v)
                if (zone[v] > 0f && Mathf.Abs(f.Rest[v].x) < 0.004f && f.Rest[v].y < 1f) apex = Mathf.Min(apex, f.Rest[v].y);
            for (int v = 0; v < n; ++v)
            {
                var p = f.Rest[v];
                float side = Mathf.Abs(p.x);
                if (zone[v] <= 0f || side >= Mathf.Max(Seam, PinBack)) continue;
                float a = zone[v] * Smooth(apex - 0.005f, apex + 0.01f, p.y);
                if (a <= 0f) continue;
                int mine = thighs[p.x > 0f ? 1 : 0], other = thighs[p.x > 0f ? 0 : 1];
                float total = f.W[v, mine] + f.W[v, other];
                float sharedMine = side < Seam ? total * (0.5f + 0.5f * side / Seam) : f.W[v, mine];
                float sharedOther = side < Seam ? total - sharedMine : f.W[v, other];
                float pin = Mathf.Lerp(PinBack, PinFront, Smooth(-0.02f, 0.02f, p.z));
                float pinnedMine = side < pin ? total * side / pin : f.W[v, mine];
                float pinnedOther = side < pin ? 0f : f.W[v, other];
                float above = Smooth(SeamTop - SeamFade, SeamTop, p.y);
                float toMine = Mathf.Lerp(f.W[v, mine], Mathf.Lerp(sharedMine, pinnedMine, above), a);
                float toOther = Mathf.Lerp(f.W[v, other], Mathf.Lerp(sharedOther, pinnedOther, above), a);
                int keep = crotch >= 0 && paint != null && !cloth[surface.Group[v]] ? crotch : hips;
                f.W[v, keep] += f.W[v, mine] + f.W[v, other] - toMine - toOther;
                f.W[v, mine] = toMine;
                f.W[v, other] = toOther;
            }
        }

        private static void Sample(Field f, int[] triangles, int tri, Vector3 bary, float[] into)
        {
            System.Array.Clear(into, 0, into.Length);
            for (int k = 0; k < 3; ++k)
            {
                int v = triangles[tri + k];
                for (int i = 0; i < f.Bones; ++i) into[i] += f.W[v, i] * bary[k];
            }
        }

        // The coat skirt: from the hem lip up to the belt, outside the front opening (degrees around the pelvis,
        // 0 = front). The front panels turn into the back ones across the side.
        private const float OpenLow = 33f, OpenHigh = 43f, BackLow = 70f, BackHigh = 150f;
        // Coat cloth lies above CoatLow (the hem lip hangs at 0.83 to 0.88). The lining folded under the lip, up to
        // HemStart of surface from the cloth, rides with it (on the thigh, the front corner tore 2.1 times along the
        // lip when running). Further in, the trousers hand the skirt's share back to the thigh over HemBlend,
        // smoothed in HemRelax passes. Without the texture, the skirt is cut at the lip's height instead.
        private const float CoatLow = 0.80f, HemStart = 0.02f, HemBlend = 0.06f, HemLow = 0.835f, HemHigh = 0.855f;
        private const int HemRelax = 4;

        /// <summary>
        /// The generated skirt took up to two thirds of the thigh, so its hem walked with each thigh like a trouser
        /// leg. The thigh's share of the coat goes to panels hung from the pelvis at the hip, which the thigh only
        /// pushes where it swings into them (<see cref="HeroSkirt"/>). The trousers and the lining under the hem
        /// stay with the thigh: on the panels they stretched into a membrane between the hem and the raised knee.
        /// </summary>
        private static void Skirt(Field f, Surface surface, byte[] paint, int[] triangles, System.Func<string, int> index, int first, int crotch)
        {
            int n = f.Rest.Length, hips = index("Hips");
            var zone = new bool[n];
            var open = new float[n];
            var coat = new bool[n];
            var cloth = new bool[surface.Count];
            if (paint != null)
                for (int v = 0; v < n; ++v)
                    if (paint[v] == Cloth) cloth[surface.Group[v]] = true;
            var seed = new bool[surface.Count];
            var trousers = new bool[surface.Count];
            for (int v = 0; v < n; ++v)
            {
                var p = f.Rest[v];
                if (f.Arm[v] > 1e-4f || p.y > 1.06f || new Vector2(p.x, p.z).magnitude > 0.25f) continue;
                zone[v] = true;
                open[v] = Smooth(OpenLow, OpenHigh, Mathf.Atan2(Mathf.Abs(p.x), p.z) * Mathf.Rad2Deg);
                int g = surface.Group[v];
                coat[v] = cloth[g] && p.y > CoatLow;
                if (coat[v] && open[v] > 0f) seed[g] = true;
                if (!coat[v]) trousers[g] = true;
            }
            var below = paint != null ? surface.Distance(seed, trousers, (HemStart + HemBlend) * 1.5f) : null;
            var cover = new float[n];
            for (int v = 0; v < n; ++v)
                if (zone[v])
                    cover[v] = paint == null ? Smooth(HemLow, HemHigh, f.Rest[v].y)
                        : coat[v] ? 1f : 1f - Smooth(HemStart, HemStart + HemBlend, below[surface.Group[v]]);

            // The halves are painted and meshed differently, so the left takes the right's cover, mirrored, as it
            // takes its weights (see Pelvis): otherwise the two hems swing differently.
            var source = new List<int>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (zone[a] && zone[b] && zone[c] && f.Rest[a].x + f.Rest[b].x + f.Rest[c].x > -0.006f) source.Add(t);
            }
            var grid = new TriangleGrid(f.Rest, triangles, source, 0.02f);
            var mirrored = (float[])cover.Clone();
            for (int v = 0; v < n; ++v)
            {
                var p = f.Rest[v];
                if (!zone[v] || p.x >= 0f || !grid.Closest(new Vector3(-p.x, p.y, p.z), out int tri, out var bary)) continue;
                mirrored[v] = cover[triangles[tri]] * bary.x + cover[triangles[tri + 1]] * bary.y + cover[triangles[tri + 2]] * bary.z;
            }
            cover = mirrored;
            if (paint != null)
            {
                // A mirrored point lands on either of the layers that lie a millimetre apart under the hem lip, so
                // the trousers' cover is relaxed over the surface, the coat holding its own, and neighbours never
                // differ by a layer's jump.
                var shared = new float[surface.Count];
                var free = new bool[surface.Count];
                for (int v = 0; v < n; ++v)
                {
                    int g = surface.Group[v];
                    shared[g] = cover[v];
                    free[g] = zone[v] && !coat[v];
                }
                surface.Relax(shared, free, HemRelax);
                for (int v = 0; v < n; ++v)
                    if (zone[v] && !coat[v]) cover[v] = shared[surface.Group[v]];
            }

            for (int side = 0; side < 2; ++side)
            {
                int thigh = index(side == 0 ? "LeftUpLeg" : "RightUpLeg");
                if (thigh < 0) continue;
                int front = first + 2 * side, back = front + 1;
                float sign = side == 0 ? -1f : 1f;
                for (int v = 0; v < n; ++v)
                {
                    var p = f.Rest[v];
                    if (p.x * sign <= 0f || open[v] <= 0f) continue;
                    // Under the coat the crotch's share goes back to the pelvis, beside the cloth's own: the lining
                    // tore off the cloth along the back vent.
                    if (crotch >= 0)
                    {
                        float held = f.W[v, crotch] * cover[v] * open[v];
                        f.W[v, crotch] -= held;
                        f.W[v, hips] += held;
                    }
                    float take = f.W[v, thigh] * cover[v] * open[v];
                    if (take <= 0f) continue;
                    float behind = Smooth(BackLow, BackHigh, Mathf.Atan2(Mathf.Abs(p.x), p.z) * Mathf.Rad2Deg);
                    f.W[v, thigh] -= take;
                    f.W[v, front] += take * (1f - behind);
                    f.W[v, back] += take * behind;
                }
            }
        }

        // The stand-up collar: from its base on the shoulders (faded in over CollarRise) to its gold edge (faded out
        // over CollarEdge), within CollarReach of the neck, outside the front opening over the throat (degrees,
        // 0 = front).
        private const float CollarLow = 1.33f, CollarRise = 0.04f, CollarTop = 1.508f, CollarEdge = 0.014f, CollarReach = 0.16f;
        private const float CollarOpenLow = 28f, CollarOpenHigh = 48f;
        // The skin and trim beside the collar cloth hand over from the chest to the neck along this much surface,
        // reaching the neck's own blend before the head-owned points (searched up to HeadReach away). Over 2.5 cm
        // the turn of the head stretched 116 skin edges past 1.5 times; the wider band spreads it inside the collar.
        private const float CollarBlend = 0.05f, HeadReach = 0.2f;

        /// <summary>
        /// The collar's upper half followed the neck and the head (up to 0.93 of its weight): turning the head
        /// twisted the collar with it. The collar cloth rides the chest; the neck skin, inside and above it, keeps
        /// turning with the neck. Cloth and skin interleave there, so they are told apart by the texture colour,
        /// a whole welded point at a time: its copies along a UV seam sample different texels, and a seam whose
        /// copies took different blends tore open when the head turned.
        /// </summary>
        private static void Collar(Field f, Surface surface, byte[] paint, System.Func<string, int> index)
        {
            int head = index("Head"), neck = index("Neck"), chest = index("Spine2");
            if (head < 0 || neck < 0 || chest < 0 || paint == null) return;
            int n = f.Rest.Length;
            var cloth = new bool[surface.Count];
            for (int v = 0; v < n; ++v)
                if (paint[v] == Cloth) cloth[surface.Group[v]] = true;
            var around = new float[n];
            var seed = new bool[surface.Count];
            var beside = new bool[surface.Count];
            var owned = new bool[surface.Count];
            for (int v = 0; v < n; ++v)
            {
                var p = f.Rest[v];
                int g = surface.Group[v];
                float reach = new Vector2(p.x, p.z).magnitude;
                // The face and the hair (owned by the head) stay as the owner reviewed them.
                if (f.W[v, head] >= 0.5f)
                {
                    if (p.y > CollarLow && reach < HeadReach) owned[g] = true;
                    continue;
                }
                if (p.y < CollarLow || reach > CollarReach) continue;
                around[v] = Smooth(CollarOpenLow, CollarOpenHigh, Mathf.Atan2(Mathf.Abs(p.x), p.z) * Mathf.Rad2Deg)
                            * Smooth(CollarLow, CollarLow + CollarRise, p.y);
                if (around[v] <= 0f) continue;
                if (!cloth[g] || p.y > CollarTop + CollarEdge) beside[g] = true;
                else if (around[v] * (1f - Smooth(CollarTop, CollarTop + CollarEdge, p.y)) > 0.5f) seed[g] = true;
            }
            var fromCloth = surface.Distance(seed, beside, CollarBlend * 1.5f);
            var fromHead = surface.Distance(owned, beside, HeadReach);
            var share = new float[surface.Count];
            for (int v = 0; v < n; ++v)
            {
                if (around[v] <= 0f) continue;
                var p = f.Rest[v];
                int g = surface.Group[v];
                float k;
                if (cloth[g] && p.y <= CollarTop + CollarEdge) k = around[v] * (1f - Smooth(CollarTop, CollarTop + CollarEdge, p.y));
                else
                {
                    // Also fades out towards the head-owned points, so a narrow strip between the collar and the
                    // hair still spreads the turn over its whole width.
                    float toCloth = fromCloth[g], toHead = fromHead[g];
                    float ramp = float.IsInfinity(toHead) ? 1f : toHead / Mathf.Max(toHead + toCloth, 1e-6f);
                    k = around[v] * Mathf.Min(1f - Smooth(0f, CollarBlend, toCloth), ramp);
                }
                share[g] = Mathf.Max(share[g], k);
            }
            for (int v = 0; v < n; ++v)
            {
                float k = share[surface.Group[v]];
                if (k <= 0f) continue;
                float moved = (f.W[v, head] + f.W[v, neck]) * k;
                f.W[v, head] *= 1f - k;
                f.W[v, neck] *= 1f - k;
                f.W[v, chest] += moved;
            }
        }

        /// <summary>
        /// The copies of a point along a UV seam keep one blend: a rule that reads the texture could split them,
        /// and the seam opened as soon as their bones moved apart.
        /// </summary>
        private static void Weld(Field f, Surface surface)
        {
            int n = f.Rest.Length, nb = f.Bones;
            var first = new int[surface.Count];
            var next = new int[n];
            for (int g = 0; g < surface.Count; ++g) first[g] = -1;
            for (int v = n - 1; v >= 0; --v)
            {
                int g = surface.Group[v];
                next[v] = first[g];
                first[g] = v;
            }
            var sum = new float[nb];
            for (int g = 0; g < surface.Count; ++g)
            {
                int a = first[g];
                if (a < 0 || next[a] < 0) continue;
                bool split = false;
                for (int u = next[a]; u >= 0 && !split; u = next[u])
                    for (int i = 0; i < nb && !split; ++i)
                        split = Mathf.Abs(f.W[u, i] - f.W[a, i]) > 1e-5f;
                if (!split) continue;
                System.Array.Clear(sum, 0, nb);
                int count = 0;
                for (int u = a; u >= 0; u = next[u], ++count)
                    for (int i = 0; i < nb; ++i) sum[i] += f.W[u, i];
                for (int u = a; u >= 0; u = next[u])
                    for (int i = 0; i < nb; ++i) f.W[u, i] = sum[i] / count;
            }
        }

        // Painted classes of the body texture.
        private const byte Bare = 0, Cloth = 1;

        /// <summary>
        /// Which vertices are painted coat cloth (the teal coat and its gold trim); null without a graphics device.
        /// </summary>
        private static byte[] Paint(Mesh mesh)
        {
            var colours = Colours(mesh);
            if (colours == null) return null;
            var paint = new byte[colours.Length];
            for (int v = 0; v < paint.Length; ++v)
            {
                Color.RGBToHSV(colours[v], out float hue, out float saturation, out float value);
                hue *= 360f;
                bool teal = hue > 165f && hue < 215f && saturation > 0.25f;
                // The gold trim is yellower and more saturated than the light orange skin (8 to 25 degrees). Its
                // shaded underside on the hem lip is darker; the compressed texture puts some of it near 0.5.
                bool gold = hue > 28f && hue < 60f && saturation > 0.4f && value > 0.45f;
                paint[v] = teal || gold ? Cloth : Bare;
            }
            return paint;
        }

        /// <summary>
        /// The body texture's colour under each vertex. The imported texture is not readable on the CPU, so it is
        /// read back through the GPU (null without a graphics device).
        /// </summary>
        internal static Color32[] Colours(Mesh mesh)
        {
            var texture = Resources.Load<Texture2D>("Models/Skinned/heroi_meshy_cor");
            if (texture == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            // At the imported size: a smaller copy blends the trim into the skin along their border.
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
            var colours = new Color32[mesh.vertexCount];
            for (int v = 0; v < uv.Length && v < colours.Length; ++v)
            {
                int x = Mathf.Clamp((int)(Mathf.Repeat(uv[v].x, 1f) * width), 0, width - 1);
                int y = Mathf.Clamp((int)(Mathf.Repeat(uv[v].y, 1f) * height), 0, height - 1);
                colours[v] = texels[y * width + x];
            }
            return colours;
        }

        /// <summary>The mesh as one surface: the copies of a point split along UV seams welded back together.</summary>
        private sealed class Surface
        {
            public readonly int[] Group;
            public readonly int Count;
            private readonly int[] _start, _to;
            private readonly float[] _length;

            public Surface(Vector3[] source, Vector3[] rest, int[] triangles)
            {
                int n = source.Length;
                Group = new int[n];
                var points = new Dictionary<Vector3, int>(n);
                for (int v = 0; v < n; ++v)
                {
                    if (!points.TryGetValue(source[v], out int g)) points[source[v]] = g = Count++;
                    Group[v] = g;
                }
                _start = new int[Count + 1];
                for (int t = 0; t < triangles.Length; ++t)
                {
                    int a = Group[triangles[t]], b = Group[triangles[t - t % 3 + (t + 1) % 3]];
                    if (a == b) continue;
                    _start[a + 1]++;
                    _start[b + 1]++;
                }
                for (int g = 0; g < Count; ++g) _start[g + 1] += _start[g];
                _to = new int[_start[Count]];
                _length = new float[_start[Count]];
                var fill = (int[])_start.Clone();
                for (int t = 0; t < triangles.Length; ++t)
                {
                    int i = triangles[t], j = triangles[t - t % 3 + (t + 1) % 3];
                    int a = Group[i], b = Group[j];
                    if (a == b) continue;
                    float length = (rest[i] - rest[j]).magnitude;
                    _to[fill[a]] = b;
                    _length[fill[a]++] = length;
                    _to[fill[b]] = a;
                    _length[fill[b]++] = length;
                }
            }

            /// <summary>
            /// Distance along the surface from the seed points, through the allowed ones, up to a limit (infinity
            /// beyond it or where unreachable).
            /// </summary>
            public float[] Distance(bool[] seed, bool[] allowed, float limit)
            {
                var distance = new float[Count];
                var open = new SortedSet<(float, int)>();
                for (int g = 0; g < Count; ++g)
                {
                    distance[g] = seed[g] ? 0f : float.PositiveInfinity;
                    if (seed[g]) open.Add((0f, g));
                }
                while (open.Count > 0)
                {
                    var (d, g) = open.Min;
                    open.Remove(open.Min);
                    for (int e = _start[g]; e < _start[g + 1]; ++e)
                    {
                        int b = _to[e];
                        float to = d + _length[e];
                        if (!allowed[b] || to > limit || to >= distance[b]) continue;
                        if (!float.IsInfinity(distance[b])) open.Remove((distance[b], b));
                        distance[b] = to;
                        open.Add((to, b));
                    }
                }
                return distance;
            }

            /// <summary>Moves each free point's value halfway to its neighbours' mean, a few times over.</summary>
            public void Relax(float[] value, bool[] free, int iterations)
            {
                var next = new float[Count];
                for (int k = 0; k < iterations; ++k)
                {
                    for (int g = 0; g < Count; ++g)
                    {
                        next[g] = value[g];
                        int degree = _start[g + 1] - _start[g];
                        if (!free[g] || degree == 0) continue;
                        float sum = 0f;
                        for (int e = _start[g]; e < _start[g + 1]; ++e) sum += value[_to[e]];
                        next[g] = 0.5f * (value[g] + sum / degree);
                    }
                    System.Array.Copy(next, value, Count);
                }
            }
        }

        // Half width of the band where the boot bends at the ball of the foot.
        private const float ToeBand = 0.022f;

        /// <summary>
        /// The generated toe weight faded in from 8 cm behind the toe joint, so a toe bend arched the whole front of
        /// the boot. The sole and the vamp hand over from the foot to the toes in a short band centred on the joint.
        /// </summary>
        private static void Forefoot(Field f, Transform root, Dictionary<string, Transform> bones, System.Func<string, int> index)
        {
            foreach (var side in new[] { "Left", "Right" })
            {
                int foot = index(side + "Foot"), toe = index(side + "ToeBase");
                var other = side == "Left" ? "Right" : "Left";
                int otherFoot = index(other + "Foot"), otherToe = index(other + "ToeBase");
                if (foot < 0 || toe < 0) continue;
                var ankle = root.InverseTransformPoint(bones[side + "Foot"].position);
                var ball = root.InverseTransformPoint(bones[side + "ToeBase"].position);
                var along = ball - ankle;
                along.y = 0f;
                along.Normalize();
                for (int v = 0; v < f.Rest.Length; ++v)
                {
                    var p = f.Rest[v];
                    if (p.y > 0.16f) continue;
                    float total = f.W[v, foot] + f.W[v, toe];
                    // Each boot by the foot that owns it, wherever it stands (a narrow stance brings the inner
                    // edges of the soles near the midline).
                    float rival = (otherFoot >= 0 ? f.W[v, otherFoot] : 0f) + (otherToe >= 0 ? f.W[v, otherToe] : 0f);
                    if (total <= 0f || total < rival) continue;
                    float share = Smooth(-ToeBand, ToeBand, Vector3.Dot(p - ball, along));
                    f.W[v, toe] = total * share;
                    f.W[v, foot] = total * (1f - share);
                }
            }
        }

        /// <summary>Closest point on a set of triangles, through a uniform grid of their bounding boxes.</summary>
        private sealed class TriangleGrid
        {
            private readonly Vector3[] _p;
            private readonly int[] _t;
            private readonly float _cell;
            private readonly Dictionary<Vector3Int, List<int>> _cells = new();

            public TriangleGrid(Vector3[] points, int[] triangles, List<int> subset, float cell)
            {
                _p = points;
                _t = triangles;
                _cell = cell;
                foreach (var t in subset)
                {
                    var a = points[triangles[t]];
                    var b = points[triangles[t + 1]];
                    var c = points[triangles[t + 2]];
                    var lo = Key(Vector3.Min(a, Vector3.Min(b, c)));
                    var hi = Key(Vector3.Max(a, Vector3.Max(b, c)));
                    for (int x = lo.x; x <= hi.x; ++x)
                        for (int y = lo.y; y <= hi.y; ++y)
                            for (int z = lo.z; z <= hi.z; ++z)
                            {
                                var k = new Vector3Int(x, y, z);
                                if (!_cells.TryGetValue(k, out var list)) _cells[k] = list = new List<int>();
                                list.Add(t);
                            }
                }
            }

            private Vector3Int Key(Vector3 p) =>
                new(Mathf.FloorToInt(p.x / _cell), Mathf.FloorToInt(p.y / _cell), Mathf.FloorToInt(p.z / _cell));

            public bool Closest(Vector3 q, out int triangle, out Vector3 bary)
            {
                triangle = -1;
                bary = default;
                float best = float.MaxValue;
                var k = Key(q);
                for (int ring = 1; ring <= 3 && triangle < 0; ++ring)
                    for (int x = -ring; x <= ring; ++x)
                        for (int y = -ring; y <= ring; ++y)
                            for (int z = -ring; z <= ring; ++z)
                            {
                                if (!_cells.TryGetValue(new Vector3Int(k.x + x, k.y + y, k.z + z), out var list)) continue;
                                foreach (var t in list)
                                {
                                    var b = ClosestOnTriangle(q, _p[_t[t]], _p[_t[t + 1]], _p[_t[t + 2]]);
                                    var at = _p[_t[t]] * b.x + _p[_t[t + 1]] * b.y + _p[_t[t + 2]] * b.z;
                                    float d = (q - at).sqrMagnitude;
                                    if (d < best)
                                    {
                                        best = d;
                                        triangle = t;
                                        bary = b;
                                    }
                                }
                            }
                return triangle >= 0;
            }

            // Barycentric coordinates of the closest point (Ericson, Real-Time Collision Detection 5.1.5).
            private static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 ab = b - a, ac = c - a, ap = p - a;
                float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
                if (d1 <= 0f && d2 <= 0f) return new Vector3(1f, 0f, 0f);
                Vector3 bp = p - b;
                float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
                if (d3 >= 0f && d4 <= d3) return new Vector3(0f, 1f, 0f);
                float vc = d1 * d4 - d3 * d2;
                if (vc <= 0f && d1 >= 0f && d3 <= 0f)
                {
                    float t = d1 / (d1 - d3);
                    return new Vector3(1f - t, t, 0f);
                }
                Vector3 cp = p - c;
                float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
                if (d6 >= 0f && d5 <= d6) return new Vector3(0f, 0f, 1f);
                float vb = d5 * d2 - d1 * d6;
                if (vb <= 0f && d2 >= 0f && d6 <= 0f)
                {
                    float t = d2 / (d2 - d6);
                    return new Vector3(1f - t, 0f, t);
                }
                float va = d3 * d6 - d5 * d4;
                if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
                {
                    float t = (d4 - d3) / ((d4 - d3) + (d5 - d6));
                    return new Vector3(0f, 1f - t, t);
                }
                float den = 1f / (va + vb + vc);
                float v = vb * den, w = vc * den;
                return new Vector3(1f - v - w, v, w);
            }
        }
    }
}
