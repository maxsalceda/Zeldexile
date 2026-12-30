using System.Collections;
using System.Linq;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxescondido": the five hidden pieces of the Traje da Corticeira. Each place is photographed (path-lugar-*),
    /// then the hero goes there as a player would, swimming, walking and climbing with the stamina of the start, and takes the piece
    /// with the key (path-vai-*). Leaves with code 1 when one cannot be reached, can be taken from where it should not, shows by day
    /// when it is of the night, or does not come into the wardrobe. "-zxparte lugares,cabeca,tronco,maos,pernas,pes" runs only those.
    /// </summary>
    internal static class HiddenCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxescondido", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var at = System.Array.IndexOf(args, "-zxparte");
            var only = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : null;
            bool Wants(string part) => only == null || only.Contains(part);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var all = HiddenOutfit.Current;
            if (world == null || world.Motor == null || all == null || all.Pieces.Count != 5)
            {
                Debug.LogError($"ZXESCONDIDO: precisa do vale e das cinco peças ({(all == null ? 0 : all.Pieces.Count)}).");
                Application.Quit(1);
                yield break;
            }

            var sky = AtmosphereController.Current;
            sky.Set(10.5f, WeatherKind.Clear);
            var hero = world.Player;
            var motor = world.Motor;
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var hud = Object.FindAnyObjectByType<GameHud>();
            var use = hero.GetComponent<PlayerInteractor>();
            var faults = 0;
            Time.captureFramerate = 60;
            // The road is what is tried here, not the fights along it.
            foreach (var enemy in Combat.EnemyBrain.Active.ToArray())
                foreach (var p in all.Pieces)
                    if (enemy != null && Vector3.Distance(enemy.transform.position, p.transform.position) < 60f) { enemy.gameObject.SetActive(false); break; }

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXESCONDIDO {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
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
            HiddenPiece Piece(string id) => all.Pieces.FirstOrDefault(p => p.Site.Id == id);
            Vector3 Ground(float u, float v) => world.WorldAt(u, v, 0.1f);
            bool Offered(HiddenPiece piece) => use.Current == piece;
            void Still()
            {
                PlayerInputReader.ScriptedMove = null;
                PlayerInputReader.ScriptedSprint = false;
                PlayerInputReader.ScriptedLift = 0f;
            }
            IEnumerator Stand(Vector3 spot, Vector3 toward)
            {
                Still();
                hud.CaptureWithoutUI = false;
                var yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(toward - spot, Vector3.up)).eulerAngles.y;
                motor.StandAt(spot, yaw);
                rig.enabled = true;
                cam.fieldOfView = 60f;
                rig.Face(yaw);
                yield return Frames(60);
            }
            // Forward, always turned to the goal, until something is true.
            IEnumerator Go(Vector3 goal, System.Func<bool> done, float seconds, string film, bool run = false)
            {
                var shots = 0;
                var last = motor.transform.position;
                for (var f = 0; f < seconds * 60f && !done(); f++)
                {
                    var flat = Vector3.ProjectOnPlane(goal - motor.transform.position, Vector3.up);
                    if (flat.sqrMagnitude > 0.04f && motor.Current != PlayerMotor.State.Climbing) rig.Face(Quaternion.LookRotation(flat).eulerAngles.y);
                    PlayerInputReader.ScriptedMove = Vector2.up;
                    PlayerInputReader.ScriptedSprint = run;
                    // Stopped by a wall: a jump at it, and the hands take hold.
                    if (f % 40 == 39)
                    {
                        if (motor.Current == PlayerMotor.State.Grounded && (motor.transform.position - last).magnitude < 0.3f) PlayerInputReader.ScriptedJump = true;
                        last = motor.transform.position;
                    }
                    if (f % 100 == 50 && shots < 5) yield return Shot($"vai-{film}-{++shots}");
                    yield return null;
                }
                Still();
            }
            IEnumerator Take(HiddenPiece piece, string film)
            {
                yield return Frames(20);
                Check(Offered(piece), $"{piece.name}: o aviso é dela ({(use.Current == null ? "nada" : use.Current.name)}), a {Vector3.Distance(motor.transform.position, piece.transform.position):0.00} m dos pés, stamina {hero.Stamina.Current:0} de {hero.Stamina.Max:0}, {motor.Current}");
                yield return Shot($"vai-{film}-aviso");
                int Had() => hero.Wardrobe.Concat(Armor.Slots.Select(hero.Worn)).Count(w => w != null && w.Set == ArmorCatalog.CoralTree);
                var before = Had();
                var id = piece.Site.Id;
                var slot = piece.Site.Slot;
                PlayerInputReader.ScriptedInteractPress = true;
                yield return Frames(3);
                Check(all.Found.Contains(id) && Had() == before + 1, $"{id} foi para a mochila");
                Check(hero.Worn(slot) != null, $"{id}: {hero.Worn(slot)?.Name ?? "nada"} no corpo");
                yield return Frames(16);
                yield return Shot($"vai-{film}-pega");
                yield return Frames(80);
                yield return Shot($"vai-{film}-depois");
            }

            if (Wants("lugares"))
            {
                hud.CaptureWithoutUI = true;
                motor.StandAt(world.SpawnPoint, 0f);
                foreach (var piece in all.Pieces.ToArray())
                {
                    var name = piece.Site.Id.Split('/')[1];
                    var p = piece.transform.position;
                    sky.Set(piece.Site.ByNight ? 22.5f : 10.5f, WeatherKind.Clear);
                    var front = name == "cabeca" || name == "maos" ? (name == "maos" ? piece.transform.up : piece.transform.forward) : name == "pernas" ? new Vector3(0.5f, 0f, 0.8f) : name == "pes" ? new Vector3(0.3f, 0f, -1f) : new Vector3(0.2f, 0f, 1f);
                    front = Vector3.ProjectOnPlane(front, Vector3.up).normalized;
                    var side = Vector3.Cross(Vector3.up, front);
                    Eye(p + front * 1.5f + side * 0.35f + Vector3.up * (name == "cabeca" ? 0.15f : 0.8f), p, 45f);
                    yield return Frames(110);
                    yield return Shot($"lugar-{name}-perto");
                    Eye(p + front * 6f + side * 1.8f + Vector3.up * (name == "cabeca" ? -0.6f : 2.4f), p, 55f);
                    yield return Frames(50);
                    yield return Shot($"lugar-{name}-longe");
                }
                sky.Set(12f, WeatherKind.Clear);
                var altar = Piece(HiddenSites.OnAltar).transform.position;
                Eye(altar + new Vector3(0.6f, 1.6f, 3.4f), altar, 50f);
                yield return Frames(130);
                yield return Shot("lugar-tronco-dia");
                sky.Set(10.5f, WeatherKind.Clear);
                Eye(world.WorldAt(914f, 266f, 0f) + Vector3.up * 5f, world.WorldAt(920f, 255.5f, 2.4f), 55f);
                yield return Frames(60);
                yield return Shot("lugar-corticeira");
                Eye(world.WorldAt(930f, 271f, 1.7f), world.WorldAt(920f, 255.5f, 3f), 60f);
                yield return Frames(40);
                yield return Shot("lugar-corticeira-ponte");
                var hatch = world.WorldAt(712f, 478f);
                hatch.y = world.Origin.y;
                Eye(hatch + new Vector3(4f, 3f, -7f), hatch, 55f);
                yield return Frames(60);
                yield return Shot("lugar-cabeca-tona");
                Eye(world.WorldAt(585f, 719f, 2.6f), world.WorldAt(580f, 712f, 0.8f), 60f);
                yield return Frames(60);
                yield return Shot("lugar-pes-base");
            }

            if (Wants("cabeca"))
            {
                var piece = Piece(HiddenSites.OnGuardian);
                var p = piece.transform.position;
                yield return Stand(new Vector3(p.x - 14f, world.Origin.y - 1.2f, p.z - 3f), p);
                Check(motor.Current == PlayerMotor.State.Swimming, "o herói nada até a Guardiã");
                yield return Go(p, () => Vector3.ProjectOnPlane(p - motor.transform.position, Vector3.up).magnitude < 0.7f, 20f, "cabeca");
                Check(!Offered(piece), $"da tona o adorno não se alcança ({Vector3.Distance(motor.transform.position, p):0.00} m)");
                PlayerInputReader.ScriptedLift = -1f;
                for (var f = 0; f < 400 && !Offered(piece); f++) yield return null;
                Check(motor.Diving, "é preciso mergulhar");
                Debug.Log($"ZXESCONDIDO: ar {motor.Breath.Air:P0}");
                Still();
                yield return Take(piece, "cabeca");
            }

            if (Wants("tronco"))
            {
                var piece = Piece(HiddenSites.OnAltar);
                var p = piece.transform.position;
                sky.Set(13f, WeatherKind.Clear);
                yield return Stand(Ground(71f, 621f), p);
                yield return Go(p, () => Offered(piece), 5f, "tronco-dia");
                yield return Frames(60);
                Check(!piece.Here && !Offered(piece), "de dia não há nada no altar");
                sky.Set(21f, WeatherKind.Clear);
                yield return Stand(Ground(71f, 621f), p);
                yield return Frames(90);
                Check(piece.Here, "de noite a peça está no altar");
                yield return Go(p, () => Offered(piece), 6f, "tronco");
                yield return Take(piece, "tronco");
                sky.Set(10.5f, WeatherKind.Clear);
            }

            if (Wants("maos"))
            {
                var piece = Piece(HiddenSites.InHand);
                var p = piece.transform.position;
                var front = Vector3.ProjectOnPlane(piece.transform.up, Vector3.up).normalized;
                // All around its foot, wading: never within reach.
                var near = float.MaxValue;
                for (var k = 0; k < 12; k++)
                {
                    var spot = p + Quaternion.Euler(0f, k * 30f, 0f) * front * 1.5f;
                    motor.StandAt(world.WorldAt(spot.x - world.Origin.x, spot.z - world.Origin.z, 0.05f), 0f);
                    yield return Frames(6);
                    near = Mathf.Min(near, Vector3.Distance(motor.transform.position, p));
                    if (Offered(piece)) Check(false, $"as luvas se alcançam de pé na água, a {k * 30} graus");
                }
                Debug.Log($"ZXESCONDIDO: do pé da mão as luvas ficam a {near:0.00} m");
                yield return Stand(Ground(786f, 599f), p);
                yield return Go(p, () => Offered(piece), 20f, "maos");
                Check(motor.Current == PlayerMotor.State.Climbing || motor.transform.position.y > world.Origin.y + 0.3f, $"chega às luvas escalando ({motor.Current}, {motor.transform.position.y - world.Origin.y:0.0} m sobre o lago)");
                yield return Take(piece, "maos");
            }

            if (Wants("pernas"))
            {
                var piece = Piece(HiddenSites.UnderBridge);
                var p = piece.transform.position;
                yield return Stand(world.WorldAt(921f, 263f, 0f) + Vector3.up * 9.3f, p);
                Debug.Log($"ZXESCONDIDO: sobre a ponte a {motor.transform.position.y - world.Origin.y:0.0} m");
                Check(motor.transform.position.y > world.Origin.y + 8f && !Offered(piece), "de cima da ponte a peça não se alcança");
                yield return Stand(Ground(907f, 272f), p);
                yield return Go(p, () => Offered(piece), 25f, "pernas");
                yield return Take(piece, "pernas");
            }

            if (Wants("pes"))
            {
                var piece = Piece(HiddenSites.OnRock);
                var p = piece.transform.position;
                yield return Stand(Ground(582.6f, 716.3f), p);
                yield return Go(p, () => Offered(piece), 45f, "pes");
                yield return Take(piece, "pes");
            }

            Debug.Log($"ZXESCONDIDO: {all.Found.Count} achadas, {all.Lying} pétalas no chão e {all.Afloat} na água, {faults} falha(s)");
            Application.Quit(faults > 0 ? 1 : 0);
        }
    }
}
