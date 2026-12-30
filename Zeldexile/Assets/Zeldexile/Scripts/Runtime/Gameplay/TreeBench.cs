using System;
using System.Collections;
using System.Collections.Generic;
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
    /// version go to the log (ZXARVORES). The rest of the species (TreeSpecies) stand on a second stage, higher up:
    /// "flora-<grupo>" by families, "flora-<arvore>-perto|copa|pe" from close and "flora-niveis-<arvore>" with the
    /// four versions side by side. "-zxparte flora" saves only these.
    /// </summary>
    public static class TreeBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxarvores", Run);

        private static readonly string[] Shrubs = { "arbusto_0", "arbusto_1", "arbusto_2" };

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

            var table = new StringBuilder("ZXARVORES triangulos colado/perto/meio/longe/horizonte e altura\n");
            var models = new List<string>(TreeSpecies.Models());
            models.AddRange(Shrubs);
            foreach (var model in models)
            {
                table.Append(model);
                foreach (var level in new[] { "_perto", "", "_meio", "_lod", "_longe" })
                    table.Append(' ').Append(NatureMeshes.Get(model + level).GetIndexCount(0) / 3);
                table.Append(' ').Append(NatureMeshes.Get(model).bounds.max.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(" m\n");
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

            var args = Environment.GetCommandLineArgs();
            var part = Array.IndexOf(args, "-zxparte");
            var only = part >= 0 && part + 1 < args.Length ? args[part + 1] : null;
            var flora = only != null && only.Contains("flora");
            if (!flora) yield return Places("dia");
            // The ancient tree from where the land lets it be seen.
            var elder = world.WorldAt(365f, 470f, 34f);
            foreach (var (id, u, v, above) in new[] { ("pico", 512f, 890f, 2.2f), ("mirante-vale", 540f, 772f, 2.2f), ("enseada", 632f, 326f, 2.2f), ("leste", 960f, 610f, 2.2f), ("entrada", 503f, 116f, 2.2f) })
            {
                if (flora) break;
                var eye = world.WorldAt(u, v, above);
                Save("vista-" + id, eye, elder, 55f);
                yield return null;
            }
            if (!flora)
            {
                sky.Set(17.3f, WeatherKind.Clear);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Places("tarde");
                sky.Set(22f, WeatherKind.Clear);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Places("noite");
            }

            sky.Set(10f, WeatherKind.Clear);
            yield return new WaitForSecondsRealtime(0.6f);
            var floor = world.Origin + new Vector3(500f, 130f, 500f);
            var stage = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stage.transform.position = floor + Vector3.down * 0.5f;
            stage.transform.localScale = new Vector3(300f, 1f, 120f);
            var paint = new Material(Shader.Find("Zeldexile/Foliage")) { color = new Color(0.40f, 0.62f, 0.24f) };
            stage.GetComponent<Renderer>().sharedMaterial = paint;

            void Stand(string model, float x, float z, string level = "", float yaw = 0f, float y = 0f)
            {
                var leaves = TreeSpecies.OfModel(model)?.Leaves;
                var painted = level == "" || level == "_meio";
                var kind = world.Nature.AddKind(new InstancedNature.Kind
                {
                    Name = model + level, Near = NatureMeshes.Get(model + level),
                    Mid = level == "" ? NatureMeshes.Get(model + "_meio") : null, MidDistance = 60f,
                    Close = level == "" ? NatureMeshes.Get(model + "_perto") : null, Outline = false, LodDistance = 9999f,
                    Painted = painted, Paint = painted && leaves != null ? world.LeavesOf(leaves) : null
                });
                world.Nature.Add(kind, Matrix4x4.TRS(floor + new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one), 14f);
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

            // The second stage: every other species in a single line, by families, then some of them version by version.
            const float deckUp = 80f, deckBack = -300f;
            var deck = UnityEngine.Object.Instantiate(stage, floor + new Vector3(0f, deckUp - 0.5f, deckBack), Quaternion.identity);
            deck.transform.localScale = new Vector3(1500f, 1f, 110f);
            Vector3 D(float x, float y, float z) => floor + new Vector3(x, deckUp + y, deckBack + z);
            var floraViews = new List<(string, Vector3, Vector3, float)>();
            var placed = new Dictionary<string, float>();
            var cursor = -735f;
            void Frame(string id, float from, float to, float tall)
            {
                var middle = (from + to) * 0.5f;
                var back = Mathf.Max(((to - from) * 0.5f + 1.5f) / 0.8f, tall * 1.22f);
                floraViews.Add((id, D(middle, tall * 0.42f, -back), D(middle, tall * 0.47f, 0f), 50f));
            }

            void Group(string id, float gap, float tall, params string[] names)
            {
                var from = cursor;
                foreach (var model in names)
                {
                    cursor += gap * 0.5f;
                    Stand(model, cursor, deckBack, "", 0f, deckUp);
                    placed[model] = cursor;
                    cursor += gap * 0.5f;
                }

                Frame("flora-" + id, from, cursor, tall);
                cursor += 10f;
            }

            void Versions(string model, float gap, float tall)
            {
                var from = cursor;
                foreach (var level in new[] { "", "_meio", "_lod", "_longe" })
                {
                    cursor += gap * 0.5f;
                    Stand(model, cursor, deckBack, level, 0f, deckUp);
                    cursor += gap * 0.5f;
                }

                Frame("flora-niveis-" + model, from, cursor, tall);
                // Each pair from where the game trades one for the other.
                floraViews.Add(("flora-troca45-" + model, D(from + gap, tall * 0.5f, -45f), D(from + gap, tall * 0.5f, 0f), 2.2f * tall));
                floraViews.Add(("flora-troca150-" + model, D(from + gap * 2f, tall * 0.5f, -150f), D(from + gap * 2f, tall * 0.5f, 0f), 0.75f * tall));
                cursor += 10f;
            }

            void Close(string id, string model, Vector3 eye, Vector3 target, float fov)
            {
                var x = placed[model];
                floraViews.Add(("flora-" + id, D(x + eye.x, eye.y, eye.z), D(x + target.x, target.y, target.z), fov));
            }

            Group("ipes", 12f, 8.5f, "ipe_rosa_0", "ipe_rosa_1", "ipe_amarelo_0", "ipe_amarelo_1");
            Group("floridas", 13f, 8.5f, "jacaranda_0", "jacaranda_1", "flamboyant_0", "flamboyant_1", "quaresmeira_0");
            Group("novas", 15f, 13f, "paineira_0", "paineira_1", "sapucaia_0", "manaca_0");
            Group("gigantes", 20f, 21f, "figueira_0", "jequitiba_0", "jequitiba_1");
            Group("altas", 14f, 15f, "mangueira_0", "mangueira_1", "araucaria_0", "araucaria_1");
            Group("claras", 9f, 10f, "embauba_0", "embauba_1", "chorao_0", "chorao_1", "arvore_seca_0", "arvore_seca_1");
            Group("baixas", 9f, 6.5f, "cajueiro_0", "cajueiro_1", "jabuticabeira_0");
            Group("palmeiras", 9f, 13f, "coqueiro_0", "coqueiro_1", "coqueiro_2", "buriti_0", "buriti_1", "jucara_0", "jucara_1");
            Group("touceiras", 7f, 9f, "bananeira_0", "bananeira_1", "samambaiacu_0", "samambaiacu_1", "bambu_0", "bambu_1");
            Versions("ipe_rosa_0", 11f, 8f);
            Versions("mangueira_0", 13f, 11f);
            Versions("paineira_0", 16f, 14f);
            Versions("cajueiro_0", 11f, 6f);
            Versions("arvore_seca_0", 8f, 6.4f);
            Versions("chorao_0", 10f, 8f);
            Versions("coqueiro_1", 10f, 13f);
            Versions("bambu_1", 7f, 9f);
            Versions("embauba_0", 7f, 9f);
            Versions("araucaria_0", 9f, 13f);
            Close("ipe-perto", "ipe_rosa_0", new Vector3(-3.5f, 1.7f, -9f), new Vector3(0f, 4.6f, 0f), 55f);
            Close("ipe-copa", "ipe_rosa_1", new Vector3(5f, 6.5f, -7.5f), new Vector3(0f, 6f, 0f), 42f);
            Close("ipe-debaixo", "ipe_rosa_1", new Vector3(1.6f, 1.5f, -2.2f), new Vector3(0f, 7f, 0.5f), 65f);
            Close("ipe-flor", "ipe_rosa_0", new Vector3(-2.5f, 2.2f, -4.5f), new Vector3(-1.2f, 3.6f, -1.6f), 24f);
            Close("ipe-amarelo-perto", "ipe_amarelo_1", new Vector3(3f, 1.7f, -9f), new Vector3(0f, 5.2f, 0f), 55f);
            Close("jacaranda-perto", "jacaranda_0", new Vector3(-3.5f, 1.7f, -10f), new Vector3(0f, 5.2f, 0f), 55f);
            Close("flamboyant-perto", "flamboyant_0", new Vector3(-4f, 1.7f, -11f), new Vector3(0f, 4.2f, 0f), 60f);
            Close("figueira-pe", "figueira_0", new Vector3(5f, 1.7f, -7.5f), new Vector3(0f, 2.2f, 0f), 60f);
            Close("jequitiba-pe", "jequitiba_0", new Vector3(3f, 1.7f, -6f), new Vector3(0f, 6f, 0f), 65f);
            Close("mangueira-perto", "mangueira_0", new Vector3(-4f, 1.7f, -11f), new Vector3(0f, 4.6f, 0f), 58f);
            Close("manaca-perto", "manaca_0", new Vector3(-3f, 1.6f, -8f), new Vector3(0f, 2.4f, 0f), 55f);
            Close("paineira-pe", "paineira_0", new Vector3(3.5f, 1.7f, -6f), new Vector3(0f, 3.4f, 0f), 62f);
            Close("seca-perto", "arvore_seca_0", new Vector3(-2f, 1.7f, -6.5f), new Vector3(0f, 3f, 0f), 58f);
            Close("araucaria-copa", "araucaria_0", new Vector3(7f, 7f, -11f), new Vector3(0f, 9f, 0f), 45f);
            Close("embauba-copa", "embauba_0", new Vector3(3f, 4.5f, -6f), new Vector3(0f, 7f, 0f), 45f);
            Close("chorao-perto", "chorao_0", new Vector3(-3f, 1.7f, -9.5f), new Vector3(0f, 3.6f, 0f), 55f);
            Close("chorao-dentro", "chorao_1", new Vector3(1.2f, 1.6f, -1.6f), new Vector3(-2f, 3f, 3f), 65f);
            Close("cajueiro-perto", "cajueiro_0", new Vector3(-3f, 1.6f, -8f), new Vector3(0f, 2.4f, 0f), 55f);
            Close("jabuticaba-tronco", "jabuticabeira_0", new Vector3(1f, 1.1f, -2.1f), new Vector3(0f, 1f, 0f), 42f);
            Close("coqueiro-perto", "coqueiro_0", new Vector3(-4f, 1.7f, -11f), new Vector3(0f, 5f, 0f), 60f);
            Close("coqueiro-copa", "coqueiro_1", new Vector3(5f, 7.5f, -8f), new Vector3(0f, 9.2f, 0f), 50f);
            Close("buriti-copa", "buriti_0", new Vector3(5f, 6f, -8f), new Vector3(0f, 7.6f, 0f), 50f);
            Close("jucara-copa", "jucara_0", new Vector3(3f, 7f, -6f), new Vector3(0f, 8.4f, 0f), 45f);
            Close("bananeira-perto", "bananeira_1", new Vector3(-1.5f, 1.6f, -5.5f), new Vector3(0f, 1.9f, 0f), 50f);
            Close("samambaiacu-perto", "samambaiacu_1", new Vector3(1.5f, 1.6f, -5.5f), new Vector3(0f, 2.3f, 0f), 50f);
            Close("bambu-perto", "bambu_1", new Vector3(-2.5f, 1.7f, -9f), new Vector3(0f, 4.5f, 0f), 58f);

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
                ("ancia-pe", S(7f, 1.7f, 372f), S(0f, 10.5f, 400f), 55f),
                ("ancia-lado", S(-17f, 1.7f, 383f), S(0f, 8.5f, 400f), 55f),
                ("ancia-raizes", S(24f, 2.2f, 378f), S(8f, 1.5f, 396f), 55f),
                ("ancia-debaixo", S(9f, 1.7f, 384f), S(6f, 42f, 400f), 65f),
                ("ancia-copa", S(30f, 60f, 350f), S(10f, 52f, 385f), 50f),
                ("ancia-longe", S(60f, 20f, 80f), S(0f, 30f, 400f), 30f),
                ("laranjeira-fruto", S(-62f, 1.6f, -4.2f), S(-65.6f, 3.1f, -1.2f), 18f),
                ("pereira-fruto", S(-27f, 1.6f, -4.2f), S(-28.5f, 4.45f, 0f), 16f),
                ("niveis-frondosa", S(91.5f, 4f, -32f), S(91.5f, 5f, 0f), 50f),
                ("niveis-pomar", S(102f, 4f, 2f), S(102f, 4f, 30f), 60f),
            };
            if (!flora)
            {
                foreach (var (id, eye, target, fov) in views)
                {
                    Save(id, eye, target, fov);
                    yield return null;
                }

                // The step between versions as it is seen: each pair at the distance where one replaces the other.
                Save("troca-45m", S(80.5f, 5f, -45f), S(80.5f, 5f, 0f), 18f);
                Save("troca-150m", S(91.5f, 8f, -150f), S(91.5f, 5f, 0f), 12f);
                yield return null;
            }

            foreach (var (id, eye, target, fov) in floraViews)
            {
                Save(id, eye, target, fov);
                yield return null;
            }

            sky.Set(17.3f, WeatherKind.Clear);
            yield return new WaitForSecondsRealtime(0.6f);
            if (!flora) Save("tarde-frondosas", S(-107f, 3f, -24f), S(-107f, 5f, 0f), 50f);
            foreach (var (id, eye, target, fov) in floraViews)
                if (id == "flora-ipes" || id == "flora-novas" || id == "flora-floridas" || id == "flora-palmeiras" || id == "flora-ipe-perto")
                    Save(id.Replace("flora-", "flora-tarde-"), eye, target, fov);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
