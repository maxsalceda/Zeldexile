using UnityEditor;
using UnityEngine;

namespace Zeldexile.EditorTools
{
    /// <summary>The painted tree textures hold data, not color, and keep their leaf cover in the smaller mips.</summary>
    public sealed class TreeTextureImport : AssetPostprocessor
    {
        /// <summary>Raise it when the settings below change, so the textures are imported again.</summary>
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            var leaves = assetPath.EndsWith("Resources/Textures/copas.png") || assetPath.EndsWith("Resources/Textures/araucaria.png");
            if (!leaves && !assetPath.EndsWith("Resources/Textures/casca.png") && !assetPath.EndsWith("Resources/Textures/miolo.png")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.alphaSource = leaves ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = false;
            // The ropes of the araucaria stand apart: boosted, their small mips would fill the whole card.
            importer.mipMapsPreserveCoverage = leaves && !assetPath.EndsWith("araucaria.png");
            importer.alphaTestReferenceValue = 0.42f;
            importer.wrapMode = leaves ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
