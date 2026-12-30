using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Kaya, the hero: built for the game by Tools/Kaya (Blender) and exported as Resources/Models/Skinned/kaya.fbx
    /// with kaya_repouso.json (rest pose of the 65 core bones), kaya_rig.json (twist levels, half joints, sockets,
    /// zones, pieces and how the hand closes) and five textures. Anahí's files say the same things about her body
    /// (<see cref="HeroModel"/>): everything here serves both, and what is asked without naming one is the hero being played.
    /// <para>
    /// The file is already what the game needs, so nothing is repaired or measured here: 1.74 m from the soles to
    /// the top of the hair, hips over the origin, facing +Z, the bind pose with the arms at 55 degrees (the pose the
    /// skin weights were made in). Only the arms are brought down to the animator's identity pose. The body, the
    /// hair and each piece of clothing are separate skinned meshes on the one skeleton; <see cref="KayaRig"/> moves
    /// the bones the animator does not know and hides the skin under what he wears.
    /// </para>
    /// </summary>
    public static class KayaBody
    {
        /// <summary>The first hero made this way. The one being played is <see cref="HeroModel.Current"/>.</summary>
        public const string Model = "kaya";
        /// <summary>The strap across the chest that carries a shield or a bow: worn only with one of them.</summary>
        public const string Strap = "correia";
        /// <summary>What he wears under every set that has no model of its own yet.</summary>
        public const string Shirt = "camisa_de_linho", Trousers = "calca_de_algodao", Sandals = "alpercatas";
        /// <summary>The parts of a modelled face, always worn and never clothes (KayaRig).</summary>
        internal const string Face = "rosto", Eyes = "olhos";
        /// <summary>The one file that holds the gloves and the boots of every set (Tools/Kaya/ex_exporta.py).</summary>
        internal const string Extremes = "extremos";
        private const string Folder = "Models/Skinned/";
        /// <summary>Hip to ankle, in metres at this height, of the body the gait clips were recorded on.</summary>
        private const float CaptureReach = 0.9013f;
        /// <summary>The sole of the sandals beyond the bare heel and the bare toes, measured on Kaya's.</summary>
        private const float SandalHeel = 0.009f, SandalToe = 0.0073f;

        [System.Serializable]
        internal sealed class Level
        {
            public string osso;
            public float f;
        }

        [System.Serializable]
        internal sealed class Twist
        {
            public string osso, filho, modo;
            public Level[] niveis;
        }

        [System.Serializable]
        internal sealed class Half
        {
            public string osso, pai, filho, modo;
        }

        [System.Serializable]
        internal sealed class SocketData
        {
            public string nome, osso, uso;
        }

        [System.Serializable]
        internal sealed class Piece
        {
            public string id, malha, lugar;
            public string[] materiais;
            public string[] cobre;
            /// <summary>What it covers of the zones it only covers in part, as a square of bits over the skin's first UV: a vertex in a lit cell is covered.</summary>
            public int mascara_lado;
            public string mascara;

            [System.NonSerialized] private byte[] _mask;

            /// <summary>The bits of <see cref="mascara"/>, unpacked once: base64 of a zlib stream, whose first two bytes are its header.</summary>
            internal byte[] Mask()
            {
                if (_mask != null) return _mask;
                _mask = new byte[(mascara_lado * mascara_lado + 7) / 8];
                using var packed = new System.IO.MemoryStream(System.Convert.FromBase64String(mascara));
                packed.Position = 2;
                using var stream = new System.IO.Compression.DeflateStream(packed, System.IO.Compression.CompressionMode.Decompress);
                for (int at = 0, read; at < _mask.Length && (read = stream.Read(_mask, at, _mask.Length - at)) > 0;) at += read;
                return _mask;
            }

            public float sola;
            /// <summary>Degrees the foot stands on its toes in it: the pitch of a high heel (<see cref="HeelLift"/>).</summary>
            public float salto;
            /// <summary>Trousers that dress the whole body: nothing of another set is drawn on the chest over it.</summary>
            public bool inteiro;
            /// <summary>The name its hanging columns start with. The file lists every bone in every mesh, so with two skirts in a set the bones do not say whose they are.</summary>
            public string saia;
            /// <summary>Which measure of how far the skin draws in belongs to this piece: 1 or 2 (x or y of the third UV), 0 none.</summary>
            public int recuo;
            /// <summary>Starts put away: the game puts it on when it is needed.</summary>
            public bool guardada;
            /// <summary>The basic mesh whose corrective shapes this one follows, by the same names.</summary>
            public string formas_de;
            /// <summary>Drawn in the place of that piece ("versao_de") while the other ("com") is worn: the hair pressed under a hat. "a+b" asks for both.</summary>
            public string versao_de, com;
            /// <summary>Metres it stands out over the bare forearm, and how much further out than over the shirt a strap lies on his back (less than zero: closer): the shield's straps and catch follow.</summary>
            public float braco, costas;
            /// <summary>Metres a coat stands out over the shirt it is worn on, trunk and sleeves: long hair hangs that much further out.</summary>
            public float casaco;
            /// <summary>Of hair under a hat: the share of the horse tail, from its band, that the hat holds still. The rest swings from there.</summary>
            public float prende;
            /// <summary>What the cloth under the leather, his own, is dyed with (red, green, blue; empty: as it is).</summary>
            public float[] tinta;
            /// <summary>What of the body it closes: "cima" (the chest), "baixo" (the hips), "tudo". The underclothes painted on her skin are left out there: they are only for when nothing is worn over them. An open coat closes nothing.</summary>
            public string fecha;
            /// <summary>The still mesh of a pair set out side by side, upright and facing front: for its picture and for the ground.</summary>
            public string par;

            /// <summary>Which file its meshes are in: (hero)_(this).fbx.</summary>
            [System.NonSerialized] public string Source;
        }

        /// <summary>A set of armour made for the hero: (hero)_(id of the set).fbx, on the same skeleton, and its .json (Tools/Kaya/vq_exporta.py).</summary>
        [System.Serializable]
        internal sealed class OutfitData
        {
            public Piece[] pecas;
        }

        /// <summary>A hairstyle of its own file: (hero)_(Hairstyle.File).fbx and .json, with its bones, its chains and what they may not enter (Tools/Anahi/a62_solto.py).</summary>
        [System.Serializable]
        internal sealed class HairData
        {
            public HairChainData[] cadeias;
            public HairColliderData[] colisores;
        }

        [System.Serializable]
        internal sealed class RigData
        {
            public float altura;
            /// <summary>How many bones the skeleton was exported with, core, followers and sockets.</summary>
            public int ossos;
            public string[] nucleo;
            public Twist[] torcoes;
            public Half[] meias;
            public SocketData[] encaixes;
            public string[] zonas;
            /// <summary>Metres of a full 1 in the third UV.</summary>
            public float recuo_max;
            public Piece[] pecas;
            /// <summary>How the hand closes: each phalanx's turn from rest at every "passo_dedos" degrees of fold.</summary>
            public float passo_dedos;
            public Phalanx[] dedos;
            /// <summary>The bones that swing the hair.</summary>
            public string[] mechas;
            /// <summary>Corrective shapes of the clothes, one group a limb.</summary>
            public Corrective[] corretivos;
            /// <summary>How far, in degrees, each corrective pose reaches.</summary>
            public float largura_corretivos;
            /// <summary>Long hair, as chains of bones, and what it may not enter; empty where the hair is only locks ("mechas").</summary>
            public HairChainData[] cadeias;
            public HairColliderData[] colisores;
            public HairClothData[] panos;
            /// <summary>Eyeballs of a modelled face; empty where the face is drawn.</summary>
            public EyeData[] olhos;
            /// <summary>The small bones under the skin (BodyMuscles) and those of the face (ModelledFace); empty for a body made without them.</summary>
            public MuscleData[] musculos;
            public string[] rostoOssos;
            public FaceMove[] rostoFormas;
            public BodyMeasures medidas;
        }

        [System.Serializable]
        internal sealed class Corrective
        {
            /// <summary>Meshes that carry the shapes; the limb (osso to filho) is seen from the trunk or the hips (base).</summary>
            public string[] malhas;
            public string @base, osso, filho;
            public string[] formas;
            /// <summary>The shapes' middle part, shared by the two limbs; written once, on the right one.</summary>
            public string[] meio;
            /// <summary>Limb directions of the poses, x y z one after the other: the shapes' first, then the neutral ones.</summary>
            public float[] dirs;
            /// <summary>One row a pose, in the order of the directions, and one column a direction.</summary>
            public float[] mat;
        }

        [System.Serializable]
        internal sealed class Phalanx
        {
            public string osso;
            /// <summary>Quaternions one after the other, x y z w, in the bone's own space.</summary>
            public float[] giros;
        }

        /// <summary>What was read from one hero's files. The two may stand side by side: nothing of one is ever found under the other.</summary>
        private sealed class Library
        {
            public RigData Data;
            public Piece[] Extremes;
            public readonly Dictionary<string, OutfitData> Outfits = new Dictionary<string, OutfitData>();
            public readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        }

        private static readonly Dictionary<HeroModel, Library> Libraries = new Dictionary<HeroModel, Library>();

        private static Library Of(HeroModel hero)
        {
            if (!Libraries.TryGetValue(hero, out var library)) Libraries[hero] = library = new Library();
            return library;
        }

        /// <summary>
        /// Lets go of a hero nobody plays: with both shown at the start, the one left behind would keep its meshes and textures in
        /// memory for the whole journey. Read again if it is ever asked for.
        /// </summary>
        internal static void Release(HeroModel hero)
        {
            if (hero == null || !Libraries.TryGetValue(hero, out var library)) return;
            foreach (var material in library.Materials.Values)
                if (material != null) Object.Destroy(material);
            Libraries.Remove(hero);
            ModelLibrary.Forget("Skinned/" + hero.Id);
        }

        internal static RigData Data() => Data(HeroModel.Current);

        internal static RigData Data(HeroModel hero)
        {
            var library = Of(hero);
            if (library.Data != null) return library.Data;
            var asset = Resources.Load<TextAsset>(Folder + hero.Id + "_rig");
            if (asset == null) return null;
            library.Data = JsonUtility.FromJson<RigData>(asset.text);
            return library.Data;
        }

        internal static OutfitData Outfit(string set) => Outfit(HeroModel.Current, set);

        /// <summary>The pieces modelled for a set of armour, its gloves and boots with them, or null while it has none.</summary>
        internal static OutfitData Outfit(HeroModel hero, string set)
        {
            var library = Of(hero);
            if (library.Outfits.TryGetValue(set, out var outfit)) return outfit;
            var pieces = new List<Piece>(Read(hero, set));
            if (library.Extremes == null) library.Extremes = Read(hero, Extremes);
            foreach (var piece in library.Extremes)
                if (piece.id.StartsWith(set + "_", System.StringComparison.Ordinal)) pieces.Add(piece);
            return library.Outfits[set] = pieces.Count > 0 ? new OutfitData { pecas = pieces.ToArray() } : null;
        }

        private static Piece[] Read(HeroModel hero, string file)
        {
            var asset = Resources.Load<TextAsset>(Folder + hero.Id + "_" + file);
            var pieces = asset != null ? JsonUtility.FromJson<OutfitData>(asset.text).pecas : new Piece[0];
            foreach (var piece in pieces) piece.Source = file;
            return pieces;
        }

        /// <summary>The chains of a hairstyle that has a file of its own; its pieces come like those of any set (<see cref="Outfit(HeroModel, string)"/>).</summary>
        internal static HairData HairOf(HeroModel hero, string file)
        {
            var asset = Resources.Load<TextAsset>(Folder + hero.Id + "_" + file);
            return asset != null ? JsonUtility.FromJson<HairData>(asset.text) : null;
        }

        /// <summary>Reads a hairstyle from the disk without stopping the game: whoever may ask for it is close.</summary>
        internal static void Await(HeroModel hero, Hairstyle style)
        {
            if (style.File != null) Resources.LoadAsync<GameObject>(Folder + hero.Id + "_" + style.File);
        }

        internal static GameObject OutfitModel(HeroModel hero, string file) => ModelLibrary.Load("Skinned/" + hero.Id + "_" + file);

        /// <summary>
        /// Reads every set that has a model while the region loads: the first piece an enemy drops, or the first one worn,
        /// would otherwise bring the whole file from the disk in the middle of a fight.
        /// </summary>
        private static void ReadOutfits(HeroModel hero)
        {
            foreach (var set in ArmorCatalog.All)
            {
                var outfit = Outfit(hero, set.Id);
                if (outfit == null) continue;
                if (System.Array.Exists(outfit.pecas, p => !string.IsNullOrEmpty(p.fecha)))
                    foreach (var bare in new[] { "_corpo_lisa_cor", "_corpo_semcima_cor", "_corpo_sembaixo_cor" }) MaterialOf(hero, hero.Id + bare, false);
                foreach (var piece in outfit.pecas)
                {
                    if (OutfitModel(hero, piece.Source) == null) continue;
                    for (var i = 0; i < piece.materiais.Length; i++) MaterialOf(hero, piece, i);
                    if (!string.IsNullOrEmpty(piece.par) || piece.lugar == PlaceOf(ArmorSlot.Head) || piece.lugar == PlaceOf(ArmorSlot.Body) || piece.lugar == PlaceOf(ArmorSlot.Legs)) MaterialOf(hero, piece.materiais[0], false, true);
                    if (!string.IsNullOrEmpty(piece.mascara)) piece.Mask();
                }
            }
        }

        internal static string PlaceOf(ArmorSlot slot) => slot == ArmorSlot.Head ? "cabeca" : slot == ArmorSlot.Body ? "tronco" :
            slot == ArmorSlot.Hands ? "maos" : slot == ArmorSlot.Feet ? "pes" : "pernas";

        internal static string Garment(ArmorSlot slot, ArmorPiece item) => Garment(HeroModel.Current, slot, item);

        /// <summary>
        /// The piece of the wardrobe that shows an item on the hero: the set's own where it has been modelled, the basic clothes
        /// where it has not, null for a bare head, chest, legs or hands. Without boots he walks in his sandals.
        /// </summary>
        internal static string Garment(HeroModel hero, ArmorSlot slot, ArmorPiece item)
        {
            if (item != null)
                foreach (var piece in Outfit(hero, item.Set.Id)?.pecas ?? new Piece[0])
                    if (piece.lugar == PlaceOf(slot) && string.IsNullOrEmpty(piece.versao_de)) return piece.id;
            if (slot == ArmorSlot.Feet) return Sandals;
            return item == null ? null : slot == ArmorSlot.Body ? Shirt : slot == ArmorSlot.Legs ? Trousers : null;
        }

        internal static bool LayOut(Transform table, ArmorPiece item) => LayOut(HeroModel.Current, table, item);

        /// <summary>
        /// Lays an item flat on its back, for a picture of it or on the ground: the very mesh the hero wears, without the linen or
        /// the cotton that shows under leather. False when no mesh is made for it.
        /// </summary>
        internal static bool LayOut(HeroModel hero, Transform table, ArmorPiece item)
        {
            var old = item.Set == ArmorCatalog.OldClothes;
            var pieces = old ? Data(hero)?.pecas : Outfit(hero, item.Set.Id)?.pecas;
            var garment = Garment(hero, item.Slot, item);
            if (garment == null || pieces == null) return false;
            foreach (var piece in pieces)
            {
                if (piece.id != garment) continue;
                var prefab = old ? ModelLibrary.Load("Skinned/" + hero.Id) : OutfitModel(hero, piece.Source);
                if (prefab == null) return false;
                if (!string.IsNullOrEmpty(piece.par)) return SetOut(hero, table, piece, prefab);
                foreach (var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.name != piece.malha) continue;
                    var cloth = new GameObject(garment).transform;
                    cloth.SetParent(table, false);
                    cloth.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward) * skin.transform.rotation;
                    cloth.localScale = skin.transform.lossyScale;
                    cloth.gameObject.AddComponent<MeshFilter>().sharedMesh = skin.sharedMesh;
                    // One material draws one part of the mesh, the first: his own cloth is the second (vq_exporta.py).
                    cloth.gameObject.AddComponent<MeshRenderer>().sharedMaterial = MaterialOf(hero, piece.materiais[0], false, true);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Where a bone is in the mesh that LayOut shows for an item (its own axes): to put a hat on some other head.</summary>
        internal static bool BoneIn(ArmorPiece item, string bone, out Vector3 at)
        {
            at = Vector3.zero;
            var hero = HeroModel.Current;
            var garment = Garment(hero, item.Slot, item);
            var pieces = Outfit(hero, item.Set.Id)?.pecas;
            if (garment == null || pieces == null) return false;
            foreach (var piece in pieces)
            {
                if (piece.id != garment) continue;
                var prefab = OutfitModel(hero, piece.Source);
                if (prefab == null) return false;
                foreach (var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.name != piece.malha) continue;
                    var bones = skin.bones;
                    for (var i = 0; i < bones.Length; i++)
                    {
                        if (bones[i] == null || bones[i].name.Substring(bones[i].name.LastIndexOf(':') + 1) != bone) continue;
                        at = skin.sharedMesh.bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero);
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>A pair of gloves or boots as it was set out in the file, laid like the clothes: its front up.</summary>
        private static bool SetOut(HeroModel hero, Transform table, Piece piece, GameObject prefab)
        {
            foreach (var pair in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (pair.name != piece.par) continue;
                var laid = new GameObject(piece.id).transform;
                laid.SetParent(table, false);
                laid.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward) * pair.transform.rotation;
                laid.localScale = pair.transform.lossyScale;
                laid.gameObject.AddComponent<MeshFilter>().sharedMesh = pair.sharedMesh;
                laid.gameObject.AddComponent<MeshRenderer>().sharedMaterial = MaterialOf(hero, piece.materiais[0], false, true);
                return true;
            }

            Debug.LogError(hero.Name + ": o " + hero.Id + "_" + piece.Source + ".fbx veio sem a malha " + piece.par + ".");
            return false;
        }

        /// <summary>
        /// The arms' place in the animator's identity pose (hanging, a little out and forward), parents first. The
        /// collarbones, the spine, the legs and the feet stay as modelled: that is the hero's stance.
        /// </summary>
        private static readonly (string bone, string child, Vector3 dir)[] ArmsDown =
        {
            ("LeftArm", "LeftForeArm", new Vector3(-0.12f, -1f, 0f)), ("LeftForeArm", "LeftHand", new Vector3(-0.08f, -1f, 0.08f)),
            ("RightArm", "RightForeArm", new Vector3(0.12f, -1f, 0f)), ("RightForeArm", "RightHand", new Vector3(0.08f, -1f, 0.08f)),
        };

        /// <summary>The body the style names; the hero being played when it names none made this way.</summary>
        public static CharacterRig Build(Transform parent, RigStyle style) => Build(HeroModel.Of(style.SkinnedModel) ?? HeroModel.Current, parent, style);

        public static CharacterRig Build(HeroModel hero, Transform parent, RigStyle style)
        {
            var prefab = ModelLibrary.Load("Skinned/" + hero.Id);
            var data = Data(hero);
            if (prefab == null || data == null)
            {
                Debug.LogError(hero.Name + ": faltam Models/Skinned/" + hero.Id + ".fbx ou " + hero.Id + "_rig.json; o corpo não pôde ser montado.");
                return null;
            }

            ReadOutfits(hero);
            var root = new GameObject("Visual");
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * style.Scale;
            // Built at the origin and put back in place, like every skinned body: far from it float precision bends
            // the smallest bones.
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var model = Object.Instantiate(prefab, root.transform, false);
            model.name = prefab.name;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) Object.Destroy(animator);
            var r = root.transform;

            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Transform hipsBone = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == "Hips")
                {
                    hipsBone = t;
                    break;
                }

            if (skins.Length == 0 || hipsBone == null)
            {
                Debug.LogError(hero.Name + ": o " + hero.Id + ".fbx veio sem malhas com pele ou sem o osso Hips.");
                Object.Destroy(root);
                return null;
            }

            // Blender's file is Z-up: the importer stands it up with a quarter turn on the armature's node. The clips
            // write the hips' local position, so the hips must hang from a node with no turn of its own: the skeleton
            // and the meshes keep their place in the world while that node is zeroed.
            var keep = new List<Transform> { hipsBone };
            foreach (var skin in skins) keep.Add(skin.transform);
            foreach (var t in keep) t.SetParent(r, true);
            for (var i = model.transform.childCount - 1; i >= 0; i--) Object.Destroy(model.transform.GetChild(i).gameObject);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            foreach (var t in keep) t.SetParent(model.transform, true);

            var bones = SkinnedHero.CanonicalBones(model.transform);
            if (!bones.ContainsKey("Hips") || !bones.ContainsKey("LeftArm") || !bones.ContainsKey("Head") || !bones.ContainsKey("Spine2"))
            {
                Debug.LogError(hero.Name + ": faltam ossos do núcleo no " + hero.Id + ".fbx.");
                Object.Destroy(root);
                return null;
            }

            var skeleton = HeroSkeleton.Read(model.transform, Folder + hero.Id + "_repouso");
            if (skeleton == null) Debug.LogError(hero.Name + ": falta " + hero.Id + "_repouso.json; os clipes osso a osso não vão tocar.");
            else CheckRest(hero, skeleton);

            // The followers are read at the bind pose, before the arms come down: that turn is theirs to follow.
            var kaya = root.AddComponent<KayaRig>();
            kaya.Bind(hero, model.transform, data);
            if (data.ossos > 0 && kaya.SkeletonBones < data.ossos)
                Debug.LogError(hero.Name + ": o " + hero.Id + ".fbx veio com " + kaya.SkeletonBones + " ossos e o " + hero.Id + "_rig.json conta " + data.ossos + ".");
            foreach (var skin in skins)
            {
                var piece = System.Array.Find(data.pecas, p => p.malha == skin.name);
                if (piece != null && piece.materiais != null && piece.materiais.Length > 0) Paint(hero, skin, piece);
                else Debug.LogError(hero.Name + ": a malha " + skin.name + " não está em " + hero.Id + "_rig.json.");
            }

            kaya.Dress(model.transform, data);
            if (data.cadeias != null && data.cadeias.Length > 0)
            {
                // The file gives the tips and the colliders with the bare soles on the ground; dressed, the body stands on its sandals.
                var stands = model.transform.localPosition;
                model.transform.localPosition = Vector3.zero;
                kaya.Hair = HairChains.Fit(root, kaya, data.cadeias, data.colisores, HairCloth.Sew(kaya.Renderer(HairCloth.Shirt), data.panos));
                model.transform.localPosition = stands;
            }
            else KayaHair.Fit(root, kaya, data.mechas);
            var (heel, toe) = Soles(hero, data, bones);

            foreach (var (name, childName, dir) in ArmsDown)
            {
                if (!bones.TryGetValue(name, out var bone) || !bones.TryGetValue(childName, out var child)) continue;
                bone.rotation = Quaternion.FromToRotation(child.position - bone.position, r.TransformDirection(dir)) * bone.rotation;
            }

            var hands = new List<(string side, List<SkinnedHero.FingerChain> fingers)>();
            foreach (var side in new[] { "Left", "Right" }) hands.Add((side, Fingers(hero, kaya, data, side)));
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            var rig = root.AddComponent<CharacterRig>();
            rig.Body = hero.Proportions;
            rig.Bearing = HeroBearing.Of(hero);
            rig.StrideScale = LegReach(bones) / CaptureReach;
            rig.HeelBack = heel;
            rig.ToeAhead = toe;
            var driver = root.AddComponent<SkinnedRigDriver>();
            SkinnedHero.BuildJoints(rig, driver, bones, r);
            SkinnedHero.BuildHands(rig, driver, hands);
            rig.Wing = WindGlider.Build(r);
            rig.Glider = rig.Wing.transform;
            SkinnedHero.BorrowGear(rig, style);
            FitGear(hero, rig, kaya, data.medidas != null ? data.medidas.escudo : 0f);
            var face = kaya.Renderer(hero.DrawnFace ? "corpo" : Face);
            if (face == null) Debug.LogError(hero.Name + ": o " + hero.Id + ".fbx veio sem a malha do rosto.");
            else if (hero.DrawnFace) HeroExpression.Fit(rig, face, kaya.Bones.TryGetValue("Jaw", out var jaw) ? jaw : null);
            else HeroExpression.FitModelled(rig, face, kaya, data.olhos ?? new EyeData[0], data);
            rig.HipsHeight = rig.Hips.localPosition.y;
            rig.FindContacts(0f);
            HeelLift.Attach(rig);
            rig.MeasureStance();
            SkinnedHero.LoadClips(root, rig, style, skeleton, driver);
            var refine = new SprintRefinement(skeleton, hero.Proportions);
            if (rig.Sprint != null) rig.Sprint.Refine = refine.Apply;
            if (rig.Direct?.Jog != null) rig.Direct.Jog.Clip.Refine = refine.Apply;
            kaya.Solve();
            return rig;
        }

        /// <summary>
        /// Hip to ankle, in metres: the mean of the two legs. A step is as long as the legs that take it, so this over
        /// the reach of the recorded body sizes the strides (and with them the cadence and the hold of the soles).
        /// </summary>
        private static float LegReach(Dictionary<string, Transform> bones)
        {
            var reach = 0f;
            foreach (var side in new[] { "Left", "Right" })
            {
                if (!bones.TryGetValue(side + "UpLeg", out var hip) || !bones.TryGetValue(side + "Leg", out var knee) ||
                    !bones.TryGetValue(side + "Foot", out var ankle)) return CaptureReach;
                reach += Vector3.Distance(hip.position, knee.position) + Vector3.Distance(knee.position, ankle.position);
            }

            return reach * 0.5f;
        }

        /// <summary>
        /// How far the sole reaches behind the ankle and ahead of the toes' joint, sandals on. Kaya's was measured on the
        /// model (Tools/Kaya/k53_exporta.py reports the feet); another body gives its bare feet in "medidas" and wears
        /// sandals with the same border, or else has his feet at the size of its own. Read at the bind pose.
        /// </summary>
        private static (float heel, float toe) Soles(HeroModel hero, RigData data, Dictionary<string, Transform> bones)
        {
            const float heel = 0.061f, toe = 0.082f;
            if (hero == HeroModel.Kaya) return (heel, toe);
            var size = hero.Proportions.Foot;
            var feet = data.medidas;
            if (feet == null || feet.calcanhar <= 0f || feet.ponta_pe <= 0f || !bones.TryGetValue("LeftFoot", out var ankleL) || !bones.TryGetValue("LeftToeBase", out var toesL) ||
                !bones.TryGetValue("RightFoot", out var ankleR) || !bones.TryGetValue("RightToeBase", out var toesR)) return (heel * size, toe * size);
            var joint = (toesL.position.z - ankleL.position.z + toesR.position.z - ankleR.position.z) * 0.5f;
            return (feet.calcanhar + SandalHeel, feet.ponta_pe + SandalToe - joint);
        }

        // ---------------------------------------------------------------- gear

        /// <summary>
        /// The borrowed gear was placed for the old model's round fists. Here every piece goes to the socket measured
        /// for it: the sword through the channel of the closed fingers, edge forward; the bow and its string to the
        /// same point of each hand; the shield on the back of the forearm, its bar in the fist, or flat on the back.
        /// Runs on the standing pose the joints were built in, with the visual at the origin.
        /// </summary>
        private static void FitGear(HeroModel hero, CharacterRig rig, KayaRig kaya, float lower)
        {
            Transform left = kaya.Socket("Encaixe_MaoE"), right = kaya.Socket("Encaixe_MaoD");
            Transform forearm = kaya.Socket("Encaixe_AntebracoE"), back = kaya.Socket("Encaixe_Costas");
            if (left == null || right == null || forearm == null || back == null || rig.WristL == null || rig.WristR == null || rig.ElbowL == null)
            {
                Debug.LogError(hero.Name + ": faltam encaixes das mãos, do antebraço ou das costas; as armas ficam no lugar do modelo antigo.");
                return;
            }

            static Pose Local(Transform joint, Transform socket) =>
                new Pose(joint.InverseTransformPoint(socket.position), Quaternion.Inverse(joint.rotation) * socket.rotation);
            rig.HoldL = Local(rig.WristL, left);
            rig.HoldR = Local(rig.WristR, right);
            rig.BowGrip = rig.HoldL.Value.position;
            rig.BowHook = rig.HoldR.Value.position;
            // The arm straight out to the target, then the wrist gives what the bow needs to stand upright in the fist.
            var reach = Quaternion.Euler(-90f, 13f, 0f);
            rig.BowHand = Quaternion.FromToRotation(reach * (rig.HoldL.Value.rotation * Vector3.up), Vector3.up) * reach;

            var sword = Pieces(rig, GearPart.SwordHand);
            var handle = sword.Find(p => p.name.Contains("Cabo"));
            var blade = sword.Find(p => p.name.Contains("Lâmina"));
            if (handle != null && blade != null)
            {
                var axis = (blade.position - handle.position).normalized;
                Move(sword, handle.position, Quaternion.LookRotation(axis, Vector3.Cross(axis, Vector3.right)),
                    right.position, Quaternion.LookRotation(right.up, right.right));
            }

            // The forearm's own frame: along it to the wrist, and out through its back.
            var along = (rig.WristL.position - rig.ElbowL.position).normalized;
            var outward = Vector3.ProjectOnPlane(forearm.forward, along).normalized;
            var length = Vector3.Distance(rig.WristL.position, rig.ElbowL.position);
            var fist = Vector3.Dot(left.position - rig.ElbowL.position, along);
            // The board clears the arm by a finger, and the fist closes well inside the rim, which is the same for everyone.
            var limbs = hero.Proportions.Arm;
            var centre = rig.ElbowL.position + along * (fist - 0.122f) + outward * (0.079f * limbs);
            var frame = Quaternion.LookRotation(outward, -along);
            var shield = Pieces(rig, GearPart.ShieldHand);
            if (Shield(shield, centre, frame))
            {
                HeroShield.Reforge(shield, centre, frame, false);
                Vector3 In(Vector3 world) => Quaternion.Inverse(frame) * (world - centre) * 1000f;
                Vector3 Turn(Vector3 dir) => Quaternion.Inverse(frame) * dir;
                var straps = TravelGear.Piece("Cotovelo E~Escudo Alças@leather", rig.ElbowL,
                    rig.ElbowL.InverseTransformPoint(centre), Quaternion.Inverse(rig.ElbowL.rotation) * frame, true);
                // Measured on Kaya a hand's width below the elbow, about the joints' line: 40 and 34 mm to the
                // sides, 46 to the back. The leather stands 3.5 mm off that all round.
                Vector3 hold = In(left.position), bar = Turn(left.up), arm = In(rig.ElbowL.position + along * (length * 0.36f)) + new Vector3(-2.8f, 0f, -0.8f), limb = Turn(along);
                var loops = new Dictionary<float, Mesh>();
                kaya.Fitted = () =>
                {
                    // A sleeve of leather goes through a wider loop.
                    var more = kaya.SleeveBulk * 1000f;
                    if (!loops.TryGetValue(more, out var loop) || loop == null) loops[more] = loop = TravelGear.Straps(hold, bar, arm, limb, 43f * limbs + more, 51.8f * limbs + more);
                    straps.sharedMesh = loop;
                };
                kaya.Fitted();
                straps.GetComponent<MeshRenderer>().enabled = false;
                rig.ShieldLocksWrist = true;
            }

            var behind = Vector3.ProjectOnPlane(back.forward, Vector3.up).normalized;
            // Low enough to leave the nape free, the top edge a little off the back and the bottom one in, as the back slopes.
            var rest = Quaternion.LookRotation(behind, Vector3.up) * Quaternion.AngleAxis(3f, Vector3.right);
            var slung = back.position + behind * 0.078f - Vector3.up * (0.105f + lower) - rest * Vector3.up * 0.012f;
            var stowed = Pieces(rig, GearPart.ShieldBack);
            if (Shield(stowed, slung, rest)) HeroShield.Reforge(stowed, slung, rest, true);
            FindClasp(rig, kaya, slung, behind);
        }

        /// <summary>The clasp goes on the leather, at the point of the strap nearest the middle of the slung shield.</summary>
        private static void FindClasp(CharacterRig rig, KayaRig kaya, Vector3 slung, Vector3 behind)
        {
            var strap = kaya.Renderer(Strap);
            if (strap == null || rig.Torso == null) return;
            var baked = new Mesh();
            strap.BakeMesh(baked, true);
            var place = strap.transform.localToWorldMatrix;
            var points = baked.vertices;
            Object.DestroyImmediate(baked);
            var nearest = float.MaxValue;
            var found = Vector3.zero;
            for (var pass = 0; pass < 2; pass++)
            {
                var sum = Vector3.zero;
                var count = 0;
                var outermost = float.MinValue;
                foreach (var local in points)
                {
                    var point = place.MultiplyPoint3x4(local);
                    var off = point - slung;
                    if (Vector3.Dot(point - rig.Torso.position, behind) < 0.02f) continue;
                    var away = Vector3.ProjectOnPlane(off, behind).magnitude;
                    if (pass == 0) nearest = Mathf.Min(nearest, away);
                    else if (away < nearest + 0.026f)
                    {
                        sum += point;
                        count++;
                        outermost = Mathf.Max(outermost, Vector3.Dot(point, behind));
                    }
                }

                if (pass == 1 && count > 0)
                {
                    found = sum / count;
                    found += behind * (outermost - Vector3.Dot(found, behind));
                    rig.Clasp = new Pose(rig.Torso.InverseTransformPoint(found), Quaternion.Inverse(rig.Torso.rotation) * Quaternion.LookRotation(behind, Vector3.up));
                }
            }
        }

        private static List<Transform> Pieces(CharacterRig rig, GearPart part)
        {
            var found = new List<Transform>();
            foreach (var renderer in rig.GetComponentsInChildren<Renderer>(true))
                if (CharacterRig.Classify(renderer.name) == part) found.Add(renderer.transform);
            return found;
        }

        /// <summary>Carries a rigid group from one frame to another. The pennant keeps its own upright frame.</summary>
        private static void Move(List<Transform> pieces, Vector3 from, Quaternion fromTurn, Vector3 to, Quaternion toTurn)
        {
            var turn = toTurn * Quaternion.Inverse(fromTurn);
            foreach (var piece in pieces)
            {
                piece.position = to + turn * (piece.position - from);
                if (piece.GetComponent<ShieldPennant>() == null) piece.rotation = turn * piece.rotation;
            }
        }

        /// <summary>Puts a copy of the shield with its rim's centre at a place, facing out along Z with Y up.</summary>
        private static bool Shield(List<Transform> pieces, Vector3 centre, Quaternion frame)
        {
            var rim = pieces.Find(p => p.name.Contains("Aro"));
            var boss = pieces.Find(p => p.name.Contains("Umbo"));
            if (rim == null || boss == null) return false;
            var face = (boss.position - rim.position).normalized;
            Move(pieces, rim.position, Quaternion.LookRotation(face, Vector3.up), centre, frame);
            return true;
        }

        /// <summary>
        /// One hand's fingers with the turns found on the sculpted hand (kaya_rig.json, "dedos"): from the open hand to
        /// the fist, the thumb over the fingers, no pad inside another.
        /// </summary>
        private static List<SkinnedHero.FingerChain> Fingers(HeroModel hero, KayaRig kaya, RigData data, string side)
        {
            var turns = new Dictionary<string, Quaternion[]>();
            foreach (var phalanx in data.dedos ?? new Phalanx[0])
            {
                var keys = new Quaternion[phalanx.giros.Length / 4];
                for (var i = 0; i < keys.Length; i++)
                    keys[i] = new Quaternion(phalanx.giros[4 * i], phalanx.giros[4 * i + 1], phalanx.giros[4 * i + 2], phalanx.giros[4 * i + 3]).normalized;
                if (keys.Length >= 2) turns[phalanx.osso] = keys;
            }

            var chains = new List<SkinnedHero.FingerChain>();
            foreach (var finger in SkinnedHero.Fingers)
            {
                var bones = new Transform[3];
                var rest = new Quaternion[3];
                var keys = new Quaternion[3][];
                var whole = true;
                for (var i = 0; i < 3 && whole; i++)
                {
                    var name = side + "Hand" + finger + (i + 1);
                    whole = kaya.Bones.TryGetValue(name, out bones[i]) && turns.TryGetValue(name, out keys[i]);
                    if (whole) rest[i] = bones[i].localRotation;
                }

                if (!whole)
                {
                    Debug.LogError(hero.Name + ": faltam os giros ou os ossos do dedo " + side + " " + finger + " em " + hero.Id + "_rig.json.");
                    continue;
                }

                chains.Add(new SkinnedHero.FingerChain
                {
                    Bones = bones, Rest = rest, Keys = keys, KeyStep = data.passo_dedos > 0f ? data.passo_dedos : 5f, Thumb = finger == "Thumb",
                    RelaxedCurl = SkinnedHero.RelaxedCurlOf(finger)
                });
            }

            return chains;
        }

        /// <summary>
        /// The bone-for-bone clips are carried over through the rest pose in the JSON, so it has to be the pose the
        /// file was really imported in. Says how far apart they are; more than a fraction of a degree is an export
        /// that went wrong.
        /// </summary>
        private static void CheckRest(HeroModel hero, HeroSkeleton skeleton)
        {
            var worst = 0f;
            var worstName = "";
            var far = 0f;
            for (var i = 0; i < skeleton.Bones.Count; i++)
            {
                var name = skeleton.Names[i];
                // Quaternion.Angle calls anything under a sixth of a degree zero.
                var turn = Quaternion.Inverse(skeleton.Rest.Rotation(name)) * skeleton.Bones[i].localRotation;
                var angle = 2f * Mathf.Rad2Deg * Mathf.Atan2(new Vector3(turn.x, turn.y, turn.z).magnitude, Mathf.Abs(turn.w));
                if (angle > worst)
                {
                    worst = angle;
                    worstName = name;
                }

                far = Mathf.Max(far, Vector3.Distance(skeleton.Bones[i].localPosition, skeleton.Rest.Offset(name)));
            }

            var text = hero.Name + ": " + skeleton.Bones.Count + " ossos do núcleo; repouso do arquivo contra o do JSON: " +
                       worst.ToString("0.000") + " graus (" + worstName + "), " + (far * 1000f).ToString("0.00") + " mm.";
            if (worst > 0.2f || far > 0.002f) Debug.LogError(text + " O " + hero.Id + "_repouso.json não é o do " + hero.Id + ".fbx.");
            else Debug.Log(text);
        }

        /// <summary>The hair the body came with, and the place in the wardrobe of every head of hair.</summary>
        internal const string Hair = "cabelo";

        /// <summary>The material of one of the parts of a piece, from the largest: the cloth under the leather may be dyed.</summary>
        private static Material MaterialOf(HeroModel hero, Piece piece, int part)
        {
            var texture = piece.materiais[Mathf.Min(part, piece.materiais.Length - 1)];
            var plain = MaterialOf(hero, texture, piece.lugar == Hair);
            if (part == 0 || piece.tinta == null || piece.tinta.Length < 3) return plain;
            var name = texture + " (" + piece.id + ")";
            var made = Of(hero).Materials;
            if (made.TryGetValue(name, out var dyed) && dyed != null) return dyed;
            dyed = new Material(plain) { name = name };
            dyed.SetColor("_Color", new Color(piece.tinta[0], piece.tinta[1], piece.tinta[2]));
            made[name] = dyed;
            return dyed;
        }

        /// <summary>The skin of the body, with her underclothes painted on it or without them.</summary>
        internal static Material SkinOf(HeroModel hero, string texture) => MaterialOf(hero, texture, false);

        /// <param name="hollow">The garment lies empty: the inside of its back is seen through the front.</param>
        private static Material MaterialOf(HeroModel hero, string texture, bool hair, bool hollow = false)
        {
            var made = Of(hero).Materials;
            var name = hair ? texture + " (cabelo)" : hollow ? texture + " (vazia)" : texture;
            if (made.TryGetValue(name, out var m) && m != null) return m;
            var map = Resources.Load<Texture2D>(Folder + texture);
            if (map == null) Debug.LogError(hero.Name + ": falta a textura " + Folder + texture + ".");
            // A modelled face, its eyes and long hair are drawn in their own ways.
            m = HeroMaterials.Of(hero, texture, map);
            if (m != null) return made[name] = m;
            var shader = Shader.Find("Zeldexile/ToonOutlineTextured");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader) { name = name, mainTexture = map };
            // The band ends before the light grazes: past that the shadow map decides, and its texels show as teeth.
            m.SetFloat("_BandOffset", 0.10f);
            m.SetFloat("_BandSoftness", 0.06f);
            // The wide rim drew white threads on a jaw or a finger; skin takes less of it than cloth.
            bool Is(string part) => texture == hero.Id + part;
            bool From(string set) => texture.StartsWith(hero.Id + set, System.StringComparison.Ordinal);
            bool hands = Is("_maos_cor"), face = Is("_rosto_cor");
            // The bare head of a base has no face to draw: it is skin like the rest.
            var skin = hands || face || From("_corpo_") || From("_cabeca_");
            if (skin || hair) m.SetFloat("_RimStrength", 0.06f);
            m.SetFloat("_ShadowPull", hair ? 0.003f : hands ? 0.004f : skin ? 0.008f : 0.009f);
            if (skin)
            {
                // Its line thins out where the skin closes on itself: the palm, the armpits, the ears (k53_exporta.py).
                m.SetFloat("_OutlineMask", 1f);
                m.SetFloat("_SkinFill", 1f);
                m.SetColor("_ShadowTint", new Color(0.70f, 0.57f, 0.60f));
            }

            var part = face ? HeroMaterials.Part.Face : skin ? HeroMaterials.Part.Skin : hair ? HeroMaterials.Part.Hair : HeroMaterials.Part.Cloth;
            HeroMaterials.DrawLine(m, part);
            HeroMaterials.DrawShade(m, part, hero.DrawnFace);
            if (face && hero.DrawnFace) m.EnableKeyword("ZX_FACE");
            if (hair) m.EnableKeyword("ZX_HAIR");
            // Cloth is open at the collar, the sleeves and the hems: its wrong side shows there.
            // Its line fades out at the edge of the collar, where the skin buried parts of it (k51d_bordas.py).
            if (Is("_traje_cor") && !hair)
            {
                m.SetFloat("_Cull", 0f);
                m.SetFloat("_OutlineMask", 1f);
            }

            if (hollow) m.SetFloat("_Cull", 0f);
            // The line of the sole keeps to the wall where it meets the ground (blue of the vertex colour, k53_exporta.py).
            if (Is("_alpercatas_cor")) m.SetFloat("_OutlineMask", 1f);
            // The armpit of a leather coat closes on itself like the shirt's (vq_exporta.py).
            if (From("_vq_") || From("_ex_") || From("_co_") || From("_ja_") || From("_so_")) m.SetFloat("_OutlineMask", 1f);
            // Lying in the bag, a boot has no ground under it: the line goes all the way round.
            if (hollow && (From("_ex_") || From("_co_") || From("_ja_"))) m.SetFloat("_OutlineMask", 0f);
            return made[name] = m;
        }

        /// <summary>
        /// One material a texture. The body has three parts: skin, hands and a drawn face. The importer may list them in any
        /// order, so they are told apart by size, and the hero's rig.json lists the textures from the largest to the smallest.
        /// </summary>
        internal static void Paint(HeroModel hero, SkinnedMeshRenderer skin, Piece piece)
        {
            skin.updateWhenOffscreen = true;
            var mesh = skin.sharedMesh;
            var materials = new Material[mesh != null ? mesh.subMeshCount : 1];
            var order = new List<int>();
            for (var i = 0; i < materials.Length; i++) order.Add(i);
            if (mesh != null) order.Sort((a, b) => mesh.GetIndexCount(b).CompareTo(mesh.GetIndexCount(a)));
            for (var i = 0; i < order.Count; i++)
                materials[order[i]] = MaterialOf(hero, piece, i);
            skin.sharedMaterials = materials;
            // Long hair is drawn a little nearer to the eye down the back: its mesh says where.
            if (piece.lugar == Hair && materials[0] != null && materials[0].HasProperty("_Lift") && materials[0].GetFloat("_Lift") > 0f)
                HeroMaterials.Weigh(skin);
        }
    }
}
