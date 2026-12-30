using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// Looks for images that do not hold still from one frame to the next, in the real build.
    /// "-zxshot dir/a.png -zxestavel": the foliage of the valley with the eye still, walking and turning (a-folhas.csv).
    /// "-zxshot dir/a.png -zxtremor": the hero climbs rock, cliff and bark (a-escalada.csv, one row per frame; the log sums it up).
    /// </summary>
    internal static class StabilityBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            BuildCapture.Register("-zxestavel", Foliage);
            BuildCapture.Register("-zxtremor", Climb);
        }

        private static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- foliage

        /// <summary>Counts pixels that jump and jump back (blink) and pixels that change for good at once (pop).</summary>
        private sealed class Eye
        {
            private readonly int _w = Screen.width, _h = Screen.height;
            private readonly Texture2D _shot;
            private byte[][] _last = new byte[3][];
            private int _count;
            private int[] _heat;
            /// <summary>Crowns: blinking in the upper half of the picture alone, without the grass.</summary>
            public double Blink, Change, Worst, Crowns;
            public int Frames;
            public readonly List<float> Each = new List<float>(), Tops = new List<float>();

            public Eye() => _shot = new Texture2D(_w, _h, TextureFormat.RGB24, false);

            public void Restart()
            {
                _count = Frames = 0;
                Blink = Change = Worst = Crowns = 0;
                Each.Clear();
                Tops.Clear();
                _heat = new int[_w * _h];
            }

            /// <summary>Where the blinking was: white = in every other frame.</summary>
            public void Map(string file)
            {
                var pixels = new Color32[_heat.Length];
                for (var i = 0; i < pixels.Length; i++)
                {
                    var v = (byte)Mathf.Min(255, _heat[i] * 510 / Mathf.Max(1, Frames));
                    pixels[i] = new Color32(v, v, v, 255);
                }
                _shot.SetPixels32(pixels);
                _shot.Apply();
                File.WriteAllBytes(file, _shot.EncodeToJPG(88));
            }

            public void Look(string save = null)
            {
                _shot.ReadPixels(new Rect(0, 0, _w, _h), 0, 0);
                var raw = _shot.GetRawTextureData<byte>();
                var next = _last[0] ?? new byte[_w * _h];
                for (var i = 0; i < next.Length; i++) next[i] = (byte)((raw[i * 3] * 5 + raw[i * 3 + 1] * 9 + raw[i * 3 + 2] * 2) >> 4);
                _last[0] = _last[1];
                _last[1] = _last[2];
                _last[2] = next;
                if (save != null)
                {
                    _shot.Apply();
                    File.WriteAllBytes(save, _shot.EncodeToJPG(88));
                }
                if (++_count < 3) return;
                byte[] a = _last[0], b = _last[1], c = _last[2];
                int blink = 0, change = 0, crowns = 0;
                for (var i = 0; i < b.Length; i++)
                {
                    int d0 = b[i] - a[i], d1 = c[i] - b[i];
                    if (Math.Abs(d1) > 24) change++;
                    if (d0 * d1 < 0 && Math.Min(Math.Abs(d0), Math.Abs(d1)) > 20) 
                    {
                        blink++;
                        _heat[i]++;
                        if (i > b.Length / 2) crowns++;
                    }
                }
                Frames++;
                Crowns += crowns * 2.0 / b.Length;
                Blink += blink / (double)b.Length;
                Change += change / (double)b.Length;
                Worst = Math.Max(Worst, change / (double)b.Length);
                Each.Add(change * 1000f / b.Length);
                Tops.Add(crowns * 2000f / b.Length);
            }
        }

        private static IEnumerator Foliage(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var sky = AtmosphereController.Current;
            foreach (var hud in UnityEngine.Object.FindObjectsByType<UI.GameHud>(FindObjectsSortMode.None)) hud.enabled = false;
            world.Motor.CameraRig.enabled = false;
            Time.captureFramerate = 60;
            if (World.Region.InstancedNature.Abrupt) QualitySettings.antiAliasing = 2;
            var csv = new StringBuilder("lugar;movimento;variante;pisca_por_mil;copas_por_mil;muda_por_mil;pior_quadro_por_mil\n");
            var each = new StringBuilder();
            var eye = new Eye();
            var wait = new WaitForEndOfFrame();
            var places = new[]
            {
                ("bosque", 164f, 520f, 2.2f, 15f, 3f), ("entrada", 500f, 104f, 2.4f, -12f, 4f), ("pomar", 600f, 214f, 2.2f, 50f, 3f), ("vale", 492f, 772f, 6f, 150f, 9f), ("florada", 581f, 101f, 1.6f, 39f, -7f)
            };
            var winds = new Dictionary<Material, float>();
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                if (m.HasFloat("_WindStrength")) winds[m] = m.GetFloat("_WindStrength");

            var full = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxcausas") >= 0;
            var variants = full ? new[] { "normal", "sem-vento", "sem-sombra", "relogio-parado", "sol-parado", "msaa8" } : new[] { "normal" };
            foreach (var variant in variants)
            {
                foreach (var pair in winds) pair.Key.SetFloat("_WindStrength", variant == "sem-vento" ? 0f : pair.Value);
                var shadows = QualitySettings.shadows;
                var msaa = QualitySettings.antiAliasing;
                if (variant == "sem-sombra") QualitySettings.shadows = ShadowQuality.Disable;
                if (variant == "msaa8") QualitySettings.antiAliasing = 8;
                foreach (var (place, u, v, above, yaw, pitch) in places)
                foreach (var move in new[] { "parado", "lento", "andando", "correndo" })
                {
                    sky.Set(10f, Domain.WeatherKind.Clear);
                    if (variant == "relogio-parado") sky.enabled = false;
                    var start = world.WorldAt(u, v, above);
                    var look = Quaternion.Euler(pitch, yaw, 0f);
                    var ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var lens = new Vector3(u, 0f, v);
                    eye.Restart();
                    var sun = Quaternion.identity;
                    var frames = move == "parado" ? 60 : move == "correndo" ? 240 : 120;
                    for (var i = -12; i < frames; i++)
                    {
                        var t = Mathf.Max(0, i) / 60f;
                        var spot = lens + (move == "lento" ? Vector3.Cross(Vector3.up, ahead) * (0.6f * t) : move == "andando" ? ahead * (1.6f * t) : move == "correndo" ? ahead * (7f * t) : Vector3.zero);
                        var at = world.WorldAt(Mathf.Clamp(spot.x, 2f, 998f), Mathf.Clamp(spot.z, 2f, 998f), above);
                        // Same time of the frame as the game's camera: after Update.
                        cam.transform.SetPositionAndRotation(at, look);
                        if (variant == "sol-parado" && i > -11) sky.Sun.transform.rotation = sun;
                        else sun = sky.Sun.transform.rotation;
                        yield return wait;
                        if (i >= 0) eye.Look(variant == "normal" && (i % 15 < 2 || place == "pomar" && move == "correndo") ? $"{stem}-{place}-{move}-{i:000}.jpg" : null);
                        yield return null;
                    }
                    csv.AppendLine($"{place};{move};{variant};{F((float)(eye.Blink / eye.Frames * 1000))};{F((float)(eye.Crowns / eye.Frames * 1000))};{F((float)(eye.Change / eye.Frames * 1000))};{F((float)eye.Worst * 1000f)}");
                    sky.enabled = true;
                    each.AppendLine($"{place};{move};{variant};muda;" + string.Join(";", eye.Each.ConvertAll(F)));
                    each.AppendLine($"{place};{move};{variant};copas;" + string.Join(";", eye.Tops.ConvertAll(F)));
                    eye.Map($"{stem}-{place}-{move}-{variant}-mapa.jpg");
                }
                QualitySettings.shadows = shadows;
                QualitySettings.antiAliasing = msaa;
            }
            File.WriteAllText(stem + "-folhas.csv", csv.ToString());
            File.WriteAllText(stem + "-quadros.csv", each.ToString());
            Debug.Log("ZXESTAVEL\n" + csv);
            Application.Quit(0);
        }

        // ---------------------------------------------------------------- climbing

        private sealed class Trace
        {
            public string Name;
            public Func<Vector3> At;
            private Vector3 _a, _b;
            private int _n;
            public float Worst;
            public int Back, Jumps;

            /// <summary>How far it went and came back within two frames: what the eye sees as a double image.</summary>
            public float Sample(float jump)
            {
                var p = At();
                var ghost = 0f;
                if (_n >= 2)
                {
                    Vector3 d0 = _b - _a, d1 = p - _b;
                    if (Vector3.Dot(d0, d1) < 0f) ghost = Mathf.Min(d0.magnitude, d1.magnitude);
                    if (ghost > 0.012f) Back++;
                    if (d1.magnitude > jump) Jumps++;
                    Worst = Mathf.Max(Worst, ghost);
                }
                _a = _b;
                _b = p;
                _n++;
                return ghost;
            }

            public void Restart()
            {
                _n = Back = Jumps = 0;
                Worst = 0f;
            }
        }

        private static IEnumerator Climb(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(3f);
            var world = RegionWorld.Current;
            var motor = world.Motor;
            var rig = motor.GetComponent<CharacterAnimator>().Rig;
            var body = motor.GetComponent<CharacterController>();
            var cam = Camera.main;
            foreach (var hud in UnityEngine.Object.FindObjectsByType<UI.GameHud>(FindObjectsSortMode.None)) hud.enabled = false;
            AtmosphereController.Current.Set(10f, Domain.WeatherKind.Clear);
            const int rate = 120;
            Time.captureFramerate = rate;
            var only = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxparede");
            var filter = only >= 0 ? int.Parse(Environment.GetCommandLineArgs()[only + 1]) : -1;

            // Walls of every sort: something steep in front of a clear stretch of ground, spread over the region.
            var walls = new List<(string name, Vector3 feet, Vector3 into)>();
            var kinds = new Dictionary<string, int>();
            var rng = new System.Random(7);
            var poi = Array.Find(world.Data.pois, p => p.kind == "arvore_ancia");
            for (var k = 0; k < 60000 && walls.Count < 44; k++)
            {
                var a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var tree = poi != null && k < 400;
                var near = 7f + (float)rng.NextDouble() * 14f;
                var u = tree ? poi.u + Mathf.Cos(a) * near : 20f + (float)rng.NextDouble() * 960f;
                var v = tree ? poi.v + Mathf.Sin(a) * near : 20f + (float)rng.NextDouble() * 960f;
                var dir = tree ? new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a)) : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var feet = world.WorldAt(u, v, 0.1f);
                if (World.WaterVolume.At(feet + Vector3.up) != null) continue;
                if (!Physics.Raycast(feet + Vector3.up * 1.1f, dir, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.normal.y) > 0.5f || Vector3.Dot(hit.normal, -dir) < 0.75f || hit.distance < 0.8f) continue;
                if (!Physics.Raycast(feet + Vector3.up * 2.6f, dir, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.6f, feet + Vector3.up * 1.5f, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                var kind = hit.collider.name.Split(' ', '_', '(')[0];
                kinds.TryGetValue(kind, out var already);
                if (already >= 9) continue;
                kinds[kind] = already + 1;
                walls.Add((hit.collider.name, feet, dir));
            }

            var traces = new List<Trace>
            {
                new Trace { Name = "corpo", At = () => motor.transform.position },
                new Trace { Name = "giro", At = () => motor.transform.forward * 0.4f },
                new Trace { Name = "quadril", At = () => rig.Hips.position },
                new Trace { Name = "cabeca", At = () => rig.Head.position },
                new Trace { Name = "mao_e", At = () => rig.WristL.position },
                new Trace { Name = "mao_d", At = () => rig.WristR.position },
                new Trace { Name = "pe_e", At = () => rig.ToesL.position },
                new Trace { Name = "pe_d", At = () => rig.ToesR.position },
                new Trace { Name = "cotovelo_e", At = () => rig.ElbowL.position },
                new Trace { Name = "cotovelo_d", At = () => rig.ElbowR.position },
                new Trace { Name = "joelho_e", At = () => rig.KneeL.position },
                new Trace { Name = "joelho_d", At = () => rig.KneeR.position },
                new Trace { Name = "camera", At = () => cam.transform.position },
            };
            var csv = new StringBuilder("parede;nome;quadro;acao;estado;x;y;z;nx;ny;nz");
            foreach (var t in traces) csv.Append(';').Append(t.Name);
            csv.AppendLine();
            var sum = new StringBuilder("parede;nome;quadros_escalando;trocas_de_estado");
            foreach (var t in traces) sum.Append(';').Append(t.Name).Append("_vaivem;").Append(t.Name).Append("_pior;").Append(t.Name).Append("_saltos");
            sum.AppendLine();
            var wait = new WaitForEndOfFrame();
            for (var w = 0; w < walls.Count; w++)
            {
                if (filter >= 0 && w != filter) continue;
                var (name, feet, into) = walls[w];
                motor.Respawn(); // Never carry half a pull-up from the wall before.
                body.enabled = false;
                motor.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(into));
                body.enabled = true;
                motor.Character.Stamina.Restore(99999f);
                PlayerInputReader.ScriptedMove = Vector2.zero;
                for (var i = 0; i < 20; i++) yield return null;
                foreach (var t in traces) t.Restart();
                var climbing = 0;
                var swaps = 0;
                var state = motor.Current;
                for (var i = 0; i < rate * 9; i++)
                {
                    var on = motor.Current == PlayerMotor.State.Climbing;
                    var s = climbing / (float)rate;
                    var act = !on ? "chegar" : s < 2f ? "subir" : s < 3.2f ? "direita" : s < 4f ? "parar" : s < 5.2f ? "esquerda" : s < 6f ? "descer" : "diagonal";
                    if (on) climbing++;
                    else if (climbing > 0 && motor.IsGrounded) break;
                    var yaw = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f) * into;
                    PlayerInputReader.ScriptedMove = act == "chegar" ? new Vector2(yaw.x, yaw.z) : act == "subir" ? Vector2.up : act == "direita" ? Vector2.right
                        : act == "parar" ? Vector2.zero : act == "esquerda" ? Vector2.left : act == "descer" ? Vector2.down : new Vector2(0.7f, 0.7f);
                    motor.Character.Stamina.Restore(99999f);
                    yield return wait;
                    if (motor.Current != state)
                    {
                        state = motor.Current;
                        swaps++;
                    }
                    if (climbing > 30)
                    {
                        var p = motor.transform.position;
                        var n = motor.WallNormal;
                        csv.Append($"{w};{name};{i};{act};{motor.Current};{F(p.x)};{F(p.y)};{F(p.z)};{F(n.x)};{F(n.y)};{F(n.z)}");
                        foreach (var t in traces) csv.Append(';').Append(F(t.Sample(0.12f)));
                        csv.AppendLine();
                        if (filter >= 0) ScreenCapture.CaptureScreenshot($"{stem}-{i:0000}.png");
                    }
                    yield return null;
                }
                sum.Append($"{w};{name};{climbing};{swaps}");
                foreach (var t in traces) sum.Append($";{t.Back};{F(t.Worst)};{t.Jumps}");
                sum.AppendLine();
            }
            PlayerInputReader.ScriptedMove = null;
            File.WriteAllText(stem + "-escalada.csv", csv.ToString());
            File.WriteAllText(stem + "-resumo.csv", sum.ToString());
            Debug.Log("ZXTREMOR " + walls.Count);
            Application.Quit(0);
        }
    }
}
