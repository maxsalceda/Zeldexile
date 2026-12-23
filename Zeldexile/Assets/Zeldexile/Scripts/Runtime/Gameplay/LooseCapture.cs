using System.Collections;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxsoltos": the hero walks into a barrel (path-barril-1..8), runs into a full one (path-agua-1..8),
    /// strikes a pot with bare hands (path-mao-1..4) and with a weapon (path-vaso-1..8), runs into a pot (path-tombo-1..6) and breaks
    /// a crate (path-caixote-1..8). Leaves with code 1 when something does not move, fall or break as it should.
    /// </summary>
    internal static class LooseCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxsoltos", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            if (motor == null)
            {
                Debug.LogError("ZXSOLTOS needs ValeInicial.");
                Application.Quit(1);
                yield break;
            }
            AtmosphereController.Current?.Set(10f, Zeldexile.Domain.WeatherKind.Clear);
            var body = motor.GetComponent<CharacterController>();
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var faults = 0;
            Time.captureFramerate = 60;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXSOLTOS {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }

            // A thing under the open sky with room to run up to it: how far it stands from others decides.
            LooseProp Find(System.Predicate<LooseThing> which, float run, out Vector3 way)
            {
                foreach (var prop in LooseProp.All)
                {
                    // Washing on a line hides what the camera should see.
                    if (Place(prop).Contains("Pouso")) continue;
                    if (!which(prop.Thing) || prop.Stirred) continue;
                    var at = prop.Solid.bounds.center;
                    if (Physics.Raycast(at + Vector3.up * 0.8f, Vector3.up, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    for (var k = 0; k < 16; k++)
                    {
                        way = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                        var from = at - way * run;
                        if (Mathf.Abs(Ground(from) - Ground(at)) > 0.3f || Mathf.Abs(Ground(at + way * 2f) - Ground(at)) > 0.35f) continue;
                        from.y = Ground(from) + 0.95f;
                        if (Physics.CheckCapsule(from - Vector3.up * 0.4f, from + Vector3.up * 0.6f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        if (Physics.SphereCast(from, 0.32f, way, out var hit, run + 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider != prop.Solid) continue;
                        return prop;
                    }
                }
                way = Vector3.forward;
                return null;
            }
            string Place(LooseProp prop)
            {
                var name = "";
                for (var t = prop.transform.parent; t != null; t = t.parent) name = t.name + "/" + name;
                return name;
            }
            float Ground(Vector3 p) => world.Origin.y + world.Field.Height(p.x - world.Origin.x, p.z - world.Origin.z);

            IEnumerator Stand(LooseProp prop, Vector3 way, float run)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                var middle = prop.Solid.bounds.center;
                middle.y = Ground(middle);
                var at = middle - way * run;
                at.y = Ground(at) + 0.06f;
                body.enabled = false;
                motor.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way));
                body.enabled = true;
                rig.enabled = true;
                rig.Face(Quaternion.LookRotation(way).eulerAngles.y);
                for (var i = 0; i < 40; i++) yield return null;
                rig.enabled = false;
                var side = Vector3.Cross(Vector3.up, way);
                if (Physics.SphereCast(middle + Vector3.up, 0.3f, side, out _, 4.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) side = -side;
                var eye = middle + side * 3.9f + way * 0.7f + Vector3.up * 1.6f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle + way * 0.7f + Vector3.up * 0.55f - eye));
                cam.fieldOfView = 46f;
            }

            var most = 0f;
            var loose = 0;
            var lowest = 1f;
            LooseProp watched = null;
            void StartFlip(LooseProp prop) { watched = prop; lowest = 1f; }
            IEnumerator Film(string id, int shots, int gap)
            {
                for (var i = 1; i <= shots; i++)
                {
                    for (var f = 0; f < gap; f++)
                    {
                        if (watched != null) lowest = Mathf.Min(lowest, watched.transform.up.y);
                        most = Mathf.Max(most, motor.transform.position.y - Ground(motor.transform.position));
                        loose = Mathf.Max(loose, Object.FindObjectsByType<RollingFruit>(FindObjectsInactive.Exclude).Length);
                        yield return null;
                    }
                    ScreenCapture.CaptureScreenshot($"{stem}-{id}-{i}.png");
                    yield return null;
                }
            }

            // ---- a dry barrel, walking
            var thing = Find(t => t.Kind == LooseKind.Barrel && !t.Full, 1.7f, out var line);
            Check(thing != null, "há um barril ao ar livre");
            if (thing != null)
            {
                var home = thing.transform.position;
                yield return Stand(thing, line, 1.7f);
                PlayerInputReader.ScriptedMove = new Vector2(0f, 0.45f);
                StartFlip(thing);
                yield return Film("barril", 8, 22);
                PlayerInputReader.ScriptedMove = Vector2.zero;
                var moved = Vector3.Distance(home, thing.transform.position);
                var tilt = Vector3.Angle(thing.transform.up, Vector3.up);
                Check(moved > 0.5f || tilt > 50f, $"o barril empurrado andou {moved:F2} m e inclinou {tilt:F0}° ({Place(thing)})");
                Check(most < 0.35f, $"o herói não subiu no barril ({most:F2} m)");
                for (var f = 0; f < 60; f++) yield return null;
                if (tilt > 50f)
                {
                    // Lying, taken from the side: it rolls.
                    home = thing.Solid.bounds.center;
                    line = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(thing.transform.up, Vector3.up)).normalized;
                    yield return Stand(thing, line, 1.7f);
                    PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                    yield return Film("rola", 8, 14);
                    PlayerInputReader.ScriptedMove = Vector2.zero;
                    moved = Vector3.Distance(home, thing.Solid.bounds.center);
                    Check(moved > 1.2f, $"o barril deitado rolou {moved:F2} m");
                }
            }

            // ---- a barrel of water, at a run
            thing = Find(t => t.Kind == LooseKind.Barrel && t.Full, 3.0f, out line);
            Check(thing != null, "há um barril com água ao ar livre");
            if (thing != null)
            {
                yield return Stand(thing, line, 3.0f);
                PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                PlayerInputReader.ScriptedSprint = true;
                most = 0f;
                StartFlip(thing);
                yield return Film("agua", 8, 13);
                Check(lowest > -0.75f, $"o barril tombou uma vez, sem cambalhota ({lowest:F2})");
                Check(most < 0.45f, $"o herói não foi lançado pelo barril ({most:F2} m)");
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
                for (var f = 0; f < 60; f++) yield return null;
                Check(Vector3.Angle(thing.transform.up, Vector3.up) > 50f && thing.Spent, $"o barril cheio tombou ({Vector3.Angle(thing.transform.up, Vector3.up):F0}°) e perdeu a água ({thing.Spent})");
            }

            // ---- a pot run into, never struck
            thing = Find(t => t.Kind == LooseKind.Pot && t.Size.y > 0.5f, 2.6f, out line);
            Check(thing != null, "há um vaso ao ar livre");
            if (thing != null)
            {
                yield return Stand(thing, line, 2.6f);
                PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                yield return Film("tombo", 6, 14);
                PlayerInputReader.ScriptedMove = Vector2.zero;
                Check(thing != null && Vector3.Angle(thing.transform.up, Vector3.up) > 50f, "o vaso atropelado caiu");
            }

            // ---- another with bare hands, then with a weapon
            thing = Find(t => t.Kind == LooseKind.Pot && t.Size.y > 0.4f, 0.95f, out line);
            Check(thing != null, "há outro vaso ao ar livre");
            if (thing != null)
            {
                foreach (var kind in new[] { Zeldexile.Domain.GearKind.Weapon }) world.Player.Unequip(kind);
                yield return Stand(thing, line, 0.95f);
                PlayerInputReader.ScriptedAttackPress = true;
                yield return Film("mao", 5, 9);
                Check(thing != null && thing.Stirred, "o soco derruba o vaso sem quebrar");
                for (var f = 0; f < 60; f++) yield return null;
                world.Player.TakeUpArms();
                var broken = LooseProps.Current.Broken;
                thing = Find(t => t.Kind == LooseKind.Pot && t.Size.y > 0.4f, 1.0f, out line);
                if (thing != null)
                {
                    yield return Stand(thing, line, 1.0f);
                    // The first blow is spent drawing the weapon.
                    for (var f = 0; f < 200 && !world.Player.GetComponent<Zeldexile.Characters.CharacterAnimator>().ActionPlaying; f++)
                    {
                        if (f % 20 == 0) PlayerInputReader.ScriptedAttackPress = true;
                        yield return null;
                    }
                    yield return Film("vaso", 10, 7);
                    Check(LooseProps.Current.Broken > broken && LooseProps.Current.Pieces > 6, $"a arma quebrou o vaso em {LooseProps.Current.Pieces} cacos");
                }
            }

            // ---- a crate of fruit, until it gives way
            thing = Find(t => t.Kind == LooseKind.Crate && t.Spills, 1.0f, out line);
            Check(thing != null, "há um caixote de frutas ao ar livre");
            if (thing != null)
            {
                world.Player.TakeUpArms();
                loose = 0;
                yield return Stand(thing, line, 1.0f);
                for (var blow = 0; blow < 7 && thing != null; blow++)
                {
                    if (blow > 0) yield return Stand(thing, line, 1.0f);
                    PlayerInputReader.ScriptedAttackPress = true;
                    yield return Film("caixote-" + (blow + 1), 4, 9);
                    Debug.Log($"ZXSOLTOS caixote golpe {blow + 1}: inteiro={thing != null}");
                    if (thing == null) break;
                    for (var f = 0; f < 50; f++) yield return null;
                }
                yield return Film("frutas", 3, 20);
                Check(thing == null, "o caixote cedeu aos golpes");
                Check(loose >= 4, $"{loose} frutas rolaram para fora");
            }

            Time.captureFramerate = 0;
            Debug.Log($"ZXSOLTOS fim: {faults} falha(s), {LooseProp.All.Count} objetos soltos");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(faults == 0 ? 0 : 1);
        }
    }
}
