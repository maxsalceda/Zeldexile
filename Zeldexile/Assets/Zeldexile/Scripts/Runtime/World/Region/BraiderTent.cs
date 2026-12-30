using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The tent of Chiquinha: canvas in stripes of mustard and teal over poles, with ribbons and a great comb over its
    /// open side. The model is Art/Chiquinha/tenda.glb through Tools/Chiquinha/refaz.sh; what is in it, and what stops a body,
    /// is CampCraft.BraiderGoods.</summary>
    internal static class BraiderTent
    {
        internal static GameObject Stand(Transform parent, Vector3 at, float yaw)
        {
            if (!PaintedModel.Load("tenda_trancadeira", "Tools/Chiquinha/refaz.sh", out var file, out var paint)) return null;

            var go = new GameObject("Tenda da Chiquinha");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var from = 0;
            var data = file.bytes;
            var near = PaintedModel.Part("Tenda", go.transform, data, ref from, paint);
            var far = PaintedModel.Part("Tenda de longe", go.transform, data, ref from, paint);
            Resources.UnloadAsset(file);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.16f, new Renderer[] { near }), new LOD(0.008f, new Renderer[] { far }) });
            lod.RecalculateBounds();
            return go;
        }
    }
}
