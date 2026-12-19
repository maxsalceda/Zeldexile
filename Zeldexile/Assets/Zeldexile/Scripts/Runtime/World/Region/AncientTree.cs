using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Plants the ancient tree: one mesh of wood shaped to the ground around it, with its solid twin, and the heads of
    /// foliage, all drawn by InstancedNature. It is never left out by distance: it only gets simpler, so it can be seen
    /// from every hill whose view reaches it.
    /// </summary>
    public static class AncientTree
    {
        /// <summary>Past this the parts are drawn in their simplest form, joined in one call per model.</summary>
        public const float FarFrom = 360f;
        /// <summary>Ground kept for the trunk and its roots (m).</summary>
        public const float Girth = 8f;

        /// <param name="foot">Where the trunk meets the ground.</param>
        /// <param name="facing">World direction the face in the bark looks at.</param>
        /// <param name="ground">World height of the soil at a world (x, z).</param>
        public static MeshCollider Plant(Transform parent, InstancedNature nature, Vector3 foot, Vector3 facing, Func<float, float, float> ground)
        {
            var angle = Mathf.Atan2(facing.z, facing.x);
            var steps = new Mesh[3];
            for (var i = 0; i < 3; i++)
                steps[i] = RegionAssets.Own(parent.gameObject, StylizedTree.ElderWood(i, angle, (x, z) => ground(foot.x + x, foot.z + z) - foot.y));

            var wood = nature.AddKind(new InstancedNature.Kind
            {
                Name = "arvore_ancia", Near = steps[0], Mid = steps[1], Far = steps[2], MidDistance = 85f, LodDistance = FarFrom,
                DrawDistance = float.MaxValue, Painted = true, Outline = false
            });
            nature.Add(wood, Matrix4x4.Translate(foot), 40f);

            var leaves = nature.PaintedWith("Textures/araucaria");
            var heads = new InstancedNature.Kind[StylizedTree.HeadVariants];
            for (var i = 0; i < heads.Length; i++)
            {
                var model = StylizedTree.Head + i;
                heads[i] = nature.AddKind(new InstancedNature.Kind
                {
                    Name = model, Close = NatureMeshes.Get(model + "_perto"), Near = NatureMeshes.Get(model), Mid = NatureMeshes.Get(model + "_meio"),
                    Far = NatureMeshes.Get(model + "_longe"), CloseDistance = 34f, MidDistance = 115f, LodDistance = FarFrom,
                    DrawDistance = float.MaxValue, Painted = true, Paint = leaves, Outline = false
                });
            }
            foreach (var head in StylizedTree.ElderHeads())
                nature.Add(heads[head.Variant], Matrix4x4.TRS(foot + head.Foot, Quaternion.Euler(0f, head.Yaw, 0f), Vector3.one * head.Scale), 6.5f * head.Scale);

            var solid = new GameObject("arvore_ancia").AddComponent<MeshCollider>();
            solid.transform.SetParent(parent, false);
            solid.transform.position = foot;
            solid.sharedMesh = steps[1];
            solid.gameObject.isStatic = true;
            return solid;
        }
    }
}
