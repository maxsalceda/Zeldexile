using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Where the cloth over the trunk is in this pose, for long hair to lie on. A shirt follows several bones at once, and its
    /// corrective shapes move it by centimetres when the arms go up: no capsule on a bone stays under it. A few spots of the
    /// real mesh are worked out as the graphics card will, bones and shapes, and each has a ball right under it ("panos" in the
    /// rig's json, chosen by Tools/Anahi/a55_panos.py over some two hundred poses taken from the game).
    /// </summary>
    internal sealed class HairCloth
    {
        /// <summary>The piece it is read from, worn or not: whatever goes over it adds its own thickness (KayaRig.CoatBulk).</summary>
        internal const string Shirt = "camisa_de_linho";

        private SkinnedMeshRenderer _skin;
        private Transform[] _bones;
        private Matrix4x4[] _binds, _now;
        /// <summary>Of each spot: where it is and which way it faces in the mesh, up to four bones with their share, and the ball.</summary>
        private Vector3[] _spot, _faces, _at, _out;
        private int[] _bone;
        private float[] _share, _radius;
        /// <summary>Of each corrective shape that moves some spot: its number in the mesh, and how far each one goes.</summary>
        private int[] _shapes;
        private Vector3[][] _moves;

        internal int Count => _spot.Length;
        internal float Radius(int i) => _radius[i];
        internal Vector3 Outward(int i) => _out[i];
        /// <summary>Middle of the ball, in the world, for a hero of this size.</summary>
        internal Vector3 Middle(int i, float size) => _at[i] - _out[i] * (_radius[i] * size);

        /// <summary>Finds the spots in the mesh, with the skeleton at its bind pose; null when there is nothing to follow.</summary>
        internal static HairCloth Sew(SkinnedMeshRenderer skin, HairClothData[] spots)
        {
            if (spots == null || spots.Length == 0) return null;
            if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable)
            {
                Debug.LogError("Cabelo: falta a malha " + Shirt + ", que as mechas seguem.");
                return null;
            }

            var mesh = skin.sharedMesh;
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            var weights = mesh.boneWeights;
            var binds = mesh.bindposes;
            var bones = skin.bones;
            var body = skin.GetComponentInParent<KayaRig>().transform;
            // Any bone tells where the mesh stands at the bind pose: they all agree.
            var stands = body.worldToLocalMatrix * bones[weights[0].boneIndex0].localToWorldMatrix * binds[weights[0].boneIndex0];
            var cloth = new HairCloth { _skin = skin };
            var count = spots.Length;
            var chosen = new int[count];
            var nearest = new float[count];
            for (var s = 0; s < count; s++) nearest[s] = float.MaxValue;
            for (var v = 0; v < vertices.Length; v++)
            {
                var p = stands.MultiplyPoint3x4(vertices[v]);
                for (var s = 0; s < count; s++)
                {
                    float x = p.x - spots[s].v[0], y = p.y - spots[s].v[1], z = p.z - spots[s].v[2];
                    var d = x * x + y * y + z * z;
                    if (d < nearest[s]) (nearest[s], chosen[s]) = (d, v);
                }
            }

            cloth._spot = new Vector3[count];
            cloth._faces = new Vector3[count];
            cloth._at = new Vector3[count];
            cloth._out = new Vector3[count];
            cloth._radius = new float[count];
            cloth._bone = new int[count * 4];
            cloth._share = new float[count * 4];
            var used = new List<int>();
            int Used(int bone)
            {
                var at = used.IndexOf(bone);
                if (at >= 0) return at;
                used.Add(bone);
                return used.Count - 1;
            }

            for (var s = 0; s < count; s++)
            {
                if (nearest[s] > 0.01f * 0.01f) Debug.LogError($"Cabelo: a malha {Shirt} não tem o ponto {s} dos panos (o mais perto está a {Mathf.Sqrt(nearest[s]) * 1000f:F0} mm).");
                var v = chosen[s];
                var w = weights[v];
                cloth._spot[s] = vertices[v];
                cloth._faces[s] = normals[v];
                cloth._radius[s] = spots[s].raio;
                (int bone, float share)[] four = { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) };
                for (var k = 0; k < 4; k++)
                {
                    if (four[k].share <= 0f) continue;
                    cloth._bone[s * 4 + k] = Used(four[k].bone);
                    cloth._share[s * 4 + k] = four[k].share;
                }
            }

            cloth._bones = new Transform[used.Count];
            cloth._binds = new Matrix4x4[used.Count];
            cloth._now = new Matrix4x4[used.Count];
            for (var b = 0; b < used.Count; b++) (cloth._bones[b], cloth._binds[b]) = (bones[used[b]], binds[used[b]]);

            var shapes = new List<int>();
            var moves = new List<Vector3[]>();
            var steps = new Vector3[vertices.Length];
            for (var shape = 0; shape < mesh.blendShapeCount; shape++)
            {
                mesh.GetBlendShapeFrameVertices(shape, mesh.GetBlendShapeFrameCount(shape) - 1, steps, null, null);
                Vector3[] goes = null;
                for (var s = 0; s < count; s++)
                {
                    if (steps[chosen[s]].sqrMagnitude < 1e-8f) continue;
                    goes ??= new Vector3[count];
                    goes[s] = steps[chosen[s]];
                }

                if (goes == null) continue;
                shapes.Add(shape);
                moves.Add(goes);
            }

            cloth._shapes = shapes.ToArray();
            cloth._moves = moves.ToArray();
            return cloth;
        }

        /// <summary>Works out where the spots are now, after the skeleton and its correctives (KayaRig) are done.</summary>
        internal void Follow()
        {
            for (var b = 0; b < _bones.Length; b++) _now[b] = _bones[b].localToWorldMatrix * _binds[b];
            for (var s = 0; s < _spot.Length; s++) _at[s] = _spot[s];
            for (var m = 0; m < _shapes.Length; m++)
            {
                var weight = _skin.GetBlendShapeWeight(_shapes[m]) * 0.01f;
                if (weight < 1e-3f && weight > -1e-3f) continue;
                var goes = _moves[m];
                for (var s = 0; s < goes.Length; s++) _at[s] += goes[s] * weight;
            }

            for (var s = 0; s < _spot.Length; s++)
            {
                Vector3 at = Vector3.zero, faces = Vector3.zero;
                for (var k = s * 4; k < s * 4 + 4; k++)
                {
                    var share = _share[k];
                    if (share <= 0f) continue;
                    ref var now = ref _now[_bone[k]];
                    at += now.MultiplyPoint3x4(_at[s]) * share;
                    faces += now.MultiplyVector(_faces[s]) * share;
                }

                _at[s] = at;
                _out[s] = faces.normalized;
            }
        }
    }
}
