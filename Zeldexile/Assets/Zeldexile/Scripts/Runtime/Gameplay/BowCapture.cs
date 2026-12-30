using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World.Atmosphere;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot arco.png -zxarco": the bow that takes shape in the hand and goes back into light, frame by frame at 60 a second, with
    /// a virtual pad: arco-lado, -frente (a camera of the capture), -jogo (the game's own, from behind), -anda, -corre and -agacha,
    /// each -surge-00.. and -some-00..; arco-corte-(name)-N, every interruption; arco-luz-(hour)-1..3 and the cost on the log. In
    /// every frame of it there is at most one bow, in the left hand, and none on the back; exits with code 1 otherwise, if it takes
    /// longer than it did to be ready to shoot, or if anything of it is left behind. "-zxparte surge,cortes,luz,custo".
    /// </summary>
    internal static class BowCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxarco", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zxparte");
            var parts = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : null;
            bool Wants(string part) => parts == null || Array.IndexOf(parts, part) >= 0;
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var world = RegionWorld.Current;
            var hero = world != null ? world.Motor : null;
            var cam = Camera.main;
            var presenter = hero != null ? hero.GetComponent<HeroPresenter>() : null;
            var bow = presenter != null ? presenter.Bow : null;
            if (bow == null || cam == null || hero.CameraRig == null)
            {
                Debug.LogError("Arco: faltam o vale, o herói, o arco ou a câmera.");
                Application.Quit(1);
                yield break;
            }

            var player = world.Player;
            var combat = hero.GetComponent<PlayerCombat>();
            var rig = presenter.Rig;
            var hud = UnityEngine.Object.FindAnyObjectByType<GameHud>();
            var sky = AtmosphereController.Current;
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            var mine = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 2));
            player.GiveWeapon(mine, true, true);
            var pad = InputSystem.AddDevice<Gamepad>();
            var held = new GamepadState();
            var end = new WaitForEndOfFrame();
            var shape = bow.GetComponent<MeshRenderer>();
            int failures = 0, frames = 0, idle = 0, called = 0, slowest = 0;
            var worst = 0f;
            var ready = false;
            var told = new HashSet<string>();
            Time.captureFramerate = 60;

            void Check(bool ok, string what)
            {
                Debug.Log((ok ? "Arco: " : "ERRO: arco: ") + what);
                if (!ok) failures++;
            }

            // What must hold in every frame, whatever he is doing.
            void Watch(string doing)
            {
                frames++;
                void Never(bool wrong, string what)
                {
                    if (wrong && told.Add(doing + what)) Check(false, $"{doing}: {what} (forma {bow.Reach:F2}, quadro {frames})");
                }

                var seen = 0;
                foreach (var part in rig.GetComponentsInChildren<Renderer>(true))
                {
                    if (!part.enabled || !part.gameObject.activeInHierarchy) continue;
                    var kind = CharacterRig.Classify(part.name);
                    if (kind == GearPart.BowHand) seen++;
                    Never(kind == GearPart.BowBack, "há um arco nas costas");
                }

                Never(seen > 1, "há dois arcos");
                Never(seen == 1 != bow.Reach > 0f, "o arco e a forma dele não combinam");
                if (seen > 0)
                {
                    var gap = Vector3.Distance(bow.transform.position, rig.WristL.TransformPoint(rig.BowGrip));
                    worst = Mathf.Max(worst, gap);
                    Never(gap > 0.012f, "o arco saiu da mão");
                }

                idle = bow.Called ? 0 : idle + 1;
                Never(called > 25 && rig.WristL.position.y - rig.Hips.position.y < 0.2f, "o arco está pronto e a mão não mira");
                Never(idle > 22 && seen > 0, "sobrou arco depois de guardar");
                Never(idle > 70 && bow.Magic.Count > 0, "sobrou luz depois de guardar");
                Never(hero.Current is PlayerMotor.State.Climbing or PlayerMotor.State.Swimming && idle > 10 && seen > 0, "o arco atrapalha a mão ocupada");
                called = bow.Called ? called + 1 : 0;
                if (bow.Called && bow.Reach >= 1f && !ready) slowest = Mathf.Max(slowest, called);
                ready = bow.Called && bow.Reach >= 1f;
                Never(called > 45 && bow.Reach < 1f, "o arco não terminou de surgir");
                Never(called > 60 && !bow.Settled, "o arco pronto continua aceso");
            }

            IEnumerator Hold(string doing, int count, params GamepadButton[] buttons)
            {
                var state = held;
                foreach (var button in buttons) state = state.WithButton(button);
                for (var i = 0; i < count; i++)
                {
                    InputSystem.QueueStateEvent(pad, state);
                    yield return end;
                    Watch(doing);
                }
            }

            IEnumerator Shot(string name)
            {
                InputSystem.QueueStateEvent(pad, held);
                yield return end;
                Watch(name);
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
            }

            // Aiming starts AimHoldSeconds after the button; before that nothing may show.
            IEnumerator Aim(string doing, bool up)
            {
                held.rightTrigger = up ? 1f : 0f;
                for (var i = 0; i < 40 && bow.Called != up; i++) yield return Hold(doing, 1);
            }

            var close = (yaw: 0f, pitch: 0f, distance: 0f);
            var watching = false;
            void Look()
            {
                if (!watching) return;
                var turn = Quaternion.Euler(close.pitch, hero.transform.eulerAngles.y + close.yaw, 0f);
                cam.transform.SetPositionAndRotation(hero.transform.position + Vector3.up * 1.12f - turn * Vector3.forward * close.distance, turn);
                cam.fieldOfView = 34f;
            }

            Application.onBeforeRender += Look;
            IEnumerator Stand(float u, float v, float yaw)
            {
                held = new GamepadState();
                hero.StandAt(world.WorldAt(u, v), yaw);
                hero.CameraRig.Face(yaw);
                yield return Hold("espera", 80);
            }

            if (hud != null) hud.enabled = false;
            sky?.Set(10f, WeatherKind.Clear);
            // The stretch of road the walk is photographed on: flat, open, nothing beside it.
            const float U = 578f, V = 168f, Way = 50.6f;

            if (Wants("surge"))
            {
                foreach (var (name, yaw, pitch, distance, move, run, low) in new[]
                         {
                             ("lado", 90f, 4f, 3.9f, 0f, false, false), ("frente", 205f, 4f, 3.9f, 0f, false, false), ("jogo", 0f, 0f, 0f, 0f, false, false),
                             ("anda", 0f, 0f, 0f, 0.5f, false, false), ("anda-lado", 60f, 4f, 4.3f, 0.5f, false, false), ("corre", 0f, 0f, 0f, 1f, true, false),
                             ("agacha", 90f, 4f, 3.9f, 0f, false, true)
                         })
                {
                    yield return Stand(U, V, Way);
                    if (low)
                    {
                        yield return Hold(name, 2, GamepadButton.LeftStick);
                        yield return Hold(name, 50);
                    }

                    watching = distance > 0f;
                    close = (yaw, pitch, distance);
                    held.leftStick = Vector2.up * move;
                    Pilot.ScriptedSprint = run;
                    yield return Hold(name, move > 0f ? 40 : 20);
                    yield return Aim(name, true);
                    Check(bow.Called, name + ": o arco foi chamado");
                    for (var i = 0; i < 28; i++) yield return Shot($"{name}-surge-{i:D2}");
                    yield return Hold(name, 40);
                    yield return Shot(name + "-pronto");
                    yield return Aim(name, false);
                    for (var i = 0; i < 40; i++) yield return Shot($"{name}-some-{i:D2}");
                    held.leftStick = Vector2.zero;
                    Pilot.ScriptedSprint = false;
                    yield return Hold(name, 40);
                    if (low) yield return Hold(name, 2, GamepadButton.LeftStick);
                    watching = false;
                    cam.fieldOfView = 60f;
                }

                Check(slowest is > 0 and <= 15, $"pronto {slowest} quadros depois de mirar (antes: 14)");
            }

            if (Wants("cortes"))
            {
                IEnumerator Cut(string name, Func<IEnumerator> then, int after = 8)
                {
                    yield return Aim(name, true);
                    yield return Hold(name, after);
                    yield return Shot($"corte-{name}-1");
                    yield return then();
                    yield return Hold(name, 3);
                    yield return Shot($"corte-{name}-2");
                    yield return Hold(name, 7);
                    yield return Shot($"corte-{name}-3");
                    yield return Aim(name, false);
                    yield return Hold(name, 90);
                    Check(bow.Reach <= 0f && !shape.enabled, name + ": no fim não há arco");
                }

                yield return Stand(U, V, Way);
                // Up and down again and again, never long enough to be whole.
                for (var i = 2; i < 12; i++)
                {
                    yield return Aim("vaivem", true);
                    yield return Hold("vaivem", i);
                    if (i == 6) yield return Shot("corte-vaivem-1");
                    yield return Aim("vaivem", false);
                    yield return Hold("vaivem", i);
                    if (i == 6) yield return Shot("corte-vaivem-2");
                }

                yield return Hold("vaivem", 90);
                Check(!shape.enabled, "vaivém: no fim não há arco");

                // A shot the moment he aims.
                var arrows = player.Arrows;
                yield return Aim("tiro", true);
                yield return Hold("tiro", 2, GamepadButton.West);
                Check(player.Arrows == arrows - 1, "o tiro sai assim que ele mira");
                Check(bow.Reach >= 1f, "e o arco do tiro está inteiro");
                yield return Shot("corte-tiro-1");
                yield return Hold("tiro", 40);
                yield return Shot("corte-tiro-2");
                yield return Aim("tiro", false);
                yield return Hold("tiro", 90);

                yield return Cut("espada", () => Loose(() => Hold("espada", 2, GamepadButton.West)));
                yield return Hold("espada", 120);
                yield return Cut("escudo", () => Loose(() => Hold("escudo", 6, GamepadButton.LeftShoulder)));
                yield return Cut("pulo", () => Hold("pulo", 2, GamepadButton.North), 14);
                yield return Cut("esquiva", () => Hold("esquiva", 2, GamepadButton.East), 14);
                yield return Cut("dano", () => Do("dano", () => player.Health.TakeDamage(3f, Element.None, direction: hero.transform.forward)), 14);
                yield return Cut("morte", () => Do("morte", () => player.Health.TakeDamage(99999f, Element.None, fixedDamage: true)), 14);
                yield return Hold("morte", 60);
                yield return Stand(U, V, Way);
                // Its styles are made in its first frame.
                if (hud != null) hud.enabled = true;
                yield return Hold("bolsa", 10);
                yield return Cut("bolsa", () => Do("bolsa", () => { if (hud != null) hud.ShowPouch(true); }), 14);
                if (hud != null)
                {
                    hud.ShowPouch(false);
                    hud.enabled = false;
                }

                yield return Hold("bolsa", 20);
                yield return Cut("tira", () => Do("tira", () => player.Unequip(mine)), 14);
                player.Equip(mine);
                var better = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 1));
                yield return Cut("troca", () => Do("troca", () => player.GiveWeapon(better, true, true)), 14);
                Check(player.Bow == better, "o outro arco ficou no lugar");
                yield return Cut("quebra", () => Do("quebra", () => player.OnWeaponBroke(better)), 14);
                if (player.Bow != mine) player.Equip(mine);

                // Into the water with the bow up, and against a rock.
                yield return Stand(765f, 311f, 0f);
                yield return Aim("nado", true);
                yield return Hold("nado", 20);
                held.leftStick = Vector2.up;
                for (var i = 0; i < 420 && hero.Current != PlayerMotor.State.Swimming; i++) yield return Hold("nado", 1);
                Check(hero.Current == PlayerMotor.State.Swimming, "ele chegou à água");
                for (var i = 1; i <= 3; i++)
                {
                    yield return Hold("nado", 3);
                    yield return Shot("corte-nado-" + i);
                }

                held = new GamepadState();
                yield return Hold("nado", 80);
                yield return Stand(570.4f, 682.5f, 0f);
                yield return Aim("escala", true);
                yield return Hold("escala", 20);
                // He faces the rock only once the bow is down: it goes while he takes hold of it.
                held.leftStick = Vector2.up;
                yield return Aim("escala", false);
                for (var i = 0; i < 300 && hero.Current != PlayerMotor.State.Climbing; i++)
                {
                    held.leftStick = Vector2.up;
                    yield return Hold("escala", 1);
                }

                Check(hero.Current == PlayerMotor.State.Climbing, "ele se agarrou à rocha");
                yield return Aim("escala", true);
                yield return Hold("escala", 30);
                Check(hero.Current != PlayerMotor.State.Climbing || !bow.Called, "agarrado à rocha ele não chama o arco");
                yield return Shot("corte-escala-1");
                held = new GamepadState();
                yield return Hold("escala", 60);

                IEnumerator Loose(Func<IEnumerator> then)
                {
                    held.rightTrigger = 0f;
                    yield return Hold("solta", 1);
                    yield return then();
                }

                IEnumerator Do(string name, Action what)
                {
                    what();
                    yield return Hold(name, 1);
                }
            }

            if (Wants("luz"))
            {
                foreach (var (name, hour, weather) in new[] { ("dia", 12f, WeatherKind.Clear), ("tarde", 17.6f, WeatherKind.Clear), ("noite", 23f, WeatherKind.Clear), ("chuva", 14f, WeatherKind.Rain) })
                {
                    sky?.Set(hour, weather);
                    yield return Stand(U, V, Way);
                    yield return Hold(name, 120);
                    foreach (var near in new[] { false, true })
                    {
                        watching = near;
                        close = (150f, 5f, 3.4f);
                        var tag = "luz-" + name + (near ? "-perto" : "");
                        yield return Hold(name, 10);
                        yield return Aim(name, true);
                        yield return Hold(name, 6);
                        yield return Shot(tag + "-1");
                        yield return Hold(name, 7);
                        yield return Shot(tag + "-2");
                        yield return Hold(name, 50);
                        yield return Aim(name, false);
                        yield return Hold(name, 8);
                        yield return Shot(tag + "-3");
                        yield return Hold(name, 5);
                        yield return Shot(tag + "-4");
                        yield return Hold(name, 60);
                    }

                    watching = false;
                    cam.fieldOfView = 60f;
                }

                sky?.Set(10f, WeatherKind.Clear);
            }

            if (Wants("custo"))
            {
                yield return Stand(U, V, Way);
                Time.captureFramerate = 0;
                var (sync, cap) = (QualitySettings.vSyncCount, Application.targetFrameRate);
                (QualitySettings.vSyncCount, Application.targetFrameRate) = (0, -1);
                // In turns, so that whatever drifts in the machine weighs the same on the three.
                var took = new[] { new List<float>(), new List<float>(), new List<float>() };
                for (var round = 0; round < 8; round++)
                    for (var what = 0; what < 3; what++)
                    {
                        held.rightTrigger = what == 1 ? 1f : 0f;
                        InputSystem.QueueStateEvent(pad, held);
                        var made = what == 2 ? hero.StartCoroutine(Turning()) : null;
                        yield return new WaitForSecondsRealtime(1f);
                        for (var until = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < until;)
                        {
                            yield return null;
                            took[what].Add(Time.unscaledDeltaTime * 1000f);
                        }

                        if (made != null) hero.StopCoroutine(made);
                    }

                (QualitySettings.vSyncCount, Application.targetFrameRate) = (sync, cap);
                for (var what = 0; what < 3; what++)
                {
                    took[what].Sort();
                    var n = took[what].Count;
                    Debug.Log($"Arco: custo {(what == 0 ? "sem arco" : what == 1 ? "arco pronto" : "indo e vindo")}: mediana {took[what][n / 2]:F2} ms, 95% em {took[what][n * 95 / 100]:F2} ms, {n} quadros");
                }

                IEnumerator Turning()
                {
                    while (true)
                    {
                        held.rightTrigger = 0f;
                        InputSystem.QueueStateEvent(pad, held);
                        yield return new WaitForSeconds(0.12f);
                        held.rightTrigger = 1f;
                        InputSystem.QueueStateEvent(pad, held);
                        yield return new WaitForSeconds(0.42f);
                    }
                }
            }

            Application.onBeforeRender -= Look;
            InputSystem.RemoveDevice(pad);
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            Time.captureFramerate = 0;
            Debug.Log($"Arco: {frames} quadros vigiados, folga da mão {worst * 1000f:F1} mm, {failures} falhas.");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(failures > 0 ? 1 : 0);
        }
    }
}
