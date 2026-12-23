using System;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>The body of the Andirá-lume, made by Tools/Andira/andira.py: one mesh for near and one for far, and its material.</summary>
    internal static class AndiraMesh
    {
        internal static Mesh Near { get; private set; }
        internal static Mesh Far { get; private set; }
        internal static Material Skin { get; private set; }

        internal static bool Load()
        {
            if (Near != null && Skin != null) return true;
            var data = Resources.Load<TextAsset>("World/Andira/andira");
            var shader = Shader.Find("Zeldexile/Andira");
            if (shader == null) shader = Resources.Load<Shader>("Shaders/Andira");
            if (data == null || shader == null)
            {
                Debug.LogError("Andirá: falta o modelo (python Tools/Andira/andira.py) ou o shader.");
                return false;
            }

            var bytes = data.bytes;
            var at = 0;
            Near = Read(bytes, ref at, "Andirá");
            Far = Read(bytes, ref at, "Andirá ao longe");
            // The instanced variants are only in the build through the saved material.
            var saved = Resources.Load<Material>("Materials/Andira");
            Skin = saved != null ? new Material(saved) : new Material(shader);
            Skin.enableInstancing = true;
            Resources.UnloadAsset(data);
            return true;
        }

        private static Mesh Read(byte[] b, ref int at, string name)
        {
            int points = BitConverter.ToInt32(b, at), corners = BitConverter.ToInt32(b, at + 4);
            at += 8;
            Vector3[] p = new Vector3[points], n = new Vector3[points];
            var c = new Color[points];
            Vector2[] uv = new Vector2[points], part = new Vector2[points];
            var f = new float[14];
            for (var i = 0; i < points; i++, at += 56)
            {
                Buffer.BlockCopy(b, at, f, 0, 56);
                p[i] = new Vector3(f[0], f[1], f[2]);
                n[i] = new Vector3(f[3], f[4], f[5]);
                c[i] = new Color(f[6], f[7], f[8], f[9]);
                uv[i] = new Vector2(f[10], f[11]);
                part[i] = new Vector2(f[12], f[13]);
            }

            var t = new ushort[corners];
            Buffer.BlockCopy(b, at, t, 0, corners * 2);
            at += corners * 2;
            var mesh = new Mesh { name = name, vertices = p, normals = n, colors = c, uv = uv, uv2 = part };
            mesh.SetTriangles(t, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1.1f);
            return mesh;
        }
    }
}
