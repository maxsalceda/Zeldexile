using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Zeldexile.Domain;

namespace Zeldexile.Player
{
    /// <summary>
    /// Polls keyboard/mouse and gamepad. Kept in one place so the rest of the code never touches devices.
    /// Six skill keys (mouse buttons and 1-4 at first) and two flask keys (Q and E) can be rebound; the rest is fixed.
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour
    {
        // In a fixed-rate recording, wall-clock time includes the cost of
        // saving images. Use the recording clock for input, lens and HUD.
        internal static float PresentationDelta =>
            Time.captureFramerate > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        /// <summary>Fixed keys. The six skill keys and the two flask keys are the ones the player may change.</summary>
        public const Key GuardKey = Key.R, InteractKey = Key.F, ThrowKey = Key.G, SkillsKey = Key.K, GearKey = Key.I, JournalKey = Key.J;

        private static readonly int[] DefaultKeys =
        {
            KeyBind.MouseLeft, KeyBind.MouseRight, (int)Key.Digit1, (int)Key.Digit2, (int)Key.Digit3, (int)Key.Digit4,
            (int)Key.Q, (int)Key.E
        };
        private const string KeysPref = "zx.teclas", SkillsPref = "zx.habilidades";

        /// <summary>What each of the six skill keys does.</summary>
        public SkillBar Bar { get; } = new SkillBar();
        /// <summary>The six skill keys, then the life flask and the mana flask.</summary>
        private readonly KeyBind[] _keys = new KeyBind[SkillBar.Slots + 2];
        private readonly bool[] _slotHeld = new bool[SkillBar.Slots];
        public const int LifeFlaskSlot = SkillBar.Slots, ManaFlaskSlot = SkillBar.Slots + 1, KeyCount = SkillBar.Slots + 2;

        public KeyBind KeyOf(int slot) => _keys[slot];
        /// <summary>A skill key is down right now (lights its place on the HUD).</summary>
        public bool SlotHeld(int slot) => !GameplayBlocked && _slotHeld[slot];

        /// <summary>Gives a key to a skill or flask. A key already in use changes places with the old one.</summary>
        public void Rebind(int slot, KeyBind key)
        {
            for (var i = 0; i < KeyCount; i++)
                if (i != slot && _keys[i].Equals(key)) _keys[i] = _keys[slot];
            _keys[slot] = key;
            SaveLayout();
        }

        /// <summary>Keys that already mean something else and cannot be given to a skill.</summary>
        public static bool Reserved(KeyBind key)
        {
            if (key.IsMouse) return false;
            switch ((Key)key.Code)
            {
                case Key.W: case Key.A: case Key.S: case Key.D: case Key.V: case Key.C: case Key.X: case Key.H:
                case Key.M: case Key.Space: case Key.LeftShift: case Key.LeftCtrl: case Key.LeftAlt: case Key.Tab:
                case Key.Escape: case Key.F3: case Key.F8: case Key.F10: case Key.Backquote: case Key.Quote:
                case GuardKey: case InteractKey: case ThrowKey: case SkillsKey: case GearKey: case JournalKey:
                    return true;
                default: return false;
            }
        }

        public void ResetLayout()
        {
            for (var i = 0; i < KeyCount; i++) _keys[i] = new KeyBind(DefaultKeys[i]);
            Bar.Reset();
            SaveLayout();
        }

        public void SaveLayout()
        {
            if (!_persist) return;
            var codes = new string[KeyCount];
            for (var i = 0; i < KeyCount; i++) codes[i] = _keys[i].Code.ToString();
            PlayerPrefs.SetString(KeysPref, string.Join(",", codes));
            PlayerPrefs.SetString(SkillsPref, Bar.Save());
            PlayerPrefs.Save();
        }

        private bool _persist;

        private void Awake()
        {
            for (var i = 0; i < KeyCount; i++) _keys[i] = new KeyBind(DefaultKeys[i]);
            // Captures and tests always run on the default layout.
            _persist = !Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-zxshot") < 0;
            if (!_persist) return;
            Bar.Load(PlayerPrefs.GetString(SkillsPref, ""));
            var saved = PlayerPrefs.GetString(KeysPref, "").Split(',');
            if (saved.Length != KeyCount) return;
            var loaded = new KeyBind[KeyCount];
            for (var i = 0; i < KeyCount; i++)
            {
                if (!int.TryParse(saved[i], out var code) || !KeyBind.Valid(code) || Reserved(new KeyBind(code))) return;
                loaded[i] = new KeyBind(code);
                for (var j = 0; j < i; j++) if (loaded[j].Equals(loaded[i])) return;
            }
            Array.Copy(loaded, _keys, KeyCount);
        }

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool Sprint { get; private set; }
        public bool JumpPressed { get; private set; }
        /// <summary>Basic swing at once (West on a controller). With the mouse it is a tap of the aim button.</summary>
        public bool AttackPressed { get; private set; }
        public bool ThrowPressed { get; private set; }
        public bool InteractPressed { get; private set; }
        /// <summary>Cast the selected rune (controller only: the keyboard casts each rune from its own skill key).</summary>
        public bool RunePressed { get; private set; }
        /// <summary>Rune a skill key asked for this frame, or -1.</summary>
        public int RuneCastPressed { get; private set; } = -1;
        /// <summary>Controller: next (+1) or previous (-1) rune.</summary>
        public int RuneCycle { get; private set; }
        public bool LifeFlaskPressed { get; private set; }
        public bool ManaFlaskPressed { get; private set; }
        /// <summary>Opens or closes the skill screen; read even while a menu blocks the game.</summary>
        public bool SkillsPressed { get; private set; }
        /// <summary>Opens and closes the equipment screen, also while it is open.</summary>
        public bool GearPressed { get; private set; }
        /// <summary>J: what the villagers asked.</summary>
        public bool JournalPressed { get; private set; }
        /// <summary>Right button / right trigger held: bow aim (with a bow, after a short hold); in the air this also slows time.</summary>
        public bool BowAimHeld { get; private set; }
        /// <summary>Right button / right trigger pressed and released this frame: a tap is a sword attack.</summary>
        public bool AimPressed { get; private set; }
        public bool AimReleased { get; private set; }
        /// <summary>What a tap of the aim button does: the heavy attack on a controller, the basic swing on the mouse.</summary>
        public bool AimTapIsHeavy { get; private set; }
        /// <summary>The heavy attack's skill key: the heavy attack at once.</summary>
        public bool HeavyPressed { get; private set; }
        /// <summary>Looses the arrow while aiming: the heavy attack's key or the left mouse button, or West on a controller.</summary>
        public bool ShootPressed => AttackPressed || HeavyPressed || _loose;
        private bool _loose;
        /// <summary>Shield up (and target lock while held).</summary>
        public bool GuardHeld { get; private set; }
        /// <summary>The guard button went down this frame: the lock answers at once, before the shield.</summary>
        public bool LockPressed { get; private set; }
        /// <summary>The guard button came up; <see cref="LockTapped"/> tells a tap from a hold.</summary>
        public bool LockReleased { get; private set; }
        public bool LockTapped { get; private set; }
        /// <summary>A flick of the mouse or of the right stick to the left (-1) or to the right (+1).</summary>
        public int LockShift { get; private set; }
        public bool DodgePressed { get; private set; }
        /// <summary>Crouch toggle: left Ctrl, or the left stick pressed in.</summary>
        public bool CrouchPressed { get; private set; }
        /// <summary>Puts the sword back in its sheath (X; Back/View on a controller).</summary>
        public bool SheathePressed { get; private set; }
        public bool MenuPressed { get; private set; }
        /// <summary>Camera zoom: positive = closer, negative = farther (mouse wheel notches, or right stick click held).</summary>
        public float Zoom { get; private set; }

        /// <summary>Opens or closes the map; read even while a menu blocks the game.</summary>
        public bool MapPressed { get; private set; }

        /// <summary>While a menu is open, gameplay input is suppressed.</summary>
        public bool GameplayBlocked { get; set; }

        /// <summary>The player is writing in the developer console: letters open no menu.</summary>
        internal bool Typing { get; set; }

        /// <summary>The free camera is on: only moving, looking and the run button are read, plus <see cref="Lift"/>.</summary>
        public bool Flying { get; internal set; }
        /// <summary>Free camera up (+1, Space) or down (-1, Ctrl).</summary>
        internal float Lift { get; private set; }
        /// <summary>In the water: up (+1, the jump button held) or down (-1, the crouch button held).</summary>
        public float Rise { get; private set; }
        public static float ScriptedLift;

        public bool FocusHeld => BowAimHeld;

        /// <summary>Build checks (BuildCapture "-zxwalk"): a stick held by script instead of the devices.</summary>
        public static Vector2? ScriptedMove;
        public static bool ScriptedSprint, ScriptedJump;
        /// <summary>One-frame scripted heavy attack (consumed when read).</summary>
        public static bool ScriptedHeavyPress;
        /// <summary>One-frame scripted basic swing and sheathe press (consumed when read).</summary>
        public static bool ScriptedAttackPress, ScriptedSheathePress;
        /// <summary>One-frame scripted press of the use key (consumed when read).</summary>
        public static bool ScriptedInteractPress;
        /// <summary>One-frame scripted rune cast (consumed when read), or -1.</summary>
        public static int ScriptedRune = -1;
        /// <summary>Scripted camera look, added every frame while set.</summary>
        public static Vector2 ScriptedLook;

        private const float GuardTap = 0.22f;
        /// <summary>Seconds the guard button has been down, or -1.</summary>
        private float _guardHeld = -1f;
        // Mouse travel of the last instants (counts), and whether each device settled since its last flick.
        private float _sweep, _tilt, _calm;
        private bool _sweepReady = true, _stickReady = true;

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            var move = Vector2.zero;
            var look = Vector2.zero;
            var zoom = 0f;
            bool sprint = false, jump = false, attack = false, throwIt = false, interact = false, rune = false;
            bool bowAim = false, guardDown = false, dodge = false, menu = false, crouch = false;
            bool heavy = false, aimDown = false, aimUp = false, sheathe = false, loose = false;
            bool lifeFlask = false, manaFlask = false, middleTaken = false;
            int runeCast = -1, cycle = 0, shift = 0;

            for (var i = 0; i < SkillBar.Slots; i++)
            {
                var key = _keys[i];
                middleTaken |= key.Code == KeyBind.MouseMiddle;
                _slotHeld[i] = key.Held(kb, mouse);
                var skill = Bar[i];
                if (skill == null) continue;
                bool down = key.Pressed(kb, mouse);
                switch (skill.Kind)
                {
                    case SkillKind.Heavy:
                        heavy |= down;
                        break;
                    case SkillKind.Strike:
                        bowAim |= _slotHeld[i];
                        if (down)
                        {
                            aimDown = true;
                            AimTapIsHeavy = false;
                        }
                        aimUp |= key.Released(kb, mouse);
                        // While the bow is drawn with another key, the left button looses the arrow.
                        loose |= key.Code != KeyBind.MouseLeft && mouse != null && mouse.leftButton.wasPressedThisFrame;
                        break;
                    default:
                        if (down) runeCast = skill.Rune;
                        break;
                }
            }
            for (var i = SkillBar.Slots; i < KeyCount; i++) middleTaken |= _keys[i].Code == KeyBind.MouseMiddle;
            lifeFlask |= _keys[LifeFlaskSlot].Pressed(kb, mouse);
            manaFlask |= _keys[ManaFlaskSlot].Pressed(kb, mouse);

            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                sprint |= kb.leftShiftKey.isPressed;
                // Match a half-deflected stick even on diagonals.
                if (kb.vKey.isPressed && !sprint) move = move.normalized * 0.5f;
                jump |= kb.spaceKey.wasPressedThisFrame;
                throwIt |= kb[ThrowKey].wasPressedThisFrame;
                interact |= kb[InteractKey].wasPressedThisFrame;
                menu |= kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame;
                guardDown |= kb[GuardKey].isPressed || kb[GuardKey].wasPressedThisFrame;
                dodge |= kb.leftAltKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame;
                crouch |= kb.leftCtrlKey.wasPressedThisFrame;
                sheathe |= kb.xKey.wasPressedThisFrame;
            }

            if (mouse != null)
            {
                var travel = mouse.delta.ReadValue();
                look += travel * 0.1f;
                // A quick sweep to one side counts once; turning the view slowly never does.
                var fade = Mathf.Exp(-9f * PresentationDelta);
                _sweep = _sweep * fade + travel.x;
                _tilt = _tilt * fade + travel.y;
                // The next one has to wait for the hand to rest: on its way back it would undo the change.
                _calm = Mathf.Abs(travel.x) < 300f * PresentationDelta ? _calm + PresentationDelta : 0f;
                if (_calm > 0.05f) _sweepReady = true;
                if (_sweepReady && Mathf.Abs(_sweep) > 150f && Mathf.Abs(_sweep) > 1.3f * Mathf.Abs(_tilt))
                {
                    _sweepReady = false;
                    shift = _sweep > 0f ? 1 : -1;
                    _sweep = _tilt = 0f;
                }

                // One notch = 1. The Input System normalises the wheel to [-1, 1] by default (Scroll Delta Behavior
                // "Uniform Across All Platforms"); with the platform range instead, Windows reports 120 per notch.
                var wheel = mouse.scroll.ReadValue().y;
                zoom += Mathf.Abs(wheel) > 10f ? wheel / 120f : wheel;
                // The wheel button is a second guard, unless a skill or a flask took it.
                if (!middleTaken)
                {
                    guardDown |= mouse.middleButton.isPressed || mouse.middleButton.wasPressedThisFrame;
                }
            }

            if (pad != null)
            {
                move += pad.leftStick.ReadValue();
                var stick = pad.rightStick.ReadValue();
                var dt = PresentationDelta;
                // Right stick pressed in: vertical stick zooms instead of tilting the camera.
                if (pad.rightStickButton.isPressed)
                {
                    zoom += stick.y * dt * 4f;
                    stick.y = 0f;
                }
                else if (Mathf.Abs(stick.x) < 0.35f) _stickReady = true;
                else if (_stickReady && Mathf.Abs(stick.x) > 0.72f && Mathf.Abs(stick.x) > 1.3f * Mathf.Abs(stick.y))
                {
                    _stickReady = false;
                    shift = stick.x > 0f ? 1 : -1;
                }

                // A stick gives a rate, unlike the mouse which gives a delta.
                // Keep the original 60 Hz sensitivity at any render rate.
                look += stick * (180f * Mathf.Min(dt, 0.1f));
                sprint |= pad.buttonEast.isPressed;
                jump |= pad.buttonNorth.wasPressedThisFrame;
                interact |= pad.buttonSouth.wasPressedThisFrame;
                attack |= pad.buttonWest.wasPressedThisFrame;
                throwIt |= pad.rightShoulder.wasPressedThisFrame;
                bowAim |= pad.rightTrigger.isPressed;
                if (pad.rightTrigger.wasPressedThisFrame)
                {
                    aimDown = true;
                    AimTapIsHeavy = true;
                }
                aimUp |= pad.rightTrigger.wasReleasedThisFrame;
                rune |= pad.leftTrigger.wasPressedThisFrame;
                guardDown |= pad.leftShoulder.isPressed || pad.leftShoulder.wasPressedThisFrame;
                menu |= pad.startButton.wasPressedThisFrame;
                crouch |= pad.leftStickButton.wasPressedThisFrame;
                sheathe |= pad.selectButton.wasPressedThisFrame;
                if (pad.dpad.right.wasPressedThisFrame) cycle = 1;
                if (pad.dpad.left.wasPressedThisFrame) cycle = -1;
                lifeFlask |= pad.dpad.up.wasPressedThisFrame;
                manaFlask |= pad.dpad.down.wasPressedThisFrame;
            }

            // Guard button: the press locks on at once, a tap keeps it or lets go of it, holding it raises the shield.
            var lockOn = guardDown && _guardHeld < 0f;
            if (lockOn) _guardHeld = 0f;
            else if (_guardHeld >= 0f) _guardHeld += PresentationDelta;
            var letGo = !guardDown && _guardHeld >= 0f;
            var tapped = letGo && _guardHeld < GuardTap;
            var guardHeld = guardDown && _guardHeld >= GuardTap;
            if (letGo) _guardHeld = -1f;

            MenuPressed = menu;
            MapPressed = kb != null && kb.mKey.wasPressedThisFrame;
            SkillsPressed = kb != null && kb[SkillsKey].wasPressedThisFrame;
            GearPressed = kb != null && kb[GearKey].wasPressedThisFrame;
            JournalPressed = kb != null && kb[JournalKey].wasPressedThisFrame;
            if (Typing) MenuPressed = MapPressed = SkillsPressed = GearPressed = JournalPressed = false;
            Lift = Rise = 0f;
            if (GameplayBlocked || Flying)
            {
                Move = Vector2.zero;
                Look = Vector2.zero;
                Zoom = 0f;
                Sprint = JumpPressed = AttackPressed = ThrowPressed = InteractPressed = RunePressed = false;
                // With a screen open the button is as good as let go of; still down when it closes, it counts as pressed again.
                LockReleased = letGo || _guardHeld >= 0f;
                LockTapped = false;
                _guardHeld = -1f;
                LockShift = 0;
                BowAimHeld = GuardHeld = LockPressed = DodgePressed = CrouchPressed = HeavyPressed = AimPressed = AimReleased = SheathePressed = false;
                LifeFlaskPressed = ManaFlaskPressed = _loose = false;
                RuneCastPressed = -1;
                RuneCycle = 0;
                if (GameplayBlocked) return;
                Move = Vector2.ClampMagnitude(ScriptedMove ?? move, 1f);
                Look = look + ScriptedLook;
                Sprint = sprint || ScriptedSprint;
                Lift = ScriptedLift;
                if (kb != null) Lift += (kb.spaceKey.isPressed ? 1f : 0f) - (kb.leftCtrlKey.isPressed ? 1f : 0f);
                if (pad != null) Lift += (pad.rightShoulder.isPressed ? 1f : 0f) - (pad.leftShoulder.isPressed ? 1f : 0f);
                Lift = Mathf.Clamp(Lift, -1f, 1f);
                return;
            }

            CrouchPressed = crouch;
            var rise = ScriptedLift;
            if (kb != null) rise += (kb.spaceKey.isPressed ? 1f : 0f) - (kb.leftCtrlKey.isPressed ? 1f : 0f);
            if (pad != null) rise += (pad.buttonNorth.isPressed ? 1f : 0f) - (pad.leftStickButton.isPressed ? 1f : 0f);
            Rise = Mathf.Clamp(rise, -1f, 1f);
            if (ScriptedMove.HasValue) move = ScriptedMove.Value;
            sprint |= ScriptedSprint;
            look += ScriptedLook;
            heavy |= ScriptedHeavyPress;
            ScriptedHeavyPress = false;
            attack |= ScriptedAttackPress;
            sheathe |= ScriptedSheathePress;
            ScriptedAttackPress = ScriptedSheathePress = false;

            Move = Vector2.ClampMagnitude(move, 1f);
            Look = look;
            Zoom = zoom;
            Sprint = sprint;
            JumpPressed = jump || ScriptedJump;
            ScriptedJump = false;
            AttackPressed = attack;
            ThrowPressed = throwIt;
            InteractPressed = interact || ScriptedInteractPress;
            ScriptedInteractPress = false;
            RunePressed = rune;
            RuneCastPressed = ScriptedRune >= 0 ? ScriptedRune : runeCast;
            ScriptedRune = -1;
            RuneCycle = cycle;
            LifeFlaskPressed = lifeFlask;
            ManaFlaskPressed = manaFlask;
            _loose = loose;
            BowAimHeld = bowAim;
            HeavyPressed = heavy;
            AimPressed = aimDown;
            AimReleased = aimUp;
            GuardHeld = guardHeld;
            LockPressed = lockOn;
            LockReleased = letGo;
            LockTapped = tapped;
            LockShift = shift;
            DodgePressed = dodge;
            SheathePressed = sheathe;
        }
    }
}
