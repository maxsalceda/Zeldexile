using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot vale.png -zxvale": what the people and animals of the valley left in it. One image of every site
    /// (vale-NN-Kind), the market and the rest at dusk and at night, the birds (vale-ave-*), the canaries taking wing
    /// (vale-revoada-1..6), butterflies and fireflies. It exits with code 1 if a site is missing, the birds do not fly
    /// from the hero or do not come back, or no firefly or butterfly is born.
    /// "-zxlocal Market,Pier" shows only the sites of those kinds, from four sides.
    /// </summary>
    internal static class ValleyCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxvale", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            if (cam == null || world == null)
            {
                Debug.LogError("Valley capture requires the valley.");
                Application.Quit(1);
                yield break;
            }

            var args = System.Environment.GetCommandLineArgs();
            var only = System.Array.IndexOf(args, "-zxlocal") is var found && found >= 0 && found + 1 < args.Length ? args[found + 1] : null;
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            Object.FindAnyObjectByType<UI.GameHud>().enabled = false;
            world.Motor.CameraRig.enabled = false;
            var sky = World.Atmosphere.AtmosphereController.Current;
            sky.Set(10f, WeatherKind.Clear);
            Time.captureFramerate = 60;
            var end = new WaitForEndOfFrame();
            var failed = false;

            IEnumerator Shot(string name, int settle)
            {
                for (var i = 0; i < settle; i++) yield return null;
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            // From metres in front of a site, turned around it, looking at a point above its ground.
            void Look(ValleySite site, float distance, float around, float up, float at, float fov)
            {
                var target = world.WorldAt(site.U, site.V, at);
                var eye = target + Quaternion.Euler(0f, site.Yaw + around, 0f) * Vector3.forward * distance;
                var ground = world.WorldAt(eye.x - world.Origin.x, eye.z - world.Origin.z).y;
                eye.y = Mathf.Max(ground, world.Origin.y) + up;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                cam.fieldOfView = fov;
            }

            static float Distance(ValleySite s) => Mathf.Max(5f, s.Clearing * 1.25f + 2f);

            var sites = ValleySites.Of(world.Data.id);
            var index = 0;
            foreach (var site in sites)
            {
                index++;
                if (only != null && System.Array.IndexOf(only.Split(','), site.Kind.ToString()) < 0) continue;
                if (only != null)
                {
                    foreach (var turn in new[] { 0, 90, 180, 270 })
                    {
                        Look(site, Distance(site), turn + 20f, 2.2f, 1.2f, 50f);
                        yield return Shot($"{index:00}-{site.Kind}-{turn}", 10);
                    }
                    Look(site, Distance(site) * 0.55f, -15f, 1.7f, 1.0f, 50f);
                    yield return Shot($"{index:00}-{site.Kind}-perto", 4);
                    continue;
                }
                if ((site.Kind == ValleySiteKind.Lamp || site.Kind == ValleySiteKind.Owl || site.Kind == ValleySiteKind.Signpost) && index % 4 != 0) continue;
                if (site.Kind == ValleySiteKind.RisingHand) Look(site, 8f, 158f, 2.0f, 1.4f, 60f);
                else Look(site, Distance(site), 22f, 2.3f, 1.3f, 50f);
                yield return Shot($"{index:00}-{site.Kind}", 10);
            }
            if (only != null) { Application.Quit(0); yield break; }

            var market = sites[3];
            var rest = sites[2];
            foreach (var (name, hour) in new[] { ("tarde", 17.7f), ("noite", 21.5f) })
            {
                sky.Set(hour, WeatherKind.Clear);
                Look(market, 13f, 18f, 2.6f, 1.6f, 52f);
                yield return Shot("feira-" + name, 60);
                Look(rest, 13f, 14f, 2.6f, 1.4f, 52f);
                yield return Shot("pouso-" + name, 20);
            }

            // Birds. Each flock from below and behind, close enough to see the wings.
            sky.Set(9.5f, WeatherKind.Clear);
            var birds = System.Array.Find(Object.FindObjectsByType<ValleyBirds>(), b => b.World == world);
            if (birds == null || birds.Flocks.Count == 0) { Debug.LogError("No birds."); failed = true; }
            else
            {
                var done = new HashSet<ValleyBirds.Species>();
                foreach (var flock in birds.Flocks)
                {
                    if (!done.Add(flock.Kind)) continue;
                    for (var i = 1; i <= 3; i++)
                    {
                        // Let the flock be drawn first: it only moves while something can see it.
                        cam.transform.position = flock.Waiting ? flock.Home + new Vector3(3f, 1.2f, 5f) : flock.Home + Vector3.up * 5f;
                        for (var k = 0; k < (i == 1 ? 40 : 9); k++) yield return null;
                        var at = flock.Middle;
                        var away = flock.Kind == ValleyBirds.Species.Urubu ? new Vector3(5f, -5f, 7f) : flock.Kind == ValleyBirds.Species.Maritaca ? new Vector3(3.4f, -1.6f, 4f)
                            : flock.Kind == ValleyBirds.Species.Garca ? new Vector3(2.2f, 0.35f, 2.6f) : new Vector3(0.7f, 0.4f, 0.8f);
                        yield return null;
                        at = flock.Middle;
                        cam.transform.SetPositionAndRotation(at + away, Quaternion.LookRotation(-away));
                        cam.fieldOfView = 42f;
                        yield return end;
                        ScreenCapture.CaptureScreenshot($"{stem}-ave-{flock.Kind}-{i}.png");
                        yield return null;
                    }
                }

                // The hero walks up to the canaries of the market.
                var canaries = birds.Flocks.Find(f => f.Kind == ValleyBirds.Species.Canario);
                var hero = world.Player.transform;
                void Stand(Vector3 p)
                {
                    var body = hero.GetComponent<CharacterController>();
                    if (body != null) body.enabled = false;
                    hero.position = p;
                    if (body != null) body.enabled = true;
                }
                var spot = canaries.Home - world.Origin;
                Stand(world.WorldAt(spot.x - 1.5f, spot.z - 6.5f, 0.1f));
                var view = canaries.Home + new Vector3(4.2f, 1.3f, -5f);
                cam.transform.SetPositionAndRotation(view, Quaternion.LookRotation(canaries.Home + Vector3.up * 1.8f - view));
                cam.fieldOfView = 55f;
                for (var i = 1; i <= 6; i++) yield return Shot("revoada-" + i, i == 1 ? 8 : 11);
                if (!canaries.Aloft) { Debug.LogError("The canaries did not fly from the hero."); failed = true; }
                Stand(world.SpawnPoint);
                for (var i = 0; i < 60 * 45 && canaries.Aloft; i++) yield return null;
                if (canaries.Aloft) { Debug.LogError("The canaries did not come back."); failed = true; }
                yield return Shot("volta", 30);
            }

            // Butterflies over the flowers, fireflies at the edge of the woods, by the lake and in the meadow.
            var swarms = System.Array.Find(Object.FindObjectsByType<MeadowSwarms>(), s => s.World == world);
            void From(float u, float v, float toU, float toV, float up)
            {
                var eye = world.WorldAt(u, v, up);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(world.WorldAt(toU, toV, up * 0.6f) - eye));
                cam.fieldOfView = 55f;
            }
            foreach (var (name, u, v, toU, toV) in new[] { ("prado", 470f, 420f, 482f, 436f), ("bosque", 172f, 590f, 160f, 606f) })
            {
                From(u, v, toU, toV, 1.3f);
                yield return Shot("borboletas-" + name, 70);
                yield return Shot("borboletas-" + name + "-2", 20);
            }
            sky.Set(21.5f, WeatherKind.Clear);
            // The nearest gatherings to the entrance, from the way a traveller sees them, and one open view of the night.
            var foci = swarms != null ? swarms.Foci : new System.Collections.Generic.List<FireflyFocus>();
            foci.Sort((a, b) => ((a.U - 500f) * (a.U - 500f) + (a.V - 116f) * (a.V - 116f)).CompareTo((b.U - 500f) * (b.U - 500f) + (b.V - 116f) * (b.V - 116f)));
            for (var i = 0; i < Mathf.Min(3, foci.Count); i++)
            {
                From(foci[i].U - 9f, foci[i].V - 9f, foci[i].U, foci[i].V, 2f);
                yield return Shot("vagalumes-foco-" + (i + 1), 130);
            }
            From(470f, 420f, 482f, 436f, 1.7f);
            yield return Shot("vagalumes-prado", 130);
            if (swarms == null || swarms.Butterflies == 0 || swarms.Fireflies == 0) { Debug.LogError("No butterflies or fireflies."); failed = true; }
            else Debug.Log($"Vale: {swarms.Butterflies} borboletas e {swarms.Fireflies} vaga-lumes ao redor da câmera, {foci.Count} focos no vale");

            // Cost of the busiest place, by day and by night.
            Time.captureFramerate = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            foreach (var (name, hour) in new[] { ("dia", 10f), ("noite", 21.5f) })
            {
                sky.Set(hour, WeatherKind.Clear);
                Stand0(world, market);
                Look(market, 13f, 18f, 2.6f, 1.6f, 52f);
                for (var i = 0; i < 120; i++) yield return null;
                var times = new List<float>();
                for (var i = 0; i < 900; i++)
                {
                    yield return null;
                    times.Add(Time.unscaledDeltaTime * 1000f);
                }
                times.Sort();
                Debug.Log($"Vale: feira de {name}, quadro mediano {times[450]:F3} ms, p95 {times[855]:F3} ms ({Screen.width}x{Screen.height})");
            }
            Application.Quit(failed ? 1 : 0);
        }

        private static void Stand0(RegionWorld world, ValleySite site)
        {
            var hero = world.Player.transform;
            var body = hero.GetComponent<CharacterController>();
            if (body != null) body.enabled = false;
            hero.position = world.WorldAt(site.U, site.V + 1f, 0.1f);
            if (body != null) body.enabled = true;
        }
    }
}
