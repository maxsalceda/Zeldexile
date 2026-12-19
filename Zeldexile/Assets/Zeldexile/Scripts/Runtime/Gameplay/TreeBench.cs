using System;
using System.Collections;
using System.Text;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot dir/arvores.png -zxarvores": the valley's trees, 1600 x 900. Every model stands on a level stage 40 m
    /// above the land: each species in a row, close views of crown, limbs and foot, and the four versions of a tree
    /// side by side. Then trees where they grow, at eye height, by day, at sunset and at night. Triangles of every
    /// version go to the log (ZXARVORES).
    /// </summary>
    public static class TreeBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxarvores", Run);

        private static readonly string[] Models =
        {
            "arvore_copa_0", "arvore_copa_1", "arvore_copa_2", "laranjeira_0", "laranjeira_1", "laranjeira_2", "laranjeira_3",
            "pereira_0", "pereira_1", "pereira_2", "pereira_3", "cipreste_0", "cipreste_1", "arbusto_0", "arbusto_1", "arbusto_2", "ramada_0", "ramada_1", "ramada_2"
        };

        private static IEnumerator Run(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var main = Camera.main;
            var sky = AtmosphereController.Current;
            if (world == null || main == null || sky == null)
            {
                Debug.LogError("ZXARVORES needs ValeInicial.");
                Application.Quit(1);
                yield break;
            }

            var table = new StringBuilder("ZXARVORES triangulos colado/perto/meio/longe/horizonte\n");
            foreach (var model in Models)
            {
                table.Append(model);
                foreach (var level in new[] { "_perto", "", "_meio", "_lod", "_longe" })
                    table.Append(' ').Append(NatureMeshes.Get(model + level).GetIndexCount(0) / 3);
                table.Append('\n');
            }
            Debug.Log(table.ToString());

            // Props are submitted for the main camera to every camera; here only RenderFor draws them.
            world.Nature.enabled = false;
            sky.Set(10f, WeatherKind.Clear);
            yield return new WaitForSecondsRealtime(0.5f);
            var cam = UnityEngine.Object.Instantiate(main.gameObject).GetComponent<Camera>();
            foreach (var b in cam.GetComponents<MonoBehaviour>())
                if (b.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(b);
            foreach (var l in cam.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(l);
            cam.enabled = false;
            cam.farClipPlane = 3000f;
            yield return null;
            var rt = new RenderTexture(1600, 900, 24);
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);

            void Save(string id, Vector3 eye, Vector3 target, float fov)
            {
                cam.fieldOfView = fov;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                cam.targetTexture = rt;
                world.RenderFor(cam);
                cam.targetTexture = null;
                var active = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                RenderTexture.active = active;
                System.IO.File.WriteAllBytes(stem + "-" + id + ".png", tex.EncodeToPNG());
            }

            IEnumerator Field(string id, float u, float v, float above, float yaw, float pitch, float fov)
            {
                var eye = world.WorldAt(u, v, above);
                Save(id, eye, eye + Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward, fov);
                yield return null;
            }

            IEnumerator Places(string when)
            {
                foreach (var s in world.Data.shots)
                    if (s.id == "entrada" || s.id == "bosque" || s.id == "pomar_lago" || s.id == "mirante" || s.id == "arvore_ancia" || s.id == "vale_amplo")
                        yield return Field(when + "-" + s.id, s.u, s.v, s.above, s.yaw, s.pitch, s.fov);
            }

            yield return Places("dia");
            // The ancient tree from where the land lets it be seen.
            var elder = world.WorldAt(365f, 470f, 34f);
            foreach (var (id, u, v, above) in new[] { ("pico", 512f, 890f, 2.2f), ("mirante-vale", 540f, 772f, 2.2f), ("enseada", 632f, 326f, 2.2f), ("leste", 960f, 610f, 2.2f), ("entrada", 503f, 116f, 2.2f) })
            {
                var eye = world.WorldAt(u, v, above);
                Save("vista-" + id, eye, elder, 55f);
                yield return null;
            }
            sky.Set(17.3f, WeatherKind.Clear);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Places("tarde");
            sky.Set(22f, WeatherKind.Clear);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Places("noite");

            sky.Set(10f, WeatherKind.Clear);
            yield return new WaitForSecondsRealtime(0.6f);
            var floor = world.Origin + new Vector3(500f, 130f, 500f);
            var stage = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stage.transform.position = floor + Vector3.down * 0.5f;
            stage.transform.localScale = new Vector3(300f, 1f, 120f);
            var paint = new Material(Shader.Find("Zeldexile/Foliage")) { color = new Color(0.40f, 0.62f, 0.24f) };
            stage.GetComponent<Renderer>().sharedMaterial = paint;

            void Stand(string model, float x, float z, string level = "", float yaw = 0f)
            {
                var kind = world.Nature.AddKind(new InstancedNature.Kind
                {
                    Name = model + level, Near = NatureMeshes.Get(model + level),
                    Mid = level == "" ? NatureMeshes.Get(model + "_meio") : null, MidDistance = 60f,
                    Close = level == "" ? NatureMeshes.Get(model + "_perto") : null, Outline = false, LodDistance = 9999f,
                    Painted = level == "" || level == "_meio"
                });
                world.Nature.Add(kind, Matrix4x4.TRS(floor + new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one), 14f);
            }

            for (var i = 0; i < 3; i++) Stand("arvore_copa_" + i, -120f + i * 13f, 0f);
            for (var i = 0; i < 4; i++) Stand("laranjeira_" + i, -70f + i * 6f, 0f);
            for (var i = 0; i < 4; i++) Stand("pereira_" + i, -35f + i * 6f, 0f);
            for (var i = 0; i < 2; i++) Stand("cipreste_" + i, i * 7f, 0f);
            for (var i = 0; i < 3; i++) Stand("arbusto_" + i, 14f + i * 3.2f, -3f);
            // The ancient tree gets a level of its own: nothing else fits beside it.
            var glade = floor + new Vector3(0f, 0f, 400f);
            var meadow = UnityEngine.Object.Instantiate(stage, glade + Vector3.down * 0.5f, Quaternion.identity);
            meadow.transform.localScale = new Vector3(300f, 1f, 300f);
            AncientTree.Plant(stage.transform.parent != null ? stage.transform.parent : meadow.transform, world.Nature, glade, Vector3.back, (x, z) => glade.y);
            var steps = new[] { "", "_meio", "_lod", "_longe" };
            for (var i = 0; i < 4; i++)
            {
                Stand("arvore_copa_0", 75f + i * 11f, 0f, steps[i]);
                Stand("pereira_1", 75f + i * 6f, 30f, steps[i]);
                Stand("cipreste_0", 105f + i * 7f, 30f, steps[i]);
            }

            Vector3 S(float x, float y, float z) => floor + new Vector3(x, y, z);
            var views = new (string, Vector3, Vector3, float)[]
            {
                ("frondosas", S(-107f, 3f, -24f), S(-107f, 5f, 0f), 50f),
                ("frondosa-perto", S(-116f, 1.7f, -8f), S(-119f, 4.6f, 0f), 55f),
                ("frondosa-copa", S(-101f, 8f, -8.5f), S(-107f, 7.5f, 0f), 45f),
                ("frondosa-pe", S(-92.6f, 1.5f, -3.4f), S(-94f, 0.9f, 0f), 50f),
                ("frondosa-debaixo", S(-96f, 1.5f, -2.2f), S(-94f, 6.5f, 0.5f), 65f),
                ("laranjeiras", S(-61f, 2f, -13f), S(-61f, 2.6f, 0f), 50f),
                ("laranjeira-perto", S(-62f, 1.6f, -4.2f), S(-64f, 3.1f, 0f), 50f),
                ("pereiras", S(-26f, 2f, -13f), S(-26f, 2.8f, 0f), 50f),
                ("pereira-perto", S(-27f, 1.6f, -4.2f), S(-29f, 3.1f, 0f), 50f),
                ("ciprestes", S(3.5f, 3f, -17f), S(3.5f, 5.6f, 0f), 50f),
                ("cipreste-perto", S(1.5f, 1.7f, -5f), S(0f, 4f, 0f), 55f),
                ("arbustos", S(17f, 1.5f, -9f), S(17f, 0.5f, -3f), 45f),
                ("ancia", S(30f, 8f, 290f), S(0f, 34f, 400f), 50f),
                ("ancia-rosto", S(7f, 1.7f, 372f), S(0f, 10.5f, 400f), 55f),
                ("ancia-rosto-lado", S(-17f, 1.7f, 383f), S(0f, 8.5f, 400f), 55f),
                ("ancia-raizes", S(21f, 2.2f, 380f), S(5f, 1.5f, 398f), 55f),
                ("ancia-debaixo", S(9f, 1.7f, 384f), S(6f, 42f, 400f), 65f),
                ("ancia-copa", S(30f, 60f, 350f), S(10f, 52f, 385f), 50f),
                ("ancia-longe", S(60f, 20f, 80f), S(0f, 30f, 400f), 30f),
                ("laranjeira-fruto", S(-62f, 1.6f, -4.2f), S(-65.6f, 3.1f, -1.2f), 18f),
                ("pereira-fruto", S(-27f, 1.6f, -4.2f), S(-28.5f, 4.45f, 0f), 16f),
                ("niveis-frondosa", S(91.5f, 4f, -32f), S(91.5f, 5f, 0f), 50f),
                ("niveis-pomar", S(102f, 4f, 2f), S(102f, 4f, 30f), 60f),
            };
            foreach (var (id, eye, target, fov) in views)
            {
                Save(id, eye, target, fov);
                yield return null;
            }

            // The step between versions as it is seen: each pair at the distance where one replaces the other.
            Save("troca-45m", S(80.5f, 5f, -45f), S(80.5f, 5f, 0f), 18f);
            Save("troca-150m", S(91.5f, 8f, -150f), S(91.5f, 5f, 0f), 12f);
            yield return null;

            sky.Set(17.3f, WeatherKind.Clear);
            yield return new WaitForSecondsRealtime(0.6f);
            Save("tarde-frondosas", S(-107f, 3f, -24f), S(-107f, 5f, 0f), 50f);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
