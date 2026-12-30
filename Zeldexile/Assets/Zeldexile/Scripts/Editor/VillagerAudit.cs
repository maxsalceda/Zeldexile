using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Zeldexile.EditorTools
{
    /// <summary>
    /// Checks the villagers after an import: every avatar must be a valid humanoid, every clip must exist, and a sheet
    /// of poses (one row per body, one column per clip) goes to Builds/moradores/_unity.png.
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod Zeldexile.EditorTools.VillagerAudit.Run
    /// </summary>
    public static class VillagerAudit
    {
        private const int W = 230, H = 300;

        public static void Run()
        {
            AssetDatabase.Refresh();
            var bodies = AssetDatabase.FindAssets("t:Model", new[] { ModelImportSettings.VillagersFolder }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.Contains("clipes_")).OrderBy(p => p).ToArray();
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelImportSettings.VillagersFolder + "/clipes_moradores.fbx").OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__")).OrderBy(c => c.name).ToArray();
            foreach (var c in clips) Debug.Log($"[mor] clipe {c.name} {c.length:0.00}s humano {c.isHumanMotion} laco {c.isLooping} velocidade {c.averageSpeed}");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var sun = new GameObject("sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.62f, 0.66f);
            var cam = new GameObject("camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.66f);
            cam.orthographic = true;
            cam.orthographicSize = 1.12f;
            cam.transform.rotation = Quaternion.Euler(6f, 205f, 0f);
            cam.transform.position = new Vector3(0f, 0.92f, 0f) - cam.transform.forward * 6f;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var sheet = new Texture2D(W * (clips.Length + 1), H * bodies.Length, TextureFormat.RGB24, false);
            var bad = 0;
            for (var row = 0; row < bodies.Length; row++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(bodies[row]);
                var avatar = AssetDatabase.LoadAllAssetsAtPath(bodies[row]).OfType<Avatar>().FirstOrDefault();
                var ok = avatar != null && avatar.isValid && avatar.isHuman;
                // The joints of our own (zx_) must stay out of the humanoid: a clip that knows nothing of them would pose them.
                var strange = avatar == null ? "" : string.Join(", ", avatar.humanDescription.human.Where(h => h.boneName.StartsWith("zx_")).Select(h => h.humanName + "=" + h.boneName));
                if (strange != "") Debug.Log($"[mor] {Path.GetFileName(bodies[row])} mapeou {strange}");
                if (!ok) bad++;
                Debug.Log($"[mor] {Path.GetFileName(bodies[row])} avatar {(ok ? "ok" : "RUIM")} malhas " + string.Join(", ",
                    prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s => $"{s.name} {s.sharedMesh.triangles.Length / 3}t {s.sharedMesh.blendShapeCount}f {s.bones.Length}o {s.localBounds.size}")));
                var go = Object.Instantiate(prefab);
                // A skinned mesh is posed once per frame only; the sheet needs many poses in one, so each is baked.
                var pose = new Mesh();
                var still = new GameObject("pose");
                still.AddComponent<MeshFilter>().sharedMesh = pose;
                still.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Unlit/Texture"))
                {
                    mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(bodies[row].Replace(".fbx", "_cor.png"))
                };
                SkinnedMeshRenderer skin = null;
                foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    s.enabled = false;
                    if (!s.name.Contains("_lod")) skin = s;
                }

                void Shoot()
                {
                    skin.BakeMesh(pose, true);
                    still.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                    still.transform.localScale = skin.transform.lossyScale;
                    cam.Render();
                }

                var animator = go.GetComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                for (var col = 0; col <= clips.Length; col++)
                {
                    if (col > 0 && ok)
                    {
                        var graph = PlayableGraph.Create("prova");
                        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                        var p = AnimationClipPlayable.Create(graph, clips[col - 1]);
                        p.SetApplyFootIK(true);
                        AnimationPlayableOutput.Create(graph, "o", animator).SetSourcePlayable(p);
                        p.SetTime(clips[col - 1].length * 0.42f);
                        graph.Evaluate(0f);
                        if (row == 0 || row == 7)
                        {
                            var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
                            var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                            Debug.Log($"[mor] {prefab.name} {clips[col - 1].name} quadril {hips} pe {foot}");
                        }

                        Shoot();
                        graph.Destroy();
                    }
                    else Shoot();

                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, W, H), W * col, H * (bodies.Length - 1 - row));
                }

                Object.DestroyImmediate(go);
                Object.DestroyImmediate(still);
            }

            RenderTexture.active = null;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/moradores"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "_unity.png"), sheet.EncodeToPNG());
            Debug.Log($"[mor] {bodies.Length} corpos, {clips.Length} clipes, {bad} ruins");
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 && clips.Length == 15 ? 0 : 1);
        }
    }
}
