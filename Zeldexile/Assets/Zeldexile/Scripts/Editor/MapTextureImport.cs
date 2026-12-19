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
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
