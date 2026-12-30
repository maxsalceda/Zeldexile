using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot f.png -zxflamirubu": the Flamirubu in the built game. f-retrato-1..4 are close views, f-tiers the four
    /// plumages, f-margem-1..7 each flock on its shore, f-[Clip]-1..6 each motion, f-luta-01.. a real encounter (it cries,
    /// runs in, pecks, is guarded, falls and turns to dust), f-poente-1..5 the flock flying off at sunset, f-noite the
    /// empty shore and f-aurora-1..5 the landing. It exits with code 1 if a flock is not beside the water, if the
    /// others of the flock do not come too, if it does not run faster than the hero's jog, if a peck takes no life, if
    /// more than two peck at once, if it does not turn to dust, does not leave at night or does not come back by day.
    /// "-zxparte modelo,clipes,luta,noite" runs only those parts.
    /// </summary>
    internal static class FlamirubuCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxflamirubu", Sequence);

        private static bool Wants(string part)
        {
            var args = System.Environment.GetCommandLineArgs();
            var i = System.Array.IndexOf(args, "-zxparte");
            return i < 0 || i + 1 >= args.Length || System.Array.IndexOf(args[i + 1].Split(','), part) >= 0;
        }

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var all = EnemyBrain.Active.FindAll(e => e.Family == EnemyFamily.Flamirubu && RegionWorld.At(e.transform.position) == world);
            if (world == null || world.Motor == null || cam == null || all.Count == 0)
            {
                Debug.LogError("Flamirubu capture requires the valley, the hero and at least one Flamirubu.");
                Application.Quit(1);
                yield break;
            }

            var fails = new List<string>();
            var hero = world.Motor;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            var clock = AtmosphereController.Current.Clock;
            clock.SetHour(10f);
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            hud.enabled = false;
            hero.CameraRig.enabled = false;
            Time.captureFramerate = 30;
            var end = new WaitForEndOfFrame();
            var fovWas = cam.fieldOfView;

            IEnumerator Shot(string name)
            {
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            void Aim(Vector3 from, Vector3 at, float fov)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.fieldOfView = fov;
            }

            Vector3 Ground(Vector3 p) => world.WorldAt(p.x - world.Origin.x, p.z - world.Origin.z, 0.05f);

            void Put(Vector3 p, Vector3 facing)
            {
                var body = hero.GetComponent<CharacterController>();
                body.enabled = false;
                hero.transform.SetPositionAndRotation(Ground(p), Quaternion.LookRotation(facing));
                body.enabled = true;
            }

            var sites = FlamirubuSites.Of(world.Data.id);
            var expected = 0;
            foreach (var site in sites) expected += site.Count;
            if (all.Count != expected) fails.Add($"nasceram {all.Count} de {expected}");
            foreach (var bird in all)
            {
                var s = world.Terrain.Sample(bird.Home.x - world.Origin.x, bird.Home.z - world.Origin.z);
                if (Mathf.Min(s.LakeDistance, s.StreamDistance) > GelecaSites.ShoreFar + 0.5f) fails.Add("longe da água: " + bird.Home);
            }

            Debug.Log($"Flamirubu: {all.Count} no vale, vida {all[0].Health.Max}, bicada {all[0].Attack}, corrida {all[0].MaxGroundSpeed / 1.4f:F1} m/s");

            // The studio is the flock with the most room around it.
            var flock = all.FindAll(b => b.Group == FlamirubuSites.FirstGroup);
            var brain = flock[0];
            var actor = brain.GetComponent<FlamirubuActor>();
            var t = brain.transform;
            var feet = t.position;

            void Look(float yaw, float height, float distance, float target, float fov)
            {
                var at = t.position + Vector3.up * target;
                Aim(at + Quaternion.Euler(0f, t.eulerAngles.y + yaw, 0f) * Vector3.forward * distance + Vector3.up * (height - target), at, fov);
            }

            if (Wants("modelo"))
            {
                Put(all[^1].Home, Vector3.forward);
                actor.Held = (FlamirubuActor.Motion.Idle, 0f);
                var views = new[] { (-28f, 1.35f, 4.4f, 0.95f, 34f), (205f, 1.5f, 4.4f, 0.95f, 34f), (-24f, 1.6f, 1.6f, 1.5f, 34f), (84f, 1.2f, 4.4f, 0.95f, 34f) };
                for (var i = 0; i < views.Length; i++)
                {
                    var (yaw, height, distance, target, fov) = views[i];
                    Look(yaw, height, distance, target, fov);
                    for (var k = 0; k < 6; k++) yield return null;
                    yield return Shot("retrato-" + (i + 1));
                }

                var others = new List<EnemyBrain>();
                for (var i = 0; i < 3; i++)
                {
                    var o = FlamirubuFlock.Spawn(t.parent, Ground(feet + t.right * ((i + 1) * 1.7f)), t.eulerAngles.y, null, (EnemyTier)(i + 1));
                    o.enabled = false;
                    o.GetComponent<FlamirubuActor>().Held = (i == 0 ? FlamirubuActor.Motion.Guard : i == 1 ? FlamirubuActor.Motion.Cry : FlamirubuActor.Motion.Idle, i == 1 ? 0.45f : 0.2f * i);
                    others.Add(o);
                }

                var middle = feet + t.right * 2.6f + Vector3.up;
                Aim(middle + t.forward * 7.5f + Vector3.up * 0.7f, middle, 38f);
                yield return null;
                yield return Shot("tiers");
                foreach (var o in others) Object.Destroy(o.gameObject);
                actor.Held = null;

                for (var i = 0; i < sites.Count; i++)
                {
                    var birds = all.FindAll(b => b.Group == FlamirubuSites.FirstGroup + i);
                    if (birds.Count == 0) continue;
                    var c = Vector3.zero;
                    foreach (var b in birds) c += b.transform.position / birds.Count;
                    // From the side where the land is highest over the water: the shore behind the birds.
                    var from = c;
                    var best = float.MinValue;
                    for (var a = 0; a < 12; a++)
                    {
                        var p = Ground(c + Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward * 9f);
                        var clear = !Physics.Linecast(p + Vector3.up * 2.2f, c + Vector3.up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        var score = Mathf.Min(p.y - c.y, 2f) + (clear ? 5f : 0f);
                        if (score > best) { best = score; from = p; }
                    }

                    Put(from + (from - c).normalized * 6f, c - from);
                    Aim(from + Vector3.up * 2.4f, c + Vector3.up * 0.7f, 48f);
                    for (var k = 0; k < 40; k++) yield return null;
                    yield return Shot("margem-" + (i + 1));
                }
            }

            if (Wants("clipes"))
            {
                Put(feet + t.forward * 30f, -t.forward);
                foreach (FlamirubuActor.Motion motion in System.Enum.GetValues(typeof(FlamirubuActor.Motion)))
                {
                    Look(66f, 1.1f, 6.2f, 0.95f, 34f);
                    var loop = motion is FlamirubuActor.Motion.Idle or FlamirubuActor.Motion.Guard or FlamirubuActor.Motion.Walk or FlamirubuActor.Motion.Run or FlamirubuActor.Motion.Stun or FlamirubuActor.Motion.Fly;
                    for (var i = 0; i < 6; i++)
                    {
                        actor.Held = (motion, loop ? i / 6f : i / 5f);
                        yield return null;
                        yield return Shot(motion + "-" + (i + 1));
                    }
                }

                actor.Held = null;
            }

            var life = hero.GetComponent<PlayerCharacter>().Health;
            if (Wants("luta"))
            {
                hud.enabled = true;
                cam.fieldOfView = fovWas;
                // Inland of the flock, on open ground.
                var land = Vector3.forward;
                var most = float.MinValue;
                for (var a = 0; a < 16; a++)
                {
                    var d = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
                    var p = Ground(feet + d * 11f);
                    var s = world.Terrain.Sample(p.x - world.Origin.x, p.z - world.Origin.z);
                    var score = Mathf.Min(s.LakeDistance, s.StreamDistance) - Mathf.Abs(p.y - feet.y) * 2f;
                    if (score > most) { most = score; land = d; }
                }

                Put(feet + land * 11f, -land);
                foreach (var b in flock) b.transform.rotation = Quaternion.LookRotation(land);
                foreach (var b in flock) b.enabled = true;
                int cries = 0, pecks = 0, hits = 0, atOnce = 0, shots = 0;
                var fastest = 0f;
                foreach (var b in flock)
                {
                    b.Noticed += () => cries++;
                    b.Attacked += () => pecks++;
                }

                var pool = life.Current + life.Ward.Current;
                var start = pool;
                var killed = false;
                for (var i = 0; i < 420; i++)
                {
                    var pressing = 0;
                    foreach (var b in flock)
                    {
                        if (b.IsWindingUp) pressing++;
                        fastest = Mathf.Max(fastest, b.Stride.magnitude);
                    }

                    atOnce = Mathf.Max(atOnce, pressing);
                    var now = life.Current + life.Ward.Current;
                    if (now < pool - 0.5f) hits++;
                    pool = now;
                    // The hero does not fall before the encounter ends.
                    if (life.Current < life.Max * 0.35f) { life.Heal(life.Max); pool = life.Current + life.Ward.Current; }
                    if (i == 300)
                    {
                        brain.Health.TakeDamage(9999f, Element.None, direction: hero.transform.position - t.position);
                        killed = true;
                    }

                    var focus = i >= 300 ? t.position : Vector3.Lerp(hero.transform.position, t.position, 0.5f);
                    var gap = Vector3.Distance(hero.transform.position, t.position);
                    var eye = focus + Vector3.up * 1.9f + Vector3.Cross(land, Vector3.up) * (4.2f + gap * 0.55f);
                    Aim(eye, focus + Vector3.up * 0.8f, fovWas);
                    yield return end;
                    if (i % 10 == 0)
                    {
                        ScreenCapture.CaptureScreenshot($"{stem}-luta-{++shots:D2}.png");
                        Debug.Log($"Luta {shots:D2}: {actor.Current} dist={gap:F2} vida={now} bicadas={pecks} acertos={hits}");
                    }

                    yield return null;
                }

                var aware = flock.FindAll(b => b.IsAware || b.Health.IsDead).Count;
                Debug.Log($"Flamirubu: gritos={cries} bicadas={pecks} acertos={hits} ao mesmo tempo={atOnce} mais rápido={fastest:F1} m/s do bando={aware}/{flock.Count} pó={actor.IsDust}");
                if (cries < flock.Count) fails.Add("nem todo o bando reagiu");
                if (pecks == 0 || hits == 0) fails.Add("nenhuma bicada tirou vida");
                if (fastest < 4.5f) fails.Add("corrida lenta");
                if (atOnce > 2) fails.Add("mais de duas bicadas ao mesmo tempo");
                if (!killed || !actor.IsDust) fails.Add("não virou pó");
                foreach (var b in flock) b.enabled = false;
            }

            if (Wants("noite"))
            {
                hud.enabled = false;
                // Another flock, untouched by the fight.
                var birds = all.FindAll(b => b.Group == FlamirubuSites.FirstGroup + 2);
                var c = Vector3.zero;
                foreach (var b in birds) c += b.transform.position / birds.Count;
                Put(c + Vector3.back * 60f, Vector3.forward);
                foreach (var b in birds) b.enabled = true;
                var bodies = birds.ConvertAll(b => b.GetComponent<FlamirubuActor>());
                var eye = Ground(c + Vector3.back * 13f) + Vector3.up * 2.6f;

                Vector3 Middle()
                {
                    var m = Vector3.zero;
                    foreach (var b in bodies) m += b.Visual.position / bodies.Count;
                    return m;
                }

                IEnumerator Watch(string name, int frames)
                {
                    for (var i = 0; i < frames; i++)
                    {
                        Aim(eye, Vector3.Lerp(c, Middle(), 0.85f) + Vector3.up, 48f);
                        yield return null;
                        if (i % 24 == 12 && i / 24 < 9) yield return Shot($"{name}-{i / 24 + 1}");
                    }
                }

                clock.SetHour(17.95f);
                for (var i = 0; i < 10; i++) yield return null;
                clock.SetHour(18.01f);
                yield return Watch("poente", 300);
                if (bodies.Exists(b => !b.IsAway)) fails.Add("não foi embora ao pôr do sol");
                if (birds.Exists(b => b.enabled)) fails.Add("ainda pensa de noite");
                clock.SetHour(23f);
                Aim(eye, c + Vector3.up, 48f);
                for (var i = 0; i < 40; i++) yield return null;
                yield return Shot("noite");
                clock.SetHour(5.98f);
                for (var i = 0; i < 10; i++) yield return null;
                clock.SetHour(6.05f);
                yield return Watch("aurora", 300);
                if (bodies.Exists(b => b.IsAway || b.Flying != 0)) fails.Add("não voltou de dia");
                if (birds.Exists(b => !b.enabled)) fails.Add("voltou sem acordar");
                foreach (var b in birds)
                    if ((b.transform.position - b.Home).magnitude > 6f) fails.Add("pousou longe de casa");
            }

            foreach (var f in fails) Debug.LogError("Flamirubu: " + f);
            Debug.Log(fails.Count == 0 ? "Flamirubu: tudo certo" : $"Flamirubu: {fails.Count} falhas");
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(fails.Count == 0 ? 0 : 1);
        }
    }
}
