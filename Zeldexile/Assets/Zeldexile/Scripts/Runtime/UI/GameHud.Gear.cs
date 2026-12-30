using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World;
using Piece = Zeldexile.UI.VitalsInk.Piece;

namespace Zeldexile.UI
{
    // The inventory: one plate at the right of the screen, never wider than half of it, with the game in sight beside it. The
    // hero stands among what he wears and wields, over the bag. The plate is painted by
    // Tools/Inventario/pintar.sh, which repeats these boxes.
    public sealed partial class GameHud
    {
        private const float PlateHeight = 540f, PlateWidth = 452f, PlateMargin = 12f, CardWidth = 212f;
        private const int BagColumns = BagLayout.Columns, BagRows = BagLayout.Rows;
        private const float BagCell = 40.8f;
        private static readonly Rect HeroView = new Rect(168f, 40f, 116f, 271.5f);
        private static readonly Rect BagArea = new Rect(22f, 312f, BagColumns * BagCell, BagRows * BagCell);
        /// <summary>The first hand and the bow share a box, one behind the other: its two tabs.</summary>
        private static readonly Rect WeaponTab = new Rect(22f, 58f, 35f, 27f), BowTab = new Rect(57f, 58f, 35f, 27f);

        /// <summary>The places of the body: the five of <see cref="ArmorSlot"/> in its order, both hands, the bow and the two flasks.</summary>
        private const int MainHand = 5, SecondHand = 6, BowPlace = 7, LeftFlask = 8, RightFlask = 9, Places = 10;
        /// <summary>Its drawing in the sheet of hollows, which is not one of the places.</summary>
        private const int FlaskHollow = 9;
        private static readonly Rect[] PlaceBoxes =
        {
            new Rect(100f, 58f, 60f, 60f), new Rect(100f, 126f, 60f, 90f), new Rect(100f, 224f, 60f, 74f), new Rect(292f, 58f, 60f, 116f),
            new Rect(292f, 182f, 60f, 116f), new Rect(22f, 86f, 70f, 130f), new Rect(360f, 58f, 70f, 158f), new Rect(22f, 86f, 70f, 130f),
            new Rect(22f, 224f, 70f, 74f), new Rect(360f, 224f, 70f, 74f)
        };
        private static readonly string[] PlaceNotes =
        {
            "Capuzes, chapéus e elmos.", "Túnicas, gibões e couraças. Um macacão ocupa também a calça.", "Calças e grevas. Um macacão, vestido no peitoral, fecha este lugar.", "Luvas e manoplas.", "Botas e botinas.",
            "Qualquer arma. Lanças e armas de duas mãos ocupam também a segunda mão.",
            "Um escudo ou outra arma, desde que as duas sejam de uma mão.",
            "O arco não pesa nas costas: surge na mão ao mirar e some depois.",
            "Qualquer frasco, de vida ou de mana. Pode ficar vazio.", "Qualquer frasco, de vida ou de mana. Pode ficar vazio."
        };

        private readonly struct GearItem
        {
            public readonly WeaponInstance Weapon;
            public readonly ArmorPiece Armor;
            public readonly FlaskItem Flask;
            /// <summary>Fruit, wood, spoils of a creature: every one of a kind shares a cell, and the hero knows how many.</summary>
            public readonly MaterialDefinition Goods;
            /// <summary>All the arrows carried.</summary>
            public readonly ArrowPile Arrows;
            public GearItem(WeaponInstance weapon) { Weapon = weapon; Armor = null; Flask = null; Goods = null; Arrows = null; }
            public GearItem(ArrowPile arrows) { Weapon = null; Armor = null; Flask = null; Goods = null; Arrows = arrows; }
            public GearItem(ArmorPiece armor) { Weapon = null; Armor = armor; Flask = null; Goods = null; Arrows = null; }
            public GearItem(FlaskItem flask) { Weapon = null; Armor = null; Flask = flask; Goods = null; Arrows = null; }
            public GearItem(MaterialDefinition goods) { Weapon = null; Armor = null; Flask = null; Goods = goods; Arrows = null; }
            public bool Any => Weapon != null || Armor != null || Flask != null || Goods != null || Arrows != null;
            public object Thing => (object)Weapon ?? (object)Armor ?? (object)Flask ?? (object)Goods ?? Arrows;
            public string Name => Weapon != null ? Weapon.Name : Armor != null ? Armor.Name : Flask != null ? Flask.Name : Goods != null ? Goods.Name : "Flechas";
            public ItemRarity Rarity => Weapon != null ? Weapon.Rarity : Armor != null ? Armor.Rarity : Flask != null ? Flask.Rarity : ItemRarity.Common;
            public ItemTraits Traits => Weapon != null ? Weapon.Traits : Armor != null ? Armor.Traits : Flask?.Traits;
            public StatModifier Inherent => Weapon != null ? Weapon.Inherent : Armor != null ? Armor.Inherent : default;
            public bool Is(GearItem other) => Weapon == other.Weapon && Armor == other.Armor && Flask == other.Flask && Goods == other.Goods && Arrows == other.Arrows;

            /// <summary>Whether it may go to a place at all, whatever is there now.</summary>
            public bool Suits(int place)
            {
                if (Armor != null) return place == (int)Armor.Place;
                if (Flask != null) return place == LeftFlask || place == RightFlask;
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
        private Texture2D _bagPlate, _hollows;
        private GearFigure _figure;
        private bool _figureTried;
        private bool _gearDrag;
        private int _bagTop;
        /// <summary>By cell, with nothing in the empty ones.</summary>
        private readonly List<GearItem> _bag = new();
        /// <summary>The bow is the tab in front of the first box.</summary>
        private bool _bowTab;
        private readonly List<(string text, Color color, bool strong)> _card = new();
        private GUIStyle _cardText, _cardName, _plateTitle, _line, _lineValue, _tiny;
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

        /// <summary>Captures: the hero drawn on the screen, and his picture.</summary>
        internal GearFigure Figure => _figure;
        internal RenderTexture FigurePicture => _studio?.Hero as RenderTexture;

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
            return item == null ? -1 : _bag.FindIndex(i => ReferenceEquals(i.Thing, item));
        }

        /// <summary>Captures: how much of a material's picture is covered; asks for it when there is none yet.</summary>
        internal float GoodsPicture(MaterialDefinition goods) => _studio?.Covered(goods) ?? -1f;

        /// <summary>Tests and captures: what the right button does to a bag item.</summary>
        internal void GearDrop(int bagIndex, bool pile)
        {
            FillBag();
            if (bagIndex >= 0 && bagIndex < _bag.Count && _bag[bagIndex].Any) DropItem(_bag[bagIndex], pile);
        }

        /// <summary>Tests and captures: what letting go of an item over a cell of the bag does; it may come from the body.</summary>
        internal void GearLay(object item, int cell)
        {
            FillBag();
            var from = -1;
            for (var place = 0; place < Places; place++) if (Equipped(place) is var worn && worn.Any && ReferenceEquals(worn.Thing, item)) from = place;
            var held = from >= 0 ? Equipped(from) : GearCell(item) is var at && at >= 0 ? _bag[at] : default;
            if (held.Any) Lay(held, from, cell);
        }

        private void LetGo()
        {
            _held = default;
            _heldPlace = -1;
            _dragging = _gearDrag = false;
        }

        private void LateUpdate()
        {
            CopyGround();
            if (Character == null) return;
            _studio ??= new GearStudio();
            if (!_figureTried)
            {
                // With the valley still being raised: nobody sees the long frame.
                _figureTried = true;
                _figure = GearFigure.Build(Character, _studio);
            }

            if (_figure != null) _figure.Show(GearOpen);
            _gearIn = GearOpen ? Mathf.MoveTowards(_gearIn, 1f, Time.unscaledDeltaTime / 0.18f) : 0f;
            if (Motor != null && Motor.CameraRig != null)
                Motor.CameraRig.Covered = GearOpen ? GearShare(UnityEngine.Screen.width, UnityEngine.Screen.height) : 0f;
            if (!GearOpen)
            {
                if (Time.frameCount % 12 == 0) PreparePictures();
                return;
            }

            _studio.Develop();
        }

        /// <summary>With the screen closed, one picture at a time: when it opens, every item is already there.</summary>
        private void PreparePictures()
        {
            FillBag();
            foreach (var item in _bag) if (item.Any) Picture(item, false);
            for (var place = 0; place < LeftFlask + 2; place++)
                if (Equipped(place) is var item && item.Any) Picture(item, place >= MainHand);
            _studio.Develop(1);
        }

        /// <summary>Captures: pictures the screen still waits for.</summary>
        internal int PicturesMissing => _studio?.Missing ?? -1;

        private Texture Picture(GearItem item, bool tall) => item.Arrows != null ? _studio?.Arrows : _studio?.Icon(item.Weapon, item.Armor, item.Flask, item.Goods, tall);

        private GearItem Equipped(int place) => place < MainHand ? new GearItem(Character.Worn((ArmorSlot)place))
            : place >= LeftFlask ? new GearItem(Character.Belt(place - LeftFlask))
            : new GearItem(place == MainHand ? Character.Weapon : place == SecondHand ? Character.OffHand : Character.Bow);

        private void FillBag()
        {
            _bag.Clear();
            var cells = Character.BagCells;
            for (var i = 0; i < cells.Count; i++)
            {
                _bag.Add(cells[i] switch
                {
                    WeaponInstance weapon => new GearItem(weapon),
                    ArmorPiece piece => new GearItem(piece),
                    FlaskItem flask => new GearItem(flask),
                    MaterialDefinition goods => new GearItem(goods),
                    ArrowPile arrows => new GearItem(arrows),
                    _ => default
                });
            }
        }

        /// <summary>Where a click sends an item: a second one-handed weapon fills the empty hand before it replaces the first.</summary>
        private int Goal(GearItem item, bool second)
        {
            if (item.Goods != null || item.Arrows != null) return -1;
            if (item.Armor != null) return (int)item.Armor.Place;
            if (item.Flask != null) return FlaskGoal(item.Flask, second);
            if (item.Weapon.Kind == GearKind.Bow) return BowPlace;
            if (item.Weapon.Kind == GearKind.Shield) return SecondHand;
            var free = Character.OffHand == null && Character.Weapon != null;
            return item.Weapon.Hands == 1 && (second || free) && WeaponInstance.Pair(Character.Weapon, item.Weapon) ? SecondHand : MainHand;
        }

        /// <summary>An empty place first; then the one whose flask gives back the same thing; otherwise the left one.</summary>
        private int FlaskGoal(FlaskItem flask, bool second)
        {
            if (second) return RightFlask;
            for (var i = 0; i < Player.PlayerCharacter.BeltPlaces; i++) if (Character.Belt(i) == null) return LeftFlask + i;
            bool Same(FlaskItem worn) => worn.LifeShare > 0f == flask.LifeShare > 0f && worn.ManaShare > 0f == flask.ManaShare > 0f;
            return !Same(Character.Belt(0)) && Same(Character.Belt(1)) ? RightFlask : LeftFlask;
        }

        private bool Put(GearItem item, int place)
        {
            if (!item.Any || !item.Suits(place)) return false;
            if (item.Armor != null)
            {
                Character.Wear(item.Armor);
            }
            else if (item.Flask != null) Character.Fasten(item.Flask, place - LeftFlask);
            else
            {
                Character.Equip(item.Weapon, place == SecondHand);
                if (place != SecondHand) _bowTab = place == BowPlace;
            }

            return true;
        }

        /// <summary>Common to magic, magic to rare, paid with materials.</summary>
        private bool Raise(GearItem item) => item.Weapon != null ? Character.Raise(item.Weapon)
            : item.Armor != null ? Character.Raise(item.Armor) : item.Flask != null && Character.Raise(item.Flask);

        private void Stow(GearItem item)
        {
            if (item.Armor != null) Character.TakeOff(item.Armor.Place);
            else if (item.Flask != null)
            {
                if (Character.BeltPlaceOf(item.Flask) is var at && at >= 0) Character.Loosen(at);
            }
            else Character.Unequip(item.Weapon);
        }

        /// <summary>
        /// Lets go of an item over a cell of the bag: it stays in that one, and what was there takes its place, in the bag or
        /// on the body. What cannot go to the body stays, and the item put away takes the first empty cell.
        /// </summary>
        private void Lay(GearItem item, int from, int cell)
        {
            if (from < 0)
            {
                Character.MoveInBag(item.Thing, cell);
                return;
            }

            var there = cell < _bag.Count ? _bag[cell] : default;
            if (there.Any && Put(there, from)) return;
            Stow(item);
            if (!there.Any) Character.MoveInBag(item.Thing, cell);
        }

        private void PrepareGear()
        {
            if (_line == null)
            {
                _cardText = new GUIStyle(_body) { wordWrap = true, alignment = TextAnchor.UpperLeft, fontSize = 12 };
                _cardName = new GUIStyle(_name) { wordWrap = true, alignment = TextAnchor.UpperLeft };
                _plateTitle = Letter(18, true);
                _line = Letter(12);
                _lineValue = Letter(12, true, TextAnchor.MiddleRight);
                _tiny = Letter(11);
            }

            if (_bagPlate != null) return;
            _bagPlate = Resources.Load<Texture2D>("UI/inventario");
            _hollows = Resources.Load<Texture2D>("UI/vazios");
        }

        /// <summary>0 with the screen closed .. 1 with the plate in its place; it slides in from the edge in a moment.</summary>
        private float _gearIn;

        /// <summary>The share of the window's width the plate takes; the camera keeps the hero in the middle of the rest.</summary>
        private static float GearShare(float width, float height)
            => (PlateWidth + PlateMargin) * GearGrow(width, height) / width;

        /// <summary>Pixels in one unit of the plate: as tall as the window allows, and never past half of its width.</summary>
        private static float GearGrow(float width, float height)
            => Mathf.Min(width * 0.5f / (PlateWidth + PlateMargin), height / (PlateHeight + 20f));

        /// <summary>Tests: the plate in a window of this size, in pixels.</summary>
        internal static Rect GearPlate(float width, float height)
        {
            var grow = GearGrow(width, height);
            return new Rect(width - (PlateWidth + PlateMargin) * grow, (height - PlateHeight * grow) * 0.5f, PlateWidth * grow, PlateHeight * grow);
        }

        private void DrawGear()
        {
            PrepareGear();
            FillBag();
            // The screen is one thing to look at: it grows with the window, unlike the panels around the game.
            var grow = GearGrow(UnityEngine.Screen.width, UnityEngine.Screen.height) / _scale;
            var (matrix, wide, high) = (GUI.matrix, _width, _height);
            try
            {
                GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(grow, grow, 1f));
                _width = wide / grow;
                _height = high / grow;
                DrawPlate();
            }
            finally
            {
                GUI.matrix = matrix;
                _width = wide;
                _height = high;
            }
        }

        private void DrawPlate()
        {
            var e = Event.current;
            var paint = e.type == EventType.Repaint;
            var late = (1f - _gearIn) * (1f - _gearIn);
            var plate = new Rect(_width - PlateWidth - PlateMargin + late * (PlateWidth + PlateMargin), (_height - PlateHeight) * 0.5f, PlateWidth, PlateHeight);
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
                    GUI.DrawTexture(new Rect(0f, 0f, PlateWidth, PlateHeight), _bagPlate, ScaleMode.StretchToFill, true);
                    if (_studio != null) GUI.DrawTexture(HeroView, _studio.Hero, ScaleMode.StretchToFill, true);
                    Text(new Rect(49f, 11f, 150f, 25f), "Inventário", _plateTitle, Gold);
                    Right(340f, 14f, $"{Character.Solares} solares", _line, Gold, 20f);
                }

                if (RestButton(new Rect(354f, 14f, 76f, 20f), "Fechar   " + Key + "I" + End, true, style: _key))
                {
                    Open(Screen.None);
                    return;
                }

                // What is being dragged brings its own tab to the front.
                if (_dragging && _held.Weapon != null && _held.Weapon.Kind != GearKind.Shield) _bowTab = _held.Weapon.Kind == GearKind.Bow;
                Tab(WeaponTab, MainHand, mouse, paint);
                Tab(BowTab, BowPlace, mouse, paint);
                for (var place = 0; place < Places; place++)
                {
                    if (place == (_bowTab ? MainHand : BowPlace)) continue;
                    var item = Equipped(place);
                    var r = PlaceBoxes[place];
                    var hover = _gearPointed < 0 && r.Contains(mouse) && !_gearDrag;
                    if (paint) PlaceCell(r, item, place, hover);
                    if (!hover) continue;
                    over = place;
                    told = item;
                    if (Press(item, place)) return;
                }

                if (over < 0) TurnHero(mouse);

                var rows = Mathf.Max(BagRows, (_bag.Count + BagColumns - 1) / BagColumns);
                if (e.type == EventType.ScrollWheel && BagArea.Contains(mouse))
                {
                    _bagTop += e.delta.y > 0f ? 1 : -1;
                    e.Use();
                }

                _bagTop = Mathf.Clamp(_bagTop, 0, rows - BagRows);
                var under = -1;
                for (var i = 0; i < BagRows * BagColumns; i++)
                {
                    var index = _bagTop * BagColumns + i;
                    var item = index < _bag.Count ? _bag[index] : default;
                    var r = new Rect(BagArea.x + i % BagColumns * BagCell + 1.4f, BagArea.y + i / BagColumns * BagCell + 1.4f, BagCell - 2.8f, BagCell - 2.8f);
                    var hover = _gearPointed >= 0 ? index == _gearPointed : r.Contains(mouse) && !_gearDrag;
                    // Without the seams between cells: letting go on one of them counts too.
                    if (new Rect(r.x - 1.4f, r.y - 1.4f, BagCell, BagCell).Contains(mouse)) under = index;
                    if (paint && item.Any) ItemCell(r, item, hover, 2f, false, Lifted(item) ? 0.25f : 1f);
                    if (paint && _dragging && under == index) Outline(r, Paper, 2f);
                    if (!hover || !item.Any) continue;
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
                        var track = new Rect(BagArea.xMax + 5f, BagArea.y + 4f, 3f, BagArea.height - 8f);
                        Fill(track, new Color32(6, 18, 23, 220));
                        Fill(new Rect(track.x, track.y + track.height * _bagTop / rows, 3f, track.height * BagRows / rows), Gold);
                    }

                    Text(new Rect(22f, 517f, 408f, 15f), "Clique equipa  ·  Arraste move  ·  Botão direito larga  ·  C melhora", _tiny, Fade(Muted, 0.7f));
                }

                Release(over, under, new Rect(0f, 0f, PlateWidth, PlateHeight).Contains(mouse));
            }
            finally { GUI.EndGroup(); }

            if (!paint) return;
            if (_dragging)
            {
                var icon = Picture(_held, false);
                var at = e.mousePosition;
                if (icon != null) GUI.DrawTexture(new Rect(at.x - 26f, at.y - 26f, 52f, 52f), icon, ScaleMode.ScaleToFit, true);
                return;
            }

            if (_gearDrag) return;
            // The words stand beside the plate, over the game: they never hide what is being compared.
            var beside = new Vector2(plate.x - CardWidth - 8f, plate.y + pointer.y);
            Describe(told, over, beside);
        }

        /// <summary>One of the two tabs over the first box: its drawing, lit when it is in front, and a spark when something is there.</summary>
        private void Tab(Rect r, int place, Vector2 mouse, bool paint)
        {
            var e = Event.current;
            var front = _bowTab == (place == BowPlace);
            var hover = r.Contains(mouse) && !_gearDrag;
            if (hover && e.type == EventType.MouseDown && e.button == 0)
            {
                _bowTab = place == BowPlace;
                e.Use();
            }

            if (!paint) return;
            if (front)
            {
                Fill(new Rect(r.x + 1.5f, r.y + 1.5f, r.width - 3f, r.height - 1.5f), Fade(Gold, 0.13f));
                Fill(new Rect(r.x + 6f, r.yMax - 1.2f, r.width - 12f, 1.6f), Gold);
            }

            // Buttons, not the bottom of an empty place: the drawing over itself reads clearly.
            for (var i = front ? 4 : hover ? 3 : 2; i > 0; i--) Hollow(new Rect(r.x, r.y + 1f, r.width, r.height - 1f), place, 1f);
            if (Equipped(place).Any) _ink.Badge(HudInk.Mark.Diamond, new Rect(r.xMax - 8.5f, r.y + 3.5f, 5f, 5f), front ? Gold : Fade(Gold, 0.6f));
        }

        /// <summary>Captures: brings the weapon or the bow to the front of the first box.</summary>
        internal void GearTab(bool bow) => _bowTab = bow;

        /// <summary>One diamond for each sip a flask holds, bright while it is there. However many, they fit in the width.</summary>
        private void Sips(FlaskItem flask, float centre, float y, float size, float width)
        {
            var pitch = Mathf.Min(size * 1.42f, width / flask.Sips);
            size = Mathf.Min(size, pitch * 0.9f);
            var full = Color.Lerp(FlaskArt.Liquid(flask.Definition), Paper, 0.25f);
            for (var i = 0; i < flask.Sips; i++)
            {
                var pip = new Rect(centre + (i - (flask.Sips - 1) * 0.5f) * pitch - size * 0.5f, y - size * 0.5f, size, size);
                _ink.Badge(HudInk.Mark.Diamond, new Rect(pip.x - 1f, pip.y - 1f, size + 2f, size + 2f), Dark);
                var hue = i < flask.Charges ? full : (Color)new Color32(58, 78, 88, 255);
                _ink.Badge(HudInk.Mark.Diamond, pip, hue);
                if (i < flask.Charges) Fill(new Rect(pip.center.x - size * 0.21f, pip.center.y - size * 0.21f, size * 0.42f, size * 0.42f), hue);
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

        /// <summary>The item of another place that closes this one, if any.</summary>
        private GearItem Closing(int place) => place == SecondHand && Character.BothHandsTaken ? new GearItem(Character.Weapon)
            : place == (int)ArmorSlot.Legs && Character.LegsTaken ? new GearItem(Character.Body) : default;

        private bool Lifted(GearItem item) => _dragging && item.Is(_held);

        private void PlaceCell(Rect r, GearItem item, int place, bool hover)
        {
            var inner = new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f);
            var tall = place == MainHand || place == SecondHand || place == BowPlace;
            var closed = Closing(place);
            if (closed.Any)
            {
                // Both hands are on the other one, or the jumpsuit goes down to the feet: its shadow says that this place is closed.
                ItemCell(inner, closed, false, tall ? 6f : 4f, tall, 0.24f);
            }
            else if (item.Flask != null)
            {
                // The bottle, and under it the sips left.
                var strength = Lifted(item) ? 0.25f : 1f;
                ItemCell(inner, item, hover, 2f, true, strength, 9f);
                if (strength >= 1f) Sips(item.Flask, r.center.x, r.yMax - 7f, 6f, r.width - 5f);
            }
            else if (item.Any) ItemCell(inner, item, hover, tall ? 6f : 4f, tall, Lifted(item) ? 0.25f : 1f);
            else
            {
                Hollow(r, place >= LeftFlask ? FlaskHollow : place, hover ? 0.6f : 0.32f);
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

        private void ItemCell(Rect r, GearItem item, bool hover, float margin, bool tall, float strength, float foot = 0f)
        {
            var tint = LootBeam.ColorOf(item.Rarity);
            var common = item.Rarity == ItemRarity.Common;
            if (!common || hover) Fill(r, Fade(tint, (common ? 0.08f : hover ? 0.30f : 0.19f) * strength));
            if (!common || hover) Outline(r, Fade(hover ? Paper : tint, 0.75f * strength), 1f);
            var icon = Picture(item, tall);
            if (icon != null)
            {
                var prior = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, strength);
                GUI.DrawTexture(new Rect(r.x + margin, r.y + margin, r.width - 2f * margin, r.height - 2f * margin - foot), icon, ScaleMode.ScaleToFit, true);
                GUI.color = prior;
            }

            if (strength >= 1f && (item.Goods != null || item.Arrows != null) && (item.Goods != null ? Character.Count(item.Goods) : Character.Arrows) is var many && many > 1)
            {
                // Inked all round: white numbers also lie over white crystals.
                var at = new Rect(r.x, r.yMax - 15f, r.width - 3f, 14f);
                var number = many.ToString();
                for (var i = 0; i < 8; i++)
                    Text(new Rect(at.x + Mathf.Cos(i * Mathf.PI / 4f) * 1.3f, at.y + Mathf.Sin(i * Mathf.PI / 4f) * 1.3f, at.width, at.height), number, _lineValue, Dark);
                Text(at, number, _lineValue, Paper);
            }

            if (strength >= 1f && item.Flask != null && foot == 0f && !item.Flask.Full)
            {
                var level = new Rect(r.x + 3f, r.yMax - 5f, r.width - 6f, 2.5f);
                Fill(level, Dark);
                level.width *= item.Flask.Stored / item.Flask.Sips;
                Fill(level, FlaskArt.Liquid(item.Flask.Definition));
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
                DropItem(item, e.shift);
                return true;
            }

            if (e.button != 0) return false;
            _held = item;
            _heldPlace = place;
            _pressedAt = e.mousePosition;
            return false;
        }

        private void Release(int over, int cell, bool overPlates)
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
            else if (cell >= 0) Lay(item, from, cell);
            else if (!overPlates) DropItem(item, true);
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
                if (_figure != null) _figure.Yaw = Mathf.Repeat(_figure.Yaw + e.delta.x * 0.9f, 360f);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp) _gearDrag = false;
        }

        /// <summary>Lays an item on the ground; of a pile, only one unless it is to go whole.</summary>
        private void DropItem(GearItem item, bool pile)
        {
            // Arrows never leave the bag by hand: only the bow spends them.
            if (item.Arrows != null) return;
            var at = Character.transform.position + Character.transform.forward * 1.2f;
            if (item.Goods != null)
            {
                var amount = pile ? Character.Count(item.Goods) : 1;
                if (!Character.DiscardMaterial(item.Goods, amount)) return;
                var aside = Random.insideUnitCircle * 0.35f;
                MaterialPickup.Spawn(item.Goods, at + new Vector3(aside.x, 0f, aside.y), amount);
                return;
            }

            if (item.Weapon != null)
            {
                if (item.Weapon.Definition.Anchor) return;
                Character.RemoveWeapon(item.Weapon, $"Largou {item.Name}.");
                WeaponPickup.Spawn(item.Weapon, at);
                return;
            }

            if (item.Flask != null)
            {
                if (Character.DiscardFlask(item.Flask)) FlaskPickup.Spawn(item.Flask, at);
                return;
            }

            if (Character.DiscardArmor(item.Armor)) ArmorPickup.Spawn(item.Armor, at);
        }

        // ---------- Words ----------

        /// <summary>What the mouse is over: an item, with the one it would replace beside it, or an empty place.</summary>
        private void Describe(GearItem told, int place, Vector2 at)
        {
            var x = at.x;
            if (!told.Any)
            {
                if (place < 0 || Closing(place).Any) return;
                _card.Clear();
                _card.Add((place < MainHand ? Armor.SlotName((ArmorSlot)place) : place == MainHand ? "Arma" : place == SecondHand ? "Segunda mão" : place == BowPlace ? "Arco"
                    : place == LeftFlask ? "Frasco da esquerda" : "Frasco da direita", Gold, true));
                _card.Add((PlaceNotes[place], Muted, false));
                if (place >= LeftFlask) _card.Add(($"Tecla {Input.KeyOf(Domain.KeyLayout.LeftFlask + place - LeftFlask).Label} para beber.", Muted, false));
                Card(x, at.y, Gold);
                return;
            }

            if (place >= 0)
            {
                Tell(told, "Clique: guardar", null, default);
                Card(x, at.y, LootBeam.ColorOf(told.Rarity));
                return;
            }

            if (told.Goods != null || told.Arrows != null)
            {
                if (told.Goods != null) Tell(told.Goods);
                else TellArrows();
                Card(x, at.y, LootBeam.ColorOf(told.Rarity));
                return;
            }

            var goal = Goal(told, Event.current.shift);
            var worn = Equipped(goal);
            // With a jumpsuit on either side, what it takes off may be in another place.
            if (told.Armor != null && !worn.Any) foreach (var old in Character.ReplacedBy(told.Armor)) worn = new GearItem(old);
            var foot = goal == SecondHand ? "Clique: segunda mão" : told.Flask == null ? "Clique: equipar"
                : goal == RightFlask ? "Clique: pôr à direita" : "Clique: pôr à esquerda\nShift e clique: à direita";
            if (goal == MainHand && told.Weapon.Hands == 1 && Character.Weapon != null && Character.Weapon.Hands == 1) foot += "\nShift e clique: segunda mão";
            if (told.Weapon != null && !told.Weapon.IsUsable) foot = null;
            Tell(told, foot, null, worn);
            var card = Card(x, at.y, LootBeam.ColorOf(told.Rarity));
            if (!worn.Any) return;
            Tell(worn, null, "EQUIPADO AGORA", default);
            Card(card.x - CardWidth - 5f, card.y + 20f, LootBeam.ColorOf(worn.Rarity));
        }

        /// <summary>The item in words. With something already in its place, the main number says what would change.</summary>
        private void Tell(GearItem item, string foot, string head, GearItem worn)
        {
            _card.Clear();
            if (head != null) _card.Add((head, Muted, false));
            _card.Add((item.Name, LootBeam.ColorOf(item.Rarity), true));
            _card.Add(($"{TypeName(item)}  ·  {ItemTraits.RarityName(item.Rarity)}", Muted, false));
            if (item.Flask != null) Tell(item.Flask, worn.Flask);
            else if (item.Armor != null) Compare("Defesa", item.Armor.Defense, worn.Armor == null ? (int?)null : Armor.TotalDefense(Character.ReplacedBy(item.Armor).ToArray()));
            else if (item.Weapon.Kind == GearKind.Shield) Compare("Guarda", item.Weapon.Guard, worn.Weapon?.Kind == GearKind.Shield ? worn.Weapon.Guard : (int?)null);
            else if (item.Weapon.Definition.Channels) _card.Add(("Não desfere golpes: solta poderes", Paper, false));
            else Compare("Ataque", item.Weapon.Attack, worn.Weapon != null && worn.Weapon.Kind == item.Weapon.Kind ? worn.Weapon.Attack : (int?)null);
            if (item.Armor != null && item.Armor.IsJumpsuit) _card.Add(("Ocupa a blusa e a calça", Paper, false));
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
            if (item.Flask != null) _card.Add(("Só enche enquanto está em uso: com inimigos derrotados, ou inteiro em estátuas e fogueiras.", Muted, false));
            if (item.Weapon != null && !item.Weapon.Definition.Channels)
                _card.Add((item.Weapon.IsResting ? "Recarregando" : $"Durabilidade {item.Weapon.Durability:0} de {item.Weapon.MaxDurability:0}",
                    item.Weapon.BadlyDamaged ? Hot : Muted, false));
            if (foot != null) _card.Add((foot, Gold, false));
            if (head != null || !(ItemCraft.Next(item.Rarity) is ItemRarity next)) return;
            _card.Add(("", Muted, false));
            _card.Add(($"Tecla C: tornar {ItemTraits.RarityName(next)}", LootBeam.ColorOf(next), false));
            var power = item.Weapon != null ? ItemCraft.PowerOf(item.Weapon) : item.Armor != null ? ItemCraft.PowerOf(item.Armor) : ItemCraft.PowerOf(item.Flask);
            foreach (var (id, count) in ItemCraft.Cost(next, power))
            {
                var material = MaterialCatalog.Find(id);
                var have = Character.Count(material);
                _card.Add(($"{have}/{count} {material.Name}", have >= count ? Mint : Hot, false));
            }
        }

        /// <summary>What a sip does to this hero, how many there are and how they come back.</summary>
        private void Tell(FlaskItem flask, FlaskItem worn)
        {
            void Gives(string what, float value, float now)
            {
                if (value <= 0f) return;
                int points = Mathf.RoundToInt(value), delta = now > 0f ? points - Mathf.RoundToInt(now) : 0;
                _card.Add(($"Recupera {points} de {what} em {flask.Seconds:0.#} s" + (delta == 0 ? "" : $"   ({(delta > 0 ? "+" : "−")}{Mathf.Abs(delta)})"),
                    delta > 0 ? Mint : delta < 0 ? Hot : Paper, false));
            }

            Gives("vida", Character.LifeFrom(flask), worn != null ? Character.LifeFrom(worn) : 0f);
            Gives("mana", Character.ManaFrom(flask), worn != null ? Character.ManaFrom(worn) : 0f);
            _card.Add(($"{flask.Charges} de {flask.Sips} goles agora", flask.Charges == 0 ? Hot : Paper, false));
            _card.Add(($"Cada inimigo derrotado enche {flask.KillGain * 100f:0}% de um gole", Paper, false));
            if (flask.Traits?.Unique == null) _card.Add((flask.Definition.Note, Muted, false));
        }

        /// <summary>What a material is good for: the pot, the bench and the shops.</summary>
        private void Tell(MaterialDefinition goods)
        {
            var many = Character.Count(goods);
            _card.Clear();
            _card.Add((goods.Name, LootBeam.ColorOf(ItemRarity.Common), true));
            _card.Add((MaterialCatalog.CategoryName(goods.Category), Muted, false));
            _card.Add((many == 1 ? "1 na mochila" : $"{many} na mochila", Paper, false));
            if (goods.IsFood) _card.Add(("Cozinha: vira comida na panela", Paper, false));
            else if (!goods.Inedible) _card.Add(("Cozinha: entra em elixires", Paper, false));
            if (goods.Effect != FoodEffect.None) _card.Add(($"Efeito: {Cooking.EffectName(goods.Effect)}", Mint, false));
            if (goods.Id == ItemCraft.Rust || goods.Id == ItemCraft.Amber) _card.Add(("Melhora armas, roupas e frascos", Mint, false));
            if (goods.SellPrice > 0) _card.Add(($"Vale {goods.SellPrice} solares" + (many > 1 ? " cada" : ""), Paper, false));
            _card.Add((many > 1 ? "Botão direito: largar 1\nShift e botão direito: largar todos" : "Botão direito: largar", Gold, false));
        }

        private void TellArrows()
        {
            _card.Clear();
            _card.Add(("Flechas", LootBeam.ColorOf(ItemRarity.Common), true));
            _card.Add((Character.Arrows == 1 ? "1 na mochila" : $"{Character.Arrows} na mochila", Paper, false));
            _card.Add(("O arco usa as que houver aqui, uma por tiro.", Muted, false));
        }

        private static string TypeName(GearItem item)
        {
            if (item.Flask != null) return "Frasco";
            if (item.Armor != null) return item.Armor.KindName;
            switch (item.Weapon.Class)
            {
                case WeaponClass.OneHanded: return "Arma de uma mão";
                case WeaponClass.TwoHanded: return "Arma de duas mãos";
                case WeaponClass.Spear: return "Lança, duas mãos";
                case WeaponClass.Staff: return "Arma mágica, duas mãos";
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
