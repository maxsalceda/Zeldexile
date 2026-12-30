using System.Collections;
using System.Linq;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxancia": the ancient tree lets nobody climb it or stand on it. The hero runs and jumps at it from
    /// eight sides (path-sobe-0..7), is dropped on a root, high on the trunk and into a hollow between roots, seen from the
    /// side (path-raiz|tronco|vao-01..), and jumps onto a root through the view of the game (path-jogo-01..). Leaves with code 1
    /// when he climbs, stays on the wood, does not reach the soil, is hurt or cannot walk away. "-zxparte sobe,escorrega,jogo"
    /// runs only those.
    /// </summary>
    internal static class AncientTreeCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxancia", Sequence);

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
            var tree = GameObject.Find("arvore_ancia");
            if (motor == null || tree == null)
            {
                Debug.LogError("ZXANCIA: precisa do vale e da Árvore Anciã.");
                Application.Quit(1);
                yield break;
            }

            AtmosphereController.Current.Set(10f, WeatherKind.Clear);
            var foot = tree.transform.position;
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var hud = Object.FindAnyObjectByType<GameHud>();
            var faults = 0;
            Time.captureFramerate = 60;
            if (hud != null) hud.CaptureWithoutUI = true;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXANCIA {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            float SoilAt(Vector3 p)
            {
                var soil = world.WorldAt(p.x - world.Origin.x, p.z - world.Origin.z).y;
                foreach (var hit in Physics.RaycastAll(new Vector3(p.x, soil + 3f, p.z), Vector3.down, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (hit.collider.name == "arvore_ancia_solo") soil = Mathf.Max(soil, hit.point.y);
                return soil;
            }
            float Lift() => motor.Feet.y - SoilAt(motor.Feet);
            float Out() => new Vector2(motor.transform.position.x - foot.x, motor.transform.position.z - foot.z).magnitude;
            void Head(Vector3 way)
            {
                var angle = Mathf.DeltaAngle(rig.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                PlayerInputReader.ScriptedMove = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            }
            void Rest()
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
            }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return null;
            }
            // From the side of the way he slides, going down with him.
            void Watch(Vector3 way, float far)
            {
                rig.enabled = false;
                var body = motor.transform.position + Vector3.up * 0.8f;
                var eye = body + Vector3.Cross(Vector3.up, way) * far + way * (far * 0.45f) + Vector3.up * 0.7f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(body - eye));
                cam.fieldOfView = 45f;
            }
            IEnumerator Slide(string name, Vector3 from, float far)
            {
                Rest();
                var way = from - foot;
                way.y = 0f;
                way.Normalize();
                motor.StandAt(from, Quaternion.LookRotation(way).eulerAngles.y);
                motor.Character.Health.HealFully();
                var whole = motor.Character.Health.Current;
                float time = 0f, slid = 0f;
                int steady = 0, shots = 0;
                for (var i = 0; time < 12f && steady < 40; i++, time += Time.deltaTime)
                {
                    if (motor.Sliding) slid += Time.deltaTime;
                    steady = motor.Current == PlayerMotor.State.Grounded && Lift() < SlideModel.Foothold + 0.12f ? steady + 1 : 0;
                    Watch(way, far);
                    if (i % 5 == 0 && shots < 40) ScreenCapture.CaptureScreenshot($"{stem}-{name}-{++shots:D2}.png");
                    yield return null;
                }
                Check(steady >= 40, $"{name}: chega ao solo em {time - 0.67f:F1} s, escorregou {slid:F1} s (parou a {Lift():F2} m dele)");
                Check(motor.Character.Health.Current >= whole, $"{name}: não se machuca");
                for (time = 0f; time < 10f && Out() < 19.5f; time += Time.deltaTime)
                {
                    Head((motor.transform.position - foot).normalized);
                    PlayerInputReader.ScriptedSprint = true;
                    yield return null;
                }
                Rest();
                Check(Out() >= 19.5f, $"{name}: sai andando de entre as raízes");
                rig.enabled = true;
            }

            if (Wants("sobe"))
                for (var side = 0; side < 8; side++)
                {
                    var way = Quaternion.Euler(0f, side * 45f, 0f) * Vector3.forward;
                    var start = foot + way * 21.5f;
                    start.y = SoilAt(start) + 0.05f;
                    motor.StandAt(start, side * 45f + 180f);
                    motor.Character.Stamina.Refill();
                    rig.Face(side * 45f + 180f);
                    int climbed = 0, stood = 0, worst = 0;
                    var high = 0f;
                    for (var i = 0; i < 420; i++)
                    {
                        Head(-way);
                        PlayerInputReader.ScriptedSprint = i < 200;
                        if (i > 60 && i % 50 == 0) PlayerInputReader.ScriptedJump = true;
                        yield return null;
                        if (motor.Current == PlayerMotor.State.Climbing) climbed++;
                        stood = motor.Current == PlayerMotor.State.Grounded && Lift() > SlideModel.Foothold + 0.12f ? stood + 1 : 0;
                        worst = Mathf.Max(worst, stood);
                        high = Mathf.Max(high, Lift());
                    }
                    yield return Shot("sobe-" + side);
                    Rest();
                    Check(climbed == 0 && worst < 4, $"de {side * 45} graus não sobe nem fica em pé (chegou a {high:F1} m, {worst} quadros parado na madeira)");
                }

            if (Wants("escorrega"))
            {
                var solid = tree.GetComponent<MeshCollider>();
                Vector3 Top(float degrees, float r) => solid.Raycast(new Ray(foot + Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * r + Vector3.up * 16f, Vector3.down), out var hit, 30f) ? hit.point : Vector3.zero;
                Vector3 Highest(float r)
                {
                    var best = Vector3.zero;
                    for (var a = 0f; a < 360f; a += 4f) if (Top(a, r) is var top && (best == Vector3.zero || top.y > best.y)) best = top;
                    return best + Vector3.up * 0.4f;
                }
                yield return Slide("raiz", Highest(14f), 5f);
                yield return Slide("tronco", Highest(8f), 7f);
                yield return Slide("vao", tree.transform.GetChild(0).position + Vector3.up * 0.8f, 6f);
            }

            if (Wants("jogo"))
            {
                // Straight at the end of a root, up onto it with a jump and forward all the time: it brings him back.
                if (hud != null) hud.CaptureWithoutUI = false;
                var solid = tree.GetComponent<MeshCollider>();
                var spot = Vector3.zero;
                var inward = Vector3.zero;
                for (var a = 0f; a < 360f && spot == Vector3.zero; a += 3f)
                {
                    var way = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    float Rise(float r) => solid.Raycast(new Ray(foot + way * r + Vector3.up * 16f, Vector3.down), out var hit, 30f) ? hit.point.y - SoilAt(hit.point) : 0f;
                    var start = foot + way * 22.5f;
                    start.y = SoilAt(start) + 0.05f;
                    if (Rise(16.2f) < 0.6f || Rise(16.2f) > 1.1f || Rise(17.4f) < 0.25f || Rise(14.5f) < 1f || !motor.FitsAt(start)) continue;
                    spot = start;
                    inward = -way;
                }
                Check(spot != Vector3.zero, "há uma raiz baixa para pular em cima");
                motor.StandAt(spot, Quaternion.LookRotation(inward).eulerAngles.y);
                rig.Face(Quaternion.LookRotation(inward).eulerAngles.y);
                for (var i = 0; i < 60; i++) yield return null;
                var slid = 0;
                var jumped = false;
                for (var i = 0; i < 160; i++)
                {
                    if (i < 110) Head(inward); else Rest();
                    PlayerInputReader.ScriptedSprint = i < 110;
                    if (!jumped && Out() < 19f) PlayerInputReader.ScriptedJump = jumped = true;
                    if (motor.Sliding) slid++;
                    if (i % 5 == 0) ScreenCapture.CaptureScreenshot($"{stem}-jogo-{i / 5 + 1:D2}.png");
                    yield return null;
                }
                Check(slid > 8, $"câmera do jogo: pisa na raiz e escorrega ({slid} quadros)");
                Check(motor.Current == PlayerMotor.State.Grounded && Lift() < SlideModel.Foothold + 0.12f, $"câmera do jogo: termina no solo");
            }

            Rest();
            Time.captureFramerate = 0;
            Debug.Log($"ZXANCIA: {faults} falhas");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(faults == 0 ? 0 : 1);
        }
    }
}
