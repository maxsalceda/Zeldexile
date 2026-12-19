using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Zeldexile.Player
{
    /// <summary>
    /// One keyboard key or mouse button a skill or a flask answers to. Stored as a number so it can be
    /// saved: a positive code is a <see cref="Key"/>, a negative one a mouse button.
    /// </summary>
    public readonly struct KeyBind : IEquatable<KeyBind>
    {
        public const int MouseLeft = -1, MouseRight = -2, MouseMiddle = -3, MouseBack = -4, MouseForward = -5;

        public readonly int Code;

        public KeyBind(int code) => Code = code;
        public static KeyBind Of(Key key) => new KeyBind((int)key);

        public bool IsMouse => Code < 0;
        public bool IsNone => Code == 0;
        public bool Equals(KeyBind other) => Code == other.Code;
        public override bool Equals(object obj) => obj is KeyBind other && Equals(other);
        public override int GetHashCode() => Code;

        public static bool Valid(int code) =>
            code >= MouseForward && code <= (int)Key.F12 && code != 0;

        private ButtonControl Control(Keyboard keyboard, Mouse mouse)
        {
            if (Code > 0) return keyboard != null && Code <= (int)Key.F12 ? keyboard[(Key)Code] : null;
            if (mouse == null) return null;
            switch (Code)
            {
                case MouseLeft: return mouse.leftButton;
                case MouseRight: return mouse.rightButton;
                case MouseMiddle: return mouse.middleButton;
                case MouseBack: return mouse.backButton;
                case MouseForward: return mouse.forwardButton;
                default: return null;
            }
        }

        public bool Held(Keyboard keyboard, Mouse mouse) => Control(keyboard, mouse)?.isPressed ?? false;
        public bool Pressed(Keyboard keyboard, Mouse mouse) => Control(keyboard, mouse)?.wasPressedThisFrame ?? false;
        public bool Released(Keyboard keyboard, Mouse mouse) => Control(keyboard, mouse)?.wasReleasedThisFrame ?? false;

        /// <summary>Short text for a key cap. The left, right and middle mouse buttons have their own drawing.</summary>
        public string Label
        {
            get
            {
                switch (Code)
                {
                    case 0: return "—";
                    case MouseLeft: return "BE";
                    case MouseRight: return "BD";
                    case MouseMiddle: return "BM";
                    case MouseBack: return "M4";
                    case MouseForward: return "M5";
                }
                var key = (Key)Code;
                switch (key)
                {
                    case Key.Space: return "Espaço";
                    case Key.LeftShift: case Key.RightShift: return "Shift";
                    case Key.LeftCtrl: case Key.RightCtrl: return "Ctrl";
                    case Key.LeftAlt: case Key.RightAlt: return "Alt";
                    case Key.Enter: return "Enter";
                    case Key.Backquote: return "'";
                    case Key.CapsLock: return "Caps";
                }
                var name = key.ToString();
                if (name.StartsWith("Digit", StringComparison.Ordinal)) return name.Substring(5);
                if (name.StartsWith("Numpad", StringComparison.Ordinal) && name.Length == 7) return "N" + name.Substring(6);
                return name.Length > 5 ? name.Substring(0, 5) : name;
            }
        }
    }
}
