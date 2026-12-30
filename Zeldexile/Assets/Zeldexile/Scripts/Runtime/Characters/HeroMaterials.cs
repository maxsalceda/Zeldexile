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
                case "solto_cor": return Loose(texture, map);
                default: return null;
            }
        }

        /// <summary>Share of the line's width on a face: it is drawn with a lighter hand than the figure.</summary>
        internal const float FaceLine = 0.72f;

        /// <summary>What a hero's material covers, for the hand that draws its line and its shade.</summary>
        internal enum Part { Cloth, Skin, Face, Hair, Detail }

        /// <summary>
        /// The line of a drawing: pressed under the shapes, light on top, a lighter hand on the face and on the locks. Its
        /// width is HeroLine.cginc's. Without this call the line is even all round.
        /// </summary>
        internal static void DrawLine(Material m, Part part)
        {
            m.SetFloat("_LinePress", 1f);
            if (part == Part.Face) m.SetFloat("_LineShare", FaceLine);
            if (part != Part.Hair) return;
            m.SetFloat("_LineShare", 0.88f);
            m.SetFloat("_OutlineTaper", 0.88f);
        }

        /// <summary>
        /// The shade of a drawing, after the owner's picture of Anahi: flat tones with a cut edge, warm on the skin, a thread of
        /// sun on the edge when it is behind. Without this call the shade is the softer one the others have.
        /// </summary>
        /// <param name="ownCheeks">The face takes the light over its own cheeks, not over a plain oval (Kaya): the shadow map tears
        /// into stripes where the sun grazes them, and a cut edge would draw every one.</param>
        internal static void DrawShade(Material m, Part part, bool ownCheeks = false)
        {
            var skin = part == Part.Skin || part == Part.Face || part == Part.Detail;
            m.SetFloat("_ShadeWarm", skin ? 0.5f : part == Part.Cloth ? 0.7f : 0f);
            // Tan and not rose: the owner's picture keeps two thirds of the red and over half of the green and the blue.
            if (skin) m.SetColor("_ShadowTint", new Color(0.75f, 0.63f, 0.61f));
            // Pale cloth went lilac in the shade: sand and grey belong to the same drawing as warm skin.
            if (part == Part.Cloth) m.SetColor("_ShadowTint", new Color(0.75f, 0.69f, 0.66f));
            if (part == Part.Detail) return;
            m.SetFloat("_BandSoftness", 0.025f);
            m.SetFloat("_ShadeCut", ownCheeks && skin ? 0.2f : 1f);
            m.SetFloat("_SunThread", part == Part.Hair ? 0.55f : 0.35f);
            if (part == Part.Hair) m.SetFloat("_HairSheenCut", 0.85f);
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
            DrawLine(m, Part.Face);
            DrawShade(m, Part.Face);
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
            DrawShade(m, Part.Detail);
            return m;
        }

        private static Material Eyes(string name, Texture2D map)
        {
            var shader = Shader.Find("Zeldexile/HeroEye");
            if (shader == null) Debug.LogError("Rosto: falta o shader Zeldexile/HeroEye; os olhos saem lisos.");
            var m = new Material(shader != null ? shader : Shader.Find("Standard")) { name = name, mainTexture = map };
            // 11.5 mm of iris on a ball of 27.3 mm (IRIS and R in Tools/Anahi/a30_cabeca.py).
            m.SetFloat("_IrisRadius", 0.210f);
            return m;
        }

        /// <summary>Black, plum where the light goes through, with a violet band that follows the eye round the head.
        /// Flat colour with a few drawn strands (Tools/Anahi/a35_pinta.py): the thin ends go lighter and more violet, and
        /// the gaps between locks only a little darker, so thin locks read as loose hair and not as stripes.</summary>
        private static Material Hair(string name, Texture2D map)
        {
            var m = Toon(name, map, "ZX_HAIR");
            m.SetFloat("_RimStrength", 0.03f);
            m.SetFloat("_ShadowPull", 0.003f);
            m.SetColor("_ShadowTint", new Color(0.66f, 0.58f, 0.76f));
            m.SetColor("_HairTone", new Color(0.292f, 0.234f, 0.396f));
            m.SetColor("_HairTip", new Color(0.424f, 0.340f, 0.566f));
            m.SetColor("_HairLock", new Color(0.225f, 0.176f, 0.275f, 0.40f));
            m.SetColor("_HairDeep", new Color(0.158f, 0.121f, 0.218f));
            m.SetColor("_HairLine", new Color(0.112f, 0.084f, 0.160f));
            m.SetColor("_HairCrest", new Color(0.424f, 0.342f, 0.560f));
            m.SetVector("_HairDrawn", new Vector4(1f, 0.30f, 0.70f, 0.05f));
            m.SetColor("_HairRing", Color.clear);
            m.SetVector("_HairStrokes", new Vector4(0f, 0.97f, 1.03f, 0f));
            // No sheen: the owner asked for less of it and for strands that show, as in a drawing (29/12/2026).
            m.SetColor("_HairSheen", Color.clear);
            // The line thins at the point of each lock (Tools/Anahi/a53_solta.py paints the thin ends red).
            DrawLine(m, Part.Hair);
            DrawShade(m, Part.Hair);
            m.SetFloat("_SunThread", 0.25f);
            // Down the back it is drawn nearer to the eye, and its line with it (Weigh).
            m.SetFloat("_Lift", Lift);
            return m;
        }

        /// <summary>The loose hair is one mass and not a bundle of modelled locks: what its curvature says are patches, not strands.
        /// In the same dyes, its strands are the strokes of the texture, drawn harder.</summary>
        private static Material Loose(string name, Texture2D map)
        {
            var m = Hair(name, map);
            m.SetVector("_HairDrawn", new Vector4(1f, 0.30f, 2f, 0.05f));
            m.SetVector("_HairStrokes", new Vector4(0f, 0.62f, 1.40f, 0.9f));
            return m;
        }

        /// <summary>
        /// How much nearer to the eye long hair is drawn down the back, in metres. It hangs a finger off a shirt that bunches
        /// up over the belt when she crouches and bulges when an arm goes back: the cloth came through the hair in white
        /// patches, up to 18 mm past it in a crouch. The hair stays where it is on the screen and only wins the depth test.
        /// </summary>
        private const float Lift = 0.018f;

        /// <summary>
        /// Where the lift begins and where it is whole, in metres above the ground of a hero at rest: below the line of the
        /// shoulders, so head, neck and shoulders are drawn as they were. And how far behind the middle of the trunk the hair
        /// must hang to take all of it: the locks that fall in front take none, since an arm passes before them.
        /// </summary>
        private const float LiftFrom = 1.34f, LiftWhole = 1.22f, LiftBehind = 0.04f;

        /// <summary>
        /// Writes, in the fourth UV of a head of long hair, the share of the lift each vertex takes. Every time it is dressed: the
        /// mesh is the imported one, and what an earlier run of the editor left in it may be from other numbers.
        /// </summary>
        internal static void Weigh(SkinnedMeshRenderer hair)
        {
            var mesh = hair != null ? hair.sharedMesh : null;
            if (mesh == null) return;
            if (!mesh.isReadable)
            {
                Debug.LogError(mesh.name + ": a malha do cabelo não pode ser lida; a roupa pode aparecer por cima dele.");
                return;
            }

            // The mesh at rest, in the space of the model: the importer leaves the file's axes in it and stands it up at its node.
            var node = hair.transform;
            var stands = Matrix4x4.TRS(node.localPosition, node.localRotation, node.localScale);
            var points = mesh.vertices;
            var share = new Vector2[points.Length];
            for (var i = 0; i < points.Length; i++)
            {
                var p = stands.MultiplyPoint3x4(points[i]);
                share[i].x = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LiftFrom, LiftWhole, p.y))
                    * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, LiftBehind, -p.z));
            }

            mesh.SetUVs(3, share);
        }
    }
}
