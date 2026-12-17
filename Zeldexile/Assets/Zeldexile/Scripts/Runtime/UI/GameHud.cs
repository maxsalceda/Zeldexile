using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Mark = Zeldexile.UI.HudInk.Mark;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.UI
{
    /// <summary>Live combat and exploration HUD, plus pouch, cooking and prayer screens.</summary>
    public sealed class GameHud : MonoBehaviour
    {
        public PlayerCharacter Character;
        public PlayerMotor Motor;
        public PlayerCaster Caster;
        public PlayerCombat Combat;
        public PlayerInteractor Interactor;
        public PlayerInputReader Input;
        public Camera ViewCamera;
        public PlayerClimate Climate;
        public PlayerTargeting Targeting;

        private enum Screen
        {
            None,
            Pouch,
            Cooking,
            Statue
        }

        private struct Popup
        {
            public Vector3 World;
            public string Text;
            public float Born;
        }

        private readonly List<Popup> _popups = new List<Popup>();
        private float _bannerUntil;
        private string _banner;

        private static readonly string[] Tabs = { "Armas", "Arcos", "Escudos", "Armaduras", "Materiais", "Comida", "Runas" };

        private Screen _screen;
        private int _tab;
        private Vector2 _scroll;
        private readonly List<MaterialDefinition> _pot = new List<MaterialDefinition>();
        private CookedDish _lastDish;
        private Texture2D _white;
        private GUIStyle _label;
        private GUIStyle _small;
        private GUIStyle _title;
        private GUIStyle _button;
        private bool _subscribed;

        private void Start()
        {
            _white = Texture2D.whiteTexture;
            Subscribe();
        }

        private void OnEnable()
        {
            ImpactResolver.Damaged += OnDamaged;
            Subscribe();
        }

        private void Subscribe()
        {
            if (_subscribed || Character == null) return;
            _subscribed = true;
            if (Motor != null) Motor.PerfectDodged += OnPerfectDodge;
            Character.Announced += Announce;
            CookingPot.Opened += OnPotOpened;
            GoddessStatue.Opened += OnStatueOpened;
        }

        private void OnDisable()
        {
            ImpactResolver.Damaged -= OnDamaged;
            if (!_subscribed) return;
            _subscribed = false;
            if (Motor != null) Motor.PerfectDodged -= OnPerfectDodge;
            if (Character != null) Character.Announced -= Announce;
            CookingPot.Opened -= OnPotOpened;
            GoddessStatue.Opened -= OnStatueOpened;
        }

        private void OnPotOpened(CookingPot _) => Open(Screen.Cooking);
        private void OnStatueOpened(GoddessStatue _) => Open(Screen.Statue);

        private void OnDamaged(Health target, float amount, ElementalImpact impact, bool special)
        {
            if (_hidden || (Character != null && target == Character.Health)) return;
            var color = ColorUtility.ToHtmlStringRGB(World.Palette.ForElement(impact.Element));
            var text = special ? $"<color=#ffd84a><b>{amount:0}!</b></color>" : $"<color=#{color}><b>{amount:0}</b></color>";
            _popups.Add(new Popup { World = target.transform.position + Vector3.up * 2f, Text = text, Born = Time.unscaledTime });
        }

        private void OnPerfectDodge() => Announce("ESQUIVA PERFEITA — Rajada!");

        private void Announce(string message)
        {
            _banner = message;
            _bannerUntil = Time.unscaledTime + 1.8f;
        }

        /// <summary>The hero kneels at the pot and at the statue while their screens are open.</summary>
        public bool Kneeling => _screen == Screen.Cooking || _screen == Screen.Statue;

        private void Open(Screen screen)
        {
            _screen = screen;
            _pot.Clear();
            _lastDish = null;
            Input.GameplayBlocked = screen != Screen.None;
        }

        private bool _hidden, _showHelp = true;
        private float _intro = 15f, _unfold = 1f;
        private bool HelpOpen => _showHelp && (_intro <= 0f ||
            ((Combat == null || !Combat.Aiming) && (Targeting == null || Targeting.Target == null)));

        private void Update()
        {
            if (Input == null) return;
            if (Input.MenuPressed)
            {
                Open(_screen == Screen.None ? Screen.Pouch : Screen.None);
                return;
            }
            // These are presentation preferences. Neither owns the cursor,
            // changes gameplay input nor disables the IMGUI menu component.
            if (_screen != Screen.None || Input.GameplayBlocked) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f10Key.wasPressedThisFrame)
            {
                _hidden = !_hidden;
                if (_hidden) _popups.Clear();
            }
            if (_hidden) return;
            float dt = PlayerInputReader.PresentationDelta;
            if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
            {
                _showHelp = !HelpOpen;
                _intro = 0f;
            }
            else if (_intro > 0f)
            {
                _intro -= dt;
                if (_intro <= 0f) _showHelp = false;
            }
            _unfold = Mathf.MoveTowards(_unfold, HelpOpen ? 1f : 0f, dt * 2.5f);
        }

        private void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true, wordWrap = true };
            _title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, richText = true };
            _button = new GUIStyle(GUI.skin.button) { richText = true, alignment = TextAnchor.MiddleLeft, fontSize = 13 };
        }

        // The pouch and the other GUILayout screens keep their own layout and styles.
        private HudInk _ink;
        private GUIStyle _body, _caption, _name, _clock, _prompt, _message, _key, _help;
        private float _scale, _width, _height, _panelBottom;
        private const float Margin = 18f;
        private static readonly Color Paper = new Color32(255, 249, 233, 255);
        private static readonly Color Gold = new Color32(255, 214, 137, 255);
        private static readonly Color Muted = new Color32(192, 216, 218, 255);
        private static readonly Color Mint = new Color32(123, 233, 194, 255);
        private static readonly Color Hot = new Color32(255, 144, 105, 255);
        private static readonly Color Blue = new Color32(148, 218, 255, 255);
        private static readonly Color Dark = new Color32(12, 28, 34, 235);
        private readonly GUIContent _content = new GUIContent();
        private static readonly string[] RuneKeys = { "RUNA  1", "RUNA  2", "RUNA  3", "RUNA  4" };
        private readonly string[] _gearStats = new string[3];
        private readonly int[] _gearValues = { -1, -1, -1 };
        private int _cooldown = -1, _minute = -1, _degrees = int.MinValue, _day = -1;
        private string _waiting, _time, _reading, _date;
        private int _effectSeconds = -1;
        private FoodEffect _effect;
        private int _effectLevel;
        private string _effectText;

        private void OnDestroy() => _ink?.Dispose();

        private static GUIStyle Letter(int size, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = align, padding = new RectOffset(0, 0, 0, 0),
                fontSize = size, richText = true, wordWrap = false, clipping = TextClipping.Clip,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal
            };
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            return style;
        }

        private void OnGUI()
        {
            if (Character == null || (_hidden && _screen == Screen.None)) return;
            EnsureStyles();
            if (!_hidden && Event.current.type == EventType.Repaint)
            {
                if (_ink == null)
                {
                    _ink = new HudInk();
                    _body = Letter(13);
                    _caption = Letter(11, true);
                    _name = Letter(14, true);
                    _clock = Letter(20, true);
                    _prompt = Letter(15, false, TextAnchor.MiddleCenter);
                    _message = Letter(18, true, TextAnchor.MiddleCenter);
                    _key = Letter(13, false, TextAnchor.MiddleCenter);
                    _help = Letter(13, false, TextAnchor.MiddleCenter);
                }
                var w = UnityEngine.Screen.width;
                var h = UnityEngine.Screen.height;
                _scale = Mathf.Min(Mathf.Min(w / 948f, h / 536f), Mathf.Max(1f, Mathf.Min(w / 1580f, h / 910f)));
                _width = w / _scale;
                _height = h / _scale;
                var previous = GUI.matrix;
                try
                {
                    GUI.matrix = previous * Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
                    DrawFocusOverlay();
                    DrawEnemies();
                    DrawPopups();
                    DrawStaminaWheel();
                    DrawEquipment(DrawHearts());
                    DrawWorldPanel();
                    DrawBanner();
                    DrawLog();
                    if (_screen == Screen.None) DrawPromptsAndCrosshair();
                }
                finally { GUI.matrix = previous; }
            }
            switch (_screen)
            {
                case Screen.Pouch: DrawPouch(); break;
                case Screen.Cooking: DrawCooking(); break;
                case Screen.Statue: DrawStatue(); break;
            }
        }

        private float Measure(string value, GUIStyle style)
        {
            _content.text = value;
            return Mathf.Ceil(style.CalcSize(_content).x);
        }

        private void Text(Rect rect, string value, GUIStyle style, Color color)
        {
            var prior = GUI.color;
            GUI.color = color;
            _content.text = value;
            GUI.Label(rect, _content, style);
            GUI.color = prior;
        }

        private void Right(float right, float y, string value, GUIStyle style, Color color, float h = 18f)
        {
            float w = Measure(value, style) + 1f;
            Text(new Rect(right - w, y, w, h), value, style, color);
        }

        // Gem hearts preserve the original quarter-heart values including temporary life.
        private float DrawHearts()
        {
            var h = Character.Health;
            const int per = LifeModel.PointsPerHeart;
            var real = Mathf.CeilToInt(h.Max / per);
            int count = real + Mathf.CeilToInt(h.Temporary / per);
            float pitch = count > 10 ? 22f : 26f;
            for (int i = 0; i < count; i++)
            {
                bool extra = i >= real;
                float points = extra ? h.Temporary - (i - real) * per : h.Current - i * per;
                int quarters = Mathf.Clamp(Mathf.CeilToInt(points), 0, 4);
                var glyph = (Mark)(quarters + (extra && quarters > 0 ? 4 : 0));
                float size = pitch;
                if (i == 0 && h.Current <= per && h.Temporary <= 0f && !h.IsDead)
                    size += 2.5f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Time.unscaledTime * 5f)), 4);
                float lift = (size - pitch) * 0.5f;
                _ink.Badge(glyph, new Rect(Margin + (i % 10) * pitch - lift, 13 + (i / 10) * (pitch - 2f) - lift, size, size), Color.white);
            }
            return 21f + ((count + 9) / 10) * (pitch - 2f);
        }

        private const float RackWidth = 222f;
        private const float Row = 38f;
        private const float Inset = Margin + 48f;
        private const float Edge = Margin + RackWidth - 14f;

        private void Medallion(float y, Mark mark, Color color)
        {
            _ink.Badge(Mark.Seal, new Rect(Margin + 8f, y + 2f, 34f, 34f), Color.white);
            _ink.Badge(mark, new Rect(Margin + 13f, y + 7f, 24f, 24f), color);
        }

        private void DrawEquipment(float top)
        {
            var rune = Caster != null ? Caster.SelectedRune : null;
            var height = (rune != null ? 4f : 3f) * Row + 12f;
            _ink.Panel(new Rect(Margin, top, RackWidth, height), true);
            _panelBottom = top + height;
            float y = top + 5f;
            Fill(new Rect(Margin + 24f, y + 20, 2f, height - 52f), new Color32(213, 186, 122, 168));
            if (rune != null)
            {
                var element = rune.Base.Element;
                var badge = element == Element.Ice ? Mark.Ice : element == Element.Lightning
                    ? Mark.Bolt : element == Element.Wind ? Mark.Wind : Mark.Fire;
                var color = element == Element.Ice ? Blue : element == Element.Lightning ? Gold
                    : element == Element.Wind ? Mint : new Color32(255, 157, 94, 255);
                Medallion(y, badge, color);
                Text(new Rect(Inset, y, 92f, 16f), RuneKeys[Mathf.Clamp(Caster.Selected, 0, 3)], _caption, color);
                Text(new Rect(Inset, y + 13f, 120f, 21f), rune.Name, _name, Paper);
                int wait = Mathf.CeilToInt(Caster.CooldownRemaining(Caster.Selected) * 10f);
                if (wait != _cooldown)
                {
                    _cooldown = wait;
                    _waiting = wait > 0 ? $"{wait / 10f:0.0} s" : null;
                }
                if (wait > 0) Right(Edge, y + 5f, _waiting, _name, color, 23f);
                Fill(new Rect(Inset, y + 34f, Edge - Inset, 1f), new Color32(191, 177, 141, 88));
                y += Row;
            }

            Gear(y, 0, Mark.Sword, "ARMA", Character.Weapon, Character.Weapon?.Attack ?? 0);
            Gear(y + Row, 1, Mark.Bow, "ARCO", Character.Bow, Character.Arrows);
            Gear(y + 2f * Row, 2, Mark.Shield, "ESCUDO", Character.Shield, Character.Shield?.Guard ?? 0);
        }

        private readonly int[] _seconds = new int[3];
        private readonly string[] _recharge = new string[3];

        private void Gear(float y, int slot, Mark mark, string category, WeaponInstance item, int amount)
        {
            var tint = item == null ? Muted : item.IsResting ? Blue : item.BadlyDamaged ? Hot : Gold;
            Medallion(y, mark, tint);
            Text(new Rect(Inset, y, 75f, 16f), category, _caption, tint);
            if (_gearValues[slot] != amount)
            {
                _gearValues[slot] = amount;
                _gearStats[slot] = slot == 0 ? $"Ataque {amount}" : slot == 2 ? $"Guarda {amount}"
                    : amount == 1 ? "1 flecha" : $"{amount} flechas";
            }
            if (item != null || slot == 1)
                Right(Edge, y, _gearStats[slot], _body, slot == 1 && amount == 0 ? Hot : Muted, 16f);
            if (item == null)
            {
                var empty = slot == 0 ? "Mãos vazias" : slot == 1 ? "Sem arco" : "Sem escudo";
                Text(new Rect(Inset, y + 13f, 158f, 20f), empty, _body, Muted);
                return;
            }

            var name = new Rect(Inset, y + 13f, Edge - Inset, 20f);
            if (item.IsResting)
            {
                int seconds = Mathf.CeilToInt(item.RechargeRemaining);
                if (_seconds[slot] != seconds)
                {
                    _seconds[slot] = seconds;
                    _recharge[slot] = $"{seconds / 60}:{seconds % 60:00}";
                }
                Right(Edge, name.y, _recharge[slot], _body, Blue, name.height);
                name.width -= 40f;
            }
            var font = Measure(item.Name, _name) > name.width ? _body : _name;
            Text(name, item.Name, font, tint == Gold ? Paper : tint);
            Bar(new Rect(Inset, y + 33f, Edge - Inset, 4f), item.DurabilityNormalized,
                item.BadlyDamaged ? Hot : item.IsResting ? Blue : Mint);
        }

        private void DrawStaminaWheel()
        {
            var s = Character.Stamina;
            if ((s.IsFull && !s.Exhausted) || ViewCamera == null) return;
            var p = ViewCamera.WorldToScreenPoint(Character.transform.position + Vector3.up * 1.4f);
            if (p.z <= 0f) return;
            int wheels = Mathf.Max(1, Mathf.CeilToInt(s.Wheels + s.Temporary / StaminaModel.WheelUnits - 0.001f));
            float reach = 25f + (wheels - 1) * 10f;
            var center = new Vector2(p.x / _scale + reach + 45f, _height - p.y / _scale - 10f);
            var color = s.Exhausted ? Hot : Color.Lerp(Gold, Mint, s.Normalized);
            _ink.Badge(Mark.Leaf, new Rect(center.x - 10f, center.y - 9f, 20f, 20f), Dark);
            _ink.Badge(Mark.Leaf, new Rect(center.x - 10f, center.y - 10f, 20f, 20f), color);
            for (int wheel = 0; wheel < wheels; wheel++)
            {
                float r = 25f + wheel * 10f;
                var rect = new Rect(center.x - r, center.y - r, r * 2f, r * 2f);
                int Count(float amount) => Mathf.CeilToInt(
                    Mathf.Clamp01(amount / StaminaModel.WheelUnits - wheel) * HudInk.Steps);
                if (s.Temporary > 0f) _ink.Ring(rect, Count(s.Max + s.Temporary), Gold);
                _ink.Ring(rect, Count(s.Max), Dark);
                _ink.Ring(rect, Count(s.Current), color);
            }
        }

        // The forecast follows the weather table, even if a capture or debug
        // command has changed the current slot without advancing the game clock.
        private const float WorldWidth = 308f;
        private const float Footer = 72f;
        private float _worldTop;
        private void DrawWorldPanel()
        {
            _worldTop = _height - Footer - Margin;
            var sky = AtmosphereController.Current;
            if (sky == null) return;
            var clock = sky.Clock;
            int minute = (int)clock.Hour * 60 + (int)(clock.Hour % 1f * 60f);
            if (_minute != minute)
            {
                _minute = minute;
                _time = clock.Display;
            }
            if (_day != clock.Day)
            {
                _day = clock.Day;
                _date = $"Dia {_day + 1}";
            }

            bool blood = sky.IsBloodMoonNight;
            bool danger = Climate != null && Climate.InDanger;
            bool fire = Climate != null && Climate.NearFire;
            bool effect = Character.ActiveEffect != FoodEffect.None;
            if (blood || danger || fire) _worldTop -= 18f;
            if (effect) _worldTop -= 18f;
            float x = _width - Margin - WorldWidth, y = _worldTop;
            _ink.Panel(new Rect(x, y, WorldWidth, _height - y - Margin));
            var weather = sky.CurrentWeather;
            Mark mark = weather == WeatherKind.Cloudy ? Mark.Cloud : weather == WeatherKind.Rain ? Mark.Rain
                : weather == WeatherKind.Storm ? Mark.Storm : !clock.IsDay ? Mark.Moon : Mark.Sun;
            var hue = blood ? Hot : mark == Mark.Moon || mark == Mark.Rain ? Blue : Gold;
            _ink.Badge(mark, new Rect(x + 13f, y + 7f, 30f, 30f), hue);
            Text(new Rect(x + 50f, y + 7f, 83f, 28f), _time, _clock, Paper);
            Text(new Rect(x + 130f, y + 10f, 88f, 24f), _date, _name, Muted);
            if (Climate != null)
            {
                float c = Climate.Celsius;
                if (_degrees != Mathf.RoundToInt(c))
                {
                    _degrees = Mathf.RoundToInt(c);
                    _reading = $"{_degrees} °C";
                }
                Right(x + WorldWidth - 17f, y + 7f, _reading, _clock,
                    danger ? Climate.ColdLevel > 0 ? Blue : Hot : c > 30f ? Hot : Paper, 28f);
            }

            Fill(new Rect(x + 17f, y + 39f, WorldWidth - 34f, 1f), new Color32(220, 202, 162, 90));
            Text(new Rect(x + 11f, y + 43f, 85f, 21f), WeatherTable.DisplayName(weather), _key, Gold);
            Text(new Rect(x + 111f, y + 43f, 86f, 21f), WeatherTable.DisplayName(sky.Weather.Forecast(1)), _key, Paper);
            Text(new Rect(x + 211f, y + 43f, 86f, 21f), WeatherTable.DisplayName(sky.Weather.Forecast(2)), _key, Muted);
            Text(new Rect(x + 93f, y + 43f, 20f, 21f), "→", _key, Gold);
            Text(new Rect(x + 194f, y + 43f, 20f, 21f), "→", _key, Gold);
            y += 62f;
            if (blood || danger || fire)
            {
                if (blood) Text(new Rect(x + 17, y, 135, 18), "Lua de Sangue", _name, Hot);
                if (danger || fire)
                    Right(x + WorldWidth - 17f, y, danger ? Climate.ColdLevel > 0 ? "Congelando!" : "Calor demais!"
                        : "Perto do fogo", _name, danger ? Climate.ColdLevel > 0 ? Blue : Hot : Gold);
                y += 18f;
            }
            if (!effect) return;
            int seconds = Mathf.CeilToInt(Character.EffectRemaining);
            if (seconds != _effectSeconds || _effect != Character.ActiveEffect || _effectLevel != Character.ActiveEffectLevel)
            {
                _effect = Character.ActiveEffect;
                _effectLevel = Character.ActiveEffectLevel;
                _effectSeconds = seconds;
                _effectText = $"{Cooking.EffectName(_effect)} {_effectLevel}    {seconds / 60}:{seconds % 60:00}";
            }
            Text(new Rect(x + 12f, y, WorldWidth - 24f, 18f), _effectText, _key, Mint);
        }

        private void StruckText(Rect r, string value, GUIStyle style, Color color)
        {
            var shadow = new Rect(r.x + 1f, r.y + 1f, r.width, r.height);
            Text(shadow, value, style, Color.black);
            Text(r, value, style, color);
        }

        private void DrawPopups()
        {
            const float life = 0.9f;
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var age = Time.unscaledTime - _popups[i].Born;
                if (age > life)
                {
                    _popups.RemoveAt(i);
                    continue;
                }
                if (ViewCamera == null) continue;
                var p = ViewCamera.WorldToScreenPoint(_popups[i].World + Vector3.up * age * 1.2f);
                if (p.z < 0f) continue;
                var rect = new Rect(p.x / _scale - 80f, _height - p.y / _scale, 160, 24);
                StruckText(rect, _popups[i].Text, _message, Color.white);
            }
        }

        private void DrawBanner()
        {
            if (Time.unscaledTime > _bannerUntil || _banner == null) return;
            float w = Mathf.Min(_width - 2f * Margin, Measure(_banner, _message) + 60f);
            var rect = new Rect((_width - w) * 0.5f, _height * 0.20f, w, 40);
            _ink.Panel(rect);
            Text(rect, _banner, _message, Gold);
        }

        private void DrawFocusOverlay()
        {
            if (Motor == null || (!Motor.Focusing && !Character.CounterActive)) return;
            var tint = Motor.Focusing ? new Color(0.35f, 0.6f, 1f, 0.12f) : new Color(1f, 0.85f, 0.3f, 0.1f);
            const float edge = 60f;
            Fill(new Rect(0, 0, _width, edge), tint);
            Fill(new Rect(0, _height - edge, _width, edge), tint);
            Fill(new Rect(0, 0, edge, _height), tint);
            Fill(new Rect(_width - edge, 0, edge, _height), tint);
        }

        private float _logRight;
        private void DrawLog()
        {
            _logRight = Margin;
            if (Character.Log.Count == 0) return;
            const float lineHeight = 19f;
            float y = Mathf.Max(_panelBottom + 10f, _height - Margin - HelpHeight - 10f - Character.Log.Count * lineHeight);
            foreach (var line in Character.Log)
            {
                float width = Mathf.Min(430f, Measure(line, _body) + 5f);
                _logRight = Mathf.Max(_logRight, Margin + 25f + width);
                _ink.Badge(Mark.Diamond, new Rect(Margin + 3f, y + 6f, 8f, 8f), Gold);
                StruckText(new Rect(Margin + 17f, y, width, lineHeight), line, _body, Paper);
                y += lineHeight;
            }
        }

        private const string Key = "<color=#ffdc96><b>";
        private const string End = "</b></color>";
        private const string Movement = Key + "V + WASD" + End + " andar     " + Key + "Shift" + End + " correr     "
            + Key + "Ctrl" + End + " agachar     " + Key + "C" + End + " esquivar     " + Key + "Espaço" + End + " pular";
        private const string Fight = Key + "Clique" + End + " atacar     " + Key + "Direito" + End
            + " golpe forte / segure para mirar     " + Key + "Q" + End + " travar / segure para defender";
        private const string Tools = Key + "1–4" + End + " escolher   " + Key + "R" + End + " runa   " + Key + "F" + End
            + " lançar   " + Key + "X" + End + " guardar   " + Key + "E" + End + " usar   " + Key + "Tab" + End
            + " bolsa   " + Key + "Roda" + End + " zoom   " + Key + "F10" + End + " ocultar HUD";
        private const string Fold = Key + "H" + End + " recolher";
        private const string Hint = Key + "H" + End + "   Controles";
        private float HelpProgress => Mathf.SmoothStep(0f, 1f, _unfold);
        private float HelpHeight => Mathf.Lerp(34f, Footer, HelpProgress);
        private float _helpWidth;
        private string _interaction, _motion, _promptText;
        private float _promptWidth;

        private float HelpTextWidth() => Mathf.Max(Measure(Movement + "     " + Fold, _help),
            Mathf.Max(Measure(Fight, _help), Measure(Tools, _help)));

        private void DrawControls()
        {
            if (_helpWidth == 0f)
            {
                float longest = HelpTextWidth();
                if (longest > 540f)
                {
                    _help.fontSize = 12;
                    longest = HelpTextWidth();
                }
                _helpWidth = Mathf.Clamp(longest + 50f, 508f, 590f);
            }
            float t = HelpProgress;
            float w = Mathf.Lerp(122f, _helpWidth, t);
            var card = new Rect(Margin, _height - Margin - HelpHeight, w, HelpHeight);
            _ink.Panel(card);
            if (t < 0.33f)
            {
                Color c = Paper;
                c.a = 1f - t / 0.33f;
                Text(card, Hint, _key, c);
            }
            if (t <= 0.40f) return;
            var ink = Paper;
            ink.a = Mathf.InverseLerp(0.40f, 1f, t);
            // Trim the moving edge of the scroll without squeezing the letters.
            bool rolling = t < 1f;
            if (rolling) GUI.BeginGroup(new Rect(card.x + 14f, card.y + 5f, card.width - 28f, card.height - 10f));
            float left = rolling ? -14f : card.x;
            float top = rolling ? -5f : card.y;
            Text(new Rect(left, top + 6f, _helpWidth, 20f), Movement + "     " + Fold, _help, ink);
            Text(new Rect(left, top + 26f, _helpWidth, 20f), Fight, _help, ink);
            Text(new Rect(left, top + 46f, _helpWidth, 20f), Tools, _help, ink);
            if (rolling) GUI.EndGroup();
        }

        private void DrawPromptsAndCrosshair()
        {
            bool aim = Combat != null && Combat.Aiming;
            float size = aim ? 29f : 7f;
            _ink.Badge(aim ? Mark.Sight : Mark.Dot,
                new Rect((_width - size) * 0.5f, (_height - size) * 0.5f, size, size), Color.white);
            DrawControls();
            float top = _height - Footer - Margin;

            var interaction = Interactor != null && Interactor.Current != null ? Interactor.Current.Prompt : null;
            string action = null;
            if (Motor != null) switch (Motor.Current)
            {
                case PlayerMotor.State.Climbing: action = Key + "Espaço" + End + " pular      " + Key + "S" + End + " soltar"; break;
                case PlayerMotor.State.Airborne: action = Key + "Espaço" + End + " abrir planador"; break;
                case PlayerMotor.State.Gliding: action = Key + "Espaço" + End + " fechar planador"; break;
                case PlayerMotor.State.Swimming: action = Key + "Shift" + End + " impulso"; break;
                default:
                    if (Combat != null && Combat.Guarding) action = Key + "Espaço" + End + " defesa perfeita";
                    else if (Targeting != null && Targeting.Target != null)
                        action = Key + "Espaço" + End + " esquivar      " + Key + "Segure Q" + End + " escudo";
                    break;
            }
            if (string.IsNullOrEmpty(interaction) && action == null) return;
            if (_interaction != interaction || _motion != action)
            {
                _interaction = interaction;
                _motion = action;
                _promptText = string.IsNullOrEmpty(interaction) ? action
                    : Key + "E" + End + "  " + interaction + (action == null ? "" : "       " + action);
                _promptWidth = Measure(_promptText, _prompt) + 43f;
            }

            float x = Mathf.Max((_width - _promptWidth) * 0.5f, _logRight);
            float y = x + _promptWidth + 12f < _width - Margin - WorldWidth
                ? _height - Margin - HelpHeight - 47f : _worldTop - 47f;
            if (x + _promptWidth > _width - Margin)
            {
                x = (_width - _promptWidth) * 0.5f;
                y = Mathf.Min(y, top - 55f - Character.Log.Count * 19f);
            }
            var box = new Rect(x, y, _promptWidth, 36f);
            _ink.Panel(box);
            Text(box, _promptText, _prompt, Paper);
        }

        private void DrawEnemies()
        {
            if (ViewCamera == null) return;
            foreach (var e in EnemyBrain.Active)
            {
                if (e == null || e.Health.IsDead) continue;
                var p = ViewCamera.WorldToScreenPoint(e.transform.position + Vector3.up * 2.3f);
                if (p.z < 0f || p.z > 40f) continue;
                float x = p.x / _scale, y = _height - p.y / _scale;
                bool locked = Targeting != null && Targeting.Target == e;
                if (locked) y -= 21f;
                float width = locked ? 94f : 66f;
                var r = new Rect(x - width * 0.5f, y, width, 7f);
                if (locked)
                {
                    _ink.Badge(Mark.Diamond, new Rect(x - 9f, y - 41f, 18, 18), Dark);
                    _ink.Badge(Mark.Diamond, new Rect(x - 8f, y - 41f, 16, 16), Gold);
                    StruckText(new Rect(x - 104f, y + 8f, 208, 18), e.DisplayName, _key, Paper);
                }
                if (e.IsAware || locked) Bar(r, e.Health.Current / e.Health.Max, World.Palette.ForTier(e.Tier));
                float warning = locked ? x + 9f : x - 14f;
                if (e.IsWindingUp) StruckText(new Rect(warning, y - 47, 28, 28), "<size=24>!</size>", _message, Hot);
                else if (e.IsSleeping) StruckText(new Rect(warning, y - 45, 28, 24), "zz", _prompt, Blue);
                string status = e.Health.IsFrozen ? "congelado" : e.Health.IsBurning ? "queimando" : e.IsStunned ? "atordoado" : "";
                if (status.Length > 0) StruckText(new Rect(x - 57, y - 20, 114, 18), status, _key, Paper);
            }
        }

        // ---------- Pouch ----------

        private void DrawPouch()
        {
            var rect = new Rect(UnityEngine.Screen.width / 2f - 430, 60, 860, UnityEngine.Screen.height - 160);
            Fill(rect, new Color(0.06f, 0.07f, 0.09f, 0.95f));
            GUILayout.BeginArea(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, rect.height - 24));
            GUILayout.BeginHorizontal();
            _tab = GUILayout.Toolbar(_tab, Tabs, GUILayout.Height(30));
            if (GUILayout.Button("Fechar (Tab)", GUILayout.Width(110), GUILayout.Height(30))) Open(Screen.None);
            if (GUILayout.Button("Sair do jogo", GUILayout.Width(110), GUILayout.Height(30))) Application.Quit();
            GUILayout.EndHorizontal();
            GUILayout.Label($"<size=12><color=#ccc>Rupees {Character.Rupees} · Sementes Korok {Character.KorokSeeds} · Orbes {Character.SpiritOrbs} · Flechas {Character.Arrows} · Defesa {Character.Defense}</color></size>", _small);
            GUILayout.Space(6);
            _scroll = GUILayout.BeginScrollView(_scroll);
            switch (_tab)
            {
                case 0: DrawGearTab(GearKind.Weapon); break;
                case 1: DrawGearTab(GearKind.Bow); break;
                case 2: DrawGearTab(GearKind.Shield); break;
                case 3: DrawArmorTab(); break;
                case 4: DrawMaterialsTab(); break;
                case 5: DrawFoodTab(); break;
                default: DrawRunesTab(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawGearTab(GearKind kind)
        {
            var items = Character.Gear.Items(kind);
            var equipped = Character.SlotFor(kind);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{GearInventory.KindName(kind)}: {items.Count}/{Character.Gear.Slots(kind)} espaços", _title);
            var cost = Character.Gear.NextUpgradeCost(kind);
            if (cost > 0)
            {
                GUI.enabled = Character.KorokSeeds >= cost;
                if (GUILayout.Button($"+1 espaço por {cost} semente(s)", GUILayout.Width(220), GUILayout.Height(26))) Character.UpgradePouch(kind);
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);

            foreach (var w in items.ToList())
            {
                GUILayout.BeginHorizontal();
                var mark = w == equipped ? "<color=#8f8>▶</color> " : "   ";
                var state = w.IsResting ? " <color=#88c>(recarregando)</color>" : w.BadlyDamaged ? " <color=#f86>(muito gasta)</color>" : "";
                var mod = w.Modifier != WeaponModifier.None ? $" <color={(w.YellowModifier ? "#fd5" : "#9cf")}>{w.ModifierText}</color>" : "";
                var stat = kind == GearKind.Shield ? $"guarda {w.Guard}" : $"ataque {w.Attack}";
                GUILayout.Label($"{mark}<b>{w.Name}</b>  <size=12>{WeaponCatalog.ClassName(w.Class)} · {stat} · durabilidade {w.Durability:0}/{w.MaxDurability}{mod}{state}</size>", _small, GUILayout.Width(560));
                GUI.enabled = w != equipped && w.IsUsable;
                if (GUILayout.Button("Equipar", GUILayout.Width(80))) Character.Equip(w);
                GUI.enabled = !w.Definition.Anchor;
                if (GUILayout.Button("Largar", GUILayout.Width(80)))
                {
                    Character.RemoveWeapon(w, $"Largou {w.Name}.");
                    WeaponPickup.Spawn(w, Character.transform.position + Character.transform.forward * 1.2f);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            if (items.Count == 0) GUILayout.Label("Nada aqui. Armas vêm do mundo: inimigos, baús e o chão.", _small);
        }

        private void DrawArmorTab()
        {
            GUILayout.Label("Vestindo", _title);
            foreach (var slot in new[] { ArmorSlot.Head, ArmorSlot.Body, ArmorSlot.Legs })
            {
                var piece = Character.Worn(slot);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>{Armor.SlotName(slot)}:</b> " + (piece == null ? "<color=#999>nada</color>" : $"{piece.Name} {piece.Stars}  <size=12>defesa {piece.Defense} · {Describe(piece.Set)}</size>"), _small, GUILayout.Width(640));
                if (piece != null && GUILayout.Button("Tirar", GUILayout.Width(80))) Character.TakeOff(slot);
                GUILayout.EndHorizontal();
            }

            if (Armor.SetBonusActive(Character.Head, Character.Body, Character.Legs))
                GUILayout.Label($"<color=#8f8>Bônus do conjunto ativo: {StatBlock.Describe(Character.Head.Set.SetBonus.Stat, Character.Head.Set.SetBonus.Value)}</color>", _small);

            GUILayout.Space(10);
            GUILayout.Label($"Guarda-roupa ({Character.Wardrobe.Count})", _title);
            foreach (var piece in Character.Wardrobe.ToList())
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>{piece.Name}</b> {piece.Stars}  <size=12>{Armor.SlotName(piece.Slot)} · defesa {piece.Defense} · {Describe(piece.Set)}</size>", _small, GUILayout.Width(640));
                if (GUILayout.Button("Vestir", GUILayout.Width(80))) Character.Wear(piece);
                GUILayout.EndHorizontal();
            }

            if (Character.Wardrobe.Count == 0) GUILayout.Label("Armaduras vêm de vilas, provas e missões, nunca de drop aleatório.", _small);
            GUILayout.Space(8);
            GUILayout.Label($"<size=12><color=#aaa>Efeitos ativos: {ActiveStats()}</color></size>", _small);
        }

        private static string Describe(ArmorSetDefinition set)
        {
            var effect = set.Effect.Value == 0f ? "sem efeito" : StatBlock.Describe(set.Effect.Stat, set.Effect.Value);
            var bonus = set.HasSetBonus ? $"; conjunto: {StatBlock.Describe(set.SetBonus.Stat, set.SetBonus.Value)}" : "";
            return effect + bonus;
        }

        private string ActiveStats()
        {
            var parts = new List<string>();
            foreach (StatId id in System.Enum.GetValues(typeof(StatId)))
            {
                var v = Character.Stats.Get(id);
                if (v != 0f) parts.Add(StatBlock.Describe(id, v));
            }

            return parts.Count == 0 ? "nenhum" : string.Join(", ", parts);
        }

        private void DrawMaterialsTab()
        {
            foreach (MaterialCategory category in System.Enum.GetValues(typeof(MaterialCategory)))
            {
                var inCategory = Character.Materials.Where(p => p.Key.Category == category && p.Value > 0).ToList();
                if (inCategory.Count == 0) continue;
                GUILayout.Label(MaterialCatalog.CategoryName(category), _title);
                foreach (var pair in inCategory)
                {
                    var m = pair.Key;
                    var effect = m.Effect != FoodEffect.None ? $" · {Cooking.EffectName(m.Effect)} {m.Potency}" : "";
                    var heal = m.HealPoints > 0 ? $" · cura {m.HealPoints / 4f:0.##} cru" : "";
                    GUILayout.Label($"<b>{m.Name}</b> ×{pair.Value}  <size=12>venda {m.SellPrice}{heal}{effect}</size>", _small);
                }
            }

            if (Character.Materials.Count == 0) GUILayout.Label("Colha frutas, cogumelos e partes de monstro pelo mundo.", _small);
        }

        private void DrawFoodTab()
        {
            GUILayout.Label($"Comida ({Character.Food.Count})", _title);
            foreach (var dish in Character.Food.ToList())
            {
                GUILayout.BeginHorizontal();
                var crit = dish.Critical ? " <color=#fd5>★</color>" : "";
                GUILayout.Label($"<b>{dish.Name}</b>{crit}  <size=12>{dish.Describe()}</size>", _small, GUILayout.Width(640));
                if (GUILayout.Button("Comer", GUILayout.Width(80))) Character.Eat(dish);
                GUILayout.EndHorizontal();
            }

            if (Character.Food.Count == 0) GUILayout.Label("Cozinhe numa panela sobre o fogo. Não existe cura comprável.", _small);
        }

        private void DrawRunesTab()
        {
            GUILayout.Label("As quatro runas estão com você desde o início. Escolha com 1-4 e lance com R.", _small);
            GUILayout.Space(6);
            for (var i = 0; i < Character.Runes.Count; i++)
            {
                var rune = Character.Runes[i];
                var st = Caster != null ? Caster.StatsFor(i) : rune.Base;
                GUILayout.Label($"<b>{i + 1}. {rune.Name}</b> ({ElementalReactions.DisplayName(st.Element)}) — {rune.Description}", _label);
                GUILayout.Label($"   {st.Damage:0} de dano, área {st.Radius:0.#} m, recarga {st.Cooldown:0.#} s" + (st.Chains > 0 ? $", salta {st.Chains}×" : ""), _small);
            }
        }

        // ---------- Cooking ----------

        private void DrawCooking()
        {
            var rect = new Rect(UnityEngine.Screen.width / 2f - 430, 60, 860, UnityEngine.Screen.height - 160);
            Fill(rect, new Color(0.08f, 0.06f, 0.05f, 0.95f));
            GUILayout.BeginArea(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, rect.height - 24));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Panela", _title);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Fechar (Tab)", GUILayout.Width(110), GUILayout.Height(30))) Open(Screen.None);
            GUILayout.EndHorizontal();

            var atmosphere = AtmosphereController.Current;
            var bloodWindow = atmosphere != null && Cooking.InBloodMoonWindow(atmosphere.Clock.Hour, atmosphere.IsBloodMoonNight);
            GUILayout.Label($"Até {Cooking.MaxIngredients} ingredientes. Um efeito por prato; dois efeitos diferentes se anulam. Criaturinha + parte de monstro = elixir." +
                            (bloodWindow ? " <color=#f66><b>Lua de Sangue: sucesso crítico garantido.</b></color>" : ""), _small);
            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Na panela: " + (_pot.Count == 0 ? "<color=#999>vazia</color>" : string.Join(", ", _pot.Select(m => m.Name))), _label, GUILayout.Width(560));
            GUI.enabled = _pot.Count > 0;
            if (GUILayout.Button("Cozinhar", GUILayout.Width(100), GUILayout.Height(28)))
            {
                var critical = bloodWindow || Random.value < Cooking.CriticalChance;
                _lastDish = Character.Cook(_pot.ToList(), critical);
                _pot.Clear();
            }
            if (GUILayout.Button("Esvaziar", GUILayout.Width(90), GUILayout.Height(28))) _pot.Clear();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (_lastDish != null) GUILayout.Label($"<color=#fd9>Saiu: <b>{_lastDish.Name}</b> — {_lastDish.Describe()}{(_lastDish.Critical ? " (crítico!)" : "")}</color>", _small);
            GUILayout.Space(8);

            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var pair in Character.Materials.ToList())
            {
                var m = pair.Key;
                var inPot = _pot.Count(x => x == m);
                var left = pair.Value - inPot;
                if (left <= 0 && inPot == 0) continue;
                GUILayout.BeginHorizontal();
                var effect = m.Effect != FoodEffect.None ? $" · {Cooking.EffectName(m.Effect)} {m.Potency}" : "";
                var kind = m.Inedible ? " · <color=#f86>não é comida</color>" : m.IsCritter ? " · criaturinha" : m.IsMonsterPart ? " · parte de monstro" : "";
                GUILayout.Label($"<b>{m.Name}</b> ×{left}  <size=12>cura {m.HealPoints / 4f:0.##}{effect}{kind}</size>", _small, GUILayout.Width(560));
                GUI.enabled = left > 0 && _pot.Count < Cooking.MaxIngredients;
                if (GUILayout.Button("+", GUILayout.Width(36))) _pot.Add(m);
                GUI.enabled = inPot > 0;
                if (GUILayout.Button("−", GUILayout.Width(36))) _pot.Remove(m);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // ---------- Statue ----------

        private void DrawStatue()
        {
            var rect = new Rect(UnityEngine.Screen.width / 2f - 300, 120, 600, 220);
            Fill(rect, new Color(0.05f, 0.06f, 0.10f, 0.95f));
            GUILayout.BeginArea(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, rect.height - 24));
            GUILayout.Label("Estátua da Deusa", _title);
            GUILayout.Label($"Orbes Espirituais: <b>{Character.SpiritOrbs}</b>. Quatro orbes valem um coração ou um quinto de roda de stamina.", _small);
            GUILayout.Label($"Corações: {Character.Life.Containers}/{LifeModel.MaxHearts} · Rodas: {Character.Stamina.Wheels:0.##}/{StaminaModel.MaxWheels}", _small);
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            GUI.enabled = Character.CanPray && Character.Life.Containers < LifeModel.MaxHearts;
            if (GUILayout.Button("Coração (4 orbes)", GUILayout.Height(30))) Character.Pray(true);
            GUI.enabled = Character.CanPray && Character.Stamina.Vessels < StaminaModel.MaxVessels;
            if (GUILayout.Button("Stamina (4 orbes)", GUILayout.Height(30))) Character.Pray(false);
            GUI.enabled = true;
            if (GUILayout.Button("Fechar", GUILayout.Width(100), GUILayout.Height(30))) Open(Screen.None);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ---------- helpers ----------

        private void Bar(Rect r, float t, Color color)
        {
            Fill(r, Dark);
            float fill = (r.width - 2f) * Mathf.Clamp01(t);
            if (fill <= 0f) return;
            Fill(new Rect(r.x + 1f, r.y + 1f, fill, r.height - 2f), color);
            if (r.height >= 6f)
                Fill(new Rect(r.x + 1f, r.y + 1f, fill, 1f), Color.Lerp(color, Color.white, 0.46f));
            float side = r.height + 1f;
            _ink.Badge(Mark.Diamond, new Rect(r.x + 1f + fill - side * 0.5f, r.center.y - side * 0.5f, side, side),
                Color.Lerp(color, Paper, 0.44f));
        }

        private void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }
    }
}
