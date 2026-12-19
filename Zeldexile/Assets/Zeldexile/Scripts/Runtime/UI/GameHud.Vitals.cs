using UnityEngine;
using UnityEngine.InputSystem;
using Zeldexile.Domain;
using Zeldexile.Player;
using Mark = Zeldexile.UI.HudInk.Mark;
using Piece = Zeldexile.UI.VitalsInk.Piece;

namespace Zeldexile.UI
{
    // The bar at the foot of the screen (life and mana orbs, flasks, the six skill keys) and the skill screen.
    public sealed partial class GameHud
    {
        private const float OrbSize = 118f, SlotSize = 50f, SlotPitch = 55f, FlaskWidth = 32f, FlaskHeight = 48f;
        private const float SlotsWidth = SlotPitch * (SkillBar.Slots - 1) + SlotSize;
        /// <summary>From the left edge of the life orb to the right edge of the mana orb.</summary>
        private const float BarWidth = SlotsWidth + 2f * (8f + FlaskWidth + 8f + OrbSize);
        /// <summary>Room the bar takes at the foot of the screen.</summary>
        private const float BarHeight = OrbSize + 16f;

        private static readonly Color Ruby = new Color32(232, 58, 68, 255);
        private static readonly Color Sapphire = new Color32(66, 134, 244, 255);
        private static readonly Color WardLight = new Color32(132, 238, 255, 255);

        private VitalsInk _vitals;
        private GUIStyle _orbValue, _orbNote, _capText, _note;
        private float _lifeGhost = 1f, _manaGhost = 1f;
        private float _lackUntil;
        private int _lackRune = -1;

        private int _lifeNow = -1, _lifeMax = -1, _manaNow = -1, _manaMax = -1, _wardNow = -1, _extraNow = -1;
        private string _lifeText, _manaText, _wardText, _extraText;
        private readonly int[] _capCode = new int[PlayerInputReader.KeyCount];
        private readonly string[] _capLabel = new string[PlayerInputReader.KeyCount];
        private readonly int[] _waitTenths = { -1, -1, -1, -1, -1, -1 };
        private readonly string[] _waitText = new string[SkillBar.Slots];
        private string[] _costText;

        // Skill screen.
        private int _pick, _listen = -1;
        private float _listenEnded = -1f;
        private string _bindNote;
        private string[] _skillLines;

        internal bool SkillsOpen => _screen == Screen.Skills;
        /// <summary>Build captures open the skill screen without a keyboard.</summary>
        internal void ShowSkills(bool open) => Open(open ? Screen.Skills : Screen.None);

        private void OnLackedMana(int rune)
        {
            _lackRune = rune;
            _lackUntil = Time.unscaledTime + 0.45f;
        }

        private void EnsureVitals()
        {
            if (_vitals != null) return;
            _vitals = new VitalsInk();
            _orbValue = Letter(18, true, TextAnchor.MiddleCenter);
            _orbNote = Letter(12, true, TextAnchor.MiddleCenter);
            _capText = Letter(11, true, TextAnchor.MiddleCenter);
            _note = Letter(13, false, TextAnchor.UpperLeft);
            _note.wordWrap = true;
            for (int i = 0; i < _capCode.Length; i++) _capCode[i] = int.MinValue;
        }

        private static void RuneLook(Element element, out Mark mark, out Color color)
        {
            mark = element == Element.Ice ? Mark.Ice : element == Element.Lightning ? Mark.Bolt
                : element == Element.Wind ? Mark.Wind : Mark.Fire;
            color = element == Element.Ice ? Blue : element == Element.Lightning ? Gold
                : element == Element.Wind ? Mint : new Color32(255, 157, 94, 255);
        }

        private void SkillIcon(SkillDefinition skill, Rect r, Color? tint = null)
        {
            if (skill == null) return;
            if (skill.Kind == SkillKind.Heavy) _vitals.Draw(Piece.Heavy, r, tint ?? Gold);
            else if (skill.Kind == SkillKind.Strike)
                _ink.Badge(Combat != null && Combat.Aiming ? Mark.Bow : Mark.Sword, r, tint ?? Paper);
            else
            {
                RuneLook(Character.Runes[skill.Rune].Base.Element, out var mark, out var color);
                _ink.Badge(mark, r, tint ?? color);
            }
        }

        /// <summary>The key of a skill or flask: a little mouse for the mouse buttons, a key cap for the rest.</summary>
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

        private void DrawVitalsBar()
        {
            float dt = PlayerInputReader.PresentationDelta;
            float bottom = _height - 10f, left = (_width - SlotsWidth) * 0.5f;
            var lifeOrb = new Rect(left - 16f - FlaskWidth - OrbSize, bottom - OrbSize, OrbSize, OrbSize);
            var manaOrb = new Rect(left + SlotsWidth + 16f + FlaskWidth, bottom - OrbSize, OrbSize, OrbSize);
            _ink.Panel(new Rect(lifeOrb.center.x, bottom - 90f, manaOrb.center.x - lifeOrb.center.x, 88f));

            // ---- Skill keys ----
            var runes = Character.Runes;
            for (int i = 0; i < SkillBar.Slots; i++)
            {
                var r = new Rect(left + i * SlotPitch, bottom - 82f, SlotSize, SlotSize);
                _vitals.Draw(Piece.Slot, r, Color.white);
                var skill = Input.Bar[i];
                var icon = new Rect(r.x + 9f, r.y + 9f, SlotSize - 18f, SlotSize - 18f);
                if (skill != null && skill.Rune < 0) SkillIcon(skill, icon);
                else if (skill != null && Caster != null && skill.Rune < runes.Count)
                {
                    float cost = skill.ManaCost;
                    bool poor = Character.Mana.Current < cost;
                    float wait = Caster.CooldownRemaining(skill.Rune);
                    SkillIcon(skill, icon, poor ? new Color(0.5f, 0.6f, 0.74f, 0.75f) : wait > 0f ? Fade(Paper, 0.45f) : (Color?)null);
                    if (wait > 0f)
                    {
                        float total = Mathf.Max(0.01f, Caster.StatsFor(skill.Rune).Cooldown);
                        Fill(new Rect(r.x + 6f, r.y + 6f, SlotSize - 12f, (SlotSize - 12f) * Mathf.Clamp01(wait / total)),
                            new Color(0.02f, 0.06f, 0.09f, 0.66f));
                        int tenths = Mathf.CeilToInt(wait * 10f);
                        if (_waitTenths[i] != tenths)
                        {
                            _waitTenths[i] = tenths;
                            _waitText[i] = (tenths / 10f).ToString("0.0");
                        }
                        StruckText(new Rect(r.x, r.y + 13f, SlotSize, 22f), _waitText[i], _action, Paper);
                    }
                    if (_costText == null || _costText.Length != runes.Count) _costText = new string[runes.Count];
                    _costText[skill.Rune] ??= cost.ToString("0");
                    Right(r.xMax - 7f, r.yMax - 20f, _costText[skill.Rune], _capText, poor ? Hot : Blue, 14f);
                    if (skill.Rune == _lackRune && Time.unscaledTime < _lackUntil)
                        _vitals.Draw(Piece.Glow, r, Fade(Sapphire, (_lackUntil - Time.unscaledTime) / 0.45f));
                    if (Gamepad.current != null && skill.Rune == Caster.Selected)
                        _ink.Badge(Mark.Diamond, new Rect(r.center.x - 5f, r.y - 8f, 10f, 10f), Gold);
                }
                if (Input.SlotHeld(i) && _screen == Screen.None) _vitals.Draw(Piece.Glow, r, Gold);
                KeyCap(i, r.center.x, bottom - 30f, 17f);
            }

            // ---- Flasks ----
            Flask(new Rect(left - 8f - FlaskWidth, bottom - 88f, FlaskWidth, FlaskHeight), Character.LifeFlask, Ruby,
                PlayerInputReader.LifeFlaskSlot, bottom);
            Flask(new Rect(left + SlotsWidth + 8f, bottom - 88f, FlaskWidth, FlaskHeight), Character.ManaFlask, Sapphire,
                PlayerInputReader.ManaFlaskSlot, bottom);

            // ---- Life ----
            var health = Character.Health;
            float life = health.Max > 0f ? Mathf.Clamp01(health.Current / health.Max) : 0f;
            _lifeGhost = Mathf.Max(life, Mathf.MoveTowards(_lifeGhost, life, dt * 0.45f));
            float danger = life <= 0.3f && !health.IsDead ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f) : 0f;
            var ward = health.Ward;
            float shield = ward.Max > 0f ? ward.Current / ward.Max : 0f;
            var wardTint = ward.Recharging
                ? Color.Lerp(WardLight, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f)) : WardLight;
            _vitals.DrawOrb(lifeOrb, Piece.Life, life, _lifeGhost, new Color32(255, 150, 128, 255), danger,
                shield, wardTint, health.Temporary > 0f ? Mathf.Clamp01(health.Temporary / health.Max) : 0f, Gold);

            int now = Mathf.CeilToInt(health.Current), max = Mathf.RoundToInt(health.Max);
            if (now != _lifeNow || max != _lifeMax)
            {
                _lifeNow = now;
                _lifeMax = max;
                _lifeText = now + " / " + max;
            }
            StruckText(new Rect(lifeOrb.x, lifeOrb.center.y - 14f, OrbSize, 24f), _lifeText, _orbValue, Paper);
            int extra = Mathf.CeilToInt(health.Temporary);
            if (extra > 0)
            {
                if (extra != _extraNow)
                {
                    _extraNow = extra;
                    _extraText = "+" + extra;
                }
                StruckText(new Rect(lifeOrb.x, lifeOrb.center.y - 32f, OrbSize, 16f), _extraText, _orbNote, Gold);
            }
            if (ward.Max > 0f)
            {
                int points = Mathf.CeilToInt(ward.Current);
                if (points != _wardNow)
                {
                    _wardNow = points;
                    _wardText = points.ToString();
                }
                float w = Measure(_wardText, _orbNote) + 15f;
                float x = lifeOrb.center.x - w * 0.5f, y = lifeOrb.center.y + 11f;
                _ink.Badge(Mark.Shield, new Rect(x, y + 2f, 12f, 12f), Dark);
                _ink.Badge(Mark.Shield, new Rect(x, y + 1f, 12f, 12f), WardLight);
                StruckText(new Rect(x + 14f, y, w - 14f, 16f), _wardText, _orbNote, WardLight);
            }

            // ---- Mana ----
            var mana = Character.Mana;
            float level = mana.Normalized;
            _manaGhost = Mathf.Max(level, Mathf.MoveTowards(_manaGhost, level, dt * 0.45f));
            float lack = Time.unscaledTime < _lackUntil ? (_lackUntil - Time.unscaledTime) / 0.45f : 0f;
            _vitals.DrawOrb(manaOrb, Piece.Mana, level, _manaGhost, new Color32(128, 196, 255, 255), lack,
                0f, Color.white, 0f, Color.white);
            now = Mathf.FloorToInt(mana.Current + 0.001f);
            max = Mathf.RoundToInt(mana.Max);
            if (now != _manaNow || max != _manaMax)
            {
                _manaNow = now;
                _manaMax = max;
                _manaText = now + " / " + max;
            }
            StruckText(new Rect(manaOrb.x, manaOrb.center.y - 14f, OrbSize, 24f), _manaText, _orbValue, Paper);
        }

        private static Color Fade(Color c, float alpha)
        {
            c.a *= Mathf.Clamp01(alpha);
            return c;
        }

        private void Flask(Rect r, FlaskModel flask, Color liquid, int slot, float bottom)
        {
            _vitals.DrawFlask(r, flask.Stored / FlaskModel.MaxCharges, liquid, flask.ActiveNormalized);
            for (int i = 0; i < FlaskModel.MaxCharges; i++)
            {
                var pip = new Rect(r.center.x - 13.5f + i * 10f, bottom - 39f, 7f, 7f);
                _ink.Badge(Mark.Diamond, new Rect(pip.x - 1f, pip.y - 1f, 9f, 9f), Dark);
                var hue = i < flask.Charges ? Color.Lerp(liquid, Paper, 0.25f) : (Color)new Color32(58, 78, 88, 255);
                _ink.Badge(Mark.Diamond, pip, hue);
                if (i < flask.Charges) Fill(new Rect(pip.x + 2f, pip.y + 2f, 3f, 3f), hue);
            }
            KeyCap(slot, r.center.x, bottom - 30f, 17f);
        }

        // ---------- Skill screen ----------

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

        private void DrawSkills()
        {
            const float w = 664f, h = 372f, listWidth = 332f, row = 41f;
            bool paint = Event.current.type == EventType.Repaint;
            // The click that chose a mouse button must not also press what is under the pointer.
            bool locked = _listen >= 0 || Time.unscaledTime < _listenEnded + 0.25f;
            var mouse = Event.current.mousePosition;
            var bar = Input.Bar;
            var all = SkillCatalog.All;
            if (_skillLines == null)
            {
                _skillLines = new string[all.Count];
                for (int i = 0; i < all.Count; i++)
                {
                    var s = all[i];
                    if (s.Rune < 0)
                    {
                        _skillLines[i] = s.Kind == SkillKind.Heavy ? "Sem custo  ·  golpe forte" : "Sem custo  ·  segure para mirar o arco";
                        continue;
                    }
                    var st = Caster != null ? Caster.StatsFor(s.Rune) : Character.Runes[s.Rune].Base;
                    _skillLines[i] = $"{st.ManaCost:0} de mana  ·  recarga {st.Cooldown:0.#} s  ·  dano {st.Damage:0}";
                }
            }

            GUI.BeginGroup(new Rect((_width - w) * 0.5f, Mathf.Max(8f, (_height - BarHeight - h) * 0.5f), w, h));
            try
            {
                mouse = Event.current.mousePosition;
                if (paint)
                {
                    _ink.Panel(new Rect(0, 0, w, h), true);
                    _ink.Badge(Mark.Seal, new Rect(22, 18, 46, 46), Color.white);
                    _ink.Badge(Mark.Bolt, new Rect(30, 26, 30, 30), Gold);
                    Text(new Rect(78, 19, w - 202, 16), "HABILIDADES", _caption, Gold);
                    Text(new Rect(78, 34, w - 202, 28), "Teclas e habilidades", _clock, Paper);
                }
                if (RestButton(new Rect(w - 118, 26, 94, 31), "Fechar   " + Key + "K" + End, !locked, style: _key))
                {
                    Open(Screen.None);
                    return;
                }
                if (paint) Rule(76f, w);

                // ---- Every skill, and the key it sits on ----
                for (int i = 0; i < all.Count; i++)
                {
                    var skill = all[i];
                    var line = new Rect(24f, 88f + i * row, listWidth, row - 3f);
                    int slot = bar.SlotOf(skill);
                    bool chosen = slot >= 0 && slot == _pick;
                    if (paint)
                    {
                        bool hover = !locked && line.Contains(mouse);
                        Fill(line, chosen ? new Color32(39, 99, 94, 196) : hover ? new Color32(31, 87, 89, 170) : new Color32(8, 26, 35, 150));
                        if (chosen) Fill(new Rect(line.x, line.y + 3f, 2f, line.height - 6f), Mint);
                        SkillIcon(skill, new Rect(line.x + 9f, line.y + 6f, 26f, 26f));
                        Text(new Rect(line.x + 46f, line.y + 1f, listWidth - 96f, 20f), skill.Name, _name, chosen ? Mint : Paper);
                        Text(new Rect(line.x + 46f, line.y + 18f, listWidth - 96f, 18f), _skillLines[i], _body, Muted);
                        if (slot < 0) Text(new Rect(line.xMax - 50f, line.y, 44f, line.height), "—", _key, Muted);
                    }
                    if (slot >= 0) KeyCap(slot, line.xMax - 28f, line.y + 9f, 20f);
                    if (Click(line, locked))
                    {
                        bar.Assign(_pick, skill);
                        Input.SaveLayout();
                    }
                }
                if (paint)
                    Text(new Rect(24f, 88f + all.Count * row, listWidth, 20f),
                        "Escolha uma tecla à direita e depois a habilidade.", _body, Muted);

                // ---- The six keys ----
                float x = 24f + listWidth + 20f, width = w - x - 24f;
                float pitch = (width - 40f) / (SkillBar.Slots - 1);
                if (paint) Text(new Rect(x, 86f, width, 18f), "TECLAS DE HABILIDADE", _caption, Gold);
                for (int i = 0; i < SkillBar.Slots; i++)
                {
                    var r = new Rect(x + i * pitch, 108f, 40f, 40f);
                    if (paint)
                    {
                        _vitals.Draw(Piece.Slot, r, Color.white);
                        SkillIcon(bar[i], new Rect(r.x + 7f, r.y + 7f, 26f, 26f));
                        if (i == _pick) _vitals.Draw(Piece.Glow, r, Gold);
                        else if (!locked && r.Contains(mouse)) _vitals.Draw(Piece.Glow, r, Fade(Paper, 0.6f));
                    }
                    if (Click(r, locked)) _pick = i;
                    var cap = KeyCap(i, r.center.x, 153f, 20f, _listen == i);
                    if (Click(new Rect(cap.x - 4f, cap.y - 2f, cap.width + 8f, cap.height + 4f), locked)) Listen(i);
                }

                // ---- The two flasks ----
                if (paint) Text(new Rect(x, 180f, width, 18f), "FRASCOS", _caption, Gold);
                for (int i = 0; i < 2; i++)
                {
                    int slot = PlayerInputReader.LifeFlaskSlot + i;
                    float fx = x + i * (width * 0.5f + 4f);
                    if (paint)
                    {
                        Fill(new Rect(fx, 199f, width * 0.5f - 4f, 38f), new Color32(8, 26, 35, 150));
                        _vitals.DrawFlask(new Rect(fx + 7f, 201f, 23f, 34.5f), 1f, i == 0 ? Ruby : Sapphire, 0f);
                        Text(new Rect(fx + 37f, 199f, 50f, 38f), i == 0 ? "Vida" : "Mana", _name, Paper);
                    }
                    var cap = KeyCap(slot, fx + width * 0.5f - 30f, 208f, 20f, _listen == slot);
                    if (Click(new Rect(cap.x - 4f, cap.y - 2f, cap.width + 8f, cap.height + 4f), locked)) Listen(slot);
                }

                // ---- What the chosen key does, or what the screen is waiting for ----
                if (paint)
                {
                    Fill(new Rect(x, 244f, width, 1f), new Color32(225, 190, 126, 110));
                    var skill = bar[_pick];
                    if (_listen >= 0)
                    {
                        Text(new Rect(x, 249f, width, 20f), "Nova tecla", _name, Gold);
                        Text(new Rect(x, 269f, width, 52f), _bindNote ?? "Aperte a tecla ou o botão do mouse. Esc cancela.",
                            _note, _bindNote != null ? Hot : Paper);
                    }
                    else if (skill != null)
                    {
                        Text(new Rect(x, 249f, width, 20f), skill.Name, _name, Gold);
                        Text(new Rect(x, 269f, width, 52f), skill.Description, _note, Paper);
                    }
                    else Text(new Rect(x, 249f, width, 40f), "Tecla vazia. Escolha uma habilidade na lista.", _note, Muted);
                }
                if (RestButton(new Rect(x, h - 48f, width, 30f), "Restaurar padrões", !locked))
                {
                    Input.ResetLayout();
                    _pick = 0;
                }
            }
            finally { GUI.EndGroup(); }
        }

        private void Listen(int slot)
        {
            _listen = slot;
            _bindNote = null;
            if (slot < SkillBar.Slots) _pick = slot;
        }
    }
}
