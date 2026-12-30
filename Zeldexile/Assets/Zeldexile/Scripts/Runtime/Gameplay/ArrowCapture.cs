using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Combat;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxcamp -zxparte flecha": what the goblin archer's arrow does to the real hero, which only the valley can tell (he
    /// stands on the Ignore Raycast layer). One shot for each case, seen from the side: camp-flecha-parado-NN (it hits),
    /// -escudo-NN (the shield takes it), -perfeita-NN (it goes back to the archer) and -desvia-NN (he runs aside and it
    /// passes). It reports a fault for each case that goes otherwise. The whole "-zxcamp" ends with it.
    /// </summary>
    internal static class ArrowCapture
    {
        private const float Gap = 10f;

        internal static IEnumerator Run(string stem, PlayerMotor hero, Camera cam, EnemyBrain archer, Action<int> done)
        {
            var faults = 0;
            void Check(bool right, string what)
            {
                Debug.Log((right ? "Flecha: " : "ERRO: flecha: ") + what);
                if (!right) faults++;
            }

            var life = hero.Character.Health;
            var end = new WaitForEndOfFrame();
            var home = archer.transform.position;
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            hero.CameraRig.enabled = false;
            hero.Character.TakeUpArms();
            var pad = InputSystem.AddDevice<Gamepad>();
            var held = new GamepadState();
            Time.captureFramerate = 60;

            // A level place the archer sees from where he stands.
            var place = Vector3.zero;
            var found = false;
            for (var k = 0; k < 24 && !found; k++)
            {
                var way = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                const QueryTriggerInteraction solid = QueryTriggerInteraction.Ignore;
                if (!Physics.Raycast(home + way * Gap + Vector3.up * 4f, Vector3.down, out var ground, 8f, Physics.DefaultRaycastLayers, solid)) continue;
                if (Mathf.Abs(ground.point.y - home.y) > 0.8f || ground.normal.y < 0.94f) continue;
                if (Physics.CheckCapsule(ground.point + Vector3.up * 0.6f, ground.point + Vector3.up * 1.5f, 0.4f, Physics.DefaultRaycastLayers, solid)) continue;
                var blocked = false;
                foreach (var hit in Physics.SphereCastAll(home + Vector3.up * 0.95f + way * 0.5f, 0.15f, way, Gap - 1f, Physics.DefaultRaycastLayers, solid))
                    blocked |= hit.collider.GetComponentInParent<Health>() == null;
                if (blocked) continue;
                place = ground.point;
                found = true;
            }

            Check(found, "há um lugar limpo a 10 m do arqueiro");

            IEnumerator Case(string name, bool guard, Action<EnemyArrow, int> during, Func<float, float, bool, bool> right, string rule)
            {
                archer.enabled = false;
                archer.transform.SetPositionAndRotation(home, Quaternion.LookRotation(Vector3.ProjectOnPlane(place - home, Vector3.up)));
                archer.Health.Revive();
                hero.StandAt(place, Quaternion.LookRotation(Vector3.ProjectOnPlane(home - place, Vector3.up)).eulerAngles.y);
                life.HealFully();
                held = guard ? new GamepadState().WithButton(GamepadButton.LeftShoulder) : new GamepadState();
                for (var i = 0; i < 90; i++)
                {
                    InputSystem.QueueStateEvent(pad, held);
                    yield return null;
                }

                EnemyArrow arrow = null;
                var loosed = false;
                void Shot() => loosed = true;
                archer.Loosed += Shot;
                archer.enabled = true;
                for (var i = 0; i < 900 && !loosed; i++)
                {
                    InputSystem.QueueStateEvent(pad, held);
                    yield return null;
                }

                archer.Loosed -= Shot;
                archer.enabled = false;
                if (loosed) arrow = UnityEngine.Object.FindAnyObjectByType<EnemyArrow>();
                Check(arrow != null, $"{name}: o arqueiro atirou");
                if (arrow == null) yield break;

                // From the side, over the last stretch of the flight.
                float before = life.Current, foe = archer.Health.Current;
                var chest = hero.transform.position + Vector3.up;
                var line = Vector3.ProjectOnPlane(archer.transform.position - hero.transform.position, Vector3.up).normalized;
                var side = Vector3.Cross(line, Vector3.up);
                cam.transform.position = chest + line * 1.6f + side * 6.5f + Vector3.up * 0.6f;
                cam.transform.rotation = Quaternion.LookRotation(chest + line * 1.6f - cam.transform.position);
                cam.fieldOfView = 46f;
                float nearest = float.MaxValue, last = 0f;
                var photo = 0;
                for (var i = 0; i < 90; i++)
                {
                    if (arrow != null)
                    {
                        last = Vector3.Distance(arrow.transform.position, hero.transform.position + Vector3.up);
                        nearest = Mathf.Min(nearest, last);
                        during?.Invoke(arrow, i);
                    }

                    InputSystem.QueueStateEvent(pad, held);
                    yield return end;
                    if (i >= 12 && i % 3 == 0 && photo < 12) ScreenCapture.CaptureScreenshot($"{stem}-flecha-{name}-{++photo:D2}.png");
                    yield return null;
                }

                PlayerInputReader.ScriptedMove = null;
                PlayerInputReader.ScriptedSprint = PlayerInputReader.ScriptedJump = false;
                float lost = before - life.Current, given = foe - archer.Health.Current;
                // Stopped by him: the last place it was seen is at his body, not behind him.
                var met = arrow == null && last < 1.6f;
                Check(right(lost, given, met), $"{name}: {rule} (herói perdeu {lost:0.#}, arqueiro perdeu {given:0.#}, a flecha passou a {nearest:0.00} m do peito e sumiu a {last:0.0} m)");
                if (arrow != null) UnityEngine.Object.Destroy(arrow.gameObject);
            }

            if (found)
            {
                var bare = 0f;
                yield return Case("parado", false, null, (lost, _, met) => (bare = lost) > 0f && met, "a flecha tira vida de quem não se defende");
                yield return Case("escudo", true, null, (lost, given, met) => met && lost < bare && given <= 0f, "o escudo segura a flecha");
                yield return Case("perfeita", true, (arrow, _) =>
                    {
                        // The guard and the jump button together, just before it arrives.
                        var far = Vector3.Distance(arrow.transform.position, hero.transform.position + Vector3.up);
                        PlayerInputReader.ScriptedJump = far < 3.2f && far > 1.2f;
                    }, (lost, given, _) => lost <= 0f && given > 0f, "a defesa perfeita devolve a flecha ao arqueiro");
                yield return Case("desvia", false, (_, _) =>
                    {
                        PlayerInputReader.ScriptedMove = Vector2.up;
                        PlayerInputReader.ScriptedSprint = true;
                    }, (lost, _, met) => lost <= 0f && !met, "quem corre para o lado escapa");
            }

            InputSystem.RemoveDevice(pad);
            Time.captureFramerate = 0;
            done(faults);
        }
    }
}
