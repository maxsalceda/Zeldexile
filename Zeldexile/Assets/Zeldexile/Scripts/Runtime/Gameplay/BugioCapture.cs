using System.Collections;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot bugio.png -zxbugio": the Bugio Ruivo in the built game. bugio-retrato-1..4 are close views, bugio-tiers
    /// the four furs, bugio-[clip]-1..6 each motion, and bugio-luta-01.. a real encounter seen from the side: it howls,
    /// throws pine cones from afar, gallops in for its two blows when the hero comes close, falls and turns to dust.
    /// It exits with code 1 if the Bugio does not howl, throw, swing, hit or turn to dust.
    /// </summary>
    internal static class BugioCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxbugio", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var brain = EnemyBrain.Active.Find(e => e.Family == EnemyFamily.Bugio);
            if (world == null || world.Motor == null || cam == null || brain == null)
            {
                Debug.LogError("Bugio capture requires the valley, the hero and at least one Bugio Ruivo.");
                Application.Quit(1);
                yield break;
            }

            var actor = brain.GetComponent<BugioActor>();
            var hero = world.Motor;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            var bands = EnemyBrain.Active.FindAll(e => e.Family == EnemyFamily.Bugio).Count;
            Debug.Log($"Bugio: {bands} no vale, {brain.DisplayName}, vida {brain.Health.Max}, ataque {brain.Attack}, em {brain.transform.position}");
            foreach (var other in new System.Collections.Generic.List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            hud.enabled = false;
            hero.CameraRig.enabled = false;
            var feet = brain.transform.position;
            var t = brain.transform;
            t.rotation = Quaternion.Euler(0f, 160f, 0f);
            Time.captureFramerate = 30;
            var end = new WaitForEndOfFrame();

            IEnumerator Shot(string name)
            {
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            void Look(float yaw, float height, float distance, float target, float fov)
            {
                var at = feet + Vector3.up * target;
                var from = at + Quaternion.Euler(0f, t.eulerAngles.y + yaw, 0f) * Vector3.forward * distance + Vector3.up * (height - target);
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.fieldOfView = fov;
            }

            var fovWas = cam.fieldOfView;
            actor.Held = (BugioActor.Motion.Idle, 0.12f);
            var views = new[] { (-24f, 1.0f, 3.6f, 0.55f, 34f), (205f, 1.25f, 3.8f, 0.55f, 34f), (-16f, 0.95f, 1.7f, 0.80f, 34f), (82f, 0.9f, 3.8f, 0.55f, 34f) };
            for (var i = 0; i < views.Length; i++)
            {
                var (yaw, height, distance, target, fov) = views[i];
                Look(yaw, height, distance, target, fov);
                yield return null;
                yield return Shot("retrato-" + (i + 1));
            }

            // The howl, close: the open mouth, the thrown head and the raised tail.
            actor.Held = (BugioActor.Motion.Howl, 0.5f);
            Look(-30f, 1.3f, 3.6f, 0.95f, 34f);
            yield return null;
            yield return Shot("ronco");

            var others = new EnemyBrain[3];
            for (var i = 0; i < 3; i++)
            {
                others[i] = BugioTroop.Spawn(t.parent, world.WorldAt(feet.x - world.Origin.x + -(i + 1) * 1.5f, feet.z - world.Origin.z - (i + 1) * 0.25f, 0.02f), 160f, null, (EnemyTier)(i + 1));
                others[i].enabled = false;
                others[i].GetComponent<BugioActor>().Held = (BugioActor.Motion.Idle, 0.2f * (i + 1));
            }

            actor.Held = (BugioActor.Motion.Idle, 0.12f);
            var side = feet + new Vector3(-2.25f, 0.6f, -0.4f);
            cam.transform.SetPositionAndRotation(side + new Vector3(-0.7f, 0.6f, -6.6f), Quaternion.LookRotation(new Vector3(0.7f, -0.6f, 6.6f)));
            cam.fieldOfView = 36f;
            yield return null;
            yield return Shot("tiers");
            foreach (var other in others) Object.Destroy(other.gameObject);

            foreach (BugioActor.Motion motion in System.Enum.GetValues(typeof(BugioActor.Motion)))
            {
                Look(58f, 0.95f, 5.2f, 0.62f, 36f);
                for (var i = 0; i < 6; i++)
                {
                    var loop = motion == BugioActor.Motion.Idle || motion == BugioActor.Motion.Walk || motion == BugioActor.Motion.Run || motion == BugioActor.Motion.Stun || motion == BugioActor.Motion.Sleep;
                    actor.Held = (motion, loop ? i / 6f : i / 5f);
                    yield return null;
                    yield return Shot(motion + "-" + (i + 1));
                }
            }

            // The encounter, with the game's own senses and timing.
            actor.Held = null;
            cam.fieldOfView = fovWas;
            hud.enabled = true;
            var controller = hero.GetComponent<CharacterController>();
            var south = Quaternion.Euler(0f, 160f, 0f) * Vector3.forward;

            void Stand(float metres)
            {
                controller.enabled = false;
                var stand = t.position + south * metres;
                hero.transform.SetPositionAndRotation(world.WorldAt(stand.x - world.Origin.x, stand.z - world.Origin.z, 0.05f), Quaternion.LookRotation(-south));
                controller.enabled = true;
            }

            Stand(10f);
            brain.enabled = true;
            var life = hero.GetComponent<PlayerCharacter>().Health;
            float before = life.Current + life.Ward.Current;
            int shots = 0, throws = 0;
            bool howled = false, swung = false, struck = false, killed = false;
            brain.Noticed += () => howled = true;
            brain.Loosed += () => throws++;
            float afterThrows = before;
            for (var i = 0; i < 450; i++)
            {
                if (brain.IsWindingUp && !brain.IsThrowing) swung = true;
                var middle = Vector3.Lerp(hero.transform.position, t.position, 0.5f) + Vector3.up * 0.8f;
                var gap = Vector3.Distance(hero.transform.position, t.position);
                var eye = middle + Vector3.Cross(south, Vector3.up) * (3.6f + gap * 0.6f) + Vector3.up * 0.8f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye));

                // The hero walks into its reach: the Bugio stops throwing and comes with its arms.
                if (i == 170)
                {
                    afterThrows = life.Current + life.Ward.Current;
                    Stand(3.2f);
                }

                if (i == 330 && !brain.Health.IsDead)
                {
                    struck = life.Current + life.Ward.Current < afterThrows;
                    brain.Health.TakeDamage(999f, Element.None, direction: -south);
                    killed = true;
                }

                yield return end;
                if (i % 10 == 0)
                {
                    ScreenCapture.CaptureScreenshot($"{stem}-luta-{++shots:D2}.png");
                    Debug.Log($"Luta {shots:D2}: {actor.Current} ciente={brain.IsAware} dist={gap:F2} herói={life.Current + life.Ward.Current}");
                }

                yield return null;
            }

            var hit = afterThrows < before;
            Debug.Log($"Bugio: roncou={howled} arremessos={throws} pinha_acertou={hit} golpeou={swung} braçada_acertou={struck} morreu={killed && brain.Health.IsDead} pó={actor.IsDust}");

            // Night: the eyes carry their own light.
            hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current.Clock.SetHour(22f);
            var sentry = BugioTroop.Spawn(t.parent, feet, 160f, null, EnemyTier.Red);
            sentry.enabled = false;
            sentry.GetComponent<BugioActor>().Held = (BugioActor.Motion.Idle, 0.12f);
            t = sentry.transform;
            Look(-24f, 1.0f, 3.0f, 0.6f, 34f);
            for (var i = 0; i < 60; i++) yield return null;
            yield return Shot("noite");
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(howled && throws > 0 && swung && (hit || struck) && actor.IsDust ? 0 : 1);
        }
    }
}
