using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World;
using Object = UnityEngine.Object;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot figura.png -zxfigura" (either hero): opens the inventory in the middle of everything the hero does. For each
    /// situation it saves figura-SITUACAO-tela (the screen), -figura (the hero on it), -antes (how the screen used to draw him:
    /// the pose of the moment) and -volta (the game a moment after closing). Then figura-veste-* (gear changed with the screen
    /// open), figura-vira-* (turned by the mouse) and figura-vivo-* (one breath). Exits with code 1 if the figure's pose is not
    /// the same everywhere, if it stands still, or if the hero of the world does anything he would not have done with the same
    /// buttons released and no figure. "-zxparte situacoes,veste,custo" runs only those parts.
    /// </summary>
    internal static class FigureCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxfigura", Sequence);

        private const int Age = 40;

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = Environment.GetCommandLineArgs();
            var asked = Array.IndexOf(args, "-zxparte");
            var parts = asked >= 0 && asked + 1 < args.Length ? args[asked + 1].Split(',') : null;
            bool Wanted(string part) => parts == null || Array.IndexOf(parts, part) >= 0;
            yield return new WaitForSecondsRealtime(4f);
            for (var i = 0; i < 200; i++) yield return null;
            var world = RegionWorld.Current;
            var hud = Object.FindAnyObjectByType<GameHud>();
            var motor = world != null ? world.Motor : null;
            if (motor == null || hud == null || hud.Figure == null || motor.CameraRig == null)
            {
                Debug.LogError("Figura: faltam o vale, o herói, a HUD ou a figura do inventário.");
                Application.Quit(1);
                yield break;
            }

            var hero = world.Player;
            var view = motor.CameraRig;
            var body = motor.GetComponent<CharacterAnimator>().Rig;
            var combat = motor.GetComponent<PlayerCombat>();
            var figure = hud.Figure;
            var failures = 0;
            void Check(bool ok, string what)
            {
                Debug.Log((ok ? "Figura: " : "ERRO: figura: ") + what);
                if (!ok) failures++;
            }

            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            World.Atmosphere.AtmosphereController.Current.Set(10.5f, WeatherKind.Clear);
            var old = new GearStudio();
            var pad = InputSystem.AddDevice<Gamepad>();
            var end = new WaitForEndOfFrame();
            var held = new GamepadState();
            void Press(GamepadState state) => InputSystem.QueueStateEvent(pad, held = state);

            IEnumerator Frames(int n)
            {
                for (var i = 0; i < n; i++) yield return null;
            }

            IEnumerator Screenshot(string name)
            {
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            void Save(RenderTexture picture, string name)
            {
                var read = Read(picture);
                System.IO.File.WriteAllBytes(stem + "-" + name + ".png", read.EncodeToPNG());
                Object.Destroy(read);
            }

            IEnumerator Aim(float yaw, float pitch = 14f)
            {
                for (var i = 0; i < 6; i++)
                {
                    PlayerInputReader.ScriptedLook = new Vector2(Mathf.DeltaAngle(view.Yaw, yaw), view.Pitch - pitch) / 1.6f;
                    yield return null;
                    PlayerInputReader.ScriptedLook = Vector2.zero;
                    yield return null;
                }
            }

            void Release()
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = PlayerInputReader.ScriptedJump = false;
                PlayerInputReader.ScriptedLift = 0f;
                Press(new GamepadState());
            }

            void Heal()
            {
                hero.Health.HealFully();
                hero.Stamina.Refill();
                hero.Mana.Refill();
            }

            var road = world.WorldAt(500f, 112f) + new Vector3(-22f, 0f, 38f).normalized * 8f;
            road.y = world.GroundY(road);
            GameObject wall = null;

            // Each one ends in the frame in which the screen opens.
            IEnumerator Ground(float yaw = 0f)
            {
                Release();
                Heal();
                if (motor.Crouching)
                {
                    Press(new GamepadState().WithButton(GamepadButton.LeftStick));
                    yield return null;
                    Press(new GamepadState());
                }

                motor.StandAt(road, yaw);
                yield return Aim(yaw);
                yield return Frames(70);
            }

            IEnumerator Running()
            {
                yield return Ground();
                PlayerInputReader.ScriptedMove = Vector2.up;
                PlayerInputReader.ScriptedSprint = true;
                yield return Frames(47);
            }

            IEnumerator Jumping()
            {
                yield return Running();
                PlayerInputReader.ScriptedJump = true;
                yield return Frames(14);
            }

            IEnumerator Crouched()
            {
                yield return Ground();
                Press(new GamepadState().WithButton(GamepadButton.LeftStick));
                yield return null;
                Press(new GamepadState());
                PlayerInputReader.ScriptedMove = Vector2.up;
                yield return Frames(44);
            }

            IEnumerator Striking()
            {
                yield return Ground();
                PlayerInputReader.ScriptedHeavyPress = true;
                yield return Frames(26);
            }

            IEnumerator Drawing()
            {
                yield return Ground();
                for (var i = 0; i < 50; i++)
                {
                    Press(new GamepadState { rightTrigger = 1f });
                    yield return null;
                }
            }

            IEnumerator Struck()
            {
                yield return Ground();
                hero.Health.TakeDamage(6f, Element.None, true, Vector3.right);
                yield return Frames(7);
            }

            IEnumerator Swimming()
            {
                yield return Ground();
                motor.StandAt(world.Origin + new Vector3(752f, -1.2f, 440f), 95f);
                yield return Frames(60);
                yield return Aim(95f);
                PlayerInputReader.ScriptedMove = Vector2.up;
                yield return Frames(50);
            }

            IEnumerator Diving()
            {
                yield return Swimming();
                PlayerInputReader.ScriptedLift = -1f;
                yield return Frames(100);
            }

            IEnumerator Climbing()
            {
                yield return Ground();
                if (wall == null)
                {
                    wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.name = "Parede de bancada";
                    wall.transform.localScale = new Vector3(10f, 14f, 6f);
                }

                wall.transform.position = road + new Vector3(0f, -1f, 4.6f);
                wall.SetActive(true);
                Physics.SyncTransforms();
                PlayerInputReader.ScriptedMove = Vector2.up;
                yield return Frames(130);
            }

            IEnumerator Waving()
            {
                foreach (var slot in Armor.Slots) hero.Wear(new ArmorPiece(ArmorCatalog.Jacaranda, slot));
                yield return Ground();
                PlayerInputReader.ScriptedMove = Vector2.up;
                PlayerInputReader.ScriptedSprint = true;
                yield return Frames(50);
            }

            var situations = new List<(string name, Func<float, IEnumerator> start, Func<bool> right)>
            {
                ("parado", yaw => Ground(), () => motor.IsGrounded),
                ("virado", yaw => Ground(200f), () => motor.IsGrounded),
                ("correndo", yaw => Running(), () => motor.Sprinting && motor.Velocity.magnitude > 4f),
                ("saltando", yaw => Jumping(), () => motor.Current == PlayerMotor.State.Airborne),
                ("agachado", yaw => Crouched(), () => motor.Crouching),
                ("golpeando", yaw => Striking(), () => combat.ClipRunning),
                ("arco", yaw => Drawing(), () => combat.Aiming),
                ("apanhando", yaw => Struck(), () => hero.Health.Current < hero.Health.Max),
                ("nadando", yaw => Swimming(), () => motor.Current == PlayerMotor.State.Swimming),
                ("mergulhando", yaw => Diving(), () => motor.Diving),
                ("escalando", yaw => Climbing(), () => motor.Current == PlayerMotor.State.Climbing)
            };
            if (Heroes.Current == Heroes.Anahi) situations.Add(("onda", yaw => Waving(), () => motor.Waving));

            // Every outfit and every weapon goes through the bag: a full one would refuse the last ones without a word.
            PlayerCharacter.Bottomless = true;
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 1)), true, true);
            hero.TakeUpArms();
            yield return Frames(30);
            var joints = Joints(figure.Rig);
            var bones = Joints(body);
            Vector3[] pose = null;
            Texture2D portrait = null;

            if (Wanted("situacoes"))
            {
                // The takes are compared joint by joint, and no two loose strides are alike (LooseLimbs).
                LooseLimbs.Still = true;
                foreach (var (name, start, right) in situations)
                {
                    Time.captureFramerate = 60;
                    // With the buttons merely let go of, and then with the screen: the hero must not know the difference. Two such
                    // takes already differ by the waves and by his breath, so there are three, after one that is not counted.
                    var takes = new[] { new List<Vector3[]>(), new List<Vector3[]>(), new List<Vector3[]>(), new List<Vector3[]>(), new List<Vector3[]>() };
                    // Standing, his sway is wherever the clock has it: there his place, his speed and his meters are compared.
                    var from = name is "parado" or "virado" ? bones.Length : 0;
                    float Off(int one, int other, int to)
                    {
                        var most = 0f;
                        for (var i = 0; i < to; i++) most = Mathf.Max(most, Apart(takes[one][i], takes[other][i], from));
                        return most;
                    }

                    for (var take = 0; take < 5; take++)
                    {
                        var open = take == 4;
                        if (wall != null) wall.SetActive(false);
                        yield return start(0f);
                        var at = motor.transform.position;
                        if (open) Check(right(), $"{name}: a situação aconteceu");
                        yield return end;
                        if (open)
                        {
                            old.ShootHero(motor.transform, 0f);
                            Save((RenderTexture)old.Hero, name + "-antes");
                            hud.ShowGear(true);
                        }
                        else motor.Input.GameplayBlocked = true;

                        for (var i = 0; i < Age; i++)
                        {
                            yield return end;
                            takes[take].Add(State(motor, hero, bones, at));
                        }

                        if (open)
                        {
                            var far = Mathf.Min(Off(4, 1, Age), Off(4, 2, Age), Off(4, 3, Age));
                            var usual = Mathf.Max(Off(1, 2, Age), Off(1, 3, Age), Off(2, 3, Age));
                            Check(far < Mathf.Max(0.05f, usual * 2f), $"{name}: com a tela aberta o herói do mundo faz o mesmo (até {far * 100f:F1} cm; tomadas sem a tela diferem {usual * 100f:F1})");
                            var stands = Pose(figure, joints);
                            pose ??= stands;
                            var off = Apart(stands, pose);
                            // Her outfit is another one there, with heels.
                            var dressed = name == "onda";
                            Check(off < (dressed ? 0.16f : 0.012f), $"{name}: a figura está na mesma pose (até {off * 100f:F2} cm de diferença)");
                            Check(Mathf.Abs(figure.Yaw) < 0.01f, $"{name}: a figura está de frente");
                            var picture = Read(hud.FigurePicture);
                            var differs = portrait != null ? Differs(picture, portrait) : 0f;
                            // What he wears is the same in every situation, so the pictures are too, but for a strand of hair.
                            Check(dressed || differs < 0.02f, $"{name}: a imagem é a mesma ({differs:P2} dos pontos mudam)");
                            System.IO.File.WriteAllBytes($"{stem}-{name}-figura.png", picture.EncodeToPNG());
                            if (portrait == null) portrait = picture;
                            else Object.Destroy(picture);
                            yield return Screenshot(name + "-tela");
                            yield return end;
                            hud.ShowGear(false);
                            Check(!figure.gameObject.activeSelf, $"{name}: fechada, a figura não existe");
                        }
                        else
                        {
                            // The frames the pictures above take.
                            yield return Frames(2);
                            yield return end;
                            motor.Input.GameplayBlocked = false;
                        }

                        for (var i = 0; i < 30; i++)
                        {
                            yield return end;
                            takes[take].Add(State(motor, hero, bones, at));
                        }

                        if (!open) continue;
                        var all = takes[4].Count;
                        var after = Mathf.Min(Off(4, 1, all), Off(4, 2, all), Off(4, 3, all));
                        var noise = Mathf.Max(Off(1, 2, all), Off(1, 3, all), Off(2, 3, all));
                        Check(after < Mathf.Max(0.05f, noise * 2f), $"{name}: ao fechar, o herói segue igual (até {after * 100f:F1} cm; tomadas sem a tela diferem {noise * 100f:F1})");
                        var layers = 0;
                        foreach (var part in body.GetComponentsInChildren<Renderer>()) if (part.gameObject.layer == 31) layers++;
                        Check(layers == 0, $"{name}: nenhuma peça do herói ficou no estúdio");
                        yield return Screenshot(name + "-volta");
                    }
                }

                if (wall != null) wall.SetActive(false);
                LooseLimbs.Still = false;
            }

            if (Wanted("veste"))
            {
                Time.captureFramerate = 60;
                yield return Ground();
                hud.ShowGear(true);
                yield return Frames(Age);
                yield return end;
                var first = Pose(figure, joints);
                float moved = 0f;
                for (var i = 0; i <= 8; i++)
                {
                    Save(hud.FigurePicture, "vivo-" + i);
                    for (var k = 0; k < 15; k++) yield return end;
                    moved = Mathf.Max(moved, Apart(Pose(figure, joints), first));
                }

                Check(moved > 0.002f && moved < 0.06f, $"a figura respira e fica no lugar (até {moved * 100f:F1} cm)");
                foreach (var yaw in new[] { 90, 180, 270 })
                {
                    figure.Yaw = yaw;
                    yield return end;
                    yield return end;
                    Save(hud.FigurePicture, "vira-" + yaw);
                }

                figure.Yaw = 0f;
                IEnumerator Look(string name, bool sameGear = true)
                {
                    // One frame is all the change may take.
                    yield return end;
                    yield return end;
                    Save(hud.FigurePicture, "veste-" + name + "-ja");
                    for (var i = 0; i < 45; i++) yield return end;
                    Save(hud.FigurePicture, "veste-" + name);
                    Check(Whole(hud.FigurePicture), $"vestindo {name}: cabe inteiro no quadro");
                    figure.Yaw = 150f;
                    yield return end;
                    yield return end;
                    Save(hud.FigurePicture, "veste-" + name + "-costas");
                    Check(Whole(hud.FigurePicture, false), $"vestindo {name}: de costas, cabe da cabeça aos pés");
                    figure.Yaw = 0f;
                    var now = Pose(figure, joints);
                    if (!sameGear)
                    {
                        // With nothing at the hip the arms hang closer: the stance is the trunk and the legs.
                        var arms = 0f;
                        for (var i = 0; i < joints.Length; i++)
                        {
                            if (!joints[i].IsChildOf(figure.Rig.ArmL) && !joints[i].IsChildOf(figure.Rig.ArmR)) continue;
                            arms = Mathf.Max(arms, Vector3.Distance(now[i], first[i]));
                            now[i] = first[i];
                        }

                        Debug.Log($"Figura: vestindo {name}: os braços caem {arms * 100f:F1} cm mais perto");
                    }

                    var far = Apart(now, first);
                    // The heel of a boot lifts the whole body.
                    Check(far < 0.16f, $"vestindo {name}: a base é a mesma (até {far * 100f:F1} cm)");
                }

                foreach (var slot in Armor.Slots) hero.TakeOff(slot);
                yield return Look("nada");
                foreach (var set in new[] { ArmorCatalog.Cowhand, ArmorCatalog.CoralTree, ArmorCatalog.Jacaranda, ArmorCatalog.BlueMacaw })
                {
                    if (ItemDirectory.OnlyFor(set) is HeroDefinition only && only != Heroes.Current) continue;
                    foreach (var slot in Armor.Slots) hero.TakeOff(slot);
                    foreach (var slot in ArmorCatalog.SlotsOf(set)) hero.GiveArmor(new ArmorPiece(set, slot), true);
                    yield return Look(set.Id);
                }

                WeaponInstance Give(WeaponInstance made, bool left = false)
                {
                    hero.GiveWeapon(made, !left, true);
                    if (left) hero.Equip(made, true);
                    Check(hero.Weapon == made || hero.OffHand == made, $"{made.Name} está em uso");
                    return made;
                }

                WeaponInstance Forge(WeaponClass kind, int tier) => new WeaponInstance(WeaponCatalog.ForTier(kind, tier));
                Give(Forge(WeaponClass.OneHanded, 3));
                Give(Forge(WeaponClass.Shield, 3));
                yield return Look("espada-escudo");
                Give(Forge(WeaponClass.OneHanded, 2), true);
                yield return Look("duas-espadas");
                Give(Forge(WeaponClass.TwoHanded, 3));
                yield return Look("duas-maos", false);
                Give(Forge(WeaponClass.Spear, 3));
                yield return Look("lanca", false);
                Give(new WeaponInstance(WeaponCatalog.MacawStaff));
                yield return Look("cajado", false);
                hero.Unequip(GearKind.Weapon);
                hero.Unequip(GearKind.Shield);
                hero.Unequip(GearKind.Bow);
                yield return Look("desarmado", false);
                hud.ShowGear(false);
            }

            if (Wanted("custo"))
            {
                Time.captureFramerate = 0;
                // Held to the screen's pace every picture costs the same.
                (QualitySettings.vSyncCount, Application.targetFrameRate) = (0, -1);
                yield return Ground();
                hud.ShowGear(true);
                yield return Frames(60);
                // Turn and turn about, so that a slow moment of the machine weighs on all.
                var kinds = new[] { "antes", "agora", "sem figura nenhuma", "agora" };
                var times = Array.ConvertAll(kinds, _ => new List<float>());
                for (var round = 0; round < 32; round++)
                {
                    var kind = round % 4;
                    figure.gameObject.SetActive(kind % 2 == 1);
                    yield return Frames(20);
                    for (var i = 0; i < 150; i++)
                    {
                        if (kind == 0)
                        {
                            yield return end;
                            old.ShootHero(motor.transform, 0f);
                        }

                        yield return null;
                        times[kind].Add(Time.unscaledDeltaTime * 1000f);
                    }
                }

                for (var i = 0; i < kinds.Length; i++)
                {
                    var mean = 0f;
                    foreach (var time in times[i]) mean += time / times[i].Count;
                    times[i].Sort();
                    Debug.Log($"Figura: custo do quadro com a tela aberta, {kinds[i]}: {times[i][times[i].Count / 2]:F2} ms (mediana de {times[i].Count}), {mean:F2} ms em média");
                }

                figure.gameObject.SetActive(true);
                yield return Frames(20);
                yield return end;
                Weigh(figure);
                hud.ShowGear(false);
            }

            Release();
            old.Dispose();
            Debug.Log($"Figura: fim, {failures} falhas");
            Application.Quit(failures > 0 ? 1 : 0);
        }

        /// <summary>What each script of the figure takes of a frame, in the log.</summary>
        private static void Weigh(GearFigure figure)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            foreach (var script in figure.GetComponentsInChildren<MonoBehaviour>())
                foreach (var moment in new[] { "Update", "LateUpdate" })
                {
                    if (!script.enabled || script.GetType().GetMethod(moment, any, null, Type.EmptyTypes, null) is not { } method) continue;
                    if (script == figure) figure.Yaw += 0.01f;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (var i = 0; i < 100; i++) method.Invoke(script, null);
                    Debug.Log($"Figura: peso de {script.GetType().Name}.{moment}: {watch.Elapsed.TotalMilliseconds / 100f:F3} ms");
                }
        }

        private static Transform[] Joints(CharacterRig rig) => new[]
        {
            rig.Hips, rig.Chest, rig.Head, rig.ArmL, rig.ArmR, rig.ElbowL, rig.ElbowR, rig.WristL, rig.WristR,
            rig.LegL, rig.LegR, rig.KneeL, rig.KneeR, rig.AnkleL, rig.AnkleR, rig.ToesL, rig.ToesR
        };

        private static Vector3[] Pose(GearFigure figure, Transform[] joints) =>
            Array.ConvertAll(joints, joint => figure.transform.InverseTransformPoint(joint.position));

        /// <summary>Where the hero is and how, from where the situation left him, with his meters as lengths.</summary>
        private static Vector3[] State(PlayerMotor motor, PlayerCharacter hero, Transform[] bones, Vector3 from)
        {
            var all = new Vector3[bones.Length + 3];
            for (var i = 0; i < bones.Length; i++) all[i] = bones[i].position - from;
            all[bones.Length] = motor.transform.position - from;
            all[bones.Length + 1] = motor.Velocity * 0.1f;
            all[bones.Length + 2] = new Vector3(hero.Stamina.Current, hero.Health.Current, motor.Breath.Air * 10f) * 0.1f;
            return all;
        }

        private static float Apart(Vector3[] a, Vector3[] b, int from = 0)
        {
            var far = 0f;
            for (var i = from; i < a.Length; i++) far = Mathf.Max(far, Vector3.Distance(a[i], b[i]));
            return far;
        }

        private static Texture2D Read(RenderTexture picture)
        {
            var active = RenderTexture.active;
            var flat = RenderTexture.GetTemporary(picture.width, picture.height, 0);
            Graphics.Blit(picture, flat);
            RenderTexture.active = flat;
            var read = new Texture2D(flat.width, flat.height, TextureFormat.RGB24, false);
            read.ReadPixels(new Rect(0f, 0f, flat.width, flat.height), 0, 0);
            read.Apply(false);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(flat);
            return read;
        }

        /// <summary>
        /// Nothing touches the border of the picture: hat, staff and blade are all in it. Turned, the foot of something long on
        /// the back may pass its sides.
        /// </summary>
        private static bool Whole(RenderTexture picture, bool sides = true)
        {
            var read = Read(picture);
            var ground = read.GetPixel(1, 1);
            var whole = true;
            bool Bare(int x, int y)
            {
                var at = read.GetPixel(x, y);
                return Mathf.Abs(at.r - ground.r) + Mathf.Abs(at.g - ground.g) + Mathf.Abs(at.b - ground.b) < 0.06f;
            }

            for (var x = 0; x < read.width && whole; x++) whole = Bare(x, 1) && Bare(x, read.height - 2);
            for (var y = 0; y < read.height && whole && sides; y++) whole = Bare(1, y) && Bare(read.width - 2, y);
            Object.Destroy(read);
            return whole;
        }

        private static float Differs(Texture2D a, Texture2D b)
        {
            Color32[] left = a.GetPixels32(), right = b.GetPixels32();
            var count = 0;
            for (var i = 0; i < left.Length; i++)
                if (Mathf.Abs(left[i].r - right[i].r) + Mathf.Abs(left[i].g - right[i].g) + Mathf.Abs(left[i].b - right[i].b) > 36) count++;
            return (float)count / left.Length;
        }
    }
}
