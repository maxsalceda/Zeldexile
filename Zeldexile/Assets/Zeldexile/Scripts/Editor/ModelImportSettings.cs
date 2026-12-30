using UnityEditor;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;

namespace Zeldexile.EditorTools
{
    /// <summary>
    /// Import rules for the models built by Tools/Blender/build_models.py:
    /// meters 1:1, flat normals kept, no materials (the game assigns them by "@slot" name), no animation.
    /// </summary>
    public sealed class ModelImportSettings : AssetPostprocessor
    {
        public const string ModelsFolder = "Assets/Zeldexile/Resources/Models";

        /// <summary>Skinned models (the Meshy hero): bones and skin weights kept, the game poses the bones itself.</summary>
        public const string SkinnedFolder = ModelsFolder + "/Skinned";

        /// <summary>People of the valley: humanoid avatars, so one set of clips moves every body.</summary>
        public const string VillagersFolder = SkinnedFolder + "/Moradores";
        private const string VillagerClips = VillagersFolder + "/clipes_moradores.fbx";

        /// <summary>A file of one of the heroes made for the game: kaya.fbx, kaya_vaqueiro.fbx, anahi_olhos_cor.png.</summary>
        internal static bool OfHero(string path)
        {
            foreach (var hero in HeroModel.All)
            {
                var name = SkinnedFolder + "/" + hero.Id;
                if (path.StartsWith(name + ".") || path.StartsWith(name + "_")) return true;
            }

            return false;
        }

        /// <summary>The two bodies every human is made on (Tools/CorpoBase), and whatever is made to be hung on them.</summary>
        internal static bool OfBase(string path, out bool body)
        {
            body = false;
            foreach (var file in new[] { VillagerLook.Woman, VillagerLook.Man })
            {
                if (path == VillagersFolder + "/" + file + ".fbx") return body = true;
                if (path.StartsWith(VillagersFolder + "/" + file + "_")) return true;
            }

            return false;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelsFolder)) return;
            var importer = (ModelImporter)assetImporter;
            var based = OfBase(assetPath, out var body);
            if (assetPath.StartsWith(VillagersFolder) && (!based || body))
            {
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.bakeAxisConversion = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = assetPath == VillagerClips;
                importer.animationCompression = ModelImporterAnimationCompression.Optimal;
                importer.optimizeGameObjects = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importVisibility = false;
                // The only shape is the jaw of the speaker.
                importer.importBlendShapes = assetPath != VillagerClips;
                // Faces keep the smooth light they were given: normals read from the shapes come out broken, in blotches that show with each mood.
                importer.importBlendShapeNormals = ModelImporterNormals.None;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.None;
                // The skin under the clothes of a base is left out triangle by triangle, and the bones of its small muscles are thinner than a millimetre.
                importer.isReadable = body;
                importer.addCollider = false;
                return;
            }
            if (assetPath.StartsWith(SkinnedFolder))
            {
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.bakeAxisConversion = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                // Generic keeps the skinned mesh and its bone transforms. Only the clips under Animacoes are read
                // (MotionClip samples them); the models' own clips are not.
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = assetPath.Contains("/Animacoes/");
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.optimizeGameObjects = false;
                importer.importCameras = false;
                importer.importLights = false;
                // Only the heroes and their armour bring shapes: how clothes lie with an arm or a thigh up
                // (Tools/Kaya/k52d_corretivos.py, vq_exporta.py) and the expressions of a modelled face. Their normals
                // come from the file: worked out again here, they would open the seams between the meshes.
                importer.importBlendShapes = OfHero(assetPath) || based;
                importer.importBlendShapeNormals = ModelImporterNormals.Import;
                importer.importVisibility = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.None;
                // SkinnedHero reads the skin weights to repair the Meshy bindposes.
                importer.isReadable = true;
                importer.addCollider = false;
                return;
            }

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            // Nature models are merged into instanced meshes at runtime, which needs their vertex data.
            importer.isReadable = assetPath.StartsWith(ModelsFolder + "/Nature");
            importer.addCollider = false;
        }

        /// <summary>The takes of the villagers: named after the action, always looping, never moving the body by themselves.</summary>
        private void OnPreprocessAnimation()
        {
            if (assetPath != VillagerClips) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
                clip.loopTime = true;
                clip.loopPose = true;
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
            }

            importer.clipAnimations = clips;
        }

        /// <summary>Also called from the command line after the Blender script runs.</summary>
        [MenuItem("Exzel/Reimportar modelos do Blender")]
        public static void Reimport()
        {
            AssetDatabase.ImportAsset(ModelsFolder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            Debug.Log("Exzel: modelos reimportados.");
        }
    }
}
