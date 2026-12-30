using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The atabaque in the forge of Jorge: a tall drum of staves, its skin drawn by ropes and wedges. It only stands
    /// there. The model is Art/Atabaque/atabaque.glb through Tools/Atabaque/refaz.sh.</summary>
    internal static class AtabaqueDrum
    {
        internal const float Tall = 1.12f;

        internal static GameObject Stand(Transform parent, Vector3 at, float yaw)
        {
            if (!PaintedModel.Load("atabaque", "Tools/Atabaque/refaz.sh", out var file, out var paint)) return null;

            var go = new GameObject("Atabaque do Jorge");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var from = 0;
            var view = PaintedModel.Part("Corpo do atabaque", go.transform, file.bytes, ref from, paint);
            Resources.UnloadAsset(file);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.012f, new Renderer[] { view }) });
            lod.RecalculateBounds();

            // Round, so whoever goes to the rack slides by between it and the tub.
            var solid = go.AddComponent<CapsuleCollider>();
            solid.center = new Vector3(0f, Tall * 0.5f, 0f);
            solid.radius = 0.22f;
            solid.height = Tall;
            go.AddComponent<NoHolds>();
            return go;
        }
    }
}
