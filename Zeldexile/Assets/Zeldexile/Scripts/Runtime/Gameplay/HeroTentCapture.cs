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
    /// "-zxshot path.png -zxtenda": the tent of the hero from outside (path-fora-1..4) and inside (path-dentro-1..4), the hero walking
    /// in through the door with the view of the game (path-entra-1..6), the chest opening and closing by the use key
    /// (path-abre-01..12, path-fecha-01..08, path-bau-perto), the bed (path-cama) and the night (path-noite-1..3). Leaves with code 1
    /// when he cannot walk in, when a prompt is missing, when the lid does not open, stop and close, when it does not close by itself
    /// or when the bed offers no rest. "-zxparte lugar,entra,bau,cama,noite" runs only those.
    /// </summary>
    internal static class HeroTentCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxtenda", Sequence);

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
            var chest = HeroChest.Current;
            if (motor == null || chest == null)
            {
                Debug.LogError("ZXTENDA: precisa do vale e do baú do herói.");
                Application.Quit(1);
                yield break;
            }

            var sky = AtmosphereController.Current;
            sky.Set(10f, WeatherKind.Clear);
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var use = motor.GetComponentInChildren<PlayerInteractor>();
            var hud = Object.FindAnyObjectByType<GameHud>();
            var faults = 0;
            Time.captureFramerate = 60;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXTENDA {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return null;
                yield return null;
            }
            Vector3 Of(float right, float up, float front)
            {
                var (u, v, _) = Encampment.Hero.At(right, front);
                return world.WorldAt(u, v, up);
            }
            void Eye(Vector3 from, Vector3 to, float fov)
            {
                rig.enabled = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.fieldOfView = fov;
            }
            IEnumerator Stand(float right, float front, float turn)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                motor.StandAt(Of(right, 0.06f, front), Encampment.Hero.Yaw + turn);
                rig.enabled = true;
                rig.Face(Encampment.Hero.Yaw + turn);
                yield return Frames(70);
            }
            void Hud(bool shown) { if (hud != null) hud.CaptureWithoutUI = !shown; }

            Hud(false);
            if (Wants("lugar"))
            {
                yield return Stand(-0.9f, 5.2f, 180f);
                Eye(Of(-1.6f, 1.9f, 8.2f), Of(0f, 1.4f, 0f), 48f);
                yield return Frames(30);
                yield return Shot("fora-1");
                Eye(Of(6.6f, 2.6f, 4.6f), Of(0f, 1.2f, 0f), 48f);
                yield return Frames(10);
                yield return Shot("fora-2");
                Eye(Of(-6.2f, 3.4f, -4.6f), Of(0f, 1.2f, 0f), 48f);
                yield return Frames(10);
                yield return Shot("fora-3");
                Eye(world.WorldAt(Encampment.U - 3f, Encampment.V + 4f, 3.4f), Of(0f, 1f, 0f), 50f);
                yield return Frames(10);
                yield return Shot("fora-4");
                Eye(Of(0.1f, 1.65f, 2.2f), Of(0f, 0.85f, -2f), 74f);
                yield return Frames(10);
                yield return Shot("dentro-1");
                Eye(Of(1.5f, 1.6f, 0.9f), Of(-1.4f, 0.6f, -1.2f), 60f);
                yield return Frames(10);
                yield return Shot("dentro-2");
                Eye(Of(-1.2f, 1.6f, 0.6f), Of(1.3f, 0.5f, -1.2f), 60f);
                yield return Frames(10);
                yield return Shot("dentro-3");
                Eye(Of(0.2f, 1.7f, -1.9f), Of(0f, 1.0f, 2f), 78f);
                yield return Frames(10);
                yield return Shot("dentro-4");
            }

            if (Wants("entra"))
            {
                yield return Stand(0f, 4.6f, 180f);
                PlayerInputReader.ScriptedMove = new Vector2(0f, 0.5f);
                for (var i = 1; i <= 6; i++)
                {
                    yield return Shot("entra-" + i);
                    yield return Frames(38);
                }
                PlayerInputReader.ScriptedMove = Vector2.zero;
                var d = motor.transform.position - Of(0f, 0f, 0f);
                d.y = 0f;
                Check(d.magnitude < 2.1f, $"o herói entra andando pela porta (parou a {d.magnitude:F2} m do meio)");
            }

            Hud(true);
            if (Wants("bau"))
            {
                chest.Swing(false);
                yield return Stand(CampCraft.HeroChestAt.x - 0.12f, CampCraft.HeroChestAt.z + 0.92f, 180f + CampCraft.HeroChestYaw);
                Check(use.Current == chest && use.Prompt == "Abrir o baú", $"o aviso é de abrir o baú ({use.Prompt})");
                yield return Shot("bau-aviso");
                Eye(Of(-0.35f, 1.55f, 0.55f), Of(1.2f, 0.45f, -1.6f), 50f);
                PlayerInputReader.ScriptedInteractPress = true;
                float worst = 0f, last = 0f;
                for (var i = 1; i <= 12; i++)
                {
                    ScreenCapture.CaptureScreenshot($"{stem}-abre-{i:D2}.png");
                    for (var g = 0; g < 7; g++)
                    {
                        yield return null;
                        worst = Mathf.Max(worst, Mathf.Abs(chest.Angle - last));
                        last = chest.Angle;
                    }
                }
                Check(chest.Open && chest.Still && Mathf.Abs(chest.Angle - chest.Wide) < 0.1f, $"a tampa abre inteira e para ({chest.Angle:F1} de {chest.Wide:F1} graus)");
                Check(worst < 6f, $"a tampa não salta ({worst:F1} graus no pior quadro)");
                Check(use.Prompt == "Fechar o baú", $"o aviso passa a ser de fechar ({use.Prompt})");
                var keep = motor.transform.position;
                motor.StandAt(Of(0.2f, 0.06f, 1.0f), Encampment.Hero.Yaw + 180f);
                Eye(Of(0.70f, 1.45f, -0.55f), Of(1.22f, 0.35f, -1.75f), 52f);
                yield return Frames(8);
                yield return Shot("bau-perto");
                motor.StandAt(keep, Encampment.Hero.Yaw + 180f + CampCraft.HeroChestYaw);
                yield return Frames(20);
                Eye(Of(-0.35f, 1.55f, 0.55f), Of(1.2f, 0.45f, -1.6f), 50f);
                PlayerInputReader.ScriptedInteractPress = true;
                for (var i = 1; i <= 8; i++)
                {
                    ScreenCapture.CaptureScreenshot($"{stem}-fecha-{i:D2}.png");
                    yield return Frames(8);
                }
                yield return Frames(20);
                Check(!chest.Open && chest.Still && Mathf.Abs(chest.Angle) < 0.1f, $"a tampa fecha rente ({chest.Angle:F1} graus)");
                rig.enabled = true;
                chest.Swing(true);
                yield return Frames(100);
                yield return Stand(0f, 5.5f, 0f);
                yield return Frames(70);
                Check(!chest.Open && Mathf.Abs(chest.Angle) < 0.1f, "o baú se fecha sozinho quando o herói vai embora");
            }

            if (Wants("cama"))
            {
                yield return Stand(-0.62f, -0.75f, -90f);
                Check(use.Current is RestSpot { House: Encampment.HeroBed }, $"a cama do herói está ao alcance ({use.Prompt})");
                PlayerInputReader.ScriptedInteractPress = true;
                yield return Frames(100);
                var talk = VillageLife.Current.Talk;
                Check(talk != null && talk.Role == Encampment.HeroTent && talk.Choices.Count > 1, "a cama oferece o descanso, de graça");
                yield return Shot("cama");
                VillageLife.Current.Leave();
                yield return Frames(20);
            }

            Hud(false);
            if (Wants("noite"))
            {
                sky.Set(21.5f, WeatherKind.Clear);
                yield return Stand(-0.9f, 5.2f, 180f);
                Eye(Of(-1.6f, 1.9f, 8.2f), Of(0f, 1.4f, 0f), 48f);
                yield return Frames(60);
                yield return Shot("noite-1");
                Eye(Of(0.1f, 1.65f, 2.2f), Of(0f, 0.85f, -2f), 74f);
                yield return Frames(20);
                yield return Shot("noite-2");
                motor.StandAt(Of(-0.4f, 0.06f, 1.3f), Encampment.Hero.Yaw + 180f);
                chest.Swing(true);
                Eye(Of(-0.35f, 1.55f, 0.55f), Of(1.2f, 0.45f, -1.6f), 50f);
                yield return Frames(100);
                yield return Shot("noite-3");
            }

            Debug.Log($"ZXTENDA: {faults} falha(s).");
            Application.Quit(faults == 0 ? 0 : 1);
        }
    }
}
