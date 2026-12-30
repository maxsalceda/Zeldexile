using System.Collections;
using System.Linq;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxcortina": the curtain of the great tent hanging still (path-parada-fora|dentro|perto), the hero walking
    /// in and running out seen from the side (path-entra-01.., path-corre-01..), from inside (path-dentro-01..) and through the
    /// view of the game, in and out (path-jogo-01.., path-sai-01..), and at night (path-noite-01..). Leaves with code 1 when the
    /// cloth does not move, goes through him, hides him from the view, does not settle or does not close. "-zxparte
    /// parada,entra,corre,dentro,jogo,noite" runs only those.
    /// </summary>
    internal static class CurtainCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxcortina", Sequence);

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
            if (motor == null || DoorCurtain.All.Count == 0)
            {
                Debug.LogError("ZXCORTINA: precisa do vale e da tenda da Matinta.");
                Application.Quit(1);
                yield break;
            }

            var sky = AtmosphereController.Current;
            sky.Set(10f, WeatherKind.Clear);
            var curtain = DoorCurtain.All[0];
            var door = curtain.transform;
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var body = motor.GetComponentInChildren<CharacterRig>();
            var faults = 0;
            Time.captureFramerate = 60;
            var hud = Object.FindAnyObjectByType<GameHud>();
            if (hud != null) hud.CaptureWithoutUI = true;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXCORTINA {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return null;
                yield return null;
            }
            Vector3 Of(float x, float y, float z) => door.TransformPoint(new Vector3(x, y, z));
            void Eye(Vector3 from, Vector3 to, float fov)
            {
                rig.enabled = false;
                curtain.Courteous = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.fieldOfView = fov;
            }
            IEnumerator Stand(float x, float z, bool inwards)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
                var spot = Of(x, 0f, z);
                spot.y = (z > 0f ? world.Origin.y + world.Field.Height(spot.x - world.Origin.x, spot.z - world.Origin.z) : door.position.y) + 0.06f;
                var yaw = Quaternion.LookRotation(inwards ? -door.forward : door.forward).eulerAngles.y;
                motor.StandAt(spot, yaw);
                curtain.Courteous = true;
                rig.enabled = true;
                rig.Face(yaw);
                yield return Frames(70);
            }

            float bulge = 0f, high = 0f, sunk = 0f, dear = 0f, sum = 0f, shut = 0f, wide = 0f;
            int counted = 0, hidden = 0;
            void Reset() { bulge = high = sunk = dear = sum = wide = 0f; counted = hidden = 0; shut = curtain.Gap(1.1f); }
            void Watch(bool view)
            {
                foreach (var cloth in new[] { curtain.Left, curtain.Right })
                    for (var k = 0; k < HungCloth.Count; k++)
                    {
                        bulge = Mathf.Max(bulge, Mathf.Abs(cloth.At[k].z));
                        if (k >= HungCloth.Wide * HungCloth.Rows) high = Mathf.Max(high, cloth.At[k].y);
                    }
                var near = curtain.Near(body.Hips.position, body.Neck.position);
                sunk = Mathf.Max(sunk, 0.165f - near);
                wide = Mathf.Max(wide, curtain.Gap(1.1f));
                dear = Mathf.Max(dear, curtain.Cost);
                sum += curtain.Cost;
                counted++;
                if (!view) return;
                Vector3 eye = cam.transform.position, chest = motor.transform.position + Vector3.up * 1.2f;
                float a = door.InverseTransformPoint(eye).z, b = door.InverseTransformPoint(chest).z;
                if (a * b < 0f && Mathf.Abs(b) > 0.40f && curtain.Near(eye, chest) < 0.10f) hidden++;
            }
            // One picture every "gap" frames, watching every one of them.
            IEnumerator Film(string name, int shots, int gap, bool view)
            {
                for (var i = 1; i <= shots; i++)
                {
                    ScreenCapture.CaptureScreenshot($"{stem}-{name}-{i:D2}.png");
                    for (var g = 0; g < gap; g++)
                    {
                        yield return null;
                        Watch(view);
                    }
                }
            }
            void Judge(string what, bool view, float deep = 0.04f)
            {
                Debug.Log($"ZXCORTINA {what}: empurrou {bulge:F2} m, a barra subiu a {high:F2} m, afundou no corpo {sunk * 100f:F1} cm, abriu {wide:F2} m, custo {sum / Mathf.Max(1, counted):F2} ms (pior {dear:F2}), escondido {hidden} quadros, som {curtain.Heard}");
                Check(bulge > 0.25f, $"{what}: o pano se mexe com o herói ({bulge:F2} m)");
                Check(high < 1.45f, $"{what}: o pano não voa por cima do varão ({high:F2} m)");
                Check(sunk < deep, $"{what}: o pano não atravessa o corpo ({sunk * 100f:F1} cm)");
                Check(wide > 0.42f, $"{what}: as cortinas se abrem ({wide:F2} m)");
                Check(sum / Mathf.Max(1, counted) < 2f, $"{what}: custa pouco ({sum / Mathf.Max(1, counted):F2} ms)");
                if (view) Check(hidden < 8, $"{what}: o herói não some atrás do pano ({hidden} quadros)");
            }
            IEnumerator Settle(string what)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
                // Seen from outside it would wait for the view.
                curtain.Courteous = false;
                var time = 0f;
                while (time < 14f && (curtain.Gap(1.1f) > shut + 0.05f || Mathf.Max(curtain.Left.Pace, curtain.Right.Pace) > 0.22f))
                {
                    time += Time.deltaTime;
                    yield return null;
                }
                Check(time < 12f, $"{what}: fecha e assenta em {time:F1} s (vão {curtain.Gap(1.1f):F2} m, era {shut:F2} m)");
            }
            void Go(float pace, bool run = false)
            {
                PlayerInputReader.ScriptedMove = new Vector2(0f, pace);
                PlayerInputReader.ScriptedSprint = run;
            }

            if (Wants("parada"))
            {
                yield return Stand(1.2f, 7f, true);
                Reset();
                Eye(Of(0.5f, 1.55f, 4.4f), Of(0f, 1.18f, 0f), 38f);
                yield return Frames(30);
                yield return Shot("parada-fora");
                Eye(Of(0.75f, 1.45f, 1.75f), Of(0.25f, 1.10f, 0f), 46f);
                yield return Frames(10);
                yield return Shot("parada-perto");
                Eye(Of(-0.7f, 1.5f, -2.0f), Of(0.05f, 1.15f, 0f), 58f);
                yield return Frames(10);
                yield return Shot("parada-dentro");
                Eye(Of(0.35f, 1.75f, -1.05f), Of(0.25f, 1.80f, 0f), 46f);
                yield return Frames(10);
                yield return Shot("parada-varao");
            }

            if (Wants("entra"))
            {
                yield return Stand(0.05f, 1.25f, true);
                Reset();
                Eye(Of(-2.7f, 1.75f, 3.1f), Of(0f, 1.05f, 0.1f), 42f);
                Go(0.55f);
                yield return Film("entra", 32, 5, false);
                Go(0f);
                yield return Film("volta", 14, 9, false);
                Judge("entrar andando", false);
                yield return Settle("entrar andando");
            }

            if (Wants("dentro"))
            {
                yield return Stand(0.05f, 1.25f, true);
                Reset();
                Eye(Of(-1.75f, 1.62f, -2.0f), Of(0.1f, 1.05f, 0f), 56f);
                Go(0.55f);
                yield return Film("dentro", 32, 5, false);
                Judge("visto de dentro", false);
                yield return Settle("visto de dentro");
            }

            if (Wants("corre"))
            {
                yield return Stand(0.1f, -1.75f, false);
                Reset();
                Eye(Of(2.9f, 1.75f, 3.0f), Of(0f, 1.05f, 0.2f), 46f);
                Go(1f, true);
                yield return Film("corre", 22, 3, false);
                Go(0f);
                yield return Film("corre-volta", 12, 9, false);
                Judge("sair correndo", false, 0.09f);
                yield return Settle("sair correndo");
            }

            if (Wants("jogo"))
            {
                yield return Stand(0.0f, 3.2f, true);
                Reset();
                Go(0.75f);
                yield return Film("jogo", 30, 6, true);
                Go(0f);
                yield return Frames(60);
                Judge("câmera do jogo, entrar", true);
                yield return Settle("câmera do jogo, entrar");
                yield return Stand(0.05f, -1.75f, false);
                Reset();
                Go(0.75f);
                yield return Film("sai", 24, 6, true);
                Judge("câmera do jogo, sair", true);
                yield return Settle("câmera do jogo, sair");
            }

            if (Wants("noite"))
            {
                sky.Set(21.5f, WeatherKind.Clear);
                yield return Stand(0.05f, 1.25f, true);
                Reset();
                Eye(Of(-1.6f, 1.7f, 4.2f), Of(0f, 1.05f, 0f), 42f);
                yield return Frames(60);
                Go(0.55f);
                yield return Film("noite", 16, 8, false);
                Go(0f);
                Judge("noite", false);
            }

            Debug.Log(faults == 0 ? "ZXCORTINA: tudo certo" : $"ZXCORTINA: {faults} falha(s)");
            Time.captureFramerate = 0;
            PlayerInputReader.ScriptedMove = null;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(faults == 0 ? 0 : 1);
        }
    }
}
