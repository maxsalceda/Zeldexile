using System.Collections;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot geleca.png -zxslime": the Geleca do Aguapé in the built game. geleca-retrato-1..4 are close views,
    /// geleca-margem the group on its shore, geleca-tiers the four waters, geleca-[motion]-1..6 each motion,
    /// geleca-luta-01.. a real encounter seen from the side (it starts, hops in, gathers, leaps, clings and drinks
    /// five points of life, jumps back, bursts),
    /// geleca-poente-1..4 one running into the ground at sunset, geleca-noite the empty shore and
    /// geleca-aurora-1..3 it welling up again. It exits with code 1 if the Geleca does not hop, leap, hit, burst,
    /// cling, drink, let go, if more (or fewer) than two of four cling together, if it does not leave at night or come back by day, or if any pool is far from the water.
    /// </summary>
    internal static class GelecaCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxslime", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var all = EnemyBrain.Active.FindAll(e => e.Family == EnemyFamily.Slime && RegionWorld.At(e.transform.position) == world);
            if (world == null || world.Motor == null || cam == null || all.Count == 0)
            {
                Debug.LogError("Geleca capture requires the valley, the hero and at least one Geleca do Aguapé.");
                Application.Quit(1);
                yield break;
            }

            // Every one of them must stand on the strip beside the water.
            var ashore = true;
            foreach (var one in all)
            {
                var p = one.transform.position - world.Origin;
                var s = world.Terrain.Sample(p.x, p.z);
                var water = Mathf.Min(s.LakeDistance, s.StreamDistance);
                Debug.Log($"Geleca em ({p.x:F0}, {p.z:F0}): {water:F1} m da água, {one.transform.parent.name}");
                ashore &= GelecaSites.IsShore(s);
            }

            var brain = all[0];
            var actor = brain.GetComponent<GelecaActor>();
            var hero = world.Motor;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            Debug.Log($"Geleca: {all.Count} no vale, {brain.DisplayName}, vida {brain.Health.Max}, ataque {brain.Attack}, em {brain.transform.position}");
            foreach (var other in new System.Collections.Generic.List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            hud.enabled = false;
            hero.CameraRig.enabled = false;
            var controller = hero.GetComponent<CharacterController>();
            var feet = brain.transform.position;
            var t = brain.transform;

            // The side of the land: the camera stands there, so the water is behind the Geleca.
            var land = 0f;
            var best = -999f;
            for (var k = 0; k < 16; k++)
            {
                var a = k * 22.5f;
                var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 7f;
                var s = world.Terrain.Sample(feet.x - world.Origin.x + d.x, feet.z - world.Origin.z + d.z);
                var dry = s.Water != Zeldexile.Domain.Regions.WaterKind.None ? -5f : Mathf.Min(Mathf.Min(s.LakeDistance, s.StreamDistance), 20f) - s.Cliff * 30f;
                if (dry > best) { best = dry; land = a; }
            }

            t.rotation = Quaternion.Euler(0f, land, 0f);
            // The hero waits out of every frame, near enough for the grass to stay.
            void Aside()
            {
                controller.enabled = false;
                var wait = feet + Quaternion.Euler(0f, land + 100f, 0f) * Vector3.forward * 20f - world.Origin;
                hero.transform.position = world.WorldAt(wait.x, wait.z, 0.05f);
            }

            Aside();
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
            actor.Held = (GelecaActor.Motion.Rest, 0.25f);
            var views = new[] { (-22f, 0.55f, 2.3f, 0.26f, 34f), (200f, 0.8f, 2.6f, 0.26f, 34f), (-12f, 0.42f, 1.25f, 0.28f, 34f), (84f, 0.5f, 2.4f, 0.26f, 34f) };
            for (var i = 0; i < views.Length; i++)
            {
                var (yaw, height, distance, target, fov) = views[i];
                Look(yaw, height, distance, target, fov);
                yield return null;
                yield return Shot("retrato-" + (i + 1));
            }

            // The group where it lives, with the water behind it.
            foreach (var one in all) one.GetComponent<GelecaActor>().Held = (GelecaActor.Motion.Rest, 0.25f);
            Look(12f, 2.6f, 8.5f, 0.3f, 42f);
            yield return null;
            yield return Shot("margem");
            foreach (var one in all) if (one != brain) one.GetComponent<GelecaActor>().Held = null;

            var across = Quaternion.Euler(0f, land + 90f, 0f) * Vector3.forward;
            var others = new EnemyBrain[3];
            for (var i = 0; i < 3; i++)
            {
                var spot = feet + across * ((i + 1) * 1.15f) - world.Origin;
                others[i] = GelecaPools.Spawn(t.parent, world.WorldAt(spot.x, spot.z, 0.02f), land, null, (EnemyTier)(i + 1));
                others[i].enabled = false;
                others[i].GetComponent<GelecaActor>().Held = (GelecaActor.Motion.Rest, 0.2f * (i + 1));
            }

            var middle = feet + across * 1.7f + Vector3.up * 0.3f;
            var eye = middle + Quaternion.Euler(0f, land, 0f) * Vector3.forward * 5.4f + Vector3.up * 0.7f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye));
            cam.fieldOfView = 36f;
            yield return null;
            yield return Shot("tiers");
            foreach (var other in others) Object.Destroy(other.gameObject);

            foreach (GelecaActor.Motion motion in System.Enum.GetValues(typeof(GelecaActor.Motion)))
            {
                Look(64f, 0.55f, 3.4f, 0.32f, 36f);
                for (var i = 0; i < 6; i++)
                {
                    var loop = motion == GelecaActor.Motion.Rest || motion == GelecaActor.Motion.Stun;
                    actor.Held = (motion, loop ? i / 6f : i / 5f);
                    yield return null;
                    yield return Shot(motion + "-" + (i + 1));
                }
            }

            // The encounter, with the game's own senses and timing.
            actor.Held = null;
            cam.fieldOfView = fovWas;
            hud.enabled = true;
            var inland = Quaternion.Euler(0f, land, 0f) * Vector3.forward;

            void Stand(float metres)
            {
                controller.enabled = false;
                var stand = t.position + inland * metres;
                hero.transform.SetPositionAndRotation(world.WorldAt(stand.x - world.Origin.x, stand.z - world.Origin.z, 0.05f), Quaternion.LookRotation(-inland));
                controller.enabled = true;
            }

            Stand(6f);
            brain.enabled = true;
            var life = hero.GetComponent<PlayerCharacter>().Health;
            float before = life.Current + life.Ward.Current;
            var shots = 0;
            bool started = false, hopped = false, leapt = false, killed = false, clung = false, released = false, counted = false;
            float lifeLow = before, lifeAtLatch = -1f, lifeAfterLatch = before;
            brain.Noticed += () => started = true;
            brain.Released += () => released = true;
            for (var i = 0; i < 420; i++)
            {
                hopped |= actor.Current == GelecaActor.Motion.Hop && brain.Stride.sqrMagnitude > 0.5f;
                leapt |= actor.Current == GelecaActor.Motion.Lunge;
                var lifeNow = life.Current + life.Ward.Current;
                // What the leap took is counted apart from what the first clinging drank.
                if (brain.IsLatched && !clung) lifeAtLatch = lifeAfterLatch = lifeNow;
                // The last sip falls on the frame it lets go, so that frame still counts.
                if (clung && !counted) lifeAfterLatch = Mathf.Min(lifeAfterLatch, lifeNow);
                counted |= released;
                if (!clung) lifeLow = Mathf.Min(lifeLow, lifeNow);
                clung |= brain.IsLatched;
                middle = Vector3.Lerp(hero.transform.position, t.position, 0.5f) + Vector3.up * 0.6f;
                var gap = Vector3.Distance(hero.transform.position, t.position);
                eye = middle + Vector3.Cross(inland, Vector3.up) * (3.2f + gap * 0.6f) + Vector3.up * 0.7f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye));

                if (i == 345 && !brain.Health.IsDead)
                {
                    brain.Health.TakeDamage(999f, Element.None, direction: -inland);
                    killed = true;
                }

                yield return end;
                if (i % 10 == 0 || i > 345 && i < 357 && i % 3 == 0)
                {
                    ScreenCapture.CaptureScreenshot($"{stem}-luta-{++shots:D2}.png");
                    Debug.Log($"Luta {shots:D2}: {actor.Current} ciente={brain.IsAware} dist={gap:F2} herói={life.Current + life.Ward.Current} grudada={brain.IsLatched}");
                }

                yield return null;
            }

            var hit = lifeLow < before;
            var burst = killed && brain.Health.IsDead && actor.IsGone;
            var drank = lifeAtLatch - lifeAfterLatch;

            // Four at once: never more than two on the hero.
            Stand(0f);
            var crowd = new System.Collections.Generic.List<EnemyBrain>();
            for (var i = 0; i < 4; i++)
            {
                var spot = hero.transform.position + Quaternion.Euler(0f, land - 60f + i * 40f, 0f) * Vector3.forward * 2.4f - world.Origin;
                var one = GelecaPools.Spawn(t.parent, world.WorldAt(spot.x, spot.z, 0.05f), land + 180f, hero.transform, EnemyTier.Red);
                one.Health.SetMax(9999f, true);
                crowd.Add(one);
            }

            var together = 0;
            for (var i = 0; i < 420; i++)
            {
                if (life.Current < life.Max * 0.5f) life.SetMax(life.Max, true);
                var now = crowd.FindAll(c => c.IsLatched).Count;
                middle = hero.transform.position + Vector3.up * 0.7f;
                eye = middle + inland * 4.2f + Vector3.up * 1.3f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye));
                yield return end;
                if (now > together || i % 70 == 69) ScreenCapture.CaptureScreenshot($"{stem}-grupo-{i:D3}-{now}.png");
                together = Mathf.Max(together, now);
                yield return null;
            }

            foreach (var one in crowd) Object.Destroy(one.gameObject);

            // Sunset: a fresh one runs into the ground, the shore is empty at night, and it wells up at sunrise.
            hud.enabled = false;
            Aside();
            var sky = Zeldexile.World.Atmosphere.AtmosphereController.Current;
            sky.Clock.SetHour(17.9f);
            var late = GelecaPools.Spawn(t.parent, feet, land, null, EnemyTier.Red);
            var lateBody = late.GetComponent<GelecaActor>();
            t = late.transform;
            Look(-22f, 0.6f, 2.6f, 0.22f, 34f);
            for (var i = 0; i < 20; i++) yield return null;
            sky.Clock.SetHour(18.05f);
            for (var i = 0; i < 4; i++)
            {
                for (var k = 0; k < 11; k++) yield return null;
                yield return Shot("poente-" + (i + 1));
            }

            for (var i = 0; i < 30; i++) yield return null;
            var left = lateBody.IsAway && !EnemyBrain.Active.Contains(late);
            foreach (var one in all) left &= one.Health.IsDead || one.GetComponent<GelecaActor>().IsAway;
            sky.Clock.SetHour(22f);
            Look(12f, 2.6f, 8.5f, 0.3f, 42f);
            for (var i = 0; i < 40; i++) yield return null;
            yield return Shot("noite");

            sky.Clock.SetHour(6.05f);
            Look(-22f, 0.6f, 2.6f, 0.22f, 34f);
            for (var i = 0; i < 3; i++)
            {
                for (var k = 0; k < 13; k++) yield return null;
                yield return Shot("aurora-" + (i + 1));
            }

            for (var i = 0; i < 30; i++) yield return null;
            var back = !lateBody.IsAway && EnemyBrain.Active.Contains(late);
            Debug.Log($"Geleca: na_margem={ashore} assustou={started} pulou={hopped} saltou={leapt} acertou={hit} grudou={clung} sugou={drank:F1} soltou={released} grudadas_juntas={together} estourou={burst} sumiu_de_noite={left} voltou_de_dia={back}");
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(ashore && hopped && leapt && hit && clung && drank >= 4.5f && drank <= 5.5f && released && together == GelecaSites.MaxClinging && burst && left && back ? 0 : 1);
        }
    }
}
