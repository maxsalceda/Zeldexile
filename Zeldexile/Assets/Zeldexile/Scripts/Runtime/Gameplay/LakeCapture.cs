using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World.Underwater;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot lago.png -zxlago": the Lago Espelho from above and from inside, in the built game. Parts, all of them
    /// unless "-zxparte a,b" picks some: "fora" (the surface from the shore and the air), "fundo" (the bed, spot by spot,
    /// with a loose camera), "peixes" (every animal, a school scared by the hero, a leap), "mergulho" (the hero goes under, swims, hurries and comes back up, with the game's camera),
    /// "luz" (dusk, night and rain below the surface) and "custo" (frame times in the log). It exits with code 1 if the
    /// hero does not dive, does not come back or the lake is not deep.
    /// </summary>
    internal static class LakeCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxlago", Sequence);

        private static string Argument(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            var i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        /// <summary>Where the loose camera stands and what it looks at: region metres, heights from the surface.
        /// A height of NaN means that much above the bed.</summary>
        private static readonly (string Name, float U, float V, float H, float AtU, float AtV, float AtH, float Fov)[] Spots =
        {
            ("margem", 742f, 440f, -1.6f, 770f, 436f, -7f, 60f),
            ("praia", 700f, 318f, -2.2f, 708f, 330f, -4.5f, 60f),
            ("prado-oeste", 694f, 398f, -6.5f, 702f, 412f, -8f, 60f),
            ("prado-sul", 748f, 332f, -5.5f, 768f, 338f, -8f, 60f),
            ("prado-norte", 742f, 545f, -5.5f, 762f, 540f, -8.5f, 60f),
            ("talude", 757f, 452f, -4f, 790f, 436f, -16f, 60f),
            ("paredao", 792f, 447f, -14f, 768f, 446f, -16f, 60f),
            ("fossa", 795f, 460f, -26f, 796f, 420f, -37f, 60f),
            ("cristais", 806f, 440f, -35f, 798f, 447f, -37f, 60f),
            ("monte", 738f, 496f, -9f, 712f, 478f, -8f, 60f),
            ("guardia", 718f, 474f, -3.2f, 712f, 478f, -3.6f, 60f),
            ("floresta", 742f, 508f, -15f, 770f, 518f, -16f, 60f),
            ("aldeia", 838f, 420f, -12f, 858f, 444f, -16f, 60f),
            ("praca", 852f, 424f, -19f, 859f, 446f, -15f, 60f),
            ("nave", 858f, 474f, -18.6f, 858f, 446f, -16f, 60f),
            ("batel", 717f, 378f, -17f, 727f, 371f, -20f, 60f),
            ("arco", 846f, 534f, -15.5f, 843f, 556f, -14f, 60f),
            ("gigante", 838f, 622f, -13f, 844f, 598f, -18f, 60f),
            ("rosto", 843f, 587f, -12.5f, 847f, 603f, -18f, 60f),
            ("olho", 791f, 672f, -19f, 802f, 685f, -28f, 60f),
            ("acima", 795f, 436f, -12f, 798f, 441f, 0f, 70f),
            ("janela", 742f, 440f, -3.2f, 735f, 436f, 0f, 70f)
        };

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var chosen = Argument("-zxparte");
            var parts = chosen == null ? null : new HashSet<string>(chosen.Split(','));
            bool Wanted(string part) => parts == null || parts.Contains(part);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            if (world == null || cam == null)
            {
                Debug.LogError("Lake capture requires the valley.");
                Application.Quit(1);
                yield break;
            }

            var failures = new List<string>();
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            var rig = world.Motor.CameraRig;
            var sky = World.Atmosphere.AtmosphereController.Current;
            sky.Set(10.5f, WeatherKind.Clear);
            Time.captureFramerate = 60;
            var end = new WaitForEndOfFrame();
            var level = world.Origin.y;

            IEnumerator Shot(string name, int settle)
            {
                for (var i = 0; i < settle; i++) yield return null;
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            Vector3 Point(float u, float v, float h) => world.Origin + new Vector3(u, h, v);
            void Look(Vector3 eye, Vector3 at, float fov)
            {
                // Never inside the ground: the relief decides, the list only suggests.
                eye.y = Mathf.Max(eye.y, world.GroundY(eye) + 1.1f);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                cam.fieldOfView = fov;
            }

            // Turns the game's own orbit, the way a player would.
            IEnumerator Aim(float yaw, float pitch)
            {
                for (var i = 0; i < 3; i++)
                {
                    PlayerInputReader.ScriptedLook = new Vector2(Mathf.DeltaAngle(rig.Yaw, yaw), rig.Pitch - pitch) / 1.6f;
                    yield return null;
                    PlayerInputReader.ScriptedLook = Vector2.zero;
                    yield return null;
                }
            }

            var deepest = 0f;
            for (var v = 330f; v < 760f; v += 4f)
            for (var u = 690f; u < 900f; u += 4f)
                deepest = Mathf.Max(deepest, level - world.GroundY(Point(u, v, 0f)));
            Debug.Log($"Lago: ponto mais fundo {deepest:F1} m");
            if (deepest < 35f) failures.Add("o lago não é fundo");

            if (Wanted("fora"))
            {
                hud.enabled = false;
                rig.enabled = false;
                Look(Point(728f, 420f, 9f), Point(795f, 450f, 0f), 60f);
                yield return Shot("fora-1", 60);
                Look(Point(712f, 520f, 46f), Point(790f, 470f, 0f), 60f);
                yield return Shot("fora-2", 20);
                Look(Point(735f, 440f, 3f), Point(750f, 440f, -1f), 60f);
                yield return Shot("fora-3", 20);
                Look(Point(800f, 545f, 190f), Point(801f, 546f, 0f), 60f);
                yield return Shot("fora-4", 20);
            }

            if (Wanted("fundo"))
            {
                hud.enabled = false;
                rig.enabled = false;
                foreach (var s in Spots)
                {
                    Look(Point(s.U, s.V, s.H), Point(s.AtU, s.AtV, s.AtH), s.Fov);
                    yield return Shot("fundo-" + s.Name, 45);
                }
            }

            if (Wanted("mergulho"))
            {
                hud.enabled = true;
                rig.enabled = true;
                cam.fieldOfView = 60f;
                var motor = world.Motor;
                motor.StandAt(Point(752f, 440f, -1.2f), 95f);
                for (var i = 0; i < 90; i++) yield return null;
                yield return Aim(95f, 14f);
                yield return Shot("mergulho-0", 30);
                if (motor.Current != PlayerMotor.State.Swimming) failures.Add("o herói não está nadando");
                PlayerInputReader.ScriptedLift = -1f;
                for (var i = 1; i <= 4; i++) yield return Shot("mergulho-entra-" + i, 9);
                if (!motor.Diving) failures.Add("o herói não mergulhou");
                PlayerInputReader.ScriptedLift = 0f;
                PlayerInputReader.ScriptedMove = Vector2.up;
                yield return Aim(95f, 30f);
                for (var i = 1; i <= 8; i++) yield return Shot("mergulho-nada-" + i, 15);
                PlayerInputReader.ScriptedSprint = true;
                yield return Aim(110f, 34f);
                for (var i = 1; i <= 4; i++) yield return Shot("mergulho-corre-" + i, 18);
                PlayerInputReader.ScriptedSprint = false;
                PlayerInputReader.ScriptedMove = null;
                yield return Shot("mergulho-parado", 70);
                var low = level - motor.transform.position.y;
                Debug.Log($"Mergulho: {low:F1} m de fundo, ar {motor.Breath.Air:P0}");
                if (low < 6f) failures.Add("o herói não desceu");
                PlayerInputReader.ScriptedLift = 1f;
                yield return Shot("mergulho-sobe-1", 50);
                for (var i = 0; i < 900 && motor.Diving; i++) yield return null;
                yield return Shot("mergulho-sobe-2", 4);
                PlayerInputReader.ScriptedLift = 0f;
                yield return Shot("mergulho-sobe-3", 40);
                if (motor.Diving || motor.Current != PlayerMotor.State.Swimming) failures.Add("o herói não voltou à tona");
                if (UnderwaterView.Submerged) failures.Add("a câmera ficou debaixo d'água");
            }

            if (Wanted("peixes"))
            {
                hud.enabled = false;
                rig.enabled = false;
                // Each kind from the side, followed for a while; then a school, and the scare a swimmer gives it.
                var life = LakeLife.Current;
                if (life == null || life.Kinds.Count < 10) failures.Add("faltam bichos no lago");
                else
                {
                    foreach (var kind in life.Kinds)
                    {
                        var from = Point(760f, 430f, -8f);
                        foreach (var s in life.Schools) if (s.Kind == kind) { from = s.Fish[0].At; break; }
                        cam.fieldOfView = 34f;
                        for (var shot = 1; shot <= 3; shot++)
                        {
                            for (var i = 0; i < (shot == 1 ? 50 : 14); i++)
                            {
                                life.Closest(kind.Name, from, out var at, out var nose, out var size);
                                from = at;
                                var side = Vector3.Cross(Vector3.up, nose).normalized;
                                var above = kind.Motion > 0 ? 1.1f : 0.28f;
                                Look(at + (side + nose * 0.35f + Vector3.up * above).normalized * (size * 2.35f + 0.12f), at, 34f);
                                yield return null;
                            }
                            yield return Shot($"peixes-{kind.Name}-{shot}", 0);
                        }
                    }

                    foreach (var name in new[] { "lambari", "piraputanga", "pacu", "dourado" })
                    {
                        var school = life.Schools.Find(s => s.Kind.Name == name);
                        for (var i = 0; i < 90; i++)
                        {
                            Look(school.Centre + new Vector3(1.0f, 0.12f, 1.2f).normalized * (school.Spread * 3.4f + 0.8f), school.Centre, 55f);
                            yield return null;
                        }
                        yield return Shot("peixes-cardume-" + name, 0);
                    }

                    var shoal = life.Schools[2];
                    var hero = world.Motor;
                    Look(shoal.Centre + new Vector3(3.6f, 0.4f, 3.6f), shoal.Centre, 60f);
                    yield return Shot("peixes-susto-0", 30);
                    hero.StandAt(shoal.Centre + new Vector3(0.6f, -0.9f, 0.3f), 200f);
                    var where = shoal.Centre;
                    for (var i = 1; i <= 4; i++) yield return Shot("peixes-susto-" + i, 14);
                    var mean = 0f;
                    foreach (var f in shoal.Fish) mean += Vector3.Distance(f.At, where) / shoal.Fish.Length;
                    Debug.Log($"Lago: {life.Total} bichos de {life.Kinds.Count} espécies; o cardume ficou a {mean:F1} m do herói");
                    if (mean < 1.8f) failures.Add("os lambaris não fugiram do herói");

                    // From the shore: a leap, and the shoal seen through the shallow water.
                    hero.StandAt(world.SpawnPoint, 0f);
                    Look(Point(735f, 440f, 2.4f), Point(752f, 441f, 0f), 60f);
                    yield return null;
                    yield return null;
                    var leapt = false;
                    for (var i = 0; i < 40 && !leapt; i++) leapt = life.TryLeap(9f + i * 0.5f, (i % 5 - 2) * 7f);
                    if (!leapt) failures.Add("nenhum peixe saltou");
                    for (var i = 1; i <= 8; i++) yield return Shot("peixes-salto-" + i, 7);
                    var shore = life.Schools[1];
                    for (var i = 0; i < 60; i++)
                    {
                        Look(shore.Centre + new Vector3(3.2f, level + 2.6f - shore.Centre.y, 2.2f), shore.Centre, 55f);
                        yield return null;
                    }
                    yield return Shot("peixes-da-margem", 0);
                }
            }

            if (Wanted("luz"))
            {
                hud.enabled = false;
                rig.enabled = false;
                foreach (var (name, hour, weather) in new[]
                         { ("tarde", 17.6f, WeatherKind.Clear), ("noite", 22.5f, WeatherKind.Clear), ("chuva", 14f, WeatherKind.Rain) })
                {
                    sky.Set(hour, weather);
                    Look(Point(757f, 452f, -4f), Point(790f, 436f, -14f), 60f);
                    yield return Shot("luz-" + name, 60);
                    Look(Point(795f, 460f, -26f), Point(796f, 420f, -37f), 60f);
                    yield return Shot("luz-" + name + "-fossa", 20);
                }
                sky.Set(10.5f, WeatherKind.Clear);
            }

            if (Wanted("custo"))
            {
                rig.enabled = false;
                Time.captureFramerate = 0;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                foreach (var (name, eye, at) in new[]
                         {
                             // The entrance is the yardstick: no lake in sight.
                             ("entrada", Point(503f, 116f, 16f), Point(500f, 200f, 12f)),
                             ("à tona", Point(742f, 440f, 2f), Point(790f, 436f, 0f)), ("talude", Point(757f, 452f, -4f), Point(790f, 436f, -16f)),
                             ("fossa", Point(795f, 460f, -26f), Point(796f, 420f, -37f))
                         })
                {
                    Look(eye, at, 60f);
                    for (var i = 0; i < 90; i++) yield return null;
                    var times = new List<float>(700);
                    var collected = System.GC.CollectionCount(0);
                    for (var i = 0; i < 700; i++)
                    {
                        yield return null;
                        times.Add(Time.unscaledDeltaTime * 1000f);
                    }
                    collected = System.GC.CollectionCount(0) - collected;
                    // How the slow frames are spread: in a row, at a steady beat or now and then.
                    var slow = new List<string>();
                    for (var i = 0; i < 700 && slow.Count < 24; i++)
                        if (times[i] > 8f) slow.Add($"{i}:{times[i]:F1}");
                    times.Sort();
                    Debug.Log($"Lago, {name}: quadro mediano {times[350]:F3} ms, p95 {times[665]:F3} ms, pior {times[699]:F3} ms, coletas {collected} ({Screen.width}x{Screen.height}) lentos [{string.Join(" ", slow)}]");
                }
            }

            foreach (var failure in failures) Debug.LogError("Lago: " + failure);
            Application.Quit(failures.Count > 0 ? 1 : 0);
        }
    }
}
