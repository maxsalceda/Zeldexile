using System;
using Pilot = Zeldexile.Player.PlayerInputReader;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// Build check: "Exzel.exe -zxshot C:\path\shot.png" saves one screenshot after a few seconds
    /// and quits. Lets a test pipeline see what the real build renders. Does nothing otherwise.
    /// With "-zxdev" the shot shows the developer menu open, playing a clip.
    /// </summary>
    public sealed class BuildCapture : MonoBehaviour
    {
        /// <summary>
        /// Normal launches open the title. Captures default to Vale dos Pomares. "-ilha" opens the trial island,
        /// "-vitrine" the hero showcase; "-vale" stays accepted.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OpenShowcase()
        {
            var args = Environment.GetCommandLineArgs();
            var current = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            string wanted = null;
            if (Array.IndexOf(args, "-vitrine") >= 0) wanted = "Showcase";
            else if (Array.IndexOf(args, "-ilha") >= 0) wanted = "Prototype";
            else if (Array.IndexOf(args, "-vale") >= 0) wanted = "ValeInicial";
            else if (current == "Abertura" && !StartsAtTitle(args) && Array.IndexOf(args, "-zxshot") >= 0)
                wanted = "ValeInicial";
            if (wanted != null && wanted != current) UnityEngine.SceneManagement.SceneManager.LoadScene(wanted);
        }

        /// <summary>Captures of the title and of the saved journey go through the menu, like a player.</summary>
        internal static bool StartsAtTitle(string[] args) => Array.IndexOf(args, "-zxmenu") >= 0 || Array.IndexOf(args, "-zxsalvar") >= 0 || Array.IndexOf(args, "-zxcarga") >= 0;

        /// <summary>"-zxheroi anahi" with any launch: who is played, above the journey's own hero. Null without it.</summary>
        internal static readonly string Hero = Asked("-zxheroi");

        private static string Asked(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, flag);
            return i < 0 ? null : i + 1 < args.Length ? args[i + 1] : "";
        }

        /// <summary>A capture of the wrong hero would pass for a good one: it ends before it starts.</summary>
        private static IEnumerator Refuse()
        {
            yield return null;
            Application.Quit(1);
        }

        /// <summary>Waits for something that may never come: whoever asks looks again afterwards.</summary>
        internal static IEnumerator Until(Func<bool> done, float seconds)
        {
            for (var end = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < end;) yield return null;
        }

        private static readonly System.Collections.Generic.List<(string flag, Func<string, IEnumerator> run)> Extras = new();

        /// <summary>
        /// Adds a capture sequence owned by another file: "-zxshot path.png flag" runs it with the image path.
        /// Call it from a BeforeSceneLoad initializer, so the sequence is known when the capture is installed.
        /// </summary>
        public static void Register(string flag, Func<string, IEnumerator> run) => Extras.Add((flag, run));

        /// <summary>Captures that show him as he starts, or compare what he carries: his hands are left alone.</summary>
        private static readonly string[] Unarmed = { "-zxkaya", "-zxcorpo", "-zxrosto", "-zxcorposet", "-zxmaos", "-zxsalvar", "-zxmenu", "-zxparte", "-zxlugares", "-zxmoradores", "-zxatores", "-zxvale", "-zxlocal", "-zxponto", "-zxcds", "-zxnc", "-zxjeito", "-zxsemjanela", "-zxonda", "-zxcarga", "-zxparadas", "-zxmarchas", "-zxcalcado", "-zxfolga", "-zxpente" };

        /// <summary>The hero starts with empty hands; the captures of combat, clips and HUD want the stick and the lid from his bag.</summary>
        private static IEnumerator Arm()
        {
            var until = Time.realtimeSinceStartup + 20f;
            Zeldexile.Player.PlayerCharacter hero = null;
            while (hero == null && Time.realtimeSinceStartup < until)
            {
                yield return null;
                hero = FindAnyObjectByType<Zeldexile.Player.PlayerCharacter>();
            }

            if (hero != null) hero.TakeUpArms();
        }

        /// <summary>"-zxsem Body,Legs" beside -zxroupa: these pieces of the set stay off (names of ArmorSlot).</summary>
        private static bool Without(Zeldexile.Domain.ArmorSlot slot)
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zxsem");
            return at >= 0 && at + 1 < args.Length && Array.IndexOf(args[at + 1].Split(','), slot.ToString()) >= 0;
        }

        /// <summary>"-zxroupa vaqueiro" with any capture: the hero wears that whole set of armour in it.</summary>
        private static IEnumerator Clothe(string id)
        {
            var set = Zeldexile.Domain.ArmorCatalog.Find(id);
            if (set == null) Debug.LogError("Captura: não há armadura \"" + id + "\".");
            var until = Time.realtimeSinceStartup + 20f;
            Zeldexile.Player.PlayerCharacter hero = null;
            while (set != null && hero == null && Time.realtimeSinceStartup < until)
            {
                yield return null;
                hero = FindAnyObjectByType<Zeldexile.Player.PlayerCharacter>();
            }

            if (hero != null)
                foreach (var slot in Zeldexile.Domain.ArmorCatalog.SlotsOf(set))
                    if (!Without(slot)) hero.GiveArmor(new Zeldexile.Domain.ArmorPiece(set, slot), wear: true);
        }

        // Whoever is at the computer must not steer a capture: only the devices its own script adds count.
        private static void Silence(InputDevice device)
        {
            if (!device.native) return;
            InputSystem.ResetDevice(device);
            InputSystem.DisableDevice(device);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            if (Hero != null && !Heroes.Has(Hero))
            {
                Debug.LogError("Captura: não há herói \"" + Hero + "\". Use -zxheroi com " + string.Join(" ou ", Heroes.All.Select(h => h.Id)) + ".");
                var refusal = new GameObject("Captura recusada");
                DontDestroyOnLoad(refusal);
                refusal.AddComponent<BuildCapture>().StartCoroutine(Refuse());
                return;
            }

            var index = Array.IndexOf(args, "-zxshot");
            if (index < 0 || index + 1 >= args.Length) return;
            // A capture must keep running even if its window never gets focus.
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var device in InputSystem.devices.ToArray()) Silence(device);
            InputSystem.onDeviceChange += (device, change) =>
            {
                if (change == InputDeviceChange.Added) Silence(device);
            };
            var go = new GameObject("Captura de build");
            DontDestroyOnLoad(go);
            IEnumerator extra = null;
            foreach (var (flag, run) in Extras)
            {
                if (Array.IndexOf(args, flag) < 0) continue;
                extra = run(args[index + 1]);
                break;
            }
            var routine = extra != null ? extra
                : Array.IndexOf(args, "-zxpickup") >= 0 ? JumpSequence(args[index + 1], pickup: true)
                : Array.IndexOf(args, "-zxstride") >= 0 ? JumpSequence(args[index + 1], stride: true)
                : Array.IndexOf(args, "-zxgrove") >= 0 ? GroveSequence(args[index + 1])
                : Array.IndexOf(args, "-zxpilgrim") >= 0 ? Pilgrim(args[index + 1])
                : Array.IndexOf(args, "-zxcontrols") >= 0 ? Controls(args[index + 1])
                : Array.IndexOf(args, "-zxcompass") >= 0 ? CompassSequence(args[index + 1])
                : Array.IndexOf(args, "-zxchase") >= 0 ? Chase(args[index + 1])
                : Array.IndexOf(args, "-zxsquall") >= 0 ? Squall(args[index + 1])
                : Array.IndexOf(args, "-zxsky") >= 0 ? SkySequence(args[index + 1])
                : Array.IndexOf(args, "-zxrunas") >= 0 ? Reactions(args[index + 1])
                : Array.IndexOf(args, "-zximpact") >= 0 ? JumpSequence(args[index + 1], impact: true)
                : Array.IndexOf(args, "-zxorchard") >= 0 ? Orchard(args[index + 1])
                : Array.IndexOf(args, "-zxloot") >= 0 ? IslandLoot(args[index + 1])
                : Array.IndexOf(args, "-zxcamp") >= 0 ? CampSequence(args[index + 1])
                : Array.IndexOf(args, "-zxcrouch") >= 0 ? JumpSequence(args[index + 1], true)
                : Array.IndexOf(args, "-zxbridge") >= 0 ? BridgeSequence(args[index + 1])
                : Array.IndexOf(args, "-zxglide") >= 0 ? GlideSequence(args[index + 1])
                : Array.IndexOf(args, "-zxwall") >= 0 ? WallSequence(args[index + 1])
                : Array.IndexOf(args, "-zxclimb") >= 0 ? ClimbSequence(args[index + 1])
                : Array.IndexOf(args, "-zxswim") >= 0 ? SwimSequence(args[index + 1])
                : Array.IndexOf(args, "-zxprofile") >= 0 ? ProfileSequence(args[index + 1], Array.IndexOf(args, "-zxstill") >= 0)
                : Array.IndexOf(args, "-zxface") >= 0 || Array.IndexOf(args, "-zxfigure") >= 0 ? FaceSequence(args[index + 1])
                : Array.IndexOf(args, "-zxbow") >= 0 ? ArcherySequence(args[index + 1])
                : Array.IndexOf(args, "-zxhero") >= 0 ? HeroSequence(args[index + 1])
                : Array.IndexOf(args, "-zxjump") >= 0 ? JumpSequence(args[index + 1])
                : Array.IndexOf(args, "-zxdodge") >= 0 ? DuelSequence(args[index + 1], true)
                : Array.IndexOf(args, "-zxduel") >= 0 ? DuelSequence(args[index + 1])
                : Array.IndexOf(args, "-zxfield") >= 0 ? FieldSequence(args[index + 1])
                : Array.IndexOf(args, "-zxvistas") >= 0 ? ViewSequence(args[index + 1])
                : Array.IndexOf(args, "-zxclips") >= 0 ? ClipSequence(args[index + 1])
                : Array.IndexOf(args, "-zxwalk") >= 0 ? WalkSequence(args[index + 1])
                : Array.IndexOf(args, "-zxdev") >= 0 ? DevMenuShot(args[index + 1])
                : Capture(args[index + 1]);
            var capture = go.AddComponent<BuildCapture>();
            if (Array.Exists(args, a => a.StartsWith("-zx") && a != "-zxshot" && a != "-zxroupa" && a != "-zxsem" && a != "-zxcajado" && a != "-zxarma" && a != "-zxheroi" && a != "-zxpenteado" && Array.IndexOf(Unarmed, a) < 0)) capture.StartCoroutine(Arm());
            var clothes = Array.IndexOf(args, "-zxroupa");
            if (clothes >= 0 && clothes + 1 < args.Length) capture.StartCoroutine(Clothe(args[clothes + 1]));
            if (Array.IndexOf(args, "-zxcajado") >= 0) capture.StartCoroutine(HoldStaff());
            var arm = Array.IndexOf(args, "-zxarma");
            if (arm >= 0 && arm + 1 < args.Length) capture.StartCoroutine(Wield(args[arm + 1]));
            var hair = Array.IndexOf(args, "-zxpenteado");
            if (hair >= 0) capture.StartCoroutine(Comb(hair + 1 < args.Length ? args[hair + 1] : ""));
            capture.StartCoroutine(routine);
        }

        /// <summary>"-zxpenteado solto" with any capture: the hero wears that hairstyle in it (Hairstyles).</summary>
        private static IEnumerator Comb(string id)
        {
            Zeldexile.Player.PlayerCharacter hero = null;
            while (hero == null)
            {
                yield return null;
                hero = FindAnyObjectByType<Zeldexile.Player.PlayerCharacter>();
            }

            var style = Hairstyles.Find(Heroes.Current, id);
            if (style.Id != id) Debug.LogError("Captura: " + Heroes.Current.Name + " não tem o penteado \"" + id + "\". Há: " + string.Join(", ", Hairstyles.Of(Heroes.Current).Select(s => s.Id)) + ".");
            hero.Comb(style);
        }

        /// <summary>"-zxarma jura_guaraci": that weapon, by the name it has for the console, in place of the usual ones in any capture.</summary>
        private static IEnumerator Wield(string name)
        {
            Zeldexile.Player.PlayerCharacter hero = null;
            while (hero == null)
            {
                yield return null;
                hero = FindAnyObjectByType<Zeldexile.Player.PlayerCharacter>();
            }

            // After the arms every capture takes up.
            for (var i = 0; i < 20; i++) yield return null;
            var weapon = ItemDirectory.Find(name)?.Make()?.Weapon;
            if (weapon == null || !hero.GiveWeapon(weapon, true, true)) Debug.LogError("Captura: não há a arma " + name + ", ou ela não coube na bolsa.");
        }

        /// <summary>"-zxcajado": the magic staff in any capture, on the back until something brings it to the hand ("-zxcajado mao" keeps it there).</summary>
        private static IEnumerator HoldStaff()
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zxcajado");
            var inHand = at + 1 < args.Length && args[at + 1] == "mao";
            Zeldexile.Player.PlayerCharacter hero = null;
            while (hero == null)
            {
                yield return null;
                hero = FindAnyObjectByType<Zeldexile.Player.PlayerCharacter>();
            }

            // After the arms every capture takes up.
            for (var i = 0; i < 20; i++) yield return null;
            var staff = new Zeldexile.Domain.WeaponInstance(Zeldexile.Domain.WeaponCatalog.MacawStaff);
            if (!hero.GiveWeapon(staff, true, true)) Debug.LogError("Captura: o cajado não coube na bolsa.");
            var combat = hero.GetComponent<Zeldexile.Player.PlayerCombat>();
            while (inHand && combat != null)
            {
                combat.KeepStance();
                yield return null;
            }
        }

        /// <summary>
        /// "-zxshot path.png -zxwalk": on an open stretch of road, with the game's own camera square to it, six frames of the
        /// heavy attack (path-pesado-1..6), six of the walk (path-andar-1..6) and of the trot (path-trotar-1..6), the braking (path-frear-01..12), two standing
        /// still a half-breath apart, from the side (path-parado-1..2) and from the front (path-parado-frente-1..2), and six
        /// sprinting (path-correr-1..6); then the game quits. The step is fixed and the view is set by heading, so neither the
        /// speed of the machine nor the size of the screen changes the course. Exits with code 1 if the hero leaves the
        /// ground, is not whole and in profile in the picture, is hidden, or if the legs do not move.
        /// </summary>
        private static IEnumerator WalkSequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            const int Rate = 30;
            Time.captureFramerate = Rate;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 4 * Rate; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            var rig = motor != null ? motor.GetComponent<CharacterAnimator>()?.Rig : null;
            var cam = Camera.main;
            if (rig == null || cam == null || motor.CameraRig == null)
            {
                Debug.LogError("Caminhada: a captura precisa do herói e da câmera do vale.");
                Application.Quit(1);
                yield break;
            }

            foreach (var other in EnemyBrain.Active.ToArray()) other.enabled = false;
            World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            // The list of keys would cover the trailing foot.
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            // The main road east of the first camp: a straight stretch with nothing standing on it or beside it.
            var from = new Vector2(574f, 164.7f);
            var to = new Vector2(598f, 184.4f);
            var course = Mathf.Atan2(to.x - from.x, to.y - from.y) * Mathf.Rad2Deg;
            var ahead = Quaternion.Euler(0f, course, 0f) * Vector3.forward;
            var faults = 0;
            var strides = new System.Collections.Generic.List<float>();
            var end = new WaitForEndOfFrame();

            void Fault(string what)
            {
                faults++;
                Debug.LogError("Caminhada: " + what);
            }

            // At the start of the stretch, looking along it, with the view square to it.
            IEnumerator Stand()
            {
                Pilot.ScriptedMove = Vector2.zero;
                Pilot.ScriptedSprint = false;
                motor.StandAt(world.WorldAt(from.x, from.y), course);
                motor.CameraRig.Face(course - 90f);
                for (var i = 0; i < Rate; i++) yield return null;
            }

            IEnumerator Shot(string name, bool profile = true)
            {
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return end;
                var feet = motor.Feet;
                var eye = cam.transform.position;
                var low = cam.WorldToViewportPoint(feet);
                var high = cam.WorldToViewportPoint(rig.Head.position + Vector3.up * 0.3f);
                var side = Vector3.Dot(motor.transform.forward, cam.transform.right);
                var stride = Vector3.Dot(rig.AnkleL.position - rig.AnkleR.position, ahead);
                if (name.StartsWith("andar")) strides.Add(stride);
                Debug.Log(FormattableString.Invariant($"Caminhada {name}: {motor.Current}, {motor.Velocity.magnitude:F2} m/s, lente a {Vector3.Distance(eye, feet + Vector3.up):F2} m, perfil {side:F2}, passada {stride:F2} m, em {feet.x - world.Origin.x:F1} {feet.z - world.Origin.z:F1}"));
                if (!motor.IsGrounded) Fault($"{name}: o herói saiu do chão ({motor.Current}).");
                if (low.z <= 0f || high.z <= 0f || low.y < 0f || high.y > 1f || Mathf.Min(low.x, high.x) < 0.05f || Mathf.Max(low.x, high.x) > 0.95f)
                    Fault($"{name}: o herói não está inteiro no quadro.");
                if (profile && side < 0.9f) Fault($"{name}: o herói não está de lado ({side:F2}).");
                foreach (var at in new[] { feet + Vector3.up * 0.35f, rig.Hips.position, rig.Head.position })
                    if (Physics.Linecast(eye, at, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        Fault($"{name}: {hit.collider.name} tapa o herói.");
            }

            IEnumerator Shots(string name, int count, int every, bool profile = true)
            {
                for (var i = 1; i <= count; i++)
                {
                    yield return Shot(name + "-" + i, profile);
                    for (var k = 0; k < every; k++) yield return null;
                }
            }

            yield return Stand();
            Pilot.ScriptedHeavyPress = true;
            for (var i = 0; i < 9; i++) yield return null;
            yield return Shots("pesado", 6, 9);
            for (var i = 0; i < Rate; i++) yield return null;

            // Sideways to the view, so the camera sees the gait in profile.
            yield return Stand();
            Pilot.ScriptedMove = Vector2.right * 0.5f;
            for (var i = 0; i < 2 * Rate; i++) yield return null;
            yield return Shots("andar", 6, 5);
            Pilot.ScriptedMove = Vector2.right;
            for (var i = 0; i < Rate; i++) yield return null;
            yield return Shots("trotar", 6, 4);
            // Hold the profile through deceleration and the trailing foot's last step.
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 1; i <= 12; i++)
            {
                yield return Shot("frear-" + i.ToString("D2"));
                yield return null;
            }

            for (var i = 0; i < 2 * Rate; i++) yield return null;
            yield return Shots("parado", 2, 42);
            motor.CameraRig.Face(motor.transform.eulerAngles.y + 180f);
            for (var i = 0; i < Rate; i++) yield return null;
            yield return Shots("parado-frente", 2, 42, false);

            yield return Stand();
            Pilot.ScriptedMove = Vector2.right;
            Pilot.ScriptedSprint = true;
            for (var i = 0; i < Rate; i++) yield return null;
            yield return Shots("correr", 6, 3);

            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            Time.captureFramerate = 0;
            if (strides.Max() - strides.Min() < 0.25f) Fault("as pernas não mudam de posição entre os quadros de andar.");
            Debug.Log($"Caminhada: {faults} falhas.");
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit(faults == 0 ? 0 : 1);
        }

        /// <summary>
        /// "-zxshot path.png -zxclips": the bone-for-bone clips seen from the side. The left button draws the sword from
        /// the waist (path-sacar-1..6) and the first basic swing follows (path-ataque1-1..6); a second press chains the
        /// second swing (path-ataque2-1..6), and a third the last one (path-ataque3-1..6); the sheathe button puts the sword back (path-guardar-1..6); then the hero
        /// sprints sideways to the camera (path-correr-1..6) and the game quits.
        /// </summary>
        private static IEnumerator ClipSequence(string path)
        {
            var stem = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path) ?? "", System.IO.Path.GetFileNameWithoutExtension(path));
            yield return new WaitForSecondsRealtime(4f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = new Vector2(1.6f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.5f);

            var combat = FindAnyObjectByType<Zeldexile.Player.PlayerCombat>();
            var rig = combat != null ? combat.Rig : null;
            if (combat != null && Array.IndexOf(Environment.GetCommandLineArgs(), "-zxmetal") >= 0)
                combat.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), equip: true, silent: true);
            float Length(Zeldexile.Characters.DirectClip clip) => clip != null ? clip.Duration : 1.2f;

            Zeldexile.Player.PlayerInputReader.ScriptedAttackPress = true;
            yield return Frames(stem + "-sacar-", Length(rig?.DrawSword));
            // Into the first swing: press again so the second one follows it.
            var first = Length(rig?.BasicAttack1);
            yield return Frames(stem + "-ataque1-", first * 0.5f, 3);
            Zeldexile.Player.PlayerInputReader.ScriptedAttackPress = true;
            yield return Frames(stem + "-ataque1-", first * 0.5f, 3, 4);
            var second = Length(rig?.BasicAttack2);
            yield return Frames(stem + "-ataque2-", second * 0.5f, 3);
            Zeldexile.Player.PlayerInputReader.ScriptedAttackPress = true;
            yield return Frames(stem + "-ataque2-", second * 0.5f, 3, 4);
            yield return Frames(stem + "-ataque3-", Length(rig?.BasicAttack3));
            yield return new WaitForSecondsRealtime(0.6f);
            Zeldexile.Player.PlayerInputReader.ScriptedSheathePress = true;
            yield return Frames(stem + "-guardar-", Length(rig?.SheatheSword));

            yield return new WaitForSecondsRealtime(0.8f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = new Vector2(-1.6f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = Vector2.zero;
            Zeldexile.Player.PlayerInputReader.ScriptedMove = new Vector2(1f, 0f);
            Zeldexile.Player.PlayerInputReader.ScriptedSprint = true;
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Frames(stem + "-correr-", Length(rig?.Sprint));
            Zeldexile.Player.PlayerInputReader.ScriptedMove = null;
            Zeldexile.Player.PlayerInputReader.ScriptedSprint = false;
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        // "-zxprofile": two true profiles, both three-quarter views and the front.
        // "-zxstill" keeps only the middle frame of each hold, with identical timing.
        private static IEnumerator ProfileSequence(string path, bool still)
        {
            Time.captureFramerate = 30;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 36; i++) yield return null;
            var motor = RegionWorld.Current?.Motor;
            var head = motor?.GetComponent<CharacterAnimator>()?.Rig?.Head;
            var cam = Camera.main;
            if (head == null || cam == null)
            {
                Debug.LogError("Profile capture requires the valley hero and camera.");
                Application.Quit(1);
                yield break;
            }
            if (motor.CameraRig != null) motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            World.Atmosphere.AtmosphereController.Current?.Set(15.5f, WeatherKind.Clear);
            var stem = System.IO.Path.ChangeExtension(path, null);
            cam.nearClipPlane = 0.035f;
            cam.fieldOfView = 15.5f;
            float angle = -90f;

            // Sample the joint after the animation and skin drivers. In the reference
            // pose the chin and crown are 31 mm below and 216 mm above this pivot.
            void FrameHead(Camera camera)
            {
                if (camera != cam) return;
                var centre = head.position + head.up * 0.092f;
                var view = head.rotation * (Quaternion.Euler(0f, angle, 0f) * Vector3.forward);
                cam.transform.SetPositionAndRotation(centre + view * 1.12f, Quaternion.LookRotation(-view, Vector3.up));
            }

            Camera.onPreCull += FrameHead;
            try
            {
                for (int i = 0; i < 180; i++)
                {
                    // Twelve frames at each landmark, 30 frames between them.
                    int step = i / 42;
                    int local = i % 42;
                    angle = -90f + 45f * (step + Mathf.SmoothStep(0f, 1f, (local - 11f) / 31f));
                    if (!still || local == 6)
                        ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                    yield return null;
                }
            }
            finally
            {
                Camera.onPreCull -= FrameHead;
                Pilot.ScriptedMove = null;
                Time.captureFramerate = 0;
            }
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit();
        }

        // "-zxface": record the natural blink, gaze and weight shifts with the
        // regular runtime rig. No expression or bone overrides in this sequence.
        private static IEnumerator FaceSequence(string path)
        {
            Time.captureFramerate = 30;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 25; i++) yield return null;
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var rig = world?.Motor?.GetComponent<CharacterAnimator>()?.Rig;
            if (rig == null || rig.Head == null || cam == null)
            {
                Debug.LogError("Face capture requires the valley hero and camera.");
                Application.Quit(1);
                yield break;
            }
            var root = world.Motor.transform;
            if (world.Motor.CameraRig != null) world.Motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            var block = new MaterialPropertyBlock();
            Debug.Log($"Portrait mesh {skin.sharedMesh.bounds} texture {skin.sharedMaterial.mainTexture.width}");
            var stem = System.IO.Path.ChangeExtension(path, null);
            cam.nearClipPlane = 0.035f;
            cam.fieldOfView = 29f;
            var focus = rig.Head.position + Vector3.up * 0.065f;
            // -zxface -zxeffort also follows the head through changes of gait.
            var figure = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxfigure") >= 0;
            var effort = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxeffort") >= 0;
            var frameEnd = new WaitForEndOfFrame();
            var previous = 0f;
            for (int i = 0; i < (figure ? 300 : 180); i++)
            {
                float yaw = Mathf.SmoothStep(10f, -9f, (i-55f) / 73f);
                if (figure)
                {
                    // Open on the shoulders, then pull back for a full-body
                    // evaluation of arm swing, transition to sprint and braking.
                    var pull = Mathf.SmoothStep(0f, 1f, (i - 7f) / 67f);
                    Pilot.ScriptedMove = i < 48 || i >= 254 ? Vector2.zero : Vector2.up * (i < 151 ? 0.5f : 1f);
                    Pilot.ScriptedSprint = i >= 202 && i < 254;
                    yaw = 22f - 94f * Mathf.SmoothStep(0f, 1f, i / 188f)
                        + 63f * Mathf.SmoothStep(0f, 1f, (i - 202f) / 97f);
                    focus = root.position + Vector3.up * Mathf.Lerp(1.347f, 0.794f, pull);
                    cam.fieldOfView = Mathf.Lerp(23f, 45f, pull);
                }
                else if (effort)
                {
                    float speed = i < 16 || i >= 147 ? 0f : i < 51 ? 0.5f : 1f;
                    Pilot.ScriptedMove = Vector2.up * speed;
                    Pilot.ScriptedSprint = i >= 85 && i < 147;
                    yaw = Mathf.Lerp(0f, -65f, Mathf.SmoothStep(0f, 1f, (i - 88) / 55f));
                    focus = rig.Head.position + Vector3.up * 0.051f;
                }
                var q = Quaternion.Euler(figure ? 6f : -5f, root.eulerAngles.y + 180f + yaw, 0f);
                cam.transform.SetPositionAndRotation(focus - q * Vector3.forward * (figure ? 2.58f : effort ? 0.975f : 0.8f), q);
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return frameEnd;
                skin.GetPropertyBlock(block);
                var face = block.GetVector("_ZxFace");
                if (i % 15 == 0 || previous > 0f || face.x > 0f)
                    Debug.Log($"Face {i} {face:F2} head={root.InverseTransformDirection(rig.Head.forward):F2} height={rig.Head.position.y-root.position.y:F3}");
                previous = face.x;
                yield return null;
            }
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit();
        }

        // Capture a real over-the-shoulder shot, side steps and a smooth return to exploration.
        private static IEnumerator ArcherySequence(string path)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 68; i++) yield return null;
            var player = RegionWorld.Current?.Player;
            if (player == null || !player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 2)), true, true))
            {
                Debug.LogError("Bow capture requires the valley and a free bow slot.");
                Application.Quit(1);
                yield break;
            }
            var stem = System.IO.Path.ChangeExtension(path, null);
            var arrows = player.Arrows;
            var pad = InputSystem.AddDevice<Gamepad>();
            for (int i = 0; i < 132; i++)
            {
                var state = new GamepadState { rightTrigger = i >= 13 && i < 109 ? 1f : 0f };
                if (i == 53 || i == 90) state = state.WithButton(GamepadButton.West);
                if (i >= 29 && i < 40) state.rightStick = new Vector2(-0.27f, 0.13f);
                if (i >= 72 && i < 82) state.rightStick = new Vector2(0.22f, -0.11f);
                InputSystem.QueueStateEvent(pad, state);
                Pilot.ScriptedMove = i >= 44 && i < 74 ? Vector2.right * 0.5f : Vector2.zero;
                yield return null;
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
            }
            InputSystem.RemoveDevice(pad);
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            Debug.Log($"Arco: {arrows - player.Arrows} disparos.");
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit(arrows - player.Arrows == 2 ? 0 : 1);
        }

        // "-zxshot path.png -zxhero": actual gameplay rig from several angles, with
        // the normal camera's post processing and automatic exposure in the valley.
        private static IEnumerator HeroSequence(string path)
        {
            Time.captureFramerate = 30;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 65; i++) yield return null;
            var world = RegionWorld.Current;
            var cam = Camera.main;
            if (world == null || world.Motor == null || cam == null)
            {
                Debug.LogError("Hero capture requires the valley player and camera.");
                Application.Quit(1);
                yield break;
            }
            var motor = world.Motor;
            var root = motor.transform;
            if (motor.CameraRig != null) motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            cam.nearClipPlane = 0.035f;
            cam.fieldOfView = 30f;
            var stem = System.IO.Path.ChangeExtension(path, null);
            var sky = Zeldexile.World.Atmosphere.AtmosphereController.Current;
            sky?.Set(10f, WeatherKind.Clear);
            IEnumerator Portrait(string name, float yaw, float y, float distance, float pitch)
            {
                var focus = root.position + Vector3.up * (y - 0.08f);
                var q = Quaternion.Euler(pitch, root.eulerAngles.y + 180f + yaw, 0f);
                cam.transform.SetPositionAndRotation(focus - q * Vector3.forward * distance, q);
                for (int i = 0; i < 9; i++) yield return null;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return new WaitForEndOfFrame();
            }
            yield return Portrait("frente", 0f, 0.89f, 3.85f, 2f);
            yield return Portrait("esquerda", -75f, 0.89f, 3.85f, 5f);
            yield return Portrait("costas", 163f, 0.89f, 3.85f, 4f);
            yield return Portrait("direita", 81f, 0.89f, 3.85f, 3f);
            yield return Portrait("rosto", 0f, 1.56f, 0.97f, 1f);
            yield return Portrait("perfil", -46f, 1.54f, 1.05f, 1f);
            yield return Portrait("cinto", -62f, 0.9f, 1.66f, 13f);
            yield return Portrait("bolsa", 124f, 1.02f, 1.9f, 8f);
            yield return Portrait("botas", -17f, 0.27f, 1.44f, 16f);
            if (world.Player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), equip: true, silent: true))
                yield return Portrait("bainha", -97f, 0.64f, 2.18f, 5f);
            if (world.Player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 1)), equip: true, silent: true))
            {
                yield return Portrait("arco-costas", 165f, 1.08f, 3.44f, 3f);
                var pad = InputSystem.AddDevice<Gamepad>();
                InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
                for (int i = 0; i < 23; i++) yield return null;
                yield return Portrait("arco-lado", -92f, 1.32f, 2.72f, 2f);
                yield return Portrait("arco-frente", 33f, 1.38f, 2.68f, 2f);
                yield return Portrait("arco-alto", 103f, 1.25f, 2.86f, 39f);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                InputSystem.RemoveDevice(pad);
                for (int i = 0; i < 18; i++) yield return null;
            }
            sky?.Set(17.8f, WeatherKind.Clear);
            yield return Portrait("tarde", 24f, 1.39f, 1.86f, 3f);
            sky?.Set(23f, WeatherKind.Clear);
            yield return Portrait("noite", -24f, 1.39f, 1.86f, 3f);
            for (int i = 0; i < 12; i++) yield return null;
            Application.Quit();
        }

        private struct ViewTotals
        {
            private long _triangles;
            private int _matrices, _batches;

            public void Add(long triangles, int matrices)
            {
                _triangles += triangles;
                _matrices += matrices;
                _batches++;
            }

            public override string ToString() => $"triangulos={_triangles} matrizes={_matrices} lotes={_batches}";
        }

        // Count the actual mesh and instance slice selected for this view, including shadow casters.
        // This measures InstancedNature submissions, separate from the streamed grass renderer.
        private static void RenderView(RegionWorld world, Camera cam, string id)
        {
            var all = new ViewTotals();
            var vegetation = new ViewTotals();
            var ferns = new ViewTotals();
            void Count(Camera target, string model, Mesh mesh, int matrices)
            {
                if (target != cam) return;
                long triangles = (long)(mesh.GetIndexCount(0) / 3) * matrices;
                all.Add(triangles, matrices);
                if (model.StartsWith("ponte_", StringComparison.Ordinal) ||
                    model.StartsWith("rocha_", StringComparison.Ordinal) ||
                    model.StartsWith("seixo_", StringComparison.Ordinal)) return;
                vegetation.Add(triangles, matrices);
                if (model.StartsWith("samambaia_", StringComparison.Ordinal)) ferns.Add(triangles, matrices);
            }

            var nature = world.Nature;
            if (nature != null) nature.CaptureBatch += Count;
            try
            {
                world.RenderFor(cam);
            }
            finally
            {
                if (nature != null) nature.CaptureBatch -= Count;
            }
            Debug.Log($"ZXVISTAS ponto={id} InstancedNature[{all}] vegetacao[{vegetation}] samambaias[{ferns}]");
        }

        /// <summary>
        /// "-zxshot path.png -zxvistas": every documented camera spot of the open-world region (entrance, valley,
        /// woods, lookout...) at 10 h with clear sky, saved as path-{id}.png at 1600 x 900, then the game quits.
        /// </summary>
        private static IEnumerator ViewSequence(string path)
        {
            var stem = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path) ?? "", System.IO.Path.GetFileNameWithoutExtension(path));
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var main = Camera.main;
            if (world != null && main != null)
            {
                Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, Zeldexile.Domain.WeatherKind.Clear);
                yield return new WaitForSecondsRealtime(0.5f);
                var cam = Instantiate(main.gameObject).GetComponent<Camera>();
                foreach (var b in cam.GetComponents<MonoBehaviour>())
                    if (b.GetType().Name != "PostProcessLayer")
                        Destroy(b);
                foreach (var l in cam.GetComponents<AudioListener>()) Destroy(l);
                cam.enabled = false;
                cam.farClipPlane = 3000f;
                yield return null;
                var rt = new RenderTexture(1600, 900, 24);
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                void SaveView(string id)
                {
                    var active = RenderTexture.active;
                    cam.targetTexture = rt;
                    RenderView(world, cam, id);
                    cam.targetTexture = null;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    RenderTexture.active = active;
                    System.IO.File.WriteAllBytes(stem + "-" + id + ".png", tex.EncodeToPNG());
                }

                foreach (var s in world.Data.shots)
                {
                    cam.fieldOfView = s.fov;
                    cam.transform.SetPositionAndRotation(world.WorldAt(s.u, s.v, s.above), Quaternion.Euler(s.pitch, s.yaw, 0f));
                    SaveView(s.id);
                    yield return null;
                }

                cam.fieldOfView = 55f;
                cam.transform.SetPositionAndRotation(world.Origin + new Vector3(749f, 1.15f, 300f), Quaternion.Euler(21f, 28f, 0f));
                SaveView("nenufares");
                cam.fieldOfView = 46f;
                cam.transform.SetPositionAndRotation(world.WorldAt(566f, 712.1f, 26.4f), Quaternion.Euler(4f, 145f, 0f));
                SaveView("astrolabio");
                void Bridge(string label, float u, float v, float above, float yaw, float pitch, float fov)
                {
                    cam.fieldOfView = fov;
                    cam.transform.SetPositionAndRotation(world.WorldAt(u, v, above), Quaternion.Euler(pitch, yaw, 0f));
                    SaveView("ponte_" + label);
                }
                Bridge("piso", 469.73f, 531.44f, 1.65f, 50f, 8f, 57f);
                Bridge("baixa", 475f, 547f, 1.58f, 144f, -4f, 58f);
                Bridge("alta", 911f, 274f, 3.7f, 138f, -9f, 62f);
                Bridge("foz", 600.35f, 504.91f, 1.6f, 192f, 13f, 58f);
                void Camp(string id, float u, float v, float above, float yaw, float pitch, float fov)
                {
                    cam.fieldOfView = fov;
                    cam.transform.SetPositionAndRotation(world.WorldAt(u, v, above), Quaternion.Euler(pitch, yaw, 0f));
                    SaveView("pouso_" + id);
                }
                Camp("chegada", 505f, 119f, 1.65f, 56f, 11f, 56f);
                Camp("caldeirao", 507.9f, 120.6f, 1.26f, 56f, 18f, 54f);
                Camp("abrigo", 513.9f, 120.2f, 1.72f, 308f, 12f, 57f);
                Camp("bagagem", 510.85f, 124.04f, 1.18f, 45f, 11f, 59f);
                Camp("trilha", 496.3f, 120.2f, 1.33f, -32f, 13f, 52f);
                Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(21.75f, WeatherKind.Clear);
                yield return new WaitForSecondsRealtime(0.62f);
                Camp("noite", 505f, 119f, 1.65f, 56f, 11f, 56f);
                Camp("fogo", 507.9f, 120.6f, 1.26f, 56f, 18f, 54f);
                Destroy(cam.gameObject);
                Destroy(tex);
                rt.Release();
            }

            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        /// <summary>Frames numbered from <paramref name="first"/>, spread evenly over <paramref name="seconds"/>.</summary>
        private static IEnumerator Frames(string prefix, float seconds, int count = 6, int first = 1)
        {
            for (var i = 0; i < count; i++)
            {
                yield return new WaitForSecondsRealtime(seconds / count);
                ScreenCapture.CaptureScreenshot(prefix + (first + i) + ".png");
            }
        }

        /// <summary>"-zxshot path.png -zxdev": opens the developer menu and plays the captured run in it, then saves the shot.</summary>
        private static IEnumerator DevMenuShot(string path)
        {
            yield return new WaitForSecondsRealtime(5f);
            var menu = FindAnyObjectByType<Zeldexile.UI.DevMenu>();
            if (menu != null)
            {
                menu.Toggle();
                menu.Play("Correr");
            }

            yield return new WaitForSecondsRealtime(1.2f);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        // A reproducible pass through the meadow. Measure real frame times before
        // switching to fixed-step recording so PNG encoding never pollutes the sample.
        private static IEnumerator FieldSequence(string path)
        {
            yield return new WaitForSecondsRealtime(5f);
            var stem = System.IO.Path.ChangeExtension(path, null);
            var times = new System.Collections.Generic.List<float>(512);
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 4f)
            {
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000f);
            }
            times.Sort();
            Debug.Log($"Vale 4s: {times.Count / (Time.realtimeSinceStartup - start):F1} FPS, mediana {times[times.Count/2]:F1} ms, p95 {times[(times.Count-1)*95/100]:F1} ms");
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = new Vector2(-0.14f, 0.48f);
            for (int i = 0; i < 192; i++)
            {
                if (i == 48) Pilot.ScriptedMove = new Vector2(-0.28f, 1f);
                if (i == 82) Pilot.ScriptedSprint = true;
                if (i == 112) Pilot.ScriptedJump = true;
                if (i == 145) Pilot.ScriptedSprint = false;
                if (i == 152) Pilot.ScriptedMove = Vector2.right;
                if (i == 173) Pilot.ScriptedMove = Vector2.zero;
                yield return null;
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
            }
            yield return null;
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            Time.captureFramerate = 0;
            var sky = Zeldexile.World.Atmosphere.AtmosphereController.Current;
            foreach (var hour in new[] { 17.5f, 23f, 12f })
            {
                sky?.Set(hour, hour == 12f ? Domain.WeatherKind.Rain : Domain.WeatherKind.Clear);
                yield return new WaitForSecondsRealtime(1.5f);
                ScreenCapture.CaptureScreenshot(stem + "-hora" + (int)hour + ".png");
            }
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        // "-zxshot duel.png -zxduel": 9 seconds at 24 fps. Keep the opponent at its
        // post so changes of distance and bearing come from the actual player motor.
        private static IEnumerator DuelSequence(string path, bool dodge = false)
        {
            yield return new WaitForSecondsRealtime(4f);
            var motor = FindAnyObjectByType<Player.PlayerMotor>();
            if (motor == null || motor.Targeting == null || motor.CameraRig == null)
            {
                Debug.LogError("Duel requires the player, targeting and camera in the valley.");
                Application.Quit(1);
                yield break;
            }

            var stem = System.IO.Path.ChangeExtension(path, null);
            var forward = Quaternion.Euler(0f, motor.CameraRig.Yaw, 0f) * Vector3.forward;
            var probe = motor.transform.position + forward * 5.6f + Vector3.up * 3f;
            if (!Physics.Raycast(probe, Vector3.down, out var ground, 8f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
            {
                Debug.LogError("Duel could not find the ground in front of the player.");
                Application.Quit(1);
                yield break;
            }

            var opponent = new GameObject("Sentinela de treino");
            opponent.transform.SetPositionAndRotation(ground.point + Vector3.up * 0.1f, Quaternion.LookRotation(-forward));
            var controller = opponent.AddComponent<CharacterController>();
            controller.height = 1.6f;
            controller.radius = 0.45f;
            controller.center = Vector3.up * 0.8f;
            var rig = CharacterRig.Build(opponent.transform, RigStyle.ForTier(EnemyTier.Red));
            var brain = opponent.AddComponent<EnemyBrain>();
            brain.Setup(EnemyFamily.Grunt, EnemyTier.Red, null);
            var animator = opponent.AddComponent<CharacterAnimator>();
            animator.Rig = rig;
            animator.Source = brain;

            if (dodge)
            {
                yield return DodgeSequence(stem, motor, brain);
                yield break;
            }

            // The same tap / hold / release timing as a real pad. Only the move stick
            // uses the build override so its angle and magnitude are independent of dead zones.
            var pad = InputSystem.AddDevice<Gamepad>();
            Time.captureFramerate = 24;
            var failed = false;
            for (var i = 0; i < 216; i++)
            {
                var state = new GamepadState();
                if (i < 15)
                {
                    state.rightStick = Vector2.up;
                    state = state.WithButton(GamepadButton.RightStick);
                }
                if (i < 2 || i >= 70 && i < 130 || i >= 180 && i < 182)
                    state = state.WithButton(GamepadButton.LeftShoulder);
                InputSystem.QueueStateEvent(pad, state);
                Pilot.ScriptedMove = i < 48 ? Vector2.zero
                    : i < 78 ? Vector2.right * 0.56f
                    : i < 108 ? Vector2.left * 0.56f
                    : i < 132 ? Vector2.down * 0.5f
                    : i < 156 ? new Vector2(0.4f, 0.48f)
                    : i < 180 ? new Vector2(-0.4f, -0.4f)
                    : Vector2.zero;
                Pilot.ScriptedSheathePress = i == 186;
                yield return null;
                if (i >= 6 && i < 180 && motor.Targeting.Target != brain) failed = true;
                if (i >= 188 && motor.Targeting.Target != null) failed = true;
                if (i % 12 == 0)
                {
                    var local = motor.transform.InverseTransformDirection(motor.Velocity);
                    Debug.Log($"Duel {i:D3} lock={motor.Targeting.Target == brain} guard={motor.Input.GuardHeld} right={local.x:F2} forward={local.z:F2}");
                }
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
            }
            yield return null;
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            InputSystem.RemoveDevice(pad);
            if (failed) Debug.LogError("Duel: unexpected lock state during capture.");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(failed ? 1 : 0);
        }

        // A sidestep each way, a backstep, an interrupted slash into a
        // forward diagonal evade, a buffered attack, then an unlocked dodge.
        private static IEnumerator DodgeSequence(string stem, Player.PlayerMotor motor, EnemyBrain brain)
        {
            var combat = motor.GetComponent<Player.PlayerCombat>();
            var rig = motor.GetComponent<CharacterAnimator>().Rig;
            combat.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            var pad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Time.captureFramerate = 24;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Pilot.ScriptedMove = null;
            var end = new WaitForEndOfFrame();
            var csv = new System.Text.StringBuilder(32768);
            csv.AppendLine("frame,state,lock,clip,sword,x,y,z,yaw,vx,vy,vz,hipX,hipY,hipZ,head,left,right,handL,handR,tilt");
            for (int i = 0; i < 238; i++)
            {
                var state = new GamepadState();
                if (i < 16)
                {
                    state.rightStick = Vector2.up;
                    state = state.WithButton(GamepadButton.RightStick);
                }
                if (i < 2 || i >= 179 && i < 181) state = state.WithButton(GamepadButton.LeftShoulder);
                if (i == 51 || i == 78 || i == 103 || i == 129)
                    state = state.WithButton(GamepadButton.North);
                if (i == 126 || i == 135) state = state.WithButton(GamepadButton.West);
                if (i >= 51 && i <= 53) state.leftStick = Vector2.right;
                if (i >= 78 && i <= 80) state.leftStick = Vector2.left;
                if (i >= 129 && i <= 131) state.leftStick = new Vector2(0.55f, 0.86f);
                InputSystem.QueueStateEvent(pad, state);
                InputSystem.QueueStateEvent(keyboard, i == 204 ? new KeyboardState(Key.C, Key.D) : new KeyboardState());
                yield return null;
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                var p = motor.transform.position;
                var v = motor.Velocity;
                var h = rig.Hips.position;
                var tilt = Vector3.Angle(Vector3.up, rig.Head.position - h);
                csv.AppendLine(FormattableString.Invariant($"{i},{motor.Current},{(motor.Targeting.Target == brain ? 1 : 0)},{combat.CurrentClip},{combat.Sword},{p.x:F5},{p.y:F5},{p.z:F5},{motor.transform.eulerAngles.y:F2},{v.x:F4},{v.y:F4},{v.z:F4},{h.x:F4},{h.y:F4},{h.z:F4},{rig.Head.position.y:F4},{rig.AnkleL.position.y:F4},{rig.AnkleR.position.y:F4},{rig.WristL.position.y:F4},{rig.WristR.position.y:F4},{tilt:F3}"));
            }
            InputSystem.RemoveDevice(pad);
            InputSystem.RemoveDevice(keyboard);
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit();
        }

        // "-zxshot jump.png -zxjump": three profile jumps followed by a reversal and
        // slow walk. Approach the first straight of Circuito do Vale using the stick,
        // preserving the controller contacts, stamina and animation history.
        private static IEnumerator JumpSequence(string path, bool sneak = false, bool pickup = false, bool impact = false, bool stride = false)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 72; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            var rig = motor != null ? motor.GetComponent<CharacterAnimator>()?.Rig : null;
            if (rig == null || motor.CameraRig == null)
            {
                Debug.LogError("Jump capture requires the hero and camera in Vale Inicial.");
                Application.Quit(1);
                yield break;
            }

            var road = new Vector3(-22f, 0f, 38f).normalized;
            var yaw = Mathf.Atan2(road.x, road.z) * Mathf.Rad2Deg - 90f;
            for (var i = 0; i < 18; i++)
            {
                Pilot.ScriptedLook = Vector2.right * Mathf.DeltaAngle(motor.CameraRig.Yaw, yaw) / (1.6f * (18 - i));
                yield return null;
            }
            Pilot.ScriptedLook = Vector2.zero;
            var start = world.WorldAt(500f, 112f) + road * 8f;
            for (var i = 0; i < 60; i++)
            {
                var to = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f) * (start - motor.transform.position);
                Pilot.ScriptedMove = Vector2.ClampMagnitude(new Vector2(to.x, to.z) * 0.9f, 1f);
                yield return null;
            }
            Pilot.ScriptedMove = Vector2.right * 0.5f;
            for (var i = 0; i < 24; i++) yield return null;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 36; i++) yield return null;

            var stem = System.IO.Path.ChangeExtension(path, null);
            if (stride)
            {
                yield return StrideSequence(stem, motor, rig);
                yield break;
            }
            if (impact)
            {
                yield return Impacts(stem, motor, rig);
                yield break;
            }
            if (pickup)
            {
                yield return Gather(stem, motor, world, null);
                yield break;
            }
            if (sneak)
            {
                yield return CrouchSequence(stem, motor, rig);
                yield break;
            }
            var csv = new System.Text.StringBuilder(32768);
            csv.AppendLine("frame,state,vy,speed,hipsY,leftAnkleY,rightAnkleY,sprintPhase,sprintWeight,groundY,rootY,x,z,yaw");
            var end = new WaitForEndOfFrame();
            using var mix = new CaptureMix(stem);
            var jumps = 0;
            var landings = 0;
            var grounded = motor.IsGrounded;
            for (var i = 0; i < 264; i++)
            {
                Pilot.ScriptedMove = i < 48 ? Vector2.zero
                    : i < 168 ? Vector2.right
                    : i < 204 ? Vector2.left
                    : i < 250 ? Vector2.left * 0.38f
                    : Vector2.zero;
                Pilot.ScriptedSprint = i >= 108 && i < 168;
                Pilot.ScriptedJump = i == 12 || i == 72 || i == 132;
                yield return null;
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                // Match the rendered pose after both procedural IK and direct clip playback.
                yield return end;
                mix.Render(true);
                if (motor.IsGrounded != grounded)
                {
                    grounded = motor.IsGrounded;
                    if (grounded) landings++;
                    else jumps++;
                    Debug.Log($"Jump {i:D3} {motor.Current} vy={motor.Velocity.y:F3}");
                }
                var root = motor.transform.position;
                var v = motor.Velocity;
                var speed = new Vector2(v.x, v.z).magnitude;
                var floor = Physics.Raycast(root + Vector3.up * 0.5f, Vector3.down, out var hit, 5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : float.NaN;
                var sprint = rig.Sprint != null && rig.Direct != null && rig.Direct.Current == rig.Sprint;
                var phase = sprint ? Mathf.Repeat(rig.Direct.Time / rig.Sprint.Duration, 1f) : -1f;
                var weight = sprint ? rig.Direct.Weight : 0f;
                float Height(Transform joint) => joint != null ? joint.position.y - root.y : float.NaN;
                csv.AppendLine(FormattableString.Invariant($"{i},{motor.Current},{v.y:F5},{speed:F5},{Height(rig.Hips):F5},{Height(rig.AnkleL):F5},{Height(rig.AnkleR):F5},{phase:F5},{weight:F5},{floor:F5},{root.y:F5},{root.x:F5},{root.z:F5},{motor.transform.eulerAngles.y:F3}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            mix.Dispose();
            Time.captureFramerate = 0;
            var failed = jumps != 3 || landings != 3;
            if (failed) Debug.LogError($"Jump: {jumps} takeoffs and {landings} landings, expected three each.");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(failed ? 1 : 0);
        }

        // "-zxswim": walk in from the beach, swim, tread water, hurry for a second and return.
        // Measure the actual skinned pose relative to the same plane used by the motor.
        private static IEnumerator SwimSequence(string path)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 36; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world?.Motor;
            var rig = motor?.GetComponent<CharacterAnimator>()?.Rig;
            var cam = Camera.main;
            if (rig == null || cam == null || world.Water.LakeVolume == null)
            {
                Debug.LogError("Swim capture requires the lake, player and camera.");
                Application.Quit(1);
                yield break;
            }
            var control = motor.GetComponent<CharacterController>();
            control.enabled = false;
            motor.transform.SetPositionAndRotation(world.WorldAt(765f, 311f, 0.17f), Quaternion.identity);
            control.enabled = true;
            var lake = world.Water.LakeVolume.SurfaceY;
            var input = Quaternion.Euler(0, -motor.CameraRig.Yaw, 0) * Vector3.forward;
            var stick = new Vector2(input.x, input.z);
            motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            cam.fieldOfView = 39f;
            var stem = System.IO.Path.ChangeExtension(path, null);
            var csv = new System.Text.StringBuilder(32768);
            csv.AppendLine("frame,state,x,z,feet,head,hips,wristL,wristR,ankleL,ankleR,speed,crest");
            var end = new WaitForEndOfFrame();
            using var mix = new CaptureMix(stem);
            var count = 0;
            for (var i = -18; i < 504; i++)
            {
                // Tread twice to recover stamina just as in ordinary gameplay.
                Pilot.ScriptedMove = i < 0 ? Vector2.zero : i < 108 ? stick :
                    i < 168 || (i >= 274 && i < 342) ? Vector2.zero : -stick;
                Pilot.ScriptedSprint = i is >= 190 and < 214;
                yield return null;
                var root = motor.transform.position;
                var focus = new Vector3(root.x, Mathf.Max(root.y + 0.75f, lake + 0.04f), root.z);
                var orbit = Mathf.SmoothStep(0f, 1f, (i - 60f) / 144f);
                var above = Mathf.SmoothStep(0f, 1f, (i - 205f) / 86f);
                var q = Quaternion.Euler(10f + 19f * above, -39f - orbit * 88f + above * 45f, 0);
                cam.transform.SetPositionAndRotation(focus - q * Vector3.forward * (4.15f - orbit + above * 1.7f), q);
                if (i >= 0) ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                mix.Render(i >= 0);
                if (i < 0) continue;
                if (motor.Locomotion == Locomotion.Swimming) count++;
                float Y(Transform t) => t.position.y - lake;
                var v = motor.Velocity;
                var speed = new Vector2(v.x, v.z).magnitude;
                csv.AppendLine(FormattableString.Invariant($"{i},{motor.Current},{root.x:F4},{root.z:F4},{root.y-lake:F4},{Y(rig.Head):F4},{Y(rig.Hips):F4},{Y(rig.WristL):F4},{Y(rig.WristR):F4},{Y(rig.AnkleL):F4},{Y(rig.AnkleR):F4},{speed:F4},{world.Water.LakeVolume.HeightAt(rig.Head.position)-lake:F4}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            mix.Dispose();
            Time.captureFramerate = 0;
            Debug.Log($"Swimming {count} frames, final state {motor.Current}.");
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit(count > 0 ? 0 : 1);
        }

        // -zxclimb captures the Pedra do Vigia ascent (-zxrain for a wet face).
        // Add -ilha instead for a traverse and pull-up at the rear of the gate.
        // All movement after placement is input. -zxboost adds one climbing jump.
        private static IEnumerator ClimbSequence(string path)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 32; i++) yield return null;
            var motor = FindAnyObjectByType<Zeldexile.Player.PlayerMotor>();
            var rig = motor?.GetComponent<CharacterAnimator>()?.Rig;
            var cam = Camera.main;
            var region = RegionWorld.Current;
            var valley = region != null;
            var start = valley ? region.Origin + new Vector3(570.4f, 68f, 682.5f) : new Vector3(81f, 24f, 13.1f);
            if (rig == null || cam == null || !Physics.Raycast(start, Vector3.down,
                out var ground, 90f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Debug.LogError("Climb capture requires the island gate or the valley.");
                Application.Quit(1);
                yield break;
            }

            var control = motor.GetComponent<CharacterController>();
            control.enabled = false;
            var yaw = valley ? 0f : 180f;
            motor.transform.SetPositionAndRotation(ground.point + Vector3.up * 0.13f, Quaternion.Euler(0f, yaw, 0f));
            control.enabled = true;
            var dir = Quaternion.Euler(0, yaw - motor.CameraRig.Yaw, 0) * Vector3.forward;
            var forward = new Vector2(dir.x, dir.z);
            motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            var rain = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxrain") >= 0;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, rain ? WeatherKind.Rain : WeatherKind.Clear);
            cam.fieldOfView = 37f;
            var stem = System.IO.Path.ChangeExtension(path, null);
            var csv = new System.Text.StringBuilder(32768);
            csv.AppendLine("frame,state,x,z,feet,head,hips,hipsZ,handLX,handLY,handLZ,handRX,handRY,handRZ,footLY,footLZ,footRY,footRZ");
            var end = new WaitForEndOfFrame();
            using var mix = new CaptureMix(stem);
            using var tri = TriView.Open();
            var count = 0;
            var frame = -1;
            var jump = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxboost") >= 0;
            for (int i = -18; i < (valley ? 226 : 162); i++)
            {
                if (motor.Locomotion == Locomotion.Climbing && frame < 0) frame = i;
                int age = frame < 0 ? -1 : i - frame;
                Pilot.ScriptedMove = i < 0 || i >= 128 || (age >= 0 && motor.Locomotion != Locomotion.Climbing) ? Vector2.zero : age < 0 ? forward :
                    age < 19 ? Vector2.up : age < 30 ? Vector2.zero : age < 48 ? Vector2.right :
                    age < 58 ? Vector2.down : age < 68 ? Vector2.zero : Vector2.up;
                if (valley && i >= 0)
                    Pilot.ScriptedMove = i > 205 || (age >= 92 && age < 108) ? Vector2.zero :
                        motor.Locomotion == Locomotion.Climbing ? Vector2.up : forward;
                Pilot.ScriptedJump = jump && age == 69;
                yield return null;
                var root = motor.transform.position;
                var focus = root + new Vector3(0, 0.99f, -0.12f);
                var orbit = Mathf.SmoothStep(0f, 1f, (i - 28f) / 66f);
                var pull = motor.PullUp;
                if (pull >= 0f) focus.y -= 0.45f * Mathf.Pow(Mathf.Sin(Mathf.PI * pull), 2f);
                var q = valley ? Quaternion.Euler(12f - 17f * Mathf.SmoothStep(0f, 1f, i / 60f) + orbit * 10f, -42f + orbit * 83f, 0f)
                               : Quaternion.Euler(6f + orbit * 9f, 142f - orbit * 44f, 0f);
                cam.transform.SetPositionAndRotation(focus - q * Vector3.forward * (valley ? 4.6f : 3.88f), q);
                if (i >= 0 && tri == null) ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                mix.Render(i >= 0);
                if (i < 0) continue;
                tri?.Capture(stem + "-" + i.ToString("D3") + ".jpg", root + Vector3.up * 0.87f, motor.transform.eulerAngles.y, TriView.Wall);
                if (motor.Locomotion == Locomotion.Climbing) count++;
                var l = rig.WristL.position;
                var r = rig.WristR.position;
                var a = rig.ToesL.position;
                var b = rig.ToesR.position;
                csv.AppendLine(FormattableString.Invariant($"{i},{motor.Current},{root.x:F4},{root.z:F4},{root.y:F4},{rig.Head.position.y:F4},{rig.Hips.position.y:F4},{rig.Hips.position.z:F4},{l.x:F4},{l.y:F4},{l.z:F4},{r.x:F4},{r.y:F4},{r.z:F4},{a.y:F4},{a.z:F4},{b.y:F4},{b.z:F4}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Pilot.ScriptedMove = null;
            mix.Dispose();
            Time.captureFramerate = 0;
            Debug.Log($"Climbing {count} frames, final state {motor.Current}.");
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit(count > 0 ? 0 : 1);
        }

        // "-zxshot wall.png -zxwall": a clean vertical face beside the valley road. Run in, climb, hang,
        // traverse both ways, descend, climb again and pull over the lip, all by input. Every frame saves
        // three matched views (wall-NNN.jpg: behind, profile, low three-quarter) and the limb geometry in
        // the wall's own frame (wall.csv), so a pose is judged by angles and not by one flattering camera.
        // -zxlean 12 tilts the face away from the climber by that many degrees (a slab); negative overhangs.
        private static IEnumerator WallSequence(string path)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 72; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : FindAnyObjectByType<Zeldexile.Player.PlayerMotor>();
            var rig = motor != null ? motor.GetComponent<CharacterAnimator>()?.Rig : null;
            var cam = Camera.main;
            if (rig == null || cam == null)
            {
                Debug.LogError("Wall capture requires the hero and a camera.");
                Application.Quit(1);
                yield break;
            }

            var args = Environment.GetCommandLineArgs();
            var leanIndex = Array.IndexOf(args, "-zxlean");
            var lean = leanIndex >= 0 && leanIndex + 1 < args.Length && float.TryParse(args[leanIndex + 1],
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var degrees) ? degrees : 0f;
            var road = new Vector3(-22f, 0f, 38f).normalized;
            var place = world != null ? world.WorldAt(500f, 112f) + road * 8f : motor.transform.position;
            if (Physics.Raycast(place + Vector3.up * 40f, Vector3.down, out var ground, 90f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) place = ground.point;
            const float heading = 0f, top = 6f;
            var facing = Quaternion.Euler(0f, heading, 0f);
            var front = facing * Vector3.forward;
            // The face passes 2.3 m ahead of the hero at ground level and turns about that line.
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Parede de bancada";
            var tilt = facing * Quaternion.Euler(lean, 0f, 0f);
            wall.transform.rotation = tilt;
            wall.transform.localScale = new Vector3(10f, 14f, 6f);
            wall.transform.position = place + front * 2.3f + tilt * new Vector3(0f, top - 7f, 3f);
            // A half-metre grid on the face: a planted hand or boot must stay on its square.
            var shade = Shader.Find("Zeldexile/ToonOutlineTextured");
            if (shade != null)
            {
                const int cell = 20, columns = 20, rows = 28;
                var grid = new Texture2D(cell * columns, cell * rows, TextureFormat.RGB24, true);
                var pixels = new Color32[grid.width * grid.height];
                for (var y = 0; y < grid.height; y++)
                for (var x = 0; x < grid.width; x++)
                {
                    var line = x % cell == 0 || y % cell == 0;
                    var metre = x % (cell * 2) == 0 || y % (cell * 2) == 0;
                    var dark = (x / cell + y / cell) % 2 == 0;
                    pixels[y * grid.width + x] = line ? (metre ? new Color32(86, 82, 78, 255) : new Color32(124, 119, 112, 255))
                        : dark ? new Color32(158, 153, 144, 255) : new Color32(170, 165, 156, 255);
                }
                grid.SetPixels32(pixels);
                grid.Apply(true);
                var paint = new Material(shade) { mainTexture = grid };
                paint.SetFloat("_OutlineWidth", 0f);
                paint.SetFloat("_OutlineMinPx", 0f);
                paint.SetFloat("_OutlineMaxPx", 0f);
                wall.GetComponent<Renderer>().material = paint;
            }
            Physics.SyncTransforms();

            var control = motor.GetComponent<CharacterController>();
            control.enabled = false;
            motor.transform.SetPositionAndRotation(place + Vector3.up * 0.13f, facing);
            control.enabled = true;
            var steer = Quaternion.Euler(0f, heading - (motor.CameraRig != null ? motor.CameraRig.Yaw : 0f), 0f) * Vector3.forward;
            var forward = new Vector2(steer.x, steer.z);
            if (motor.CameraRig != null) motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            cam.fieldOfView = 40f;
            var stem = System.IO.Path.ChangeExtension(path, null);
            var tri = TriView.Open();
            var right = Vector3.Cross(Vector3.up, front);
            var csv = new System.Text.StringBuilder(65536);
            csv.Append("frame,age,state,pull,rootY,hipsX,hipsY,hipsZ,headY");
            foreach (var limb in new[] { "handL", "handR", "elbowL", "elbowR", "shoulderL", "shoulderR", "toeL", "toeR", "ankleL", "ankleR", "kneeL", "kneeR", "hipL", "hipR" })
                csv.Append($",{limb}X,{limb}Y,{limb}Z");
            csv.AppendLine(",bendKneeL,bendKneeR,bendElbowL,bendElbowR,splayL,splayR");
            var end = new WaitForEndOfFrame();
            var count = 0;
            var frame = -1;
            var done = 0;
            for (int i = -18; i < 300 && done < 16; i++)
            {
                if (motor.Locomotion == Locomotion.Climbing && frame < 0) frame = i;
                int age = frame < 0 ? -1 : i - frame;
                var climbing = motor.Locomotion == Locomotion.Climbing;
                Pilot.ScriptedMove = i < 0 ? Vector2.zero : age < 0 ? forward
                    : !climbing ? Vector2.zero
                    : age < 36 ? Vector2.up : age < 54 ? Vector2.zero
                    : age < 76 ? Vector2.right : age < 86 ? Vector2.zero
                    : age < 108 ? Vector2.left : age < 118 ? Vector2.zero
                    : age < 136 ? Vector2.down : age < 148 ? Vector2.zero : Vector2.up;
                if (age >= 148 && !climbing) done++;
                yield return null;
                var root = motor.transform.position;
                var focus = root + Vector3.up * 0.87f;
                var back = Quaternion.Euler(6f, heading, 0f);
                cam.transform.SetPositionAndRotation(focus - back * Vector3.forward * 3.7f, back);
                if (i >= 0 && tri == null) ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                if (i < 0) continue;
                tri?.Capture(stem + "-" + i.ToString("D3") + ".jpg", focus, heading, TriView.Wall);
                if (climbing) count++;
                // Positions in the wall's frame, relative to the capsule root: x to the hero's right, y up,
                // z toward the rock. The knee splay is its direction seen from above, 0 = straight at the wall.
                string At(Transform joint)
                {
                    var d = joint.position - root;
                    return FormattableString.Invariant($",{Vector3.Dot(d, right):F4},{d.y:F4},{Vector3.Dot(d, front):F4}");
                }
                float Bend(Transform a, Transform b, Transform c) => Vector3.Angle(b.position - a.position, c.position - b.position);
                float Splay(Transform hip, Transform knee, float side)
                {
                    var d = knee.position - hip.position;
                    return Mathf.Atan2(Vector3.Dot(d, right) * side, Vector3.Dot(d, front)) * Mathf.Rad2Deg;
                }
                csv.Append(FormattableString.Invariant($"{i},{age},{motor.Current},{motor.PullUp:F3},{root.y - place.y:F4}"));
                csv.Append(At(rig.Hips));
                csv.Append(FormattableString.Invariant($",{rig.Head.position.y - root.y:F4}"));
                foreach (var joint in new[] { rig.WristL, rig.WristR, rig.ElbowL, rig.ElbowR, rig.ArmL, rig.ArmR, rig.ToesL, rig.ToesR,
                             rig.AnkleL, rig.AnkleR, rig.KneeL, rig.KneeR, rig.LegL, rig.LegR })
                    csv.Append(At(joint));
                csv.AppendLine(FormattableString.Invariant($",{Bend(rig.LegL, rig.KneeL, rig.AnkleL):F1},{Bend(rig.LegR, rig.KneeR, rig.AnkleR):F1},{Bend(rig.ArmL, rig.ElbowL, rig.WristL):F1},{Bend(rig.ArmR, rig.ElbowR, rig.WristR):F1},{Splay(rig.LegL, rig.KneeL, -1f):F1},{Splay(rig.LegR, rig.KneeR, 1f):F1}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Pilot.ScriptedMove = null;
            tri?.Dispose();
            Time.captureFramerate = 0;
            Debug.Log($"Wall bench: {count} climbing frames, final state {motor.Current}, height {motor.transform.position.y - place.y:F2} m.");
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit(count > 0 ? 0 : 1);
        }

        // -zxglide starts on Pedra do Vigia and then uses ordinary player input.
        private static IEnumerator GlideSequence(string path)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 36; i++) yield return null;
            var region = RegionWorld.Current;
            var motor = region?.Motor;
            var rig = motor?.GetComponent<CharacterAnimator>()?.Rig;
            var cam = Camera.main;
            if (rig == null || cam == null)
            {
                Debug.LogError("Glide capture requires the valley and its hero.");
                Application.Quit(1);
                yield break;
            }
            var control = motor.GetComponent<CharacterController>();
            control.enabled = false;
            motor.transform.SetPositionAndRotation(region.WorldAt(570.5f, 700f, 0.16f), Quaternion.Euler(0, 180f, 0));
            control.enabled = true;
            var yaw = motor.CameraRig.Yaw;
            motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            cam.fieldOfView = 43f;
            var stem = System.IO.Path.ChangeExtension(path, null);
            var csv = new System.Text.StringBuilder(32768);
            var wing = rig.Glider.GetComponent<WindGlider>();
            csv.AppendLine("frame,state,x,z,feet,head,hips,wristL,wristR,vy,yaw,energy,open,gapL,gapR,span,bank");
            var end = new WaitForEndOfFrame();
            using var mix = new CaptureMix(stem);
            int count = 0, landed = 0;
            bool playerView = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxorbit") >= 0;
            if (playerView) motor.CameraRig.enabled = true;
            bool archery = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxaimflight") >= 0;
            Gamepad pad = null;
            var arrows = region.Player.Arrows;
            if (archery && region.Player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 2)), true, true))
                pad = InputSystem.AddDevice<Gamepad>();
            for (int i = -18; i < 480; i++)
            {
                float Ease(float start, float duration) => Mathf.SmoothStep(0f, 1f, (i - start) / duration);
                var turn = -61f * Ease(68, 44) + 104f * Ease(154, 54) - 74f * Ease(242, 59);
                if (playerView) Pilot.ScriptedLook = Vector2.right * (Mathf.Clamp(Mathf.DeltaAngle(motor.CameraRig.Yaw, 180f + turn), -14f, 14f) / 1.6f);
                var dir = Quaternion.Euler(0f, 180f - (playerView ? motor.CameraRig.Yaw : yaw) + turn, 0f) * Vector3.forward;
                Pilot.ScriptedMove = i < 0 || landed > 11 ? Vector2.zero : new Vector2(dir.x, dir.z);
                Pilot.ScriptedJump = i == 27 || i == 39 || !archery && (i == 142 || i == 153);
                if (pad != null)
                {
                    var state = new GamepadState { rightTrigger = i >= 76 && i < 148 ? 1f : 0f };
                    if (i == 133) state = state.WithButton(GamepadButton.West);
                    InputSystem.QueueStateEvent(pad, state);
                }
                Pilot.ScriptedSprint = i >= 0 && i < 27;
                yield return null;
                var root = motor.transform.position;
                if (!playerView)
                {
                    var target = root + Vector3.up * (0.93f + 0.35f * Ease(27, 16) - 0.32f * Ease(318, 54));
                    var orbit = -22f + 52f * Ease(38, 70) + 119f * Ease(106, 104) + 185f * Ease(217, 100);
                    var q = Quaternion.Euler(9f + 15f * Ease(52, 63) - 31f * Ease(135, 62) + 26f * Ease(250, 50) - 4f * Ease(310, 46),
                        180f + turn + orbit, 0f);
                    var zoom = 4.4f + Ease(26, 15) + 0.86f * Ease(70, 36) - 1.36f * Ease(165, 60) - 0.5f * Ease(259, 45);
                    cam.transform.SetPositionAndRotation(target - q * Vector3.forward * zoom, q);
                }
                if (i >= 0) ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                mix.Render(i >= 0);
                if (i < 0) continue;
                if (motor.Locomotion == Locomotion.Gliding) count++;
                var gapL = Vector3.Distance(rig.WristL.position, wing.LeftGrip.position);
                var gapR = Vector3.Distance(rig.WristR.position, wing.RightGrip.position);
                var span = Vector3.Distance(wing.LeftTip, wing.RightTip);
                csv.AppendLine(FormattableString.Invariant($"{i},{motor.Current},{root.x:F4},{root.z:F4},{root.y:F4},{rig.Head.position.y:F4},{rig.Hips.position.y:F4},{rig.WristL.position.y:F4},{rig.WristR.position.y:F4},{motor.Velocity.y:F4},{motor.transform.eulerAngles.y:F3},{motor.Character.Stamina.Current:F3},{wing.Open:F4},{gapL:F4},{gapR:F4},{span:F4},{wing.Bank:F3}"));
                if (i > 160 && motor.IsGrounded && ++landed > 42) break;
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            Pilot.ScriptedLook = Vector2.zero;
            mix.Dispose();
            Time.captureFramerate = 0;
            if (pad != null) InputSystem.RemoveDevice(pad);
            Debug.Log($"Gliding {count} frames, final state {motor.Current}, arrows {arrows - region.Player.Arrows}.");
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit(count > 0 ? 0 : 1);
        }

        // A real crossing, from dirt to wood and back, with the camera
        // moving from the hero's shoulder out over the stream.
        private static IEnumerator BridgeSequence(string path)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 38; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world?.Motor;
            var cam = Camera.main;
            if (motor == null || cam == null || world.Bridges.Count == 0)
            {
                Debug.LogError("Bridge capture needs the valley.");
                Application.Quit(1);
                yield break;
            }
            var maker = motor.GetComponent<Zeldexile.World.Region.FootprintMaker>();
            var bridge = world.Bridges[0];
            var length = Vector3.Distance(bridge.A, bridge.B);
            var axis = (bridge.B - bridge.A).normalized;
            var forward = Quaternion.LookRotation(axis);
            var start = bridge.A - 7.5f * axis - world.Origin;
            var capsule = motor.GetComponent<CharacterController>();
            capsule.enabled = false;
            motor.transform.SetPositionAndRotation(world.WorldAt(start.x, start.z, 0.14f), forward);
            capsule.enabled = true;
            motor.CameraRig.enabled = false;
            var walk = Quaternion.Euler(0, -motor.CameraRig.Yaw, 0) * axis;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(16.3f, WeatherKind.Clear);
            var stem = System.IO.Path.ChangeExtension(path, null);
            var end = new WaitForEndOfFrame();
            using var mix = new CaptureMix(stem);
            var crossed = false;
            var done = 0;
            int grounded = 0, frames = 0;
            for (int i = -16; i < 360 && done < 30; i++)
            {
                var along = Vector3.Dot(motor.transform.position - bridge.A, axis);
                if (along > length + 4.4f) crossed = true;
                if (crossed) done++;
                var pace = i < 0 || crossed ? 0f : Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0f, 1f, i / 38f));
                Pilot.ScriptedMove = new Vector2(walk.x, walk.z) * pace;
                Pilot.ScriptedSprint = along > length * 0.46f && along < length + 3f;
                yield return null;
                var orbit = Mathf.SmoothStep(0f, 1f, (along + 4.5f) / (length + 9f));
                var mid = Mathf.Sin(orbit * Mathf.PI);
                var q = forward * Quaternion.Euler(10.5f + 4.5f * mid, -10f + orbit * 207f, 0f);
                var target = motor.transform.position + Vector3.up * (1.04f - 0.42f * mid);
                cam.fieldOfView = 47f;
                cam.transform.SetPositionAndRotation(target - q * Vector3.forward * (4.65f + 4.7f * mid), q);
                if (i >= 0) ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                mix.Render(i >= 0);
                if (i < 0) continue;
                if (motor.IsGrounded) grounded++;
                frames++;
            }
            Pilot.ScriptedSprint = false;
            Pilot.ScriptedMove = null;
            mix.Dispose();
            Time.captureFramerate = 0;
            Debug.Log($"Bridge {bridge.Name} crossed={crossed} grounded={grounded}/{frames} wooden steps={maker?.WoodenSteps}");
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit(crossed ? 0 : 1);
        }

        // Island route. Trigger the actual gate and fire reactions, then fly through
        // the rising air using the same controller as the player.
        private static IEnumerator Reactions(string path)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 52; i++) yield return null;
            var gate = FindAnyObjectByType<World.PowerGate>();
            var motor = FindAnyObjectByType<Player.PlayerMotor>();
            if (gate == null || gate.Conductors.Count != 3 || motor == null)
            {
                Debug.LogError("Use -ilha with -zxrunas.");
                Application.Quit(1);
                yield break;
            }
            var stem = System.IO.Path.ChangeExtension(path, null);
            var cam = Camera.main;
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            motor.CameraRig.enabled = false;
            var viewToInput = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f);
            var end = new WaitForEndOfFrame();
            var middle = gate.Conductors[1].GetComponent<Collider>().bounds.center;
            var start = new Vector3(7f, 40f, -24.5f);
            Physics.Raycast(start, Vector3.down, out var ground, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var patch = Vector3.zero;
            float distance = float.PositiveInfinity;
            var surfaces = FindObjectsByType<World.ElementalSurface>();
            foreach (var grass in surfaces)
            {
                if (grass.Kind != SurfaceKind.Grass) continue;
                var at = grass.transform.position;
                var sq = new Vector2(at.x - 5f, at.z + 33f).sqrMagnitude;
                if (sq >= distance) continue;
                distance = sq;
                patch = at;
            }
            float highest = 0f;
            int rising = 0, maxBurn = 0;
            int deaths = 0;
            bool summit = false;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var chest = Array.Find(FindObjectsByType<TrialChest>(), c => c.transform.position.y > 24f);
            var coffer = chest != null ? chest.GetComponentInChildren<TrialCoffer>() : null;
            var hand = motor.GetComponent<CharacterAnimator>().Gathering;
            float nearest = float.PositiveInfinity;
            motor.Character.Health.Died += _ => deaths++;
            var log = new System.Text.StringBuilder("frame,x,y,z,vy,hp,state,burning,updraft\n");
            for (int frame = 0; frame < 430; frame++)
            {
                int i = frame - 82;
                if (i == -59)
                    World.ImpactResolver.Resolve(new World.ElementalImpact { Element = Element.Lightning,
                        Radius = 1.75f, Position = gate.Conductors[0].GetComponent<Collider>().bounds.center,
                        Chains = 2, ChainRange = 9f, Damage = 1f });
                if (i == -17)
                {
                    var capsule = motor.GetComponent<CharacterController>();
                    capsule.enabled = false;
                    motor.transform.SetPositionAndRotation(ground.point + Vector3.up * 0.11f, Quaternion.Euler(0f, 180f, 0f));
                    capsule.enabled = true;
                }
                if (i == 8)
                    World.ImpactResolver.Resolve(new World.ElementalImpact { Element = Element.Fire,
                        Radius = 1.56f, Position = patch, Damage = 2f, Owner = motor.gameObject });
                var at = motor.transform.position;
                var flight = new Vector3(-1.05f - at.x, 0f, -44.81f - at.z);
                var walk = i < 10 ? Vector3.zero : i < 46 ? Vector3.back :
                    i < 108 ? new Vector3(-0.48f, 0f, -0.11f) :
                    summit ? Vector3.zero : i < 163 ? Vector3.ClampMagnitude(flight * 0.16f, 1f) :
                    new Vector3(-0.104f, 0f, -0.068f);
                var direction = viewToInput * walk;
                Pilot.ScriptedMove = new Vector2(direction.x, direction.z);
                Pilot.ScriptedJump = i == 23 || i == 31 ||
                    (motor.Locomotion == Locomotion.Gliding && i > 157 && at.y < 29.1f);
                InputSystem.QueueStateEvent(keyboard, i == 290 ? new KeyboardState(Pilot.InteractKey) : default(KeyboardState));
                yield return null;
                var p = motor.transform.position;
                if (i < 0)
                {
                    var arc = frame / 82f;
                    var face = Quaternion.Euler(14f - 3f * arc, -12f + arc * 8f, 0f);
                    var aim = middle + Vector3.forward * 3.8f + Vector3.up * 0.58f;
                    cam.fieldOfView = 47f;
                    cam.transform.SetPositionAndRotation(aim - face * Vector3.forward * (16.8f - arc * 4.5f), face);
                }
                else
                {
                    if (motor.Locomotion == Locomotion.Gliding && motor.Velocity.y > 0f && World.UpdraftZone.LiftAt(p) > 0f)
                        rising++;
                    int burn = 0;
                    foreach (var s in surfaces) if (s != null && s.Kind == SurfaceKind.BurningGrass) burn++;
                    maxBurn = Mathf.Max(maxBurn, burn);
                    highest = Mathf.Max(highest, p.y - ground.point.y);
                    summit |= motor.IsGrounded && p.y > 25.5f;
                    if (coffer != null && hand.Active && hand.Wrist != null)
                        nearest = Mathf.Min(nearest, Vector3.Distance(coffer.Latch, hand.Wrist.position));
                    log.AppendLine(FormattableString.Invariant($"{i},{p.x:F3},{p.y:F3},{p.z:F3},{motor.Velocity.y:F3},{motor.Character.Health.Current},{motor.Locomotion},{burn},{World.UpdraftZone.LiftAt(p):F3}"));
                    var arc = Mathf.SmoothStep(0f, 1f, (i - 13f) / 80f);
                    var land = Mathf.SmoothStep(0f, 1f, (i - 81f) / 82f);
                    var prize = Mathf.SmoothStep(0f, 1f, (i - 253f) / 49f);
                    var q = Quaternion.Euler(23f + 17f * arc - 12f * land - 11f * prize, 233f + 42f * arc - 79f * land - 52f * prize, 0f);
                    var aim = p + Vector3.up * 1.1f - Vector3.forward * (2.1f * (1f - arc));
                    if (chest != null) aim = Vector3.Lerp(aim, (p + new Vector3(chest.transform.position.x, p.y + 0.4f, chest.transform.position.z)) * 0.5f + Vector3.up * 0.68f, prize);
                    cam.fieldOfView = 48f - 8f * prize;
                    cam.transform.SetPositionAndRotation(aim - q * Vector3.forward * (8.4f + arc * 2.8f - 4.9f * land - 2.3f * prize), q);
                }
                ScreenCapture.CaptureScreenshot(stem + "-" + frame.ToString("D3") + ".png");
                yield return end;
            }
            Time.captureFramerate = 0;
            Pilot.ScriptedMove = null;
            System.IO.File.WriteAllText(stem + ".csv", log.ToString());
            InputSystem.RemoveDevice(keyboard);
            bool opened = chest != null && chest.Opened;
            Debug.Log($"Reactions: gate={gate.IsOpen} burn={maxBurn} liftFrames={rising} climbed={highest:F2}m deaths={deaths} summit={summit} opened={opened} latch={nearest:F3}m.");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(gate.IsOpen && maxBurn > 5 && rising > 0 && deaths == 0 && summit && opened ? 0 : 1);
        }

        // Same speed and route, four horizontal strikes, ordinary and
        // perfect guards. Log the final pose after direct clips and IK.
        private static IEnumerator Impacts(string stem, Player.PlayerMotor motor, CharacterRig rig)
        {
            var body = motor.transform;
            var hero = motor.Character;
            var animator = motor.GetComponent<CharacterAnimator>();
            var combat = motor.GetComponent<Player.PlayerCombat>();
            var view = Camera.main;
            var heading = Quaternion.Euler(0f, motor.CameraRig.Yaw + 90f, 0f);
            motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var end = new WaitForEndOfFrame();
            var csv = new System.Text.StringBuilder();
            csv.AppendLine("frame,hp,speed,headX,headY,headZ,hipY,bootL,bootR,shieldZ,armZ,travel,action,clip");
            var start = body.position;
            int blocks = 0, parries = 0;
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            var elemental = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxelement") >= 0;
            for (int i = 0; i < 390; i++)
            {
                Pilot.ScriptedMove = i >= 9 && i < 117 ? Vector2.right * 0.5f : Vector2.zero;
                var keys = i == 179 ? new KeyboardState(Pilot.GuardKey, Key.Space)
                    : i >= 121 && i < 197 ? new KeyboardState(Pilot.GuardKey) : new KeyboardState();
                InputSystem.QueueStateEvent(keyboard, keys);
                Pilot.ScriptedAttackPress = i == 206;
                Pilot.ScriptedHeavyPress = i == 282;
                yield return null;
                if (i == 22 || i == 47 || i == 72 || i == 97)
                {
                    var strike = i == 22 ? -body.forward : i == 47 ? -body.right : i == 72 ? body.right : body.forward;
                    var element = !elemental ? Element.None : i == 22 ? Element.Fire :
                        i == 47 ? Element.Ice : i == 72 ? Element.Lightning : Element.Wind;
                    hero.Health.TakeDamage(i == 97 ? 3f : 2f, element, true, strike);
                }
                if (i == 156 || i == 181)
                {
                    if (combat.TryIntercept(6, body.position + body.forward * 1.7f, out var through, out var perfect))
                    {
                        if (perfect) parries++;
                        else blocks++;
                        if (through > 0) hero.Health.TakeDamage(through, Element.None, false, -body.forward);
                    }
                }

                var orbit = Mathf.SmoothStep(0f, 1f, (i - 15f) / 33f) - Mathf.SmoothStep(0f, 1f, (i - 80f) / 25f);
                var guard = Mathf.SmoothStep(0f, 1f, (i - 114f) / 34f);
                var turn = Mathf.SmoothStep(0f, 1f, (i - 195f) / 95f);
                var q = heading * Quaternion.Euler(9f, -92f - 86f * orbit - 137f * guard + 128f * turn, 0f);
                var focus = body.position + Vector3.up * 0.87f + body.forward * (0.14f + 0.12f * guard);
                view.fieldOfView = 42f;
                view.transform.SetPositionAndRotation(focus - q * Vector3.forward * (3.84f + turn * 1.37f), q);
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                var head = body.InverseTransformDirection(rig.Head.position - rig.Hips.position);
                float y = body.position.y;
                var v = motor.Velocity;
                var left = body.InverseTransformPoint(rig.WristL.position);
                var right = body.InverseTransformPoint(rig.WristR.position);
                csv.AppendLine(FormattableString.Invariant($"{i},{hero.Health.Current},{new Vector2(v.x,v.z).magnitude:F5},{head.x:F5},{head.y:F5},{head.z:F5},{rig.Hips.position.y-y:F5},{rig.AnkleL.position.y-y:F5},{rig.AnkleR.position.y-y:F5},{left.z:F5},{right.z:F5},{Vector3.Distance(start,body.position):F4},{animator.CurrentAction},{combat.CurrentClip}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            InputSystem.RemoveDevice(keyboard);
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            Debug.Log($"Impacts health={hero.Health.Current} blocks={blocks} parries={parries}.");
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit(blocks == 1 && parries == 1 ? 0 : 1);
        }

        // Find a real piece of fallen fruit with room for a walk on both
        // sides of it. Leave the orchard, its collision and its loot intact.
        private static IEnumerator Orchard(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 52; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world.Motor;
            var body = motor.transform;
            var forward = Quaternion.Euler(0f, 17f, 0f) * Vector3.forward;
            var side = Vector3.Cross(Vector3.up, forward);
            World.MaterialPickup fruit = null;
            var score = float.PositiveInfinity;
            foreach (var candidate in FindObjectsByType<World.MaterialPickup>())
            {
                if (candidate.Material.Category != MaterialCategory.Fruit) continue;
                var p = candidate.transform.position;
                float d = Vector3.SqrMagnitude(p - body.position);
                if (d >= score || d < 64f) continue;
                var local = p - world.Origin;
                if (world.Field.NormalY(local.x, local.z) < 0.994f) continue;
                var from = p - forward * 4f - side * 0.37f;
                if (Physics.CheckCapsule(from + Vector3.up * 1.12f, from + Vector3.up * 1.12f + 7f * forward,
                    0.59f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckCapsule(from + side * 3f + Vector3.up * 1.8f, from + side * 3f + Vector3.up * 1.8f + 7f * forward,
                    0.37f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                fruit = candidate;
                score = d;
            }
            if (fruit == null)
            {
                Debug.LogError("No reachable orchard fruit.");
                Application.Quit(1);
                yield break;
            }
            var camera = Camera.main;
            motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            var capsule = motor.GetComponent<CharacterController>();
            var start = fruit.transform.position - world.Origin - forward * 4.13f - side * 0.37f;
            var label = fruit.name;
            var material = fruit.Material;
            var before = motor.Character.Count(material);
            capsule.enabled = false;
            body.SetPositionAndRotation(world.WorldAt(start.x, start.z, 0.15f), Quaternion.LookRotation(forward));
            capsule.enabled = true;
            var axis = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f) * forward;
            var end = new WaitForEndOfFrame();
            int taken = -1;
            for (int i = -28; i < 123; i++)
            {
                Pilot.ScriptedMove = i >= 4 && i < 106 ? new Vector2(axis.x, axis.z) * 0.5f : Vector2.zero;
                Pilot.ScriptedInteractPress = taken < 0 && fruit != null && Vector3.Distance(fruit.transform.position, body.position) < 1.3f;
                yield return null;
                if (taken < 0 && (fruit == null || fruit.Taken)) taken = i;
                var turn = Mathf.SmoothStep(0f, 1f, i / 122f);
                var view = Quaternion.LookRotation(forward) * Quaternion.Euler(17f - 9f * turn, -61f - 47f * turn, 0f);
                var focus = body.position + Vector3.up * 0.79f + forward * (0.67f - turn * 0.45f);
                camera.fieldOfView = 46f;
                camera.transform.SetPositionAndRotation(focus - view * Vector3.forward * (4.4f - turn * 0.74f), view);
                if (i >= 0) ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
            }
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            int delta = motor.Character.Count(material) - before;
            Debug.Log($"Orchard {label} start={start} take={taken} increase={delta}.");
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit(taken > 0 && delta > 0 ? 0 : 1);
        }

        // Walk to both places of rest with the same controls as the player.
        // Keep menu logic live so entering and leaving a pose is tested too.
        private static IEnumerator Pilgrim(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var sample = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsample") >= 0;
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 44; i++) yield return null;
            var motor = FindAnyObjectByType<Player.PlayerMotor>();
            var shrine = FindAnyObjectByType<World.GoddessStatue>();
            var pot = World.CookingPot.AtEntrance;
            var hud = FindAnyObjectByType<UI.GameHud>();
            var view = Camera.main;
            if (motor == null || shrine == null || pot == null || hud == null || view == null)
            {
                Debug.LogError("Use -zxpilgrim with -ilha.");
                Application.Quit(1);
                yield break;
            }
            var visit = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxvisit") >= 0;
            hud.CaptureWithoutUI = !visit;
            var sky = World.Atmosphere.AtmosphereController.Current;
            var input = motor.GetComponent<World.PlayerInteractor>();
            var keys = InputSystem.AddDevice<Keyboard>();
            var anim = motor.GetComponent<CharacterAnimator>();
            var rig = anim.Rig;
            var basis = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f);
            if (!visit) motor.CameraRig.enabled = false;
            var end = new WaitForEndOfFrame();
            var data = new System.Text.StringBuilder("frame,open,range,speed,hip,head,kneeL,kneeR,heelL,heelR,toeL,toeR,hands,wrist,look\n");
            int prayer = 0, cooking = 0;
            using var mix = new CaptureMix(stem);
            for (int i = -20; i < 396; i++)
            {
                bool first = i < 176;
                var place = first ? shrine.transform.position : pot.transform.position;
                var d = place - motor.transform.position;
                d.y = 0f;
                if (visit) basis = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f);
                var axis = basis * d.normalized;
                float speed = Mathf.Clamp((d.magnitude - (first ? 1.32f : 1.45f)) * 1.25f, 0f, first ? 0.5f : 0.74f);
                Pilot.ScriptedMove = i < 0 ? Vector2.zero : new Vector2(axis.x, axis.z) * speed;
                InputSystem.QueueStateEvent(keys, i == 94 || i == 237 ? new KeyboardState(Pilot.InteractKey)
                    : i == 152 || i == 321 ? new KeyboardState(Key.Escape) : new KeyboardState());
                yield return null;
                if (i == 95 || i == 238) Debug.Log($"Pilgrim E {input.Current?.name}, menu={hud.Kneeling}");
                if (hud.Kneeling && input.Current == shrine) prayer++;
                if (hud.Kneeling && input.Current == pot) cooking++;
                var actor = motor.transform.position;
                float S(float a, float b) => Mathf.SmoothStep(0f, 1f, (i - a) / (b - a));
                float enter = S(0, 88);
                float change = S(150, 229);
                float rest = S(90, 106) - S(150, 167) + S(231, 252) - S(320, 344);
                float exit = S(324,395);
                var focus = Vector3.Lerp(actor, Vector3.Lerp(shrine.transform.position, pot.transform.position, change),
                    0.49f * enter) + Vector3.up * (1.05f - 0.11f * rest + exit * 1.85f);
                var orbit = Quaternion.Euler(10f - 7f * enter + 5f * change + 14f * exit,
                    -20f + 43f * S(0,140) - 17f * change - 31f * S(222,333) + exit * 79f, 0f);
                float reach = 5.76f - 1.47f * enter - 0.67f * change + exit * 10f;
                if (!visit)
                {
                    view.fieldOfView = 47f - 3f * enter + 8f * exit;
                    view.transform.SetPositionAndRotation(focus - orbit * Vector3.forward * reach, orbit);
                }
                sky.Set(10.5f + 8.82f * S(150, 324), WeatherKind.Clear);
                if (i >= 0 && (!sample || i % 4 == 0))
                    ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                mix.Render(i >= 0);
                if (i < 0) continue;
                var v = motor.Velocity;
                float Height(Transform bone) => bone.position.y - actor.y;
                float hands = Vector3.Distance(rig.WristL.position,rig.WristR.position);
                data.AppendLine(FormattableString.Invariant($"{i},{(hud.Kneeling?1:0)},{d.magnitude:F3},{new Vector2(v.x,v.z).magnitude:F3},{Height(rig.Hips):F4},{Height(rig.Head):F4},{Height(rig.KneeL):F4},{Height(rig.KneeR):F4},{Height(rig.AnkleL):F4},{Height(rig.AnkleR):F4},{Height(rig.ToesL):F4},{Height(rig.ToesR):F4},{hands:F4},{Height(rig.WristL):F3},{Vector3.Angle(motor.transform.forward,d):F3}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", data.ToString());
            Debug.Log($"Pilgrim prayer={prayer}, cooking={cooking}, free={!motor.Input.GameplayBlocked}");
            mix.Dispose();
            InputSystem.RemoveDevice(keys);
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit(prayer > 48 && cooking > 72 && !motor.Input.GameplayBlocked ? 0 : 1);
        }

        private static IEnumerator IslandLoot(string path)
        {
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 56; i++) yield return null;
            var motor = FindAnyObjectByType<Player.PlayerMotor>();
            foreach (var gear in FindObjectsByType<World.WeaponPickup>())
            {
                if (gear.Weapon == null || gear.Weapon.Class != WeaponClass.OneHanded) continue;
                var capsule = motor.GetComponent<CharacterController>();
                capsule.enabled = false;
                var point = gear.transform.position - Vector3.forward * 4.86f;
                if (Physics.Raycast(point + Vector3.up * 4f, Vector3.down, out var hit, 12f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) point = hit.point;
                motor.transform.SetPositionAndRotation(point + Vector3.up * 0.11f, Quaternion.identity);
                capsule.enabled = true;
                for (int i = 0; i < 30; i++) yield return null;
                yield return Gather(System.IO.Path.ChangeExtension(path, null), motor, null, gear);
                yield break;
            }
            Debug.LogError("Run -zxloot in the island scene.");
            Application.Quit(1);
        }

        // A measured walk past a line of items, then a pickup from a standstill.
        private static IEnumerator Gather(string stem, Player.PlayerMotor motor, RegionWorld world, World.WeaponPickup gear)
        {
            var body = motor.transform;
            var cam = Camera.main;
            motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var animator = motor.GetComponent<CharacterAnimator>();
            var rig = animator.Rig;
            var island = gear != null;
            var interactor = motor.GetComponent<World.PlayerInteractor>();
            var forward = island ? Vector3.forward : Quaternion.Euler(0f, motor.CameraRig.Yaw, 0f) * Vector3.right;
            var heading = Quaternion.LookRotation(forward);
            var axis = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f) * forward;
            var start = body.position;
            var ids = new[] { "maca", "cogumelo", "pimenta", "ambar" };
            var targets = new Vector3[ids.Length];
            var initial = new int[ids.Length];
            if (!island)
            {
                var along = new[] { 2.38f, 5.48f, 8.54f, 14.72f };
                for (int j = 0; j < ids.Length; j++)
                {
                    var spot = start - world.Origin + forward * along[j] + heading * Vector3.right * (j % 2 == 0 ? 0.39f : -0.38f);
                    var material = MaterialCatalog.Find(ids[j]);
                    initial[j] = motor.Character.Count(material);
                    targets[j] = world.WorldAt(spot.x, spot.z, 0.028f);
                    World.MaterialPickup.Spawn(material, targets[j]);
                }
            }
            else targets[0] = gear.transform.position;
            var csv = new System.Text.StringBuilder();
            csv.AppendLine("i,items,action,speed,travel,hipY,headY,leftY,rightY,lx,ly,lz,rx,ry,rz,tx,ty,tz,rxArm,ryArm,rzArm,bodyY");
            var end = new WaitForEndOfFrame();
            int collected = 0;
            for (int i = 0; i < (island ? 156 : 237); i++)
            {
                var pace = island ? (i >= 10 && i < 71 || i >= 114 && i < 138 ? 0.5f : 0f)
                    : i < 8 || i >= 203 ? 0f : i < 75 ? 0.5f : i < 101 ? 0.34f : i < 158 ? 0.5f : 1f;
                Pilot.ScriptedMove = new Vector2(axis.x, axis.z) * pace;
                InputSystem.QueueStateEvent(keyboard, island && i == 81 ? new KeyboardState(Pilot.InteractKey) : new KeyboardState());
                Pilot.ScriptedInteractPress = !island && interactor.Goods != null && Vector3.Distance(interactor.Goods.transform.position, body.position) < 1.3f;
                yield return null;
                var p = body.position;
                if (island && i == 81)
                    Debug.Log($"Input F={motor.Input.InteractPressed} target={interactor.Current?.name} focus={Application.isFocused}.");
                var orbit = Mathf.SmoothStep(0f, 1f, (i - (island ? 34f : 55f)) / (island ? 52f : 81f));
                var angle = island ? -68f - 42f * orbit : -86f - 59f * orbit;
                var q = heading * Quaternion.Euler(12f, angle, 0f);
                var focus = p + Vector3.up * 0.8f + forward * (island ? 0.38f : 0.32f);
                cam.fieldOfView = 44f;
                cam.transform.SetPositionAndRotation(focus - q * Vector3.forward * (island ? 3.8f - 0.67f * orbit : 3.57f), q);
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                collected = island && gear.Taken ? 1 : 0;
                if (!island)
                    for (int j = 0; j < ids.Length; j++) collected += motor.Character.Count(MaterialCatalog.Find(ids[j])) - initial[j];
                var target = targets[Mathf.Clamp(collected - 1, 0, ids.Length - 1)];
                var v = motor.Velocity;
                string XYZ(Vector3 x) => FormattableString.Invariant($"{x.x:F4},{x.y:F4},{x.z:F4}");
                csv.AppendLine(FormattableString.Invariant($"{i},{collected},{animator.CurrentAction},{new Vector2(v.x,v.z).magnitude:F4},{Vector3.Dot(p-start,forward):F4},{rig.Hips.position.y-p.y:F4},{rig.Head.position.y-p.y:F4},{rig.AnkleL.position.y-p.y:F4},{rig.AnkleR.position.y-p.y:F4},{XYZ(rig.WristL.position)},{XYZ(rig.WristR.position)},{XYZ(target)},{XYZ(rig.ArmR.position)},{p.y:F4}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            if (island)
            {
                foreach (var item in FindObjectsByType<World.WeaponPickup>())
                {
                    if (item.Taken || item.transform.childCount == 0) continue;
                    var art = item.transform.GetChild(0);
                    var headingTo = Quaternion.LookRotation(Vector3.Cross(art.forward, Vector3.up), Vector3.up);
                    var shot = headingTo * Quaternion.Euler(54f, 19f, 0f);
                    float range = item.Weapon.Class == WeaponClass.Shield ? 1.12f : 1.93f;
                    var focus = art.position + art.forward * (item.Weapon.Class == WeaponClass.Spear ? 0.41f : 0f);
                    cam.transform.SetPositionAndRotation(focus - shot * Vector3.forward * range, shot);
                    yield return null;
                    ScreenCapture.CaptureScreenshot(stem + "-" + item.Weapon.Class + ".png");
                    yield return end;
                }
            }
            Debug.Log($"Gather island={island} count={collected}.");
            InputSystem.RemoveDevice(keyboard);
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.65f);
            Application.Quit(collected == (island ? 1 : ids.Length) ? 0 : 1);
        }

        // Same side view and same six sole probes through the start, brake and
        // reversal of each gait. Read after IK and the late direct-clip pass.
        private static IEnumerator StrideSequence(string stem, Player.PlayerMotor motor, CharacterRig rig)
        {
            var sample = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsample") >= 0;
            var cam = Camera.main;
            var yaw = motor.CameraRig.Yaw;
            motor.CameraRig.enabled = false;
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            World.Atmosphere.AtmosphereController.Current?.Set(9.38f, WeatherKind.Clear);
            var csv = new System.Text.StringBuilder(158000);
            csv.Append("i,axis,sprint,speed,x,y,z,yaw,hipsY,headY,grounded");
            for (int k = 0; k < rig.Contacts.Count; k++)
                csv.Append($",x{k},y{k},z{k},gap{k}");
            var maker = motor.GetComponent<World.Region.FootprintMaker>();
            csv.AppendLine(",step,kneeL,ankleL,kneeR,ankleR");
            // Measure the rendered chains after planting and terrain adaptation.
            // Both angles are in degrees, with zero at a straight knee / neutral ankle.
            void AppendLeg(Transform thigh, Transform knee, Transform ankle)
            {
                var shin = ankle.position - knee.position;
                float bend = Vector3.Angle(knee.position - thigh.position, shin);
                float pitch = 90f - Vector3.Angle(shin, ankle.forward);
                csv.Append(FormattableString.Invariant($",{bend:F2},{pitch:F2}"));
            }
            Time.captureFramerate = 30;
            var end = new WaitForEndOfFrame();
            cam.fieldOfView = 42f;
            using var mix = new CaptureMix(stem);
            // -zxtri: profile, front three-quarter and back of every frame instead of the single side view.
            using var tri = TriView.Open();
            for (int i = -15; i < 516; i++)
            {
                float axis = i switch
                {
                    < 8 => 0f, < 63 => 0.5f, < 84 => 0f, < 126 => 1f, < 147 => 0f,
                    < 188 => 1f, < 214 => 0f, < 259 => 0.5f, < 319 => -0.5f,
                    < 340 => 0f, < 386 => -1f, < 438 => 1f, < 480 => -1f, _ => 0f
                };
                Pilot.ScriptedMove = Vector2.right * axis;
                Pilot.ScriptedSprint = (i >= 147 && i < 188) || (i >= 410 && i < 480);
                yield return null;
                var body = motor.transform;
                var p = body.position;
                var view = Quaternion.Euler(5f, yaw, 0f);
                cam.transform.SetPositionAndRotation(p + Vector3.up * 0.876f - view * Vector3.forward * 3.54f, view);
                if (i >= 0 && tri == null && (!sample || i % 6 == 0))
                    ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                mix.Render(i >= 0);
                if (i < 0) continue;
                tri?.Capture(stem + "-" + i.ToString("D3") + ".jpg", p + Vector3.up * 0.80f, body.eulerAngles.y, TriView.Ground);
                var v = motor.Velocity;
                var speed = new Vector2(v.x,v.z).magnitude;
                csv.Append(FormattableString.Invariant($"{i},{axis},{(Pilot.ScriptedSprint ? 1 : 0)},{speed:F5},{p.x:F5},{p.y:F5},{p.z:F5},{body.eulerAngles.y:F3},{rig.Hips.position.y-p.y:F5},{rig.Head.position.y-p.y:F5},{(motor.IsGrounded ? 1 : 0)}"));
                foreach (var (joint, local) in rig.Contacts)
                {
                    var pt = joint.TransformPoint(local);
                    float gap = Physics.Raycast(pt + Vector3.up * 0.48f, Vector3.down, out var hit, 3f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? pt.y - hit.point.y : float.NaN;
                    csv.Append(FormattableString.Invariant($",{pt.x:F5},{pt.y:F5},{pt.z:F5},{gap:F5}"));
                }
                csv.Append($",{(maker != null && maker.StrikeFrame == Time.frameCount ? maker.StrikeSide : 0)}");
                AppendLeg(rig.LegL, rig.KneeL, rig.AnkleL);
                AppendLeg(rig.LegR, rig.KneeR, rig.AnkleR);
                csv.AppendLine();
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            mix.Dispose();
            Time.captureFramerate = 0;
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        private static IEnumerator GroveSequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = Environment.GetCommandLineArgs();
            var sample = Array.IndexOf(args, "-zxsample") >= 0;
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 52; i++) yield return null;
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var sky = World.Atmosphere.AtmosphereController.Current;
            var tree = Array.Find(FindObjectsByType<CapsuleCollider>(), c => c.name.EndsWith("/pereira/51_14"));
            if (world?.Motor == null || tree == null || cam == null || sky == null)
            {
                Debug.LogError("Grove camera requires ValeInicial and the entrance orchard.");
                Application.Quit(1);
                yield break;
            }
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            world.Motor.CameraRig.enabled = false;
            var rays = cam.GetComponent<World.Atmosphere.SunShafts>();
            if (rays != null) rays.enabled = Array.IndexOf(args, "-zxplain") < 0;
            var end = new WaitForEndOfFrame();
            var forward = Quaternion.Euler(0f, 120f, 0f) * Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            var trunk = tree.transform.position;
            cam.fieldOfView = 61f;
            for (int i = -18; i < 120; i++)
            {
                yield return null;
                sky.Set(7.72f, WeatherKind.Clear);
                float t = Mathf.SmoothStep(0f, 1f, i / 119f);
                var view = Quaternion.Euler(-14f - 6f * t, 110f + 19f * t, 0f);
                var pos = trunk + Vector3.up * 0.94f - forward * (4.83f - t * 1.06f) + right * (4.05f * t - 2.13f);
                cam.transform.SetPositionAndRotation(pos, view);
                if (i >= 0 && (!sample || i % 6 == 0))
                    ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
            }
            Time.captureFramerate = 0;
            Pilot.ScriptedMove = null;
            yield return new WaitForSecondsRealtime(0.55f);
            Application.Quit();
        }

        // Fixed-step sky and exposure comparison across the two light handovers.
        private static IEnumerator SkySequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var sample = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsample") >= 0;
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 52; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world?.Motor;
            var cam = Camera.main;
            var sky = World.Atmosphere.AtmosphereController.Current;
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            if (motor == null || cam == null || sky == null)
            {
                Debug.LogError("Use -zxsky in ValeInicial.");
                Application.Quit(1);
                yield break;
            }
            motor.CameraRig.enabled = false;
            var end = new WaitForEndOfFrame();
            var heading = Quaternion.Euler(0, -motor.CameraRig.Yaw, 0) * Vector3.right;
            var metrics = new System.Text.StringBuilder("frame,hour,sunHeight,ambientR,ambientG,ambientB,intensity,shadow,lightX,lightY,lightZ,weather\n");
            for (int i = 0; i < 528; i++)
            {
                int shot = i / 96;
                float t = (i % 96) / 95f;
                if (sample && shot != 4 && i % 6 != 0 && i % 96 != 95) continue;
                Pilot.ScriptedMove = shot == 4 ? new Vector2(heading.x, heading.z) * 0.5f : Vector2.zero;
                yield return null;
                float hour = shot switch
                {
                    0 => 5.2f + 3.3f * t,
                    1 => 9f + 6f * t,
                    2 => 15.7f + 3.3f * t,
                    3 => 18.1f + 3.8f * t,
                    4 => 16.3f + 3.4f * t,
                    _ => 23.77f
                };
                var kind = i < 492 ? WeatherKind.Clear : i < 504 ? WeatherKind.Cloudy : i < 516 ? WeatherKind.Rain : WeatherKind.Storm;
                if (shot == 5)
                {
                    sky.Clock.Set(i < 492 ? 4 : 0, hour);
                    if (i >= 492) hour = 11.3f;
                }
                sky.Set(hour, kind);
                cam.fieldOfView = shot == 4 ? 42f : 60f;
                var pos = shot switch
                {
                    0 => world.WorldAt(562f, 716f, 26f),
                    1 => world.WorldAt(563.3f, 880.6f, 44f),
                    2 => world.Origin + new Vector3(756f, 2.3f, 315f),
                    3 => world.WorldAt(562f, 716f, 26f),
                    _ => world.WorldAt(560f, 713f, 40f)
                };
                var view = shot switch
                {
                    0 => Quaternion.Euler(-11f, 103f + 25f * t, 0f),
                    1 => Quaternion.Euler(-16f, 313f + 54f * t, 0f),
                    2 => Quaternion.Euler(-9f, -79f + 32f * t, 0f),
                    3 => Quaternion.Euler(-9f - t * 37f, 110f + 18f * t, 0f),
                    4 => Quaternion.Euler(5f, -28f + 68f * t, 0f),
                    _ => Quaternion.Euler(i < 492 ? -82f : -14f, 120f, 0f)
                };
                if (shot == 4) pos = motor.transform.position + Vector3.up * 0.87f - view * Vector3.forward * 3.78f;
                cam.transform.SetPositionAndRotation(pos, view);
                if (!sample || i % 6 == 0 || i % 96 == 95)
                    ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                var light = sky.Sun;
                var dir = -light.transform.forward;
                var ambient = Shader.GetGlobalColor("_ZxAmbient");
                metrics.AppendLine(FormattableString.Invariant($"{i},{hour:F4},{sky.SunHeight:F4},{ambient.r:F4},{ambient.g:F4},{ambient.b:F4},{light.intensity:F4},{light.shadowStrength:F4},{dir.x:F4},{dir.y:F4},{dir.z:F4},{kind}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", metrics.ToString());
            Time.captureFramerate = 0;
            Pilot.ScriptedMove = null;
            yield return new WaitForSecondsRealtime(0.55f);
            Application.Quit();
        }

        // "-zxcompass": orbit the stationary hero through 360 degrees, then
        // hold the view still while the hero turns (150–210). Only the orbit
        // should scroll the compass.
        private static IEnumerator CompassSequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            Time.captureFramerate = 30;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 42; i++) yield return null;
            var motor = RegionWorld.Current?.Motor;
            if (motor == null || motor.CameraRig == null)
            {
                Debug.LogError("Compass capture requires the valley hero and camera.");
                Application.Quit(1);
                yield break;
            }
            World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            motor.transform.rotation = Quaternion.identity;
            for (int frame = 0; frame <= 210; ++frame)
            {
                Pilot.ScriptedLook = frame >= 15 && frame < 135 ? new Vector2(1.875f, 0f) : Vector2.zero;
                if (frame >= 150) motor.transform.rotation = Quaternion.Euler(0f, 6f * (frame - 150), 0f);
                if (frame % 15 == 0)
                    Debug.Log($"Compass {frame:D3} hero={motor.transform.eulerAngles.y:F1} camera={motor.CameraRig.Yaw:F1}");
                ScreenCapture.CaptureScreenshot(stem + "-" + frame.ToString("D3") + ".png");
                yield return null;
            }
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        // Follow the hero through a squall and under the canvas. The bolt is
        // aimed at empty ground using the regular damage and lighting path.
        // Confirm that hiding the HUD does not block the pouch, and that
        // closing the pouch preserves the previous visibility choice.
        private static IEnumerator Controls(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            Time.captureFramerate = 30;
            for (int i = 0; i < 42; i++) yield return null;
            var keys = InputSystem.AddDevice<Keyboard>();
            var input = FindAnyObjectByType<Pilot>();
            int shot = 0;
            bool ok = input != null;
            foreach (var key in new[] { Key.None, Key.H, Key.F10, Key.Tab, Key.Escape, Key.F10, Key.H })
            {
                if (key != Key.None) InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                for (int i = 0; i < 17; i++) yield return null;
                ok &= input != null && input.GameplayBlocked == (key == Key.Tab);
                ScreenCapture.CaptureScreenshot(stem + "-" + (++shot) + ".png");
            }
            InputSystem.RemoveDevice(keys);
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log($"HUD and pouch controls passed={ok}");
            Application.Quit(ok ? 0 : 1);
        }

        // Reproduce shoulder-camera obstructions with the normal HUD, input reader,
        // collisions and LateUpdate. Only the cut from the camp to the grove teleports.
        private static IEnumerator Chase(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var sample = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsample") >= 0;
            Time.captureFramerate = 30;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 50; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world?.Motor;
            var view = Camera.main;
            var pot = World.CookingPot.AtEntrance;
            var tree = Array.Find(FindObjectsByType<CapsuleCollider>(), c => c.name.EndsWith("/pereira/51_14"));
            if (motor == null || motor.CameraRig == null || view == null || pot == null || tree == null)
            {
                Debug.LogError("Use -zxchase in ValeInicial.");
                Application.Quit(1);
                yield break;
            }
            var camera = motor.CameraRig;
            var rig = motor.GetComponent<CharacterAnimator>().Rig;
            var capsule = motor.GetComponent<CharacterController>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var fire = pot.transform.position;
            var route = new[] { fire + new Vector3(-1.68f,0f,0.52f), fire + new Vector3(-0.20f,0f,1.55f), fire + new Vector3(2.44f,0f,3.63f) };
            int turn = 0;
            var end = new WaitForEndOfFrame();
            var info = new System.Text.StringBuilder("i,x,y,z,eyeX,eyeY,eyeZ,yaw,pitch,zoom,fov,depth,headX,headY,bootY,obstacle,inside\n");
            using var mix = new CaptureMix(stem);
            for (int n = -20; n < 606; n++)
            {
                int i = n >= 300 ? n - 36 : n;
                bool grove = n >= 300;
                if (n == 300)
                {
                    var start = tree.transform.position - world.Origin + Vector3.forward * 2.65f;
                    capsule.enabled = false;
                    motor.transform.SetPositionAndRotation(world.WorldAt(start.x, start.z, 0.1f), Quaternion.identity);
                    capsule.enabled = true;
                }
                var d = route[turn] - motor.transform.position;
                d.y = 0f;
                if (!grove && turn < 2 && d.magnitude < 0.33f) turn++;
                var angle = grove ? -65f + 167f * Mathf.SmoothStep(0f, 1f, (i-305f)/82f)
                    - 99f * Mathf.SmoothStep(0f, 1f, (i-396f)/56f)
                    : 64f - 26f * Mathf.SmoothStep(0f, 1f, i/98f)
                    + 360f * Mathf.SmoothStep(0f, 1f, (i-138f)/159f);
                var pitch = grove ? 4f + 12f * Mathf.SmoothStep(0f, 1f, (i-411f)/80f)
                    : 12f - 7f * Mathf.SmoothStep(0f, 1f, (i-61f)/65f);
                Pilot.ScriptedLook = new Vector2(Mathf.DeltaAngle(camera.Yaw, angle), camera.Pitch - pitch) / 1.6f;
                float wheel = i >= 368 && i < 389 && i%4 == 0 ? 1f : i >= 393 && i < 418 && i%4 == 0 ? -1f : 0f;
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.up * wheel });
                var walk = Quaternion.Euler(0f, -camera.Yaw, 0f) * d.normalized;
                float pace = i < 0 ? 0f : i < 34 ? 0.5f : turn < 2 ? 0.92f : d.magnitude < 0.10f ? 0f : Mathf.Min(0.74f, d.magnitude);
                Pilot.ScriptedMove = grove ? (i >= 427 && i < 544 ? Vector2.up : Vector2.zero) : new Vector2(walk.x,walk.z) * pace;
                Pilot.ScriptedSprint = i >= 451 && i < 537;
                Pilot.ScriptedJump = i == 479;
                yield return null;
                bool keep = n >= 0 && (!grove || i >= 300);
                if (keep && (!sample || i % 5 == 0)) ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                mix.Render(keep);
                if (!keep) continue;
                var p = motor.transform.position;
                var e = view.transform.position;
                var h = view.WorldToViewportPoint(rig.Head.position);
                var foot = Mathf.Min(view.WorldToViewportPoint(rig.AnkleL.position).y, view.WorldToViewportPoint(rig.AnkleR.position).y);
                var hit = Physics.Linecast(e, rig.Head.position, out var block, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool inside = Physics.CheckSphere(e, 0.065f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                info.AppendLine(FormattableString.Invariant($"{i},{p.x:F4},{p.y:F4},{p.z:F4},{e.x:F4},{e.y:F4},{e.z:F4},{camera.Yaw:F3},{camera.Pitch:F3},{camera.Distance:F3},{view.fieldOfView:F2},{h.z:F4},{h.x:F4},{h.y:F4},{foot:F4},{(hit?block.collider.name:"")},{(inside?1:0)}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", info.ToString());
            mix.Dispose();
            InputSystem.RemoveDevice(mouse);
            Pilot.ScriptedLook = Vector2.zero;
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.65f);
            Application.Quit();
        }

        private static IEnumerator Squall(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var sample = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsample") >= 0;
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 45; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world?.Motor;
            var camera = Camera.main;
            var pot = World.CookingPot.AtEntrance;
            var weather = FindAnyObjectByType<World.Atmosphere.WeatherEffects>();
            if (motor == null || camera == null || pot == null || weather == null)
            {
                Debug.LogError("Use -zxsquall in ValeInicial.");
                Application.Quit(1);
                yield break;
            }
            var hud = FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            motor.CameraRig.enabled = false;
            var control = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f);
            var fire = pot.transform.position;
            var ridge = fire + new Vector3(2.65f, 0f, 3.84f);
            var stop = ridge - new Vector3(0.21f, 0f, 0.21f);
            var sky = weather.Atmosphere;
            var bolt = world.WorldAt(world.Data.spawn.u - 13f, world.Data.spawn.v + 24f);
            var route = new[] { fire + new Vector3(-1.68f,0f,0.52f), fire + new Vector3(-0.20f,0f,1.55f), stop };
            int turn = 0, dry = 0;
            var actorMotion = motor.GetComponent<CharacterAnimator>();
            var steps = motor.GetComponent<World.Region.FootprintMaker>();
            var rig = actorMotion.Rig;
            var end = new WaitForEndOfFrame();
            var metrics = new System.Text.StringBuilder("frame,rain,wet,windX,windZ,strength,gust,x,y,z,dist,speed,roof,exposure,guard,wrist,drips,spray,rainsteps\n");
            using var mix = new CaptureMix(stem);
            sky.Set(16.79f, WeatherKind.Rain);
            for (int i = -30; i < 336; i++)
            {
                if (i == 78) sky.Set(17.53f, WeatherKind.Storm);
                if (i == 125) weather.Strike(bolt, false);
                if (i == 167) sky.Set(18.22f, WeatherKind.Rain);
                var d = route[turn] - motor.transform.position;
                d.y = 0f;
                float pace = i < 0 || (i >= 66 && i < 164) ? 0f : i < 66 ? 0.5f : 0.78f;
                if (turn == 2) pace = Mathf.Min(pace, d.magnitude < 0.11f ? 0f : d.magnitude * 1.1f);
                else if (d.magnitude < 0.34f) turn++;
                // Turn back towards the warm light once inside the tent.
                if (i >= 260)
                {
                    d = fire - motor.transform.position;
                    d.y = 0f;
                    pace = i < 270 ? 0.19f : 0f;
                }
                var walk = control * d.normalized;
                Pilot.ScriptedMove = new Vector2(walk.x, walk.z) * pace;
                yield return null;
                var actor = motor.transform.position;
                var approach = Mathf.SmoothStep(0f, 1f, (i - 164) / 130f);
                var t = Mathf.SmoothStep(0f, 1f, i / 77f);
                var q = Quaternion.Euler(3.5f, -48f - 68f * t, 0f);
                var pivot = actor + Vector3.up * Mathf.Lerp(0.83f, 1.39f, t);
                var dist = Mathf.Lerp(3.28f, 1.78f, t);
                camera.fieldOfView = 43f;
                if (i >= 78 && i < 167)
                {
                    pivot = actor + Vector3.up * 0.88f;
                    q = Quaternion.Euler(-8f, -25f - 11f * (i - 78) / 89f, 0f);
                    camera.fieldOfView = 60f;
                    dist = 4.8f;
                }
                if (i >= 167)
                {
                    pivot = Vector3.Lerp(actor, fire, 0.12f) + Vector3.up * 1.01f;
                    float orbit = Mathf.SmoothStep(0f, 1f, (i - 166) / 53f)
                        - Mathf.SmoothStep(0f, 1f, (i - 223) / 58f);
                    q = Quaternion.Euler(14f - 11f * approach, 53f - 31f * approach + 46f * orbit, 0f);
                    float inside = Mathf.SmoothStep(0f, 1f, (i - 208) / 45f);
                    dist = 5.1f - 0.66f * approach - 2.08f * inside;
                    camera.fieldOfView = 51f + 2f * inside;
                }
                camera.transform.SetPositionAndRotation(pivot - q * Vector3.forward * dist, q);
                if (i < 0)
                {
                    yield return end;
                    mix.Render(false);
                    continue;
                }
                if (!sample || i % 8 == 0 || i >= 124 && i <= 135 || i == 335)
                    ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                mix.Render(true);
                var wind = Shader.GetGlobalVector("_ZxWind");
                float range = new Vector2(actor.x - ridge.x, actor.z - ridge.z).magnitude;
                if (range < 0.80f) dry++;
                float speed = new Vector2(motor.Velocity.x, motor.Velocity.z).magnitude;
                metrics.AppendLine(FormattableString.Invariant($"{i},{sky.RainIntensity:F3},{sky.Wetness:F3},{wind.x:F3},{wind.y:F3},{wind.z:F3},{wind.w:F3},{actor.x:F3},{actor.y:F3},{actor.z:F3},{range:F3},{speed:F3},{weather.Sheltered:F3},{Shader.GetGlobalFloat("_ZxExposure"):F3},{actorMotion.RainGuard:F3},{Vector3.Distance(rig.WristR.position,rig.Head.position):F3},{weather.Drips},{weather.Splashes},{steps.RainSteps}"));
            }
            System.IO.File.WriteAllText(stem + ".csv", metrics.ToString());
            mix.Dispose();
            Debug.Log($"Squall route={turn} under ridge={dry} frames");
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit();
        }

        private static IEnumerator CampSequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 44; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world?.Motor;
            var camera = Camera.main;
            var pot = Zeldexile.World.CookingPot.AtEntrance;
            if (motor == null || camera == null || pot == null)
            {
                Debug.LogError("The valley camp is missing.");
                Application.Quit(1);
                yield break;
            }
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            var input = motor.GetComponent<Zeldexile.World.PlayerInteractor>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var focus = pot.transform.position;
            motor.CameraRig.enabled = false;
            var yaw = motor.CameraRig.Yaw;
            var sky = Zeldexile.World.Atmosphere.AtmosphereController.Current;
            sky.Set(17.42f, WeatherKind.Clear);
            int prompt = 0, warming = 0;
            var animator = motor.GetComponent<CharacterAnimator>();
            for (int i = -16; i < 240; i++)
            {
                var d = focus - motor.transform.position;
                d.y = 0f;
                var walk = Quaternion.Euler(0f, -yaw, 0f) * d.normalized;
                var speed = i < 0 ? 0f : Mathf.Clamp((d.magnitude - 1.48f) * 1.12f, 0f, 0.5f);
                Pilot.ScriptedMove = new Vector2(walk.x, walk.z) * speed;
                InputSystem.QueueStateEvent(keyboard, i == 123 ? new KeyboardState(Key.LeftCtrl) : new KeyboardState());
                yield return null;
                if (i < 0) continue;
                var progress = Mathf.SmoothStep(0f, 1f, i / 226f);
                var approach = Mathf.SmoothStep(0f, 1f, i / 120f);
                var arc = Mathf.SmoothStep(0f, 1f, (i - 95f) / 144f);
                var pivot = Vector3.Lerp(motor.transform.position, focus, 0.18f + 0.31f * approach);
                pivot.y += 1.16f - 0.47f * Mathf.SmoothStep(0f, 1f, (i - 94f) / 55f);
                var q = Quaternion.Euler(12f + 4f * Mathf.Sin(approach * Mathf.PI) - 8f * arc, 27f - 21f * approach - 39f * arc, 0f);
                camera.fieldOfView = 51f - 12f * progress;
                camera.transform.SetPositionAndRotation(pivot - q * Vector3.forward * (5.1f - 1.5f * approach - arc), q);
                sky.Set(17.42f + progress * 2.61f, WeatherKind.Clear);
                if (input != null && input.Current == pot) prompt++;
                if (animator.WarmingHands) warming++;
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
            }
            Debug.Log($"Camp distance={Vector3.Distance(focus, motor.transform.position):F2} m, cooking available in {prompt} frames, warming hands in {warming}.");
            InputSystem.RemoveDevice(keyboard);
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.65f);
            Application.Quit(prompt > 0 && warming > 0 ? 0 : 1);
        }

        // A matched side view on the same stretch of road as the jump test.
        private static IEnumerator CrouchSequence(string stem, Player.PlayerMotor motor, CharacterRig rig)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var hud = FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            var cam = Camera.main;
            var heading = motor.CameraRig.Yaw;
            motor.CameraRig.enabled = false;
            var capsule = motor.GetComponent<CharacterController>();
            var csv = new System.Text.StringBuilder(40960);
            csv.AppendLine("i,crouch,height,speed,x,y,z,yaw,hips,head,tilt,lx,ly,lz,rx,ry,rz,ltx,lty,ltz,rtx,rty,rtz,handL,handR,kneeL,kneeR");
            var end = new WaitForEndOfFrame();
            using var tri = TriView.Open();
            // "-zxgolpes espada|galho|duas|grande|tronco|machado|jura|lanca|maos": crouched on the spot he draws, strikes, strikes hard and puts it
            // away; with "-zxempe" he does it on his feet.
            var args = Environment.GetCommandLineArgs();
            var with = Array.IndexOf(args, "-zxgolpes") is var at && at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
            var standing = with != null && Array.IndexOf(args, "-zxempe") >= 0;
            var combat = motor.GetComponent<Player.PlayerCombat>();
            if (with != null && with != "maos")
            {
                var kind = with is "grande" or "tronco" or "machado" or "jura" ? WeaponClass.TwoHanded : with == "lanca" ? WeaponClass.Spear : WeaponClass.OneHanded;
                motor.Character.GiveWeapon(with == "jura" ? Uniques.Find(SwordInStone.Id).Forge().Weapon : new WeaponInstance(WeaponCatalog.ForTier(kind, with is "galho" or "tronco" ? 0 : kind == WeaponClass.Spear || with == "machado" ? 1 : 2)), true, true);
                if (with == "duas")
                {
                    var other = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
                    motor.Character.GiveWeapon(other, false, true);
                    motor.Character.Equip(other, true);
                }
            }

            for (int i = 0; i < (with != null ? 320 : 248); i++)
            {
                InputSystem.QueueStateEvent(keyboard, i == 12 && !standing || with == null && (i == 160 || i == 187 || i == 225)
                    ? new KeyboardState(Key.LeftCtrl) : new KeyboardState());
                if (with != null)
                {
                    if (i == 40 || i >= 80 && i < 150 && i % 7 == 0) Pilot.ScriptedAttackPress = true;
                    if (i == 180) Pilot.ScriptedHeavyPress = true;
                    if (i == 262 && with != "maos") Pilot.ScriptedSheathePress = true;
                }

                Pilot.ScriptedMove = with != null || i < 35 || i >= 106 && i < 132 || i >= 210 ? Vector2.zero :
                    i >= 132 && i < 160 ? Vector2.right * 0.53f : Vector2.right;
                yield return null;
                var p = motor.transform.position;
                var orbit = Mathf.SmoothStep(0f, 1f, (i - 82f) / 59f) - Mathf.SmoothStep(0f, 1f, (i - 162f) / 62f);
                var q = Quaternion.Euler(6f, heading - 61f * orbit, 0f);
                cam.fieldOfView = 43f;
                cam.transform.SetPositionAndRotation(p + Vector3.up * 0.845f - q * Vector3.forward * 3.23f, q);
                if (tri == null) ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
                yield return end;
                tri?.Capture(stem + "-" + i.ToString("D3") + ".jpg", p + Vector3.up * (standing ? 0.9f : 0.62f), motor.transform.eulerAngles.y, TriView.Ground);
                var v = motor.Velocity;
                var h = rig.Hips.position;
                var tilt = Vector3.Angle(Vector3.up, rig.Head.position - h);
                string Joint(Transform j) => FormattableString.Invariant($"{j.position.x:F5},{j.position.y:F5},{j.position.z:F5}");
                // Zero at a straight knee, as in the stride capture.
                float Knee(Transform thigh, Transform knee, Transform ankle) =>
                    Vector3.Angle(knee.position - thigh.position, ankle.position - knee.position);
                csv.AppendLine(FormattableString.Invariant($"{i},{(motor.Crouching ? 1 : 0)},{capsule.height:F4},{new Vector2(v.x,v.z).magnitude:F4},{Joint(motor.transform)},{motor.transform.eulerAngles.y:F2},{h.y-p.y:F5},{rig.Head.position.y-p.y:F5},{tilt:F2},{Joint(rig.AnkleL)},{Joint(rig.AnkleR)},{Joint(rig.ToesL)},{Joint(rig.ToesR)},{rig.WristL.position.y-p.y:F4},{rig.WristR.position.y-p.y:F4},{Knee(rig.LegL, rig.KneeL, rig.AnkleL):F1},{Knee(rig.LegR, rig.KneeR, rig.AnkleR):F1}"));
                if (with != null && combat.ClipRunning && i % 5 == 0) Debug.Log($"Crouched {i}: {combat.CurrentClip}.");
            }
            InputSystem.RemoveDevice(keyboard);
            Pilot.ScriptedMove = null;
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.7f);
            Application.Quit();
        }

        private static IEnumerator Capture(string path)
        {
            yield return new WaitForSecondsRealtime(6f);
            // On a slow start the six seconds end in the very first frame: let the camera and the plants settle.
            for (var i = 0; i < 30; i++) yield return null;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsemjanela") >= 0)
            {
                // The hidden Windows player has no back buffer to photograph.
                var camera = Camera.main;
                var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var previous = camera.targetTexture;
                var active = RenderTexture.active;
                camera.targetTexture = target;
                for (var i = 0; i < 8; i++) { yield return new WaitForEndOfFrame(); camera.Render(); }
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
                Destroy(image);
            }
            else
            {
                ScreenCapture.CaptureScreenshot(path);
                yield return new WaitForSecondsRealtime(1.5f);
            }
            Application.Quit();
        }
    }
}
