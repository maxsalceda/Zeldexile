using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    /// <summary>
    /// A person made on one of the two base bodies (Docs/Padroes/personagens-humanos.md): the body and the bare head of
    /// Tools/CorpoBase, on Anahí's 463 bones without her hair, and over them pieces of their own: the head with the person's
    /// face, hair, clothes, shoes, hats. <see cref="KayaRig"/> moves the twists, the half joints and the small muscles and hides
    /// the skin under the clothes, as it does for the heroes; here the pieces are chosen, coloured and told apart by distance.
    /// </summary>
    internal sealed class HumanBase
    {
        private const string Folder = "Models/Skinned/Moradores/";
        /// <summary>The tone the neutral skin and the plain cloth are painted in (CLARO in cb30_exporta.py): a colour over it comes out as asked.</summary>
        private const float Neutral = 0.86f;
        /// <summary>Share of the screen's height from which each level is drawn; the last one is where the body is not drawn at all.</summary>
        private static readonly float[] Shares = { 0.42f, 0.105f, 0.040f, 0.004f };

        internal readonly KayaRig Rig;
        internal readonly LODGroup Distances;
        internal readonly List<Renderer> Skins = new List<Renderer>();
        /// <summary>The head seen from close by: the person's own, or the bare one.</summary>
        internal readonly SkinnedMeshRenderer Head;

        private readonly List<Material> _made = new List<Material>();
        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();

        internal static HeroModel ModelOf(string body) => body == VillagerLook.Woman ? HeroModel.Woman : body == VillagerLook.Man ? HeroModel.Man : null;

        /// <param name="body">The model just made, in its bind pose, standing at the origin and facing +Z.</param>
        /// <param name="face">Draws the person's own head (Zeldexile/Villager); not used on the bare one.</param>
        internal HumanBase(GameObject body, VillagerLook look, string name, Material face)
        {
            var model = ModelOf(look.Body);
            var data = model != null ? KayaBody.Data(model) : null;
            if (data == null) { Debug.LogError(name + ": não há corpo base com o nome " + look.Body + "."); return; }
            Rig = body.AddComponent<KayaRig>();
            Rig.Bind(model, body.transform, data);
            if (Rig.SkeletonBones < data.ossos) Debug.LogError(name + ": o corpo base veio com " + Rig.SkeletonBones + " ossos em vez de " + data.ossos + ".");
            foreach (var piece in data.pecas)
                foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.name == piece.malha || skin.name.StartsWith(piece.malha + KayaRig.Level, System.StringComparison.Ordinal)) KayaBody.Paint(model, skin, piece);
            Rig.Dress(body.transform, data);

            foreach (var id in new[] { "corpo", KayaBody.Face }) Colour(id, look.Skin ?? new[] { 0.80f, 0.79f, 0.77f }, true);
            foreach (var id in new List<string>(Rig.Pieces))
                if (Rig.PlaceOf(id) is KayaRig.UnderTop or KayaRig.UnderBottom) Colour(id, look.Under ?? new[] { 0.62f, 0.60f, 0.56f }, true);

            foreach (var garment in look.Wears)
            {
                if (Rig.PlaceOf(garment.Piece) == null && !(garment.Set != null ? Rig.Hang(garment.Set) : Rig.HangBasic(garment.Piece))) continue;
                if (Rig.PlaceOf(garment.Piece) == null) { Debug.LogError(name + ": " + garment.Set + " não tem a peça " + garment.Piece + "."); continue; }
                // The feet of a person of the valley follow the clips flat: a high heel would stand in the ground.
                if (Rig.HeelOf(garment.Piece) > 0f) { Debug.LogError(name + ": " + garment.Piece + " tem salto alto, que só os heróis calçam."); continue; }
                Rig.Wear(garment.Piece, true);
                Colour(garment.Piece, garment.Dye, false);
            }

            var levels = new List<Renderer>[Shares.Length];
            for (var i = 0; i < levels.Length; i++) levels[i] = new List<Renderer>();
            Head = Rig.Renderer(KayaBody.Face);
            var own = look.Face != null ? OwnHead(body, look.Face, name, face) : null;
            if (own != null)
            {
                foreach (var skin in Rig.Levels(KayaBody.Face)) Object.Destroy(skin.gameObject);
                Rig.Lend(KayaBody.Face, own);
                Head = own[0];
            }

            foreach (var id in Rig.Pieces)
            {
                var meshes = new List<SkinnedMeshRenderer>(Rig.Levels(id));
                foreach (var skin in meshes)
                {
                    Skins.Add(skin);
                    skin.gameObject.layer = 2;
                    // Its place comes from the bones: nothing is worked out for somebody behind the camera.
                    skin.updateWhenOffscreen = false;
                    var box = skin.localBounds;
                    box.Expand(box.size.magnitude * 0.7f);
                    skin.localBounds = box;
                }

                for (var i = 0; i < levels.Length; i++) levels[i].Add(meshes[Mathf.Min(i, meshes.Count - 1)]);
            }

            Distances = body.AddComponent<LODGroup>();
            var lods = new LOD[Shares.Length];
            for (var i = 0; i < lods.Length; i++) lods[i] = new LOD(Shares[i], levels[i].ToArray());
            Distances.SetLODs(lods);
            Distances.localReferencePoint = new Vector3(0f, 0.85f, 0f);
            Distances.size = 1.75f;
        }

        /// <summary>The meshes of a person's own head, hung on this skeleton in the place of the bare one; null when the file is missing.</summary>
        private SkinnedMeshRenderer[] OwnHead(GameObject body, string file, string name, Material paint)
        {
            var prefab = Resources.Load<GameObject>(Folder + file);
            if (prefab == null) { Debug.LogError(name + ": falta o rosto " + file + ".fbx."); return null; }
            foreach (var bone in Rig.Bones) _bones[bone.Key] = bone.Value;
            var bare = Rig.Renderer(KayaBody.Face);
            var own = new List<SkinnedMeshRenderer>();
            foreach (var source in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = source.bones;
                for (var i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null && _bones.TryGetValue(bones[i].name, out var same)) { bones[i] = same; continue; }
                    Debug.LogError(name + ": o rosto " + file + " pede o osso " + (bones[i] != null ? bones[i].name : "?") + ", que o corpo base não tem.");
                    bones[i] = bare.rootBone;
                }

                var skin = new GameObject(source.name).AddComponent<SkinnedMeshRenderer>();
                skin.transform.SetParent(bare.transform.parent, false);
                skin.transform.localPosition = bare.transform.localPosition;
                skin.transform.localRotation = bare.transform.localRotation;
                skin.transform.localScale = bare.transform.localScale;
                skin.sharedMesh = source.sharedMesh;
                skin.bones = bones;
                skin.rootBone = bare.rootBone;
                skin.localBounds = source.localBounds;
                skin.sharedMaterial = paint;
                own.Add(skin);
            }

            own.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return own.Count > 0 ? own.ToArray() : null;
        }

        /// <summary>The person's own copy of what a piece is painted with, in this colour.</summary>
        private void Colour(string id, float[] colour, bool neutral)
        {
            var copies = new Dictionary<Material, Material>();
            foreach (var skin in Rig.Levels(id))
            {
                var materials = skin.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    var from = materials[i];
                    if (from == null) continue;
                    if (!copies.TryGetValue(from, out var copy))
                    {
                        copies[from] = copy = new Material(from);
                        _made.Add(copy);
                        if (colour != null)
                        {
                            var had = neutral ? Color.white / Neutral : from.GetColor(Tint);
                            copy.SetColor(Tint, new Color(had.r * colour[0], had.g * colour[1], had.b * colour[2], 1f));
                        }
                    }

                    materials[i] = copy;
                }

                skin.sharedMaterials = materials;
            }
        }

        private static readonly int Tint = Shader.PropertyToID("_Color");

        internal void Drop()
        {
            foreach (var material in _made) if (material != null) Object.Destroy(material);
        }
    }
}
