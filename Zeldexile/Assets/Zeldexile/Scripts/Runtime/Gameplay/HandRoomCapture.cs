using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxfolga": the hands beside the body in every set of the hero: standing, walking, trotting, running and coming to
    /// a stop. Saves path-(set).jpg (a row a pace: the body, and both hands from close by) and path.csv, and logs how deep each hand
    /// goes into the drawn cloth, and where. Leaves with code 1 if more than the tip of a finger is in by over 8 mm. "-zxsemfolga" beside it shows the hands as the animation leaves them;
    /// "-zxparte basico,jacaranda" does only these sets, "jaqueta" is the blue macaw coat over other trousers.
    /// </summary>
    internal static class HandRoomCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxfolga", Run);

        private const int Rate = 30;

        private static readonly (string name, float tilt, bool run, float settle, int frames)[] Paces =
            { ("parado", 0f, false, 2.6f, 156), ("anda", 0.5f, false, 1.6f, 48), ("trota", 1f, false, 1.4f, 36), ("corre", 1f, true, 1.4f, 32), ("para", 0f, false, 0f, 48) };

        private static IEnumerator Run(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zxparte");
            Time.captureFramerate = Rate;
            Pilot.ScriptedMove = Vector2.zero;
            var motor = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            var kaya = motor.GetComponentInChildren<KayaRig>();
            var presenter = motor.GetComponentInChildren<HeroPresenter>() ?? UnityEngine.Object.FindAnyObjectByType<HeroPresenter>();
            var hero = motor.Character;
            var sets = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',')
                : new[] { "velha", "basico", "vaqueiro", "frio", "corticeira", "jacaranda" }.Concat(kaya.Hero.Id == "anahi" ? new[] { "araraazul", "jaqueta" } : new string[0]).ToArray();
            var hud = UnityEngine.Object.FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield }) hero.Unequip(kind);
            var origin = motor.transform.position + Vector3.up * 160f;
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.transform.position = origin + new Vector3(0f, -0.5f, 60f);
            slab.transform.localScale = new Vector3(12f, 1f, 150f);
            Physics.SyncTransforms();
            var control = motor.GetComponent<CharacterController>();
            motor.CameraRig.enabled = false;
            var gauge = new HandGauge(kaya);
            var log = new StringBuilder("roupa;passo;quadro;fundo_e;parte_e;ar_e;fundo_d;parte_d;ar_d;abre_e;abre_d;pe\n");
            var faults = 0;
            using var lens = new FootwearCapture.Lens();
            Camera.main.cullingMask = 0;
            foreach (var set in sets)
            {
                hero.Wear(new ArmorPiece(ArmorCatalog.Find(set == "jaqueta" ? "basico" : set), ArmorSlot.Body));
                // The blue macaw jumpsuit goes on last, and takes the coat off.
                foreach (var slot in set == "araraazul" ? new[] { ArmorSlot.Hands, ArmorSlot.Feet, ArmorSlot.Body, ArmorSlot.Legs } : new[] { ArmorSlot.Legs, ArmorSlot.Hands, ArmorSlot.Feet, ArmorSlot.Body })
                {
                    var from = ArmorCatalog.Find(set == "jaqueta" ? slot == ArmorSlot.Body ? "araraazul" : "basico" : set);
                    if (ArmorCatalog.SlotsOf(from).Contains(slot)) hero.Wear(new ArmorPiece(from, slot));
                }

                control.enabled = false;
                motor.transform.SetPositionAndRotation(origin + Vector3.up * 0.06f, Quaternion.identity);
                control.enabled = true;
                yield return null;
                yield return null;
                var worn = gauge.Look();
                Debug.Log($"[folga] {set}: {worn}");
                lens.Open(9, Paces.Length, 300, 420);
                for (var row = 0; row < Paces.Length; row++)
                {
                    var (name, tilt, run, settle, frames) = Paces[row];
                    var steer = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f) * Vector3.forward;
                    Pilot.ScriptedMove = new Vector2(steer.x, steer.z) * tilt;
                    Pilot.ScriptedSprint = run;
                    for (var i = 0; i < settle * Rate; i++) yield return null;
                    var deep = new[] { 0f, 0f };
                    var share = new[] { 0f, 0f };
                    var opens = new[] { 0f, 0f };
                    var inside = false;
                    var where = new[] { "", "" };
                    var shown = 0;
                    for (var f = 0; f < frames; f++)
                    {
                        yield return new WaitForEndOfFrame();
                        if (f % 2 == 0)
                        {
                            var r = gauge.Read();
                            var (l, d) = presenter != null ? presenter.HandsCarried : (0f, 0f);
                            log.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0};{1};{2};{3:F4};{4:F3};{5:F4};{6:F4};{7:F3};{8:F4};{9:F4};{10:F4}", set, name, f, r[0].Deep, r[0].Share, r[0].Air, r[1].Deep, r[1].Share, r[1].Air, l, d));
                            for (var i = 0; i < 2; i++)
                            {
                                inside |= r[i].In;
                                if (r[i].Deep > deep[i]) (deep[i], where[i]) = (r[i].Deep, " " + r[i].Where);
                                share[i] = Mathf.Max(share[i], r[i].Share);
                                opens[i] = Mathf.Max(opens[i], i == 0 ? l : d);
                            }
                        }

                        if (shown >= 3 || f < (shown + 0.5f) * frames / 3f) continue;
                        var body = motor.transform.position + Vector3.up * 0.95f;
                        lens.Shot(0, shown * 3, row, body, 180f, 3f, 3.4f, 32f);
                        lens.Shot(0, shown * 3 + 1, row, kaya.Bones["LeftHand"].position + Vector3.down * 0.05f, 145f, 6f, 1.1f, 26f);
                        lens.Shot(0, shown * 3 + 2, row, kaya.Bones["RightHand"].position + Vector3.down * 0.05f, 215f, 6f, 1.1f, 26f);
                        shown++;
                    }

                    if (inside) faults++;
                    Debug.Log($"[folga] {set} {name}: esquerda entra {deep[0] * 1000f:F1} mm ({share[0] * 100f:F0}% da mão{where[0]}), direita {deep[1] * 1000f:F1} mm ({share[1] * 100f:F0}%{where[1]}); braço abriu {opens[0] * 1000f:F0} e {opens[1] * 1000f:F0} mm");
                }

                lens.Save(0, $"{stem}-{set}.jpg");
                System.IO.File.WriteAllText(stem + ".csv", log.ToString());
            }

            Pilot.ScriptedMove = null;
            Debug.Log($"[folga] fim, {faults} falhas");
            Application.Quit(faults == 0 ? 0 : 1);
        }
    }
}
