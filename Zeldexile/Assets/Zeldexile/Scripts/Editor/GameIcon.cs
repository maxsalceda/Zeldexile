using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Zeldexile.EditorTools
{
    /// <summary>Puts the pictures drawn by Tools/make_icon.py on the executable, one per size, uncompressed.</summary>
    public sealed class GameIcon : AssetPostprocessor
    {
        private const string Folder = "Assets/Zeldexile/Icone/";

        public static void Apply()
        {
            var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            var icons = sizes.Select(size => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}exzel_{size}.png")).ToArray();
            for (var i = 0; i < sizes.Length; i++)
                if (icons[i] == null) Debug.LogWarning($"Exzel: falta o ícone de {sizes[i]} px em {Folder}");
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.isReadable = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
