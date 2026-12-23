using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot trava.png -zxtrava": the lock-on in the built game, with three goblins that stand still and a controller
    /// that presses the real buttons. Saves trava-aviso (the hint), -trava-N, -andar-N, -troca-N, -correr-N, -agachado-N,
    /// -cai-N (the lock goes on to the next one), -escudo, -solta, -arco-N, -centro-N and -alto-N (a very tall creature); exits with code 1 if any of it fails.
    /// </summary>
    internal static class LockCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxtrava", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var world = RegionWorld.Current;
            var hero = world != null ? world.Motor : null;
            var cam = Camera.main;
            if (hero == null || hero.Targeting == null || hero.CameraRig == null || cam == null)
            {
                Debug.LogError("Trava: faltam o vale, o herói ou a câmera.");
                Application.Quit(1);
                yield break;
            }

            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            var bow = world.Player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 2)), true, true);
            var lockOn = hero.Targeting;
            var failures = 0;
            void Check(bool ok, string what)
            {
                Debug.Log((ok ? "Trava: " : "ERRO: trava: ") + what);
                if (!ok) failures++;
            }

            // Left, middle and right of the view. With nobody to hunt they keep their places; Heed keeps them awake.
            var facing = Quaternion.Euler(0f, hero.CameraRig.Yaw, 0f);
            var goblins = new EnemyBrain[3];
            for (var i = 0; i < 3; i++)
            {
                var spot = hero.transform.position + facing * Quaternion.Euler(0f, (i - 1) * 27f, 0f) * Vector3.forward * (i == 1 ? 5.4f : 6.8f);
                goblins[i] = GoblinCamp.Spawn(world.transform, world.WorldAt(spot.x - world.Origin.x, spot.z - world.Origin.z, 0.03f),
                    facing.eulerAngles.y + 180f, null, (EnemyTier)i);
            }

            EnemyBrain left = goblins[0], middle = goblins[1], right = goblins[2];
            var pad = InputSystem.AddDevice<Gamepad>();
            var held = new GamepadState();
            var end = new WaitForEndOfFrame();
            Time.captureFramerate = 30;

            IEnumerator Hold(int frames, params GamepadButton[] buttons)
            {
                var state = held;
                foreach (var button in buttons) state = state.WithButton(button);
                for (var i = 0; i < frames; i++)
                {
                    foreach (var goblin in goblins) goblin.Heed(5f);
                    InputSystem.QueueStateEvent(pad, state);
                    yield return null;
                }
            }

            IEnumerator Tap()
            {
                yield return Hold(2, GamepadButton.LeftShoulder);
                yield return Hold(2);
            }

            IEnumerator Flick(float side)
            {
                held.rightStick = new Vector2(side, 0f);
                yield return Hold(3);
                held.rightStick = Vector2.zero;
                yield return Hold(3);
            }

            IEnumerator Shot(string name)
            {
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return Hold(1);
            }

            float Off(EnemyBrain e)
            {
                var to = e.transform.position - hero.transform.position;
                to.y = 0f;
                return Vector3.Angle(hero.transform.forward, to);
            }

            yield return Hold(20);
            Check(lockOn.Target == null, "ninguém travado antes do botão");
            yield return Shot("aviso");
            yield return Hold(1, GamepadButton.LeftShoulder);
            yield return Hold(1, GamepadButton.LeftShoulder);
            Check(lockOn.Target == middle, "o botão trava no mais próximo assim que desce");
            for (var i = 1; i <= 3; i++)
            {
                yield return Hold(i * i * 2);
                yield return Shot("trava-" + i);
            }

            Check(lockOn.Target == middle, "o toque mantém a trava");
            held.leftStick = Vector2.right * 0.9f;
            var worst = 0f;
            for (var i = 0; i < 40; i++)
            {
                yield return Hold(1);
                if (i > 12) worst = Mathf.Max(worst, Off(middle));
                if (i % 10 == 9) yield return Shot("andar-" + (i / 10 + 1));
            }

            held.leftStick = Vector2.left * 0.9f;
            yield return Hold(42);
            held.leftStick = Vector2.zero;
            yield return Hold(14);
            Check(worst < 14f, $"de lado, o herói fica de frente para o alvo (no pior quadro, {worst:F0} graus)");

            yield return Flick(1f);
            Check(lockOn.Target == right, "o analógico para a direita passa ao da direita");
            for (var i = 1; i <= 3; i++)
            {
                yield return Shot("troca-" + i);
                yield return Hold(4);
            }

            yield return Hold(12);
            yield return Flick(-1f);
            Check(lockOn.Target == middle, "o analógico para a esquerda volta ao do meio");
            yield return Hold(12);
            yield return Flick(-1f);
            Check(lockOn.Target == left, "outra vez, passa ao da esquerda");
            yield return Hold(12);

            held.leftStick = Vector2.right;
            yield return Hold(18, GamepadButton.East);
            var pace = hero.Velocity;
            pace.y = 0f;
            Check(hero.Sprinting && pace.magnitude > 5f && Vector3.Angle(hero.transform.forward, pace) < 25f && lockOn.Target == left,
                $"correndo, ele vira para onde corre ({pace.magnitude:F1} m/s) e a trava continua");
            for (var i = 1; i <= 2; i++)
            {
                yield return Shot("correr-" + i);
                yield return Hold(5, GamepadButton.East);
            }

            held.leftStick = Vector2.left;
            yield return Hold(26, GamepadButton.East);
            held.leftStick = Vector2.zero;
            yield return Hold(16);
            Check(Off(left) < 12f, "parado de novo, volta a ficar de frente");

            yield return Hold(2, GamepadButton.LeftStick);
            yield return Hold(14);
            var crouched = hero.Crouching;
            held.leftStick = Vector2.right * 0.6f;
            for (var i = 1; i <= 3; i++)
            {
                yield return Hold(9);
                yield return Shot("agachado-" + i);
            }

            held.leftStick = Vector2.zero;
            Check(crouched && lockOn.Target == left, "agachado, a trava continua");
            yield return Hold(2, GamepadButton.LeftStick);
            yield return Hold(14);

            left.Health.TakeDamage(9999f, Element.None, direction: facing * Vector3.forward);
            yield return Hold(2);
            Check(lockOn.Target == null, "quem cai deixa de estar travado");
            yield return Shot("cai-1");
            yield return Hold(14);
            Check(lockOn.Target == middle || lockOn.Target == right, "e a trava passa ao seguinte");
            for (var i = 2; i <= 3; i++)
            {
                yield return Shot("cai-" + i);
                yield return Hold(6);
            }

            yield return Tap();
            Check(lockOn.Target == null, "outro toque solta");
            yield return Hold(12);
            yield return Shot("solta");

            yield return Hold(20, GamepadButton.LeftShoulder);
            Check(lockOn.Target != null && hero.Input.GuardHeld, "segurar trava e ergue o escudo");
            yield return Shot("escudo");
            yield return Hold(2);
            Check(lockOn.Target == null, "largar o botão solta o que ele travou");
            yield return Hold(12);

            // The bow: the sight comes to the target by itself and the arrow goes where the sight is.
            yield return Tap();
            var prey = lockOn.Target;
            held.rightTrigger = 1f;
            yield return Hold(40);
            if (prey != null)
            {
                var miss = Vector3.Cross(cam.transform.forward, PlayerTargeting.Chest(prey) - cam.transform.position).magnitude;
                Check(bow && hero.BowAiming && miss < 0.3f, $"o arco mira no alvo (a {miss:F2} m do peito)");
                yield return Shot("arco-1");
                var life = prey.Health.Current;
                yield return Hold(2, GamepadButton.West);
                yield return Hold(12);
                Check(prey.Health.Current < life, "a flecha acerta");
                yield return Shot("arco-2");
                // As far up as the view goes the arms and the arrow still have to follow it.
                held.rightStick = Vector2.up;
                for (var i = 0; i < 90 && hero.CameraRig.Pitch > BowPose.Highest + 2f; i++) yield return Hold(1);
                held.rightStick = Vector2.zero;
                yield return Hold(6);
                Check(hero.CameraRig.Pitch < -50f, $"com o arco, a vista sobe até um paredão ({-hero.CameraRig.Pitch:F0} graus)");
                yield return Shot("arco-3");
                hero.CameraRig.enabled = false;
                var side = hero.transform.position + Vector3.up * 1.35f;
                cam.transform.position = side - hero.transform.right * 2.6f + hero.transform.forward * 0.5f;
                cam.transform.LookAt(side + hero.transform.forward * 0.15f);
                yield return Shot("arco-4");
                hero.CameraRig.enabled = true;
            }
            else Check(false, "o arco não teve em quem mirar");

            held.rightTrigger = 0f;
            yield return Hold(16);
            foreach (var goblin in goblins) goblin.enabled = false;
            yield return Hold(3);
            Check(lockOn.Target == null, "sem ninguém, não há trava");
            held.rightStick = new Vector2(0.9f, 0f);
            yield return Hold(16);
            held.rightStick = Vector2.zero;
            yield return Hold(4);
            var away = Mathf.Abs(Mathf.DeltaAngle(hero.CameraRig.Yaw, hero.transform.eulerAngles.y));
            yield return Shot("centro-1");
            yield return Tap();
            yield return Hold(18);
            var near = Mathf.Abs(Mathf.DeltaAngle(hero.CameraRig.Yaw, hero.transform.eulerAngles.y));
            Check(away > 25f && near < 4f, $"sem inimigo, o botão leva a câmera para trás do herói (de {away:F0} para {near:F0} graus)");
            yield return Shot("centro-2");

            // The tallest creature of the valley: its head and the hero have to fit in the view, from afar and at its feet.
            var giant = MapinguariMind.Current;
            if (giant != null)
            {
                giant.enabled = false;
                giant.Brain.enabled = true;
                var body = hero.GetComponent<CharacterController>();
                var way = giant.transform.forward;
                way.y = 0f;
                way.Normalize();
                foreach (var metres in new[] { 9f, 3.4f })
                {
                    var spot = giant.transform.position + way * metres;
                    body.enabled = false;
                    hero.transform.SetPositionAndRotation(world.WorldAt(spot.x - world.Origin.x, spot.z - world.Origin.z, 0.05f), Quaternion.LookRotation(-way));
                    body.enabled = true;
                    yield return Hold(40);
                    if (lockOn.Target == null) yield return Tap();
                    yield return Hold(40);
                    var crown = cam.WorldToViewportPoint(giant.transform.position + Vector3.up * giant.Brain.BarHeight * 0.9f);
                    var sole = cam.WorldToViewportPoint(hero.transform.position);
                    Check(lockOn.Target == giant.Brain && crown.z > 0f && crown.y < 1f && sole.y > 0f,
                        $"a criatura alta cabe na tela a {metres:F1} m (cabeça em {crown.y:F2}, pés do herói em {sole.y:F2})");
                    yield return Shot(metres > 5f ? "alto-1" : "alto-2");
                }

                // Once it fights, its name and life go to the top of the screen and the arrow has to keep clear of them.
                // It may wake in the middle of a blow, and no hero of forty lives survives one: none lands for the photograph.
                hero.Character.Health.MakeInvulnerable(60f);
                giant.enabled = true;
                for (var i = 0; i < 600 && !giant.Fighting; i++) yield return Hold(1);
                yield return Hold(20);
                Check(giant.Fighting && lockOn.Target == giant.Brain, "a criatura acordada continua travada");
                yield return Shot("alto-3");
            }

            InputSystem.RemoveDevice(pad);
            Time.captureFramerate = 0;
            Debug.Log($"Trava: {failures} falhas.");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(failures > 0 ? 1 : 0);
        }
    }
}
