using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The files and the conventions of one hero's body. Both heroes share the skeleton (names and rest turns), the
    /// skin zones, the sockets and the ids of the clothes; each has their own Resources/Models/Skinned/(id).fbx,
    /// (id)_rig.json, (id)_repouso.json, textures (id)_*_cor and sets of armour (id)_(set).fbx/.json.
    /// </summary>
    public sealed class HeroModel
    {
        /// <summary>The hero's id, which is also the name of the files.</summary>
        public readonly string Id;
        /// <summary>As the game writes it: Kaya, Anahí.</summary>
        public readonly string Name;
        /// <summary>First part of the names of the meshes in the file: Kaya_Corpo, Anahi_Corpo.</summary>
        public readonly string Meshes;
        /// <summary>Eyes, brows and lips are drawn by the face's shader (KayaFace.cginc) instead of being modelled.</summary>
        public readonly bool DrawnFace;

        private HeroModel(HeroDefinition hero, string meshes, bool drawnFace)
        {
            Id = hero.Id;
            Name = hero.Name;
            Meshes = meshes;
            DrawnFace = drawnFace;
        }

        /// <summary>One of the two bodies every other human is made on: nobody's, without a face and without a colour (<see cref="HumanBase"/>).</summary>
        private HeroModel(string file, string name, string meshes, HeroModel wardrobe)
        {
            Id = "Moradores/" + file;
            Name = name;
            Meshes = meshes;
            Wardrobe = wardrobe;
        }

        /// <summary>Whose clothes also fit this body, besides those made for it: a base has the shape, the zones and the bones of a hero. Null on the heroes, who wear only their own.</summary>
        public readonly HeroModel Wardrobe;

        public static readonly HeroModel Kaya = new HeroModel(Heroes.Kaya, "Kaya", true);
        public static readonly HeroModel Anahi = new HeroModel(Heroes.Anahi, "Anahi", false);
        /// <summary>The two that can be played. The bases are not among them.</summary>
        public static readonly IReadOnlyList<HeroModel> All = new[] { Kaya, Anahi };

        /// <summary>The bodies of everybody else: Tools/CorpoBase, Docs/Padroes/personagens-humanos.md.</summary>
        public static readonly HeroModel Woman = new HeroModel(VillagerLook.Woman, "Corpo base feminino", "Mulher", Anahi);
        public static readonly HeroModel Man = new HeroModel(VillagerLook.Man, "Corpo base masculino", "Homem", Kaya);

        /// <summary>The body of the hero being played.</summary>
        public static HeroModel Current => Of(Heroes.Current.Id) ?? Kaya;

        /// <summary>The model of this name, or null when it is not one of the heroes made this way.</summary>
        public static HeroModel Of(string id)
        {
            foreach (var model in All)
                if (model.Id == id) return model;
            return null;
        }

        private Proportions _proportions;

        /// <summary>How this body compares with the one the poses were measured on. Read once, from the rest pose in the files.</summary>
        internal Proportions Proportions => _proportions ??= Proportions.Of(this);
    }

    /// <summary>
    /// The poses, the room round the limbs and the reach of the hands were measured in metres on Kaya. Each number here is
    /// a length of this body over the same length of his. On him all are exactly 1, so nothing of his changes by a bit.
    /// </summary>
    internal sealed class Proportions
    {
        internal static readonly Proportions Same = new Proportions();

        /// <summary>Shoulder to wrist, wrist to the middle knuckle, and hip to ankle.</summary>
        internal float Arm = 1f, Hand = 1f, Leg = 1f;
        /// <summary>Ankle to the toes' joint, seen from above.</summary>
        internal float Foot = 1f;
        /// <summary>Between the two hip joints, and between the two shoulders.</summary>
        internal float Hips = 1f, Shoulders = 1f;
        /// <summary>The head's joint to the top of the skull.</summary>
        internal float Head = 1f;
        /// <summary>From the soles to a hand stretched overhead.</summary>
        internal float Overhead = 1f;

        /// <summary>The cloth round the top of the thigh: as wide as the hips or the legs ask, whichever is more.</summary>
        internal float Thigh => Mathf.Max(Leg, Hips);

        /// <summary>How much fuller the thigh is than those lengths say, m: Anahí's was shaped after them (Tools/Anahi/an_porte.py).</summary>
        internal float Fleshed;

        private const string Folder = "Models/Skinned/";

        internal static Proportions Of(HeroModel hero)
        {
            if (hero == HeroModel.Kaya) return Same;
            var his = Places(RestPose.Load(Folder + HeroModel.Kaya.Id + "_repouso"));
            var own = Places(RestPose.Load(Folder + hero.Id + "_repouso"));
            // Without the files there is no body either: KayaBody says so.
            if (his == null || own == null) return Same;
            return new Proportions
            {
                Arm = Ratio(ArmOf), Hand = Ratio(p => Both(p, "Hand", "HandMiddle1")), Leg = Ratio(p => Both(p, "UpLeg", "Leg") + Both(p, "Leg", "Foot")),
                Foot = Ratio(p => Ahead(p, "Left") + Ahead(p, "Right")),
                Hips = Ratio(p => Between(p, "LeftUpLeg", "RightUpLeg")), Shoulders = Ratio(p => Between(p, "LeftArm", "RightArm")),
                Head = Ratio(p => Between(p, "Head", "HeadTop_End")),
                Fleshed = 0.009f,
                Overhead = Ratio(p => p["LeftArm"].y + p["RightArm"].y + ArmOf(p)),
            };

            float Ratio(System.Func<Dictionary<string, Vector3>, float> length)
            {
                float mine = length(own), reference = length(his);
                return mine > 1e-4f && reference > 1e-4f ? mine / reference : 1f;
            }
        }

        private static float ArmOf(Dictionary<string, Vector3> places) => Both(places, "Arm", "ForeArm") + Both(places, "ForeArm", "Hand");

        /// <summary>The same bone of the two sides, added: his left and right arms are not quite alike.</summary>
        private static float Both(Dictionary<string, Vector3> places, string from, string to) =>
            Between(places, "Left" + from, "Left" + to) + Between(places, "Right" + from, "Right" + to);

        private static float Between(Dictionary<string, Vector3> places, string from, string to) =>
            places.TryGetValue(from, out var a) && places.TryGetValue(to, out var b) ? Vector3.Distance(a, b) : 0f;

        private static float Ahead(Dictionary<string, Vector3> places, string side)
        {
            if (!places.TryGetValue(side + "Foot", out var ankle) || !places.TryGetValue(side + "ToeBase", out var toes)) return 0f;
            return new Vector2(toes.x - ankle.x, toes.z - ankle.z).magnitude;
        }

        /// <summary>Every joint in the hero's space at the rest pose, in metres; null when the arms are missing.</summary>
        private static Dictionary<string, Vector3> Places(RestPose rest)
        {
            if (rest == null || !rest.Has("LeftArm") || !rest.Has("RightArm")) return null;
            var turns = rest.Absolute();
            var places = new Dictionary<string, Vector3>();
            foreach (var name in rest.Order)
            {
                var parent = rest.Parent(name);
                places[name] = !string.IsNullOrEmpty(parent) && places.TryGetValue(parent, out var at)
                    ? at + turns[parent] * rest.Offset(name) : rest.Offset(name);
            }

            return places;
        }
    }

    /// <summary>A chain of bones inside a lock of long hair (HairChains), root first ("cadeias" in the rig's json).</summary>
    [System.Serializable]
    internal sealed class HairChainData
    {
        public string nome;
        /// <summary>franja, lateral, mecha (the long locks before the shoulders), nuca or costas.</summary>
        public string lugar;
        public string[] ossos;
        /// <summary>Half the thickness of the lock at the head of each bone and, last, at the tip: metres, one more than the bones.</summary>
        public float[] raios;
        /// <summary>Where the last bone ends: x y z in the hero's space at the bind pose (Unity's axes, metres).</summary>
        public float[] ponta;
        /// <summary>How strongly the lock returns to the shape it was modelled in, at the root and at the tip: 0 to 1.</summary>
        public float rigidez, rigidez_ponta;
        /// <summary>Chains that lie beside this one in the same sheet of hair: they keep their distance.</summary>
        public string[] vizinhas;
    }

    /// <summary>A part of the body the hair may not enter: a capsule on a bone ("colisores").</summary>
    [System.Serializable]
    internal sealed class HairColliderData
    {
        public string osso;
        /// <summary>Ends, x y z in the hero's space at the bind pose (Unity's axes, metres); the same point twice is a ball.</summary>
        public float[] a, b;
        public float raio_a, raio_b;
    }

    /// <summary>A ball under one spot of the first shirt, which the hair may not enter: it goes wherever the cloth goes ("panos").</summary>
    [System.Serializable]
    internal sealed class HairClothData
    {
        /// <summary>The spot, x y z in the hero's space at the bind pose (Unity's axes, metres), and the radius of the ball.</summary>
        public float[] v;
        public float raio;
    }

    /// <summary>One eyeball ("olhos").</summary>
    [System.Serializable]
    internal sealed class EyeData
    {
        public string osso;
        /// <summary>Its middle, x y z in the hero's space at the bind pose, and its radius, metres.</summary>
        public float[] centro;
        public float raio;
        /// <summary>How far it turns, in degrees: toward the temple, toward the nose, up and down.</summary>
        public float fora, dentro, cima, baixo;
    }

    /// <summary>
    /// Measures of this body that the code would otherwise know only for Kaya's 1.74 m ("medidas"): metres at the bind pose.
    /// Only the foot is read; the rest of the body is measured on its skeleton (<see cref="Proportions"/>).
    /// </summary>
    [System.Serializable]
    internal sealed class BodyMeasures
    {
        /// <summary>Sole of the bare foot behind and ahead of the ankle's bone.</summary>
        public float calcanhar, ponta_pe;
        public float quadril, ombro, olhos;
        /// <summary>How much lower than on Kaya's the shield is slung: the same shield on a shorter back would stand up to the head and cut the hair.</summary>
        public float escudo;
    }
}
