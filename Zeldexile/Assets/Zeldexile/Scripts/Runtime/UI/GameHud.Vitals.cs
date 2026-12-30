using UnityEngine;
using UnityEngine.InputSystem;
using Zeldexile.Domain;
using Zeldexile.Player;
using Mark = Zeldexile.UI.HudInk.Mark;
using Piece = Zeldexile.UI.VitalsInk.Piece;

namespace Zeldexile.UI
{
    // The screen of keys: the two blows and the two flasks.
    public sealed partial class GameHud
    {
        private VitalsInk _vitals;
        private GUIStyle _capText, _note;

        private readonly int[] _capCode = new int[KeyLayout.Count];
        private readonly string[] _capLabel = new string[KeyLayout.Count];
        // The place that waits for its new key, or -1.
        private int _listen = -1;
        private float _listenEnded = -1f;
        private string _bindNote;

        internal bool KeysOpen => _screen == Screen.Keys;
        /// <summary>Build captures open the screen of keys without a keyboard.</summary>
        internal void ShowKeys(bool open) => Open(open ? Screen.Keys : Screen.None);

        private void EnsureVitals()
        {
            var fine = HudInk.FineFor(UnityEngine.Screen.height);
            if (_vitals != null && _vitals.Fine == fine) return;
            _vitals?.Dispose();
            _vitals = new VitalsInk(fine);
            _capText = Letter(11, true, TextAnchor.MiddleCenter);
            _note = Letter(13, false, TextAnchor.UpperLeft);
            _note.wordWrap = true;
            for (int i = 0; i < _capCode.Length; i++) _capCode[i] = int.MinValue;
        }

        /// <summary>The key of a blow or flask: a little mouse for the mouse buttons, a key cap for the rest.</summary>
        private Rect KeyCap(int slot, float centre, float y, float height, bool listening = false)
        {
            var key = Input.KeyOf(slot);
            if (!listening && key.Code <= KeyBind.MouseLeft && key.Code >= KeyBind.MouseMiddle)
            {
                var mouse = new Rect(centre - height * 0.36f, y, height * 0.72f, height);
                if (Event.current.type == EventType.Repaint)
                    _vitals.Draw(key.Code == KeyBind.MouseLeft ? Piece.MouseLeft
                        : key.Code == KeyBind.MouseRight ? Piece.MouseRight : Piece.MouseMiddle, mouse, Color.white);
                return mouse;
            }
            if (_capCode[slot] != key.Code)
            {
                _capCode[slot] = key.Code;
                _capLabel[slot] = key.Label;
            }
            string label = listening ? "…" : _capLabel[slot];
            float w = Mathf.Max(height * 1.25f, Measure(label, _capText) + 10f);
            var cap = new Rect(centre - w * 0.5f, y, w, height);
            if (Event.current.type != EventType.Repaint) return cap;
            _vitals.Draw(Piece.Cap, cap, listening ? Gold : Color.white);
            Text(cap, label, _capText, listening ? Dark : Paper);
            return cap;
        }

        private static Color Fade(Color c, float alpha)
        {
            c.a *= Mathf.Clamp01(alpha);
            return c;
        }

        private void DrawFlask(Rect r, FlaskItem flask, float fill, float glow, float alpha = 1f) =>
            _vitals.DrawFlask(r, flask.Definition.Shape, fill, World.FlaskArt.Liquid(flask.Definition), glow, alpha);

        // ---------- choosing the keys ----------

        /// <summary>While a key is being chosen, every key press belongs to the choice. True when it took the frame.</summary>
        private bool TickBinding()
        {
            if (_listen < 0) return false;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                StopListening();
                return true;
            }
            int code = 0;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame) code = KeyBind.MouseLeft;
                else if (mouse.rightButton.wasPressedThisFrame) code = KeyBind.MouseRight;
                else if (mouse.middleButton.wasPressedThisFrame) code = KeyBind.MouseMiddle;
                else if (mouse.backButton.wasPressedThisFrame) code = KeyBind.MouseBack;
                else if (mouse.forwardButton.wasPressedThisFrame) code = KeyBind.MouseForward;
            }
            if (code == 0 && keyboard != null)
                foreach (var key in keyboard.allKeys)
                {
                    if (key == null || !key.wasPressedThisFrame) continue;
                    code = (int)key.keyCode;
                    break;
                }
            if (code == 0) return true;
            var bind = new KeyBind(code);
            if (!KeyBind.Valid(code) || PlayerInputReader.Reserved(bind))
            {
                _bindNote = "Essa tecla já tem outra função. Escolha outra.";
                return true;
            }
            Input.Rebind(_listen, bind);
            StopListening();
            return true;
        }

        private void StopListening()
        {
            _listen = -1;
            _bindNote = null;
            _listenEnded = Time.unscaledTime;
        }

        private bool Click(Rect r, bool locked) => GUI.Button(r, GUIContent.none, GUIStyle.none) && !locked;

        private static readonly (string name, string note)[] KeyRows =
        {
            ("Golpe pesado", "Fecha a sequência com um golpe que derruba a guarda."),
            ("Golpe", "Golpes rápidos em sequência. Com arco, segure para mirar."),
            ("Frasco esquerdo", null), ("Frasco direito", null)
        };

        private void DrawKeys()
        {
            const float w = 520f, h = 344f, row = 48f;
            bool paint = Event.current.type == EventType.Repaint;
            // The click that chose a mouse button must not also press what is under the pointer.
            bool locked = _listen >= 0 || Time.unscaledTime < _listenEnded + 0.25f;
            GUI.BeginGroup(new Rect((_width - w) * 0.5f, (_height - h) * 0.5f, w, h));
            try
            {
                var mouse = Event.current.mousePosition;
                if (paint)
                {
                    _ink.Panel(new Rect(0, 0, w, h), true);
                    _ink.Badge(Mark.Seal, new Rect(22, 18, 46, 46), Color.white);
                    _ink.Badge(Mark.Sword, new Rect(30, 26, 30, 30), Gold);
                    Text(new Rect(78, 19, w - 202, 16), "CONTROLES", _caption, Gold);
                    Text(new Rect(78, 34, w - 202, 28), "Teclas", _clock, Paper);
                }
                if (RestButton(new Rect(w - 118, 26, 94, 31), "Fechar   " + Key + "K" + End, !locked, style: _key))
                {
                    Open(Screen.None);
                    return;
                }
                if (paint) Rule(76f, w);

                for (int i = 0; i < KeyLayout.Count; i++)
                {
                    var line = new Rect(24f, 88f + i * row, w - 48f, row - 4f);
                    bool chosen = _listen == i;
                    if (paint)
                    {
                        bool hover = !locked && line.Contains(mouse);
                        Fill(line, chosen ? new Color32(39, 99, 94, 196) : hover ? new Color32(31, 87, 89, 170) : new Color32(8, 26, 35, 150));
                        if (chosen) Fill(new Rect(line.x, line.y + 3f, 2f, line.height - 6f), Mint);
                        var (name, note) = KeyRows[i];
                        if (i == KeyLayout.Heavy) _vitals.Draw(Piece.Heavy, new Rect(line.x + 9f, line.y + 9f, 26f, 26f), Gold);
                        else if (i == KeyLayout.Strike) _ink.Badge(Mark.Sword, new Rect(line.x + 9f, line.y + 9f, 26f, 26f), Paper);
                        else
                        {
                            var worn = Character.Belt(i - KeyLayout.LeftFlask);
                            var bottle = new Rect(line.x + 10f, line.y + 4f, 24f, 36f);
                            if (worn != null) DrawFlask(bottle, worn, 1f, 0f);
                            else _vitals.DrawEmptyFlask(bottle);
                            note = worn != null ? worn.Name : "Vazio";
                        }
                        Text(new Rect(line.x + 46f, line.y + 3f, line.width - 116f, 20f), name, _name, chosen ? Mint : Paper);
                        Text(new Rect(line.x + 46f, line.y + 21f, line.width - 116f, 18f), note, _body, Muted);
                    }
                    KeyCap(i, line.xMax - 36f, line.y + 12f, 20f, chosen);
                    if (Click(line, locked))
                    {
                        _listen = i;
                        _bindNote = null;
                    }
                }

                if (paint)
                    Text(new Rect(30f, h - 50f, w - 236f, 34f), _listen < 0 ? "Clique em uma linha para trocar a tecla."
                        : _bindNote ?? "Aperte a tecla ou o botão do mouse. Esc cancela.", _note, _bindNote != null ? Hot : _listen >= 0 ? Paper : Muted);
                if (RestButton(new Rect(w - 194f, h - 56f, 170f, 30f), "Restaurar padrões", !locked)) Input.ResetLayout();
            }
            finally { GUI.EndGroup(); }
        }
    }
}
