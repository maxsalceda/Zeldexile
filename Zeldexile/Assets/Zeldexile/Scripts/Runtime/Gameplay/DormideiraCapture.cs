using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot f.png -zxdormideira": the Dormideira-brava in the built game. f-retrato-1..6 are close views (dozing, watching,
    /// jaws wide), f-escala the hero beside it, f-formas its three shapes; f-lugar-1..12 each clump from eye height;
    /// f-bote-01..24 the hero walking up to it, bitten and stepping away; f-golpe-1..6 it folds under a blow and f-abre it is
    /// open again; f-tarde and f-noite. It exits with code 1 if a clump is short of plants or stands on a road, if it bites
    /// somebody who only passes, if it does not bite who comes close, if the bite takes no life or a wrong amount, if it
    /// bites who steps away in time, if the shield does not hold it, if a blow does not fold it or if folded it bites.
    /// "-zxparte modelo,lugares,custo,bote,golpe,luz" runs only those; run "custo" alone, it measures the frame with and without the plants.
    /// </summary>
    internal static class DormideiraCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxdormideira", Sequence);

        private static bool Wants(string part)
        {
            var args = System.Environment.GetCommandLineArgs();
            var i = System.Array.IndexOf(args, "-zxparte");
            return i < 0 || i + 1 >= args.Length || System.Array.IndexOf(args[i + 1].Split(','), part) >= 0;
        }

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var all = Dormideira.All.Where(p => RegionWorld.At(p.transform.position) == world).ToList();
            if (world == null || world.Motor == null || cam == null || all.Count == 0)
            {
                Debug.LogError("ZXDORMIDEIRA: precisa do vale, do herói e de ao menos uma dormideira.");
                Application.Quit(1);
                yield break;
            }

            var faults = 0;
            void Check(bool fine, string what)
            {
                Debug.Log($"ZXDORMIDEIRA {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }

            var hero = world.Player;
            var motor = world.Motor;
            var rig = motor.CameraRig;
            var life = hero.Health;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            var sky = AtmosphereController.Current;
            sky.Set(10f, WeatherKind.Clear);
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            Time.captureFramerate = 60;
            if (hud != null) hud.CaptureWithoutUI = true;
            var fov = cam.fieldOfView;

            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return null;
                yield return null;
            }
            void Eye(Vector3 from, Vector3 to, float wide)
            {
                rig.enabled = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.fieldOfView = wide;
            }
            Vector3 Ground(Vector3 p) => new Vector3(p.x, world.GroundY(p), p.z);
            void Stand(Vector3 at, Vector3 facing) => motor.StandAt(Ground(at) + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, Vector3.up)).eulerAngles.y);
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("Teclado da captura");
            void Press(params UnityEngine.InputSystem.Key[] keys) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));
            float Pool() => life.Current + life.Temporary + life.Ward.Current;

            // The side of a plant with open, level ground to come from and to look from.
            Vector3 Open(Dormideira plant, float run)
            {
                var middle = plant.transform.position;
                var best = Vector3.forward;
                var most = float.MinValue;
                for (var k = 0; k < 24; k++)
                {
                    var way = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                    var from = Ground(middle + way * run);
                    var score = -Mathf.Abs(from.y - middle.y) * 2f;
                    if (Physics.SphereCast(from + Vector3.up * 0.9f, 0.4f, -way, out var hit, run - 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider != plant.Solid) score -= 10f;
                    if (Physics.Linecast(middle + Vector3.up * 0.9f, from + Vector3.up * 1.5f + Vector3.Cross(Vector3.up, way) * 2.5f, out hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider != plant.Solid) score -= 5f;
                    foreach (var other in all) if (other != plant && Vector3.Cross(way, other.transform.position - middle).magnitude < 3f && Vector3.Dot(way, other.transform.position - middle) > 0f) score -= 3f;
                    if (score > most) { most = score; best = way; }
                }
                return best;
            }

            var expected = DormideiraSites.Of(world.Data.id).Sum(c => c.Count);
            Check(all.Count == expected, $"nasceram {all.Count} de {expected}");
            foreach (var plant in all)
            {
                var s = world.Terrain.Sample(plant.transform.position.x - world.Origin.x, plant.transform.position.z - world.Origin.z);
                if (!DormideiraSites.CanGrow(s)) Check(false, "fora do lugar: " + plant.Clump);
                if (InstancedNature.ThicketAt(plant.transform.position, out _)) Check(false, "dentro de um arbusto: " + plant.Clump);
            }
            foreach (var group in all.GroupBy(p => p.Clump))
                Debug.Log($"ZXDORMIDEIRA lugar {group.Key}: " + string.Join(" · ", group.Select(p => WorldCoordsOf(world, p.transform.position))));

            // The studio is the plant with the clearest ground around it.
            var one = all.OrderByDescending(p =>
            {
                var clear = 0;
                for (var k = 0; k < 24; k++)
                    if (!Physics.Raycast(p.transform.position + Vector3.up * 1.1f, Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward, 7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) clear++;
                foreach (var other in all) if (other != p && (other.transform.position - p.transform.position).magnitude < 6f) clear -= 3;
                return clear;
            }).First();
            var foot = one.transform.position;
            var front = Open(one, 5f);
            var side = Vector3.Cross(Vector3.up, front);
            void Look(float turn, float far, float high, float at, float wide)
            {
                var way = Quaternion.Euler(0f, turn, 0f) * front;
                Eye(foot + way * far + Vector3.up * high, foot + Vector3.up * at, wide);
            }

            if (Wants("modelo"))
            {
                // Out of its sight: it dozes.
                Stand(foot + front * 9f + side * 5f, -front);
                Look(25f, 3.2f, 1.25f, 0.45f, 34f);
                yield return Frames(120);
                Check(one.Now == Dormideira.Mood.Doze, "cochila sem ninguém por perto");
                yield return Shot("retrato-1");
                Look(0f, 1.5f, 0.95f, 0.66f, 34f);
                yield return Frames(3);
                yield return Shot("retrato-2");
                // Watching, from the side, from in front and from behind.
                Stand(foot + front * 2.4f, -front);
                yield return Frames(80);
                Check(one.Now == Dormideira.Mood.Watch, "se ergue para quem chega perto");
                Look(48f, 3.0f, 1.2f, 0.60f, 34f);
                yield return Frames(3);
                yield return Shot("retrato-3");
                Look(24f, 1.45f, 1.05f, 0.95f, 34f);
                yield return Frames(3);
                yield return Shot("retrato-4");
                Look(200f, 2.6f, 1.6f, 0.60f, 34f);
                yield return Frames(3);
                yield return Shot("retrato-5");
                Look(90f, 1.9f, 1.0f, 0.75f, 34f);
                yield return Frames(3);
                yield return Shot("retrato-6");
                Look(74f, 5.4f, 1.6f, 0.85f, 34f);
                yield return Frames(3);
                yield return Shot("escala");

                Dormideira.Quiet = true;
                Stand(foot + front * 14f, -front);
                var made = new List<Dormideira>();
                for (var i = 0; i < 3; i++)
                {
                    var at = Ground(foot + front * 6f + side * ((i - 1) * 1.9f));
                    made.Add(Dormideira.Plant(null, "prova", at, Vector3.up, Quaternion.LookRotation(front).eulerAngles.y + 15f, 1f, i));
                }
                Eye(foot + front * 10.6f + Vector3.up * 1.5f, foot + front * 6f + Vector3.up * 0.45f, 38f);
                yield return Frames(60);
                yield return Shot("formas");
                foreach (var plant in made) Object.Destroy(plant.gameObject);
                Dormideira.Quiet = false;
                yield return null;
            }

            if (Wants("lugares"))
            {
                Dormideira.Quiet = true;
                var i = 0;
                foreach (var group in all.GroupBy(p => p.Clump).ToArray())
                {
                    var first = group.First();
                    var way = Open(first, 6f);
                    var middle = Vector3.zero;
                    foreach (var plant in group) middle += plant.transform.position / group.Count();
                    var best = way;
                    // From the height of the hero's eyes, on the side where nothing solid hides a plant; the hero waits behind.
                    var most = float.MinValue;
                    int seen = 0, count = group.Count();
                    var far = 4.4f;
                    for (var k = 0; k < 72; k++)
                    {
                        var turn = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                        var run = 3.4f + k / 24 * 1.2f;
                        var from = Ground(middle + turn * run) + Vector3.up * 1.6f;
                        var score = -Mathf.Abs(from.y - 1.6f - middle.y) + 0.5f * Vector3.Dot(turn, way);
                        if (Dormideira.Crowded(from - Vector3.up * 1.6f)) score -= 12f;
                        var clear = 0;
                        foreach (var plant in group)
                            if (!Physics.Linecast(from, plant.Jaws, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider.GetComponent<Dormideira>() != null) clear++;
                        score += clear * 5f;
                        if (score <= most) continue;
                        (most, seen, far) = (score, clear, run);
                        best = turn;
                    }
                    way = best;
                    Check(seen == count, $"{group.Key}: {seen} de {count} à vista de um lado só");
                    Stand(middle + way * (far + 3.6f), -way);
                    Eye(Ground(middle + way * far) + Vector3.up * 1.6f, middle + Vector3.up * 0.45f, 54f);
                    yield return Frames(70);
                    yield return Shot("lugar-" + ++i);
                }
                Dormideira.Quiet = false;
            }

            if (Wants("custo"))
            {
                // The fullest clump, awake, with every plant of the valley there and with none, in turns.
                var group = all.GroupBy(p => p.Clump).OrderByDescending(g => g.Count()).First().ToArray();
                var middle = Vector3.zero;
                foreach (var plant in group) middle += plant.transform.position / group.Length;
                var way = Open(group[0], 6f);
                Stand(middle + way * 2.6f, -way);
                Eye(Ground(middle + way * 4.4f) + Vector3.up * 1.6f, middle + Vector3.up * 0.45f, 50f);
                yield return Frames(90);
                Time.captureFramerate = 0;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                var plants = all.ToArray();
                var cost = new[] { new List<float>(), new List<float>() };
                for (var round = 0; round < 8; round++)
                {
                    foreach (var plant in plants) plant.gameObject.SetActive(round % 2 == 0);
                    yield return new WaitForSecondsRealtime(0.4f);
                    var until = Time.realtimeSinceStartup + 1.6f;
                    while (Time.realtimeSinceStartup < until)
                    {
                        yield return null;
                        cost[round % 2].Add(Time.unscaledDeltaTime * 1000f);
                    }
                }
                foreach (var plant in plants) plant.gameObject.SetActive(true);
                foreach (var list in cost) list.Sort();
                Debug.Log($"ZXDORMIDEIRA custo: com {cost[0][cost[0].Count / 2]:F2} ms, sem {cost[1][cost[1].Count / 2]:F2} ms (mediana de {cost[0].Count} e {cost[1].Count} quadros)");
                Time.captureFramerate = 60;
            }

            if (Wants("bote"))
            {
                if (hud != null) hud.CaptureWithoutUI = false;
                life.HealFully();
                int bites = 0, snaps = 0;
                void Heard(Dormideira plant, bool caught) { snaps++; if (caught) bites++; }
                Dormideira.Snapped += Heard;

                // Passing by, a little beyond its reach.
                Dormideira.Quiet = true;
                Stand(foot + front * 2.5f * one.Size - side * 2.5f, side);
                yield return Frames(20);
                Dormideira.Quiet = false;
                rig.enabled = true;
                cam.fieldOfView = fov;
                rig.Face(Quaternion.LookRotation(side).eulerAngles.y);
                yield return Frames(4);
                PlayerInputReader.ScriptedMove = new Vector2(0f, 0.45f);
                for (var f = 0; f < 200 && Vector3.Dot(hero.transform.position - foot, side) < 2.5f; f++) yield return null;
                PlayerInputReader.ScriptedMove = Vector2.zero;
                Check(snaps == 0 && Pool() >= life.Max, $"não morde quem passa a {2.5f * one.Size:F1} m");

                // Up to it, slowly, until it bites.
                Stand(foot + front * 4.2f, -front);
                yield return Frames(30);
                Look(78f, 4.6f, 1.5f, 0.85f, 40f);
                PlayerInputReader.ScriptedMove = null;
                rig.Face(Quaternion.LookRotation(-front).eulerAngles.y);
                var before = Pool();
                var shots = 0;
                var coils = 0;
                var warned = 0;
                var step = -front * (1.3f / 60f);
                for (var f = 0; f < 420 && bites == 0; f++)
                {
                    // Carried at a walk: the stick would be read from the game camera, which is not the one filming.
                    var flat = Vector3.ProjectOnPlane(hero.transform.position - foot, Vector3.up).magnitude;
                    if (flat > 0.95f * one.Size) motor.GetComponent<CharacterController>().Move(step + Vector3.down * 0.02f);
                    if (one.Now == Dormideira.Mood.Coil) coils++;
                    if (one.Now == Dormideira.Mood.Watch) warned++;
                    var fast = one.Now is Dormideira.Mood.Coil or Dormideira.Mood.Lunge or Dormideira.Mood.Hold;
                    if (shots < 14 && f % (fast ? 5 : 26) == 0) { yield return Shot($"bote-{++shots:00}"); f++; }
                    else yield return null;
                }
                for (var f = 0; f < 6; f++) { yield return Shot($"bote-{++shots:00}"); yield return Frames(1); }
                Check(warned > 15 && coils >= 8, $"avisa antes de morder ({warned} quadros de pé, {coils} recuando)");
                Check(bites == 1, $"morde quem chega perto ({bites})");
                Check(Mathf.Approximately(before - Pool(), DamageRules.Taken(DormideiraSites.Bite, life.Defense)), $"tira {before - Pool()} de vida (golpe {DormideiraSites.Bite}, defesa {life.Defense})");
                for (var f = 0; f < 4; f++) { yield return Frames(24); yield return Shot($"bote-{++shots:00}"); }

                // Staying there costs another bite, not a stream of them.
                var had = bites;
                for (var f = 0; f < 60 * 6; f++) yield return null;
                Check(bites - had is >= 1 and <= 3, $"quem fica leva outra ({bites - had} em 6 s)");

                // Out of the way while it draws back: it closes on nothing.
                Stand(foot + front * 1.05f * one.Size, -front);
                for (var f = 0; f < 400 && one.Now != Dormideira.Mood.Coil; f++) yield return null;
                had = bites;
                var heard = snaps;
                Stand(foot + front * 3.0f, -front);
                for (var f = 0; f < 60; f++) yield return null;
                Check(snaps == heard + 1 && bites == had, "erra quem se afasta a tempo");

                // Behind the shield.
                hero.TakeUpArms();
                yield return Frames(30);
                life.HealFully();
                Stand(foot + front * 1.10f * one.Size, -front);
                rig.Face(Quaternion.LookRotation(-front).eulerAngles.y);
                var kept = Pool();
                heard = snaps;
                for (var f = 0; f < 420 && snaps == heard; f++)
                {
                    Press(PlayerInputReader.GuardKey);
                    yield return null;
                }
                Look(78f, 4.6f, 1.5f, 0.85f, 40f);
                yield return Shot("escudo");
                Press();
                Check(snaps > heard && Pool() >= kept - 1f, $"o escudo segura a mordida (perdeu {kept - Pool()})");
                Dormideira.Snapped -= Heard;
                Stand(foot + front * 5f, -front);
                yield return Frames(150);
            }

            if (Wants("golpe"))
            {
                if (hud != null) hud.CaptureWithoutUI = true;
                hero.TakeUpArms();
                life.HealFully();
                Stand(foot + front * 1.65f * one.Size, -front);
                Look(70f, 3.6f, 1.4f, 0.65f, 38f);
                yield return Frames(40);
                for (var f = 0; f < 420 && one.Now != Dormideira.Mood.Fold; f++)
                {
                    if (f % 24 == 0) PlayerInputReader.ScriptedAttackPress = true;
                    yield return null;
                }
                PlayerInputReader.ScriptedAttackPress = false;
                Check(one.Now == Dormideira.Mood.Fold, "se encolhe com um golpe");
                var before = Pool();
                for (var f = 1; f <= 6; f++) { yield return Shot("golpe-" + f); yield return Frames(6); }
                Stand(foot + front * 0.8f * one.Size, -front);
                yield return Frames(200);
                Check(one.Folded > 0.95f && Pool() >= before, "encolhida, não morde quem encosta");
                yield return Shot("fechada");
                Stand(foot + front * 6f, -front);
                yield return Frames((int)(DormideiraSites.FoldSeconds * 60f) + 60);
                Check(one.Now == Dormideira.Mood.Doze && one.Folded < 0.05f, "se abre de novo");
                yield return Shot("abre");
            }

            if (Wants("luz"))
            {
                if (hud != null) hud.CaptureWithoutUI = true;
                Dormideira.Quiet = false;
                Stand(foot + front * 2.5f, -front);
                Look(40f, 3.0f, 1.2f, 0.6f, 34f);
                sky.Set(17.4f, WeatherKind.Clear);
                yield return Frames(90);
                yield return Shot("tarde");
                // The sun behind the trap.
                var sun = Shader.GetGlobalVector("_ZxSunDir");
                var from = -Vector3.ProjectOnPlane(new Vector3(sun.x, 0f, sun.z), Vector3.up).normalized;
                Eye(foot + from * 2.2f + Vector3.up * 0.9f, foot + Vector3.up * 0.8f, 34f);
                yield return Frames(3);
                yield return Shot("contraluz");
                Look(40f, 3.0f, 1.2f, 0.6f, 34f);
                sky.Set(23f, WeatherKind.Clear);
                yield return Frames(90);
                yield return Shot("noite");
                sky.Set(11f, WeatherKind.Rain);
                yield return Frames(240);
                yield return Shot("chuva");
            }

            Debug.Log(faults == 0 ? "ZXDORMIDEIRA: tudo certo." : $"ZXDORMIDEIRA: {faults} falha(s).");
            yield return Frames(3);
            Application.Quit(faults == 0 ? 0 : 1);
        }

        /// <summary>Where it is, as the owner writes it.</summary>
        private static string WorldCoordsOf(RegionWorld world, Vector3 p) => $"{p.x - world.Origin.x - 480f:F0},{p.z - world.Origin.z - 540f:F0}";
    }
}
