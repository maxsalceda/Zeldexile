using UnityEditor;
using UnityEngine;

namespace Zeldexile.EditorTools
{
    /// <summary>The library of matters (Tools/Materiais): twelve tiling squares stacked in one strip, read as an array.
    /// They hold multipliers and slopes, not colours.</summary>
    public sealed class MatterTextureImport : AssetPostprocessor
    {
        /// <summary>Raise it when the settings below change, so the textures are imported again.</summary>
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/World/Materia/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2DArray;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.flipbookRows = 12;
            settings.flipbookColumns = 1;
            importer.SetTextureSettings(settings);
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 16384;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
