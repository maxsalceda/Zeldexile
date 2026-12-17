using UnityEngine;
using UnityEngine.InputSystem;

namespace Zeldexile.Player
{
    /// <summary>
    /// Polls keyboard/mouse and gamepad. Kept in one place so the rest of the code never touches devices.
    /// Layout follows the reference game: jump, run, attack, throw, bow, rune, guard/lock and interact.
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour
    {
        // In a fixed-rate recording, wall-clock time includes the cost of
        // saving images. Use the recording clock for input, lens and HUD.
        internal static float PresentationDelta =>
            Time.captureFramerate > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool Sprint { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool AttackPressed { get; private set; }
        public bool ThrowPressed { get; private set; }
        public bool InteractPressed { get; private set; }
        /// <summary>Cast the selected rune.</summary>
        public bool RunePressed { get; private set; }
        /// <summary>Right button / right trigger held: bow aim (with a bow, after a short hold); in the air this also slows time.</summary>
        public bool BowAimHeld { get; private set; }
        /// <summary>Right button / right trigger pressed and released this frame: a tap is the heavy sword attack.</summary>
        public bool HeavyPressed { get; private set; }
        public bool HeavyReleased { get; private set; }
        /// <summary>Shield up (and target lock while held).</summary>
        public bool GuardHeld { get; private set; }
        public bool LockPressed { get; private set; }
        public bool DodgePressed { get; private set; }
        /// <summary>Crouch toggle: left Ctrl, or the left stick pressed in.</summary>
        public bool CrouchPressed { get; private set; }
        /// <summary>Puts the sword back in its sheath (X; Back/View on a controller).</summary>
        public bool SheathePressed { get; private set; }
        public bool MenuPressed { get; private set; }
        public int SkillSlotPressed { get; private set; } = -1;
        /// <summary>Camera zoom: positive = closer, negative = farther (mouse wheel notches, or right stick click held).</summary>
        public float Zoom { get; private set; }

        /// <summary>While a menu is open, gameplay input is suppressed.</summary>
        public bool GameplayBlocked { get; set; }

        public bool FocusHeld => BowAimHeld;

        /// <summary>Build checks (BuildCapture "-zxwalk"): a stick held by script instead of the devices.</summary>
        public static Vector2? ScriptedMove;
        public static bool ScriptedSprint, ScriptedJump;
        /// <summary>One-frame scripted right-button press and release (consumed when read).</summary>
        public static bool ScriptedHeavyPress, ScriptedHeavyRelease;
        /// <summary>One-frame scripted left-button press and sheathe press (consumed when read).</summary>
        public static bool ScriptedAttackPress, ScriptedSheathePress;
        /// <summary>Scripted camera look, added every frame while set.</summary>
        public static Vector2 ScriptedLook;

        private float _guardHeldSince = -1f;
        private bool _guardTapConsumed;

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            var move = Vector2.zero;
            var look = Vector2.zero;
            var zoom = 0f;
            bool sprint = false, jump = false, attack = false, throwIt = false, interact = false, rune = false;
            bool bowAim = false, guardDown = false, guardReleased = false, dodge = false, menu = false, crouch = false;
            bool heavyDown = false, heavyUp = false, sheathe = false;
            SkillSlotPressed = -1;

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
                throwIt |= kb.fKey.wasPressedThisFrame;
                interact |= kb.eKey.wasPressedThisFrame;
                rune |= kb.rKey.wasPressedThisFrame;
                menu |= kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame) SkillSlotPressed = 0;
                if (kb.digit2Key.wasPressedThisFrame) SkillSlotPressed = 1;
                if (kb.digit3Key.wasPressedThisFrame) SkillSlotPressed = 2;
                if (kb.digit4Key.wasPressedThisFrame) SkillSlotPressed = 3;
                guardDown |= kb.qKey.isPressed;
                guardReleased |= kb.qKey.wasReleasedThisFrame;
                dodge |= kb.leftAltKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame;
                crouch |= kb.leftCtrlKey.wasPressedThisFrame;
                sheathe |= kb.xKey.wasPressedThisFrame;
            }

            if (mouse != null)
            {
                look += mouse.delta.ReadValue() * 0.1f;
                // One notch = 1. The Input System normalises the wheel to [-1, 1] by default (Scroll Delta Behavior
                // "Uniform Across All Platforms"); with the platform range instead, Windows reports 120 per notch.
                var wheel = mouse.scroll.ReadValue().y;
                zoom += Mathf.Abs(wheel) > 10f ? wheel / 120f : wheel;
                attack |= mouse.leftButton.wasPressedThisFrame;
                bowAim |= mouse.rightButton.isPressed;
                heavyDown |= mouse.rightButton.wasPressedThisFrame;
                heavyUp |= mouse.rightButton.wasReleasedThisFrame;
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

                // A stick gives a rate, unlike the mouse which gives a delta.
                // Keep the original 60 Hz sensitivity at any render rate.
                look += stick * (180f * Mathf.Min(dt, 0.1f));
                sprint |= pad.buttonEast.isPressed;
                jump |= pad.buttonNorth.wasPressedThisFrame;
                interact |= pad.buttonSouth.wasPressedThisFrame;
                attack |= pad.buttonWest.wasPressedThisFrame;
                throwIt |= pad.rightShoulder.wasPressedThisFrame;
                bowAim |= pad.rightTrigger.isPressed;
                heavyDown |= pad.rightTrigger.wasPressedThisFrame;
                heavyUp |= pad.rightTrigger.wasReleasedThisFrame;
                rune |= pad.leftTrigger.wasPressedThisFrame;
                guardDown |= pad.leftShoulder.isPressed;
                guardReleased |= pad.leftShoulder.wasReleasedThisFrame;
                menu |= pad.startButton.wasPressedThisFrame;
                crouch |= pad.leftStickButton.wasPressedThisFrame;
                sheathe |= pad.selectButton.wasPressedThisFrame;
                if (pad.dpad.right.wasPressedThisFrame) SkillSlotPressed = 0;
                if (pad.dpad.up.wasPressedThisFrame) SkillSlotPressed = 1;
                if (pad.dpad.left.wasPressedThisFrame) SkillSlotPressed = 2;
                if (pad.dpad.down.wasPressedThisFrame) SkillSlotPressed = 3;
            }

            // Guard button: a quick tap toggles the lock, holding it raises the shield (and locks on).
            var lockOn = false;
            if (guardDown)
            {
                if (_guardHeldSince < 0f)
                {
                    _guardHeldSince = Time.unscaledTime;
                    _guardTapConsumed = false;
                }
            }

            if (guardReleased)
            {
                if (_guardHeldSince >= 0f && Time.unscaledTime - _guardHeldSince < 0.22f && !_guardTapConsumed) lockOn = true;
                _guardHeldSince = -1f;
            }

            var guardHeld = guardDown && _guardHeldSince >= 0f && Time.unscaledTime - _guardHeldSince >= 0.22f;

            MenuPressed = menu;
            if (GameplayBlocked)
            {
                Move = Vector2.zero;
                Look = Vector2.zero;
                Zoom = 0f;
                Sprint = JumpPressed = AttackPressed = ThrowPressed = InteractPressed = RunePressed = false;
                BowAimHeld = GuardHeld = LockPressed = DodgePressed = CrouchPressed = HeavyPressed = HeavyReleased = SheathePressed = false;
                SkillSlotPressed = -1;
                return;
            }

            CrouchPressed = crouch;
            if (ScriptedMove.HasValue) move = ScriptedMove.Value;
            sprint |= ScriptedSprint;
            look += ScriptedLook;
            heavyDown |= ScriptedHeavyPress;
            heavyUp |= ScriptedHeavyRelease;
            ScriptedHeavyPress = ScriptedHeavyRelease = false;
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
            InteractPressed = interact;
            RunePressed = rune;
            BowAimHeld = bowAim;
            HeavyPressed = heavyDown;
            HeavyReleased = heavyUp;
            GuardHeld = guardHeld;
            LockPressed = lockOn;
            DodgePressed = dodge;
            SheathePressed = sheathe;
        }
    }
}
