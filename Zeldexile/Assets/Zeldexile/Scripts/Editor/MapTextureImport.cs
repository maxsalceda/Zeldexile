using UnityEditor;
using UnityEngine;

namespace Zeldexile.EditorTools
{
    /// <summary>The painted maps (Tools/Mapa) are seen from far and near: sharp compression, with smaller copies for the wide view.</summary>
    public sealed class MapTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/World/Maps/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.ignoreMipmapLimit = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = assetPath.EndsWith("papel.png") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            // A long region (1000 x 1500 m) keeps the metre of the square ones: its sheet is taller than 4096 and is not squeezed.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 8192;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
