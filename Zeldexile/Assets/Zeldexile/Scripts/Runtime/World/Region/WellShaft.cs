using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Region
{
    /// <summary>What one sees looking into a well. A lid below its mouth draws the shaft that goes on under the ground: courses
    /// of stone that lose the light as they go down and still water at the bottom (WellShaft.shader). The ground stays whole,
    /// so nothing falls in.</summary>
    internal static class WellShaft
    {
        /// <summary>Height of the lid in the axes of the sculpture: under the brim (0.80) and the hanging bucket.</summary>
        private const float Lid = 0.40f;
        /// <summary>Radius of the lid; its edge is inside the stones, which are clear up to 0.50.</summary>
        private const float Reach = 0.56f;
        private static Mesh _lid;

        internal static Renderer Open(Transform well)
        {
            var go = new GameObject("Fundo do poço");
            go.transform.SetParent(well, false);
            go.transform.localPosition = Vector3.up * Lid;
            go.AddComponent<MeshFilter>().sharedMesh = Disc();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = RegionAssets.Own(go, new Material(Shader.Find("Zeldexile/WellShaft")) { name = "Fundo do poço" });
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private static Mesh Disc()
        {
            if (_lid != null) return _lid;
            const int sides = 28;
            var points = new Vector3[sides + 1];
            var faces = new int[sides * 3];
            for (var i = 0; i < sides; i++)
            {
                var a = i * 2f * Mathf.PI / sides;
                points[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Reach;
                faces[i * 3 + 1] = (i + 1) % sides + 1;
                faces[i * 3 + 2] = i + 1;
            }

            _lid = new Mesh { name = "Boca do poço", vertices = points, triangles = faces, hideFlags = HideFlags.HideAndDontSave };
            _lid.RecalculateNormals();
            _lid.RecalculateBounds();
            return _lid;
        }
    }
}
