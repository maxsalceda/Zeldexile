using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World;
using Piece = Zeldexile.UI.VitalsInk.Piece;

namespace Zeldexile.UI
{
    // The inventory: on one plate the hero and the sum of every attribute, on the other what he wears and wields, laid out
    // like a body, over the bag. The plates are painted by Tools/Inventario/pintar_moldura.py, which repeats these boxes.
    public sealed partial class GameHud
    {
        private const float PlateHeight = 524f, HeroPlate = 424f, BagPlate = 488f, PlateGap = 6f, CardWidth = 212f;
        private const float GearWidth = HeroPlate + PlateGap + BagPlate;
        private const int BagColumns = 12, BagRows = 5;
        private const float BagCell = 36f;
        private static readonly Rect HeroView = new Rect(24f, 50f, 188f, 440f), Numbers = new Rect(226f, 50f, 176f, 440f);
        private static readonly Rect BagArea = new Rect(28f, 308f, BagColumns * BagCell, BagRows * BagCell);
        private static readonly Rect ArrowBox = new Rect(297f, 62f, 44f, 44f);
        private static readonly Rect LifeBox = new Rect(148f, 234f, 34f, 56f), ManaBox = new Rect(306f, 234f, 34f, 56f);

        /// <summary>The places of the body: the five of <see cref="ArmorSlot"/> in its order, then both hands and the bow.</summary>
        private const int MainHand = 5, SecondHand = 6, BowPlace = 7, Places = 8;
        private static readonly Rect[] PlaceBoxes =
        {
            new Rect(212f, 50f, 64f, 64f), new Rect(206f, 120f, 76f, 88f), new Rect(212f, 214f, 64f, 74f), new Rect(54f, 226f, 64f, 64f),
            new Rect(370f, 226f, 64f, 64f), new Rect(40f, 62f, 92f, 150f), new Rect(356f, 62f, 92f, 150f), new Rect(147f, 62f, 44f, 44f)
        };
        private static readonly string[] PlaceNotes =
        {
            "Capuzes, chapéus e elmos.", "Túnicas, gibões e couraças.", "Calças e grevas.", "Luvas e manoplas.", "Botas e botinas.",
            "Qualquer arma. Lanças e armas de duas mãos ocupam também a segunda mão.",
            "Um escudo ou outra arma, desde que as duas sejam de uma mão.",
            "O arco vai nas costas e não ocupa as mãos."
        };

        private readonly struct GearItem
        {
            public readonly WeaponInstance Weapon;
            public readonly ArmorPiece Armor;
            public GearItem(WeaponInstance weapon) { Weapon = weapon; Armor = null; }
            public GearItem(ArmorPiece armor) { Weapon = null; Armor = armor; }
            public bool Any => Weapon != null || Armor != null;
            public string Name => Weapon != null ? Weapon.Name : Armor.Name;
            public ItemRarity Rarity => Weapon != null ? Weapon.Rarity : Armor.Rarity;
            public ItemTraits Traits => Weapon != null ? Weapon.Traits : Armor.Traits;
            public StatModifier Inherent => Weapon != null ? Weapon.Inherent : Armor.Inherent;

            /// <summary>Whether it may go to a place at all, whatever is there now.</summary>
            public bool Suits(int place)
            {
                if (Armor != null) return place == (int)Armor.Slot;
                if (Weapon == null || !Weapon.IsUsable) return false;
                switch (Weapon.Kind)
                {
                    case GearKind.Bow: return place == BowPlace;
                    case GearKind.Shield: return place == SecondHand;
                    default: return place == MainHand || place == SecondHand && Weapon.Hands == 1;
                }
            }
        }

        private GearStudio _studio;
        private Texture2D _heroPlate, _bagPlate, _hollows;
        private float _gearYaw = 16f;
        private bool _gearDrag;
        private int _bagTop;
        private readonly List<GearItem> _bag = new();
        private List<(string text, string value, Color color)> _gearTotals;
        private readonly List<(string text, Color color, bool strong)> _card = new();
        private GUIStyle _cardText, _cardName, _plateTitle, _line, _lineValue, _tiny, _fine;
        private int _gearPointed = -1;

        // What the mouse holds: pressed on an item, and dragged once it has moved.
        private GearItem _held;
        private int _heldPlace = -1;
        private Vector2 _pressedAt;
        private bool _dragging;

        internal bool GearOpen => _screen == Screen.Gear;

        /// <summary>Build captures open the screen without a keyboard; <paramref name="pointed"/> is a bag cell to describe.</summary>
        internal void ShowGear(bool open, int pointed = -1)
        {
            Open(open ? Screen.Gear : Screen.None);
            _gearPointed = pointed;
        }

        /// <summary>Tests and captures: what letting go of a bag item over a place does. False when it does not go there.</summary>
        internal bool GearPut(int bagIndex, int place)
        {
            FillBag();
            return bagIndex >= 0 && bagIndex < _bag.Count && Put(_bag[bagIndex], place);
        }

        /// <summary>Tests and captures: the first cell of the bag that holds this, or -1.</summary>
        internal int GearCell(object item)
        {
            FillBag();
            return _bag.FindIndex(i => ReferenceEquals(i.Weapon, item) || ReferenceEquals(i.Armor, item));
        }

        private void OnGearChanged() => _gearTotals = null;

        private void LetGo()
        {
            _held = default;
            _heldPlace = -1;
            _dragging = _gearDrag = false;
        }

        private void LateUpdate()
        {
            if (!GearOpen || Character == null) return;
            _studio ??= new GearStudio();
            _studio.ShootHero(Character.transform, _gearYaw);
            _studio.Develop();
        }

        private GearItem Equipped(int place) => place < MainHand ? new GearItem(Character.Worn((ArmorSlot)place))
            : new GearItem(place == MainHand ? Character.Weapon : place == SecondHand ? Character.OffHand : Character.Bow);

        private void FillBag()
        {
            _bag.Clear();
            for (var k = 0; k < 3; k++)
                foreach (var weapon in Character.Gear.Items((GearKind)k))
                    if (weapon != Character.Weapon && weapon != Character.OffHand && weapon != Character.Bow) _bag.Add(new GearItem(weapon));

            foreach (var slot in Armor.Slots)
                foreach (var piece in Character.Wardrobe)
                    if (piece.Slot == slot) _bag.Add(new GearItem(piece));
        }

        /// <summary>Where a click sends an item: a second one-handed weapon fills the empty hand before it replaces the first.</summary>
        private int Goal(GearItem item, bool second)
        {
            if (item.Armor != null) return (int)item.Armor.Slot;
            if (item.Weapon.Kind == GearKind.Bow) return BowPlace;
            if (item.Weapon.Kind == GearKind.Shield) return SecondHand;
            var free = Character.OffHand == null && Character.Weapon != null;
            return item.Weapon.Hands == 1 && (second || free) && WeaponInstance.Pair(Character.Weapon, item.Weapon) ? SecondHand : MainHand;
        }

        private bool Put(GearItem item, int place)
        {
            if (!item.Any || !item.Suits(place)) return false;
            if (item.Armor != null)
            {
                if (Character.Worn(item.Armor.Slot) != item.Armor) Character.Wear(item.Armor);
            }
            else Character.Equip(item.Weapon, place == SecondHand);
            return true;
        }

        /// <summary>Common to magic, magic to rare, paid with materials.</summary>
        private bool Raise(GearItem item) => item.Weapon != null ? Character.Raise(item.Weapon) : item.Armor != null && Character.Raise(item.Armor);

        private void Stow(GearItem item)
        {
            if (item.Armor != null) Character.TakeOff(item.Armor.Slot);
            else Character.Unequip(item.Weapon);
        }

        private void AddTotals()
        {
            _gearTotals = new List<(string, string, Color)>
            {
                ("Vida máxima", $"{Character.Health.Max:0}", Paper), ("Mana máxima", $"{Character.Mana.Max:0}", Paper), ("Defesa", $"{Character.Defense}", Paper),
                ("Ataque", $"{(Character.Weapon != null ? Character.Weapon.Attack : 1)}", Paper)
            };
            if (Character.SecondWeapon != null)
                _gearTotals.Add(("Segunda arma", $"{Character.SecondWeapon.Attack * DamageRules.SecondWeaponMultiplier:0.#}", Paper));
            if (Character.Shield != null) _gearTotals.Add(("Guarda do escudo", $"{Character.Shield.Guard}", Paper));
            if (Character.Bow != null) _gearTotals.Add(("Ataque do arco", $"{Character.Bow.Attack}", Paper));
            _gearTotals.Add((null, null, Muted));
            var set = Armor.ActiveSet(Character.Head, Character.Body, Character.Legs, Character.Hands, Character.Feet);
            if (set != null) _gearTotals.Add((set.Name + ": conjunto ativo", null, Gold));
            foreach (StatId id in System.Enum.GetValues(typeof(StatId)))
            {
                var value = Character.Stats.Get(id);
                if (value != 0f) _gearTotals.Add((StatBlock.Describe(id, value), null, value < 0f ? Hot : Mint));
            }
        }

        private void PrepareGear()
        {
            if (_line == null)
            {
                _cardText = new GUIStyle(_body) { wordWrap = true, alignment = TextAnchor.UpperLeft, fontSize = 12 };
                _cardName = new GUIStyle(_name) { wordWrap = true, alignment = TextAnchor.UpperLeft };
                _plateTitle = Letter(17, true, TextAnchor.MiddleCenter);
                _line = Letter(12);
                _lineValue = Letter(12, true, TextAnchor.MiddleRight);
                _tiny = Letter(11);
                _fine = Letter(10);
            }

            if (_heroPlate != null) return;
            _heroPlate = Resources.Load<Texture2D>("UI/heroi");
            _bagPlate = Resources.Load<Texture2D>("UI/inventario");
            _hollows = Resources.Load<Texture2D>("UI/vazios");
        }

        private void DrawGear()
        {
            PrepareGear();
            FillBag();
            if (_gearTotals == null) AddTotals();
            // The screen is one thing to look at: it grows with the window, unlike the panels around the game.
            var grow = Mathf.Clamp(Mathf.Min(_width / 936f, _height / 536f), 1f, 2.4f);
            var (matrix, wide, high) = (GUI.matrix, _width, _height);
            try
            {
                GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(grow, grow, 1f));
                _width = wide / grow;
                _height = high / grow;
                DrawPlates();
            }
            finally
            {
                GUI.matrix = matrix;
                _width = wide;
                _height = high;
            }
        }

        private void DrawPlates()
        {
            var e = Event.current;
            var paint = e.type == EventType.Repaint;
            var origin = new Vector2((_width - GearWidth) * 0.5f, Mathf.Max(4f, (_height - PlateHeight) * 0.5f));
            var hero = new Rect(origin.x, origin.y, HeroPlate, PlateHeight);
            var plate = new Rect(hero.xMax + PlateGap, origin.y, BagPlate, PlateHeight);

            GUI.BeginGroup(hero);
            try { DrawHeroPlate(e.mousePosition, paint); }
            finally { GUI.EndGroup(); }

            var told = default(GearItem);
            var over = -1;
            var pointer = Vector2.zero;
            GUI.BeginGroup(plate);
            try
            {
                var mouse = e.mousePosition;
                pointer = mouse;
                if (paint)
                {
                    GUI.DrawTexture(new Rect(0f, 0f, BagPlate, PlateHeight), _bagPlate, ScaleMode.StretchToFill, true);
                    StruckText(new Rect(160f, 7f, 168f, 30f), "Inventário", _plateTitle, Gold);
                    Text(new Rect(38f, 21f, 104f, 18f), $"{Character.Solares} solares", _line, Gold);
                    DrawQuiverAndFlasks();
                }

                if (RestButton(new Rect(367f, 20f, 84f, 20f), "Fechar   " + Key + "I" + End, true, style: _key))
                {
                    Open(Screen.None);
                    return;
                }

                for (var place = 0; place < Places; place++)
                {
                    var item = Equipped(place);
                    var r = PlaceBoxes[place];
                    var hover = _gearPointed < 0 && r.Contains(mouse) && !_gearDrag;
                    if (paint) PlaceCell(r, item, place, hover);
                    if (!hover) continue;
                    over = place;
                    told = item;
                    if (Press(item, place)) return;
                }

                var rows = Mathf.Max(BagRows, (_bag.Count + BagColumns - 1) / BagColumns);
                if (e.type == EventType.ScrollWheel && BagArea.Contains(mouse))
                {
                    _bagTop += e.delta.y > 0f ? 1 : -1;
                    e.Use();
                }

                _bagTop = Mathf.Clamp(_bagTop, 0, rows - BagRows);
                for (var i = 0; i < BagRows * BagColumns; i++)
                {
                    var index = _bagTop * BagColumns + i;
                    if (index >= _bag.Count) break;
                    var item = _bag[index];
                    var r = new Rect(BagArea.x + i % BagColumns * BagCell + 1f, BagArea.y + i / BagColumns * BagCell + 1f, BagCell - 2f, BagCell - 2f);
                    var hover = _gearPointed >= 0 ? index == _gearPointed : r.Contains(mouse) && !_gearDrag;
                    if (paint) ItemCell(r, item, hover, 2f, false, Lifted(item) ? 0.25f : 1f);
                    if (!hover) continue;
                    told = item;
                    if (_gearPointed >= 0) pointer = r.center;
                    if (Press(item, -1)) return;
                }

                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.C && told.Any && !_held.Any)
                {
                    e.Use();
                    Raise(told);
                    return;
                }

                if (paint)
                {
                    if (rows > BagRows)
                    {
                        var track = new Rect(BagArea.xMax + 6f, BagArea.y + 4f, 3f, BagArea.height - 8f);
                        Fill(track, new Color32(6, 18, 23, 220));
                        Fill(new Rect(track.x, track.y + track.height * _bagTop / rows, 3f, track.height * BagRows / rows), Gold);
                    }

                    Text(new Rect(36f, 492f, 330f, 16f), "Clique equipa  ·  Arraste move  ·  Botão direito larga  ·  C melhora", _tiny, Muted);
                    Right(452f, 492f, _bag.Count == 1 ? "1 item" : _bag.Count + " itens", _tiny, Muted, 16f);
                }

                Release(over, BagArea.Contains(mouse), new Rect(-HeroPlate - PlateGap, 0f, GearWidth, PlateHeight).Contains(mouse));
            }
            finally { GUI.EndGroup(); }

            if (!paint) return;
            if (_dragging)
            {
                var icon = _studio?.Icon(_held.Weapon, _held.Armor);
                var at = e.mousePosition;
                if (icon != null) GUI.DrawTexture(new Rect(at.x - 26f, at.y - 26f, 52f, 52f), icon, ScaleMode.ScaleToFit, true);
                return;
            }

            if (_gearDrag) return;
            Describe(told, over, plate.position + pointer);
        }

        private void DrawHeroPlate(Vector2 mouse, bool paint)
        {
            TurnHero(mouse);
            if (!paint) return;
            if (_studio != null) GUI.DrawTexture(HeroView, _studio.Hero, ScaleMode.StretchToFill, false);
            GUI.DrawTexture(new Rect(0f, 0f, HeroPlate, PlateHeight), _heroPlate, ScaleMode.StretchToFill, true);
            StruckText(new Rect(128f, 7f, 168f, 30f), Heroes.Current.Name, _plateTitle, Gold);
            Text(new Rect(HeroView.x, HeroView.yMax - 20f, HeroView.width, 16f), "Arraste para girar", _capText, Fade(Muted, 0.8f));

            var x = Numbers.x + 9f;
            var width = Numbers.width - 17f;
            Text(new Rect(x, Numbers.y + 8f, width, 16f), "ATRIBUTOS", _caption, Gold);
            var y = Numbers.y + 28f;
            var room = Numbers.yMax - y - 6f;
            var step = Mathf.Min(18f, room / Mathf.Max(1, _gearTotals.Count));
            foreach (var (text, value, color) in _gearTotals)
            {
                if (text == null) Fill(new Rect(x, y + step * 0.5f, width, 1f), new Color32(225, 190, 126, 90));
                else
                {
                    var row = new Rect(x, y, width, step);
                    Text(row, text, value != null || Measure(text, _line) <= width ? _line : Measure(text, _tiny) <= width ? _tiny : _fine, value == null ? color : Muted);
                    if (value != null) Text(row, value, _lineValue, color);
                }

                y += step;
            }
        }

        private void DrawQuiverAndFlasks()
        {
            if (Character.Arrows == 0) Hollow(ArrowBox, 8, 0.85f);
            else
            {
                Hollow(new Rect(ArrowBox.x, ArrowBox.y - 4f, ArrowBox.width, ArrowBox.height), 8, 1.6f);
                StruckText(new Rect(ArrowBox.x, ArrowBox.yMax - 17f, ArrowBox.width - 4f, 15f), Character.Arrows.ToString(), _lineValue, Paper);
            }

            Bottle(LifeBox, Character.LifeFlask, Ruby);
            Bottle(ManaBox, Character.ManaFlask, Sapphire);
        }

        private void Bottle(Rect box, FlaskModel flask, Color liquid)
        {
            _vitals.DrawFlask(new Rect(box.x + 5f, box.y + 5f, 24f, 37f), flask.Stored / FlaskModel.MaxCharges, liquid, flask.ActiveNormalized);
            for (var i = 0; i < FlaskModel.MaxCharges; i++)
            {
                var pip = new Rect(box.center.x - 11.5f + i * 8.5f, box.yMax - 11f, 6f, 6f);
                var hue = i < flask.Charges ? Color.Lerp(liquid, Paper, 0.25f) : (Color)new Color32(58, 78, 88, 255);
                _ink.Badge(HudInk.Mark.Diamond, pip, hue);
                if (i < flask.Charges) Fill(new Rect(pip.x + 1.5f, pip.y + 1.5f, 3f, 3f), hue);
            }
        }

        /// <summary>The engraved shape of what a place waits for.</summary>
        private void Hollow(Rect r, int shape, float strength)
        {
            if (_hollows == null) return;
            const float ratio = 128f / 192f;
            var height = Mathf.Min(r.height * 0.9f, r.width * 0.94f / ratio);
            var at = new Rect(r.center.x - height * ratio * 0.5f, r.center.y - height * 0.5f, height * ratio, height);
            var prior = GUI.color;
            GUI.color = new Color(Mathf.Max(1f, strength), Mathf.Max(1f, strength), Mathf.Max(1f, strength), Mathf.Min(1f, strength));
            GUI.DrawTextureWithTexCoords(at, _hollows, new Rect(shape % 5 * 0.2f, shape < 5 ? 0.5f : 0f, 0.2f, 0.5f), true);
            GUI.color = prior;
        }

        private bool Lifted(GearItem item) => _dragging && item.Weapon == _held.Weapon && item.Armor == _held.Armor;

        private void PlaceCell(Rect r, GearItem item, int place, bool hover)
        {
            var inner = new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f);
            var tall = place == MainHand || place == SecondHand;
            var closed = place == SecondHand && Character.BothHandsTaken;
            if (closed)
            {
                // Both hands are on the other one: its shadow fills this place too.
                ItemCell(inner, new GearItem(Character.Weapon), hover, 6f, true, 0.24f);
                Text(new Rect(r.x, r.yMax - 20f, r.width, 16f), "duas mãos", _capText, Fade(Muted, 0.8f));
            }
            else if (item.Any) ItemCell(inner, item, hover, tall ? 6f : 4f, tall, Lifted(item) ? 0.25f : 1f);
            else
            {
                Hollow(r, place, hover ? 1.3f : 0.9f);
                if (hover && !_dragging) Fill(inner, new Color(1f, 1f, 1f, 0.04f));
            }

            // While something is held, the places that take it light up.
            if (_dragging && _held.Suits(place)) Outline(inner, hover ? Paper : Gold, 2f);
        }

        private void Outline(Rect r, Color color, float width)
        {
            Fill(new Rect(r.x, r.y, r.width, width), color);
            Fill(new Rect(r.x, r.yMax - width, r.width, width), color);
            Fill(new Rect(r.x, r.y + width, width, r.height - 2f * width), color);
            Fill(new Rect(r.xMax - width, r.y + width, width, r.height - 2f * width), color);
        }

        private void ItemCell(Rect r, GearItem item, bool hover, float margin, bool tall, float strength)
        {
            var tint = LootBeam.ColorOf(item.Rarity);
            var common = item.Rarity == ItemRarity.Common;
            if (!common || hover) Fill(r, Fade(tint, (common ? 0.08f : hover ? 0.30f : 0.19f) * strength));
            if (!common || hover) Outline(r, Fade(hover ? Paper : tint, 0.75f * strength), 1f);
            var icon = _studio?.Icon(item.Weapon, item.Armor, tall);
            if (icon != null)
            {
                var prior = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, strength);
                GUI.DrawTexture(new Rect(r.x + margin, r.y + margin, r.width - 2f * margin, r.height - 2f * margin), icon, ScaleMode.ScaleToFit, true);
                GUI.color = prior;
            }

            if (strength < 1f || item.Weapon == null || item.Weapon.DurabilityNormalized >= 1f) return;
            var bar = new Rect(r.x + 3f, r.yMax - 5f, r.width - 6f, 2.5f);
            Fill(bar, Dark);
            bar.width *= Mathf.Clamp01(item.Weapon.DurabilityNormalized);
            Fill(bar, item.Weapon.BadlyDamaged ? Hot : Mint);
        }

        // ---------- The mouse ----------

        /// <summary>Takes hold of an item, or drops it on the ground with the right button. True when the bag has changed.</summary>
        private bool Press(GearItem item, int place)
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || !item.Any) return false;
            e.Use();
            if (e.button == 1)
            {
                DropItem(item);
                return true;
            }

            if (e.button != 0) return false;
            _held = item;
            _heldPlace = place;
            _pressedAt = e.mousePosition;
            return false;
        }

        private void Release(int over, bool overBag, bool overPlates)
        {
            var e = Event.current;
            if (!_held.Any) return;
            if (e.type == EventType.MouseDrag)
            {
                _dragging |= (e.mousePosition - _pressedAt).sqrMagnitude > 16f;
                e.Use();
                return;
            }

            if (e.rawType != EventType.MouseUp) return;
            var (item, from, moved) = (_held, _heldPlace, _dragging);
            LetGo();
            e.Use();
            if (!moved)
            {
                if (from >= 0) Stow(item);
                else Put(item, Goal(item, e.shift));
            }
            else if (over >= 0) Put(item, over);
            else if (overBag)
            {
                if (from >= 0) Stow(item);
            }
            else if (!overPlates) DropItem(item);
        }

        private void TurnHero(Vector2 mouse)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && HeroView.Contains(mouse))
            {
                _gearDrag = true;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && _gearDrag)
            {
                _gearYaw = Mathf.Repeat(_gearYaw + e.delta.x * 0.9f, 360f);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp) _gearDrag = false;
        }

        private void DropItem(GearItem item)
        {
            var at = Character.transform.position + Character.transform.forward * 1.2f;
            if (item.Weapon != null)
            {
                if (item.Weapon.Definition.Anchor) return;
                Character.RemoveWeapon(item.Weapon, $"Largou {item.Name}.");
                WeaponPickup.Spawn(item.Weapon, at);
                return;
            }

            if (Character.Worn(item.Armor.Slot) == item.Armor) Character.TakeOff(item.Armor.Slot);
            if (Character.DiscardArmor(item.Armor)) ArmorPickup.Spawn(item.Armor, at);
        }

        // ---------- Words ----------

        /// <summary>What the mouse is over: an item, with the one it would replace beside it, or an empty place.</summary>
        private void Describe(GearItem told, int place, Vector2 at)
        {
            var left = at.x > _width * 0.5f;
            var x = at.x + (left ? -CardWidth - 14f : 14f);
            if (!told.Any)
            {
                if (place < 0) return;
                _card.Clear();
                _card.Add((place < MainHand ? Armor.SlotName((ArmorSlot)place) : place == MainHand ? "Arma" : place == SecondHand ? "Segunda mão" : "Arco", Gold, true));
                _card.Add((place == SecondHand && Character.BothHandsTaken ? $"{Character.Weapon.Name} ocupa as duas mãos." : PlaceNotes[place], Muted, false));
                Card(x, at.y, Gold);
                return;
            }

            if (place >= 0)
            {
                Tell(told, "Clique: guardar", null, default);
                Card(x, at.y, LootBeam.ColorOf(told.Rarity));
                return;
            }

            var goal = Goal(told, Event.current.shift);
            var worn = Equipped(goal);
            var foot = goal == SecondHand ? "Clique: segunda mão" : "Clique: equipar";
            if (goal == MainHand && told.Weapon.Hands == 1 && Character.Weapon != null && Character.Weapon.Hands == 1) foot += "\nShift e clique: segunda mão";
            if (told.Weapon != null && !told.Weapon.IsUsable) foot = null;
            Tell(told, foot, null, worn);
            var card = Card(x, at.y, LootBeam.ColorOf(told.Rarity));
            if (!worn.Any) return;
            Tell(worn, null, "EQUIPADO AGORA", default);
            Card(left ? card.x - CardWidth - 5f : card.xMax + 5f, card.y + 20f, LootBeam.ColorOf(worn.Rarity));
        }

        /// <summary>The item in words. With something already in its place, the main number says what would change.</summary>
        private void Tell(GearItem item, string foot, string head, GearItem worn)
        {
            _card.Clear();
            if (head != null) _card.Add((head, Muted, false));
            _card.Add((item.Name, LootBeam.ColorOf(item.Rarity), true));
            _card.Add(($"{TypeName(item)}  ·  {ItemTraits.RarityName(item.Rarity)}", Muted, false));
            if (item.Armor != null) Compare("Defesa", item.Armor.Defense, worn.Armor?.Defense);
            else if (item.Weapon.Kind == GearKind.Shield) Compare("Guarda", item.Weapon.Guard, worn.Weapon?.Kind == GearKind.Shield ? worn.Weapon.Guard : (int?)null);
            else Compare("Ataque", item.Weapon.Attack, worn.Weapon != null && worn.Weapon.Kind == item.Weapon.Kind ? worn.Weapon.Attack : (int?)null);
            if (item.Inherent.Value != 0f) _card.Add((StatBlock.Describe(item.Inherent.Stat, item.Inherent.Value), Paper, false));
            // What the type gives, and under the line what is of this item alone.
            if (item.Rarity != ItemRarity.Common) _card.Add(("", Muted, false));
            if (item.Weapon != null && item.Weapon.Modifier != WeaponModifier.None) _card.Add((item.Weapon.ModifierText, Mint, false));
            if (item.Traits != null)
                foreach (var modifier in item.Traits.Rolled)
                    _card.Add((StatBlock.Describe(modifier.Stat, modifier.Value), modifier.Value < 0f ? Hot : Mint, false));
            if (item.Traits?.Unique != null) _card.Add((item.Traits.Unique.Tale, Gold, false));
            if (item.Rarity != ItemRarity.Common) _card.Add(("", Muted, false));
            if (item.Armor != null && item.Armor.Set.HasSetBonus)
                _card.Add(($"Conjunto de {Armor.SetBonusPieces}: " + StatBlock.Describe(item.Armor.Set.SetBonus.Stat, item.Armor.Set.SetBonus.Value), Muted, false));
            if (item.Weapon != null)
                _card.Add((item.Weapon.IsResting ? "Recarregando" : $"Durabilidade {item.Weapon.Durability:0} de {item.Weapon.MaxDurability:0}",
                    item.Weapon.BadlyDamaged ? Hot : Muted, false));
            if (foot != null) _card.Add((foot, Gold, false));
            if (head != null || !(ItemCraft.Next(item.Rarity) is ItemRarity next)) return;
            _card.Add(("", Muted, false));
            _card.Add(($"Tecla C: tornar {ItemTraits.RarityName(next)}", LootBeam.ColorOf(next), false));
            var power = item.Weapon != null ? ItemCraft.PowerOf(item.Weapon) : ItemCraft.PowerOf(item.Armor);
            foreach (var (id, count) in ItemCraft.Cost(next, power))
            {
                var material = MaterialCatalog.Find(id);
                var have = Character.Count(material);
                _card.Add(($"{have}/{count} {material.Name}", have >= count ? Mint : Hot, false));
            }
        }

        private static string TypeName(GearItem item)
        {
            if (item.Armor != null) return Armor.SlotName(item.Armor.Slot);
            switch (item.Weapon.Class)
            {
                case WeaponClass.OneHanded: return "Arma de uma mão";
                case WeaponClass.TwoHanded: return "Arma de duas mãos";
                case WeaponClass.Spear: return "Lança, duas mãos";
                default: return WeaponCatalog.ClassName(item.Weapon.Class);
            }
        }

        private Rect Card(float x, float y, Color tint)
        {
            var height = 18f;
            foreach (var (text, _, strong) in _card) height += LineHeight(text, strong);
            var r = new Rect(Mathf.Clamp(x, 4f, _width - CardWidth - 4f), Mathf.Clamp(y - 20f, 4f, Mathf.Max(4f, _height - height - 4f)), CardWidth, height);
            Fill(new Rect(r.x + 3f, r.y + 4f, r.width, r.height), new Color(0f, 0f, 0f, 0.35f));
            Fill(r, new Color32(7, 19, 24, 250));
            Outline(r, Fade(tint, 0.85f), 1.5f);
            var line = r.y + 9f;
            foreach (var (text, color, strong) in _card)
            {
                var tall = LineHeight(text, strong);
                if (text.Length == 0) Fill(new Rect(r.x + 12f, line + 3f, r.width - 24f, 1f), Fade(tint, 0.35f));
                else Text(new Rect(r.x + 12f, line, r.width - 24f, tall), text, strong ? _cardName : _cardText, color);
                line += tall;
            }

            return r;
        }

        private float LineHeight(string text, bool strong)
        {
            if (text.Length == 0) return 9f;
            _content.text = text;
            return Mathf.Ceil((strong ? _cardName : _cardText).CalcHeight(_content, CardWidth - 24f)) + 3f;
        }

        private void Compare(string what, int value, int? now)
        {
            var delta = value - (now ?? value);
            _card.Add((delta == 0 ? $"{what} {value}" : $"{what} {value}   ({(delta > 0 ? "+" : "−")}{Mathf.Abs(delta)})", delta > 0 ? Mint : delta < 0 ? Hot : Paper, false));
        }
    }
}
