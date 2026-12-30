using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>A thing modelled and painted outside the game and kept in Resources/Models/Props as raw points: the chest of the
    /// hero, the drum of Jorge. Each part is int points, int triangles, places, normals, uv and triangles.</summary>
    internal static class PaintedModel
    {
        /// <summary>The file and the paint of a model, or false and an error that says how to make it again.</summary>
        internal static bool Load(string model, string remake, out TextAsset file, out Texture2D paint)
        {
            file = Resources.Load<TextAsset>("Models/Props/" + model);
            paint = Resources.Load<Texture2D>("Models/Props/" + model + "_cor");
            if (file != null && paint != null) return true;
            Debug.LogError($"Falta o modelo {model} ({remake}).");
            return false;
        }

        /// <summary>One part of the file, from the byte at on, as a mesh whoever asks for it keeps.</summary>
        internal static Mesh Shape(string name, byte[] data, ref int at)
        {
            int points = BitConverter.ToInt32(data, at), faces = BitConverter.ToInt32(data, at + 4), k = at + 8;
            float Next()
            {
                k += 4;
                return BitConverter.ToSingle(data, k - 4);
            }
            var place = new Vector3[points];
            var normals = new Vector3[points];
            var uv = new Vector2[points];
            var triangles = new int[faces * 3];
            for (var i = 0; i < points; i++) place[i] = new Vector3(Next(), Next(), Next());
            for (var i = 0; i < points; i++) normals[i] = new Vector3(Next(), Next(), Next());
            for (var i = 0; i < points; i++) uv[i] = new Vector2(Next(), Next());
            Buffer.BlockCopy(data, k, triangles, 0, faces * 12);
            at = k + faces * 12;
            var mesh = new Mesh { name = name };
            // The default index counts to 65535: a model with more points came out as a tangle of wrong faces.
            if (points > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = place;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>One part of the file, from the byte at on, as an object under parent. hollow: 1 darkens the inside of an open box.</summary>
        internal static MeshRenderer Part(string name, Transform parent, byte[] data, ref int at, Texture2D paint, float hollow = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(go, Shape(name, data, ref at));
            var view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = RegionAssets.Own(go, new Material(Shader.Find("Zeldexile/PaintedProp")) { name = name, mainTexture = paint });
            view.sharedMaterial.SetFloat("_Hollow", hollow);
            return view;
        }
    }
}
