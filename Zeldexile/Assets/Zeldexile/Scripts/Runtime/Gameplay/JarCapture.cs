using System.Collections;
using System.Linq;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxjarros": the ceramic jars of the first camp. Each group from the front (path-lugar-1..n), the hero running
    /// into each model on open level ground, full and on either side (path-pista-*), into one of each model where it stands (path-corre-model-01..10, path-corre-model-fim), one broken by a weapon (path-golpe-1..8) and a group in
    /// the afternoon, at night and in the rain (path-luz-*). Leaves with code 1 when a jar is missing, moves by itself, does not fall, does not
    /// roll, breaks only because it fell, throws the hero up, sinks or never rests. "-zxparte lugares,pista,corre,golpe,luz" runs only those.
    /// </summary>
    internal static class JarCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxjarros", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var asked = System.Array.IndexOf(args, "-zxparte");
            var only = asked >= 0 && asked + 1 < args.Length ? args[asked + 1].Split(',') : null;
            bool Wants(string part) => only == null || only.Contains(part);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            if (motor == null)
            {
                Debug.LogError("ZXJARROS: precisa do vale.");
                Application.Quit(1);
                yield break;
            }

            var sky = AtmosphereController.Current;
            sky.Set(10f, WeatherKind.Clear);
            var body = motor.GetComponent<CharacterController>();
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var hud = Object.FindAnyObjectByType<GameHud>();
            if (hud != null) hud.CaptureWithoutUI = true;
            var faults = 0;
            Time.captureFramerate = 60;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXJARROS {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return null;
                yield return null;
            }
            float Ground(Vector3 p) => world.Origin.y + world.Field.Height(p.x - world.Origin.x, p.z - world.Origin.z);
            void Eye(Vector3 from, Vector3 to, float fov)
            {
                rig.enabled = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.fieldOfView = fov;
            }

            var jars = LooseProp.All.Where(p => p.Thing.Kind == LooseKind.Jar).ToList();
            var models = jars.Select(j => j.Thing.Load).Distinct().ToArray();
            yield return Frames(60);
            Check(models.Length == 4, $"{jars.Count} jarros de {models.Length} modelos");
            Check(jars.All(j => !j.Stirred), "nenhum se mexe sozinho");
            foreach (var jar in jars) Check(Mathf.Abs(jar.transform.position.y - Ground(jar.transform.position)) < 0.06f, $"{jar.Thing.Load} apoiado no chão ({jar.transform.position.y - Ground(jar.transform.position):F3} m)");

            // Those that stand within a metre of each other make a group.
            var groups = new System.Collections.Generic.List<System.Collections.Generic.List<LooseProp>>();
            foreach (var jar in jars)
            {
                var near = groups.Where(g => g.Any(k => Vector3.Distance(k.transform.position, jar.transform.position) < 1.1f)).ToList();
                groups.RemoveAll(near.Contains);
                groups.Add(near.SelectMany(g => g).Append(jar).ToList());
            }
            Vector3 Middle(int group) => groups[group].Aggregate(Vector3.zero, (sum, j) => sum + j.Solid.bounds.center) / groups[group].Count;
            // The side of a group nothing stands in front of.
            Vector3 Open(Vector3 middle, float far)
            {
                var best = Vector3.back;
                var score = -1f;
                for (var k = 0; k < 24; k++)
                {
                    var way = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                    var from = middle + way * 0.7f + Vector3.up * 0.35f;
                    var free = Physics.SphereCast(from, 0.25f, way + Vector3.up * 0.25f, out var hit, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : far;
                    // A wall right behind the start hides from the first look: seen from the other end it does not.
                    var eye = middle + way * 2.3f + Vector3.up * 0.75f;
                    if (Physics.Linecast(eye, middle + Vector3.up * 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) free = 0f;
                    foreach (var near in jars.Where(j => j != null && Vector3.Distance(j.transform.position, middle) < 1.3f))
                        if (Physics.Linecast(eye, near.Solid.bounds.center, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) free -= 2f;
                    // With the light on it rather than behind it.
                    free += 0.3f * Vector3.Dot(way, (Vector3)Shader.GetGlobalVector("_ZxSunDir"));
                    if (free > score) (best, score) = (way, free);
                }
                return best;
            }

            if (Wants("lugares"))
            {
                motor.StandAt(world.WorldAt(530f, 122f, 0.05f), 0f);
                for (var g = 0; g < groups.Count; g++)
                {
                    var middle = Middle(g);
                    var way = Open(middle, 3.6f);
                    Eye(middle + way * 2.3f + Vector3.up * 0.75f, middle, 46f);
                    yield return Frames(24);
                    yield return Shot($"lugar-{g + 1}");
                    Eye(middle + way * 3.6f + Vector3.up * 1.7f, middle + Vector3.up * 0.4f, 62f);
                    yield return Frames(4);
                    yield return Shot($"lugar-{g + 1}-longe");
                }
            }

            if (Wants("luz"))
            {
                var g = groups.FindIndex(all => all.All(j => j != null && !j.Stirred));
                if (g >= 0)
                {
                    var middle = Middle(g);
                    var way = Open(middle, 3.6f);
                    foreach (var (name, hour, weather) in new[] { ("tarde", 17f, WeatherKind.Clear), ("noite", 21.5f, WeatherKind.Clear), ("chuva", 11f, WeatherKind.Rain) })
                    {
                        sky.Set(hour, weather);
                        Eye(middle + way * 2.6f + Vector3.up * 0.9f, middle + Vector3.up * 0.1f, 50f);
                        yield return Frames(90);
                        yield return Shot("luz-" + name);
                    }
                    sky.Set(10f, WeatherKind.Clear);
                }
            }

            // A way to run up to a jar, with room behind it to fall; other jars may stand in it.
            float Approach(LooseProp jar, float run, out Vector3 way)
            {
                var at = jar.Solid.bounds.center;
                var room = -1f;
                way = Vector3.forward;
                for (var k = 0; k < 24; k++)
                {
                    var line = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                    var from = at - line * run;
                    from.y = Ground(from) + 0.95f;
                    if (Physics.CheckCapsule(from - Vector3.up * 0.4f, from + Vector3.up * 0.6f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.SphereCast(from, 0.34f, line, out _, run - 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.SphereCast(new Vector3(from.x, at.y, from.z), 0.24f, line, out var first, run, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && first.collider.GetComponent<LooseProp>() == null) continue;
                    var free = 5f;
                    foreach (var hit in Physics.SphereCastAll(at, 0.2f, line, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        if (hit.collider.GetComponent<LooseProp>() == null && hit.collider != body && hit.point != Vector3.zero && hit.normal.y < 0.6f) free = Mathf.Min(free, hit.distance);
                    if (free > room) (way, room) = (line, free);
                }
                return room;
            }
            IEnumerator Stand(LooseProp jar, Vector3 way, float run)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
                var foot = jar.transform.position - way * run;
                foot.y = Ground(foot) + 0.06f;
                body.enabled = false;
                motor.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(way));
                body.enabled = true;
                rig.enabled = true;
                rig.Face(Quaternion.LookRotation(way).eulerAngles.y);
                yield return Frames(40);
                var middle = jar.transform.position + way * 1.1f;
                var side = Vector3.Cross(Vector3.up, way);
                if (Physics.SphereCast(middle + Vector3.up, 0.3f, side, out _, 4.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) side = -side;
                Eye(middle + side * 4.3f + Vector3.up * 1.7f, middle + Vector3.up * 0.55f, 52f);
            }

            // A flat open place: each model taken full, on one side and on the other.
            if (Wants("pista"))
            {
                var field = Vector3.zero;
                var level = 9f;
                for (var u = 440f; u <= 600f; u += 4f)
                for (var v = 60f; v <= 200f; v += 4f)
                {
                    var at = world.WorldAt(u, v);
                    float low = at.y, high = at.y;
                    for (var k = 0; k < 24; k++)
                    {
                        var h = Ground(at + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (2f + 2f * (k / 8)));
                        (low, high) = (Mathf.Min(low, h), Mathf.Max(high, h));
                    }
                    if (high - low >= level || Physics.CheckCapsule(at + Vector3.up * 1.6f, at + Vector3.up * 5f, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.OverlapSphere(at + Vector3.up, 6.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(c => !(c is TerrainCollider) && c.bounds.size.x < 40f)) continue;
                    (field, level) = (at, high - low);
                }
                Debug.Log($"ZXJARROS pista em {field.x - world.Origin.x:F0}, {field.z - world.Origin.z:F0}, desnível de {level:F2} m");
                foreach (var model in models)
                foreach (var aside in new[] { 0f, 0.22f, -0.22f })
                {
                    JarModels.TryFind(model, out var shape);
                    LooseProp.Place(world.transform, new CampCraft.Block { Centre = world.transform.InverseTransformPoint(field) + Vector3.up * (shape.Size.y * 0.5f + 0.015f), Size = shape.Size, Turn = Quaternion.identity,
                        Thing = new LooseThing { Kind = LooseKind.Jar, Size = shape.Size, Tint = shape.Glaze, Load = model } });
                    var jar = LooseProp.All[LooseProp.All.Count - 1];
                    yield return Stand(jar, Vector3.forward, 3.2f);
                    body.enabled = false;
                    motor.transform.position += Vector3.right * aside;
                    body.enabled = true;
                    PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                    PlayerInputReader.ScriptedSprint = true;
                    float rolled = 0f, far = 0f, time = 0f;
                    var id = $"{model}-{(aside == 0f ? "cheio" : aside > 0f ? "direita" : "esquerda")}";
                    for (var f = 0; f < 600 && jar != null; f++)
                    {
                        if (f == 75) { PlayerInputReader.ScriptedMove = Vector2.zero; PlayerInputReader.ScriptedSprint = false; }
                        if (aside == 0f && f >= 30 && f % 9 == 0 && f < 138) ScreenCapture.CaptureScreenshot($"{stem}-pista-{model}-{f:000}.png");
                        if (Mathf.Abs(jar.transform.up.y) < 0.7f) rolled += Mathf.Abs(Vector3.Dot(jar.Body.angularVelocity, jar.transform.up)) * Time.deltaTime * Mathf.Rad2Deg;
                        far = Mathf.Max(far, Vector3.ProjectOnPlane(jar.transform.position - field, Vector3.up).magnitude);
                        if (jar.Stirred && !jar.Body.IsSleeping()) time += Time.deltaTime;
                        if (f > 90 && jar.Body.IsSleeping()) break;
                        yield return null;
                    }
                    var tilt = jar != null ? Vector3.Angle(jar.transform.up, Vector3.up) : 0f;
                    Check(jar != null && tilt > 50f && rolled > 270f && far > 1.2f && time < 8.5f, $"pista {id}: inteiro {jar != null}, deitou {tilt:F0}°, rolou {rolled:F0}°, foi a {far:F2} m, mexeu-se por {time:F1} s");
                    if (jar != null) Object.Destroy(jar.gameObject);
                    yield return null;
                }
            }

            if (Wants("corre"))
                foreach (var model in models)
                {
                    LooseProp jar = null;
                    var way = Vector3.forward;
                    var most = 2.2f;
                    var run = 3.2f;
                    for (; run > 2.3f && jar == null; run -= 0.4f)
                        foreach (var one in jars)
                            if (one != null && one.Thing.Load == model && !one.Stirred && Approach(one, run, out var line) is var room && room > most) (jar, way, most) = (one, line, room);
                    run += 0.4f;
                    Check(jar != null, $"há lugar para correr contra o {model}");
                    if (jar == null) continue;
                    yield return Stand(jar, way, run);
                    var home = jar.transform.position;
                    float rolled = 0f, high = 0f, far = 0f, quick = 0f;
                    void Watch()
                    {
                        if (jar == null) return;
                        if (Mathf.Abs(jar.transform.up.y) < 0.7f) rolled += Mathf.Abs(Vector3.Dot(jar.Body.angularVelocity, jar.transform.up)) * Time.deltaTime * Mathf.Rad2Deg;
                        high = Mathf.Max(high, motor.transform.position.y - Ground(motor.transform.position));
                        far = Mathf.Max(far, Vector3.ProjectOnPlane(jar.transform.position - home, Vector3.up).magnitude);
                        quick = Mathf.Max(quick, Vector3.ProjectOnPlane(motor.Velocity, Vector3.up).magnitude);
                    }
                    PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
                    PlayerInputReader.ScriptedSprint = true;
                    for (var shot = 1; shot <= 10; shot++)
                    {
                        // He goes by and stops: what the jar does afterwards is its own.
                        if (shot == 7) { PlayerInputReader.ScriptedMove = Vector2.zero; PlayerInputReader.ScriptedSprint = false; }
                        for (var f = 0; f < 11; f++) { Watch(); yield return null; }
                        yield return Shot($"corre-{model}-{shot:00}");
                    }
                    for (var f = 0; f < 480 && jar != null && !jar.Body.IsSleeping(); f++) { Watch(); yield return null; }
                    Check(jar != null, $"o {model} aguentou a queda inteiro");
                    if (jar == null) continue;
                    var tilt = Vector3.Angle(jar.transform.up, Vector3.up);
                    Check(quick > 4.5f, $"o herói passou correndo ({quick:F1} m/s)");
                    Check(tilt > 50f, $"o {model} caiu ({tilt:F0}°)");
                    Check(rolled > 90f && far > 0.7f, $"o {model} rolou {rolled:F0}° e foi parar a {far:F2} m");
                    Check(high < 0.40f, $"o herói não subiu nele ({high:F2} m)");
                    Check(jar.Body.IsSleeping(), $"o {model} parou ({jar.Body.linearVelocity.magnitude:F2} m/s)");
                    Check(jar.Solid.bounds.min.y > Ground(jar.Solid.bounds.center) - 0.08f, $"o {model} não afundou ({jar.Solid.bounds.min.y - Ground(jar.Solid.bounds.center):F3} m)");
                    var lies = jar.Solid.bounds.center;
                    Eye(lies + Open(lies, 2.4f) * 1.7f + Vector3.up * 0.8f, lies, 46f);
                    yield return Frames(4);
                    yield return Shot($"corre-{model}-fim");
                }

            if (Wants("golpe"))
            {
                LooseProp jar = null;
                var way = Vector3.forward;
                foreach (var one in jars) if (one != null && !one.Stirred && Approach(one, 1f, out way) > 0f) { jar = one; break; }
                Check(jar != null, "há um jarro de pé para golpear");
                if (jar != null)
                {
                    world.Player.TakeUpArms();
                    yield return Stand(jar, way, 1f);
                    var broken = LooseProps.Current.Broken;
                    for (var f = 0; f < 240 && LooseProps.Current.Broken == broken; f++)
                    {
                        if (f % 20 == 0) PlayerInputReader.ScriptedAttackPress = true;
                        yield return null;
                    }
                    for (var shot = 1; shot <= 8; shot++)
                    {
                        yield return Shot($"golpe-{shot}");
                        yield return Frames(5);
                    }
                    Check(LooseProps.Current.Broken > broken && LooseProps.Current.Pieces > 10, $"a arma quebrou o jarro em {LooseProps.Current.Pieces} cacos");
                }
            }

            PlayerInputReader.ScriptedMove = null;
            Time.captureFramerate = 0;
            Debug.Log($"ZXJARROS fim: {faults} falha(s)");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(faults == 0 ? 0 : 1);
        }
    }
}
