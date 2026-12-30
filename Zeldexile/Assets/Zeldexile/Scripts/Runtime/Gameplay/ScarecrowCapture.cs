using System.Collections;
using System.Linq;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxespantalho": many scarecrows side by side (path-galeria-1..4 and their faces, path-rosto-1..4), the
    /// one of the orchard shaken with a stick until it lets go of the moon rust (path-balanca-1..12, path-ferrugem), cut to
    /// pieces (path-corta-1..12, path-restos), the other one that comes seven days later (path-novo), and a ladder walked into
    /// (path-anda-1..4), run into (path-tromba-1..10) and cut (path-serra-1..12). Leaves with code 1 when any of it goes
    /// otherwise. "-zxparte galeria,espantalho,escada" runs only those.
    /// </summary>
    internal static class ScarecrowCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxespantalho", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var at = System.Array.IndexOf(args, "-zxparte");
            var only = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : null;
            bool Wants(string part) => only == null || only.Contains(part);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            if (motor == null || Scarecrow.All.Count < 2 || FruitLadder.All.Count < 2)
            {
                Debug.LogError($"ZXESPANTALHO: precisa do vale, de dois espantalhos ({Scarecrow.All.Count}) e de duas escadas ({FruitLadder.All.Count}).");
                Application.Quit(1);
                yield break;
            }

            var sky = AtmosphereController.Current;
            sky.Set(9.5f, WeatherKind.Clear);
            var hero = world.Player;
            var body = motor.GetComponent<CharacterController>();
            var animator = hero.GetComponent<CharacterAnimator>();
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var faults = 0;
            Time.captureFramerate = 60;
            var hud = Object.FindAnyObjectByType<GameHud>();
            if (hud != null) hud.CaptureWithoutUI = true;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXESPANTALHO {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            float Ground(Vector3 p) => world.Origin.y + world.Field.Height(p.x - world.Origin.x, p.z - world.Origin.z);
            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return null;
                yield return null;
            }
            void Eye(Vector3 from, Vector3 to, float fov)
            {
                rig.enabled = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.fieldOfView = fov;
            }
            IEnumerator Stand(Vector3 middle, Vector3 way, float run)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
                var spot = middle - way * run;
                spot.y = Ground(spot) + 0.05f;
                motor.StandAt(spot, Quaternion.LookRotation(way).eulerAngles.y);
                rig.enabled = true;
                rig.Face(Quaternion.LookRotation(way).eulerAngles.y);
                yield return Frames(45);
            }
            // The side from which nothing hides it, with room to come from.
            Vector3 Open(Vector3 middle, float run, Collider own)
            {
                for (var k = 0; k < 24; k++)
                {
                    var way = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                    var from = middle - way * run;
                    if (Mathf.Abs(Ground(from) - Ground(middle)) > 0.45f) continue;
                    from.y = Ground(from) + 0.95f;
                    if (Physics.CheckCapsule(from - Vector3.up * 0.4f, from + Vector3.up * 0.6f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.SphereCast(from, 0.32f, way, out var hit, run, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider != own) continue;
                    var side = Vector3.Cross(Vector3.up, way);
                    if (Physics.SphereCast(middle + Vector3.up * 1.2f, 0.25f, side + Vector3.up * 0.12f, out _, 4.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    return way;
                }
                return Vector3.forward;
            }
            void Side(Vector3 middle, Vector3 way, float far, float high, float look, float fov)
            {
                var side = Vector3.Cross(Vector3.up, way);
                Eye(middle + side * far + way * 0.3f + Vector3.up * high, middle - way * 0.15f + Vector3.up * look, fov);
            }
            IEnumerator Blow(System.Func<bool> landed)
            {
                // The first press may be spent drawing the weapon.
                for (var f = 0; f < 420 && !landed(); f++)
                {
                    if (f % 24 == 0) PlayerInputReader.ScriptedAttackPress = true;
                    yield return null;
                }
                PlayerInputReader.ScriptedAttackPress = false;
            }
            IEnumerator Film(string name, int shots, int gap)
            {
                for (var i = 1; i <= shots; i++)
                {
                    yield return Shot($"{name}-{i}");
                    yield return Frames(gap);
                }
            }
            void Hold(int tier)
            {
                foreach (var kind in new[] { GearKind.Weapon }) hero.Unequip(kind);
                hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, tier)), equip: true);
            }

            var figure = Scarecrow.All.OrderBy(s => s.State.Seed == 5878724 ? 0 : 1).First();
            var foot = figure.transform.position;

            // ---------------------------------------------------------------- many of them
            if (Wants("galeria"))
            {
                Side(foot, -figure.transform.right, 3.0f, 1.45f, 1.05f, 44f);
                motor.StandAt(foot + figure.transform.forward * -9f + Vector3.up * 0.3f, 0f);
                yield return Frames(40);
                yield return Shot("roca");
                var other = Scarecrow.All.First(s => s != figure);
                Side(other.transform.position, -other.transform.right, 3.0f, 1.45f, 1.05f, 44f);
                yield return Frames(40);
                yield return Shot("colheita");

                var line = new GameObject("Galeria").transform;
                line.position = world.SpawnPoint + Vector3.up * 40f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.SetParent(line, false);
                floor.transform.localScale = new Vector3(60f, 0.2f, 14f);
                floor.transform.localPosition = new Vector3(8f, -0.1f, -3f);
                floor.GetComponent<Renderer>().sharedMaterial = LooseProp.Wood;
                var seed = 3;
                var made = new System.Collections.Generic.List<Scarecrow>();
                for (var i = 0; i < 16; i++)
                {
                    seed = ScarecrowLook.After(seed);
                    var size = new Vector3(0.4f, 1.9f, 0.4f);
                    Scarecrow.Place(line, new CampCraft.Block { Centre = new Vector3(i % 4 * 2.05f + i / 4 * 11f, 0.95f, 0f), Size = size, Turn = Quaternion.identity, Thing = new LooseThing { Standing = LooseStand.Scarecrow, Look = seed, Size = size } });
                    made.Add(Scarecrow.All[Scarecrow.All.Count - 1]);
                }
                for (var i = 1; i < made.Count; i++) Check(made[i].Look.Unlike(made[i - 1].Look), $"o {i + 1}º é diferente do anterior ({made[i].Look.Head}, {made[i].Look.Hat}, {made[i].Look.Clothes})");
                yield return Frames(50);
                for (var g = 0; g < 4; g++)
                {
                    var middle = line.position + new Vector3(g * 11f + 3.07f, 1.02f, 0f);
                    Eye(middle + new Vector3(0f, 0.25f, 6.4f), middle, 42f);
                    yield return Frames(6);
                    yield return Shot($"galeria-{g + 1}");
                    Eye(middle + new Vector3(0f, 0.72f, 2.75f), middle + Vector3.up * 0.62f, 74f);
                    yield return Frames(4);
                    yield return Shot($"rosto-{g + 1}");
                }
                for (var i = 0; i < 4; i++)
                {
                    var one = made[i * 3 + 1];
                    var middle = one.transform.position + Vector3.up * 1.62f;
                    Eye(middle + new Vector3(0.35f, 0.02f, 1.15f), middle, 40f);
                    yield return Frames(4);
                    yield return Shot($"perto-{i + 1}");
                }
                Object.Destroy(line.gameObject);
                yield return null;
            }

            // ---------------------------------------------------------------- the stick, the rust, the blade, seven days
            if (Wants("espantalho"))
            {
                var way = Open(foot, 1.15f, figure.Solid);
                foreach (var enemy in Combat.EnemyBrain.Active.ToArray()) if (enemy != null && (enemy.transform.position - foot).sqrMagnitude < 40f * 40f) enemy.gameObject.SetActive(false);
                int Chips() => MaterialPickup.Active.Where(p => p != null && !p.Taken && p.Material.Id == "lasca_ferrugem" && (p.transform.position - foot).sqrMagnitude < 16f).Sum(p => p.Amount);
                Hold(0);
                var had = Chips();
                yield return Stand(foot, way, 1.15f);
                Side(foot, way, 3.7f, 1.55f, 1.0f, 46f);
                yield return Blow(() => figure.Lean > 1.5f);
                Check(figure.Lean > 1.5f, $"o graveto acertou o espantalho (inclinou {figure.Lean:F1}°)");
                var most = 0f;
                for (var i = 1; i <= 12; i++)
                {
                    yield return Shot($"balanca-{i}");
                    for (var f = 0; f < 5; f++) { most = Mathf.Max(most, figure.Lean); yield return null; }
                }
                Check(figure.State.Standing, "o graveto não despedaça");
                Check(most > 4f && most < 16f, $"balançou até {most:F1}°");
                yield return Frames(70);
                Check(Chips() == had + 2, $"caíram {Chips() - had} lascas de ferrugem lunar");
                var down = MaterialPickup.Active.Where(p => p != null && p.Material.Id == "lasca_ferrugem").OrderBy(p => (p.transform.position - foot).sqrMagnitude).First().transform.position;
                Eye(down + way * 0.35f + Vector3.up * 1.35f + Vector3.Cross(Vector3.up, way) * 0.55f, down + Vector3.up * 0.05f, 52f);
                yield return Shot("ferrugem");
                yield return Frames(200);
                Check(figure.Lean < 1.2f, $"voltou a ficar parado ({figure.Lean:F2}°)");
                Side(foot, way, 3.7f, 1.55f, 1.0f, 46f);
                yield return Blow(() => figure.Lean > 1.5f);
                yield return Frames(90);
                Check(Chips() == had + 2, "antes de 2 h jogadas não cai mais nada");
                figure.State.Restore(figure.State.Seed, -1.0, world.Journey.Played - ScarecrowState.RustEverySeconds - 1.0 < 0.0 ? -1.0 : world.Journey.Played - ScarecrowState.RustEverySeconds - 1.0);
                figure.Struck(way, foot + Vector3.up, true, false, 1f);
                yield return Frames(90);
                Check(Chips() == had + 4, "passado o prazo, caem outras 2");
                hero.Unequip(GearKind.Weapon);
                var rust = figure.State.RustAt;

                var before = figure.Look;
                Hold(2);
                yield return Stand(foot, way, 1.15f);
                Side(foot, way, 4.1f, 1.7f, 0.85f, 48f);
                yield return Blow(() => !figure.State.Standing);
                Check(!figure.State.Standing, "a espada despedaça num golpe");
                yield return Film("corta", 12, 5);
                Check(LooseProps.Current.Pieces > 14, $"{LooseProps.Current.Pieces} pedaços no chão");
                yield return Frames(120);
                yield return Shot("chao");
                yield return Frames(60 * 26);
                yield return Shot("restos");

                motor.StandAt(foot - way * 70f + Vector3.up * 2f, 0f);
                rig.enabled = true;
                sky.Sleep((float)(ScarecrowState.DaysWithout * 24.0 - 3.0));
                yield return Frames(150);
                Check(!figure.State.Standing, "em menos de 7 dias ainda não há outro");
                sky.Sleep(6f);
                yield return Frames(150);
                Check(figure.State.Standing && figure.Solid.enabled, "7 dias depois há outro no lugar");
                Check(figure.Look.Unlike(before), $"o novo é diferente: {figure.Look.Head}, {figure.Look.Hat}, {figure.Look.Clothes} no lugar de {before.Head}, {before.Hat}, {before.Clothes}");
                Check(figure.State.RustAt == rust, "o prazo da ferrugem é do lugar, não do espantalho");
                sky.Set(9.5f, WeatherKind.Clear);
                Side(foot, -figure.transform.right, 3.0f, 1.45f, 1.05f, 44f);
                yield return Frames(60);
                yield return Shot("novo");
            }

            // ---------------------------------------------------------------- the ladder
            if (Wants("escada"))
            {
                bool Free(FruitLadder one) => one.Standing && !Physics.Raycast(one.transform.position + Vector3.up * 3.4f, Vector3.up, 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var ladders = FruitLadder.All.Where(Free).ToArray();
                Check(ladders.Length >= 2, $"{ladders.Length} escadas ao ar livre");
                var first = ladders[0];
                var spot = first.transform.position;
                var way = Open(spot, 3.4f, first.Solid);
                hero.Unequip(GearKind.Weapon);
                yield return Stand(spot, way, 2.2f);
                Side(spot, way, 5.2f, 1.9f, 1.1f, 48f);
                PlayerInputReader.ScriptedMove = new Vector2(0f, 0.45f);
                yield return Film("anda", 4, 32);
                Check(first.Standing, "andando, a escada fica em pé");
                Check((motor.transform.position - spot).magnitude > 0.5f, "andando, ela segura o herói");
                PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                yield return Frames(60);
                Check(first.Standing, "encostado nela, empurrar parado também não derruba");
                yield return Stand(spot, way, 3.4f);
                Side(spot, way, 5.2f, 1.9f, 1.1f, 48f);
                PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                for (var f = 0; f < 200 && first.Standing; f++) yield return null;
                Check(!first.Standing, "correndo, a escada cai");
                yield return Film("tromba", 10, 6);
                PlayerInputReader.ScriptedMove = Vector2.zero;
                yield return Frames(150);
                yield return Shot("caida");
                Check(first.Frames.All(f => f.Rises < 0.5f), "ficou deitada no chão (" + string.Join(", ", first.Frames.Select(f => $"{Mathf.Asin(f.Rises) * Mathf.Rad2Deg:F0}°")) + " do chão)");
                Check(first.Frames.All(f => f.Body.worldCenterOfMass.y > Ground(f.Body.worldCenterOfMass) - 0.1f), "não afundou no chão");

                var second = ladders.Skip(1).OrderByDescending(l => (l.transform.position - spot).sqrMagnitude).First();
                spot = second.transform.position;
                way = Open(spot, 1.3f, second.Solid);
                Hold(2);
                yield return Stand(spot, way, 1.25f);
                Side(spot, way, 5.0f, 1.9f, 1.1f, 48f);
                yield return Blow(() => !second.Standing);
                Check(!second.Standing && second.Frames.Count >= 3 && second.Frames.Any(f => f.Cut), $"a espada corta a escada em {second.Frames.Count} partes");
                yield return Film("serra", 12, 6);
                yield return Frames(120);
                yield return Shot("cortada");
                Check(second.Frames.All(f => f.Rises < 0.66f), "o que foi cortado caiu (" + string.Join(", ", second.Frames.Select(f => $"{Mathf.Asin(f.Rises) * Mathf.Rad2Deg:F0}°")) + " do chão)");
            }

            Time.captureFramerate = 0;
            Debug.Log($"ZXESPANTALHO fim: {faults} falha(s)");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(faults == 0 ? 0 : 1);
        }
    }
}
