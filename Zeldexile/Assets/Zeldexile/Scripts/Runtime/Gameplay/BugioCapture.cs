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
    /// "-zxshot bugio.png -zxbugio": the Bugio Ruivo in the built game. "-zxparte" runs only some of its parts:
    /// modelo (close views, the four furs), clipes (every motion in six frames), formas (each form of the staff against the
    /// hero, in twelve frames, and whether its end meets the ground), luta (one Bugio and the hero, from the side: howl, pine
    /// cone, vault, forms, flip, dust), bando (three of them, with the game's own camera), lugares (each band in its woods, by
    /// day and at dusk) and noite. It exits with code 1 if a band is out of the woods, if a form does not reach or
    /// strikes the air above the ground, if the fight has fewer than four forms, repeats one in a row or misses the vault, the flip, the
    /// pine cone or the dust, or if two of a band go in at the same time.
    /// </summary>
    internal static class BugioCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxbugio", Sequence);

        private static bool Wants(string part)
        {
            var args = System.Environment.GetCommandLineArgs();
            var i = System.Array.IndexOf(args, "-zxparte");
            return i < 0 || i + 1 >= args.Length || System.Array.IndexOf(args[i + 1].Split(','), part) >= 0;
        }

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var all = EnemyBrain.Active.FindAll(e => e.Family == EnemyFamily.Bugio && RegionWorld.At(e.transform.position) == world);
            if (world == null || world.Motor == null || cam == null || all.Count == 0)
            {
                Debug.LogError("Bugio capture requires the valley, the hero and at least one Bugio Ruivo.");
                Application.Quit(1);
                yield break;
            }

            var fails = new List<string>();
            var hero = world.Motor;
            var life = hero.GetComponent<PlayerCharacter>().Health;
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

            Vector3 Ground(Vector3 p, float above = 0.05f) => world.WorldAt(p.x - world.Origin.x, p.z - world.Origin.z, above);

            void Put(Vector3 p, Vector3 facing)
            {
                var body = hero.GetComponent<CharacterController>();
                body.enabled = false;
                hero.transform.SetPositionAndRotation(Ground(p), Quaternion.LookRotation(facing));
                body.enabled = true;
            }

            void Heal()
            {
                if (life.Current < life.Max) life.Heal(life.Max);
            }

            var sites = BugioSites.Of(world.Data.id);
            foreach (var site in sites)
            {
                var s = world.Terrain.Sample(site.U, site.V);
                if (s.Jungle < 0.8f) fails.Add($"{site.Id} fora da mata ({s.Jungle:F2})");
            }

            // The training ground of the band by the western trail is the stage.
            var stage = world.WorldAt(sites[1].U, sites[1].V, 0.05f);
            foreach (var one in all)
                if ((one.Home - stage).sqrMagnitude < 100f) one.gameObject.SetActive(false);
            var south = Quaternion.Euler(0f, 160f, 0f) * Vector3.forward;
            var side = Vector3.Cross(Vector3.up, south);

            EnemyBrain Fresh(Vector3 at, float yaw, EnemyTier tier, bool awake)
            {
                var b = BugioTroop.Spawn(null, Ground(at), yaw, hero.transform, tier);
                b.enabled = awake;
                return b;
            }

            var brain = Fresh(stage, 160f, EnemyTier.Red, false);
            var actor = brain.GetComponent<BugioActor>();
            var t = brain.transform;
            Debug.Log($"[bugio] {all.Count} no vale, vida {brain.Health.Max}, ataque {brain.Attack}, corrida {brain.MaxGroundSpeed / 1.4f:F1} m/s");
            Put(stage + south * 30f, -south);

            void Look(float yaw, float height, float distance, float target, float fov)
            {
                var at = t.position + Vector3.up * target;
                Aim(at + Quaternion.Euler(0f, t.eulerAngles.y + yaw, 0f) * Vector3.forward * distance + Vector3.up * (height - target), at, fov);
            }

            if (Wants("modelo"))
            {
                actor.Held = (BugioActor.Motion.Idle, 0.12f);
                var views = new[] { (-26f, 1.3f, 4.2f, 0.95f, 34f), (205f, 1.4f, 4.2f, 0.95f, 34f), (-16f, 1.1f, 2.1f, 0.85f, 34f), (82f, 1.2f, 4.2f, 0.95f, 34f) };
                for (var i = 0; i < views.Length; i++)
                {
                    var (yaw, height, distance, target, fov) = views[i];
                    Look(yaw, height, distance, target, fov);
                    for (var k = 0; k < 4; k++) yield return null;
                    yield return Shot("retrato-" + (i + 1));
                }

                actor.Held = (BugioActor.Motion.Howl, 0.55f);
                Look(-30f, 1.4f, 4.2f, 1.1f, 34f);
                yield return null;
                yield return Shot("ronco");
                actor.Held = (BugioActor.Motion.Guard, 0.1f);
                var others = new List<EnemyBrain>();
                for (var i = 0; i < 3; i++)
                {
                    others.Add(Fresh(stage + side * ((i + 1) * 1.9f - 2.8f), 160f, (EnemyTier)(i + 1), false));
                    others[i].GetComponent<BugioActor>().Held = (i == 1 ? BugioActor.Motion.Idle : BugioActor.Motion.Guard, 0.2f * (i + 1));
                }

                t.position = Ground(stage - side * 2.8f);
                Aim(stage + south * 9f + Vector3.up * 1.9f, stage + Vector3.up * 0.9f, 40f);
                yield return null;
                yield return Shot("tiers");
                foreach (var other in others) Object.Destroy(other.gameObject);
                t.position = stage;
            }

            if (Wants("clipes"))
                foreach (BugioActor.Motion motion in System.Enum.GetValues(typeof(BugioActor.Motion)))
                {
                    Look(58f, 1.2f, 6.2f, 0.85f, 36f);
                    for (var i = 0; i < 6; i++)
                    {
                        actor.Held = (motion, i / 6f);
                        yield return null;
                        yield return Shot(motion + "-" + (i + 1));
                    }
                }

            actor.Held = null;
            brain.gameObject.SetActive(false);
            var facing = Quaternion.LookRotation(south).eulerAngles.y;

            if (Wants("formas"))
                foreach (var move in BugioStaff.All)
                {
                    var from = move.Form == StaffForm.Vault ? 4.6f : move.Form == StaffForm.Thrust ? 2.9f : move.Form == StaffForm.Taunt ? 4f : 2.1f;
                    var back = move.Form == StaffForm.Flip ? 0f : from * 0.5f;
                    Heal();
                    Put(stage + south * (from - back), -south);
                    var one = Fresh(stage - south * back, facing, EnemyTier.Red, true);
                    one.Heed(20f);
                    var height = 99f;
                    var due = false;
                    int contacts = 0, hits = 0;
                    var body = one.GetComponent<BugioActor>();
                    one.Landed += (contact, hit) =>
                    {
                        contacts++;
                        if (hit) hits++;
                        if (contact.Grounded) due = true;
                    };
                    yield return null;
                    var begun = one.transform.position;
                    one.Perform(move.Form);
                    var eye = stage + side * 6.4f + Vector3.up * 1.6f;
                    var frames = Mathf.CeilToInt(move.Seconds * 30f);
                    var moved = 0f;
                    for (int f = 0, n = 0; f < frames; f++)
                    {
                        Aim(eye, stage + Vector3.up * 0.95f, 40f);
                        if (one.Form == move.Form) moved = Vector3.Dot(one.transform.position - begun, one.transform.forward);
                        yield return end;
                        // The pose of the very frame of the contact.
                        if (due) height = body.StaffHeight();
                        due = false;
                        if (f >= n * frames / 12) ScreenCapture.CaptureScreenshot($"{stem}-forma-{move.Form}-{++n:D2}.png");
                        yield return null;
                    }

                    Debug.Log($"[bugio] {move.Form}: {contacts} contatos, {hits} acertos, ponta da vara a {height:F2} m do chão, andou {moved:F2} de {move.Travel:F2} m");
                    if (contacts != move.Contacts.Count) fails.Add($"{move.Form}: {contacts} contatos de {move.Contacts.Count}");
                    if (move.Contacts.Count > 0 && hits == 0) fails.Add($"{move.Form} não acertou o herói parado");
                    if (height < 90f && Mathf.Abs(height) > 0.35f) fails.Add($"{move.Form}: a vara bateu a {height:F2} m do chão");
                    Object.Destroy(one.gameObject);
                    for (var i = 0; i < 25; i++) yield return null;
                }

            hud.enabled = true;
            cam.fieldOfView = fovWas;
            if (Wants("luta"))
            {
                Heal();
                Put(stage + south * 5.5f, -south);
                var one = Fresh(stage - south * 5.5f, facing, EnemyTier.Red, true);
                var body = one.GetComponent<BugioActor>();
                bool howled = false, dusty = false;
                int throws = 0, hits = 0, hurt = 0, shots = 0;
                var forms = new List<StaffForm>();
                one.Noticed += () => howled = true;
                one.Loosed += () => throws++;
                one.FormBegan += form => forms.Add(form);
                one.Landed += (_, hit) => hits += hit ? 1 : 0;
                for (var i = 0; i < 1500; i++)
                {
                    Heal();
                    var middle = Vector3.Lerp(hero.transform.position, one.transform.position, 0.5f) + Vector3.up;
                    var gap = Vector3.Distance(hero.transform.position, one.transform.position);
                    Aim(middle + side * (4.6f + gap * 0.55f) + Vector3.up * 0.9f, middle, fovWas);
                    // Twice the hero gets away: it has to come after him again.
                    if (i == 420 || i == 840) Put(stage + (i == 420 ? south : -south) * 5.5f, i == 420 ? -south : south);
                    // The hero answers whenever it stands on guard.
                    if (i > 900 && i % 18 == 0 && hurt < 5 && !one.IsWindingUp && !one.InForm && gap < 2.8f)
                    {
                        hurt++;
                        one.Health.TakeDamage(1f, Element.None, direction: one.transform.position - hero.transform.position);
                    }

                    if (i == 1330) one.Health.TakeDamage(9999f, Element.None, direction: one.transform.position - hero.transform.position);
                    dusty |= body.IsDust;
                    yield return end;
                    if (i % 6 == 0)
                    {
                        ScreenCapture.CaptureScreenshot($"{stem}-luta-{++shots:D3}.png");
                        Debug.Log($"[bugio] luta {shots:D3}: {body.Current} forma={one.Form} dist={gap:F2} vida={one.Health.Current}");
                    }

                    yield return null;
                }

                var kinds = new HashSet<StaffForm>(forms);
                kinds.Remove(StaffForm.Flip);
                kinds.Remove(StaffForm.Taunt);
                Debug.Log($"[bugio] luta: roncou={howled} pinhas={throws} formas={string.Join(",", forms)} acertos={hits} pó={dusty}");
                if (!howled) fails.Add("não roncou");
                if (throws == 0) fails.Add("não rebateu pinha");
                if (kinds.Count < 4) fails.Add($"só {kinds.Count} formas diferentes");
                if (!kinds.Contains(StaffForm.Vault)) fails.Add("não saltou com a vara");
                if (!forms.Contains(StaffForm.Flip)) fails.Add("não recuou no mortal");
                if (hits < 4) fails.Add($"só {hits} acertos");
                if (!dusty) fails.Add("não virou pó");
                var before = StaffForm.None;
                foreach (var form in forms)
                {
                    if (form == StaffForm.Flip || form == StaffForm.Taunt) continue;
                    if (form == before) fails.Add("repetiu " + form);
                    before = form;
                }

                Object.Destroy(one.gameObject);
            }

            if (Wants("bando"))
            {
                Heal();
                Put(stage + south * 4.5f, -south);
                var band = new List<EnemyBrain>();
                int taunts = 0, most = 0, blows = 0, shots = 0;
                for (var i = 0; i < 3; i++)
                {
                    var one = Fresh(stage - south * 4f + side * ((i - 1) * 2.6f), facing, i == 2 ? EnemyTier.Blue : EnemyTier.Red, true);
                    one.FormBegan += form => taunts += form == StaffForm.Taunt ? 1 : 0;
                    one.Landed += (_, _) => blows++;
                    band.Add(one);
                }

                hero.CameraRig.enabled = true;
                hero.CameraRig.Face(Quaternion.LookRotation(-south).eulerAngles.y);
                for (var i = 0; i < 900; i++)
                {
                    Heal();
                    var now = 0;
                    foreach (var one in band) if (one.InForm && one.IsWindingUp) now++;
                    most = Mathf.Max(most, now);
                    yield return end;
                    if (i % 10 == 0) ScreenCapture.CaptureScreenshot($"{stem}-bando-{++shots:D2}.png");
                    yield return null;
                }

                Debug.Log($"[bugio] bando: golpes={blows} provocações={taunts} golpeando juntos={most}");
                if (most > 1) fails.Add($"{most} golpearam ao mesmo tempo");
                if (taunts == 0) fails.Add("ninguém provocou enquanto esperava");
                if (blows < 5) fails.Add($"bando só golpeou {blows} vezes");
                hero.CameraRig.enabled = false;
                foreach (var one in band) Object.Destroy(one.gameObject);
            }

            hud.enabled = false;
            foreach (var one in all) one.gameObject.SetActive(true);
            if (Wants("lugares"))
                foreach (var site in sites)
                {
                    var home = world.WorldAt(site.U, site.V, 0.05f);
                    var way = Quaternion.Euler(0f, site.Yaw, 0f) * Vector3.forward;
                    Put(home + way * 26f, -way);
                    foreach (var one in all) if ((one.Home - home).sqrMagnitude < 144f) one.enabled = true;
                    foreach (var one in all) one.Target = null;
                    foreach (var (hour, name) in new[] { (10f, "dia"), (17.4f, "tarde") })
                    {
                        clock.SetHour(hour);
                        for (var k = 0; k < 75; k++) yield return null;
                        Aim(home + way * 9f + Vector3.up * 2.6f, home + Vector3.up * 1.2f, 55f);
                        for (var k = 0; k < 4; k++) yield return null;
                        yield return Shot($"lugar-{site.Id}-{name}");
                    }

                    clock.SetHour(10f);
                    Aim(home + way * 24f + Vector3.up * 30f, home, 55f);
                    for (var k = 0; k < 10; k++) yield return null;
                    yield return Shot($"lugar-{site.Id}-alto");
                }

            if (Wants("noite"))
            {
                clock.SetHour(22f);
                foreach (var one in all) if ((one.Home - stage).sqrMagnitude < 144f) one.gameObject.SetActive(false);
                Put(stage + south * 28f, -south);
                var sentry = Fresh(stage, 160f, EnemyTier.Red, false);
                sentry.GetComponent<BugioActor>().Held = (BugioActor.Motion.Guard, 0.12f);
                t = sentry.transform;
                Look(-24f, 1.3f, 3.6f, 0.95f, 34f);
                for (var i = 0; i < 60; i++) yield return null;
                yield return Shot("noite");
                sentry.GetComponent<BugioActor>().Held = (BugioActor.Motion.Sleep, 0.3f);
                yield return null;
                yield return Shot("dormindo");
            }

            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(1f);
            foreach (var fail in fails) Debug.LogError("[bugio] FALHA: " + fail);
            Debug.Log(fails.Count == 0 ? "[bugio] tudo certo" : $"[bugio] {fails.Count} falhas");
            Application.Quit(fails.Count == 0 ? 0 : 1);
        }
    }
}
