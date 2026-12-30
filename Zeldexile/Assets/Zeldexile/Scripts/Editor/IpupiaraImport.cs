using UnityEditor;
using UnityEngine;

namespace Zeldexile.EditorTools
{
    /// <summary>
    /// The Ipupiara is nine metres of hide seen from a hand away: its paint keeps the 8192 pixels it was made with, its relief is
    /// read as relief, and its mesh brings the tangents the relief needs. Everything else is as for any skinned creature
    /// (ModelImportSettings), which runs before.
    /// </summary>
    public sealed class IpupiaraImport : AssetPostprocessor
    {
        private const string Name = ModelImportSettings.SkinnedFolder + "/ipupiara";

        /// <summary>Raise it when the settings below change, so the files are imported again.</summary>
        public override uint GetVersion() => 1;
        public override int GetPostprocessOrder() => 100;

        private void OnPreprocessModel()
        {
            if (assetPath != Name + ".fbx") return;
            var importer = (ModelImporter)assetImporter;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.indexFormat = ModelImporterIndexFormat.UInt32;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            importer.weldVertices = true;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Name + "_")) return;
            var importer = (TextureImporter)assetImporter;
            var relief = assetPath == Name + "_normal.png";
            importer.textureType = relief ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !relief;
            importer.alphaSource = relief ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            // The alpha is where the iris is, not what can be seen through.
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 8192;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
