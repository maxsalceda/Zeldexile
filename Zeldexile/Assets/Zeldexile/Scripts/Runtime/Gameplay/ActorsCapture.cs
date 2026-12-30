using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World;
using Zeldexile.World.Village;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot atores.png -zxatores": how the people of the valley act, in contact sheets of consecutive moments, seen by a
    /// camera of its own. "-zxquem matinta,jorge" picks people (the five of the first camp otherwise) and "-zxparte" parts:
    /// "corpo" (all around, whole and from the chest up), "trabalho" (a whole round of the work from three sides), "boca" (the
    /// face during the same round), "olhos" (the hero walks around, the eyes and the lids follow, two blinks frame by frame),
    /// "fala" (a talk, face and whole body), "anda" (rises, walks, turns, settles), "cama" (asleep) and "hora" (as far as the game
    /// shows people, by the hour and in the rain). "perfil" (only when requested) compares eight angles and six lights.
    /// Every part but "corpo" and "perfil" also writes the
    /// bones of each frame in a table, and "malha" the skinned bodies and what they hold, for Tools/Moradores/atores_mede.py.
    /// </summary>
    internal static class ActorsCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxatores", Sequence);

        private static readonly string[] Camp = { "matinta", "justino", "carmem", "jorge", "cosme", "rosalino", "chiquinha" };

        private static readonly HumanBodyBones[] Bones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes
        };

        /// <summary>One picture of many small ones: columns are moments, rows are views.</summary>
        private sealed class Sheet
        {
            private readonly Camera _cam;
            private readonly RegionWorld _world;
            private readonly int _w, _h, _cols, _rows;
            private readonly RenderTexture _tile;
            private readonly Texture2D _page;

            internal Sheet(Camera cam, RegionWorld world, int w, int h, int cols, int rows)
            {
                _cam = cam; _world = world; _w = w; _h = h; _cols = cols; _rows = rows;
                _tile = new RenderTexture(w, h, 24) { antiAliasing = 4 };
                _page = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false);
            }

            /// <summary>Call at the end of the frame. "way" goes from the subject to the lens.</summary>
            internal void Put(int col, int row, Vector3 focus, Vector3 way, float distance, float fov, float clear = 0f, Vector3? up = null)
            {
                // "clear": nothing farther than this from the subject hides it, be it a tent or a wall.
                _cam.nearClipPlane = clear > 0f ? Mathf.Max(0.03f, distance - clear) : 0.03f;
                _cam.transform.SetPositionAndRotation(focus + way * distance, Quaternion.LookRotation(-way, up ?? Vector3.up));
                _cam.fieldOfView = fov;
                _cam.targetTexture = _tile;
                _world.RenderFor(_cam);
                var active = RenderTexture.active;
                RenderTexture.active = _tile;
                _page.ReadPixels(new Rect(0, 0, _w, _h), col * _w, (_rows - 1 - row) * _h);
                RenderTexture.active = active;
                _cam.targetTexture = null;
            }

            internal void Save(string file)
            {
                File.WriteAllBytes(file, _page.EncodeToJPG(92));
                Object.Destroy(_page);
                _tile.Release();
            }
        }

        private static IEnumerator Sequence(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            string Asked(string flag) { var i = System.Array.IndexOf(args, flag); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            var parts = Asked("-zxparte")?.Split(',');
            var names = Asked("-zxquem")?.Split(',') ?? Camp;
            bool Wanted(string part) => parts == null || System.Array.IndexOf(parts, part) >= 0;
            yield return new WaitForSecondsRealtime(3f);
            var world = RegionWorld.Current;
            var life = world != null ? world.Village : null;
            if (life == null)
            {
                Debug.LogError("Atores: esta captura precisa do vale.");
                Application.Quit(1);
                yield break;
            }

            VillagerFace.Always = true;
            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            var motor = world.Motor;
            motor.CameraRig.enabled = false;
            var main = Camera.main;
            var sky = World.Atmosphere.AtmosphereController.Current;
            for (var i = 0; i < 1200 && !life.Paths.AllReady; i++) yield return null;

            // The game camera only keeps the place awake; this one photographs, with the same finish.
            var lens = Object.Instantiate(main.gameObject).GetComponent<Camera>();
            lens.name = "Câmera dos atores";
            foreach (var behaviour in lens.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name != "PostProcessLayer") Object.Destroy(behaviour);
            foreach (var listener in lens.GetComponents<AudioListener>()) Object.Destroy(listener);
            lens.enabled = false;
            lens.tag = "Untagged";
            lens.nearClipPlane = 0.03f;
            main.nearClipPlane = 0.03f;
            Time.captureFramerate = 60;
            var end = new WaitForEndOfFrame();
            var failures = new List<string>();

            IEnumerator Frames(int n)
            {
                for (var i = 0; i < n; i++) yield return null;
            }

            void HeroAt(Vector3 near, bool far)
            {
                var spot = far ? near + new Vector3(9f, 0f, 9f) : near;
                if (far) spot.y = world.GroundY(spot) + 40f;
                motor.StandAt(spot, 0f);
            }

            void Watch(VillagerActor who)
            {
                var way = Quaternion.Euler(-10f, who.transform.eulerAngles.y + 30f, 0f) * Vector3.forward;
                main.transform.SetPositionAndRotation(who.transform.position + Vector3.up + way * 2.6f, Quaternion.LookRotation(-way));
                main.fieldOfView = 50f;
            }

            Vector3 Way(VillagerActor who, float yaw, float pitch) => Quaternion.Euler(-pitch, who.transform.eulerAngles.y + yaw, 0f) * Vector3.forward;
            // The face turns with the head; the view of the body does not.
            Vector3 FaceWay(VillagerActor who, float yaw, float pitch) => who.Facing * Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            Vector3 FaceAt(VillagerActor who) => who.Head.position + who.Facing * new Vector3(0f, 0.075f, 0.05f);
            float Tall(VillagerActor who) => who.Head.position.y - who.transform.position.y + 0.22f;

            foreach (var name in names)
            {
                var who = life.Find(name);
                if (who == null) { failures.Add("não existe " + name); continue; }
                var post = who.Definition.PostAt(9f);
                var place = life.SpotOf(post).At;

                IEnumerator AtWork(int settle = 60)
                {
                    HeroAt(place, true);
                    sky.Set(9f, WeatherKind.Clear);
                    Watch(who);
                    yield return Frames(settle);
                    Watch(who);
                }

                StringBuilder table = null;
                void Write(int f)
                {
                    var p = who.transform.position;
                    var line = System.FormattableString.Invariant($"{f},{who.Step},{who.Current},{p.x:F4},{p.y:F4},{p.z:F4},{who.transform.eulerAngles.y:F2},{who.Face.Open:F3},{who.Face.Corner:F3},{who.Face.Shut:F3},{who.Face.Eyes.x:F2},{who.Face.Eyes.y:F2},{who.Slack:F4},{who.Face.Verge:F2},{(who.Planted(0) ? 1 : 0)},{(who.Planted(1) ? 1 : 0)},{who.Hover(0):F4},{who.Hover(1):F4},{who.Brim:F4}");
                    table.Append(line);
                    foreach (var bone in Bones)
                    {
                        var t = who.Body.GetBoneTransform(bone);
                        var q = t.rotation;
                        table.Append(System.FormattableString.Invariant($",{t.position.x:F5},{t.position.y:F5},{t.position.z:F5},{q.x:F5},{q.y:F5},{q.z:F5},{q.w:F5}"));
                    }
                    table.Append('\n');
                }

                void Open()
                {
                    table = new StringBuilder("quadro,fase,clipe,x,y,z,giro,boca,canto,palpebra,olhoX,olhoY,folga,converge,apoioE,apoioD,solaE,solaD,aro");
                    foreach (var bone in Bones) foreach (var axis in new[] { "px", "py", "pz", "qx", "qy", "qz", "qw" }) table.Append(',').Append(bone).Append('.').Append(axis);
                    table.Append('\n');
                }

                void Close(string part) => File.WriteAllText($"{stem}-{part}-{name}.csv", table.ToString());

                // With -zxparte perfil, render the same expression and pose from all sides.
                if (parts != null && Wanted("perfil"))
                {
                    who.Face.Hold(Mood.Calm);
                    yield return AtWork(95);
                    yield return end;
                    var head = who.Facing;
                    var focus = FaceAt(who) + head * new Vector3(0f, .057f, -.043f);
                    var up = head * Vector3.up;
                    var views = new Sheet(lens, world, 720, 800, 4, 2);
                    var angles = new[] { 0f, 30f, 45f, 60f, 90f, 180f, 0f, 0f };
                    for (var k = 0; k < angles.Length; k++)
                    {
                        var pitch = k == 6 ? 36f : k == 7 ? -32f : 0f;
                        views.Put(k%4, k/4, focus, FaceWay(who, -angles[k], pitch), 1.65f, 13.45f, .23f, up);
                    }
                    views.Save($"{stem}-perfil-{name}.jpg");
                    var lids = new Sheet(lens, world, 480, 400, 3, 1);
                    for (var k = 0; k < 3; k++)
                    {
                        who.Face.SetEyelids(1f - k * .5f, k * .5f);
                        lids.Put(k, 0, FaceAt(who), FaceWay(who, 0f, 0f), 1.65f, 6f, .23f, up);
                    }
                    lids.Save($"{stem}-palpebras-{name}.jpg");
                    var light = new Sheet(lens, world, 720, 800, 3, 2);
                    for (var moment = 0; moment < 2; moment++)
                    {
                        sky.Set(moment == 0 ? 9f : 22f, WeatherKind.Clear);
                        yield return end;
                        var root = who.transform;
                        var home = root.position;
                        var turn = root.rotation;
                        var local = Quaternion.Inverse(turn) * who.Facing;
                        var sun = (Vector3)Shader.GetGlobalVector("_ZxSunDir");
                        var toLight = Quaternion.LookRotation(Vector3.ProjectOnPlane(sun, Vector3.up));
                        try
                        {
                            // Move only between the evaluation of this pose and the next simulation step.
                            root.position = home + Vector3.up * 9f;
                            for (var k = 0; k < 3; k++)
                            {
                                root.rotation = toLight * Quaternion.Euler(0f, 90f*k, 0f) * Quaternion.Inverse(local);
                                who.UpdatePortraitLight();
                                var center = FaceAt(who) + who.Facing * new Vector3(0f, .057f, -.043f);
                                if (moment == 0 && k == 0)
                                {
                                    var study = new Sheet(lens, world, 720, 800, 3, 1);
                                    var skin = who.Skin.gameObject;
                                    var layer = skin.layer;
                                    var mask = lens.cullingMask;
                                    var flags = lens.clearFlags;
                                    var color = lens.backgroundColor;
                                    try
                                    {
                                        skin.layer = 30;
                                        lens.cullingMask = 1 << 30;
                                        lens.clearFlags = CameraClearFlags.SolidColor;
                                        lens.backgroundColor = new Color(.615f,.685f,.745f);
                                        // The drawn profile still shows the near eye and part of the cheek.
                                        // A true 90 degree profile is on the eight-view sheet above.
                                        var yaw = new[] { 0f, -42f, -75f };
                                        for (var j = 0; j < yaw.Length; j++)
                                            study.Put(j, 0, center, FaceWay(who, yaw[j], 0f), 1.65f, 13.45f, .23f, who.Facing * Vector3.up);
                                        study.Save($"{stem}-estudo-{name}.jpg");
                                    }
                                    finally
                                    {
                                        skin.layer = layer;
                                        lens.cullingMask = mask;
                                        lens.clearFlags = flags;
                                        lens.backgroundColor = color;
                                    }
                                }
                                light.Put(k, moment, center,
                                          FaceWay(who, 0f, 0f), 1.65f, 13.45f, .23f, who.Facing * Vector3.up);
                            }
                        }
                        finally
                        {
                            root.SetPositionAndRotation(home, turn);
                            who.UpdatePortraitLight();
                        }
                    }
                    light.Save($"{stem}-luz-{name}.jpg");
                    sky.Set(9f, WeatherKind.Clear);
                    who.Face.Hold(null);
                    yield return null;
                }

                if (Wanted("corpo"))
                {
                    yield return AtWork();
                    var sheet = new Sheet(lens, world, 480, 680, 8, 2);
                    yield return end;
                    var tall = Tall(who);
                    var middle = who.transform.position + Vector3.up * (tall * 0.5f);
                    for (var k = 0; k < 8; k++)
                    {
                        sheet.Put(k, 0, middle, Way(who, k * 45f, 6f), tall * 1.75f, 38f, 0.7f);
                        sheet.Put(k, 1, who.Head.position + Vector3.down * 0.04f, Way(who, k * 45f, 3f), 1.15f, 40f, 0.6f);
                    }
                    sheet.Save($"{stem}-corpo-{name}.jpg");
                    yield return null;
                }

                if (Wanted("trabalho") || Wanted("malha"))
                {
                    // 16 s, whole rounds of every work; a picture each quarter of a second.
                    yield return AtWork();
                    Open();
                    Sheet sheet = null;
                    const int step = 15, cols = 8, shots = 64;
                    for (var f = 0; f < step * shots; f++)
                    {
                        yield return end;
                        Write(f);
                        if (f % step == 0)
                        {
                            var k = f / step;
                            if (Wanted("malha")) Dump(who, $"{stem}-malha-{name}-{k:00}.bin");
                            if (Wanted("trabalho"))
                            {
                                if (k % cols == 0) sheet = new Sheet(lens, world, 400, 520, cols, 3);
                                var tall = Tall(who);
                                var middle = who.transform.position + Vector3.up * (tall * 0.64f);
                                sheet.Put(k % cols, 0, middle, Way(who, 18f, 4f), tall * 1.18f, 38f);
                                sheet.Put(k % cols, 1, middle, Way(who, 82f, 4f), tall * 1.18f, 38f);
                                sheet.Put(k % cols, 2, middle, Way(who, -70f, 14f), tall * 1.18f, 38f);
                                if (k % cols == cols - 1) sheet.Save($"{stem}-trabalho-{name}-{k / cols + 1}.jpg");
                            }
                        }
                        yield return null;
                    }
                    Close("trabalho");
                }

                if (Wanted("boca"))
                {
                    yield return AtWork();
                    Open();
                    Sheet sheet = null;
                    // Ten pictures a second for twelve seconds.
                    for (var f = 0; f < 720; f++)
                    {
                        yield return end;
                        Write(f);
                        if (f % 6 == 0)
                        {
                            var k = f / 6;
                            if (k % 40 == 0) sheet = new Sheet(lens, world, 300, 300, 10, 4);
                            sheet.Put(k % 10, k / 10 % 4, FaceAt(who) + who.Facing * new Vector3(0f, -0.03f, 0f), FaceWay(who, 28f, 0f), 0.72f, 34f);
                            if (k % 40 == 39) sheet.Save($"{stem}-boca-{name}-{k / 40 + 1}.jpg");
                        }
                        yield return null;
                    }
                    Close("boca");
                }

                if (Wanted("olhos"))
                {
                    yield return AtWork();
                    Open();
                    var sheet = new Sheet(lens, world, 400, 260, 6, 8);
                    // From one side to the other and back, at a step from the face.
                    var front = Quaternion.Euler(0f, life.SpotOf(post).Yaw, 0f);
                    for (var f = 0; f < 48 * 12; f++)
                    {
                        var turn = Mathf.Sin(f / 576f * Mathf.PI * 4f) * 80f;
                        var at = place + front * Quaternion.Euler(0f, turn, 0f) * Vector3.forward * 1.9f;
                        at.y = Mathf.Max(world.GroundY(at), place.y - 0.4f);
                        motor.StandAt(at, 0f);
                        yield return end;
                        Write(f);
                        if (f % 12 == 0) sheet.Put(f / 12 % 6, f / 72, FaceAt(who) + who.Facing * new Vector3(0f, 0.02f, 0f), FaceWay(who, 0f, 0f), 0.42f, 30f);
                        yield return null;
                    }
                    sheet.Save($"{stem}-olhos-{name}.jpg");
                    // Two blinks, every other frame.
                    var blinks = new Sheet(lens, world, 400, 260, 10, 2);
                    for (var row = 0; row < 2; row++)
                    {
                        for (var i = 0; i < 1200 && who.Face.Shut < 0.12f; i++) yield return null;
                        for (var c = 0; c < 10; c++)
                        {
                            yield return end;
                            blinks.Put(c, row, FaceAt(who) + who.Facing * new Vector3(0f, 0.02f, 0f), FaceWay(who, 0f, 0f), 0.42f, 30f);
                            yield return Frames(2);
                        }
                        yield return Frames(30);
                    }
                    blinks.Save($"{stem}-piscar-{name}.jpg");
                    Close("olhos");
                }

                if (Wanted("fala"))
                {
                    yield return AtWork();
                    var front = Quaternion.Euler(0f, life.SpotOf(post).Yaw + 20f, 0f);
                    var at = place + front * Vector3.forward * 1.7f;
                    at.y = Mathf.Max(world.GroundY(at), place.y - 0.4f);
                    motor.StandAt(at, 0f);
                    who.Attend(motor.transform);
                    yield return Frames(80);
                    Open();
                    Sheet body = null, face = null;
                    // Says for four seconds, listens for two; twice.
                    for (var f = 0; f < 720; f++)
                    {
                        who.Speech = f % 360 < 240 ? 1f : 0f;
                        yield return end;
                        Write(f);
                        if (f % 15 == 0)
                        {
                            var k = f / 15;
                            if (k % 24 == 0) { body = new Sheet(lens, world, 340, 460, 8, 3); face = new Sheet(lens, world, 340, 340, 8, 3); }
                            var tall = Tall(who);
                            // Beside the hero, never behind the shield on his back.
                            var towards = motor.transform.position - who.transform.position;
                            var aside = Mathf.DeltaAngle(who.transform.eulerAngles.y, Mathf.Atan2(towards.x, towards.z) * Mathf.Rad2Deg);
                            body.Put(k % 8, k / 8 % 3, who.transform.position + Vector3.up * (tall * 0.6f), Way(who, aside + 32f, 4f), tall * 1.3f, 38f);
                            face.Put(k % 8, k / 8 % 3, FaceAt(who), FaceWay(who, 14f, 0f), 0.72f, 34f);
                            if (k % 24 == 23) { body.Save($"{stem}-fala-corpo-{name}-{k / 24 + 1}.jpg"); face.Save($"{stem}-fala-rosto-{name}-{k / 24 + 1}.jpg"); }
                        }
                        yield return null;
                    }
                    who.Speech = 0f;
                    who.Attend(null);
                    Close("fala");
                }

                if (Wanted("anda") || Wanted("noite") && who.Definition.Nook != null)
                {
                    // The changes of the day that are walked: leaves one post and settles in the next.
                    var legs = name switch
                    {
                        "matinta" => new[] { 12f, 12.8f }, "justino" => new[] { 5.5f, 21.5f }, "carmem" => new[] { 8.85f, 9.70f }, "jorge" => new[] { 12f, 13f },
                        "cosme" => new[] { 7.85f, 17.5f }, "chiquinha" => new[] { 12f, 13f }, _ => new[] { who.Definition.Day[0].From, who.Definition.Day[who.Definition.Day.Length - 1].From }
                    };
                    // The end of the day of who changes for the night: behind the curtain, on the bed, asleep, and back in the morning.
                    var night = Wanted("noite") && who.Definition.Nook != null;
                    var word = night ? "noite" : "anda";
                    if (night) legs = name == "jorge" ? new[] { 20.5f, 23f, 6.5f } : new[] { 20f, 22f, 7f };
                    for (var leg = 0; leg < legs.Length; leg++)
                    {
                        HeroAt(place, true);
                        // The hour before, far enough to jump there; then the clock runs over the change.
                        sky.Set(legs[leg] - 2f, WeatherKind.Clear);
                        yield return Frames(3);
                        sky.Set(legs[leg] - 0.035f, WeatherKind.Clear);
                        yield return Frames(30);
                        var was = who.Goal;
                        for (var i = 0; i < 600 && ReferenceEquals(who.Goal, was); i++) { Watch(who); yield return null; }
                        if (ReferenceEquals(who.Goal, was)) { failures.Add($"{name} não saiu às {legs[leg]:0.0}"); continue; }
                        Open();
                        Sheet sheet = null;
                        var page = 0;
                        var k = 0;
                        var rest = 0;
                        for (var f = 0; f < 60 * (night ? 60 : 36) && rest < 90; f++)
                        {
                            Watch(who);
                            yield return end;
                            Write(f);
                            // The skin on the way, to measure what the legs and the back do to the cloth.
                            if (f % 15 == 7) Dump(who, $"{stem}-{(night ? "pano" : "passo")}-{name}-{leg + 1}-{f / 15:00}.bin");
                            if (who.Step == VillagerActor.Phase.Settled && !who.Changing) rest++;
                            if (f % 6 == 0)
                            {
                                if (k % 10 == 0) sheet = new Sheet(lens, world, 340, 500, 10, 3);
                                var tall = Tall(who);
                                var middle = who.transform.position + Vector3.up * (tall * 0.5f);
                                // In and out of bed they are seen from above, over the foot and from both sides.
                                var above = night && leg > 0 && who.Goal.Duty == Duty.Sleep || night && leg == 2 && who.Step == VillagerActor.Phase.Rising;
                                sheet.Put(k % 10, 0, middle, above ? Way(who, 55f, 48f) : Way(who, 90f, 4f), tall * 1.7f, 38f, 0.85f);
                                sheet.Put(k % 10, 1, middle, Way(who, 20f, above ? 34f : 4f), tall * 1.7f, 38f, 0.85f);
                                sheet.Put(k % 10, 2, middle, above ? Way(who, -55f, 48f) : Way(who, 180f, 8f), tall * 1.7f, 38f, 0.85f);
                                if (k % 10 == 9) sheet.Save($"{stem}-{word}-{name}-{leg + 1}-{++page:00}.jpg");
                                k++;
                            }
                            yield return null;
                        }
                        if (k % 10 != 0) sheet.Save($"{stem}-{word}-{name}-{leg + 1}-{++page:00}.jpg");
                        if (who.Lost > 0) failures.Add($"{name} perdeu o caminho");
                        Close(word + "-" + (leg + 1));
                        if (!night) continue;
                        if (who.Night != leg < 2) failures.Add($"{name} está com a roupa errada às {legs[leg]:0.0}");
                        if (leg > 0) continue;
                        // Half a minute of what they do there: whole from three sides, the face, and as the game shows it.
                        Open();
                        Sheet still = null;
                        for (var f = 0; f < 30 * 64; f++)
                        {
                            Watch(who);
                            yield return end;
                            Write(f);
                            if (f % 30 == 0)
                            {
                                var c = f / 30;
                                if (c % 8 == 0) still = new Sheet(lens, world, 440, 460, 8, 4);
                                if (c % 2 == 0) Dump(who, $"{stem}-sentado-{name}-{c / 2:00}.bin");
                                var middle = who.Body.GetBoneTransform(HumanBodyBones.Hips).position + Vector3.up * (Tall(who) * 0.12f);
                                still.Put(c % 8, 0, middle, Way(who, 20f, 8f), Tall(who) * 1.45f, 38f, 0.8f);
                                still.Put(c % 8, 1, middle, Way(who, name == "cosme" ? 85f : -88f, 6f), Tall(who) * 1.45f, 38f, name == "cosme" ? 0.42f : 0.8f);
                                still.Put(c % 8, 2, middle, Way(who, -50f, 24f), Tall(who) * 1.45f, 38f, 0.8f);
                                still.Put(c % 8, 3, FaceAt(who), FaceWay(who, 20f, -8f), 0.72f, 34f, 0.4f);
                                if (c % 8 == 7) still.Save($"{stem}-sentado-{name}-{c / 8 + 1}.jpg");
                            }
                            yield return null;
                        }
                        Close("sentado");
                        var wide = new Sheet(lens, world, 1100, 760, 2, 1);
                        var seen = who.Head.position + Vector3.down * 0.25f;
                        wide.Put(0, 0, seen, Way(who, name == "cosme" ? 16f : 18f, 9f), 3.0f, 48f, 1.6f);
                        wide.Put(1, 0, seen, Way(who, name == "cosme" ? -30f : -28f, 12f), 4.6f, 48f, 2.6f);
                        wide.Save($"{stem}-cena-{name}.jpg");
                    }
                }
                if (Wanted("cama"))
                {
                    // Asleep: from the sides, the foot, above and close to the face; again two seconds later.
                    HeroAt(place, true);
                    sky.Set(3f, WeatherKind.Clear);
                    yield return Frames(60);
                    var sheet = new Sheet(lens, world, 460, 460, 6, 2);
                    for (var row = 0; row < 2; row++)
                    {
                        Watch(who);
                        yield return Frames(120);
                        yield return end;
                        var hips = who.Body.GetBoneTransform(HumanBodyBones.Hips).position;
                        var middle = Vector3.Lerp(hips, who.Head.position, 0.45f);
                        for (var c = 0; c < 4; c++) sheet.Put(c, row, middle, Way(who, new[] { 90f, -90f, 20f, 160f }[c], new[] { 35f, 35f, 40f, 35f }[c]), 2.1f, 42f, 0.75f);
                        sheet.Put(4, row, middle, Way(who, 90f, 84f), 2.1f, 42f, 0.75f);
                        sheet.Put(5, row, who.Head.position, Way(who, 60f, 50f), 0.85f, 40f, 0.4f);
                    }
                    sheet.Save($"{stem}-cama-{name}.jpg");
                    Dump(who, $"{stem}-deitado-{name}.bin");
                    if (!who.IsSleeping) failures.Add(name + " não dorme às 3 h");
                    yield return null;
                }

                if (Wanted("hora"))
                {
                    // As the game shows people: from the shoulder of the hero and from afar, morning, evening, night and rain.
                    var sheet = new Sheet(lens, world, 640, 480, 4, 3);
                    for (var c = 0; c < 4; c++)
                    {
                        HeroAt(place, true);
                        sky.Set(new[] { 9f, 17.6f, 20f, 9.5f }[c], c == 3 ? WeatherKind.Rain : WeatherKind.Clear);
                        yield return Frames(90);
                        Watch(who);
                        yield return Frames(20);
                        yield return end;
                        var tall = Tall(who);
                        var middle = who.transform.position + Vector3.up * (tall * 0.6f);
                        sheet.Put(c, 0, middle, Way(who, 25f, 8f), 2.6f, 50f, 1.2f);
                        sheet.Put(c, 1, middle, Way(who, -35f, 10f), 4.5f, 50f, 1.8f);
                        sheet.Put(c, 2, middle, Way(who, 15f, 12f), 9f, 50f, 2.5f);
                    }
                    sheet.Save($"{stem}-hora-{name}.jpg");
                    yield return null;
                }

                Debug.Log("Atores: " + name + " pronto");
            }

            foreach (var f in failures) Debug.LogError("Atores: " + f);
            Debug.Log(failures.Count == 0 ? "Atores: tudo certo" : $"Atores: {failures.Count} problema(s)");
            yield return Frames(5);
            Application.Quit(failures.Count == 0 ? 0 : 1);
        }

        /// <summary>The body as it is drawn and what it holds, in the axes of the person.</summary>
        private static void Dump(VillagerActor who, string file)
        {
            using var w = new BinaryWriter(File.Create(file));
            var home = who.transform.worldToLocalMatrix;
            var baked = new Mesh();
            who.Skin.BakeMesh(baked, true);
            void Put(string name, Mesh mesh, Matrix4x4 at)
            {
                var verts = mesh.vertices;
                var uv = mesh.uv;
                var tris = mesh.triangles;
                w.Write(name);
                w.Write(verts.Length);
                w.Write(tris.Length);
                foreach (var v in verts) { var p = at.MultiplyPoint3x4(v); w.Write(p.x); w.Write(p.y); w.Write(p.z); }
                for (var i = 0; i < verts.Length; i++) { w.Write(uv.Length > i ? uv[i].x : 0f); w.Write(uv.Length > i ? uv[i].y : 0f); }
                foreach (var t in tris) w.Write(t);
            }

            Put("corpo", baked, home * who.Skin.transform.localToWorldMatrix);
            foreach (var thing in who.Things) Put(thing.name, thing.GetComponent<MeshFilter>().sharedMesh, home * thing.localToWorldMatrix);
            if (who.Cover != null) Put("Coberta", who.Cover.GetComponent<MeshFilter>().sharedMesh, home * who.Cover.localToWorldMatrix);
            w.Write("");
            Object.Destroy(baked);
        }
    }
}
