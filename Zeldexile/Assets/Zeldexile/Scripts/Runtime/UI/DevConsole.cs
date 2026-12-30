using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.UI
{
    /// <summary>
    /// Developer console on F8: a line to type commands in and their answers above it. The world keeps running.
    /// A new command is one more line in <see cref="Commands"/>. Created on its own at startup, in the editor and in builds.
    /// </summary>
    // After PlayerInputReader and GameHud: the key that closes the console is not also read by them.
    [DefaultExecutionOrder(900)]
    public sealed class DevConsole : MonoBehaviour
    {
        private sealed class Command
        {
            public string Name, Usage, Help;
            public string[] Aliases = Array.Empty<string>();
            /// <summary>Takes the text after the name, gives the answer.</summary>
            public Func<DevConsole, string, string> Run;
        }

        private static readonly Command[] Commands =
        {
            new Command { Name = "ajuda", Usage = "ajuda", Help = "lista os comandos", Aliases = new[] { "help", "?" }, Run = (c, _) => c.Help() },
            new Command { Name = "cds", Usage = "cds", Help = "coordenadas do herói (base do pé) e copia para a área de transferência", Aliases = new[] { "coords" }, Run = (c, _) => c.Where() },
            new Command { Name = "tp", Usage = "tp x,y,z,h", Help = "leva o herói até a coordenada; sem z, para na superfície; h é opcional", Aliases = new[] { "ir" }, Run = (c, a) => c.Travel(a) },
            new Command { Name = "nc", Usage = "nc", Help = "liga e desliga a câmera livre: o herói some e você voa pelo mapa", Aliases = new[] { "noclip" }, Run = (c, _) => c.Fly() },
            new Command { Name = "item", Usage = "item nome quantidade", Help = "põe o item na mochila, por exemplo: item macacao_arara_azul_anahi 1; sem quantidade, dá um. Os nomes estão em Docs/Itens-do-jogo.html; um pedaço do nome mostra os parecidos. Também: item comum|magico|raro|unico (sorteia), frascos (um de cada), materiais (os da melhoria), corticeira|jacaranda|arara (o traje inteiro) e cajado", Run = (c, a) => c.Item(a) },
            new Command { Name = "base", Usage = "base mulher|homem roupa", Help = "põe à sua frente um corpo base (sem rosto e sem cor), vestido com um conjunto se você disser qual, por exemplo: base homem vaqueiro; só base tira todos", Run = (c, a) => c.Stand(a) },
            new Command { Name = "salvar", Usage = "salvar", Help = "guarda a jornada agora e mostra onde fica o arquivo", Aliases = new[] { "save" }, Run = (c, _) => c.Save() },
            new Command { Name = "limpar", Usage = "limpar", Help = "apaga o histórico da tela", Aliases = new[] { "clear", "cls" }, Run = (c, _) => { c._lines.Clear(); return null; } },
        };

        private const string Field = "linha do console";
        private const int MaxLines = 200;
        private const string Gold = "#ffd689", Soft = "#c0d8da", Wrong = "#ff9069";

        private readonly List<string> _lines = new List<string>();
        private readonly List<string> _typed = new List<string>();
        private int _recall;
        private string _entry = "";
        private bool _toEnd, _caretToEnd;
        private Vector2 _scroll;
        private PlayerCharacter _player;
        private PlayerInputReader _input;
        private GUIStyle _line, _box, _hint;

        private static DevConsole _open;
        public static bool IsOpen => _open != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (FindAnyObjectByType<DevConsole>() != null) return;
            var go = new GameObject("Console dev");
            DontDestroyOnLoad(go);
            go.AddComponent<DevConsole>();
        }

        private void Update()
        {
            // The scene changed under the console.
            if (IsOpen && _input == null) _open = null;
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.f8Key.wasPressedThisFrame || IsOpen && keys.escapeKey.wasPressedThisFrame) Toggle();
        }

        private void OnDisable()
        {
            if (_open == this) Toggle();
        }

        /// <summary>Opens or closes the console. Without a hero in the scene (title) it stays closed.</summary>
        public void Toggle()
        {
            if (IsOpen)
            {
                _open = null;
                if (_input != null) _input.Typing = _input.GameplayBlocked = false;
                return;
            }

            if (_player == null) _player = FindAnyObjectByType<PlayerCharacter>();
            _input = _player != null ? _player.GetComponent<PlayerInputReader>() : null;
            if (_input == null) return;
            var menu = FindAnyObjectByType<DevMenu>();
            if (menu != null && menu.IsOpen) menu.Toggle();
            var hud = FindAnyObjectByType<GameHud>();
            if (hud != null) hud.CloseScreen();
            _open = this;
            _input.Typing = _input.GameplayBlocked = true;
            _recall = _typed.Count;
            _entry = "";
            if (_lines.Count == 0) Print($"<color={Soft}>Digite <b>ajuda</b> para ver os comandos.</color>");
            _toEnd = true;
        }

        /// <summary>Runs one typed line and gives its plain answer (null when there is none).</summary>
        public string Submit(string line)
        {
            line = (line ?? "").Trim();
            if (line.Length == 0) return null;
            if (_typed.Count == 0 || _typed[_typed.Count - 1] != line) _typed.Add(line);
            _recall = _typed.Count;
            Print($"<color={Gold}>> {Plain(line)}</color>");

            var words = line.TrimStart('/').Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            var name = words.Length > 0 ? words[0].ToLowerInvariant() : "";
            var command = Commands.FirstOrDefault(c => c.Name == name || c.Aliases.Contains(name));
            string answer;
            if (command == null) answer = Error($"Comando desconhecido: {Plain(name)}. Digite ajuda para ver a lista.");
            else
                try
                {
                    answer = command.Run(this, words.Length > 1 ? words[1].Trim() : "");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    answer = Error($"O comando {command.Name} falhou: {Plain(e.Message)}");
                }

            if (answer != null) Print(answer);
            return answer;
        }

        // Typed text never becomes rich text.
        private static string Plain(string text) => text.Replace("<", "‹").Replace(">", "›");
        private static string Error(string text) => $"<color={Wrong}>{text}</color>";

        private void Print(string text)
        {
            _lines.AddRange(text.Split('\n'));
            if (_lines.Count > MaxLines) _lines.RemoveRange(0, _lines.Count - MaxLines);
            _toEnd = true;
        }

        // ---------------------------------------------------------------- commands

        private string Help() => string.Join("\n", Commands.Select(c => $"<color={Gold}>{c.Usage}</color>  —  {c.Help}"))
            + $"\n<color={Soft}>x = leste (+) / oeste (-)   y = norte (+) / sul (-)   z = altitude   h = direção (0 norte, 90 oeste, 180 sul, 270 leste)"
            + "\nMarco zero: 0, 0, 100 no meio da Ponte Central. Decimais com ponto: 10.5, 15, 108, 35"
            + "\nCâmera livre: WASD voa para onde você olha, Espaço sobe, Ctrl desce, Shift acelera."
            + "\n↑ ↓ repetem comandos. Outros painéis: ' animações, F3 locomoção.</color>";

        private static string NoMap() => Error("Esta cena não faz parte do mapa: as coordenadas valem no mundo aberto.");

        /// <summary>Where the hero's soles are and where the hero faces.</summary>
        public Cds HeroCds()
        {
            var feet = _player.GetComponent<PlayerMotor>().Feet;
            return WorldCoords.FromEngine(feet.x, feet.y, feet.z, _player.transform.eulerAngles.y);
        }

        private string Save()
        {
            var keeper = JourneyKeeper.Current;
            if (keeper == null) return NoMap();
            if (!JourneyKeeper.Keeping) return Error("Esta sessão não guarda a jornada: abra o jogo pelo menu inicial.");
            var trouble = keeper.WriteNow();
            return trouble != null ? Error("Não consegui salvar: " + Plain(trouble)) : $"Jornada salva.   <color={Soft}>{Plain(JourneyFile.FilePath)}</color>";
        }

        /// <summary>Most of one thing in a single line: more would fill the bag, or the ground, by a slip of the finger.</summary>
        private const int MostGear = 20, MostCounted = 999;

        /// <summary>"item nome quantidade". The name may have spaces and accents; without a number it is one.</summary>
        private string Item(string what)
        {
            var typed = what.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            var count = 1;
            if (typed.Count > 1 && int.TryParse(typed[typed.Count - 1], out count)) typed.RemoveAt(typed.Count - 1);
            else count = 1;
            var name = ItemDirectory.Plain(string.Join(" ", typed));
            if (name.Length == 0) return Error("Use item nome quantidade — por exemplo: item espada 1");
            if (count < 1) return Error("A quantidade precisa ser 1 ou mais.");

            var entry = ItemDirectory.Find(name);
            if (entry == null) return Bundle(name, Mathf.Min(count, MostGear)) ?? Unknown(name);
            var most = entry.Kind == ItemKind.Gear ? MostGear : MostCounted;
            var note = count > most ? $"   <color={Soft}>(no máximo {most} por vez)</color>" : "";
            count = Mathf.Min(count, most);
            switch (entry.Kind)
            {
                case ItemKind.Goods: if (!_player.AddMaterial(entry.Goods, count)) return Error("A mochila está cheia."); break;
                case ItemKind.Arrows: _player.AddArrows(count); break;
                case ItemKind.Bells: _player.AddGuizos(count); break;
                default:
                    var left = 0;
                    for (var i = 0; i < count; i++) if (!Hand(entry.Make(), left)) left++;
                    note += OnGround(left, count);
                    break;
            }

            if (entry.Only != null && entry.Only != Heroes.Current)
                note += $"   <color={Soft}>(exclusivo {(entry.Only.Feminine ? "da" : "do")} {entry.Only.Name}: em {Heroes.Current.Name} aparece como a roupa comum)</color>";
            return $"<b>{entry.Name}</b> × {count}" + note;
        }

        /// <summary>Puts one thing in the bag. What has no room stays on the ground ahead, beside the others: false.</summary>
        private bool Hand(DroppedItem item, int beside)
        {
            if (item.Armor != null ? !_player.HasRoom() || !_player.GiveArmor(item.Armor) : item.Flask != null ? !_player.GiveFlask(item.Flask, silent: !_player.HasRoom())
                : !_player.GiveWeapon(item.Weapon, silent: _player.Gear.IsFull(item.Weapon.Kind) || !_player.HasRoom()))
            {
                if (item.Weapon == null)
                {
                    _player.LeaveAhead((object)item.Armor ?? item.Flask, 1, (beside % 5 - 2) * 0.6f);
                    return false;
                }

                var hero = _player.transform;
                World.WeaponPickup.Spawn(item.Weapon, hero.position + hero.forward * (1.2f + beside / 5 * 0.7f) + hero.right * ((beside % 5 + 1) / 2 * (beside % 2 == 0 ? 0.7f : -0.7f)));
                return false;
            }

            return true;
        }

        private static string OnGround(int left, int count) => left == 0 ? ""
            : $"   <color={Soft}>({(left == count ? "" : $"{count - left} na mochila; ")}{left} no chão à sua frente: não há mais espaço)</color>";

        private static string Unknown(string name)
        {
            var near = ItemDirectory.Near(name);
            return Error($"Não existe item \"{name}\".") + (near.Count == 0 ? $"   <color={Soft}>A lista está em Docs/Itens-do-jogo.html</color>"
                : $"   <color={Soft}>Parecidos: {string.Join(", ", near.Select(e => e.Drop))}</color>");
        }

        /// <summary>The words that give several things, or one at random. Null when it is none of them.</summary>
        private string Bundle(string what, int count)
        {
            if (what == "materiais")
            {
                if (!_player.AddMaterial(MaterialCatalog.Find(ItemCraft.Rust), 30 * count) | !_player.AddMaterial(MaterialCatalog.Find(ItemCraft.Amber), 12 * count))
                    return Error("A mochila está cheia.");
                return $"{30 * count} lascas de ferrugem lunar e {12 * count} âmbares na mochila.";
            }

            if (what == "frascos")
            {
                var laid = 0;
                for (var i = 0; i < count; i++)
                    foreach (var one in FlaskCatalog.All) if (!Hand(new DroppedItem { Flask = new FlaskItem(one) }, laid)) laid++;
                if (laid > 0) return "Frascos" + OnGround(laid, FlaskCatalog.All.Count * count);
                return $"{FlaskCatalog.All.Count * count} frascos na mochila, {(count == 1 ? "um" : count.ToString())} de cada tipo.";
            }

            var whole = what == ArmorCatalog.CoralTree.Id ? ArmorCatalog.CoralTree : what == ArmorCatalog.Jacaranda.Id ? ArmorCatalog.Jacaranda
                : what == "arara" || what == "arara_azul" || what == ArmorCatalog.BlueMacaw.Id ? ArmorCatalog.BlueMacaw : null;
            if (whole != null)
            {
                var pieces = ArmorCatalog.SlotsOf(whole).ToList();
                var laid = 0;
                for (var i = 0; i < count; i++)
                    foreach (var slot in pieces) if (!Hand(new DroppedItem { Armor = new ArmorPiece(whole, slot) }, laid)) laid++;
                if (laid > 0) return whole.Name + OnGround(laid, pieces.Count * count);
                return (pieces.Count == 5 ? "As cinco peças do <b>" : "As quatro peças do <b>") + whole.Name + "</b> na mochila" + (count == 1 ? "." : $", {count} de cada.");
            }

            if (what == "cajado") return Item(ItemDirectory.Plain(WeaponCatalog.MacawStaff.Name) + " " + count);

            var kind = Array.IndexOf(new[] { "comum", "magico", "raro", "unico" }, what);
            if (kind < 0) return null;
            var answers = new List<string>();
            var table = new ItemDropTable(new System.Random()) { Found = _player.UniquesFound };
            var left = 0;
            for (var i = 0; i < count; i++)
            {
                var item = table.Create(UnityEngine.Random.Range(0, 4), -1, (ItemRarity)kind);
                if (!Hand(item, left)) left++;
                answers.Add($"<b>{item.Name}</b>   <color={Soft}>({ItemTraits.RarityName(item.Rarity).ToLowerInvariant()})</color>"
                    + ((int)item.Rarity == kind ? "" : $"   <color={Soft}>(todos os únicos já apareceram nesta jornada)</color>"));
            }

            return string.Join("\n", answers) + OnGround(left, count);
        }

        private string Where()
        {
            if (RegionWorld.Current == null) return NoMap();
            var text = HeroCds().ToString();
            GUIUtility.systemCopyBuffer = text;
            return $"<b>{text}</b>   <color={Soft}>(x, y, z, h — copiado)</color>";
        }

        private string Travel(string where)
        {
            var world = RegionWorld.Current;
            if (world == null) return NoMap();
            if (!Cds.TryParse(where, out var cds)) return Error("Use tp x,y   tp x,y,z   ou   tp x,y,z,h — por exemplo: tp 10,15,108,35");
            if (!world.TryPlace(cds, out var feet)) return Error("Ainda não existe mapa nessa coordenada.");
            var note = "";
            var ground = world.GroundY(feet);
            if (feet.y < ground - 0.05f)
            {
                feet.y = ground;
                note = $"   <color={Soft}>(a altitude pedida ficava dentro do chão; subi até ele)</color>";
            }

            if (Flight != null && Flight.Active)
            {
                if (!cds.Z.HasValue) feet.y += 1.7f;
                Flight.MoveTo(feet, cds.H.HasValue ? WorldCoords.EngineYaw(cds.H.Value) : _player.transform.eulerAngles.y);
                return "Câmera em <b>" + HeroCds() + "</b>" + note;
            }

            var yaw = cds.H.HasValue ? WorldCoords.EngineYaw(cds.H.Value) : _player.transform.eulerAngles.y;
            _player.GetComponent<PlayerMotor>().StandAt(feet, yaw);
            var view = FindAnyObjectByType<ThirdPersonCamera>();
            if (view != null) view.Face(yaw);
            return "Herói em <b>" + HeroCds() + "</b>" + note;
        }

        private string Stand(string what)
        {
            var words = what.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return World.Village.BaseTrial.Clear() + " corpo(s) base retirado(s).";
            var body = words[0] == "mulher" ? VillagerLook.Woman : words[0] == "homem" ? VillagerLook.Man : null;
            if (body == null) return Error("Use base mulher   base homem   ou   base homem vaqueiro.");
            var hero = _player.transform;
            var wears = words.Length > 1 ? World.Village.BaseTrial.Outfit(body, words[1]) : new VillagerGarment[0];
            if (wears == null) return Error("Não há roupa modelada com o nome " + Plain(words[1]) + ". Existem: basica, " + string.Join(", ", World.Village.BaseTrial.Outfits(body)) + ".");
            return World.Village.BaseTrial.Stand(VillagerLook.Bare(body, wears), hero.position + hero.forward * 2.2f, hero.eulerAngles.y + 180f) != null
                ? "Corpo base " + words[0] + " à sua frente." : Error("Os corpos base só ficam de pé no Vale dos Pomares, perto de um povoado.");
        }

        private FreeFlight Flight => _player != null ? _player.GetComponent<FreeFlight>() : null;

        private string Fly()
        {
            if (RegionWorld.Current == null) return NoMap();
            var flight = Flight != null ? Flight : _player.gameObject.AddComponent<FreeFlight>();
            // Straight to the flight, or back to the game: the line being typed is done.
            if (IsOpen) Toggle();
            if (flight.Active)
            {
                flight.End();
                return "Câmera livre desligada. Herói em <b>" + HeroCds() + "</b>";
            }

            flight.Begin();
            return "Câmera livre ligada. Digite <b>nc</b> de novo para voltar.";
        }

        private void DrawFlight()
        {
            EnsureStyles();
            var scale = Mathf.Max(0.6f, Screen.height / 900f);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var row = new Rect(20f, Screen.height / scale - 46f, 940f, 28f);
            Fill(row, new Color32(9, 21, 26, 190));
            GUI.Label(new Rect(row.x + 12f, row.y + 2f, row.width - 24f, row.height), $"<color={Gold}><b>CÂMERA LIVRE</b></color>   {HeroCds()}" +
                $"   <color={Soft}>WASD voa · Espaço sobe · Ctrl desce · Shift acelera · F8 e nc: voltar</color>", _line);
            GUI.matrix = matrix;
        }

        // ---------------------------------------------------------------- drawing

        private void EnsureStyles()
        {
            if (_line != null) return;
            _line = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true, wordWrap = true, padding = new RectOffset(2, 2, 2, 2), margin = new RectOffset() };
            _line.normal.textColor = _line.hover.textColor = new Color32(255, 249, 233, 255);
            _box = new GUIStyle { fontSize = 18, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, font = GUI.skin.font };
            _box.normal.textColor = _box.focused.textColor = _box.hover.textColor = _box.active.textColor = Color.white;
            _hint = new GUIStyle(_line) { fontSize = 13, alignment = TextAnchor.MiddleRight };
        }

        private static void Fill(Rect r, Color color)
        {
            var prior = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prior;
        }

        private void OnGUI()
        {
            if (_open != this)
            {
                if (!IsOpen && Event.current.type == EventType.Repaint && _input != null && _input.Flying && !_input.GameplayBlocked) DrawFlight();
                return;
            }

            EnsureStyles();
            GUI.depth = -100;
            var e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    Submit(_entry);
                    _entry = "";
                    e.Use();
                }
                else if (e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow)
                {
                    _recall = Mathf.Clamp(_recall + (e.keyCode == KeyCode.UpArrow ? -1 : 1), 0, _typed.Count);
                    _entry = _recall < _typed.Count ? _typed[_recall] : "";
                    _caretToEnd = true;
                    e.Use();
                }
                // Windows sends Enter and Tab a second time, as characters.
                else if (e.character == '\n' || e.character == '\r' || e.character == '\t' || e.keyCode == KeyCode.Tab) e.Use();
            }

            var scale = Mathf.Max(0.6f, Screen.height / 900f);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = 380f;
            var ink = new Color32(255, 214, 137, 255);
            Fill(new Rect(0f, 0f, w, h), new Color32(9, 21, 26, 232));
            Fill(new Rect(0f, h, w, 2f), ink);
            GUI.Label(new Rect(w - 420f, 6f, 400f, 22f), "Console de desenvolvedor   <b>F8</b> fecha", _hint);

            var view = new Rect(20f, 32f, w - 40f, h - 32f - 52f);
            var wide = view.width - 20f;
            var tall = 0f;
            foreach (var line in _lines) tall += _line.CalcHeight(new GUIContent(line), wide);
            if (_toEnd && e.type == EventType.Repaint)
            {
                _scroll.y = Mathf.Max(0f, tall - view.height);
                _toEnd = false;
            }

            _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0f, 0f, wide, Mathf.Max(tall, view.height)));
            // Few lines sit just above the typing line, as in a terminal.
            var y = Mathf.Max(0f, view.height - tall);
            foreach (var line in _lines)
            {
                var high = _line.CalcHeight(new GUIContent(line), wide);
                GUI.Label(new Rect(0f, y, wide, high), line, _line);
                y += high;
            }

            GUI.EndScrollView();

            var row = new Rect(20f, h - 44f, w - 40f, 34f);
            Fill(row, new Color(1f, 1f, 1f, 0.09f));
            Fill(new Rect(row.x, row.y, 3f, row.height), ink);
            GUI.Label(new Rect(row.x + 12f, row.y, 20f, row.height), $"<color={Gold}><b>></b></color>",
                new GUIStyle(_line) { fontSize = 18, alignment = TextAnchor.MiddleLeft });
            GUI.SetNextControlName(Field);
            _entry = GUI.TextField(new Rect(row.x + 34f, row.y, row.width - 44f, row.height), _entry, 200, _box);
            if (GUI.GetNameOfFocusedControl() != Field) GUI.FocusControl(Field);
            else if (_caretToEnd && e.type == EventType.Repaint)
            {
                _caretToEnd = false;
                ((TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl)).MoveTextEnd();
            }

            GUI.matrix = matrix;
        }
    }
}
