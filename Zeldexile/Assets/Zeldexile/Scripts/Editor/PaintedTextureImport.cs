using UnityEditor;
using UnityEngine;

namespace Zeldexile.EditorTools
{
    /// <summary>
    /// The painted colour of people, creatures and fish, and the art of the opening. The importer's default squeezes them in
    /// blocks of 4 x 4 that show on a fine screen, and blurs a cheek or a flank seen from the side. The heroes have rules of
    /// their own (KayaTextureImport).
    /// </summary>
    public sealed class PaintedTextureImport : AssetPostprocessor
    {
        private const string Root = "Assets/Zeldexile/Resources/";

        /// <summary>Raise it when the settings below change, so the textures are imported again.</summary>
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (!assetPath.EndsWith(".png") || !assetPath.StartsWith(Root)) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath == Root + "Exzel.png")
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.filterMode = FilterMode.Trilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }

            var painted = assetPath.StartsWith(ModelImportSettings.VillagersFolder) || assetPath.StartsWith(Root + "World/Peixes/") || assetPath == Root + "World/Lapa/pinturas.png";
            foreach (var creature in new[] { "bugio", "cachorro", "cavalo", "flamirubu", "mapinguari", "troll", "vaca" })
                painted |= assetPath.StartsWith(ModelImportSettings.SkinnedFolder + "/" + creature + "_");
            if (!painted) return;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
