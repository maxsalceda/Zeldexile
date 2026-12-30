using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>The modelled stones of the valley, "pedra_0" on (order of StoneGroups.Stones) and "pedra_0_lod" for the far version.
    /// Models and painting: Art/Pedras through Tools/Pedras/refaz.sh.</summary>
    internal static class HewnStone
    {
        private const string File = "Models/Nature/pedras";
        private static Dictionary<string, Mesh> _meshes;

        internal static Mesh ForModel(string name)
        {
            if (!name.StartsWith("pedra_", StringComparison.Ordinal)) return null;
            if (_meshes == null || _meshes.Count > 0 && !_meshes.ContainsKey(name)) Read();
            return _meshes.TryGetValue(name, out var mesh) ? mesh : null;
        }

        private static void Read()
        {
            _meshes = new Dictionary<string, Mesh>();
            var file = Resources.Load<TextAsset>(File);
            if (file == null)
            {
                Debug.LogError("Faltam as pedras do vale (Tools/Pedras/refaz.sh).");
                return;
            }

            var b = file.bytes;
            var at = 0;
            int Whole() { var v = BitConverter.ToInt32(b, at); at += 4; return v; }
            float[] Numbers(int n) { var a = new float[n]; Buffer.BlockCopy(b, at, a, 0, n * 4); at += n * 4; return a; }
            var count = Whole();
            for (var k = 0; k < count; k++)
            {
                var letters = Whole();
                var called = Encoding.ASCII.GetString(b, at, letters);
                at += letters + 4;
                if (k < StoneGroups.Stones.Length && StoneGroups.Stones[k].Name != called) Debug.LogError($"Pedra {k}: o arquivo traz '{called}', o jogo espera '{StoneGroups.Stones[k].Name}'.");
                _meshes["pedra_" + k] = Shape(called);
                _meshes["pedra_" + k + "_lod"] = Shape(called + " longe");
            }

            Mesh Shape(string called)
            {
                int points = Whole(), triangles = Whole();
                float[] p = Numbers(points * 3), n = Numbers(points * 3), t = Numbers(points * 2);
                var order = new int[triangles * 3];
                Buffer.BlockCopy(b, at, order, 0, order.Length * 4);
                at += order.Length * 4;
                var vertices = new Vector3[points];
                var normals = new Vector3[points];
                var uv = new Vector2[points];
                var colors = new Color32[points];
                for (var i = 0; i < points; i++)
                {
                    vertices[i] = new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]);
                    normals[i] = new Vector3(n[i * 3], n[i * 3 + 1], n[i * 3 + 2]);
                    uv[i] = new Vector2(t[i * 2], t[i * 2 + 1]);
                    colors[i] = new Color32(121, 121, 121, 0);
                }

                var mesh = new Mesh { name = "Pedra " + called, vertices = vertices, normals = normals, uv = uv, colors32 = colors, triangles = order };
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false); // stays readable: it is its own collider
                return mesh;
            }
        }
    }
}
