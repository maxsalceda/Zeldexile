using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.EditorTools
{
    /// <summary>Windows test build. Output: D:\19 - Zeldexile\Builds\Windows\Exzel.exe</summary>
    public static class WindowsBuild
    {
        /// <summary>"-zxsaida path" builds elsewhere, for checks while the game is open.</summary>
        private static string Output
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                var i = System.Array.IndexOf(args, "-zxsaida");
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : "../Builds/Windows/Exzel.exe";
            }
        }

        private const string StampPath = "Assets/Zeldexile/Resources/" + Zeldexile.UI.TestBuildMark.Resource + ".txt";

        /// <summary>"-zxbeta" marks the build as one for testers: a line in English at the foot of the screen, with version and date.</summary>
        private static void Stamp()
        {
            AssetDatabase.DeleteAsset(StampPath);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxbeta") < 0) return;
            var day = System.DateTime.Now.ToString("MMMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);
            System.IO.File.WriteAllText(StampPath, $"TEST BUILD  \u00b7  Version {PlayerSettings.bundleVersion}  \u00b7  {day}");
            AssetDatabase.ImportAsset(StampPath, ImportAssetOptions.ForceSynchronousImport);
        }

        [MenuItem("Exzel/Gerar build Windows")]
        public static void Build()
        {
            PrototypeSceneBuilder.Build();
            BuildFromSavedScenes();
        }

        /// <summary>
        /// The game opens in Direct3D 11. In Direct3D 12 the video card stopped answering (887a0006, device hung) in 3 of
        /// 10 runs on 21/12/2026, at the same cost per frame. Direct3D 12 is still in the build: -force-d3d12 tries it.
        /// </summary>
        internal static void UseDirect3D11()
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
        }

        /// <summary>Same build, from the scenes as they are saved (nothing is regenerated).</summary>
        [MenuItem("Exzel/Gerar build Windows (cenas salvas)")]
        public static void BuildFromSavedScenes()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(RegionSceneBuilder.ScenePath) == null) RegionSceneBuilder.Build();
            RegionSceneBuilder.EnsureMaterials();
            RegionSceneBuilder.AddToBuild();

            UseDirect3D11();
            PlayerSettings.productName = "Exzel";
            PlayerSettings.companyName = "Exzel";
            GameIcon.Apply();
            PlayerSettings.bundleVersion = "0.1.0";
            // The game opens on the whole monitor at its own resolution; DisplaySettings keeps what the player chooses instead.
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            // Bodies are bent on the graphics card. Bent by the processor, 22 MB of vertices crossed to the card every frame
            // and it read them from there in each pass: 6 of the 10 ms of a frame in the camp.
            PlayerSettings.meshDeformation = MeshDeformation.GPUBatched;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            // Another window in front never freezes the journey (UI/WindowFocus.cs).
            PlayerSettings.runInBackground = true;

            Stamp();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Zeldexile/Scenes/Abertura.unity", RegionSceneBuilder.ScenePath, PrototypeSceneBuilder.ScenePath, PrototypeSceneBuilder.ShowcasePath },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            AssetDatabase.DeleteAsset(StampPath);

            var summary = report.summary;
            Debug.Log($"Exzel build: {summary.result}, {summary.totalErrors} erro(s), {summary.totalSize / (1024 * 1024)} MB em {summary.outputPath}");
            if (Application.isBatchMode && summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
            if (summary.result == BuildResult.Succeeded) ItemCatalogue.Follow(summary.outputPath);
        }
    }
}
