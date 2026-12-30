using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Village;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot moradores.png -zxmoradores": the people of the valley. Parts, all unless "-zxparte a,b" picks some:
    /// "postos" (everybody at every post of the day), "rostos" (every face from close by, at rest), "expressoes" (one face of each body in every mood and talking), "caminhos" (the changes of the
    /// morning, the evening and the night, on foot and through the doors; "manha", "tarde" and "noite" pick one), "chuva" (who works outside goes in), "conversa"
    /// (with the keys of the game: talk, request, shop, journal, bell, bed) and "retratos", "retratos-tarde", "retratos-noite", "retratos-costas" (the camera of a talk with each one; the last comes from behind), "custo" (time of the frame with and
    /// without them). It exits with code 1 when somebody loses the way or an answer does not do what it says.
    /// </summary>
    internal static class VillagersCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxmoradores", Sequence);

        /// <summary>The look that brings the middle of the view onto the chest of a person. Given again over some frames, because the
        /// eye travels as the view turns.</summary>
        internal static Vector2 Toward(Transform view, VillagerActor who)
        {
            var goal = Quaternion.LookRotation(who.Head.position + Vector3.down * 0.25f - view.position).eulerAngles;
            var now = view.eulerAngles;
            return new Vector2(Mathf.DeltaAngle(now.y, goal.y), -Mathf.DeltaAngle(now.x, goal.x)) * (0.6f / 1.6f);
        }

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var at = System.Array.IndexOf(args, "-zxparte");
            var parts = at >= 0 && at + 1 < args.Length ? new HashSet<string>(args[at + 1].Split(',')) : null;
            bool Wanted(string part) => parts == null || parts.Contains(part);
            // "-zxquem jorge,cosme" photographs only these.
            var named = System.Array.IndexOf(args, "-zxquem");
            var picked = named >= 0 && named + 1 < args.Length ? new HashSet<string>(args[named + 1].Split(',')) : null;
            yield return new WaitForSecondsRealtime(3f);
            var world = RegionWorld.Current;
            var life = world != null ? world.Village : null;
            if (life == null)
            {
                Debug.LogError("Moradores: esta captura precisa do vale.");
                Application.Quit(1);
                yield break;
            }

            var failures = new List<string>();
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            var motor = world.Motor;
            var hero = motor.transform;
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var sky = World.Atmosphere.AtmosphereController.Current;
            for (var i = 0; i < 1200 && !life.Paths.AllReady; i++) yield return null;
            if (!life.Paths.AllReady) failures.Add("os caminhos não ficaram prontos");
            Debug.Log($"Moradores: caminhos em {life.Paths.Seconds:0.0} s, {life.People.Count} pessoas, {life.Bells.Count} guizos");
            var people = life.People.FindAll(p => picked == null || picked.Contains(p.Definition.Id));
            Time.captureFramerate = 60;
            var end = new WaitForEndOfFrame();

            IEnumerator Shot(string name)
            {
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            IEnumerator Frames(int n)
            {
                for (var i = 0; i < n; i++) yield return null;
            }

            // The side with the most room for the lens, in front of the person when there is a choice.
            void Aim(VillagerActor who, float height, float distance, float fov, float[] sides)
            {
                var face = who.transform.position + Vector3.up * height;
                var best = -1f;
                Vector3 eye = face, from = face + Vector3.up * 0.25f;
                foreach (var side in sides)
                {
                    var way = Quaternion.Euler(-8f, who.transform.eulerAngles.y + side, 0f) * Vector3.forward;
                    var room = Physics.SphereCast(from, 0.14f, way, out var hit, distance, ~(1 << 2), QueryTriggerInteraction.Ignore) ? hit.distance : distance;
                    var worth = room - Mathf.Abs(side) * 0.004f;
                    if (worth <= best) continue;
                    best = worth;
                    eye = from + way * Mathf.Max(0.5f, room - 0.08f);
                }
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(face - eye));
                cam.fieldOfView = fov;
            }

            var around = new[] { 32f, -32f, 58f, -58f, 0f, 88f, -88f, 125f, -125f, 180f };

            // Far enough not to be looked at, near enough to keep them awake.
            void Aside(Vector3 near)
            {
                var spot = near + new Vector3(9f, 0f, 9f);
                spot.y = world.GroundY(spot) + 40f;
                motor.StandAt(spot, 0f);
            }

            if (Wanted("postos"))
            {
                hud.enabled = false;
                rig.enabled = false;
                var hits = new Collider[24];
                foreach (var who in people)
                {
                    var seen = new HashSet<string>();
                    for (var k = 0; k <= who.Definition.Day.Length; k++)
                    {
                        // The shelter is photographed last.
                        var post = k < who.Definition.Day.Length ? who.Definition.Day[k].Posts[0] : who.Definition.Shelter;
                        if (!seen.Add(post.Key + post.Duty)) continue;
                        var spot = life.SpotOf(post);
                        var hour = k < who.Definition.Day.Length ? who.Definition.Day[k].From + 0.12f : 10f;
                        Aside(spot.At);
                        sky.Set(hour, WeatherKind.Clear);
                        life.Posed = k == who.Definition.Day.Length ? who : null;
                        yield return Frames(post.Duty == Duty.Sleep ? 70 : 36);
                        if (!ReferenceEquals(who.Goal, post)) failures.Add($"{who.Definition.Id} não está em {post.Key} às {hour:0.0}");
                        if (post.Seat <= 0f && spot.Seat <= 0f)
                        {
                            var n = Physics.OverlapCapsuleNonAlloc(spot.At + Vector3.up * 0.55f, spot.At + Vector3.up * 1.45f, 0.13f, hits, ~(1 << 2), QueryTriggerInteraction.Ignore);
                            if (n > 0) Debug.Log($"Moradores: {who.Definition.Id} em {post.Key} encosta em {hits[0].name}");
                        }
                        var (hips, foot) = who.Stature;
                        Debug.Log($"Moradores: {who.Definition.Id} {post.Duty} {post.Key} assento {spot.Seat:0.00} quadril {hips:0.00} pé {foot:0.00} {who.Pose}");
                        // Whoever sits holds the head well above the hips: nobody folds over the table.
                        if (spot.Seat > 0f && post.Duty != Duty.Sleep && who.Upright < 0.62f) failures.Add($"{who.Definition.Id} está curvado em {post.Key} ({who.Upright:0.00})");
                        Aim(who, spot.Seat > 0f ? post.Duty == Duty.Sleep ? spot.Seat + 0.15f : 0.85f : 0.95f, 2.7f, 52f, around);
                        yield return null;
                        yield return Shot($"{who.Definition.Id}-{k}-{post.Duty}");
                        // As it was drawn, not as it was worked out: the hips on the seat, not in it.
                        var sunk = who.Body.GetBoneTransform(HumanBodyBones.Hips).position.y - who.transform.position.y;
                        if (spot.Seat > 0f && sunk < spot.Seat - 0.03f) failures.Add($"{who.Definition.Id} afunda no assento em {post.Key} ({sunk:0.00} de {spot.Seat:0.00})");
                    }
                    life.Posed = null;
                }
            }

            // What the hands of the first camp do, over a whole round of the work; two sides.
            if (Wanted("gestos"))
            {
                hud.enabled = false;
                rig.enabled = false;
                foreach (var who in people)
                {
                    if (who.Definition.Body != "matinta" && who.Definition.Body != "justino" && who.Definition.Body != "carmem" && who.Definition.Body != "jorge" && who.Definition.Body != "cosme" && who.Definition.Body != "chiquinha") continue;
                    var spot = life.SpotOf(who.Definition.PostAt(9f));
                    Aside(spot.At);
                    sky.Set(9f, WeatherKind.Clear);
                    yield return Frames(50);
                    var slack = 0f;
                    Debug.Log($"Moradores: {who.Definition.Id} a {(who.transform.position - spot.At).ToString("F2")} do posto, giro {who.transform.eulerAngles.y - spot.Yaw:0.0}, cm");
                    var tall = who.Head.position.y - who.transform.position.y;
                    for (var i = 0; i < 12; i++)
                    {
                        for (var f = 0; f < (who.Definition.Id == "jorge" ? 15 : 62); f++) { yield return null; if (who.Slack > slack + 0.005f) { slack = who.Slack; Debug.Log($"Moradores: {who.Definition.Id} {who.Gap}"); } }
                        var face = who.transform.position + Vector3.up * (tall - 0.20f);
                        var way = Quaternion.Euler(-6f, who.transform.eulerAngles.y + (i % 2 == 0 ? 24f : -62f), 0f) * Vector3.forward;
                        // Every third one from farther and higher, over the anvil and the cauldron.
                        if (i % 3 == 2) { way = Quaternion.Euler(-24f, who.transform.eulerAngles.y + 40f, 0f) * Vector3.forward; face += Vector3.down * 0.35f; }
                        cam.transform.SetPositionAndRotation(face + way * (i % 3 == 2 ? 1.9f : 1.75f), Quaternion.LookRotation(-way));
                        cam.fieldOfView = 44f;
                        yield return Shot($"gesto-{who.Definition.Id}-{i:00}");
                    }
                    Debug.Log($"Moradores: {who.Definition.Id}, mão a {slack * 100f:0.0} cm de onde devia");
                    if (slack > 0.04f) failures.Add($"{who.Definition.Id} não alcança o que faz ({slack * 100f:0.0} cm)");
                }
            }

            // Straight at the face, a little to the side, wherever the head is turned.
            void Portrait(VillagerActor who, float distance, float fov)
            {
                var front = who.Facing;
                var face = who.Head.position + front * new Vector3(0f, 0.09f, 0.05f);
                var way = front * Quaternion.Euler(-3f, 16f, 0f) * Vector3.forward;
                cam.transform.SetPositionAndRotation(face + way * distance, Quaternion.LookRotation(-way, Vector3.up));
                cam.fieldOfView = fov;
            }

            if (Wanted("rostos"))
            {
                hud.enabled = false;
                rig.enabled = false;
                sky.Set(10.5f, WeatherKind.Clear);
                foreach (var who in people)
                {
                    Aside(life.SpotOf(who.Definition.PostAt(10.5f)).At);
                    yield return Frames(20);
                    var open = 0f;
                    for (var i = 0; i < 50; i++)
                    {
                        Portrait(who, 0.80f, 34f);
                        yield return null;
                        // A mouth at work on a sweet or a pipe opens for a reason.
                        if (!who.MouthBusy) open = Mathf.Max(open, who.Face.Open);
                    }
                    if (open > 0.30f) failures.Add($"{who.Definition.Id} descansa de boca aberta ({open:0.00})");
                    yield return Shot("rosto-" + who.Definition.Id);
                }
            }

            if (Wanted("expressoes"))
            {
                hud.enabled = false;
                rig.enabled = false;
                sky.Set(10.5f, WeatherKind.Clear);
                var bodies = new HashSet<string>();
                foreach (var who in people)
                {
                    if (!bodies.Add(who.Definition.Body)) continue;
                    Aside(life.SpotOf(who.Definition.PostAt(10.5f)).At);
                    yield return Frames(20);
                    foreach (var mood in new[] { Mood.Calm, Mood.Warm, Mood.Joy, Mood.Laugh, Mood.Sad, Mood.Worry, Mood.Surprise, Mood.Think, Mood.Stern })
                    {
                        who.Face.Hold(mood);
                        // A sweet or a pipe between the lips would hide what the face is being judged for.
                        for (int i = 0, wait = 0; i < 28; i += who.MouthBusy && ++wait < 420 ? 0 : 1) { Portrait(who, 0.62f, 32f); yield return null; }
                        yield return Shot($"expressao-{who.Definition.Body}-{(int)mood:00}-{mood}");
                    }
                    who.Face.Hold(null);
                    float least = 1f, most = 0f;
                    var busy = 0;
                    for (var i = 0; i < 120; i++)
                    {
                        who.Speech = 1f;
                        Portrait(who, 0.62f, 32f);
                        yield return null;
                        if (who.MouthBusy && ++busy < 420) { i--; continue; }
                        if (i < 20) continue;
                        least = Mathf.Min(least, who.Face.Open);
                        most = Mathf.Max(most, who.Face.Open);
                        if (i == 34 || i == 52 || i == 70) yield return Shot($"fala-{who.Definition.Body}-{i}");
                    }
                    who.Speech = 0f;
                    if (most < 0.25f || least > 0.20f) failures.Add($"{who.Definition.Id} fala sem mexer a boca ({least:0.00} a {most:0.00})");
                    Debug.Log($"Moradores: {who.Definition.Id} fala com a boca de {least:0.00} a {most:0.00}");
                }
            }

            if (Wanted("caminhos") || Wanted("manha") || Wanted("tarde") || Wanted("noite"))
            {
                hud.enabled = false;
                rig.enabled = false;
                foreach (var way in life.BrokenWays()) failures.Add("sem caminho: " + way);
                // The three great changes of the village, at the pace of the game (an hour is a minute).
                foreach (var (name, from, minutes) in new[] { ("manha", 7.42f, 75f), ("tarde", 12.93f, 60f), ("noite", 21.43f, 70f) })
                {
                    if (!Wanted("caminhos") && !Wanted(name)) continue;
                    Aside(world.WorldAt(372f, 238f));
                    sky.Set(from, WeatherKind.Clear);
                    yield return Frames(20);
                    var walked = new Dictionary<VillagerActor, float>();
                    var photo = 0;
                    var last = -999f;
                    var low = 0f;
                    for (var i = 0; i < minutes * 60f; i++)
                    {
                        var t = i / 60f;
                        VillagerActor subject = null;
                        foreach (var who in life.People)
                        {
                            if (who.Dormant || who.Step == VillagerActor.Phase.Settled) continue;
                            walked[who] = (walked.TryGetValue(who, out var s) ? s : 0f) + 1f / 60f;
                            if (who.Step == VillagerActor.Phase.Walking && who.Walker.velocity.magnitude > 0.7f) subject = subject == null || walked[who] < walked[subject] ? who : subject;
                            var (_, foot) = who.Stature;
                            if (foot < low - 0.02f) Debug.Log($"Moradores: pé {foot:0.00} de {who.Definition.Id}, {who.Step}, {who.Current}, {who.Goal.Key}");
                            low = Mathf.Min(low, foot);
                        }
                        if (subject != null && t > last + 4.5f && photo < 12)
                        {
                            last = t;
                            Aim(subject, 0.95f, 3.4f, 55f, new[] { 40f, -40f, 75f, -75f, 15f, 120f, -120f, 165f });
                            // The house and its things wake up around the lens before the picture.
                            yield return Frames(4);
                            Aim(subject, 0.95f, 3.4f, 55f, new[] { 40f, -40f, 75f, -75f, 15f, 120f, -120f, 165f });
                            yield return Shot($"caminho-{name}-{++photo:00}-{subject.Definition.Id}");
                        }
                        yield return null;
                    }

                    foreach (var pair in walked)
                        Debug.Log($"Moradores: {name}, {pair.Key.Definition.Id} andou {pair.Value:0} s, está {pair.Key.Step} em {pair.Key.Goal.Key}, perdido {pair.Key.Lost}");
                    Debug.Log($"Moradores: {name}, pé mais baixo {low:0.000} m");
                }

                foreach (var who in life.People) if (who.Lost > 0) failures.Add($"{who.Definition.Id} perdeu o caminho {who.Lost} vez(es)");
            }

            if (Wanted("chuva"))
            {
                hud.enabled = false;
                rig.enabled = false;
                sky.Set(9.0f, WeatherKind.Clear);
                Aside(world.WorldAt(380f, 236f));
                yield return Frames(30);
                sky.Set(null, WeatherKind.Rain);
                var eye = world.WorldAt(360f, 224f, 3.2f);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(world.WorldAt(373f, 212f, 0.6f) - eye));
                cam.fieldOfView = 60f;
                for (var i = 0; i < 5; i++)
                {
                    yield return Frames(i == 0 ? 900 : 300);
                    yield return Shot($"chuva-{i + 1}");
                }
                yield return Frames(4900);
                foreach (var who in life.People)
                {
                    if (who.Dormant) continue;
                    var dry = life.SpotOf(who.Goal).House != null;
                    if (!dry || who.Step != VillagerActor.Phase.Settled) failures.Add($"{who.Definition.Id} ainda está na chuva, {who.Step} até {who.Goal.Key}");
                    if (who.Lost > 0) failures.Add($"{who.Definition.Id} perdeu o caminho do abrigo");
                }
                sky.Set(null, WeatherKind.Clear);
            }

            if (Wanted("conversa"))
            {
                hud.enabled = true;
                rig.enabled = true;

                IEnumerator Before(VillagerActor who, float distance)
                {
                    var spot = life.SpotOf(who.Definition.PostAt(sky.Clock.Hour));
                    var yaw = spot.Yaw;
                    var feet = spot.At + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance;
                    // On the same floor, wherever there is room.
                    if (life.Paths.Nearest(feet, out var free, 1.4f)) feet = free;
                    feet.y += 0.05f;
                    var back = Quaternion.LookRotation(Vector3.ProjectOnPlane(spot.At - feet, Vector3.up)).eulerAngles.y;
                    motor.StandAt(feet, back);
                    for (var i = 0; i < 4; i++)
                    {
                        PlayerInputReader.ScriptedLook = new Vector2(Mathf.DeltaAngle(rig.Yaw, back + 25f), rig.Pitch - 10f) / 1.6f;
                        yield return null;
                        PlayerInputReader.ScriptedLook = Vector2.zero;
                        yield return null;
                    }
                    yield return Frames(50);
                    // The hour jumped: whoever changes post on the way is waited for.
                    var gone = Vector3.Distance(who.transform.position, motor.transform.position);
                    var wait = 0;
                    for (; wait < 7200 && (who.Step != VillagerActor.Phase.Settled || Vector3.Distance(who.transform.position, motor.transform.position) > who.Range); wait++) yield return null;
                    if (wait > 0) Debug.Log($"Moradores: {who.Definition.Id} estava a {gone:0.0} m e levou {wait} quadros para chegar ao posto");
                    yield return Sight(who);
                }

                // The key serves whoever is under the dot in the middle of the view.
                IEnumerator Sight(VillagerActor who)
                {
                    for (var i = 0; i < 24; i++)
                    {
                        PlayerInputReader.ScriptedLook = Toward(cam.transform, who);
                        yield return null;
                        PlayerInputReader.ScriptedLook = Vector2.zero;
                        yield return null;
                    }
                }

                IEnumerator Say(string starts, string shot = null)
                {
                    for (var i = 0; i < 700 && life.Talk != null && !life.Talk.Complete; i++) yield return null;
                    var k = life.Talk != null ? life.Talk.Choices.FindIndex(c => c.label.StartsWith(starts)) : -1;
                    if (k < 0) { failures.Add($"a conversa não tem a resposta “{starts}”"); yield break; }
                    if (shot != null) yield return Shot(shot);
                    life.Talk.Choose(k);
                    yield return null;
                }

                IEnumerator Use()
                {
                    PlayerInputReader.ScriptedInteractPress = true;
                    yield return null;
                    PlayerInputReader.ScriptedInteractPress = false;
                    yield return Frames(2);
                }

                var pc = world.Player;
                sky.Set(10.2f, WeatherKind.Clear);
                var zefa = life.Find("zefa");
                yield return Before(zefa, 1.9f);
                yield return Shot("conversa-01-antes");
                // Beside him but out of the middle of the view: the key does not call her.
                PlayerInputReader.ScriptedLook = new Vector2(45f / 1.6f, 0f);
                yield return null;
                PlayerInputReader.ScriptedLook = Vector2.zero;
                yield return Frames(20);
                yield return Shot("conversa-01-fora-da-mira");
                yield return Use();
                if (life.Talk != null) { failures.Add("a tecla F abriu a conversa com a mira fora da Zefa"); life.Leave(); yield return Frames(60); }
                yield return Sight(zefa);
                yield return Use();
                if (life.Talk == null || life.Talk.Who != zefa) failures.Add("a tecla F não abriu a conversa com a Zefa");
                else
                {
                    yield return Frames(45);
                    yield return Shot("conversa-02-digitando");
                    var quest = QuestCatalog.Of("zefa");
                    yield return Say("Precisa", "conversa-03-escolhas");
                    yield return Say("Pode contar", "conversa-04-pedido");
                    if (life.Quests.StateOf(quest) != QuestState.Active) failures.Add("a missão da Zefa não começou");
                    var had = new Dictionary<string, int>();
                    foreach (var (id, _) in quest.Needs) had[id] = pc.Count(MaterialCatalog.Find(id));
                    foreach (var (id, count) in quest.Needs) pc.AddMaterial(MaterialCatalog.Find(id), count + 2);
                    life.Leave();
                    yield return Frames(30);
                    yield return Use();
                    var before = pc.Solares;
                    yield return Say("Trouxe", "conversa-05-entrega");
                    if (pc.Solares != before + quest.Solares || life.Quests.StateOf(quest) != QuestState.Done) failures.Add("a entrega não pagou");
                    foreach (var (id, _) in quest.Needs) if (pc.Count(MaterialCatalog.Find(id)) != had[id] + 2) failures.Add("a entrega levou a conta errada de " + id);
                    yield return Frames(120);
                    yield return Shot("conversa-06-obrigada");
                    life.Leave();
                    yield return Frames(20);
                }

                var hideo = life.Find("hideo");
                yield return Before(hideo, 2.3f);
                yield return Shot("conversa-07-feira");
                yield return Use();
                if (life.Talk == null || life.Talk.Who != hideo) failures.Add("a tecla F não abriu a conversa com o Seu Hideo");
                else
                {
                    yield return Say("Quero fazer", "conversa-08-hideo");
                    yield return Frames(4);
                    yield return Shot("conversa-09-comprar");
                    int coins = pc.Solares, arrows = pc.Arrows;
                    var ware = life.Talk.Shop.Wares[0];
                    if (!life.Talk.Buy(ware) || pc.Arrows != arrows + ware.Arrows || pc.Solares != coins - ware.Price) failures.Add("a compra de flechas não fechou");
                    var pear = MaterialCatalog.Find("pera_dourada");
                    coins = pc.Solares;
                    var left = pc.Count(pear);
                    if (!life.Talk.Sell(pear, 1) || pc.Solares != coins + pear.SellPrice || pc.Count(pear) != left - 1) failures.Add("a venda não fechou");
                    hud.ShowSales();
                    yield return Frames(4);
                    yield return Shot("conversa-10-vender");
                    life.Leave();
                    yield return Frames(20);
                }

                foreach (var id in new[] { "jurema", "bento", "raimundo" })
                {
                    var who = life.Find(id);
                    sky.Set(id == "jurema" ? 11f : 15.5f, WeatherKind.Clear);
                    yield return Before(who, 1.7f);
                    yield return Use();
                    yield return Frames(170);
                    yield return Shot("conversa-11-" + id);
                    if (life.Talk == null || life.Talk.Who != who) { failures.Add("não falou com " + id); continue; }
                    if (life.Talk.Choices.Exists(c => c.label.StartsWith("Precisa")))
                    {
                        yield return Say("Precisa");
                        yield return Say("Pode contar");
                    }
                    life.Leave();
                    yield return Frames(10);
                }

                hud.ShowJournal();
                yield return Frames(6);
                yield return Shot("conversa-12-diario");
                hud.CloseScreen();

                foreach (var bell in life.Bells.ToArray())
                {
                    var spot = bell.transform.position;
                    if (life.Paths.Nearest(spot, out var free, 1.9f)) spot = free;
                    else Debug.Log("Moradores: guizo longe do caminho, " + bell.name);
                    var yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(bell.transform.position - spot, Vector3.up) + Vector3.forward * 0.001f).eulerAngles.y;
                    motor.StandAt(spot + Vector3.up * 0.05f, yaw);
                    yield return Frames(40);
                    rig.enabled = false;
                    var eye = bell.transform.position + Quaternion.Euler(0f, yaw + 180f, 0f) * new Vector3(0.35f, 0.75f, 1.5f);
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(bell.transform.position - eye));
                    cam.fieldOfView = 45f;
                    hud.CaptureWithoutUI = true;
                    yield return Shot("guizo-" + bell.name.Substring(7));
                    hud.CaptureWithoutUI = false;
                    rig.enabled = true;
                    var bells = pc.Guizos;
                    yield return Use();
                    if (pc.Guizos != bells + 1) failures.Add($"não pegou o {bell.name} ({motor.transform.position - bell.transform.position})");
                }

                // A night at the tavern: pays, sleeps, wakes up healed.
                pc.AddSolares(40);
                sky.Set(20f, WeatherKind.Clear);
                foreach (var house in world.Houses)
                {
                    if (house.Site.Id != "taberna_do_tacho") continue;
                    RestSpot free = null;
                    foreach (var bed in house.Beds) if (bed.Sleeper == null) free = bed;
                    motor.StandAt(free.transform.position + house.transform.TransformVector(new Vector3(0.9f, 0.1f, 0.3f)), 0f);
                    yield return Frames(40);
                    var coins = pc.Solares;
                    free.Interact(pc);
                    yield return Say("Até o amanhecer", "conversa-13-cama");
                    yield return Frames(80);
                    yield return Shot("conversa-14-noite");
                    yield return Frames(200);
                    yield return Shot("conversa-15-manha");
                    if (Mathf.Abs(sky.Clock.Hour - 6f) > 0.3f) failures.Add($"acordou às {sky.Clock.Hour:0.0}");
                    if (pc.Solares != coins - Trade.BedPrice(house.Site.Id)) failures.Add("a cama cobrou errado");
                }

                // The moon counts them again.
                foreach (var who in life.People) who.Met = true;
                sky.Sleep(24f * 8f);
                yield return Frames(4);
                foreach (var who in life.People)
                    if (who.Met == who.Definition.Counted) failures.Add($"{who.Definition.Id}: a Lua de Sangue errou a lembrança");
            }

            foreach (var (part, hour) in new[] { ("retratos", 10.5f), ("retratos-tarde", 16f), ("retratos-noite", 19.6f), ("retratos-costas", 19.6f) })
            {
                if (!Wanted(part)) continue;
                var name = part.Replace("retratos", "retrato");
                hud.enabled = true;
                rig.enabled = true;
                var hits = new RaycastHit[8];
                foreach (var who in people)
                {
                    var id = who.Definition.Id;
                    sky.Set(hour, WeatherKind.Clear);
                    if (part == "retratos-costas" && life.SpotOf(who.Definition.PostAt(hour)).Seat <= 0f) continue;
                    var spot = life.SpotOf(who.Definition.PostAt(hour));
                    // Where a player would stop: in sight, on the same floor, within reach.
                    var feet = spot.At + Quaternion.Euler(0f, spot.Yaw, 0f) * Vector3.forward * 1.7f;
                    foreach (var aside in part == "retratos-costas" ? new[] { 180f, 150f, -150f, 110f, -110f, 70f, -70f } : new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 150f, -150f, 180f })
                    {
                        var spotted = spot.At + Quaternion.Euler(0f, spot.Yaw + aside, 0f) * Vector3.forward * 1.6f;
                        if (!life.Paths.Nearest(spotted, out var free, 0.7f)) continue;
                        var flat = Vector3.ProjectOnPlane(free - spot.At, Vector3.up).magnitude;
                        if (flat < 0.75f || flat > 2.3f || Mathf.Abs(free.y - spot.At.y) > 0.5f || Physics.Linecast(spot.At + Vector3.up * 1.25f, free + Vector3.up * 1.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        feet = free;
                        break;
                    }
                    motor.StandAt(feet + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.ProjectOnPlane(spot.At - feet, Vector3.up) + Vector3.forward * 0.001f).eulerAngles.y);
                    yield return Frames(40);
                    if (who.IsSleeping) continue;
                    life.Meet(who, world.Player);
                    if (life.Talk == null) { failures.Add("não falou com " + id); continue; }
                    // Once it is there nothing may stand before the lens.
                    var hidden = 0;
                    for (var i = 0; i < 95; i++)
                    {
                        yield return null;
                        if (i == 12 || i == 24 || i == 38) yield return Shot($"{name}-{id}-chega-{i}");
                        var eye = cam.transform.position;
                        var face = who.Head.position + Vector3.up * 0.085f;
                        if (i > 45 && Physics.SphereCastNonAlloc(eye, 0.04f, (face - eye).normalized, hits, (face - eye).magnitude - 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) > 0) hidden++;
                    }
                    yield return Shot(name + "-" + id);
                    var shot = PortraitShot.On(rig);
                    // The lens is only the portrait's between its turn and the next frame.
                    yield return new WaitForEndOfFrame();
                    var seen = cam.WorldToViewportPoint(who.Head.position + Vector3.up * 0.085f);
                    Debug.Log($"Moradores: {name} de {id}: {(shot.Framed ? "sim" : "não")}, rosto em {seen.x:0.00} {seen.y:0.00} a {seen.z:0.00} m, lado {shot.Angle:0}, tapado {hidden} quadros");
                    if (!shot.Framed) failures.Add("sem lugar para a câmera diante de " + id);
                    else if (seen.x < 0.25f || seen.x > 0.47f || seen.y < 0.42f || seen.y > 0.72f || seen.z > 1.75f) failures.Add($"rosto de {id} fora do quadro ({seen.x:0.00} {seen.y:0.00}, {seen.z:0.00} m)");
                    if (hidden > 6) failures.Add($"algo tapa o rosto de {id} por {hidden} quadros");
                    life.Leave();
                    yield return Frames(50);
                    if (shot.Weight > 0f) failures.Add("a câmera não voltou de " + id);
                }
            }

            if (Wanted("custo"))
            {
                hud.enabled = false;
                rig.enabled = false;
                Time.captureFramerate = 0;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                sky.Set(13.3f, WeatherKind.Clear);
                motor.StandAt(world.WorldAt(376f, 226f, 0.3f), 200f);
                var eye = world.WorldAt(383f, 232f, 3.2f);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(world.WorldAt(371f, 213f, 0.8f) - eye));
                cam.fieldOfView = 60f;
                yield return new WaitForSecondsRealtime(2f);
                var with = new List<float>();
                var without = new List<float>();
                for (var round = 0; round < 6; round++)
                {
                    foreach (var on in new[] { true, false })
                    {
                        life.gameObject.SetActive(on);
                        yield return new WaitForSecondsRealtime(0.6f);
                        for (var i = 0; i < 160; i++)
                        {
                            yield return null;
                            (on ? with : without).Add(Time.unscaledDeltaTime * 1000f);
                        }
                    }
                }
                life.gameObject.SetActive(true);
                with.Sort();
                without.Sort();
                Debug.Log($"Moradores: custo do quadro na praça, com {with[with.Count / 2]:0.00} ms, sem {without[without.Count / 2]:0.00} ms (medianas de {with.Count})");
                yield return Shot("custo");
            }

            foreach (var f in failures) Debug.LogError("Moradores: " + f);
            Debug.Log(failures.Count == 0 ? "Moradores: tudo certo" : $"Moradores: {failures.Count} problema(s)");
            for (var i = 0; i < 5; i++) yield return null;
            Application.Quit(failures.Count == 0 ? 0 : 1);
        }
    }
}
