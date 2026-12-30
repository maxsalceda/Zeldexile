using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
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
    /// "-zxshot marchas.png -zxmarchas": the three paces with the real keys, pressed on a keyboard of its own. WASD alone
    /// walks, a tap of Shift trots, another walks, holding it runs, letting go returns, standing still ends the trot, and out
    /// of stamina only the walk is left until the bar is full. Then the walk on its own: uphill, downhill and around a locked
    /// goblin, with free hands and with the sword. Saves marchas-(name)-NN.jpg from the side, marchas-vigor-1..3.png with the
    /// HUD and marchas.csv; exits with code 1 if a pace is wrong or late, or a carrying foot slides. Then the same rule in the
    /// lake: speed and cost of the three strokes, floating unharmed without stamina until the bar is full, and coming up from
    /// a dive the same way (marchas-nado-*). "-zxparte" runs only regra, vigor, ladeira, lados or nado.
    /// </summary>
    internal static class PaceCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxmarchas", Sequence);

        private const int Rate = 60;

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var hero = world != null ? world.Motor : null;
            var cam = Camera.main;
            var rig = hero != null ? hero.GetComponent<CharacterAnimator>()?.Rig : null;
            if (hero == null || cam == null || rig == null || hero.CameraRig == null)
            {
                Debug.LogError("Marchas: faltam o vale, o herói ou a câmera.");
                Application.Quit(1);
                yield break;
            }

            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zxparte");
            var parts = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : null;
            bool Wants(string part) => parts == null || Array.IndexOf(parts, part) >= 0;

            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            var hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.ShowControls(false);
            var stamina = world.Player.Stamina;
            var keys = InputSystem.AddDevice<Keyboard>();
            var end = new WaitForEndOfFrame();
            var csv = new StringBuilder("trecho;quadro;marcha;velocidade;vigor;clipe;peso;desliza;altura_e;altura_d;pe_e;pe_d\n");
            var failures = 0;
            Time.captureFramerate = Rate;

            void Check(bool ok, string what)
            {
                Debug.Log((ok ? "Marchas: " : "ERRO: marchas: ") + what);
                if (!ok) failures++;
            }

            float Speed() => Vector3.ProjectOnPlane(hero.Velocity, Vector3.up).magnitude;

            // ---- the soles: how fast the point that carries travels over the ground
            var last = new Vector3[rig.Contacts.Count];
            var slides = new List<float>();
            float lastL = 0f, lastR = 0f, soleL = 0f, soleR = 0f;
            var known = false;
            var shoes = rig.GetComponent<HeelLift>();
            float Slide()
            {
                int Low(Transform ankle, Transform toes)
                {
                    var best = -1;
                    var y = float.PositiveInfinity;
                    for (var i = 0; i < rig.Contacts.Count; i++)
                    {
                        var (bone, local) = rig.Contacts[i];
                        if (bone != ankle && bone != toes) continue;
                        var p = bone.TransformPoint(local);
                        if (p.y >= y) continue;
                        (y, best) = (p.y, i);
                    }

                    return best;
                }

                float Over(int i)
                {
                    var p = rig.Contacts[i].bone.TransformPoint(rig.Contacts[i].local);
                    return Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        // The contacts are those of the sandals the body was built on: what the shoes lift or lower it by is not height over the ground.
                        ? p.y - hit.point.y - (shoes != null ? shoes.Raises : 0f) : 1f;
                }

                int l = Low(rig.AnkleL, rig.ToesL), r = Low(rig.AnkleR, rig.ToesR);
                float hL = Over(l), hR = Over(r);
                var left = hL < hR;
                var point = left ? l : r;
                var now = rig.Contacts[point].bone.TransformPoint(rig.Contacts[point].local);
                var rate = Mathf.Abs(left ? hL - lastL : hR - lastR) * Rate;
                var carries = known && hero.IsGrounded && Mathf.Abs(hL - hR) > 0.04f && rate < 0.3f && (left ? hL : hR) < 0.02f; // higher than this the foot already travels
                var slide = carries ? Vector3.ProjectOnPlane(now - last[point], Vector3.up).magnitude * Rate : float.NaN;
                float Pass(int i) => Vector3.ProjectOnPlane(rig.Contacts[i].bone.TransformPoint(rig.Contacts[i].local) - last[i], Vector3.up).magnitude * Rate;
                (soleL, soleR) = (Pass(l), Pass(r));
                (lastL, lastR, known) = (hL, hR, true);
                for (var i = 0; i < last.Length; i++) last[i] = rig.Contacts[i].bone.TransformPoint(rig.Contacts[i].local);
                return slide;
            }

            // ---- pictures from a lens beside him: right, up, ahead
            var lens = new RenderTexture(560, 720, 24) { antiAliasing = 4 };
            float? still = null; // the lens keeps this side of the world while the hero turns
            void Picture(string name, Vector3 from)
            {
                var t = hero.transform;
                var eye = t.position + (still is { } yaw ? Quaternion.Euler(0f, yaw, 0f) : t.rotation) * from;
                var held = (cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(t.position + Vector3.up * 0.92f - eye));
                cam.fieldOfView = 34f;
                cam.targetTexture = lens;
                cam.Render();
                RenderTexture.active = lens;
                var picture = new Texture2D(lens.width, lens.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, lens.width, lens.height), 0, 0);
                cam.targetTexture = null;
                RenderTexture.active = null;
                (cam.transform.position, cam.transform.rotation, cam.fieldOfView) = held;
                System.IO.File.WriteAllBytes(stem + "-" + name + ".jpg", picture.EncodeToJPG(88));
                UnityEngine.Object.Destroy(picture);
            }

            // Holds these keys for some frames; every so many of them a picture.
            IEnumerator Hold(string name, int frames, int every, Vector3 from, params Key[] down)
            {
                for (var i = 0; i < frames; i++)
                {
                    InputSystem.QueueStateEvent(keys, new KeyboardState(down));
                    yield return end;
                    var slide = Slide();
                    if (!float.IsNaN(slide)) slides.Add(slide);
                    var direct = rig.Direct;
                    csv.AppendLine(FormattableString.Invariant($"{name};{i};{hero.Pace};{Speed():F3};{stamina.Normalized:F3};{(direct != null && direct.Playing ? direct.Moving == null ? "acao" : direct.Moving == direct.Walk ? "andar" : direct.Moving == direct.Jog ? "trote" : "corrida" : "corpo")};{(direct != null ? direct.Weight : 0f):F2};{slide:F3};{lastL:F3};{lastR:F3};{soleL:F2};{soleR:F2}"));
                    if (every > 0 && i % every == 0) Picture($"{name}-{i / every + 1:D2}", from);
                    yield return null;
                }
            }

            void Slips(string name, float limit)
            {
                slides.Sort();
                if (slides.Count < 10)
                {
                    Check(false, $"{name}: só {slides.Count} quadros de apoio");
                    slides.Clear();
                    return;
                }

                float half = slides[slides.Count / 2], most = slides[(int)(slides.Count * 0.9f)];
                Check(half < limit, FormattableString.Invariant($"{name}: o pé de apoio desliza {half:F3} m/s (mediana) e {most:F3} (nove em dez), em {slides.Count} quadros"));
                slides.Clear();
            }

            IEnumerator Place(Vector3 spot, float yaw)
            {
                hero.StandAt(spot, yaw);
                hero.CameraRig.Face(yaw);
                stamina.Refill();
                yield return Hold("lugar", 45, 0, default);
                known = false;
                slides.Clear();
            }

            // The straight stretch of the main road that -zxwalk uses.
            var from = new Vector2(574f, 164.7f);
            var to = new Vector2(598f, 184.4f);
            var road = Mathf.Atan2(to.x - from.x, to.y - from.y) * Mathf.Rad2Deg;
            var start = world.WorldAt(from.x, from.y);
            var side = new Vector3(3.6f, 1.05f, 0f);
            var front = new Vector3(1.6f, 1.2f, 3.3f);
            var back = new Vector3(-1.4f, 1.5f, -3.4f);

            if (Wants("regra"))
            {
                yield return Place(start, road);
                yield return Hold("arranque", 40, 4, side, Key.W);
                slides.Clear();
                yield return Hold("caminhar", 72, 9, side, Key.W);
                var walk = Speed();
                Check(hero.Pace == Pace.Walk && walk > 0.9f && walk < 1.75f, $"só WASD: caminha ({walk:F2} m/s)");
                Slips("caminhar", 0.12f);
                yield return Hold("frente", 72, 9, front, Key.W);
                yield return Hold("costas", 72, 9, back, Key.W);

                yield return Place(start, road);
                yield return Hold("antes", 40, 0, default, Key.W);
                yield return Hold("toque", 6, 0, default, Key.W, Key.LeftShift);
                yield return Hold("para-trote", 40, 4, side, Key.W);
                slides.Clear();
                yield return Hold("trotar", 60, 6, side, Key.W);
                Check(hero.Pace == Pace.Trot && Mathf.Abs(Speed() - 4f) < 0.25f, $"um toque: trota sem segurar ({Speed():F2} m/s)");
                Check(stamina.Normalized > 0.999f, "o trote não gasta vigor");
                Slips("trotar", 0.35f);
                yield return Hold("toque", 6, 0, default, Key.W, Key.LeftShift);
                yield return Hold("para-andar", 48, 4, side, Key.W);
                Check(hero.Pace == Pace.Walk && Speed() < 1.75f, $"outro toque: caminha ({Speed():F2} m/s)");

                yield return Place(start, road);
                yield return Hold("antes", 40, 0, default, Key.W);
                yield return Hold("resposta", 6, 0, default, Key.W, Key.LeftShift);
                Check(Speed() > 2.4f, $"a 0,1 s de Shift ele já acelera ({Speed():F2} m/s)");
                yield return Hold("para-corrida", 44, 4, side, Key.W, Key.LeftShift);
                Check(hero.Sprinting && Speed() > 6.7f, $"segurando: corre ({Speed():F2} m/s)");
                slides.Clear();
                yield return Hold("correr", 64, 4, side, Key.W, Key.LeftShift);
                Slips("correr", 0.6f);
                Check(stamina.Normalized < 0.95f, $"a corrida gasta vigor ({stamina.Normalized:P0})");
                yield return Hold("corrida-andar", 52, 4, side, Key.W);
                Check(hero.Pace == Pace.Walk && Speed() < 1.75f, $"soltando: volta a caminhar ({Speed():F2} m/s)");

                yield return Place(start, road);
                yield return Hold("antes", 20, 0, default, Key.W);
                yield return Hold("toque", 6, 0, default, Key.W, Key.LeftShift);
                yield return Hold("antes", 20, 0, default, Key.W);
                yield return Hold("antes", 40, 0, default, Key.W, Key.LeftShift);
                yield return Hold("corrida-trote", 40, 4, side, Key.W);
                Check(hero.Pace == Pace.Trot && Mathf.Abs(Speed() - 4f) < 0.3f, $"soltando, quem trotava volta a trotar ({Speed():F2} m/s)");
                yield return Hold("para", 48, 4, side);
                yield return Hold("depois", 40, 0, default, Key.W);
                Check(hero.Pace == Pace.Walk && Speed() < 1.75f, $"parar desliga o trote ({Speed():F2} m/s)");
            }

            if (Wants("vigor"))
            {
                yield return Place(start, road);
                IEnumerator Shot(string name)
                {
                    yield return end;
                    ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                    yield return null;
                }

                yield return Hold("antes", 40, 0, default, Key.W, Key.LeftShift);
                stamina.Drain(stamina.Current - 25f);
                yield return Hold("esgota", 48, 4, side, Key.W, Key.LeftShift);
                Check(stamina.Exhausted && !hero.Sprinting && Speed() < 1.75f, $"sem vigor, com o Shift seguro: caminha ({Speed():F2} m/s)");
                yield return Shot("vigor-1");
                yield return Hold("solto", 10, 0, default, Key.W);
                yield return Hold("toque", 6, 0, default, Key.W, Key.LeftShift);
                yield return Hold("solto", 30, 0, default, Key.W);
                Check(hero.Pace == Pace.Walk && Speed() < 1.75f, $"sem vigor, o toque não faz trotar ({Speed():F2} m/s)");
                stamina.Restore(stamina.Max * 0.9f - stamina.Current);
                yield return Hold("quase", 30, 0, default, Key.W, Key.LeftShift);
                Check(stamina.Exhausted && hero.Pace == Pace.Walk, $"com {stamina.Normalized:P0} ele ainda só caminha");
                yield return Shot("vigor-2");
                var waited = 0;
                while (stamina.Exhausted && waited++ < 60) yield return Hold("enche", 6, 0, default, Key.W);
                Check(!stamina.Exhausted && stamina.Normalized > 0.999f, "a barra encheu sozinha");
                yield return Hold("toque", 6, 0, default, Key.W, Key.LeftShift);
                yield return Hold("solto", 24, 0, default, Key.W);
                Check(hero.Pace == Pace.Trot && Speed() > 3.5f, $"barra cheia: o toque volta a trotar ({Speed():F2} m/s)");
                yield return Hold("segura", 40, 0, default, Key.W, Key.LeftShift);
                Check(hero.Sprinting && Speed() > 6.5f, $"e segurar volta a correr ({Speed():F2} m/s)");
                yield return Shot("vigor-3");
                hud.ShowControls(true);
                yield return Hold("ajuda", 60, 0, default);
                yield return Shot("ajuda");
                hud.ShowControls(false);
            }

            if (Wants("ladeira"))
            {
                // Within reach of the road, a clear straight slope of 14 to 24 degrees.
                var (low, uphill, tilt) = (Vector3.zero, 0f, 0f);
                for (var ring = 10; ring < 260 && tilt == 0f; ring += 6)
                    for (var a = 0; a < 360 && tilt == 0f; a += 15)
                    {
                        float u = from.x + Mathf.Sin(a * Mathf.Deg2Rad) * ring, v = from.y + Mathf.Cos(a * Mathf.Deg2Rad) * ring;
                        for (var way = 0; way < 360 && tilt == 0f; way += 45)
                        {
                            float du = Mathf.Sin(way * Mathf.Deg2Rad), dv = Mathf.Cos(way * Mathf.Deg2Rad);
                            Vector3 foot = world.WorldAt(u, v), top = world.WorldAt(u + du * 9f, v + dv * 9f);
                            var grade = Mathf.Atan2(top.y - foot.y, 9f) * Mathf.Rad2Deg;
                            if (grade < 14f || grade > 24f || foot.y < world.Origin.y + 2f) continue;
                            var clear = true;
                            for (var m = 0; m <= 9 && clear; m++)
                            {
                                var p = world.WorldAt(u + du * m, v + dv * m);
                                clear = Mathf.Abs(p.y - Mathf.Lerp(foot.y, top.y, m / 9f)) < 0.35f && hero.FitsAt(p + Vector3.up * 0.12f)
                                    && Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 8f) && Mathf.Abs(hit.point.y - p.y) < 0.25f;
                            }

                            if (clear) (low, uphill, tilt) = (foot, way, grade);
                        }
                    }

                Check(tilt > 0f, $"ladeira de {tilt:F0} graus em {low.x - world.Origin.x:F0}, {low.z - world.Origin.z:F0}");
                if (tilt > 0f)
                {
                    foreach (var armed in new[] { false, true })
                    {
                        var name = armed ? "-armado" : "";
                        if (armed) world.Player.TakeUpArms();
                        yield return Place(low, uphill);
                        if (armed)
                        {
                            PlayerInputReader.ScriptedAttackPress = true;
                            yield return Hold("saca", 110, 0, default);
                            slides.Clear();
                        }

                        yield return Hold("sobe" + name, 200, 12, side, Key.W);
                        Slips("sobe" + name, 0.16f);
                        hero.CameraRig.Face(uphill + 180f);
                        yield return Hold("vira" + name, 60, 5, side, Key.W);
                        slides.Clear();
                        yield return Hold("desce" + name, 130, 10, side, Key.W);
                        Slips("desce" + name, 0.18f);
                    }
                }
            }

            if (Wants("lados"))
            {
                world.Player.TakeUpArms();
                yield return Place(start, road);
                var ahead = Quaternion.Euler(0f, road, 0f) * Vector3.forward * 6.5f;
                var goblin = GoblinCamp.Spawn(world.transform, world.WorldAt(from.x + ahead.x, from.y + ahead.z, 0.03f), road + 180f, null, EnemyTier.Red);
                IEnumerator Awake(string name, int frames, int every, Vector3 look, params Key[] down)
                {
                    for (var i = 0; i < frames; i++)
                    {
                        goblin.Heed(5f);
                        yield return Hold(name, 1, 0, default, down);
                        if (every > 0 && i % every == 0) Picture($"{name}-{i / every + 1:D2}", look);
                    }
                }

                yield return Awake("nota", 20, 0, default);
                yield return Awake("trava", 3, 0, default, Key.R);
                yield return Awake("saca", 110, 0, default);
                Check(hero.Targeting.Target == goblin, "travou no goblin");
                foreach (var (name, down) in new[] { ("direita", Key.D), ("esquerda", Key.A), ("recua", Key.S), ("avanca", Key.W) })
                {
                    yield return Awake("vai", 14, 0, default, down);
                    slides.Clear();
                    yield return Awake(name, 64, 8, front, down);
                    Check(hero.Pace == Pace.Walk && Speed() < 1.75f, $"travado, {name}: caminha ({Speed():F2} m/s)");
                    Slips(name, 0.16f);
                    yield return Awake("assenta", 20, 0, default);
                }

                UnityEngine.Object.Destroy(goblin.gameObject);
            }

            if (Wants("passos") && hero.OwnSteps == null) Debug.Log("Marchas: passos: este herói não tem passos próprios.");
            else if (Wants("passos"))
            {
                // Setting off, stopping and turning the hero's own way, seen from one side that does not turn.
                var gauge = new SoleGauge(rig.GetComponent<KayaRig>());
                var stays = new List<float>();
                IEnumerator Step(string name, int frames, int every, params Key[] down)
                {
                    gauge.Look();
                    var was = gauge.Read();
                    for (var i = 0; i < frames; i++)
                    {
                        yield return Hold(name + (every > 0 && i % every == 0 ? $"-{i / every + 1:D2}" : ""), 1, every > 0 && i % every == 0 ? 1 : 0, front, down);
                        yield return end;
                        var now = gauge.Read();
                        var least = float.PositiveInfinity;
                        for (var k = 0; k < 2; k++)
                            if (now[k].Lowest < 0.02f) least = Mathf.Min(least, Vector3.ProjectOnPlane(now[k].Ball - was[k].Ball, Vector3.up).magnitude * Rate * 0.5f);
                        if (!float.IsPositiveInfinity(least)) stays.Add(least);
                        was = now;
                        yield return null;
                    }
                }

                void Stays(string name)
                {
                    stays.Sort();
                    var half = stays.Count > 0 ? stays[stays.Count / 2] : 9f;
                    Check(half < 0.15f, FormattableString.Invariant($"passos: {name}: o pé de apoio anda {half * 100f:F1} cm/s (mediana)"));
                    stays.Clear();
                }

                still = road;
                foreach (var (name, angle, down) in new[]
                {
                    ("frente", 0f, new[] { Key.W }), ("direita", 90f, new[] { Key.D }), ("esquerda", -90f, new[] { Key.A }),
                    ("tras-direita", 135f, new[] { Key.S, Key.D }), ("tras", 180f, new[] { Key.S })
                })
                {
                    yield return Place(start, road);
                    yield return Hold("parada", 110, 0, default);
                    // After another part she may still have an enemy in mind.
                    for (var i = 0; !rig.Direct.AtRest && i < 60; i++) yield return Hold("parada", 10, 0, default);
                    stays.Clear();
                    yield return Step(name, 45, 3, down);
                    Check(hero.OwnSteps.Serial > 0 && Mathf.Abs(Mathf.DeltaAngle(road + angle, hero.transform.eulerAngles.y)) < 3f, $"passos: {name}: virou para {Mathf.DeltaAngle(road, hero.transform.eulerAngles.y):F0} graus");
                    Stays(name);
                    yield return Hold("anda", 40, 0, default, down);
                    Check(Mathf.Abs(Speed() - rig.Bearing.WalkSpeed) < 0.06f, $"passos: {name}: segue andando a {Speed():F2} m/s");
                }

                yield return Place(start, road);
                yield return Hold("anda", 130, 0, default, Key.W);
                stays.Clear();
                var serial = hero.OwnSteps.Serial;
                yield return Step("volta", 60, 3, Key.S);
                Check(hero.OwnSteps.Serial > serial && Mathf.Abs(Mathf.DeltaAngle(road + 180f, hero.transform.eulerAngles.y)) < 3f, "passos: deu meia-volta andando");
                Stays("volta");
                yield return Hold("anda", 60, 0, default, Key.S);
                stays.Clear();
                var was = hero.transform.position;
                yield return Step("para", 45, 3);
                yield return Hold("para-fim", 20, 0, default);
                Check(rig.Direct.AtRest && Speed() < 0.05f, $"passos: parou na pose dela, em {(hero.transform.position - was).magnitude:F2} m");
                Stays("para");
                still = null;
            }

            if (Wants("nado"))
            {
                var health = world.Player.Health;
                var beside = new Vector3(3.9f, 2.5f, 0.6f);
                IEnumerator Shot(string name)
                {
                    yield return end;
                    ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                    yield return null;
                }

                IEnumerator Water()
                {
                    hero.StandAt(world.Origin + new Vector3(752f, -1.2f, 440f), 95f);
                    hero.CameraRig.Face(95f);
                    stamina.Refill();
                    yield return Hold("nado-lugar", 60, 0, default);
                }

                // Speed and stamina over two seconds of an even stroke.
                IEnumerator Stroke(string name, Pace pace, params Key[] down)
                {
                    yield return Hold("nado-" + name, 60, 0, default, down);
                    var before = stamina.Current;
                    yield return Hold("nado-" + name, 120, 10, beside, down);
                    var cost = (before - stamina.Current) / 2f;
                    Check(hero.Pace == pace && Mathf.Abs(Speed() - SwimRules.Speed(pace, 1f, false)) < 0.15f && Mathf.Abs(cost - SwimRules.Cost(pace)) < 1f,
                        FormattableString.Invariant($"nado {name}: {Speed():F2} m/s, {cost:F1} de vigor por segundo"));
                }

                hud.ShowControls(true);
                yield return Water();
                Check(hero.Current == PlayerMotor.State.Swimming, "o herói está na água");
                yield return Stroke("devagar", Pace.Walk, Key.W);
                yield return Hold("nado-toque", 6, 0, default, Key.W, Key.LeftShift);
                yield return Stroke("toque", Pace.Trot, Key.W);
                yield return Stroke("segura", Pace.Run, Key.W, Key.LeftShift);
                yield return Shot("nado-1");
                yield return Hold("nado-solta", 60, 0, default, Key.W);
                Check(hero.Pace == Pace.Trot, "soltando, ele volta ao ritmo de antes");

                var life = health.Current;
                stamina.Drain(stamina.Current - 10f);
                yield return Hold("nado-esgota", 90, 9, beside, Key.W, Key.LeftShift);
                var spot = hero.transform.position;
                Check(hero.Spent && Speed() < 0.05f, $"sem vigor ele para de nadar ({Speed():F2} m/s)");
                yield return Shot("nado-2");
                yield return Hold("nado-boia", 120, 15, beside, Key.W, Key.LeftCtrl);
                stamina.Restore(stamina.Max * 0.9f - stamina.Current);
                yield return Hold("nado-boia", 30, 0, default, Key.W, Key.LeftShift);
                Check(hero.Spent && !hero.Diving && Vector3.ProjectOnPlane(hero.transform.position - spot, Vector3.up).magnitude < 0.1f,
                    $"com {stamina.Normalized:P0} ele ainda só boia, sem sair do lugar nem mergulhar");
                for (var i = 0; hero.Spent && i < 60; i++) yield return Hold("nado-enche", 6, 0, default, Key.W);
                yield return Hold("nado-volta", 60, 6, beside, Key.W);
                Check(!hero.Spent && Mathf.Abs(Speed() - SwimRules.SlowSpeed) < 0.15f, $"barra cheia: volta a nadar ({Speed():F2} m/s)");
                Check(health.Current == life && hero.Current == PlayerMotor.State.Swimming, $"não perdeu vida nem saiu da água ({health.Current:F0} de {life:F0})");

                yield return Water();
                yield return Hold("nado-mergulha", 150, 0, default, Key.LeftCtrl);
                var deep = world.Origin.y - hero.transform.position.y;
                Check(hero.Diving && deep > 4f, $"mergulhou ({deep:F1} m)");
                stamina.Drain(5000f);
                yield return Hold("nado-sobe", 40, 8, new Vector3(3.6f, 1.2f, 0.6f), Key.W, Key.LeftCtrl);
                yield return Shot("nado-3");
                for (var i = 0; hero.Diving && i < 100; i++) yield return Hold("nado-sobe", 6, 0, default, Key.W, Key.LeftCtrl);
                yield return Hold("nado-tona", 60, 10, beside, Key.W, Key.LeftCtrl);
                Check(!hero.Diving && hero.Spent && health.Current == life, "sem vigor no fundo, ele sobe sozinho e boia, sem perder vida");
                hud.ShowControls(false);
            }

            InputSystem.RemoveDevice(keys);
            Time.captureFramerate = 0;
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Debug.Log($"Marchas: {failures} falhas.");
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
