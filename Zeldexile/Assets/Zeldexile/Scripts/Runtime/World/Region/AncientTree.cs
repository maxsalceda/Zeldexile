using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The ancient tree of the meadow: a modelled araucaria, 59 m tall under a parasol 81 m wide (Art/ArvoreAncia, made
    /// ready by Tools/Ancia/refaz.sh). Its roots are laid on the soil they stand on, and the same wood is its solid twin.
    /// InstancedNature draws it: it is never left out by distance, it only gets simpler, so it can be seen from every
    /// hill whose view reaches it.
    /// </summary>
    public static class AncientTree
    {
        /// <summary>Past this it is drawn in its simplest form.</summary>
        public const float FarFrom = 700f;
        /// <summary>Height of the tree and width of its crown (m).</summary>
        public const float Height = 59f, Spread = 81f;

        private const string File = "Models/Nature/ancia", SoilFile = "Models/Nature/ancia_solo";
        private const int Levels = 4;
        /// <summary>Width of the square of meadow whose colours the broken soil takes (m).</summary>
        private const float LawnSide = 52f;
        /// <summary>Where a gap between two roots opens, in the axes of the model (degrees from +x to +z): the path arrives there.</summary>
        private const float Gate = -40f;

        /// <summary>Distance from the trunk at which the longest root is under the soil (m).</summary>
        private const float Rooting = 22f;
        /// <summary>Three hollows between roots, closed all around and deeper than a jump: without hands on the bark whoever fell
        /// in would never leave. Each has an unseen lid that leans outwards, from its high end to its low end, in the axes of the
        /// model (m). Another model has other hollows: AncientTreeFlowTests finds them.</summary>
        private static readonly (Vector3 High, Vector3 Low, float Wide)[] Hollows =
        {
            (new Vector3(5f, 6f, -6.3f), new Vector3(7.9f, 4.62f, -8.15f), 2.7f),
            (new Vector3(-8.9f, 3f, 1.85f), new Vector3(-10.7f, 2.25f, 2f), 1.2f),
            (new Vector3(-12.3f, 2.05f, 0.4f), new Vector3(-14f, 1.35f, 0.95f), 1.2f)
        };

        /// <summary>A vertex as Tools/Ancia/an_junta.py writes it.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public Vector3 At;
            public uint Normal;
            public Color32 Color;
            public Vector3 Mark;
        }

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3)
        };

        /// <param name="foot">Where the trunk meets the ground.</param>
        /// <param name="facing">World direction from which people arrive.</param>
        /// <param name="ground">World height of the soil at a world (x, z).</param>
        public static MeshCollider Plant(Transform parent, InstancedNature nature, Vector3 foot, Vector3 facing, Func<float, float, float> ground)
        {
            var file = Resources.Load<TextAsset>(File);
            var paint = Resources.Load<Material>("Materials/ArvoreAncia");
            if (file == null || paint == null)
            {
                Debug.LogError("Falta a Árvore Anciã (Tools/Ancia/refaz.sh).");
                return null;
            }

            var turn = Turn(facing);
            var data = file.GetData<byte>();
            var at = 0;
            var wood = new Mesh[Levels];
            var crown = new Mesh[Levels];
            for (var i = 0; i < Levels; i++) wood[i] = Read(parent, data, ref at, "Árvore Anciã, madeira " + i, Rooted);
            for (var i = 0; i < Levels; i++) crown[i] = Read(parent, data, ref at, "Árvore Anciã, copa " + i, null);
            Resources.UnloadAsset(file);

            var bark = RegionAssets.Own(parent.gameObject, new Material(paint) { enableInstancing = true });
            bark.SetTexture("_MainTex", Resources.Load<Texture2D>("Textures/ancia_casca"));
            bark.SetTexture("_Relief", Resources.Load<Texture2D>("Textures/ancia_relevo"));
            bark.SetTexture("_BarkTex", Resources.Load<Texture2D>("Textures/casca"));
            var leaves = RegionAssets.Own(parent.gameObject, new Material(paint) { enableInstancing = true });
            leaves.EnableKeyword("ZX_CROWN");

            var stand = Matrix4x4.TRS(foot, turn, Vector3.one);
            nature.Add(Kind("arvore_ancia", wood, bark), stand, Spread * 0.52f);
            nature.Add(Kind("arvore_ancia_copa", crown, leaves), stand, Spread * 0.52f);

            var solid = new GameObject("arvore_ancia").AddComponent<MeshCollider>();
            solid.transform.SetParent(parent, false);
            solid.transform.SetPositionAndRotation(foot, turn);
            solid.sharedMesh = wood[0];
            solid.gameObject.isStatic = true;
            // Nobody climbs it or stands on it (owner's rule): he slides to the soil.
            Slippery.Mark(solid.gameObject, Rooting);
            foreach (var (high, low, wide) in Hollows) Cover(solid.transform, high, low, wide);
            return solid;

            InstancedNature.Kind Kind(string name, Mesh[] steps, Material own) => nature.AddKind(new InstancedNature.Kind
            {
                Name = name, Near = steps[0], Mid = steps[1], Far = steps[2], Horizon = steps[3], MidDistance = 95f, LodDistance = 300f,
                HorizonDistance = FarFrom, DrawDistance = float.MaxValue, Outline = false, Own = own
            });

            // The foot of the tree and its roots follow the soil and go a little into it; the trunk above stands as it was modelled.
            void Rooted(ref Point p)
            {
                var out_ = new Vector2(p.At.x, p.At.z).magnitude;
                var deep = 0.25f + 0.35f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 20f, out_));
                var hold = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(3f, 15f, p.At.y));
                var world = foot + turn * new Vector3(p.At.x, 0f, p.At.z);
                p.Mark.z = p.At.y - deep;
                if (hold > 0f) p.At.y += (ground(world.x, world.z) - foot.y - deep) * hold;
            }
        }

        /// <summary>A small plant that grew where the roots opened the ground. Look: 0 and 1 ferns, 2 honey mushrooms.</summary>
        public struct Sprout
        {
            public Vector3 At;
            public float Yaw, Size;
            public int Look;
        }

        /// <summary>
        /// The ground the roots push up (Tools/Ancia/an_solo.py). It is earth, never slabs: a soft bank against the wood,
        /// crumbs that rolled down it, the turf climbing over and fraying at its edge, rootlets, stones and tufts.
        /// Everything lies on the soil of the place, and the turf has the green of the meadow around it.
        /// </summary>
        /// <param name="lawn">Colour of the ground at a world (x, z).</param>
        /// <returns>What the hero steps on, or null if the file is missing.</returns>
        public static MeshCollider BreakGround(Transform parent, InstancedNature nature, Vector3 foot, Vector3 facing,
            Func<float, float, float> ground, Func<float, float, Color> lawn, List<Sprout> sprouts)
        {
            var file = Resources.Load<TextAsset>(SoilFile);
            var paint = Resources.Load<Material>("Materials/ArvoreAncia");
            if (file == null || paint == null)
            {
                Debug.LogError("Falta o solo da Árvore Anciã (Tools/Ancia/an_solo.py).");
                return null;
            }

            var turn = Turn(facing);
            var data = file.GetData<byte>();
            var at = 0;
            var near = Read(parent, data, ref at, "Solo da Árvore Anciã 0", Lay);
            var mid = Read(parent, data, ref at, "Solo da Árvore Anciã 1", Lay);
            var far = Read(parent, data, ref at, "Solo da Árvore Anciã 2", Lay);
            var step = Read(parent, data, ref at, "Solo da Árvore Anciã, colisor", Lay);
            var count = data.GetSubArray(at, 4).Reinterpret<int>(1)[0];
            var spots = data.GetSubArray(at + 4, count * 20).Reinterpret<float>(1);
            for (var i = 0; i < count; i++)
            {
                var p = foot + turn * new Vector3(spots[i * 5], 0f, spots[i * 5 + 1]);
                p.y = ground(p.x, p.z);
                sprouts.Add(new Sprout { At = p, Yaw = spots[i * 5 + 2], Size = spots[i * 5 + 3], Look = (int)spots[i * 5 + 4] });
            }
            Resources.UnloadAsset(file);

            var soil = RegionAssets.Own(parent.gameObject, new Material(paint) { enableInstancing = true });
            soil.EnableKeyword("ZX_SOIL");
            soil.SetFloat("_BandSoftness", 0.28f);
            soil.SetFloat("_LawnSide", LawnSide);
            soil.SetTexture("_LawnTex", Lawn());
            nature.Add(nature.AddKind(new InstancedNature.Kind
            {
                Name = "arvore_ancia_solo", Near = near, Mid = mid, Far = far, MidDistance = 40f, LodDistance = 85f, DrawDistance = 230f, Outline = false, Own = soil
            }), Matrix4x4.TRS(foot, turn, Vector3.one), 24f);

            var solid = new GameObject("arvore_ancia_solo").AddComponent<MeshCollider>();
            solid.transform.SetParent(parent, false);
            solid.transform.SetPositionAndRotation(foot, turn);
            solid.sharedMesh = step;
            solid.gameObject.isStatic = true;
            return solid;

            void Lay(ref Point p)
            {
                var world = foot + turn * new Vector3(p.At.x, 0f, p.At.z);
                p.At.y += ground(world.x, world.z) - foot.y;
            }

            // The colour of the meadow around the tree, in the axes of the model.
            Texture2D Lawn()
            {
                const int side = 64;
                var picture = RegionAssets.Own(parent.gameObject, new Texture2D(side, side, TextureFormat.RGBA32, false) { name = "Gramado da Árvore Anciã", wrapMode = TextureWrapMode.Clamp });
                var pixels = new Color[side * side];
                for (var j = 0; j < side; j++)
                for (var i = 0; i < side; i++)
                {
                    var world = foot + turn * new Vector3(((i + 0.5f) / side - 0.5f) * LawnSide, 0f, ((j + 0.5f) / side - 0.5f) * LawnSide);
                    pixels[j * side + i] = lawn(world.x, world.z);
                }
                picture.SetPixels(pixels);
                picture.Apply(false, true);
                return picture;
            }
        }

        private static void Cover(Transform tree, Vector3 high, Vector3 low, float wide)
        {
            const float thick = 0.4f;
            var lid = new GameObject("arvore_ancia_tampa").AddComponent<BoxCollider>();
            lid.transform.SetParent(tree, false);
            var along = Quaternion.LookRotation(low - high);
            lid.transform.localRotation = along;
            lid.transform.localPosition = (high + low) * 0.5f - along * Vector3.up * (thick * 0.5f);
            lid.size = new Vector3(wide, thick, (low - high).magnitude);
            lid.gameObject.isStatic = true;
        }

        private static Quaternion Turn(Vector3 facing) => Quaternion.Euler(0f, Gate - Mathf.Atan2(facing.z, facing.x) * Mathf.Rad2Deg, 0f);

        private delegate void Shape(ref Point p);

        private static Mesh Read(Transform parent, NativeArray<byte> data, ref int at, string name, Shape shape)
        {
            var counts = data.GetSubArray(at, 8).Reinterpret<int>(1);
            int points = counts[0], corners = counts[1] * 3, size = Marshal.SizeOf<Point>();
            at += 8;
            var v = data.GetSubArray(at, points * size).Reinterpret<Point>(1);
            at += points * size;
            var order = data.GetSubArray(at, corners * 4).Reinterpret<int>(1);
            at += corners * 4;

            var mesh = RegionAssets.Own(parent.gameObject, new Mesh { name = name });
            mesh.SetVertexBufferParams(points, Layout);
            if (shape == null) mesh.SetVertexBufferData(v, 0, 0, points);
            else
            {
                var shaped = v.ToArray();
                for (var i = 0; i < shaped.Length; i++) shape(ref shaped[i]);
                mesh.SetVertexBufferData(shaped, 0, 0, points);
            }
            mesh.SetIndexBufferParams(corners, IndexFormat.UInt32);
            mesh.SetIndexBufferData(order, 0, 0, corners);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, corners));
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
