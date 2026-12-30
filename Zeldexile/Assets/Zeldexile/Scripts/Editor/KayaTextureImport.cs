using UnityEditor;
using UnityEngine;

namespace Zeldexile.EditorTools
{
    /// <summary>
    /// The heroes' painted textures (Resources/Models/Skinned/kaya_*_cor.png, anahi_*_cor.png): colour maps for the toon
    /// shader. The clothes are one 4096 atlas; the importer's default would halve it and blur the weave and the seams. An
    /// iris seen small or from the side needs the same careful mipmaps as the weave.
    /// </summary>
    public sealed class KayaTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!ModelImportSettings.OfHero(assetPath) || !assetPath.EndsWith(".png")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            // The strands of the long hair go around the head and down in metres: that texture is a tile. Everything else is an atlas.
            importer.wrapMode = assetPath.EndsWith("/anahi_cabelo_cor.png") || assetPath.EndsWith("/anahi_solto_cor.png") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.isReadable = false;
        }
    }
}
