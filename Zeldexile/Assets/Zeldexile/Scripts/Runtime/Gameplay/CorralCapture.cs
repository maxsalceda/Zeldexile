using System.Collections;
using System.Linq;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;
using Zeldexile.World.Village;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxcurral": the corral beside the tent of the hero. path-lugar-1..6 (from the camp, the road, above, the mud,
    /// the saddle, the tent), path-porteira-1..8 (the use key, the hero goes in, it shuts by itself), path-gado-01..24 (the herd from
    /// one side), path-perto-1..4 (each cow), path-passo-01..12 (one walks), path-cavalo-(clip)-1..8 (spread over each clip), path-cavalo-vivo-01..40 (as it likes, two seconds apart), path-cavalo-olha-1..4 (the hero comes near) and path-cabresto, path-rosalino-1..3,
    /// path-deita-01..08, path-noite-1..3, path-levanta-01..08, path-tarde and path-chuva. Leaves with code 1 when an animal is missing
    /// or out of the fence, when the gate does not open, let him in and shut, when a cow walks through him or another one, when the
    /// herd does not lie down at night and rise at dawn, or when the saddle is not on its trestle. "-zxparte lugar,porteira,gado,cavalo,rosalino,noite,tempo".
    /// </summary>
    internal static class CorralCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxcurral", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var k = System.Array.IndexOf(args, "-zxparte");
            var only = k >= 0 && k + 1 < args.Length ? args[k + 1].Split(',') : null;
            bool Wants(string part) => only == null || only.Contains(part);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            var herd = CorralHerd.Current;
            var gate = CorralGate.Current;
            if (motor == null || herd == null || gate == null)
            {
                Debug.LogError("ZXCURRAL: precisa do vale, do gado e da porteira.");
                Application.Quit(1);
                yield break;
            }

            var sky = AtmosphereController.Current;
            sky.Set(9.5f, WeatherKind.Clear);
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var use = motor.GetComponentInChildren<PlayerInteractor>();
            var hud = Object.FindAnyObjectByType<GameHud>();
            var faults = 0;
            Time.captureFramerate = 60;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXCURRAL {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.jpg");
                yield return null;
                yield return null;
            }
            Vector3 Of(float x, float up, float z) => world.WorldAt(Corral.U + x, Corral.V + z, up);
            void Eye(Vector3 from, Vector3 to, float fov)
            {
                rig.enabled = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.fieldOfView = fov;
            }
            void Hero(float x, float z, float yaw)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                motor.StandAt(Of(x, 0.06f, z), yaw);
            }
            Vector3 Local(Vector3 p) => p - Of(0f, 0f, 0f);
            // The worst of the herd: how far inside the fence, and how far from one another.
            (float within, float gap) Herd()
            {
                float within = 99f, gap = 99f;
                foreach (var cow in herd.Cows)
                {
                    var f = CattleMind.Facing(cow.Mind.Yaw) * (CattleMind.Half * cow.Mind.Size);
                    foreach (var p in new[] { cow.Mind.At + f, cow.Mind.At, cow.Mind.At - f })
                    {
                        within = Mathf.Min(within, Corral.Within(p.u, p.v));
                        foreach (var other in herd.Cows) if (other != cow) gap = Mathf.Min(gap, other.Mind.Reach(p));
                    }
                }
                return (within, gap);
            }

            if (hud != null) hud.CaptureWithoutUI = true;
            Check(herd.Cows.Count == Corral.Herd.Length, $"{herd.Cows.Count} cabeças de gado");
            Check(herd.Steed != null, "o cavalo está no palanque");
            var saddle = GameObject.Find("Sela do Rosalino");
            var seat = saddle != null ? saddle.GetComponentInChildren<Renderer>().bounds : default;
            Check(saddle != null && Mathf.Abs(seat.min.y - (Of(Corral.Trestle.East, 0f, Corral.Trestle.North).y + 0.73f)) < 0.12f, $"a sela está no cavalete (estribos a {seat.min.y - Of(Corral.Trestle.East, 0f, Corral.Trestle.North).y:F2} m do chão)");

            if (Wants("lugar"))
            {
                Hero(-3.2f, 13.4f, 160f);
                rig.enabled = true;
                rig.Face(160f);
                yield return Frames(90);
                yield return Shot("lugar-1");
                Eye(Of(1.5f, 2.6f, 19.5f), Of(-0.3f, 0.8f, 3f), 52f);
                yield return Frames(20);
                yield return Shot("lugar-2");
                Eye(Of(-13f, 8.5f, -9f), Of(0f, 0f, 3f), 52f);
                yield return Frames(20);
                yield return Shot("lugar-3");
                Eye(Of(-0.4f, 1.7f, 1.0f), Of(2.6f, 0.0f, 4.6f), 58f);
                yield return Frames(20);
                yield return Shot("lugar-4");
                var t = Corral.Trestle;
                var (sx, sz) = t.Out(-1.9f, 1.0f);
                Eye(Of(sx, 1.55f, sz), Of(t.East, 0.75f, t.North), 46f);
                yield return Frames(20);
                yield return Shot("lugar-5");
                (sx, sz) = t.Out(2.1f, -0.7f);
                Eye(Of(sx, 1.35f, sz), Of(t.East, 0.75f, t.North), 46f);
                yield return Frames(6);
                yield return Shot("lugar-6");
                Eye(Of(-0.6f, 1.9f, 12.6f), Of(5.2f, 0.9f, 10.4f), 56f);
                yield return Frames(20);
                yield return Shot("lugar-7");
                Eye(Of(4.0f, 1.5f, 2.2f), Of(4.5f, 0.4f, 4.8f), 56f);
                yield return Frames(6);
                yield return Shot("lugar-8");
            }

            if (Wants("porteira"))
            {
                Hero(0.2f, 8.1f, 180f);
                rig.enabled = true;
                rig.Face(180f);
                yield return Frames(70);
                Check(use.Current == gate && use.Prompt == "Abrir a porteira", $"o aviso é de abrir a porteira ({use.Prompt})");
                PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                yield return Frames(70);
                PlayerInputReader.ScriptedMove = Vector2.zero;
                Check(Local(motor.transform.position).z > 6.4f, $"fechada, ninguém passa (parou em {Local(motor.transform.position).z:F2})");
                PlayerInputReader.ScriptedInteractPress = true;
                for (var i = 1; i <= 4; i++) { yield return Shot("porteira-" + i); yield return Frames(26); }
                Check(gate.Open && gate.Still && Mathf.Abs(gate.Angle) > 90f, $"a porteira abre inteira ({gate.Angle:F0} graus)");
                PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                for (var i = 5; i <= 6; i++) { yield return Frames(55); yield return Shot("porteira-" + i); }
                PlayerInputReader.ScriptedMove = Vector2.zero;
                yield return Frames(10);
                var at = Local(motor.transform.position);
                Check(Corral.Within(at.x, at.z) > 0.5f, $"o herói entra andando ({at.x:F1}, {at.z:F1})");
                Hero(0f, 14f, 180f);
                yield return Frames(150);
                Eye(Of(-3.4f, 1.8f, 10.5f), Of(0f, 0.7f, 6.3f), 46f);
                yield return Frames(4);
                yield return Shot("porteira-7");
                Check(!gate.Open && gate.Still && Mathf.Abs(gate.Angle) < 0.1f, $"a porteira se fecha sozinha ({gate.Angle:F1} graus)");
                // Against the fence, running.
                Hero(-10.6f, 0.4f, 90f);
                rig.enabled = true;
                rig.Face(90f);
                yield return Frames(20);
                PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                yield return Frames(110);
                PlayerInputReader.ScriptedMove = Vector2.zero;
                at = Local(motor.transform.position);
                Check(Corral.Within(at.x, at.z) < 0f, $"a cerca segura o herói ({at.x:F1}, {at.z:F1})");
                yield return Shot("porteira-8");
            }

            if (Wants("gado"))
            {
                sky.Set(9.5f, WeatherKind.Clear);
                Hero(-12.5f, 9.2f, 100f);
                Eye(Of(-11.4f, 2.5f, -1.0f), Of(0.5f, 0.3f, 0f), 58f);
                float within = 99f, gap = 99f;
                for (var i = 1; i <= 24; i++)
                {
                    yield return Shot($"gado-{i:D2}");
                    for (var g = 0; g < 100; g++)
                    {
                        yield return null;
                        var (a, b) = Herd();
                        within = Mathf.Min(within, a);
                        gap = Mathf.Min(gap, b);
                    }
                }
                Check(within > 0.2f, $"o gado fica dentro da cerca ({within:F2} m no pior instante)");
                Check(gap > 0.3f, $"nenhuma vaca entra na outra ({gap:F2} m entre as linhas do corpo)");
                for (var i = 0; i < herd.Cows.Count; i++)
                {
                    var c = herd.Cows[i].Body.transform;
                    var side = c.right * (i % 2 == 0 ? 1f : -1f);
                    Eye(c.position + side * 2.4f + c.forward * 1.5f + Vector3.up * 1.35f, c.position + Vector3.up * 0.75f * herd.Cows[i].Mind.Size + c.forward * 0.15f, 50f);
                    yield return null;
                    yield return Shot("perto-" + (i + 1));
                }
                // One that walks, seen from the side by a view that goes with it.
                CorralHerd.Head walker = null;
                for (var wait = 0; wait < 3600 && walker == null; wait++)
                {
                    walker = herd.Cows.Find(c => c.Mind.Now == CattleMind.Doing.Walk && c.Mind.Speed > 0.5f);
                    yield return null;
                }
                Check(walker != null, "alguma vaca anda");
                for (var i = 1; walker != null && i <= 12; i++)
                {
                    var c = walker.Body.transform;
                    Eye(c.position + c.right * 3.4f + Vector3.up * 1.0f, c.position + Vector3.up * 0.75f, 46f);
                    yield return null;
                    yield return Shot($"passo-{i:D2}");
                    yield return Frames(6);
                }
                // The hero in front of a cow that walks: it stops.
                walker = null;
                for (var wait = 0; wait < 5400 && walker == null; wait++)
                {
                    walker = herd.Cows.Find(c => c.Mind.Now == CattleMind.Doing.Walk && c.Mind.Speed > 0.5f);
                    yield return null;
                }
                if (walker != null)
                {
                    var ahead = walker.Body.transform.position + walker.Body.transform.forward * (CattleMind.Half * walker.Mind.Size + 1.3f);
                    var spot = Local(ahead);
                    Hero(spot.x, spot.z, walker.Mind.Yaw + 180f);
                    rig.enabled = true;
                    rig.Face(walker.Mind.Yaw + 120f);
                    var closest = 99f;
                    for (var i = 0; i < 240; i++)
                    {
                        yield return null;
                        var p = Local(motor.transform.position);
                        closest = Mathf.Min(closest, walker.Mind.Reach(new P2(p.x, p.z)));
                    }
                    Check(closest > 0.6f, $"a vaca para diante do herói ({closest:F2} m)");
                    yield return Shot("heroi");
                }
            }

            if (Wants("cavalo") && herd.Steed != null)
            {
                sky.Set(9.5f, WeatherKind.Clear);
                Hero(-12.5f, 9.2f, 100f);
                var h = herd.Steed.transform;
                var names = CorralHerd.HorseFiles;
                var span = 0f;
                for (var c = 0; c < names.Length; c++)
                {
                    herd.Held = c;
                    yield return Frames(30);
                    Eye(h.position - h.right * 3.5f + h.forward * 1.0f + Vector3.up * 1.55f, h.position + h.forward * 0.55f + Vector3.up * 0.95f, 50f);
                    var gap = Mathf.Max(2, (int)(herd.Steed.Length(c) * 60f / 8f) - 2);
                    for (var i = 1; i <= 8; i++)
                    {
                        yield return Shot($"cavalo-{names[c]}-{i}");
                        for (var g = 0; g < gap; g++) { yield return null; span = Mathf.Max(span, herd.RopeSpan); }
                    }
                }
                herd.Held = -1;
                var did = new System.Collections.Generic.HashSet<HorseMind.Doing>();
                for (var i = 1; i <= 40; i++)
                {
                    yield return Shot($"cavalo-vivo-{i:D2}");
                    for (var g = 0; g < 118; g++) { yield return null; span = Mathf.Max(span, herd.RopeSpan); did.Add(herd.SteedMind.Now); }
                }
                Debug.Log("ZXCURRAL: em 80 s o cavalo fez " + string.Join(", ", did.Select(d => names[(int)d])));
                Check(did.Count >= 3, "o cavalo varia o que faz");
                // The hero comes to his side: the ears first, then the head.
                for (var wait = 0; wait < 7200 && herd.SteedMind.Now != HorseMind.Doing.Stand; wait++) yield return null;
                Hero(Local(h.position).x + 2.6f, Local(h.position).z + 1.4f, 260f);
                Eye(h.position - h.right * 1.2f + h.forward * 4.2f + Vector3.up * 1.9f, h.position + h.forward * 0.9f + Vector3.up * 1.3f, 46f);
                for (var i = 1; i <= 4; i++)
                {
                    yield return Shot("cavalo-olha-" + i);
                    for (var g = 0; g < 40; g++) { yield return null; span = Mathf.Max(span, herd.RopeSpan); }
                }
                Hero(-12.5f, 9.2f, 100f);
                Check(span < CorralHerd.RopeLength, $"o cabo do cabresto alcança o palanque ({span:F2} m no pior instante)");
                herd.Held = 0;
                yield return Frames(60);
                Eye(h.position + h.right * 1.5f + h.forward * 2.5f + Vector3.up * 1.75f, h.position + h.forward * 1.3f + Vector3.up * 1.4f, 44f);
                yield return Frames(4);
                yield return Shot("cabresto-1");
                Eye(h.position - h.right * 1.6f + h.forward * 1.9f + Vector3.up * 1.7f, h.position + h.forward * 1.2f + Vector3.up * 1.4f, 44f);
                yield return Frames(4);
                yield return Shot("cabresto-2");
                herd.Held = -1;
            }

            if (Wants("rosalino"))
            {
                VillagerActor man = null;
                foreach (var (hour, n) in new[] { (6.5f, 1), (8.4f, 2), (12.8f, 3), (20f, 4), (23.5f, 5) })
                {
                    sky.Set(hour, WeatherKind.Clear);
                    Hero(-12.5f, 9.2f, 100f);
                    yield return Frames(240);
                    man = VillageLife.Current.People.FirstOrDefault(p => p != null && p.Definition.Id == "rosalino");
                    Check(man != null, "Rosalino está no vale às " + hour);
                    if (man == null) break;
                    var m = man.transform;
                    var (bx, bz) = Corral.Tent.Out(0.02f, 0.75f);
                    var (hx, hz) = Corral.Tent.Out(-0.40f, -1.15f);
                    // At dawn he is by the horse: from his side, not through it.
                    var from = n == 5 ? Of(bx, 1.45f, bz) : m.position + m.forward * (n == 1 ? 0.9f : 2.7f) + m.right * (n == 1 ? -2.6f : 1.0f) + Vector3.up * 1.55f;
                    Eye(from, n == 5 ? Of(hx, 0.55f, hz) : m.position + Vector3.up * (n == 3 || n == 4 ? 0.8f : 1.05f), 46f);
                    yield return Frames(8);
                    yield return Shot("rosalino-" + n);
                }
            }

            if (Wants("noite"))
            {
                Hero(-12.5f, 9.2f, 100f);
                sky.Set(19.28f, WeatherKind.Clear);
                Eye(Of(-11.4f, 2.5f, -1.0f), Of(0.5f, 0.3f, 0f), 58f);
                for (var i = 1; i <= 16; i++) { yield return Shot($"deita-{i:D2}"); yield return Frames(110); }
                sky.Set(20.6f, WeatherKind.Clear);
                yield return Frames(30);
                Check(herd.Cows.All(c => c.Mind.IsDown), "ao anoitecer o gado se deita");
                yield return Shot("noite-1");
                sky.Set(1f, WeatherKind.Clear);
                yield return Frames(60);
                Check(herd.Cows.All(c => c.Mind.Now == CattleMind.Doing.Sleep), "de madrugada o gado dorme");
                Check(herd.Steed.Weight(4) > 0.9f, "o cavalo dorme em pé");
                yield return Shot("noite-2");
                var low = herd.Cows[0].Body.transform;
                Eye(low.position + low.right * 2.6f + low.forward * 1.2f + Vector3.up * 1.2f, low.position + Vector3.up * 0.4f, 50f);
                yield return Frames(4);
                yield return Shot("noite-3");
                Eye(Of(-1.5f, 2.2f, 14.5f), Of(0.5f, 0.8f, 7f), 56f);
                yield return Frames(20);
                yield return Shot("noite-4");
                sky.Set(5.22f, WeatherKind.Clear);
                Eye(Of(-11.4f, 2.5f, -1.0f), Of(0.5f, 0.3f, 0f), 58f);
                for (var i = 1; i <= 16; i++) { yield return Shot($"levanta-{i:D2}"); yield return Frames(110); }
                Check(herd.Cows.All(c => !c.Mind.IsDown), "de manhã o gado se levanta");
            }

            if (Wants("tempo"))
            {
                Hero(-12.5f, 9.2f, 100f);
                foreach (var (name, hour, weather) in new[] { ("tarde", 17.4f, WeatherKind.Clear), ("chuva", 11f, WeatherKind.Rain) })
                {
                    sky.Set(hour, weather);
                    Eye(Of(1.5f, 2.6f, 17.5f), Of(-0.3f, 0.8f, 3f), 54f);
                    yield return Frames(300);
                    yield return Shot(name + "-1");
                    Eye(Of(-0.4f, 1.7f, 1.0f), Of(2.6f, 0.0f, 4.6f), 58f);
                    yield return Frames(20);
                    yield return Shot(name + "-2");
                }
            }

            Debug.Log($"ZXCURRAL: {faults} falha(s).");
            Application.Quit(faults == 0 ? 0 : 1);
        }
    }
}
