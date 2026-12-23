using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The carved stones of the valley (Tools/Esculturas): a near and a far mesh each, with the shade of their
    /// hollows in the vertex colours. Resources/World/Esculturas/{name}.bytes, in metres, front towards +Z.</summary>
    internal static class Sculptures
    {
        private static readonly Dictionary<string, (Mesh near, Mesh far)> Cache = new Dictionary<string, (Mesh, Mesh)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => Cache.Clear();

        internal static (Mesh near, Mesh far) Get(string name)
        {
            if (Cache.TryGetValue(name, out var pair) && pair.near != null) return pair;
            var data = Resources.Load<TextAsset>("World/Esculturas/" + name);
            if (data == null)
            {
                Debug.LogError($"Exzel: falta a escultura '{name}' (Tools/Esculturas/tudo.sh).");
                return default;
            }

            var bytes = data.bytes;
            var at = 0;
            pair = (Read(bytes, ref at, name), Read(bytes, ref at, name + " ao longe"));
            Resources.UnloadAsset(data);
            return Cache[name] = pair;
        }

        private static Mesh Read(byte[] bytes, ref int at, string name)
        {
            int count = BitConverter.ToInt32(bytes, at), indices = BitConverter.ToInt32(bytes, at + 4);
            at += 8;
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var colours = new Color32[count];
            var triangles = new ushort[indices];
            for (var i = 0; i < count; i++, at += 12)
                vertices[i] = new Vector3(BitConverter.ToSingle(bytes, at), BitConverter.ToSingle(bytes, at + 4), BitConverter.ToSingle(bytes, at + 8));
            for (var i = 0; i < count; i++, at += 3)
                normals[i] = new Vector3((sbyte)bytes[at], (sbyte)bytes[at + 1], (sbyte)bytes[at + 2]).normalized;
            for (var i = 0; i < count; i++, at += 4)
                colours[i] = new Color32(bytes[at], bytes[at + 1], bytes[at + 2], bytes[at + 3]);
            Buffer.BlockCopy(bytes, at, triangles, 0, indices * 2);
            at += indices * 2;
            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, colors32 = colours };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Stands a sculpture and gives it the collision of its far mesh.</summary>
        internal static Transform Place(string name, Transform parent, Material stone, Vector3 position, Quaternion rotation, float scale = 1f)
        {
            var (near, far) = Get(name);
            if (near == null) return null;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);
            root.transform.localScale = Vector3.one * scale;
            root.AddComponent<MeshCollider>().sharedMesh = far;

            Renderer Look(string label, Mesh mesh)
            {
                var go = new GameObject(label);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = stone;
                return renderer;
            }

            var lod = root.AddComponent<LODGroup>();
            var whole = Look("De perto", near);
            var plain = Look("De longe", far);
            // The mouth of a well opens on a shaft; it belongs to both distances.
            var shaft = name == "poco" ? WellShaft.Open(root.transform) : null;
            lod.SetLODs(shaft == null
                ? new[] { new LOD(0.10f, new[] { whole }), new LOD(0.005f, new[] { plain }) }
                : new[] { new LOD(0.10f, new[] { whole, shaft }), new LOD(0.005f, new[] { plain, shaft }) });
            lod.RecalculateBounds();
            return root.transform;
        }
    }
}
