using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxink": the hero's contour line, measured in the build. Each view is rendered at
    /// 1920 x 1080 and saved three ways: path-name.png as it looks in play (the game camera's post processing),
    /// path-name-c.png without post processing, and path-name-m.png as data: R = contour pixels (the frame with
    /// and without the hull differ there), G = visible body, B = rest height band (1280..1480 mm), A = the line
    /// width weight of the mesh. path-name-d.png holds the body depth (16 bits over 16 m in RG). path-name-z.png shows
    /// where the head keeps its own line: R = its share, G = visible body, B = rest z (-160..+90 mm). For the skin,
    /// path-name-l.png holds the sun as the surface sees it (R = toon band, G = cast and cloud shadow, B = sky share
    /// of the shade fill, A = body skin weight), path-name-u.png the albedo UV and path-name-p.png the rest x and y
    /// (16 bits each, see HeroLightProbe).
    /// The views cover the play camera all around the hero, near and far, a rolled camera, a pose with the arms
    /// out, close-ups and a walk and a run seen from behind. path.csv lists them; path-malha.txt counts the
    /// vertices whose hull would open and path-tempo.txt times the hero's draw. path-malha.bin is the mesh itself.
    /// With "-zxinkretrato" it follows the first nine portraits of "-zxhero" instead, frame by frame at 1600 x 900,
    /// so each data image lines up with the screenshot of the same name, then the afternoon and night portraits and
    /// the hero turned toward the sun at three hours (sol10-, sol18- and sol23-).
    /// </summary>
    internal static class InkCapture
    {
        private static int Width = 1920, Height = 1080;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() => BuildCapture.Register("-zxink", Run);

        private readonly struct View
        {
            public readonly string Name;
            public readonly bool Orbit, Spread;
            public readonly float Yaw, Pitch, Distance, Height, Roll, Fov;

            public View(string name, bool orbit, bool spread, float yaw, float pitch, float distance, float height,
                float roll, float fov)
            {
                Name = name; Orbit = orbit; Spread = spread; Yaw = yaw; Pitch = pitch; Distance = distance;
                Height = height; Roll = roll; Fov = fov;
            }

            /// <summary>The play camera, over the shoulder as ThirdPersonCamera frames it; yaw 0 is behind the hero.</summary>
            public static View Play(string name, float yaw, bool spread = false, float pitch = 10.5f,
                float distance = 5.35f, float roll = 0f) =>
                new View(name, true, spread, yaw, pitch, distance, 1.7f, roll, 60f);

            /// <summary>A portrait lens aimed at a height on the body; yaw 0 faces the hero.</summary>
            public static View Close(string name, float yaw, float height, float distance, float pitch, bool spread = false) =>
                new View(name, false, spread, yaw, pitch, distance, height, 0f, 30f);
        }

        private static readonly View[] Views =
        {
            View.Play("jogo-000", 0f), View.Play("jogo-045", 45f), View.Play("jogo-090", 90f), View.Play("jogo-135", 135f),
            View.Play("jogo-180", 180f), View.Play("jogo-225", 225f), View.Play("jogo-270", 270f), View.Play("jogo-315", 315f),
            View.Play("perto-000", 0f, false, 10.5f, 1.2f), View.Play("perto-180", 180f, false, 10.5f, 1.2f),
            View.Play("medio-000", 0f, false, 10.5f, 2.6f), View.Play("medio-200", 200f, false, 10.5f, 2.6f),
            View.Play("longe-000", 0f, false, 10.5f, 12f), View.Play("longe-160", 160f, false, 10.5f, 12f),
            View.Play("alto-030", 30f, false, 48f), View.Play("baixo-200", 200f, false, -18f),
            View.Close("corpo-frente", 0f, 0.81f, 3.85f, 2f), View.Close("corpo-costas", 163f, 0.81f, 3.85f, 4f),
            View.Close("tronco", -28f, 1.22f, 1.7f, 4f), View.Close("maos", -62f, 0.82f, 1.1f, 13f),
            View.Close("botas", -17f, 0.19f, 1.44f, 16f),
            View.Play("bracos-000", 0f, true), View.Play("bracos-090", 90f, true), View.Play("bracos-180", 180f, true),
            View.Play("bracos-270", 270f, true), View.Play("bracos-rolo", 180f, true, 10.5f, 5.35f, 90f),
            View.Play("bracos-alto", 200f, true, 48f), View.Play("bracos-longe", 180f, true, 10.5f, 12f),
            View.Close("bracos-frente", 0f, 0.81f, 3.85f, 2f, true), View.Close("bracos-lado", -92f, 1.24f, 2.72f, 2f, true),
            View.Close("bracos-mao", 14f, 1.3f, 1.25f, 2f, true),
        };

        // BuildCapture.HeroSequence aims 0.08 m below the height it is given.
        private static readonly View[] Portraits =
        {
            View.Close("frente", 0f, 0.81f, 3.85f, 2f), View.Close("esquerda", -75f, 0.81f, 3.85f, 5f),
            View.Close("costas", 163f, 0.81f, 3.85f, 4f), View.Close("direita", 81f, 0.81f, 3.85f, 3f),
            View.Close("rosto", 0f, 1.48f, 0.97f, 1f), View.Close("perfil", -46f, 1.46f, 1.05f, 1f),
            View.Close("cinto", -62f, 0.82f, 1.66f, 13f), View.Close("bolsa", 124f, 0.94f, 1.9f, 8f),
            View.Close("botas", -17f, 0.19f, 1.44f, 16f),
        };

        // The hero's afternoon and night portraits, with the same frames and hours; the hero is unarmed here.
        private static readonly (View View, float Hour)[] Hours =
        {
            (View.Close("tarde", 24f, 1.31f, 1.86f, 3f), 17.8f), (View.Close("noite", -24f, 1.31f, 1.86f, 3f), 23f),
        };

        // In the valley's frames the hero's face is always in shade, so for the skin he also turns toward the sun
        // (or the moon), with the light 35 degrees off his left: face, neck and hands half lit, half in shade.
        private static readonly float[] SunHours = { 10f, 17.8f, 23f };
        private static readonly View[] SunViews =
        {
            View.Close("rosto", 0f, 1.48f, 0.97f, 1f), View.Close("busto", 25f, 1.22f, 1.7f, 3f),
            View.Close("maos", -62f, 0.82f, 1.66f, 13f), View.Play("jogo-150", 150f), View.Play("jogo-000", 0f),
        };

        private sealed class Stage
        {
            public RegionWorld World;
            public Transform Root;
            public SkinnedMeshRenderer Skin;
            public Material Paint, Probe, Light;
            public Camera Look, Plain;
            public RenderTexture Target;
            public Texture2D Lit, Bare, Data, Final, Mask, Head, Sun, Texel, Spot;
            public readonly List<Renderer> Gear = new();
            public readonly StringBuilder Csv = new StringBuilder(8192);
            public readonly StringBuilder Lights = new StringBuilder(4096);
            public string Stem;
        }

        private static IEnumerator Run(string path)
        {
            Time.captureFramerate = 30;
            Pilot.ScriptedMove = Vector2.zero;
            var portraits = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxinkretrato") >= 0;
            if (portraits) { Width = 1600; Height = 900; }
            for (var i = 0; i < 65; i++) yield return null;
            var world = RegionWorld.Current;
            var main = Camera.main;
            var motor = world != null ? world.Motor : null;
            var rig = motor != null ? motor.GetComponent<CharacterAnimator>()?.Rig : null;
            var locks = motor != null ? motor.GetComponentInChildren<HeroLocks>() : null;
            var probe = Shader.Find("Hidden/Zeldexile/HeroInkProbe");
            var light = Shader.Find("Hidden/Zeldexile/HeroLightProbe");
            if (rig == null || main == null || locks == null || probe == null || light == null)
            {
                Debug.LogError("Ink capture requires the valley hero, its camera and the probe shader.");
                Application.Quit(1);
                yield break;
            }

            if (motor.CameraRig != null) motor.CameraRig.enabled = false;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);

            var stage = new Stage
            {
                World = world, Root = motor.transform, Skin = locks.GetComponent<SkinnedMeshRenderer>(),
                Probe = new Material(probe), Light = new Material(light), Stem = Path.ChangeExtension(path, null),
                Target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32),
                Lit = new Texture2D(Width, Height, TextureFormat.RGBA32, false),
                Bare = new Texture2D(Width, Height, TextureFormat.RGBA32, false),
                Data = new Texture2D(Width, Height, TextureFormat.RGBA32, false),
                Final = new Texture2D(Width, Height, TextureFormat.RGB24, false),
                Mask = new Texture2D(Width, Height, TextureFormat.RGBA32, false),
                Head = new Texture2D(Width, Height, TextureFormat.RGBA32, false),
                Sun = new Texture2D(Width, Height, TextureFormat.RGBA32, false),
                Texel = new Texture2D(Width, Height, TextureFormat.RGBA32, false),
                Spot = new Texture2D(Width, Height, TextureFormat.RGBA32, false),
            };
            stage.Paint = stage.Skin.sharedMaterial;
            stage.Light.SetTexture("_MainTex", stage.Paint.GetTexture("_MainTex"));
            stage.Light.SetFloat("_BandOffset", stage.Paint.GetFloat("_BandOffset"));
            stage.Light.SetFloat("_BandSoftness", stage.Paint.GetFloat("_BandSoftness"));
            // Sword, shield and satchel would hide parts of the silhouette being measured.
            foreach (var renderer in motor.GetComponentsInChildren<Renderer>())
                if (renderer != stage.Skin && renderer.enabled) stage.Gear.Add(renderer);
            stage.Look = Copy(main, true);
            stage.Plain = Copy(main, false);
            stage.Csv.AppendLine("vista,orbita,bracos,yaw,pitch,rolo,distancia,fov,profundidade,pxPorMetro");
            File.WriteAllText(stage.Stem + "-malha.txt", Seams(stage.Skin.sharedMesh));
            Dump(stage.Skin, stage.Stem);
            var end = new WaitForEndOfFrame();
            if (portraits)
            {
                // Same frames, same lens and the same place for the game camera as the hero portraits.
                main.nearClipPlane = stage.Look.nearClipPlane = stage.Plain.nearClipPlane = 0.035f;
                main.fieldOfView = 30f;
                foreach (var view in Portraits)
                {
                    Place(main, stage.Root, view);
                    for (var i = 0; i < 9; i++) yield return null;
                    yield return end;
                    Shoot(stage, view, view.Name, true, true);
                }
                foreach (var (view, hour) in Hours)
                {
                    World.Atmosphere.AtmosphereController.Current?.Set(hour, WeatherKind.Clear);
                    Place(main, stage.Root, view);
                    for (var i = 0; i < 9; i++) yield return null;
                    yield return end;
                    Shoot(stage, view, view.Name, true, true);
                }
                var sky = World.Atmosphere.AtmosphereController.Current;
                var facing = stage.Root.rotation;
                foreach (var hour in SunHours)
                {
                    sky?.Set(hour, WeatherKind.Clear);
                    yield return null;
                    var toward = sky != null && sky.Sun != null ? -sky.Sun.transform.forward : Vector3.forward;
                    toward.y = 0f;
                    if (toward.sqrMagnitude > 1e-4f)
                        stage.Root.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, 35f, 0f) * toward.normalized);
                    foreach (var view in SunViews)
                    {
                        Place(main, stage.Root, view);
                        for (var i = 0; i < 9; i++) yield return null;
                        yield return end;
                        Shoot(stage, view, "sol" + Mathf.RoundToInt(hour) + "-" + view.Name, true, true);
                    }
                }
                stage.Root.rotation = facing;
                File.WriteAllText(stage.Stem + ".csv", stage.Csv.ToString());
                File.WriteAllText(stage.Stem + "-luz.txt", stage.Lights.ToString());
                Pilot.ScriptedMove = null;
                Time.captureFramerate = 0;
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
                yield break;
            }

            var pose = motor.gameObject.AddComponent<InkPose>();
            pose.Rig = rig;
            yield return null;

            foreach (var view in Views)
            {
                pose.Spread = view.Spread;
                for (var i = 0; i < 3; i++) yield return null;
                yield return end;
                Shoot(stage, view, view.Name, true, true);
            }

            // One stride of the walk and of the run from the play camera: the line must hold from frame to frame.
            pose.Spread = false;
            foreach (var (label, tilt, lead, frames) in new[] { ("andar", 0.5f, 45, 24), ("correr", 1f, 30, 16) })
            {
                Pilot.ScriptedMove = Vector2.right * tilt;
                for (var i = 0; i < lead; i++) yield return null;
                for (var i = 0; i < frames; i++)
                {
                    yield return null;
                    yield return end;
                    Shoot(stage, View.Play(label, 0f), label + "-" + i.ToString("D2"), i % 6 == 0, false);
                }
            }
            Pilot.ScriptedMove = Vector2.zero;
            File.WriteAllText(stage.Stem + ".csv", stage.Csv.ToString());

            for (var i = 0; i < 20; i++) yield return null;
            yield return end;
            File.WriteAllText(stage.Stem + "-tempo.txt", Timing(stage));
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        // A copy keeps the game camera's settings (and its post processing for the look) without moving the player's view.
        private static Camera Copy(Camera main, bool post)
        {
            var camera = Object.Instantiate(main.gameObject).GetComponent<Camera>();
            camera.name = post ? "Câmera do contorno" : "Câmera de medida do contorno";
            foreach (var behaviour in camera.GetComponents<MonoBehaviour>())
                if (!post || behaviour.GetType().Name != "PostProcessLayer") Object.Destroy(behaviour);
            foreach (var listener in camera.GetComponents<AudioListener>()) Object.Destroy(listener);
            camera.enabled = false;
            camera.nearClipPlane = 0.05f;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            if (!post)
            {
                // Eight-bit colour and no resolve: the data bytes must arrive untouched.
                camera.allowHDR = false;
                camera.allowMSAA = false;
            }
            return camera;
        }

        private static void Place(Camera camera, Transform root, View view)
        {
            camera.fieldOfView = view.Fov;
            if (view.Orbit)
            {
                var turn = Quaternion.Euler(view.Pitch, root.eulerAngles.y + view.Yaw, 0f);
                var wide = Mathf.InverseLerp(1.2f, 5f, view.Distance);
                var pivot = root.position + Vector3.up * view.Height + turn * Vector3.right * (0.6f * Mathf.Lerp(0.55f, 1f, wide));
                camera.transform.SetPositionAndRotation(pivot - turn * Vector3.forward * view.Distance,
                    turn * Quaternion.Euler(0f, 0f, view.Roll));
            }
            else
            {
                var focus = root.position + Vector3.up * view.Height;
                var turn = Quaternion.Euler(view.Pitch, root.eulerAngles.y + 180f + view.Yaw, 0f);
                camera.transform.SetPositionAndRotation(focus - turn * Vector3.forward * view.Distance, turn);
            }
        }

        private static void Render(Stage stage, Camera camera, Texture2D into)
        {
            var active = RenderTexture.active;
            camera.targetTexture = stage.Target;
            if (stage.World != null) stage.World.RenderFor(camera);
            else camera.Render();
            RenderTexture.active = stage.Target;
            into.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = active;
            camera.targetTexture = null;
        }

        // Call after WaitForEndOfFrame, when the pose and the skin are final.
        private static void Shoot(Stage stage, View view, string name, bool look, bool depth)
        {
            Place(stage.Look, stage.Root, view);
            Place(stage.Plain, stage.Root, view);
            var file = stage.Stem + "-" + name;
            if (look)
            {
                Render(stage, stage.Look, stage.Final);
                File.WriteAllBytes(file + ".png", stage.Final.EncodeToPNG());
            }

            foreach (var renderer in stage.Gear) renderer.forceRenderingOff = true;
            Render(stage, stage.Plain, stage.Lit);
            var width = stage.Paint.GetFloat("_OutlineWidth");
            stage.Paint.SetFloat("_OutlineWidth", 0f);
            Render(stage, stage.Plain, stage.Bare);
            stage.Paint.SetFloat("_OutlineWidth", width);
            var materials = stage.Skin.sharedMaterials;
            var probes = new Material[materials.Length];
            for (var i = 0; i < probes.Length; i++) probes[i] = stage.Probe;
            stage.Skin.sharedMaterials = probes;
            Render(stage, stage.Plain, stage.Data);
            if (depth)
            {
                // Where the head keeps its own line, and the rest depth that tells the face from the collar.
                stage.Probe.SetTexture("_MainTex", stage.Paint.GetTexture("_MainTex"));
                stage.Probe.SetFloat("_ProbeMode", 1f);
                Render(stage, stage.Plain, stage.Head);
                stage.Probe.SetFloat("_ProbeMode", 0f);
                // Sun and shadow as the surface sees them, the albedo texel and the rest position of every pixel.
                for (var i = 0; i < probes.Length; i++) probes[i] = stage.Light;
                stage.Skin.sharedMaterials = probes;
                var modes = new[] { stage.Sun, stage.Texel, stage.Spot };
                for (var mode = 0; mode < modes.Length; mode++)
                {
                    stage.Light.SetFloat("_ProbeMode", mode);
                    Render(stage, stage.Plain, modes[mode]);
                }
            }
            stage.Skin.sharedMaterials = materials;
            foreach (var renderer in stage.Gear) renderer.forceRenderingOff = false;

            var lit = stage.Lit.GetRawTextureData<Color32>();
            var bare = stage.Bare.GetRawTextureData<Color32>();
            var data = stage.Data.GetRawTextureData<Color32>();
            var mask = stage.Mask.GetRawTextureData<Color32>();
            // path-name-z.png: R = share of the head's line kept, G = visible body, B = rest z (-160..+90 mm).
            // Filled in this loop: the raw arrays are no longer safe to read once a texture has been applied.
            var head = depth ? stage.Head.GetRawTextureData<Color32>() : default;
            // path-name-l.png, -u.png and -p.png (HeroLightProbe modes 0, 1 and 2), cleared off the body.
            var sun = depth ? stage.Sun.GetRawTextureData<Color32>() : default;
            var texel = depth ? stage.Texel.GetRawTextureData<Color32>() : default;
            var spot = depth ? stage.Spot.GetRawTextureData<Color32>() : default;
            for (var i = 0; i < mask.Length; i++)
            {
                Color32 a = lit[i], b = bare[i], d = data[i];
                var ink = a.r != b.r || a.g != b.g || a.b != b.b;
                var body = d.r != b.r || d.g != b.g || d.b != b.b;
                mask[i] = new Color32((byte)(ink ? 255 : 0), (byte)(body ? 255 : 0), body ? d.b : (byte)0,
                    body ? d.a : (byte)255);
                if (!body) data[i] = new Color32(0, 0, 0, 255);
                else data[i] = new Color32(d.r, d.g, 0, 255);
                if (depth) head[i] = body ? new Color32(head[i].r, 255, head[i].b, 255) : new Color32(0, 0, 0, 255);
                if (depth && !body) sun[i] = texel[i] = spot[i] = new Color32(0, 0, 0, 0);
            }
            stage.Mask.Apply(false);
            File.WriteAllBytes(file + "-m.png", stage.Mask.EncodeToPNG());
            if (look) File.WriteAllBytes(file + "-c.png", stage.Lit.EncodeToPNG());
            if (depth)
            {
                stage.Data.Apply(false);
                File.WriteAllBytes(file + "-d.png", stage.Data.EncodeToPNG());
                stage.Head.Apply(false);
                File.WriteAllBytes(file + "-z.png", stage.Head.EncodeToPNG());
                foreach (var (image, suffix) in new[] { (stage.Sun, "-l"), (stage.Texel, "-u"), (stage.Spot, "-p") })
                {
                    image.Apply(false);
                    File.WriteAllBytes(file + suffix + ".png", image.EncodeToPNG());
                }
            }

            var eye = stage.Plain.transform;
            var away = Vector3.Dot(stage.Root.position + Vector3.up * 0.95f - eye.position, eye.forward);
            var scale = Height * 0.5f / Mathf.Tan(view.Fov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.01f, away);
            // The light the shader globals hand the hero at this frame, to model its skin colors away from the game.
            var sunLight = World.Atmosphere.AtmosphereController.Current?.Sun;
            var sunColor = sunLight != null ? sunLight.color * sunLight.intensity : Color.black;
            stage.Lights.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} sol={1} ambiente={2} ceu={3} chao={4} chave={5}",
                name, Vec(sunColor), Vec(Shader.GetGlobalVector("_ZxAmbient")), Vec(Shader.GetGlobalVector("_ZxHemiSky")),
                Vec(Shader.GetGlobalVector("_ZxHemiGround")), Vec(Shader.GetGlobalVector("_ZxKeyLight"))));
            stage.Csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8:F4},{9:F2}",
                name, view.Orbit ? 1 : 0, view.Spread ? 1 : 0, view.Yaw, view.Pitch, view.Roll, view.Distance, view.Fov, away, scale));
        }

        private static string Vec(Vector4 v) =>
            string.Format(CultureInfo.InvariantCulture, "({0:F4};{1:F4};{2:F4};{3:F4})", v.x, v.y, v.z, v.w);

        // Vertices at one position that would push the hull in different directions leave a gap in the line.
        // The direction is the baked one in the tangent when the mesh has it, the normal otherwise.
        private static string Seams(Mesh mesh)
        {
            var points = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var rest = new List<Vector3>();
            mesh.GetUVs(2, rest);
            var baked = tangents.Length == points.Length;
            var first = new Dictionary<Vector3, int>(points.Length);
            var widest = new float[points.Length];
            var owner = new int[points.Length];
            Vector3 Push(int i) => baked ? ((Vector3)tangents[i]).normalized : normals[i].normalized;
            for (var i = 0; i < points.Length; i++)
            {
                if (!first.TryGetValue(points[i], out var head)) first.Add(points[i], head = i);
                owner[i] = head;
                if (head != i) widest[head] = Mathf.Max(widest[head], Vector3.Angle(Push(head), Push(i)));
            }

            int body = 0, places = 0, open1 = 0, open30 = 0, open60 = 0, shared = 0;
            for (var i = 0; i < points.Length; i++)
            {
                if (rest.Count == points.Length && rest[i].y >= 1388f) continue;
                body++;
                if (owner[i] == i) places++;
                else shared++;
                var gap = widest[owner[i]];
                if (gap > 1f) open1++;
                if (gap > 30f) open30++;
                if (gap > 60f) open60++;
            }
            var text = string.Format(CultureInfo.InvariantCulture,
                "vertices={0} corpo={1} posicoes={2} duplicados={3} direcao={4} abrem>1grau={5} abrem>30graus={6} abrem>60graus={7}",
                points.Length, body, places, shared, baked ? "tangente" : "normal", open1, open30, open60);
            Debug.Log("ZXINK malha " + text);
            return text;
        }

        // The mesh as the hero wears it, for measuring away from the game: counts, then per vertex position, normal,
        // uv, rest position, four bone indices and weights and the tangent, then the triangles and the bind poses.
        private static void Dump(SkinnedMeshRenderer skin, string stem)
        {
            var mesh = skin.sharedMesh;
            var points = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var uv = new List<Vector2>();
            mesh.GetUVs(0, uv);
            var rest = new List<Vector3>();
            mesh.GetUVs(2, rest);
            var weights = mesh.boneWeights;
            var triangles = mesh.triangles;
            var binds = mesh.bindposes;
            var bones = skin.bones;
            using (var writer = new BinaryWriter(File.Create(stem + "-malha.bin")))
            {
                writer.Write(points.Length);
                writer.Write(triangles.Length);
                writer.Write(binds.Length);
                for (var i = 0; i < points.Length; i++)
                {
                    var p = points[i];
                    var n = i < normals.Length ? normals[i] : Vector3.zero;
                    var t = i < uv.Count ? uv[i] : Vector2.zero;
                    var r = i < rest.Count ? rest[i] : Vector3.zero;
                    var w = i < weights.Length ? weights[i] : default;
                    var g = i < tangents.Length ? tangents[i] : Vector4.zero;
                    writer.Write(p.x); writer.Write(p.y); writer.Write(p.z);
                    writer.Write(n.x); writer.Write(n.y); writer.Write(n.z);
                    writer.Write(t.x); writer.Write(t.y);
                    writer.Write(r.x); writer.Write(r.y); writer.Write(r.z);
                    writer.Write((float)w.boneIndex0); writer.Write((float)w.boneIndex1);
                    writer.Write((float)w.boneIndex2); writer.Write((float)w.boneIndex3);
                    writer.Write(w.weight0); writer.Write(w.weight1); writer.Write(w.weight2); writer.Write(w.weight3);
                    writer.Write(g.x); writer.Write(g.y); writer.Write(g.z); writer.Write(g.w);
                }
                foreach (var index in triangles) writer.Write(index);
                foreach (var bind in binds)
                    for (var k = 0; k < 16; k++) writer.Write(bind[k]);
            }
            var names = new StringBuilder();
            foreach (var bone in bones) names.AppendLine(bone != null ? bone.name : "");
            File.WriteAllText(stem + "-ossos.txt", names.ToString());
        }

        // Only the hero, drawn many times into the 1080p target and read back so the GPU has to finish:
        // surface plus hull, and the surface alone, from the play distance and filling the frame.
        private static string Timing(Stage stage)
        {
            var camera = stage.Plain;
            var layer = stage.Skin.gameObject.layer;
            var mask = camera.cullingMask;
            var flags = camera.clearFlags;
            stage.Skin.gameObject.layer = 31;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.targetTexture = stage.Target;
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var width = stage.Paint.GetFloat("_OutlineWidth");
            var text = new StringBuilder();
            var watch = new System.Diagnostics.Stopwatch();
            float Measure(int draws)
            {
                var active = RenderTexture.active;
                watch.Restart();
                for (var i = 0; i < draws; i++) camera.Render();
                RenderTexture.active = stage.Target;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                watch.Stop();
                RenderTexture.active = active;
                return (float)(watch.Elapsed.TotalMilliseconds / draws);
            }

            foreach (var view in new[] { View.Play("jogo", 0f), View.Close("cheio", 0f, 0.81f, 3.85f, 2f) })
            {
                Place(camera, stage.Root, view);
                Measure(20);
                var with = new List<float>();
                var without = new List<float>();
                for (var round = 0; round < 9; round++)
                {
                    stage.Paint.SetFloat("_OutlineWidth", width);
                    with.Add(Measure(60));
                    stage.Paint.SetFloat("_OutlineWidth", 0f);
                    without.Add(Measure(60));
                }
                stage.Paint.SetFloat("_OutlineWidth", width);
                with.Sort();
                without.Sort();
                text.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0}: heroi com contorno {1:F4} ms (min {2:F4}), sem contorno {3:F4} ms (min {4:F4}) por desenho a {5}x{6}",
                    view.Name, with[4], with[0], without[4], without[0], Width, Height));
            }

            camera.targetTexture = null;
            camera.cullingMask = mask;
            camera.clearFlags = flags;
            stage.Skin.gameObject.layer = layer;
            Object.Destroy(pixel);
            Debug.Log("ZXINK tempo " + text);
            return text.ToString();
        }
    }

    // Arms out and feet apart for the capture: silhouettes in every direction, with the play rig underneath.
    // Runs after the animator has posed the joints and before SkinnedRigDriver copies them to the bones.
    [DefaultExecutionOrder(990)]
    internal sealed class InkPose : MonoBehaviour
    {
        internal CharacterRig Rig;
        internal bool Spread;

        private void LateUpdate()
        {
            if (!Spread || Rig == null) return;
            if (Rig.ArmL != null) Rig.ArmL.localRotation = Quaternion.Euler(0f, 0f, -84f);
            if (Rig.ArmR != null) Rig.ArmR.localRotation = Quaternion.Euler(0f, 0f, 84f);
            if (Rig.LegL != null) Rig.LegL.localRotation = Quaternion.Euler(0f, 0f, -9f) * Rig.LegL.localRotation;
            if (Rig.LegR != null) Rig.LegR.localRotation = Quaternion.Euler(0f, 0f, 9f) * Rig.LegR.localRotation;
        }
    }
}
