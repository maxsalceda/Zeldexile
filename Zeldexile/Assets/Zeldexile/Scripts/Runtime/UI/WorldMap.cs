using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Zeldexile.Domain.Regions;

namespace Zeldexile.UI
{
    /// <summary>
    /// The travelling map: every region of the world atlas that has a painted sheet (Resources/World/Maps, made by
    /// Tools/Mapa), laid on one paper in world coordinates. A new region appears here by existing; where nothing was
    /// built yet there is only paper and mist. GameHud owns the key, the cursor and the moment to draw.
    /// </summary>
    public sealed class WorldMap
    {
        /// <summary>Order of the cells in icones.png.</summary>
        private enum Icon { Lookout, Tree, Falls, Bridge, Ruins, Camp, Traveller, Sight, Tavern, House, Cave, None }

        private sealed class Sheet
        {
            public RegionData Region;
            public ResourceRequest Art;
            public Rect Ground;
            public Texture2D Picture => Art.asset as Texture2D;
        }

        private struct Place
        {
            public Vector2 At;
            public string Name, Note;
            public Icon Icon;
            /// <summary>Height, in meters, of the drawing the place already has in the painting; 0 without one.</summary>
            public float Painted;
            public bool Water;
            /// <summary>Streams are written along their course; 0 for everything else.</summary>
            public float Turn;
            /// <summary>The straight stretch of a stream that carries its name.</summary>
            public Vector2 Along;
        }

        /// <summary>Meters painted around each region, where its edge dissolves (MARGIN in pintar_mapa.py).</summary>
        private const float Margin = 48f;
        private const string Folder = "World/Maps/";
        private const float PaperMeters = 560f;

        private static readonly Color Ink = new Color32(52, 38, 28, 255);
        private static readonly Color Halo = new Color32(252, 241, 211, 255);
        private static readonly Color Deep = new Color32(20, 66, 88, 255);
        private static readonly Color Foam = new Color32(222, 247, 243, 255);
        private static readonly Color Faded = new Color32(124, 96, 62, 205);
        private static readonly Color Cream = new Color32(255, 249, 233, 255);
        private static readonly Color Gold = new Color32(255, 214, 137, 255);

        private readonly WorldAtlas _atlas;
        private readonly List<Sheet> _sheets = new List<Sheet>();
        private readonly List<Place> _places = new List<Place>();
        private readonly List<Vector3> _mist = new List<Vector3>();
        private readonly List<Vector2> _unknown = new List<Vector2>();
        private readonly List<Rect> _taken = new List<Rect>();
        private static readonly float[] Slides = { 0f, 0.14f, -0.14f, 0.28f, -0.28f };
        private readonly Vector2[] _spots = new Vector2[4];
        private readonly ResourceRequest _paper, _clouds, _rose, _icons, _rim;
        private readonly GUIContent _content = new GUIContent();
        private Rect _world;
        private GUIStyle _name, _water, _wide, _title, _biome, _keys;

        private Vector2 _center, _wantedCenter;
        private float _scale, _wantedScale, _open, _clock;
        private Vector2 _pointer;
        private bool _dragging;

        /// <summary>World point (X, Z) in the middle of the screen, and screen pixels per meter.</summary>
        public Vector2 Center => _center;
        public float Scale => _scale;
        public bool Ready => _sheets.TrueForAll(s => s.Art.isDone) && _paper.isDone && _clouds.isDone && _rose.isDone && _icons.isDone && _rim.isDone;
        public int SheetCount => _sheets.FindAll(s => s.Picture != null).Count;
        public int PlaceCount => _places.Count;

        private static float Unit => Mathf.Min(Screen.width / 1600f, Screen.height / 900f);

        public WorldMap(WorldAtlas atlas)
        {
            _atlas = atlas;
            _paper = Load("papel");
            _clouds = Load("nuvens");
            _rose = Load("rosa");
            _icons = Load("icones");
            _rim = Load("borda");
            foreach (var region in atlas.Regions)
            {
                var ground = new Rect(region.originX, region.originZ, region.sizeU, region.sizeV);
                _world = _sheets.Count == 0 ? ground : Rect.MinMaxRect(Mathf.Min(_world.xMin, ground.xMin), Mathf.Min(_world.yMin, ground.yMin),
                    Mathf.Max(_world.xMax, ground.xMax), Mathf.Max(_world.yMax, ground.yMax));
                _sheets.Add(new Sheet { Region = region, Art = Load(region.id), Ground = ground });
                // The HUD shows this ground from the first moment.
                _sheets[_sheets.Count - 1].Art.priority = 50;
                Gather(region);
            }

            // Places with a seal claim their names before the plain ones.
            _places.Sort((a, b) => a.Water != b.Water ? b.Water.CompareTo(a.Water)
                : a.Icon != b.Icon ? a.Icon.CompareTo(b.Icon) : string.CompareOrdinal(a.Name, b.Name));
            // Around a sea there is only more sea.
            foreach (var sheet in _sheets) if (sheet.Region.lake == null || !sheet.Region.lake.sea) Unknown(sheet.Ground);
            Mist();
        }

        private static ResourceRequest Load(string name) => Resources.LoadAsync<Texture2D>(Folder + name);

        // ---------------------------------------------------------------- content

        private void Gather(RegionData region)
        {
            var origin = new Vector2(region.originX, region.originZ);
            foreach (var mark in region.landmarks)
                _places.Add(new Place { At = origin + new Vector2(mark.u, mark.v), Name = mark.name, Note = mark.note, Icon = IconOf(mark.kind), Painted = Drawing(mark.kind) });
            foreach (var poi in region.pois)
            {
                var at = origin + new Vector2(poi.u, poi.v);
                // A ruin standing on a rock already names that spot.
                if (_places.Exists(p => (p.At - at).sqrMagnitude < 144f)) continue;
                _places.Add(new Place { At = at, Name = poi.name, Note = poi.note, Icon = IconOf(poi.kind), Painted = Drawing(poi.kind) });
            }

            if (region.lake?.shore != null && region.lake.shore.Length > 2)
                _places.Add(new Place { At = origin + (region.lake.sea ? Offing(region) : Centroid(region.lake.shore)), Name = region.lake.name, Water = true, Icon = Icon.None });
            foreach (var range in region.ranges) GatherRange(region, range, origin);
            foreach (var stream in region.streams)
            {
                // The name of a brook would give away the closed cleft it comes through.
                if (System.Array.Exists(region.ranges, range => System.Array.Exists(range.clefts, cleft => !HasRoad(region, cleft) &&
                        System.Array.Exists(stream.points, p => new Polyline(cleft.points).Nearest(new P2(p.u, p.v), out _) < cleft.floor)))) continue;
                // Written along the longest straight stretch of the water.
                var best = 0f;
                var place = new Place { Name = stream.name, Water = true, Icon = Icon.None };
                for (var i = 1; i < stream.points.Length; i++)
                {
                    var a = new Vector2(stream.points[i - 1].u, stream.points[i - 1].v);
                    var b = new Vector2(stream.points[i].u, stream.points[i].v);
                    if ((b - a).sqrMagnitude <= best) continue;
                    best = (b - a).sqrMagnitude;
                    place.At = origin + (a + b) * 0.5f;
                    var east = b.x >= a.x ? b - a : a - b;
                    place.Along = east;
                    place.Turn = -Mathf.Atan2(east.y, east.x) * Mathf.Rad2Deg;
                }

                if (Mathf.Abs(place.Turn) < 1f) place.Turn = 1f;
                if (best > 0f) _places.Add(place);
            }
        }

        /// <summary>A range is named once, over its longest closed stretch, and so are the clefts a road goes through. A cleft
        /// without a road is for whoever finds it: the map keeps quiet about it.</summary>
        private void GatherRange(RegionData region, RangeData range, Vector2 origin)
        {
            var cuts = new List<float> { 0f };
            foreach (var cleft in range.clefts)
            {
                var middle = cleft.points[cleft.points.Length / 2];
                cuts.Add(middle.u);
                if (HasRoad(region, cleft))
                    _places.Add(new Place { At = origin + new Vector2(middle.u, middle.v), Name = cleft.name, Icon = Icon.None });
            }

            cuts.Add(region.sizeU);
            cuts.Sort();
            var best = 1;
            for (var k = 2; k < cuts.Count; k++) if (cuts[k] - cuts[k - 1] > cuts[best] - cuts[best - 1]) best = k;
            var u = (cuts[best] + cuts[best - 1]) * 0.5f;
            var line = new Polyline(range.points);
            line.Nearest(new P2(u, range.points[0].v), out var along);
            var at = line.At(along, out _);
            _places.Add(new Place { At = origin + new Vector2(at.u, at.v), Name = range.name, Icon = Icon.None });
        }

        private static bool HasRoad(RegionData region, CleftData cleft)
        {
            var middle = cleft.points[cleft.points.Length / 2];
            return System.Array.Exists(region.paths, path => System.Array.Exists(path.points, q => P2.Distance(q, middle) < 3f));
        }

        /// <summary>Open water far from every shore, near the middle of the region: where a sea is written.</summary>
        private static Vector2 Offing(RegionData region)
        {
            var best = float.MinValue;
            var at = Vector2.zero;
            for (var v = 60f; v < region.sizeV - 60f; v += 20f)
            for (var u = 60f; u <= region.sizeU - 60f; u += 20f)
            {
                var out_ = -Polygon.SignedDistance(region.lake.shore, new P2(u, v)) - 0.6f * Mathf.Abs(u - region.sizeU * 0.5f) - Mathf.Max(0f, 130f - v);
                if (out_ <= best) continue;
                best = out_;
                at = new Vector2(u, v);
            }

            return at;
        }

        private static Icon IconOf(string kind)
        {
            switch (kind)
            {
                case "mirante": return Icon.Lookout;
                case "arvore_ancia": return Icon.Tree;
                case "cachoeira": return Icon.Falls;
                case "ponte": return Icon.Bridge;
                case "ruinas":
                case "sete_sinos": return Icon.Ruins;
                case "taberna": return Icon.Tavern;
                case "casarao":
                case "paiol": return Icon.House;
                case "gruta": return Icon.Cave;
                case "acampamento": return Icon.Camp;
                default: return Icon.None;
            }
        }

        private static Vector2 Centroid(P2[] outline)
        {
            float area = 0f, x = 0f, y = 0f;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                var cross = P2.Cross(outline[j], outline[i]);
                area += cross;
                x += (outline[j].u + outline[i].u) * cross;
                y += (outline[j].v + outline[i].v) * cross;
            }

            return new Vector2(x, y) / (3f * area);
        }

        private void Unknown(Rect ground)
        {
            foreach (var side in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                var p = ground.center + Vector2.Scale(side, ground.size * 0.5f + new Vector2(255f, 170f));
                var built = _atlas.RegionAt(_atlas.Grid.SectorAt(p.x, p.y)) != null;
                if (!built && !_unknown.Exists(q => (q - p).sqrMagnitude < 90000f)) _unknown.Add(p);
            }
        }

        private void Mist()
        {
            const float cell = 235f;
            for (var j = -5; j < Mathf.CeilToInt(_world.height / cell) + 5; j++)
            for (var i = -8; i < Mathf.CeilToInt(_world.width / cell) + 8; i++)
            {
                if (RegionMath.Hash01(71, i, j) < 0.2f) continue;
                var p = _world.min + new Vector2(i + 0.15f + 0.7f * RegionMath.Hash01(72, i, j), j + 0.15f + 0.7f * RegionMath.Hash01(73, i, j)) * cell;
                // Mist stays off the painted ground and off what is written on the paper.
                if (_sheets.Exists(s => Away(s.Ground, p) < 120f) ||
                    _unknown.Exists(q => Mathf.Abs(q.x - p.x) < 215f && Mathf.Abs(q.y - p.y) < 85f)) continue;
                _mist.Add(new Vector3(p.x, p.y, 105f + 75f * RegionMath.Hash01(74, i, j)));
            }
        }

        private static float Away(Rect r, Vector2 p) => new Vector2(Mathf.Max(0f, Mathf.Max(r.xMin - p.x, p.x - r.xMax)),
            Mathf.Max(0f, Mathf.Max(r.yMin - p.y, p.y - r.yMax))).magnitude;

        // ---------------------------------------------------------------- view

        /// <summary>Opens on the whole region the traveller is in.</summary>
        public void Open(Vector3 traveller)
        {
            var sheet = SheetAt(traveller);
            _center = _wantedCenter = sheet.Ground.center;
            _scale = _wantedScale = Fit(sheet.Ground);
            _open = 0f;
            _dragging = false;
        }

        /// <summary>The sheet of the ground a point is on, or the nearest one.</summary>
        private Sheet SheetAt(Vector3 p)
        {
            var at = new Vector2(p.x, p.z);
            var best = _sheets[0];
            foreach (var sheet in _sheets) if (Away(sheet.Ground, at) < Away(best.Ground, at)) best = sheet;
            return best;
        }

        private static float Fit(Rect ground) => Mathf.Min(Screen.height * 0.94f / (ground.height + 2f * Margin),
            Screen.width * 0.94f / (ground.width + 2f * Margin));

        /// <summary>Moves the view: wheel or +/- zoom, drag, WASD or stick travel, space returns to the traveller.</summary>
        public void Tick(Vector3 traveller, float dt)
        {
            _clock += dt;
            _open = Mathf.MoveTowards(_open, 1f, dt * 4.5f);
            var mouse = Mouse.current;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            var travel = Vector2.zero;
            var steady = 0f;
            if (mouse != null)
            {
                var pointer = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame) _dragging = true;
                else if (!mouse.leftButton.isPressed) _dragging = false;
                else if (_dragging) _center = _wantedCenter = _center - (pointer - _pointer) / _scale;
                _pointer = pointer;
                var wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f) Zoom(Mathf.Abs(wheel) > 10f ? wheel / 120f : wheel, pointer - Middle);
            }

            if (keys != null)
            {
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) travel.x -= 1f;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) travel.x += 1f;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) travel.y -= 1f;
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) travel.y += 1f;
                if (keys.equalsKey.isPressed || keys.numpadPlusKey.isPressed) steady += 1f;
                if (keys.minusKey.isPressed || keys.numpadMinusKey.isPressed) steady -= 1f;
                if (keys.spaceKey.wasPressedThisFrame) Find(traveller);
            }

            if (pad != null)
            {
                travel += pad.leftStick.ReadValue();
                steady += pad.rightStick.ReadValue().y;
                if (pad.buttonSouth.wasPressedThisFrame) Find(traveller);
            }

            if (Mathf.Abs(steady) > 0.1f) Zoom(steady * dt * 6f, Vector2.zero);
            _wantedCenter = Hold(_wantedCenter + Vector2.ClampMagnitude(travel, 1f) * (620f * Unit * dt / _scale), _wantedScale);
            var ease = 1f - Mathf.Exp(-14f * dt);
            _scale = Mathf.Lerp(_scale, _wantedScale, ease);
            _center = Hold(Vector2.Lerp(_center, _wantedCenter, ease), _scale);
        }

        private static Vector2 Middle => new Vector2(Screen.width, Screen.height) * 0.5f;

        /// <summary>One notch of zoom around a point of the screen, in pixels from its middle (up is positive).</summary>
        public void Zoom(float notches, Vector2 anchor)
        {
            var next = Mathf.Clamp(_wantedScale * Mathf.Pow(1.22f, notches), Fit(_world), 3.4f * Mathf.Max(Unit, 0.5f));
            _wantedCenter = Hold(_wantedCenter + anchor / _wantedScale - anchor / next, next);
            _wantedScale = next;
        }

        private void Find(Vector3 traveller)
        {
            _wantedScale = Mathf.Max(_wantedScale, 1.9f * Unit);
            _wantedCenter = Hold(new Vector2(traveller.x, traveller.z), _wantedScale);
        }

        /// <summary>Keeps the view on the world; a side that fits whole stays centered.</summary>
        private Vector2 Hold(Vector2 center, float scale)
        {
            var half = Middle / scale;
            return new Vector2(Hold(center.x, _world.xMin, _world.xMax, half.x), Hold(center.y, _world.yMin, _world.yMax, half.y));
        }

        private static float Hold(float c, float min, float max, float half)
        {
            min -= Margin + 20f;
            max += Margin + 20f;
            return max - min <= 2f * half ? (min + max) * 0.5f : Mathf.Clamp(c, min + half, max - half);
        }

        /// <summary>World point (X, Z) to pixels from the top left of the screen.</summary>
        public Vector2 ToScreen(Vector2 p) =>
            new Vector2(Middle.x + (p.x - _center.x) * _scale, Middle.y - (p.y - _center.y) * _scale);

        /// <summary>Copies the painted ground around the traveller, north up, for the round map of the HUD. False while it loads.</summary>
        internal bool Copy(Vector3 traveller, float reach, RenderTexture onto)
        {
            var sheet = SheetAt(traveller);
            if (!sheet.Art.isDone || sheet.Picture == null) return false;
            float wide = sheet.Ground.width + 2f * Margin, tall = sheet.Ground.height + 2f * Margin;
            var scale = new Vector2(2f * reach / wide, 2f * reach / tall);
            var corner = new Vector2((traveller.x - reach - sheet.Ground.xMin + Margin) / wide, (traveller.z - reach - sheet.Ground.yMin + Margin) / tall);
            var before = RenderTexture.active;
            Graphics.Blit(sheet.Picture, onto, scale, corner);
            foreach (var other in _sheets)
            {
                // Beyond a shared border the ground of the neighbour covers the torn margin.
                var ground = other.Ground;
                if (other == sheet || !other.Art.isDone || other.Picture == null || !ground.Overlaps(new Rect(traveller.x - reach, traveller.z - reach, 2f * reach, 2f * reach))) continue;
                RenderTexture.active = onto;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, onto.width, onto.height, 0f);
                var unit = onto.width / (2f * reach);
                float across = ground.width + 2f * Margin, along = ground.height + 2f * Margin;
                Graphics.DrawTexture(new Rect((ground.xMin - traveller.x + reach) * unit, (traveller.z + reach - ground.yMax) * unit, ground.width * unit, ground.height * unit),
                    other.Picture, new Rect(Margin / across, Margin / along, ground.width / across, ground.height / along), 0, 0, 0, 0);
                GL.PopMatrix();
            }
            RenderTexture.active = before;
            return true;
        }

        // ---------------------------------------------------------------- drawing

        private static GUIStyle Letter(Font font, FontStyle style)
        {
            var letter = new GUIStyle
            {
                font = font, fontStyle = style, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow, wordWrap = false, richText = true
            };
            letter.normal.textColor = Color.white;
            return letter;
        }

        /// <summary>Repaints the whole screen, in raw pixels.</summary>
        internal void Draw(HudInk ink, Transform traveller, Camera view)
        {
            if (_name == null)
            {
                var serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman" }, 32);
                _name = Letter(serif, FontStyle.Bold);
                _water = Letter(serif, FontStyle.BoldAndItalic);
                _wide = Letter(serif, FontStyle.BoldAndItalic);
                _title = Letter(serif, FontStyle.Bold);
                _biome = Letter(serif, FontStyle.Italic);
                _keys = Letter(GUI.skin.font, FontStyle.Normal);
            }

            float w = Screen.width, h = Screen.height;
            var unit = Mathf.Max(Unit, 0.45f);
            var shown = Mathf.SmoothStep(0f, 1f, _open);
            var tint = GUI.color;
            var full = new Rect(0f, 0f, w, h);
            if (!Ready)
            {
                GUI.color = new Color(0.89f, 0.82f, 0.65f, shown);
                GUI.DrawTexture(full, Texture2D.whiteTexture);
                GUI.color = tint;
                return;
            }

            GUI.color = new Color(1f, 1f, 1f, shown);
            var corner = _center - Middle / _scale;
            GUI.DrawTextureWithTexCoords(full, (Texture2D)_paper.asset,
                new Rect(corner.x / PaperMeters, corner.y / PaperMeters, w / _scale / PaperMeters, h / _scale / PaperMeters));
            foreach (var p in _unknown) Write("Terras por descobrir", ToScreen(p), _biome, 21f * unit * Grow(0.35f), Faded, Color.clear);
            foreach (var sheet in _sheets) DrawSheet(sheet, Margin);
            // Where regions touch, the ground of one covers the torn margin of the other.
            if (_sheets.Count > 1)
                foreach (var sheet in _sheets) DrawSheet(sheet, 0f);
            DrawMist(full, shown);
            GUI.color = new Color(1f, 1f, 1f, shown);
            DrawPlaces(unit, full, traveller, view, out var touched, out var seal);

            GUI.DrawTexture(full, (Texture2D)_rim.asset);
            var rose = 172f * unit;
            GUI.DrawTexture(new Rect(26f * unit, h - rose - 24f * unit, rose, rose), (Texture2D)_rose.asset);
            DrawPlates(ink, unit, w, h, traveller);
            if (touched >= 0) DrawNote(ink, _places[touched], seal, unit, full);
            GUI.color = tint;
        }

        /// <summary>Signs grow more slowly than the ground they stand on. A square region that fills the screen gives the measure,
        /// so that a longer sheet changes nothing for the others.</summary>
        private float Grow(float share) => Mathf.Pow(_scale / Fit(Usual), share);
        private static readonly Rect Usual = new Rect(0f, 0f, 1000f, 1000f);

        private void DrawSheet(Sheet sheet, float margin)
        {
            var art = sheet.Picture;
            if (art == null) return;
            var ground = sheet.Ground;
            var corner = ToScreen(new Vector2(ground.xMin - margin, ground.yMax + margin));
            var wide = ground.width + 2f * Margin;
            var tall = ground.height + 2f * Margin;
            var cut = Margin - margin;
            GUI.DrawTextureWithTexCoords(new Rect(corner.x, corner.y, (ground.width + 2f * margin) * _scale, (ground.height + 2f * margin) * _scale),
                art, Rect.MinMaxRect(cut / wide, cut / tall, 1f - cut / wide, 1f - cut / tall));
        }

        /// <summary>Height, in meters, of the drawing a place already has in the painting (pintar_mapa.py); 0 without one.</summary>
        private static float Drawing(string kind)
        {
            switch (kind)
            {
                case "arvore_ancia": return 66f;
                case "sete_sinos": return 44f;
                case "gruta": return 27f;
                case "taberna":
                case "casarao": return 25f;
                case "ruinas":
                case "acampamento":
                case "paiol": return 24f;
                default: return 0f;
            }
        }

        /// <summary>A seal sits over the middle of the drawing it stands for.</summary>
        private Vector2 SealAt(Place p) => ToScreen(p.At + new Vector2(0f, p.Painted * 0.36f));

        private void DrawMist(Rect full, float shown)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.8f * shown);
            for (var i = 0; i < _mist.Count; i++)
            {
                var m = _mist[i];
                var at = ToScreen(new Vector2(m.x + Mathf.Sin(_clock * 0.11f + i * 1.7f) * 9f, m.y));
                var r = Around(at, m.z * _scale, m.z * 0.5f * _scale);
                if (r.Overlaps(full)) GUI.DrawTextureWithTexCoords(r, (Texture2D)_clouds.asset, new Rect(0f, i % 3 / 3f, 1f, 1f / 3f));
            }
        }

        private void DrawPlaces(float unit, Rect full, Transform traveller, Camera view, out int touched, out float seal)
        {
            seal = 33f * unit * Mathf.Min(1.4f, Grow(0.3f));
            _taken.Clear();
            var you = Vector2.zero;
            if (traveller != null)
            {
                you = ToScreen(new Vector2(traveller.position.x, traveller.position.z));
                _taken.Add(Around(you, 30f * unit, 30f * unit));
            }

            touched = -1;
            var pointer = new Vector2(_pointer.x, full.height - _pointer.y);
            for (var i = 0; i < _places.Count; i++)
            {
                if (_places[i].Icon == Icon.None) continue;
                var at = SealAt(_places[i]);
                _taken.Add(Around(at, seal, seal));
                if (!full.Overlaps(Around(at, seal, seal))) continue;
                if (!_dragging && (pointer - at).sqrMagnitude < seal * seal * 0.25f) touched = i;
                var size = touched == i ? seal * 1.16f : seal;
                // Close enough, the painting speaks for itself.
                if (_places[i].Painted * _scale < seal) Cell(_places[i].Icon, Around(at, size, size));
            }

            foreach (var p in _places)
            {
                var at = p.Water ? ToScreen(p.At) : SealAt(p);
                if (!full.Contains(at)) continue;
                if (p.Water) WriteWater(p, at, unit);
                else WriteName(p, at, unit, seal);
            }

            if (traveller != null) DrawTraveller(you, unit, traveller, view);
        }

        private void WriteWater(Place p, Vector2 at, float unit)
        {
            var size = (p.Turn == 0f ? 25f : 13.5f) * unit * Grow(0.4f);
            if (p.Turn == 0f)
            {
                Write(p.Name, at, _water, size, Foam, Deep);
                _taken.Add(Around(at, Width(p.Name, _water, size), size));
                return;
            }

            // Streams are named once there is room along them.
            if (Grow(1f) < 1.5f) return;
            var course = new Vector2(p.Along.x, -p.Along.y) * _scale;
            var run = course.normalized;
            var half = Width(p.Name, _water, size) * 0.5f;
            var lift = new Vector2(run.y, -run.x) * (6f * _scale + size * 0.5f);
            foreach (var slide in Slides)
            {
                var middle = at + course * slide + lift;
                var free = true;
                for (var i = -3; i <= 3 && free; i++)
                {
                    var box = Around(middle + run * (half * i / 3f), size, size);
                    free = !_taken.Exists(t => t.Overlaps(box));
                }

                if (!free) continue;
                for (var i = -3; i <= 3; i++) _taken.Add(Around(middle + run * (half * i / 3f), size, size));
                var matrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(p.Turn, middle);
                Write(p.Name, middle, _water, size, Deep, Halo);
                GUI.matrix = matrix;
                return;
            }
        }

        /// <summary>The name goes where there is room around its place; with none, it waits for a closer look.</summary>
        private void WriteName(Place p, Vector2 at, float unit, float seal)
        {
            var sealed_ = p.Icon != Icon.None;
            var style = sealed_ ? _name : _wide;
            var size = (sealed_ ? 14.5f : 13f) * unit * Mathf.Min(1.45f, Grow(0.28f));
            var wide = Width(p.Name, style, size) + 6f * unit;
            var tall = size * 1.25f;
            var gap = sealed_ ? seal * 0.5f + size * 0.68f : size * 1.3f;
            var aside = sealed_ ? (seal + wide) * 0.5f + 1f : 0f;
            _spots[0] = sealed_ ? new Vector2(0f, gap) : Vector2.zero;
            _spots[1] = new Vector2(0f, -gap);
            _spots[2] = sealed_ ? new Vector2(aside, 0f) : new Vector2(0f, gap);
            _spots[3] = new Vector2(-aside, 0f);
            foreach (var spot in _spots)
            {
                var box = Around(at + spot, wide, tall);
                var free = true;
                foreach (var t in _taken)
                    if (t.Overlaps(box)) free = false;
                if (!free) continue;
                _taken.Add(box);
                Write(p.Name, at + spot, style, size, Ink, Halo);
                return;
            }
        }

        private void DrawTraveller(Vector2 at, float unit, Transform traveller, Camera view)
        {
            var matrix = GUI.matrix;
            if (view != null)
            {
                var look = view.transform.forward;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, at);
                Cell(Icon.Sight, Around(at, 168f * unit, 168f * unit));
                GUI.matrix = matrix;
            }

            GUIUtility.RotateAroundPivot(traveller.eulerAngles.y, at);
            var size = (42f + 3f * Mathf.Sin(_clock * 3.2f)) * unit;
            Cell(Icon.Traveller, Around(at, size, size));
            GUI.matrix = matrix;
        }

        private void DrawNote(HudInk ink, Place p, float seal, float unit, Rect full)
        {
            var at = SealAt(p);
            var noted = !string.IsNullOrEmpty(p.Note);
            float title = 17f * unit, body = 14f * unit;
            var wide = Mathf.Max(Width(p.Name, _title, title), noted ? Width(p.Note, _biome, body) : 0f) + 44f * unit;
            var tall = (noted ? 62f : 40f) * unit;
            var box = new Rect(Mathf.Clamp(at.x - wide * 0.5f, 8f, full.width - wide - 8f), at.y - seal * 0.7f - tall, wide, tall);
            if (box.y < 8f) box.y = at.y + seal * 0.7f;
            ink.Panel(box);
            Write(p.Name, new Vector2(box.center.x, box.y + 20f * unit), _title, title, Gold, Color.clear);
            if (noted) Write(p.Note, new Vector2(box.center.x, box.y + 42f * unit), _biome, body, Cream, Color.clear);
        }

        private const string Help = "<color=#ffdc96><b>Roda</b></color>  aproximar      <color=#ffdc96><b>Arrastar</b></color>  mover      "
            + "<color=#ffdc96><b>Espaço</b></color>  onde estou      <color=#ffdc96><b>M</b></color>  fechar";
        private static readonly float[] Measures = { 50f, 100f, 200f, 500f, 1000f, 2000f };

        private void DrawPlates(HudInk ink, float unit, float w, float h, Transform traveller)
        {
            var region = (traveller != null ? SheetAt(traveller.position) : _sheets[0]).Region;
            var big = 25f * unit;
            var card = new Rect(26f * unit, 24f * unit, Mathf.Max(Width(region.name, _title, big) + 64f * unit, 250f * unit), 76f * unit);
            ink.Panel(card);
            Write(region.name, new Vector2(card.center.x, card.y + 28f * unit), _title, big, Gold, Color.clear);
            if (!string.IsNullOrEmpty(region.biome))
                Write("Bioma: " + region.biome, new Vector2(card.center.x, card.y + 54f * unit), _biome, 15f * unit, Cream, Color.clear);

            var size = 14f * unit;
            var room = Width(Help, _keys, size) + 44f * unit;
            var strip = new Rect(w - room - 26f * unit, h - 62f * unit, room, 38f * unit);
            ink.Panel(strip);
            Write(Help, strip.center, _keys, size, Cream, Color.clear);

            // A measure of the ground, in round steps.
            var meters = 25f;
            foreach (var step in Measures)
                if (step * _scale <= 190f * unit) meters = step;
            var bar = new Rect(w - 34f * unit - meters * _scale, strip.y - 24f * unit, meters * _scale, 5f * unit);
            Fill(new Rect(bar.x - 1.5f * unit, bar.y - 1.5f * unit, bar.width + 3f * unit, bar.height + 3f * unit), Ink);
            for (var i = 0; i < 4; i++)
                Fill(new Rect(bar.x + bar.width * i / 4f, bar.y, bar.width / 4f, bar.height), i % 2 == 0 ? Halo : new Color32(168, 92, 44, 255));
            Write(meters >= 1000f ? $"{meters / 1000f:0} km" : $"{meters:0} m", new Vector2(bar.center.x, bar.y - 13f * unit), _name, 13f * unit, Ink, Halo);
        }

        private static Rect Around(Vector2 p, float w, float h) => new Rect(p.x - w * 0.5f, p.y - h * 0.5f, w, h);

        private void Cell(Icon icon, Rect r) =>
            GUI.DrawTextureWithTexCoords(r, (Texture2D)_icons.asset, new Rect((int)icon % 4 * 0.25f, 0.75f - (int)icon / 4 * 0.25f, 0.25f, 0.25f));

        private static void Fill(Rect r, Color color)
        {
            var prior = GUI.color;
            color.a *= prior.a;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prior;
        }

        private float Width(string text, GUIStyle style, float size)
        {
            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            _content.text = text;
            return style.CalcSize(_content).x;
        }

        /// <summary>Text centered on a point, with an optional halo so it reads over the painting.</summary>
        private void Write(string text, Vector2 at, GUIStyle style, float size, Color color, Color halo)
        {
            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            _content.text = text;
            var prior = GUI.color;
            var r = Around(at, 4f, 4f);
            if (halo.a > 0f)
            {
                var reach = Mathf.Max(1f, size * 0.085f);
                GUI.color = new Color(halo.r, halo.g, halo.b, prior.a * 0.8f);
                for (var i = 0; i < 8; i++)
                {
                    var a = i * Mathf.PI / 4f;
                    GUI.Label(new Rect(r.x + Mathf.Cos(a) * reach, r.y + Mathf.Sin(a) * reach, r.width, r.height), _content, style);
                }
            }

            GUI.color = new Color(color.r, color.g, color.b, color.a * prior.a);
            GUI.Label(r, _content, style);
            GUI.color = prior;
        }
    }
}
