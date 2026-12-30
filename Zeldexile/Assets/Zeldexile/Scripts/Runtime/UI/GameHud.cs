using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Mark = Zeldexile.UI.HudInk.Mark;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.UI
{
    /// <summary>Live combat and exploration HUD, plus pouch, cooking and prayer screens.</summary>
    public sealed partial class GameHud : MonoBehaviour
    {
        public PlayerCharacter Character;
        public PlayerMotor Motor;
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
            Statue,
            Map,
            Keys,
            Gear,
            Talk,
            Journal,
            Night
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

        private static readonly string[] Tabs = { "Armas", "Arcos", "Escudos", "Armaduras", "Materiais", "Comida", "Vídeo" };

        private Screen _screen;
        private int _tab;
        private Vector2 _scroll;
        private Vector2 _ingredients;
        private readonly List<MaterialDefinition> _pot = new List<MaterialDefinition>();
        private readonly Dictionary<MaterialDefinition, (int left, string amount, string detail)> _labels = new();
        private static readonly string[] Portions = { "0", "1", "2", "3", "4", "5" };
        private CookedDish _lastDish;
        private string _recipe, _blessing;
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
            Character.Told += OnTold;
            CookingPot.Opened += OnPotOpened;
            GoddessStatue.Opened += OnStatueOpened;
        }

        private void OnDisable()
        {
            ImpactResolver.Damaged -= OnDamaged;
            if (_village != null) _village.Met -= OnMet;
            _village = null;
            if (!_subscribed) return;
            _subscribed = false;
            if (Motor != null) Motor.PerfectDodged -= OnPerfectDodge;
            if (Character != null)
            {
                Character.Announced -= Announce;
                Character.Told -= OnTold;
            }
            CookingPot.Opened -= OnPotOpened;
            GoddessStatue.Opened -= OnStatueOpened;
        }

        private void OnPotOpened(CookingPot _) => Open(Screen.Cooking);
        private void OnStatueOpened(GoddessStatue _) => Open(Screen.Statue);

        private void OnDamaged(Health target, float amount, ElementalImpact impact, bool special)
        {
            if (_hidden || Kneeling || (Character != null && target == Character.Health)) return;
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
        /// <summary>Null where there is no open world around (the trial island).</summary>
        internal WorldMap Map { get; private set; }
        internal bool MapOpen => _screen == Screen.Map;
        internal bool Praying => _screen == Screen.Statue;

        /// <summary>Captures: the bag, as with Tab.</summary>
        internal void ShowPouch(bool open) => Open(open ? Screen.Pouch : Screen.None);

        private void Open(Screen screen)
        {
            if (_screen == Screen.Talk && screen != Screen.Talk) _village?.Leave();
            _screen = screen;
            if (Motor != null) Motor.RestAt = Talking ? _talk.Place : Kneeling ? Interactor?.Current?.transform : null;
            _pot.Clear();
            _lastDish = null;
            _ingredients = Vector2.zero;
            _recipe = _blessing = null;
            _listen = -1;
            _bindNote = null;
            if (screen != Screen.Gear) _bowTab = false;
            LetGo();
            _gearPointed = -1;
            // Kneeling at a statue or at a cooking fire fills the flasks.
            if (Kneeling) Character.RefillFlasks();
            Input.GameplayBlocked = screen != Screen.None;
            if (_figure != null) _figure.Show(GearOpen);
        }

        /// <summary>The developer console takes the keyboard: whatever screen is open closes.</summary>
        internal void CloseScreen()
        {
            if (_screen != Screen.None) Open(Screen.None);
        }

        private bool _hidden, _showHelp = true;
        private float _intro = 15f, _unfold = 1f;
        private bool HelpOpen => _showHelp && (_intro <= 0f ||
            ((Combat == null || !Combat.Aiming) && (Targeting == null || Targeting.Target == null)));

        private void Update()
        {
            if (Input == null) return;
            // Ask for the painted sheets as soon as the region stands, so the first opening is immediate.
            if (KeysOpen && TickBinding()) return;
            if (TickTalk()) return;
            if (Input.KeysPressed && (KeysOpen || _screen == Screen.None && !Input.GameplayBlocked))
            {
                Open(KeysOpen ? Screen.None : Screen.Keys);
                return;
            }
            if (Input.GearPressed && (GearOpen || _screen == Screen.None && !Input.GameplayBlocked))
            {
                Open(GearOpen ? Screen.None : Screen.Gear);
                return;
            }
            var world = Gameplay.RegionWorld.Current;
            if (Map == null && world != null && world.Atlas != null && world.Atlas.Regions.Count > 0) Map = new WorldMap(world.Atlas);
            if (Input.MapPressed && Map != null && (MapOpen || _screen == Screen.None && !Input.GameplayBlocked))
            {
                Open(MapOpen ? Screen.None : Screen.Map);
                if (MapOpen) Map.Open(Character.transform.position);
                return;
            }
            if (MapOpen && !Input.MenuPressed) Map.Tick(Character.transform.position, PlayerInputReader.PresentationDelta);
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
            _button = Plated(new GUIStyle(GUI.skin.button) { richText = true, alignment = TextAnchor.MiddleLeft, fontSize = 13 });
            _pouchButton = Plated(new GUIStyle(GUI.skin.button) { name = "exzel" });
        }

        private GUIStyle _pouchButton;

        /// <summary>The pouch's buttons in the colours of the other screens: a thin gold line round a teal plate.</summary>
        private static GUIStyle Plated(GUIStyle style)
        {
            var calm = Tile(new Color32(120, 108, 78, 255), new Color32(19, 52, 62, 255));
            var hover = Tile(Paper, new Color32(31, 87, 89, 255));
            var chosen = Tile(Gold, new Color32(42, 98, 96, 255));
            style.border = new RectOffset(1, 1, 1, 1);
            style.normal.background = style.focused.background = calm;
            style.hover.background = style.active.background = style.onHover.background = style.onActive.background = hover;
            style.onNormal.background = style.onFocused.background = chosen;
            style.normal.textColor = style.focused.textColor = style.hover.textColor = style.active.textColor = Paper;
            style.onHover.textColor = style.onActive.textColor = Paper;
            style.onNormal.textColor = style.onFocused.textColor = Gold;
            return style;
        }

        private static Texture2D Tile(Color line, Color face)
        {
            var tile = new Texture2D(3, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            for (var i = 0; i < 9; i++) tile.SetPixel(i % 3, i / 3, i == 4 ? face : line);
            tile.Apply();
            return tile;
        }

        // The pouch keeps its own GUILayout styles.
        private HudInk _ink;
        private GUIStyle _body, _caption, _name, _clock, _prompt, _message, _key, _help, _wrap, _action;
        private float _scale, _width, _height;
        private const float Margin = 18f;
        private static readonly Color Paper = new Color32(255, 249, 233, 255);
        private static readonly Color Gold = new Color32(255, 214, 137, 255);
        private static readonly Color Muted = new Color32(192, 216, 218, 255);
        private static readonly Color Mint = new Color32(123, 233, 194, 255);
        private static readonly Color Hot = new Color32(255, 144, 105, 255);
        private static readonly Color Blue = new Color32(148, 218, 255, 255);
        private static readonly Color Dark = new Color32(12, 28, 34, 235);
        private readonly GUIContent _content = new GUIContent();
        private int _effectSeconds = -1;
        private FoodEffect _effect;
        private int _effectLevel;
        private string _effectText;

        private void OnDestroy()
        {
            _ink?.Dispose();
            _vitals?.Dispose();
            if (_ground != null) _ground.Release();
            _studio?.Dispose();
        }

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

        internal bool CaptureWithoutUI;
        private void OnGUI()
        {
            if (CaptureWithoutUI || Character == null || ((_hidden || Input != null && Input.Flying) && _screen == Screen.None && Veil <= 0f)) return;
            EnsureStyles();
            bool paint = Event.current.type == EventType.Repaint;
            if (Kneeling || KeysOpen || GearOpen || Talking || JournalOpen || ((!_hidden || MapOpen || Veil > 0f) && paint))
            {
                EnsureVitals();
                if (_ink != null && _ink.Fine != HudInk.FineFor(UnityEngine.Screen.height))
                {
                    _ink.Dispose();
                    _ink = null;
                }
                if (_ink == null)
                {
                    _ink = new HudInk(HudInk.FineFor(UnityEngine.Screen.height));
                    _body = Letter(13);
                    _caption = Letter(11, true);
                    _name = Letter(14, true);
                    _clock = Letter(20, true);
                    _prompt = Letter(15, false, TextAnchor.MiddleCenter);
                    _message = Letter(18, true, TextAnchor.MiddleCenter);
                    _key = Letter(13, false, TextAnchor.MiddleCenter);
                    _help = Letter(13, false, TextAnchor.MiddleCenter);
                    _wrap = Letter(13);
                    _wrap.wordWrap = true;
                    _action = Letter(14, true, TextAnchor.MiddleCenter);
                }
                var w = UnityEngine.Screen.width;
                var h = UnityEngine.Screen.height;
                if (MapOpen)
                {
                    Map.Draw(_ink, Character.transform, ViewCamera);
                    return;
                }
                if (Kneeling)
                {
                    DrawRest(w, h);
                    return;
                }
                _scale = Mathf.Min(Mathf.Min(w / 948f, h / 536f), Mathf.Max(1f, Mathf.Min(w / 1580f, h / 910f)));
                _width = w / _scale;
                _height = h / _scale;
                var previous = GUI.matrix;
                try
                {
                    GUI.matrix = previous * Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
                    if (paint && GearOpen)
                        // The game goes on in sight beside the plate, under one colour.
                        Fill(new Rect(0f, 0f, _width, _height), new Color(0.02f, 0.13f, 0.16f, 0.42f * _gearIn));
                    else if (paint && (KeysOpen || JournalOpen))
                        Fill(new Rect(0f, 0f, _width, _height), new Color(0.02f, 0.05f, 0.07f, 0.5f));
                    else if (paint && Talking)
                    {
                        DrawBanner();
                        DrawLog();
                    }
                    else if (paint && !_hidden)
                    {
                        DrawFocusOverlay();
                        DrawRequests();
                        DrawEnemies();
                        DrawBoss();
                        DrawPopups();
                        DrawBreath();
                        DrawSaved();
                        DrawBanner();
                        DrawReading();
                        DrawLog();
                        DrawGauge();
                        DrawCircles();
                        DrawStatus();
                        if (_screen == Screen.None) DrawPromptsAndCrosshair();
                    }
                    if (KeysOpen) DrawKeys();
                    if (GearOpen) DrawGear();
                    if (Talking) DrawTalk();
                    if (JournalOpen) DrawJournal();
                    DrawNight();
                }
                finally { GUI.matrix = previous; }
            }
            if (_screen == Screen.Pouch)
            {
                // Its letters grow with the screen like the rest of the HUD, or on a 4K monitor nobody could read them.
                float w = UnityEngine.Screen.width, h = UnityEngine.Screen.height, scale = Mathf.Max(1f, Mathf.Min(w / 1580f, h / 910f));
                var before = GUI.matrix;
                GUI.matrix = before * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                try { DrawPouch(w / scale, h / scale); }
                finally { GUI.matrix = before; }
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

        /// <summary>"Jogo salvo", quiet, in the upper right corner. It comes and goes once, slowly.</summary>
        private void DrawSaved()
        {
            var keeper = JourneyKeeper.Current;
            if (keeper == null) return;
            const float come = 0.6f, stay = 1.9f, go = 1.1f, width = 112f;
            var age = Time.unscaledTime - keeper.SavedAt;
            if (age < 0f || age > come + stay + go) return;
            var alpha = Mathf.SmoothStep(0f, 1f, age / come) * Mathf.SmoothStep(1f, 0f, (age - come - stay) / go);
            var box = new Rect(_width - Margin - width, Margin, width, 24f);
            _ink.Card(box, 0.82f * alpha);
            _ink.Badge(Mark.Diamond, new Rect(box.x + 10f, box.y + 6f, 9f, 12f), new Color(Mint.r, Mint.g, Mint.b, alpha));
            Text(new Rect(box.x + 18f, box.y, width - 22f, box.height), "Jogo salvo", _key, new Color(Paper.r, Paper.g, Paper.b, alpha));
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

        private void DrawLog()
        {
            if (Character.Log.Count == 0) return;
            const float lineHeight = 19f;
            float y = Mathf.Max(10f, _height - MapHeight - 8f - Character.Log.Count * lineHeight);
            foreach (var line in Character.Log)
            {
                float width = Mathf.Min(430f, Measure(line, _body) + 5f);
                _ink.Badge(Mark.Diamond, new Rect(Margin + 3f, y + 6f, 8f, 8f), Gold);
                StruckText(new Rect(Margin + 17f, y, width, lineHeight), line, _body, Paper);
                y += lineHeight;
            }
        }

        private const string Key = "<color=#ffdc96><b>";
        private const string End = "</b></color>";
        private const string Movement = Key + "WASD" + End + " caminhar     " + Key + "Shift" + End + " trotar / segure: correr     "
            + Key + "Ctrl" + End + " agachar     " + Key + "C" + End + " esquivar     " + Key + "Espaço" + End + " pular";
        private const string Fight = Key + "Esquerdo" + End + " golpe forte     " + Key + "Direito" + End
            + " golpe / segure para mirar     " + Key + "R" + End + " travar alvo / defender";
        private const string Tools = Key + "F" + End
            + " pegar / usar     " + Key + "G" + End + " lançar     " + Key + "X" + End + " guardar     " + Key + "F10" + End + " ocultar";
        private const string Screens = Key + "K" + End + " teclas     " + Key + "I" + End + " inventário     " + Key + "J" + End
            + " diário     " + Key + "Tab" + End + " bolsa     " + Key + "M" + End + " mapa";
        private const string SwimFaster = Key + "Shift" + End + " mais rápido / segure: ainda mais";
        private const string Fold = Key + "H" + End + " recolher";
        private const string Locked = Key + "Espaço" + End + " esquivar      " + Key + "Segure R" + End + " escudo      " + Key + "R" + End + " soltar";
        private const string OtherTarget = "      " + Key + "Mouse para o lado" + End + " trocar de alvo";
        private const string LockedAmongMany = Locked + OtherTarget;
        private const string LockedAiming = Key + "R" + End + " soltar";
        private const string LockedBare = Key + "Espaço" + End + " esquivar      " + LockedAiming, LockedBareAmongMany = LockedBare + OtherTarget;
        private const string Hint = Key + "H" + End + "   Controles";
        private float HelpProgress => Mathf.SmoothStep(0f, 1f, _unfold);
        private float HelpHeight => Mathf.Lerp(34f, 92f, HelpProgress);
        /// <summary>Captures: folds or opens the card of controls.</summary>
        internal void ShowControls(bool open)
        {
            _showHelp = open;
            _intro = 0f;
        }

        private float _helpWidth;
        // The controls fold away in the lower right corner; on a small screen the open card rises above the bars.
        private float HelpLift => _width - Margin - _helpWidth - 8f < GaugeRight ? HelpProgress * (BeltTop - Margin + 6f) : 0f;
        private float HelpTop => _height - Margin - HelpLift - HelpHeight;
        private float PromptTop => _height - 180f;
        private string _interaction, _motion, _promptText;
        private float _promptWidth;

        private float HelpTextWidth() => Mathf.Max(Measure(Movement, _help),
            Mathf.Max(Measure(Fight, _help), Mathf.Max(Measure(Tools, _help), Measure(Screens + "     " + Fold, _help))));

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
            var card = new Rect(_width - Margin - w, HelpTop, w, HelpHeight);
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
            Text(new Rect(left, top + 6f, _helpWidth, 20f), Movement, _help, ink);
            Text(new Rect(left, top + 26f, _helpWidth, 20f), Fight, _help, ink);
            Text(new Rect(left, top + 46f, _helpWidth, 20f), Tools, _help, ink);
            Text(new Rect(left, top + 66f, _helpWidth, 20f), Screens + "     " + Fold, _help, ink);
            if (rolling) GUI.EndGroup();
        }

        private void DrawPromptsAndCrosshair()
        {
            bool aim = Combat != null && Combat.Aiming;
            float size = aim ? 29f : 7f;
            _ink.Badge(aim ? Mark.Sight : Mark.Dot,
                new Rect((_width - size) * 0.5f, (_height - size) * 0.5f, size, size), Color.white);
            if (aim) DrawArrowsLeft();
            DrawControls();

            var interaction = Interactor != null ? Interactor.Prompt : null;
            string action = null;
            if (Motor != null) switch (Motor.Current)
            {
                case PlayerMotor.State.Climbing: action = Key + "Espaço" + End + " pular      " + Key + "S" + End + " soltar"; break;
                case PlayerMotor.State.Airborne when !Motor.Dodging && !Motor.Sliding: action = Key + "Espaço" + End + " abrir planador"; break;
                case PlayerMotor.State.Gliding: action = Key + "Espaço" + End + " fechar planador"; break;
                case PlayerMotor.State.Swimming:
                    action = Motor.Spent ? null : Motor.Diving
                        ? Key + "Espaço" + End + " subir      " + Key + "Ctrl" + End + " descer      " + SwimFaster
                        : Key + "Ctrl" + End + " mergulhar      " + SwimFaster;
                    break;
                default:
                    if (Combat != null && Combat.Guarding) action = Key + "Espaço" + End + " defesa perfeita";
                    else if (Targeting != null && Targeting.Target != null)
                        action = aim ? LockedAiming : Combat != null && !Combat.CanGuard
                            ? Targeting.HasOthers ? LockedBareAmongMany : LockedBare
                            : Targeting.HasOthers ? LockedAmongMany : Locked;
                    else if (Targeting != null && Targeting.Candidate != null && Targeting.Candidate.IsAware)
                        action = Key + "R" + End + " travar no inimigo";
                    break;
            }
            if (string.IsNullOrEmpty(interaction) && action == null) return;
            if (_interaction != interaction || _motion != action)
            {
                _interaction = interaction;
                _motion = action;
                _promptText = string.IsNullOrEmpty(interaction) ? action
                    : Key + "F" + End + "  " + interaction + (action == null ? "" : "       " + action);
                _promptWidth = Measure(_promptText, _prompt) + 43f;
            }

            // Under the hero; beside the map when both fit, above it and the log when they do not.
            float x = Mathf.Max((_width - _promptWidth) * 0.5f, _statusRight);
            float y = PromptTop;
            // The open card of controls stands in the way on a small screen.
            if (x + _promptWidth > _width - Margin || HelpLift > 0f)
            {
                x = (_width - _promptWidth) * 0.5f;
                y = Mathf.Min(_height - MapHeight - 52f - Character.Log.Count * 19f, HelpLift > 0f ? HelpTop - 44f : y);
            }
            var box = new Rect(x, y, _promptWidth, 36f);
            _ink.Panel(box);
            Text(box, _promptText, _prompt, Paper);
        }

        // 1 = the arrow marks the chest of the locked creature, whose head is at the edge of the frame.
        private float _markLow;

        private void DrawEnemies()
        {
            if (ViewCamera == null) return;
            if (Targeting == null || Targeting.Target == null) _markLow = 0f;
            foreach (var e in EnemyBrain.Active)
            {
                if (e == null || e.Health.IsDead || e.Mind != null && (Targeting == null || Targeting.Target != e) || e.IsBuried) continue;
                var p = ViewCamera.WorldToScreenPoint(e.BarPoint);
                bool locked = Targeting != null && Targeting.Target == e;
                if (p.z < 0f || !locked && p.z > 40f) continue;
                float x = p.x / _scale, y = _height - p.y / _scale;
                // The great creature has its name and its life across the top of the screen: here only the arrow.
                bool great = locked && e.Mind != null && _bossShown > 0.01f;
                if (locked)
                {
                    // Up close the head of a tall creature leaves the frame, or meets the bar at the top. Then the arrow marks
                    // the chest instead of covering the face.
                    float top = great ? 160f : 100f;
                    y -= 21f;
                    if (Targeting.Age < 0.05f) _markLow = y < top ? 1f : 0f;
                    _markLow = Mathf.MoveTowards(_markLow, y < top + (_markLow > 0f ? 24f : 0f) ? 1f : 0f, Time.unscaledDeltaTime * 3f);
                    if (_markLow > 0f)
                    {
                        var chest = ViewCamera.WorldToScreenPoint(PlayerTargeting.Chest(e));
                        float low = Mathf.SmoothStep(0f, 1f, _markLow);
                        x = Mathf.Lerp(x, chest.x / _scale, low);
                        y = Mathf.Lerp(y, _height - chest.y / _scale, low);
                    }

                    y = Mathf.Clamp(y, top, PromptTop - 80f);
                    x = Mathf.Clamp(x, 60f, _width - 60f);
                }
                float width = locked ? 94f : 66f;
                var r = new Rect(x - width * 0.5f, y, width, 7f);
                if (locked)
                {
                    // The arrow drops onto the creature as it is locked, then only breathes.
                    float fall = 1f - Mathf.Clamp01(Targeting.Age / 0.2f);
                    float bob = 1.2f * Mathf.Sin(Targeting.Age * 2.4f);
                    _ink.Badge(Mark.Lock, new Rect(x - 16f, y - 52f - 18f * fall * fall + bob, 32f, 32f), new Color(1f, 1f, 1f, 1f - fall));
                    if (!great) StruckText(new Rect(x - 104f, y + 8f, 208, 18), e.DisplayName, _key, Paper);
                }
                // Behind another creature its life and its sleep would be written on the face of the one in front. The
                // warning of a blow always shows.
                bool covered = !locked && Covered(e, p);
                if ((e.IsAware || locked) && !great && !covered) Bar(r, e.Health.Current / e.Health.Max, World.Palette.ForTier(e.Tier));
                float warning = locked ? x + 14f : x - 14f;
                if (e.IsWindingUp) StruckText(new Rect(warning, y - 47, 28, 28), "<size=24>!</size>", _message, Hot);
                else if (e.IsSleeping && !covered) StruckText(new Rect(warning, y - 45, 28, 24), "zz", _prompt, Blue);
                string status = e.Health.IsFrozen ? "congelado" : e.Health.IsBurning ? "queimando" : e.IsStunned ? "atordoado" : "";
                if (status.Length > 0) StruckText(new Rect(x - 57, y - 20, 114, 18), status, _key, Paper);
            }
        }

        // When each creature was last seen behind another: what is hidden waits a moment to come back, instead of blinking.
        private readonly Dictionary<EnemyBrain, float> _coveredAt = new Dictionary<EnemyBrain, float>();

        /// <summary>Whether another creature stands between the camera and the mark over the head of this one.</summary>
        private bool Covered(EnemyBrain e, Vector3 mark)
        {
            float at = Vector3.Distance(ViewCamera.transform.position, e.transform.position);
            foreach (var other in EnemyBrain.Active)
            {
                if (other == null || other == e || other.Health.IsDead || other.BarHeight < 2f) continue;
                if (Vector3.Distance(ViewCamera.transform.position, other.transform.position) > at - 0.4f) continue;
                Vector3 head = ViewCamera.WorldToScreenPoint(other.BarPoint), feet = ViewCamera.WorldToScreenPoint(other.transform.position);
                if (head.z <= 0f || feet.z <= 0f) continue;
                float tall = head.y - feet.y;
                if (mark.y < feet.y || mark.y > head.y + 40f * _scale || Mathf.Abs(mark.x - (head.x + feet.x) * 0.5f) > tall * 0.30f + 33f * _scale) continue;
                _coveredAt[e] = Time.time;
                return true;
            }

            return _coveredAt.TryGetValue(e, out float last) && Time.time - last < 0.35f;
        }

        // ---------- Pouch ----------

        private void DrawVideoTab()
        {
            foreach (var row in DisplaySettings.Rows)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(DisplaySettings.Name(row), _title, GUILayout.Width(130));
                if (GUILayout.Button("<", GUILayout.Width(34), GUILayout.Height(28))) DisplaySettings.Change(row, -1);
                GUILayout.Label(DisplaySettings.Value(row), _centred ??= new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter }, GUILayout.Width(230), GUILayout.Height(28));
                if (GUILayout.Button(">", GUILayout.Width(34), GUILayout.Height(28))) DisplaySettings.Change(row, 1);
                GUILayout.Space(14);
                GUILayout.Label("<color=#c0d8da>" + DisplaySettings.About(row) + "</color>", _besides ??= new GUIStyle(_small) { alignment = TextAnchor.MiddleLeft }, GUILayout.Height(28));
                GUILayout.EndHorizontal();
                GUILayout.Space(16);
            }
        }

        private GUIStyle _centred, _besides;

        /// <summary>Captures: opens the pouch on its last tab, the one of the screen.</summary>
        internal void ShowVideo()
        {
            _tab = Tabs.Length - 1;
            Open(Screen.Pouch);
        }

        private void DrawPouch(float wide, float high)
        {
            // Stop above the bars.
            var rect = new Rect(wide / 2f - 430, 60, 860,
                high - 72 - BeltTop);
            // Four rows need no more than this.
            if (_tab == Tabs.Length - 1) rect.height = Mathf.Min(rect.height, 336f);
            // Twice: one coat lets the bright valley through the small letters.
            _ink.Panel(rect, true);
            _ink.Panel(rect, true);
            var plain = GUI.skin.button;
            GUI.skin.button = _pouchButton;
            GUILayout.BeginArea(new Rect(rect.x + 26, rect.y + 22, rect.width - 52, rect.height - 44));
            GUILayout.BeginHorizontal();
            _tab = GUILayout.Toolbar(_tab, Tabs, GUILayout.Height(30));
            if (GUILayout.Button("Fechar (Tab)", GUILayout.Width(110), GUILayout.Height(30))) Open(Screen.None);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<size=12><color=#ccc>Solares {Character.Solares} · Guizos {Character.Guizos} · Orbes {Character.SpiritOrbs} · Flechas {Character.Arrows} · Defesa {Character.Defense}</color></size>", _small);
            GUILayout.FlexibleSpace();
            var keeper = JourneyKeeper.Keeping ? JourneyKeeper.Current : null;
            if (keeper != null && GUILayout.Button("Salvar", GUILayout.Width(110), GUILayout.Height(26))) keeper.WriteNow();
            // Closing the game writes the journey by itself.
            if (GUILayout.Button(keeper != null ? "Salvar e sair" : "Sair do jogo", GUILayout.Width(110), GUILayout.Height(26))) Application.Quit();
            GUILayout.EndHorizontal();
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
                default: DrawVideoTab(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.skin.button = plain;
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
                GUI.enabled = Character.Guizos >= cost;
                if (GUILayout.Button(cost == 1 ? "+1 espaço por 1 guizo" : $"+1 espaço por {cost} guizos", GUILayout.Width(220), GUILayout.Height(26))) Character.UpgradePouch(kind);
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);

            foreach (var w in items.ToList())
            {
                GUILayout.BeginHorizontal();
                var worn = w == equipped || w == Character.OffHand;
                var mark = worn ? "<color=#8f8>▶</color> " : "   ";
                var state = w.IsResting ? " <color=#88c>(recarregando)</color>" : w.BadlyDamaged ? " <color=#f86>(muito gasta)</color>" : "";
                var mod = w.Modifier != WeaponModifier.None ? $" <color={(w.YellowModifier ? "#fd5" : "#9cf")}>{w.ModifierText}</color>" : "";
                var stat = kind == GearKind.Shield ? $"guarda {w.Guard}" : $"ataque {w.Attack}";
                GUILayout.Label($"{mark}<b>{Tinted(w.Name, w.Rarity)}</b>  <size=12>{WeaponCatalog.ClassName(w.Class)} · {stat} · durabilidade {w.Durability:0}/{w.MaxDurability} · {Gives(w.Inherent, w.Traits)}{mod}{state}</size>", _small, GUILayout.Width(560));
                GUI.enabled = !worn && w.IsUsable;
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
            foreach (var slot in Armor.Slots)
            {
                var piece = Character.Worn(slot);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>{Armor.SlotName(slot)}:</b> " + (piece == null ? slot == ArmorSlot.Legs && Character.LegsTaken ? "<color=#999>fechado pelo macacão</color>" : "<color=#999>nada</color>" : $"{Tinted(piece.Name, piece.Rarity)} {piece.Stars}  <size=12>defesa {piece.Defense} · {Describe(piece)}</size>"), _small, GUILayout.Width(640));
                if (piece != null && GUILayout.Button("Tirar", GUILayout.Width(80))) Character.TakeOff(slot);
                GUILayout.EndHorizontal();
            }

            var set = Armor.ActiveSet(Character.Head, Character.Body, Character.Legs, Character.Hands, Character.Feet);
            if (set != null)
                GUILayout.Label($"<color=#8f8>Bônus do conjunto ativo: {StatBlock.Describe(set.SetBonus.Stat, set.SetBonus.Value)}</color>", _small);

            GUILayout.Space(10);
            GUILayout.Label($"Guarda-roupa ({Character.Wardrobe.Count})", _title);
            foreach (var piece in Character.Wardrobe.ToList())
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>{Tinted(piece.Name, piece.Rarity)}</b> {piece.Stars}  <size=12>{piece.KindName} · defesa {piece.Defense} · {Describe(piece)}</size>", _small, GUILayout.Width(640));
                if (GUILayout.Button("Vestir", GUILayout.Width(80))) Character.Wear(piece);
                GUILayout.EndHorizontal();
            }

            if (Character.Wardrobe.Count == 0) GUILayout.Label("Roupas vêm de vilas, provas e missões, e às vezes caem dos inimigos.", _small);
            GUILayout.Space(8);
            GUILayout.Label($"<size=12><color=#aaa>Efeitos ativos: {ActiveStats()}</color></size>", _small);
        }

        private static string Tinted(string name, ItemRarity rarity) => $"<color=#{ColorUtility.ToHtmlStringRGB(LootBeam.ColorOf(rarity))}>{name}</color>";

        /// <summary>What an item gives: the attribute of its type and the ones it rolled.</summary>
        private static string Gives(StatModifier inherent, ItemTraits traits)
        {
            var text = inherent.Value == 0f ? "" : StatBlock.Describe(inherent.Stat, inherent.Value);
            if (traits == null) return text;
            foreach (var modifier in traits.Rolled)
                text += (text.Length > 0 ? ", " : "") + StatBlock.Describe(modifier.Stat, modifier.Value);
            return text;
        }

        private static string Describe(ArmorPiece piece)
        {
            var set = piece.Set;
            var effect = Gives(piece.Inherent, piece.Traits);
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

        // ---------- Cooking and prayer ----------

        // Keep the centre of the camera clear. IMGUI needs the same transform
        // for input, the scroll view and the artwork, including at 960 x 540.
        private void DrawRest(float width, float height)
        {
            if (width <= 0f || height <= 0f) return;
            float scale = Mathf.Min(Mathf.Min(width / 960f, height / 540f),
                Mathf.Max(1f, Mathf.Min(width / 1360f, height / 765f)));
            float w = Mathf.Round(Mathf.Min(600f, width * 0.406f / scale));
            float h = Praying ? 350f : Mathf.Min(height / scale - 44f, 308f + 45f * Mathf.Clamp(Character.Materials.Count, 4, 9));
            float x = width / scale - w - Margin;
            float y = Mathf.Round((height / scale - h) * 0.5f);
            var previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.BeginGroup(new Rect(x, y, w, h));
            try
            {
                _ink.Panel(new Rect(0, 0, w, h), true);
                _ink.Badge(Mark.Seal, new Rect(22, 18, 46, 46), Color.white);
                _ink.Badge(Praying ? Mark.Sun : Mark.Fire, new Rect(30, 26, 30, 30), Praying ? Gold : Hot);
                Text(new Rect(78, 19, w - 202, 16), Praying ? "ORAÇÃO" : "COZINHA", _caption, Gold);
                Text(new Rect(78, 34, w - 202, 28), Praying ? "Estátua da Deusa" : "Panela de viagem", _clock, Paper);
                if (RestButton(new Rect(w - 118, 26, 94, 31), "Fechar   " + Key + "Tab" + End, true, style: _key))
                {
                    Open(Screen.None);
                    return;
                }
                Rule(76f, w);
                if (Praying) DrawStatue(w);
                else DrawCooking(w, h);
            }
            finally
            {
                GUI.EndGroup();
                GUI.matrix = previous;
            }
        }

        private void Rule(float y, float w)
        {
            Fill(new Rect(23, y, w - 46f, 1), new Color32(225, 190, 126, 125));
            _ink.Badge(Mark.Diamond, new Rect(w * 0.5f - 5, y - 4.5f, 10, 10), Gold);
        }

        private bool RestButton(Rect r, string label, bool available, bool primary = false, GUIStyle style = null)
        {
            bool before = GUI.enabled;
            GUI.enabled = before && available;
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
            GUI.enabled = before;
            if (Event.current.type != EventType.Repaint) return clicked;

            bool hover = available && r.Contains(Event.current.mousePosition);
            Color line = !available ? new Color32(91, 111, 115, 172) : hover ? Paper : Gold;
            Color face = !available ? new Color32(27, 45, 51, 219)
                : primary ? (hover ? Paper : Gold)
                : hover ? new Color32(31, 87, 89, 255) : new Color32(19, 52, 62, 243);
            Chamfer(r, 3f, line);
            Chamfer(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), 2.6f, face);
            Text(r, label, style ?? (label.Length == 1 ? _message : _action), available ? primary ? Dark : Paper : Muted);
            return clicked;
        }

        private void DrawCooking(float w, float h)
        {
            var sky = AtmosphereController.Current;
            bool blood = sky != null && Cooking.InBloodMoonWindow(sky.Clock.Hour, sky.IsBloodMoonNight);
            float inner = w - 48f;
            Text(new Rect(24, 86, inner - 120, 21), "INGREDIENTES", _caption, Gold);

            string note = _recipe ?? "Use até cinco ingredientes. Efeitos diferentes se anulam.\nElixires levam uma criaturinha e uma parte de monstro.";
            _content.text = note;
            float actions = h - 61;
            float tray = actions - 39f - Mathf.Max(64f, Mathf.Ceil(_wrap.CalcHeight(_content, inner)) + 2);
            DrawIngredients(new Rect(24, 111, inner, tray - 124));

            // A click on an ingredient may just have started the next dish.
            bool empty = _pot.Count == 0;
            bool served = empty && _lastDish != null;
            Rule(tray, w);
            Text(new Rect(24, tray + 10, inner - 86, 20),
                served ? _lastDish.Critical ? "SUCESSO CRÍTICO" : "PRATO PRONTO" :
                blood ? "LUA DE SANGUE   ·   CRÍTICO GARANTIDO" : "PREPARO", _caption, served ? Mint : blood ? Hot : Gold);
            if (!served)
            {
                for (var i = 0; i < Cooking.MaxIngredients; i++)
                {
                    var slot = new Rect(w - 24 - 17 * (Cooking.MaxIngredients - i), tray + 13, 14, 14);
                    bool used = i < _pot.Count;
                    _ink.Badge(Mark.Diamond, slot, used ? Gold : Muted);
                    _ink.Badge(Mark.Diamond, new Rect(slot.x + 2, slot.y + 2, 10, 10), used ? Gold : Dark);
                    if (used) Fill(new Rect(slot.x + 5, slot.y + 5, 4, 4), Paper);
                }
            }
            Text(new Rect(24, tray + 31, inner, actions - tray - 35), note, _wrap, served || !empty ? Paper : Muted);
            float half = (inner - 12f) * 0.5f;
            if (RestButton(new Rect(24, actions, half, 37), "Esvaziar", !empty))
            {
                _pot.Clear();
                _recipe = null;
            }
            if (RestButton(new Rect(36 + half, actions, half, 37), "Cozinhar", !empty, true))
            {
                // All ingredient rows have finished iterating the inventory.
                _lastDish = Character.Cook(_pot, blood || Random.value < Cooking.CriticalChance);
                _pot.Clear();
                _recipe = _lastDish == null ? null : $"<b>{_lastDish.Name}</b>\n{_lastDish.Describe()}";
            }
        }

        private void DrawIngredients(Rect view)
        {
            int count = Character.Materials.Count;
            if (count == 0)
            {
                Text(view, "Colha frutas, ervas ou cogumelos para cozinhar.", _key, Muted);
                return;
            }
            int fit = Mathf.Max(1, Mathf.FloorToInt(view.height / 44f));
            float stride = view.height / fit;
            float width = view.width - (count > fit ? 22 : 1);
            Right(view.x + width - 113, 86, "Na bolsa", _caption, Muted, 21);
            Right(view.x + width - 24, 86, "Na panela", _caption, Muted, 21);
            var area = new Rect(0f, 0f, width, count * stride);
            _ingredients = GUI.BeginScrollView(view, _ingredients, area);
            float y = 0f;
            foreach (var pair in Character.Materials)
            {
                var m = pair.Key;
                int selected = 0;
                foreach (var item in _pot) if (item == m) selected++;
                int left = pair.Value - selected;
                var row = new Rect(0f, y, width, stride - 2f);
                float top = y + (stride - 32f) * 0.5f;
                if (Event.current.type == EventType.Repaint && row.yMax >= _ingredients.y && y <= _ingredients.y + view.height)
                {
                    if (!_labels.TryGetValue(m, out var label) || label.left != left)
                    {
                        string kind = m.Inedible ? "Não comestível" : m.IsCritter ? "Criaturinha"
                            : m.IsMonsterPart ? "Parte de monstro" : m.IsFood ? $"Cura {m.HealPoints / 4f:0.##}" : "Parte de dragão";
                        string effect = m.Effect == FoodEffect.None ? "" : $"   ·   {Cooking.EffectName(m.Effect)} {m.Potency}";
                        _labels[m] = label = (left, $"×{left}", kind + effect);
                    }
                    Fill(row, selected > 0 ? new Color32(39, 99, 94, 184) : new Color32(8, 26, 35, 143));
                    if (selected > 0) Fill(new Rect(0, y + 3, 2, stride - 8), Mint);
                    float room = width - 128 - Measure(label.amount, _body);
                    Text(new Rect(9, top - 3, room, 20), m.Name, Measure(m.Name, _name) > room ? _body : _name, selected > 0 ? Mint : Paper);
                    Right(width - 113, top - 3, label.amount, _body, Muted, 20);
                    Text(new Rect(9, top + 15, width - 121, 18), label.detail, _body, m.Inedible ? Hot : Muted);
                    Text(new Rect(width - 70, top, 32, 31), Portions[selected], _action, selected > 0 ? Gold : Muted);
                }
                bool minus = RestButton(new Rect(width - 101f, top, 31, 31), "−", selected > 0);
                bool plus = RestButton(new Rect(width - 38f, top, 31, 31), "+", left > 0 && _pot.Count < Cooking.MaxIngredients);
                if (plus || minus)
                {
                    if (plus) _pot.Add(m);
                    else _pot.Remove(m);
                    _lastDish = null;
                    _recipe = _pot.Count == 0 ? null : string.Join("   ·   ", _pot.Select(item => item.Name));
                }
                y += stride;
            }
            GUI.EndScrollView();
        }

        private void DrawStatue(float w)
        {
            int orbs = Character.SpiritOrbs;
            const int cost = LifeModel.OrbsPerUpgrade;
            var life = Character.Life;
            var stamina = Character.Stamina;
            bool lifeFull = life.Containers >= LifeModel.MaxHearts;
            bool staminaFull = stamina.Vessels >= StaminaModel.MaxVessels;
            Text(new Rect(24, 91, w - 180, 24), orbs == 1 ? "1 orbe espiritual" : $"{orbs} orbes espirituais", _name, Paper);
            Text(new Rect(24, 114, w - 180, 19), $"Cada bênção custa {cost} orbes.", _body, Muted);
            for (int i = 0; i < cost; i++)
            {
                float x = w - 22f - (cost - i) * 31f;
                _ink.Badge(Mark.Seal, new Rect(x, 97, 28, 28), Color.white);
                _ink.Badge(Mark.Diamond, new Rect(x + 5, 102, 18, 18), i < orbs ? Mint : new Color32(61, 83, 98, 255));
            }

            bool Offering(float y, bool heart, bool full, string name, string progress)
            {
                Fill(new Rect(24, y, w - 48, 65), new Color32(9, 28, 37, 172));
                var icon = new Rect(34, y + 14, 37, 37);
                if (heart) _ink.Badge(Mark.Ruby4, icon, Color.white);
                else
                {
                    _ink.Ring(icon, HudInk.Steps, Mint);
                    _ink.Badge(Mark.Leaf, new Rect(43, y + 23, 19, 19), Mint);
                }
                Text(new Rect(82, y + 11, w - 221, 23), name, _name, Paper);
                Text(new Rect(82, y + 33, w - 221, 20), progress, _body, Muted);
                return RestButton(new Rect(w - 134, y + 15, 100, 35), full ? "Máximo" : "Oferecer",
                    Character.CanPray && !full, true);
            }

            if (Offering(147, true, lifeFull, "Mais vida máxima", $"{life.Max} de {LifeModel.MaxHearts * LifeModel.PointsPerHeart} pontos de vida") &&
                Character.Pray(true)) _blessing = "Sua vida máxima cresceu.";
            if (Offering(220, false, staminaFull, "1/5 de roda de fôlego", $"{stamina.Wheels:0.##} de {StaminaModel.MaxWheels} rodas") &&
                Character.Pray(false)) _blessing = "Seu fôlego aumentou.";
            string note = lifeFull && staminaFull ? "Você recebeu todas as bênçãos."
                : _blessing ?? (Character.CanPray ? "Escolha uma bênção." : "Conclua as provas para reunir mais orbes.");
            Text(new Rect(24, 297, w - 48, 30), note, _prompt, _blessing != null ? Mint : Gold);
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

        /// <summary>A plate with its corners cut: straight and clean at any size of screen.</summary>
        private void Chamfer(Rect r, float cut, Color c)
        {
            if (_corner == null)
            {
                const int side = 32;
                _corner = new Texture2D(side, side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (var y = 0; y < side; y++)
                    for (var x = 0; x < side; x++) _corner.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((side - 1 - x - y) / 4f + 0.5f)));
                _corner.Apply();
            }

            Fill(new Rect(r.x, r.y + cut, r.width, r.height - 2f * cut), c);
            Fill(new Rect(r.x + cut, r.y, r.width - 2f * cut, cut), c);
            Fill(new Rect(r.x + cut, r.yMax - cut, r.width - 2f * cut, cut), c);
            var old = GUI.color;
            GUI.color = c;
            // The texture is full at its lower left: each corner turns that side inwards.
            // Each one goes a little under the plate, so no seam shows between them.
            const float under = 0.6f;
            float s = cut + under, k = under / cut, one = 1f + k;
            GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, s, s), _corner, new Rect(1f, -k, -one, one));
            GUI.DrawTextureWithTexCoords(new Rect(r.xMax - s, r.y, s, s), _corner, new Rect(-k, -k, one, one));
            GUI.DrawTextureWithTexCoords(new Rect(r.x, r.yMax - s, s, s), _corner, new Rect(1f, 1f, -one, -one));
            GUI.DrawTextureWithTexCoords(new Rect(r.xMax - s, r.yMax - s, s, s), _corner, new Rect(-k, 1f, one, -one));
            GUI.color = old;
        }

        private Texture2D _corner;

        private void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }
    }
}
