using System.Collections;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot goblin.png -zxgoblin": the Goblin do Mato in the built game. goblin-retrato-1..4 are close views,
    /// goblin-tiers the four skins, goblin-[clip]-1..6 each motion, and goblin-luta-01.. a real encounter seen by the
    /// play camera first and then from the side: it notices the hero, charges, swings, takes the last blow, falls and turns to dust.
    /// </summary>
    internal static class GoblinCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxgoblin", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            if (world == null || world.Motor == null || cam == null || EnemyBrain.Active.Count == 0)
            {
                Debug.LogError("Goblin capture requires the valley, the hero and at least one goblin.");
                Application.Quit(1);
                yield break;
            }

            var brain = EnemyBrain.Active[0];
            var actor = brain.GetComponent<GoblinActor>();
            var hero = world.Motor;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            Debug.Log($"Goblin: {EnemyBrain.Active.Count} no vale, {brain.DisplayName}, vida {brain.Health.Max}, altura {Height(actor):F2} m, arma {brain.Weapon?.Name}");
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
            actor.Held = (GoblinActor.Motion.Idle, 0.12f);
            var views = new[] { (-24f, 1.05f, 3.2f, 0.72f, 34f), (205f, 1.25f, 3.2f, 0.72f, 34f), (-18f, 1.15f, 1.55f, 1.10f, 34f), (78f, 1.0f, 3.2f, 0.72f, 34f) };
            for (var i = 0; i < views.Length; i++)
            {
                var (yaw, height, distance, target, fov) = views[i];
                Look(yaw, height, distance, target, fov);
                yield return null;
                yield return Shot("retrato-" + (i + 1));
            }

            var others = new EnemyBrain[3];
            for (var i = 0; i < 3; i++)
            {
                others[i] = GoblinCamp.Spawn(t.parent, world.WorldAt(feet.x - world.Origin.x + -(i + 1) * 1.15f, feet.z - world.Origin.z - (i + 1) * 0.2f, 0.02f), 160f, null, (EnemyTier)(i + 1));
                others[i].enabled = false;
                others[i].GetComponent<GoblinActor>().Held = (GoblinActor.Motion.Idle, 0.2f * (i + 1));
            }

            var side = feet + new Vector3(-1.75f, 0.75f, -0.3f);
            cam.transform.SetPositionAndRotation(side + new Vector3(-0.6f, 0.5f, -5.4f), Quaternion.LookRotation(new Vector3(0.6f, -0.5f, 5.4f)));
            cam.fieldOfView = 36f;
            yield return null;
            yield return Shot("tiers");
            foreach (var other in others) Object.Destroy(other.gameObject);

            foreach (GoblinActor.Motion motion in System.Enum.GetValues(typeof(GoblinActor.Motion)))
            {
                Look(52f, 0.95f, 4.3f, 0.70f, 36f);
                for (var i = 0; i < 6; i++)
                {
                    var loop = motion <= GoblinActor.Motion.Run || motion == GoblinActor.Motion.Stun || motion == GoblinActor.Motion.Sleep;
                    actor.Held = (motion, loop ? i / 6f : i / 5f);
                    yield return null;
                    yield return Shot(motion + "-" + (i + 1));
                }
            }

            // The encounter, with the game's own camera, senses and timing.
            actor.Held = null;
            cam.fieldOfView = fovWas;
            hud.enabled = true;
            var controller = hero.GetComponent<CharacterController>();
            controller.enabled = false;
            var south = Quaternion.Euler(0f, 160f, 0f) * Vector3.forward;
            var stand = feet + south * 7.5f;
            hero.transform.SetPositionAndRotation(world.WorldAt(stand.x - world.Origin.x, stand.z - world.Origin.z, 0.05f), Quaternion.LookRotation(-south));
            controller.enabled = true;
            hero.CameraRig.enabled = true;
            hero.CameraRig.Face(Quaternion.LookRotation(-south).eulerAngles.y);
            brain.enabled = true;
            var life = hero.GetComponent<PlayerCharacter>().Health;
            float before = life.Current + life.Ward.Current;
            var shots = 0;
            var swung = false;
            var killed = false;
            for (var i = 0; i < 330; i++)
            {
                swung |= brain.IsWindingUp;
                if (i == 20) hero.CameraRig.enabled = false;
                if (i >= 20)
                {
                    // From the side: the play camera would keep the hero's back in front of the goblin.
                    var middle = Vector3.Lerp(hero.transform.position, t.position, 0.5f) + Vector3.up * 0.8f;
                    var gap = Vector3.Distance(hero.transform.position, t.position);
                    var eye = middle + Vector3.Cross(south, Vector3.up) * (3.4f + gap * 0.55f) + Vector3.up * 0.7f;
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye));
                }

                if (i == 190 && !brain.Health.IsDead)
                {
                    brain.Health.TakeDamage(5f, Element.None, direction: -south);
                    brain.Knockback(-south * 3.5f);
                }

                if (i == 215)
                {
                    brain.Health.TakeDamage(999f, Element.None, direction: -south);
                    killed = true;
                }

                yield return end;
                if (i % 10 == 0)
                {
                    ScreenCapture.CaptureScreenshot($"{stem}-luta-{++shots:D2}.png");
                    Debug.Log($"Luta {shots:D2}: {actor.Current} ciente={brain.IsAware} dist={Vector3.Distance(hero.transform.position, brain.transform.position):F2} herói={life.Current + life.Ward.Current}");
                }

                yield return null;
            }

            var hit = life.Current + life.Ward.Current < before;
            Debug.Log($"Goblin: golpeou={swung} acertou={hit} morreu={killed && brain.Health.IsDead} pó={actor.IsDust}");

            // Night: the eyes and the veins carry their own light.
            hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current.Clock.SetHour(22f);
            var sentry = GoblinCamp.Spawn(t.parent, feet, 160f, null, EnemyTier.Red);
            sentry.enabled = false;
            sentry.GetComponent<GoblinActor>().Held = (GoblinActor.Motion.Idle, 0.12f);
            t = sentry.transform;
            Look(-24f, 1.05f, 2.6f, 0.80f, 34f);
            for (var i = 0; i < 60; i++) yield return null;
            yield return Shot("noite");
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(swung && hit && actor.IsDust ? 0 : 1);
        }

        private static float Height(GoblinActor actor)
        {
            foreach (var t in actor.GetComponentsInChildren<Transform>())
                if (t.name == "broto") return t.position.y - actor.transform.position.y;
            return 0f;
        }
    }
}
