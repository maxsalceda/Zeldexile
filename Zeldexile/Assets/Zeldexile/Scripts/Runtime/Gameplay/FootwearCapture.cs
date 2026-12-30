using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxcalcado": every shoe of the hero on a level slab, a ramp and steps above the valley. Standing for the whole
    /// loop, walking, trotting, running, crouched, setting off and stopping, and changing shoes on the spot. Saves path-(shoe)-parado.jpg
    /// (five views), -pes.jpg (the feet), -passos.jpg (the feet at each pace), -rampa.jpg and -muda.jpg, path-sai-(way).jpg and path-para.jpg, writes path.csv
    /// (gap under the heel and under the front of each sole, every frame) and leaves with code 1 if a standing sole is off the ground or in it.
    /// "-zxparte araraazul,velha" does only these shoes; "descalco" is the bare foot, "gestos" the setting off and stopping.
    /// </summary>
    internal static class FootwearCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxcalcado", Run);

        private const int Rate = 30;
        /// <summary>How far a standing sole may be from the ground, metres.</summary>
        private const float Fair = 0.006f;

        private static readonly string[] All = { "descalco", "velha", "basico", "vaqueiro", "frio", "corticeira", "jacaranda", "araraazul", "gestos" };

        private static IEnumerator Run(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zxparte");
            var parts = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : All;
            Time.captureFramerate = Rate;
            Pilot.ScriptedMove = Vector2.zero;
            var motor = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            var rig = motor.GetComponentInChildren<CharacterRig>();
            var kaya = rig.GetComponent<KayaRig>();
            var hero = motor.Character;
            var hud = UnityEngine.Object.FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield }) hero.Unequip(kind);

            // The track: level, a ramp of 14 degrees to its right, and steps of 16 cm to its left.
            var origin = motor.transform.position + Vector3.up * 160f;
            GameObject Block(Vector3 centre, Vector3 size, Quaternion turn)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.transform.SetPositionAndRotation(origin + centre, turn);
                block.transform.localScale = size;
                return block;
            }

            Block(new Vector3(0f, -0.5f, 40f), new Vector3(10f, 1f, 110f), Quaternion.identity);
            var ramp = Quaternion.Euler(-14f, 0f, 0f);
            Block(new Vector3(12f, 0f, 0f) - ramp * Vector3.up * 0.5f, new Vector3(8f, 1f, 24f), ramp);
            for (var i = 0; i < 6; i++) Block(new Vector3(-12f, i * 0.16f - 0.5f, i * 0.45f), new Vector3(6f, 1f, 0.45f), Quaternion.identity);
            Physics.SyncTransforms();
            var control = motor.GetComponent<CharacterController>();
            if (motor.CameraRig != null) motor.CameraRig.enabled = false;

            void Put(Vector3 place, float heading)
            {
                control.enabled = false;
                motor.transform.SetPositionAndRotation(origin + place + Vector3.up * 0.06f, Quaternion.Euler(0f, heading, 0f));
                control.enabled = true;
            }

            void Go(float heading, float tilt, bool run = false)
            {
                var steer = Quaternion.Euler(0f, heading - (motor.CameraRig != null ? motor.CameraRig.Yaw : 0f), 0f) * Vector3.forward;
                Pilot.ScriptedMove = new Vector2(steer.x, steer.z) * tilt;
                Pilot.ScriptedSprint = run;
            }

            IEnumerator Wait(float seconds)
            {
                for (var i = 0; i < seconds * Rate; i++) yield return null;
            }

            var keyboard = InputSystem.AddDevice<Keyboard>();
            IEnumerator Crouch()
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }

            var gauge = new SoleGauge(kaya);
            var log = new StringBuilder("calcado;parte;quadro;calcanhar_e;frente_e;calcanhar_d;frente_d;escorrega_e;escorrega_d;velocidade;camada;tombo_e;tombo_d;torn_ex;torn_ez;torn_dx;torn_dz;bola_ex;bola_ez;bola_dx;bola_dz\n");
            var faults = new List<string>();
            string shoe = null;
            using var lens = new Lens();
            // Only the sheets are drawn: the game's own view would cost most of the time.
            var view = Camera.main;
            view.cullingMask = 0;

            // Measures some frames; "still" soles have to touch with both ends.
            IEnumerator Measure(string part, int frames, bool still, Action<int> seen = null)
            {
                gauge.Forget();
                var own = new[] { 9f, -9f, 9f, -9f, 9f, -9f, 9f, -9f };
                float hh = 0f, hl = 0f, fh = 0f, fl = 0f, slip = 0f, deep = 0f, afloat = 0f, longest = 0f;
                float[] run = new float[2];
                (hh, hl, fh, fl) = (-9f, 9f, -9f, 9f);
                for (var f = 0; f < frames; f++)
                {
                    yield return new WaitForEndOfFrame();
                    var r = gauge.Read();
                    var v = motor.LocomotionVelocity;
                    v.y = 0f;
                    log.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0};{1};{2};{3:F4};{4:F4};{5:F4};{6:F4};{7:F4};{8:F4};{9:F2};{10:F2};{11:F1};{12:F1};{13:F4};{14:F4};{15:F4};{16:F4};{17:F4};{18:F4};{19:F4};{20:F4}", shoe, part, f,
                        r[0].Heel, r[0].Front, r[1].Heel, r[1].Front, r[0].Slip, r[1].Slip, v.magnitude, rig.Direct.Weight, r[0].Roll, r[1].Roll,
                        r[0].Ankle.x, r[0].Ankle.z, r[1].Ankle.x, r[1].Ankle.z, r[0].Ball.x, r[0].Ball.z, r[1].Ball.x, r[1].Ball.z));
                    for (var i = 0; i < 2; i++)
                    {
                        (hh, hl) = (Mathf.Max(hh, r[i].Heel), Mathf.Min(hl, r[i].Heel));
                        (fh, fl) = (Mathf.Max(fh, r[i].Front), Mathf.Min(fl, r[i].Front));
                        own[i * 4] = Mathf.Min(own[i * 4], r[i].Heel);
                        own[i * 4 + 1] = Mathf.Max(own[i * 4 + 1], r[i].Heel);
                        own[i * 4 + 2] = Mathf.Min(own[i * 4 + 2], r[i].Front);
                        own[i * 4 + 3] = Mathf.Max(own[i * 4 + 3], r[i].Front);
                        run[i] = r[i].Slip > 0f ? run[i] + r[i].Slip : 0f;
                        longest = Mathf.Max(longest, run[i]);
                        slip = Mathf.Max(slip, r[i].Slip);
                    }

                    deep = Mathf.Min(deep, Mathf.Min(r[0].Lowest, r[1].Lowest));
                    afloat = Mathf.Max(afloat, Mathf.Min(r[0].Lowest, r[1].Lowest));
                    seen?.Invoke(f);
                }

                var line = still
                    ? $"mm do chão: esquerdo salto {own[0] * 1000f:F1} a {own[1] * 1000f:F1}, frente {own[2] * 1000f:F1} a {own[3] * 1000f:F1}; direito salto {own[4] * 1000f:F1} a {own[5] * 1000f:F1}, frente {own[6] * 1000f:F1} a {own[7] * 1000f:F1}; escorregou {longest * 1000f:F1} mm"
                    : $"entra no máximo {-deep * 1000f:F1} mm, o pé mais baixo sobe até {afloat * 1000f:F1} mm, escorrega até {longest * 1000f:F0} mm num apoio";
                Debug.Log($"[calcado] {shoe} {part}: {line}");
                if (still && part == "parado" && (hl < -Fair || fl < -Fair || hh > Fair || fh > Fair)) faults.Add(shoe + " " + part);
            }

            Vector3 Feet() => (kaya.Bones["LeftToeBase"].position + kaya.Bones["RightToeBase"].position) * 0.5f + Vector3.up * 0.05f;
            Vector3 Body() => motor.transform.position + Vector3.up * 0.86f;

            // The presenter puts on what is equipped; the bare foot comes out of it afterwards.
            IEnumerator Dress(string id)
            {
                var bare = id == "descalco";
                hero.Wear(new ArmorPiece(ArmorCatalog.Find(bare ? "velha" : id), ArmorSlot.Feet));
                yield return null;
                if (bare && kaya.OnFeet != null) kaya.Wear(kaya.OnFeet, false);
            }

            foreach (var part in parts.Where(p => p != "gestos"))
            {
                Put(Vector3.zero, 0f);
                Go(0f, 0f);
                yield return Dress(part);
                shoe = part;
                yield return Wait(3f);
                var worn = gauge.Look();
                gauge.Level();
                Debug.Log($"[calcado] {part}: malha {worn}, sola {kaya.Sole * 1000f:F1} mm, salto {kaya.Heel:F1} graus, no parado próprio: {rig.Direct.AtRest}");

                lens.Open(5, 2, 480, 760);
                lens.Then(4, 2, 640, 420);
                yield return Measure("parado", 153, true, f =>
                {
                    var row = f == 10 ? 0 : f == 80 ? 1 : -1;
                    if (row < 0) return;
                    var turns = new[] { 180f, 135f, 90f, 0f, -90f };
                    for (var i = 0; i < 5; i++) lens.Shot(0, i, row, Body(), turns[i] + motor.transform.eulerAngles.y, 3f, 3.3f, 36f);
                    turns = new[] { 131f, 41f, -49f, -139f };
                    for (var i = 0; i < 4; i++) lens.Shot(1, i, row, Feet(), turns[i] + motor.transform.eulerAngles.y, 6f, 1.35f, 26f);
                });
                lens.Save(0, $"{stem}-{part}-parado.jpg");
                lens.Save(1, $"{stem}-{part}-pes.jpg");

                lens.Open(8, 5, 320, 300);
                var line = 0;
                foreach (var (name, tilt, run, crouch) in new[] { ("anda", 0.5f, false, false), ("trota", 1f, false, false), ("corre", 1f, true, false), ("agachada", 1f, false, true), ("agachada-parada", 0f, false, true) })
                {
                    Put(Vector3.zero, 0f);
                    yield return Wait(0.4f);
                    if (crouch != motor.Crouching) yield return Crouch();
                    yield return Wait(0.3f);
                    Go(0f, tilt, run);
                    yield return Wait(1.7f);
                    var row = line++;
                    yield return Measure(name, 48, false, f =>
                    {
                        if (f % 4 == 0 && f < 32) lens.Shot(0, f / 4, row, motor.transform.position + Vector3.up * 0.28f, 90f, 2f, 2.3f, 26f);
                    });
                }

                if (motor.Crouching) yield return Crouch();
                Go(0f, 0f);
                lens.Save(0, $"{stem}-{part}-passos.jpg");

                lens.Open(3, 5, 560, 380);
                line = 0;
                foreach (var (name, place, heading) in new[] { ("rampa-sobe", new Vector3(12f, 0f, 0f), 0f), ("rampa-desce", new Vector3(12f, 0f, 0f), 180f), ("rampa-lado", new Vector3(12f, 0f, 0f), 90f),
                             ("degrau", new Vector3(-12f, 0.32f, 0.93f), 0f), ("degrau-lado", new Vector3(-12f, 0.32f, 0.95f), 90f) })
                {
                    Put(place, heading);
                    yield return Wait(2.6f);
                    var row = line++;
                    yield return Measure(name, 20, true, f =>
                    {
                        if (f != 5) return;
                        var turns = new[] { 131f, 41f, -90f };
                        for (var i = 0; i < 3; i++) lens.Shot(0, i, row, Feet(), turns[i] + heading, 8f, 1.6f, 26f);
                    });
                }

                lens.Save(0, $"{stem}-{part}-rampa.jpg");

                // Changing shoes where she stands: from this one to a flat sandal (or to the high boots) and back.
                Put(Vector3.zero, 0f);
                yield return Wait(2.4f);
                foreach (var other in new[] { part == "velha" ? "araraazul" : "velha", part })
                {
                    yield return Dress(other);
                    shoe = part + ">" + other;
                    gauge.Look();
                    yield return Measure("troca", 6, true);
                    yield return Wait(0.5f);
                }
                System.IO.File.WriteAllText(stem + ".csv", log.ToString());
            }

            if (parts.Contains("gestos"))
            {
                yield return Dress(parts.Contains("velha") || parts.Length > 3 ? "araraazul" : parts[0] == "gestos" ? "araraazul" : parts[0]);
                yield return null;
                gauge.Look();
                shoe = "gestos";
                foreach (var (name, heading, tilt, run) in new[] { ("frente", 0f, 0.5f, false), ("direita", 90f, 0.5f, false), ("tras", 180f, 0.5f, false), ("esquerda", -90f, 0.5f, false), ("trota", 0f, 1f, false), ("corre", 0f, 1f, true), ("trota-tras", 180f, 1f, false) })
                {
                    Go(0f, 0f);
                    Put(new Vector3(0f, 0f, 40f), 0f);
                    yield return Wait(3f);
                    lens.Open(12, 2, 260, 420);
                    var from = motor.transform.position;
                    Go(heading, tilt, run);
                    var moved = -1;
                    yield return Measure("sai-" + name, 24, false, f =>
                    {
                        if (moved < 0 && (motor.transform.position - from).magnitude > 0.02f) moved = f;
                        if (f % 2 != 0) return;
                        lens.Shot(0, f / 2, 0, Body(), 90f, 3f, 3.6f, 36f);
                        lens.Shot(0, f / 2, 1, Body(), 160f, 3f, 3.6f, 36f);
                    });
                    Debug.Log($"[calcado] sai-{name}: andou 2 cm no quadro {moved} de {Rate} por segundo");
                    lens.Save(0, $"{stem}-sai-{name}.jpg");
                    if (name is not ("frente" or "corre" or "trota")) continue;
                    yield return Wait(1f);
                    Go(0f, 0f);
                    lens.Open(16, 2, 260, 420);
                    yield return Measure("para-" + name, 64, false, f =>
                    {
                        if (f % 4 != 0) return;
                        lens.Shot(0, f / 4, 0, Body(), 90f, 3f, 3.6f, 36f);
                        lens.Shot(0, f / 4, 1, Body(), 160f, 3f, 3.6f, 36f);
                    });
                    lens.Save(0, $"{stem}-para-{name}.jpg");
                }
            }

            Pilot.ScriptedMove = null;
            System.IO.File.WriteAllText(stem + ".csv", log.ToString());
            foreach (var fault in faults) Debug.LogError("[calcado] a sola não assenta: " + fault);
            Debug.Log($"[calcado] fim, {faults.Count} falhas");
            Application.Quit(faults.Count == 0 ? 0 : 1);
        }

        /// <summary>A camera of the capture's own and up to two contact sheets.</summary>
        internal sealed class Lens : IDisposable
        {
            private readonly Camera _camera;
            private readonly List<(Texture2D sheet, RenderTexture target, int rows)> _open = new List<(Texture2D, RenderTexture, int)>();

            internal Lens()
            {
                _camera = UnityEngine.Object.Instantiate(Camera.main.gameObject).GetComponent<Camera>();
                _camera.name = "Câmera dos calçados";
                foreach (var behaviour in _camera.GetComponents<MonoBehaviour>())
                    if (behaviour.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(behaviour);
                foreach (var listener in _camera.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(listener);
                _camera.enabled = false;
                _camera.nearClipPlane = 0.05f;
                _camera.rect = new Rect(0f, 0f, 1f, 1f);
            }

            internal void Open(int columns, int rows, int width, int height)
            {
                foreach (var (sheet, target, _) in _open)
                {
                    UnityEngine.Object.Destroy(sheet);
                    target.Release();
                }

                _open.Clear();
                Then(columns, rows, width, height);
            }

            internal void Then(int columns, int rows, int width, int height) =>
                _open.Add((new Texture2D(columns * width, rows * height, TextureFormat.RGB24, false), new RenderTexture(width, height, 24), rows));

            internal void Shot(int which, int column, int row, Vector3 focus, float yaw, float pitch, float distance, float field)
            {
                var (sheet, target, rows) = _open[which];
                var active = RenderTexture.active;
                var rotation = Quaternion.Euler(pitch, yaw, 0f);
                _camera.fieldOfView = field;
                _camera.targetTexture = target;
                _camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
                if (RegionWorld.Current != null) RegionWorld.Current.RenderFor(_camera);
                else _camera.Render();
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, target.width, target.height), column * target.width, (rows - 1 - row) * target.height);
                RenderTexture.active = active;
                _camera.targetTexture = null;
            }

            internal void Save(int which, string file) => System.IO.File.WriteAllBytes(file, _open[which].sheet.EncodeToJPG(90));

            public void Dispose()
            {
                if (_camera != null) UnityEngine.Object.Destroy(_camera.gameObject);
            }
        }
    }
}
