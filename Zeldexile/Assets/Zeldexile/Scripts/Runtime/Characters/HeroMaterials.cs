using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>The materials of what only a modelled face and long hair have.</summary>
    internal static class HeroMaterials
    {
        /// <param name="texture">Name of the texture, "anahi_olhos_cor".</param>
        /// <returns>Null when the part is drawn like the clothes and the skin of every hero. Whoever calls keeps it (KayaBody).</returns>
        internal static Material Of(HeroModel hero, string texture, Texture2D map)
        {
            // Kaya's face is a formula and his hair is on the texture of his clothes: he goes the common way.
            if (hero == null || hero.DrawnFace || !texture.StartsWith(hero.Id + "_", System.StringComparison.Ordinal)) return null;
            switch (texture.Substring(hero.Id.Length + 1))
            {
                case "rosto_cor": return Skin(texture, map);
                case "tracos_cor": return Detail(texture, map, false);
                case "boca_cor": return Detail(texture, map, true);
                case "olhos_cor": return Eyes(texture, map);
                case "cabelo_cor": return Hair(texture, map);
                default: return null;
            }
        }

        private static Material Toon(string name, Texture2D map, string keyword)
        {
            var shader = Shader.Find("Zeldexile/ToonOutlineTextured");
            var m = new Material(shader != null ? shader : Shader.Find("Standard")) { name = name, mainTexture = map };
            // The bands of the whole body (KayaBody.MaterialOf): the neck is half head, half trunk.
            m.SetFloat("_BandOffset", 0.10f);
            m.SetFloat("_BandSoftness", 0.06f);
            m.EnableKeyword(keyword);
            return m;
        }

        /// <summary>Every number is the one the skin of the body has: across the ring of the neck they must be one skin.</summary>
        private static Material Skin(string name, Texture2D map)
        {
            var m = Toon(name, map, "ZX_MODELLED_FACE");
            m.SetFloat("_RimStrength", 0.06f);
            m.SetFloat("_ShadowPull", 0.008f);
            m.SetFloat("_OutlineMask", 1f);
            m.SetFloat("_SkinFill", 1f);
            m.SetColor("_ShadowTint", new Color(0.70f, 0.57f, 0.60f));
            return m;
        }

        /// <summary>Lashes and brows, thin and seen from both sides, or the inside of the mouth. No line round them and no shadow from them.</summary>
        private static Material Detail(string name, Texture2D map, bool mouth)
        {
            var m = Toon(name, map, "ZX_FACE_DETAIL");
            m.SetFloat("_OutlineWidth", 0f);
            m.SetFloat("_ShadowPull", -1f);
            m.SetFloat("_Cavity", mouth ? 1f : 0f);
            m.SetFloat("_Cull", mouth ? 2f : 0f);
            m.SetColor("_ShadowTint", new Color(0.70f, 0.57f, 0.62f));
            return m;
        }

        private static Material Eyes(string name, Texture2D map)
        {
            var shader = Shader.Find("Zeldexile/HeroEye");
            if (shader == null) Debug.LogError("Rosto: falta o shader Zeldexile/HeroEye; os olhos saem lisos.");
            var m = new Material(shader != null ? shader : Shader.Find("Standard")) { name = name, mainTexture = map };
            // 8.9 mm of iris on a ball of 27.3 mm (Tools/Anahi/a30_cabeca.py).
            m.SetFloat("_IrisRadius", 0.164f);
            return m;
        }

        /// <summary>Black, plum where the light goes through, with a violet band that follows the eye round the head.</summary>
        private static Material Hair(string name, Texture2D map)
        {
            var m = Toon(name, map, "ZX_HAIR");
            m.SetFloat("_RimStrength", 0.06f);
            m.SetFloat("_ShadowPull", 0.003f);
            m.SetColor("_ShadowTint", new Color(0.66f, 0.58f, 0.76f));
            m.SetColor("_HairTone", new Color(0.150f, 0.118f, 0.172f));
            m.SetColor("_HairTip", new Color(0.196f, 0.154f, 0.232f));
            m.SetColor("_HairLock", new Color(0.225f, 0.176f, 0.275f, 0.40f));
            m.SetColor("_HairDeep", new Color(0.082f, 0.064f, 0.100f));
            m.SetColor("_HairRing", Color.clear);
            m.SetVector("_HairStrokes", new Vector4(0f, 0.72f, 1.34f, 0f));
            m.SetColor("_HairSheen", new Color(0.165f, 0.120f, 0.255f));
            m.SetVector("_HairSheenAt", new Vector4(0.36f, 0.095f, 0.30f, 0.90f));
            return m;
        }
    }
}
