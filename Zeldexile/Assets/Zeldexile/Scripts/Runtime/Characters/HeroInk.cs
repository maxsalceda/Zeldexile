using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Bakes the push direction of the hero's contour hull into the mesh tangents. The imported normals split at hard
    /// edges and UV seams, so a hull pushed along them tears open at the hem, the cuffs, the lapels and the boots; here
    /// every copy of a position gets one angle-weighted normal of the welded surface. The skin deforms tangents like
    /// normals, so the direction follows the pose, and the surface shading (which never reads tangents) is untouched.
    /// tangent.w carries the line weight: 1 on the body, thinner on the hand and the fingers, where a full line would
    /// fill the gaps between them.
    /// </summary>
    internal static class HeroInk
    {
        private const float HandWeight = 0.8f, FingerWeight = 0.55f;

        internal static void Bake(SkinnedMeshRenderer skin)
        {
            var mesh = skin != null ? skin.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return;
            var points = mesh.vertices;
            var normals = mesh.normals;
            var count = points.Length;
            if (count == 0 || normals.Length != count) return;
            var rest = new List<Vector3>(count);
            mesh.GetUVs(2, rest);

            // Weld by rest position (mm, see HeroLocks) when present: copies of a vertex share it exactly.
            var weld = new int[count];
            var ids = new Dictionary<long, int>(count);
            for (var i = 0; i < count; i++)
            {
                var p = rest.Count == count ? rest[i] * 20f : points[i] * 20000f;
                long key = ((long)(Mathf.RoundToInt(p.x) + (1 << 20)) << 42)
                    | ((long)(Mathf.RoundToInt(p.y) + (1 << 20)) << 21)
                    | (long)(Mathf.RoundToInt(p.z) + (1 << 20));
                if (!ids.TryGetValue(key, out var id)) ids.Add(key, id = ids.Count);
                weld[i] = id;
            }

            // The imported mesh is 0.0164 units tall: Vector3.Normalize would zero its face normals, so work at 1000 units.
            var unit = 1000f / Mathf.Max(1e-6f, mesh.bounds.size.y);
            var sum = new Vector3[ids.Count];
            var triangles = mesh.triangles;
            for (var t = 0; t + 2 < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                Vector3 ab = (points[b] - points[a]) * unit, ac = (points[c] - points[a]) * unit;
                var bc = (points[c] - points[b]) * unit;
                var face = Vector3.Cross(ab, ac);
                var area = face.magnitude;
                if (area < 1e-8f) continue;
                face /= area;
                // Trust the imported shading side when a face is wound the other way.
                if (Vector3.Dot(face, normals[a] + normals[b] + normals[c]) < 0f) face = -face;
                sum[weld[a]] += face * Vector3.Angle(ab, ac);
                sum[weld[b]] += face * Vector3.Angle(-ab, bc);
                sum[weld[c]] += face * Vector3.Angle(ac, bc);
            }

            var weights = mesh.boneWeights;
            var bones = skin.bones;
            var part = new float[bones.Length];
            for (var j = 0; j < bones.Length; j++)
            {
                var name = bones[j] != null ? bones[j].name : "";
                var finger = false;
                foreach (var digit in SkinnedHero.Fingers) finger |= name.Contains("Hand" + digit);
                part[j] = finger ? FingerWeight : name.EndsWith("Hand") ? HandWeight : 1f;
            }

            var tangents = new Vector4[count];
            for (var i = 0; i < count; i++)
            {
                var n = sum[weld[i]];
                // Two sheets back to back cancel out: keep the vertex's own side there.
                n = n.sqrMagnitude > 1e-6f ? n.normalized : normals[i].normalized;
                var line = 1f;
                if (weights.Length == count)
                {
                    var w = weights[i];
                    float Part(int bone) => bone >= 0 && bone < part.Length ? part[bone] : 1f;
                    line = Part(w.boneIndex0) * w.weight0 + Part(w.boneIndex1) * w.weight1
                        + Part(w.boneIndex2) * w.weight2 + Part(w.boneIndex3) * w.weight3;
                    line /= Mathf.Max(1e-4f, w.weight0 + w.weight1 + w.weight2 + w.weight3);
                }
                tangents[i] = new Vector4(n.x, n.y, n.z, line);
            }
            mesh.tangents = tangents;
        }
    }
}
