namespace Zeldexile.Domain
{
    /// <summary>One thing worn over a base body: a garment, shoes, a hat, an ornament or a head of hair, each a model of its own.</summary>
    public sealed class VillagerGarment
    {
        /// <summary>The file it comes in: a set made for the base (base_mulher_(set).fbx) or one of the hero of its shape ("vaqueiro"). Null for the hero's basic clothes.</summary>
        public readonly string Set;
        /// <summary>The piece's id in that file's json: "vaqueiro_gibao", "camisa_de_linho".</summary>
        public readonly string Piece;
        /// <summary>What its colours are multiplied by (red, green, blue); null keeps them.</summary>
        public readonly float[] Dye;

        public VillagerGarment(string set, string piece, float[] dye = null) { Set = set; Piece = piece; Dye = dye; }
    }

    /// <summary>
    /// The owner's decision of 30/12/2026: every new human stands on one of two bodies, a woman's and a man's, on Anahí's
    /// skeleton, and everything else is a piece of its own. The body has no face and no colour: both belong to the person.
    /// </summary>
    public sealed class VillagerLook
    {
        /// <summary>The two bodies, by the name of their files under Models/Skinned/Moradores.</summary>
        public const string Woman = "base_mulher", Man = "base_homem";

        public readonly string Body;
        /// <summary>The skin's tone in the light (red, green, blue). Null only for the bare base: a person has one.</summary>
        public readonly float[] Skin;
        /// <summary>The person's own head, with its face: (face).fbx, _cor.png and _rosto.json. Null only for the bare base.</summary>
        public readonly string Face;
        /// <summary>What is worn, the hair among it. With nothing on, the underclothes show.</summary>
        public readonly VillagerGarment[] Wears;
        /// <summary>The dye of the underclothes; null is the plain cloth.</summary>
        public readonly float[] Under;

        public VillagerLook(string body, float[] skin, string face, VillagerGarment[] wears, float[] under = null)
        {
            Body = body; Skin = skin; Face = face; Wears = wears ?? new VillagerGarment[0]; Under = under;
        }

        /// <summary>The body as it was made: to try clothes on and for the captures, never for somebody of the valley.</summary>
        public static VillagerLook Bare(string body, params VillagerGarment[] wears) => new VillagerLook(body, null, null, wears);

        /// <summary>What is missing before this can be a person; null when nothing is.</summary>
        public string Missing => Body != Woman && Body != Man ? "corpo base" : Skin == null || Skin.Length != 3 ? "cor da pele" : string.IsNullOrEmpty(Face) ? "rosto" : null;
    }
}
