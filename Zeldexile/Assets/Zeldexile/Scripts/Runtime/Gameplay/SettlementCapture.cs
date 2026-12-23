using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot lugares.png -zxlugares": the hero visits the places people built, on foot and with the game's own camera.
    /// Parts, all of them unless "-zxparte a,b" picks some: "casas" (knocks on every door, opens it, walks in, climbs to
    /// the loft), "ruina" (the gate, the nave, the bell, the lookout of the tower), "lapa" (from the mouth of the cave to
    /// the lake below, and a swim), "vila" (the square, the notes, the signposts, by day and by night). It exits with
    /// code 1 when a door, a stair, the bell, a board or the way through the cave does not work.
    /// </summary>
    internal static class SettlementCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxlugares", Sequence);

        /// <summary>The way down the cave, in metres of the region.</summary>
        internal static readonly Vector2[] WayDown =
        {
            new Vector2(885f, 836f), new Vector2(885f, 847f), new Vector2(883f, 856f), new Vector2(875f, 865.5f), new Vector2(867f, 868f),
            new Vector2(859f, 872f), new Vector2(852f, 879f), new Vector2(850f, 888f), new Vector2(857f, 895f)
        };

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var at = System.Array.IndexOf(args, "-zxparte");
            var parts = at >= 0 && at + 1 < args.Length ? new HashSet<string>(args[at + 1].Split(',')) : null;
            bool Wanted(string part) => parts == null || parts.Contains(part);
            yield return new WaitForSecondsRealtime(3f);
            var world = RegionWorld.Current;
            if (world == null || world.Houses == null)
            {
                Debug.LogError("Lugares: esta captura precisa do vale.");
                Application.Quit(1);
                yield break;
            }

            var failures = new List<string>();
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            var motor = world.Motor;
            var hero = motor.transform;
            var rig = motor.CameraRig;
            var sky = World.Atmosphere.AtmosphereController.Current;
            sky.Set(10f, WeatherKind.Clear);
            Time.captureFramerate = 60;
            var end = new WaitForEndOfFrame();

            IEnumerator Shot(string name, int settle = 0)
            {
                for (var i = 0; i < settle; i++) yield return null;
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            IEnumerator Stand(Vector3 feet, float yaw)
            {
                motor.StandAt(feet, yaw);
                for (var i = 0; i < 3; i++)
                {
                    PlayerInputReader.ScriptedLook = new Vector2(Mathf.DeltaAngle(rig.Yaw, yaw), rig.Pitch - 12f) / 1.6f;
                    yield return null;
                    PlayerInputReader.ScriptedLook = Vector2.zero;
                    yield return null;
                }
            }

            float Flat(Vector3 to) => new Vector2(to.x - hero.position.x, to.z - hero.position.z).magnitude;

            // Walks there the way a player would: the stick points at the goal, the camera follows by itself.
            IEnumerator Walk(Vector3 to, float close, int frames, bool turn = true)
            {
                for (var i = 0; i < frames && Flat(to) > close; i++)
                {
                    var way = to - hero.position;
                    var bearing = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                    var angle = Mathf.DeltaAngle(rig.Yaw, bearing) * Mathf.Deg2Rad;
                    PlayerInputReader.ScriptedMove = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    if (turn) PlayerInputReader.ScriptedLook = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(rig.Yaw, bearing), -3f, 3f) / 1.6f, 0f);
                    yield return null;
                }
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedLook = Vector2.zero;
                for (var i = 0; i < 12; i++) yield return null;
                PlayerInputReader.ScriptedMove = null;
            }

            if (Wanted("casas"))
            {
                hud.enabled = false;
                foreach (var house in world.Houses)
                {
                    var id = house.Site.Id;
                    var front = Quaternion.Euler(0f, house.Site.Yaw, 0f) * Vector3.forward;
                    if (house.Door != null)
                    {
                        var door = house.Door.transform.position;
                        var step = door + front * 2.6f;
                        step.y = world.GroundY(step) + 0.6f;
                        yield return Stand(step, house.Site.Yaw + 180f);
                        yield return Walk(door - front * 2.4f, 0.4f, 80, false);
                        if (house.Room.Depth(hero.position + Vector3.up * 0.4f) > 0.35f) failures.Add($"{id}: atravessou a porta fechada");
                        PlayerInputReader.ScriptedInteractPress = true;
                        for (var i = 0; i < 80; i++) yield return null;
                        if (!house.Door.Open) failures.Add($"{id}: a porta não abriu com a tecla");
                        yield return Walk(door - front * 2.4f, 0.4f, 150);
                    }
                    else
                    {
                        var gate = house.transform.position + front * (house.Site.Depth * 0.5f + 3f);
                        gate.y = world.GroundY(gate) + 0.2f;
                        yield return Stand(gate, house.Site.Yaw + 180f);
                        yield return Walk(house.transform.position, 0.8f, 260);
                    }
                    if (house.Room.Depth(hero.position + Vector3.up * 0.4f) < 0.4f) failures.Add($"{id}: não entrou (parou em {house.transform.InverseTransformPoint(hero.position)})");
                    yield return Shot(id + "-1-dentro", 24);

                    var climb = house.StairHead - house.StairFoot;
                    yield return Stand(house.StairFoot, Mathf.Atan2(climb.x, climb.z) * Mathf.Rad2Deg);
                    yield return Shot(id + "-2-escada", 16);
                    yield return Walk(house.StairHead, 0.5f, 420);
                    if (hero.position.y < house.StairHead.y - 0.35f) failures.Add($"{id}: não subiu a escada (parou em {house.transform.InverseTransformPoint(hero.position)})");
                    yield return Shot(id + "-3-mezanino", 24);
                }
            }

            if (Wanted("ruina") && world.Ruins != null)
            {
                hud.enabled = false;
                var ruins = world.Ruins;
                var gate = world.WorldAt(RuinSites.U + 32f, RuinSites.V, 0.2f);
                yield return Stand(gate, 270f);
                yield return Shot("ruina-1-portao", 30);
                yield return Walk(world.WorldAt(RuinSites.U + 17f, RuinSites.V), 1f, 400);
                yield return Shot("ruina-2-patio", 20);
                yield return Walk(world.WorldAt(RuinSites.U - 4f, RuinSites.V), 1.2f, 600);
                if (hero.position.x - world.Origin.x > RuinSites.U - 2f) failures.Add("ruína: não passou pela porta da igreja");
                yield return Shot("ruina-3-nave", 20);
                var bell = ruins.Bell.transform.position;
                var side = bell + Vector3.right * 1.9f;
                side.y = world.GroundY(side) + 0.2f;
                yield return Stand(side, 270f);
                hud.enabled = true;
                for (var i = 0; i < 20; i++) yield return null;
                yield return Shot("ruina-4-sino");
                PlayerInputReader.ScriptedInteractPress = true;
                for (var i = 0; i < 40; i++) yield return null;
                if (ruins.Bell.Rung == 0) failures.Add("ruína: o sino não tocou");
                yield return Shot("ruina-5-eco", 10);
                hud.enabled = false;
                // Up the winding stair of the tower: step by step, each a little higher than the last.
                var steps = ruins.Stair;
                yield return Stand(steps[0] + Vector3.up * 0.3f, 0f);
                for (var i = 1; i < steps.Count; i++) yield return Walk(steps[i], 0.35f, 90);
                yield return Walk(ruins.Lookout, 0.4f, 150);
                if (hero.position.y < ruins.Lookout.y - 0.4f) failures.Add($"ruína: não subiu ao mirante (parou {hero.position.y - ruins.Tower.y:F1} m acima do chão)");
                yield return Shot("ruina-6-mirante");
            }

            if (Wanted("lapa") && world.Cave != null)
            {
                hud.enabled = false;
                var cave = world.Cave;
                yield return Stand(world.WorldAt(882f, 822f, 0.3f), 10f);
                yield return Shot("lapa-1-trilha", 30);
                for (var i = 0; i < WayDown.Length; i++)
                {
                    var goal = world.Origin + new Vector3(WayDown[i].x, 0f, WayDown[i].y);
                    yield return Walk(goal, 1.1f, 420);
                    if (Flat(goal) > 1.8f)
                    {
                        failures.Add($"lapa: parou antes do ponto {i + 1}, em {hero.position - world.Origin}");
                        break;
                    }
                    yield return Shot($"lapa-2-passo-{i + 1}", 6);
                }
                if (hero.position.y - world.Origin.y > 19f) failures.Add("lapa: não chegou ao salão de baixo");
                // Off the shore of the lake: the hero must float and be able to leave.
                yield return Walk(world.Origin + new Vector3(872f, 0f, 899f), 1f, 420);
                for (var i = 0; i < 50; i++) yield return null;
                if (hero.position.y < cave.WaterY - 2.4f || motor.SwimWater == null) failures.Add($"lapa: não nadou no lago (em {hero.position - world.Origin})");
                yield return Shot("lapa-3-lago");
                yield return Walk(world.Origin + new Vector3(857f, 0f, 895f), 1.2f, 600);
                if (Flat(world.Origin + new Vector3(857f, 0f, 895f)) > 2f) failures.Add($"lapa: não saiu da água (em {hero.position - world.Origin})");
                yield return Shot("lapa-4-margem", 10);
            }

            if (Wanted("vila"))
            {
                hud.enabled = true;
                var boards = Object.FindObjectsByType<Signboard>(FindObjectsSortMode.None);
                if (boards.Length < 8) failures.Add($"placas: só {boards.Length}");
                foreach (var board in boards)
                    if (board.Planks.Count < 3) failures.Add($"placa em {board.transform.position - world.Origin} com {board.Planks.Count} tábuas");
                var square = world.WorldAt(354f, 212f);
                System.Array.Sort(boards, (a, b) => (a.transform.position - square).sqrMagnitude.CompareTo((b.transform.position - square).sqrMagnitude));
                var post = boards[0].transform.position;
                var from = post + new Vector3(-1.5f, 0f, -0.6f);
                from.y = world.GroundY(from) + 0.2f;
                yield return Stand(from, 68f);
                yield return Shot("vila-1-placa", 30);
                PlayerInputReader.ScriptedInteractPress = true;
                yield return Shot("vila-2-placa-lida", 30);
                if (hud.Reading == null) failures.Add("placa: o cartão de leitura não apareceu");
                foreach (var house in world.Houses)
                {
                    if (house.Notes == null) continue;
                    var board = house.Notes.transform.position;
                    var before = board + Quaternion.Euler(0f, house.Site.Yaw, 0f) * Vector3.forward * 1.5f;
                    before.y = world.GroundY(before) + 0.2f;
                    yield return Stand(before, house.Site.Yaw + 180f);
                    for (var i = 0; i < 20; i++) yield return null;
                    PlayerInputReader.ScriptedInteractPress = true;
                    yield return Shot("vila-3-recado-" + house.Site.Id, 30);
                    if (house.Notes.Read == 0) failures.Add($"{house.Site.Id}: o quadro de recados não foi lido");
                }
                hud.enabled = false;
                foreach (var (name, hour) in new[] { ("dia", 10f), ("tarde", 17.5f), ("noite", 21.5f) })
                {
                    sky.Set(hour, WeatherKind.Clear);
                    yield return Stand(world.WorldAt(352f, 224f, 0.2f), 122f);
                    yield return Shot("vila-4-" + name, 60);
                }
            }

            foreach (var failure in failures) Debug.LogError("Lugares: " + failure);
            Debug.Log($"Lugares: {world.Houses.Count} casas, {failures.Count} problemas");
            Application.Quit(failures.Count > 0 ? 1 : 0);
        }
    }
}
