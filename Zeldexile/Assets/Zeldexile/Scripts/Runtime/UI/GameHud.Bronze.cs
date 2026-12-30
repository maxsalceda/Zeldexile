using UnityEngine;
using UnityEngine.InputSystem;
using Zeldexile.Domain;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Sheet = Zeldexile.UI.BronzeSheet;

namespace Zeldexile.UI
{
    // What stays on the screen during the game, all at the lower left: a round map with the way of the sun and the heat on its
    // rim, the flasks in circles, life, mana and vigour in thin bars. A diver also sees his air.
    // Places are in points of a screen of 1080 lines, as in Tools/HUD/bronze.html.
    public sealed partial class GameHud
    {
        // The middle of the map, its radius, and the radius of the bands around it.
        private const float MapX = 176f, MapY = 892f, MapRadius = 112f, BandRadius = 128f;
        // Meters of ground from the middle of the map to its rim.
        private const float MapReach = 80f;
        // The way of the sun and the scale of the heat, in degrees clockwise from the east, as painted on the dial.
        private const float WayFrom = 152f, WayTo = 246f, HeatTop = -58f, HeatStep = 15.5f;
        private const float CircleX = 352f, CircleY = 950f, CirclePitch = 65f;

        /// <summary>Room taken at the lower left: up to the top of the map, up to the top of the circles, and to the right end of the bars.</summary>
        private const float MapHeight = 332f * Sheet.Unit, BeltTop = 166f * Sheet.Unit, GaugeRight = 736f * Sheet.Unit;
        private const float MapRight = 384f * Sheet.Unit;

        private BronzeSheet _bronze;
        private RenderTexture _ground;
        private float _groundShown;
        private float _lifeGhost = 1f, _manaGhost = 1f, _vigourGhost = 1f;

        private static readonly Color WardLight = new Color32(132, 238, 255, 255);
        private static readonly Color RingOff = new Color32(91, 81, 82, 255);

        private Rect OnGauge(float x, float y, float w, float h) =>
            new Rect(x * Sheet.Unit, _height + (y - 1080f) * Sheet.Unit, w * Sheet.Unit, h * Sheet.Unit);

        /// <summary>A piece by its middle, in points of the screen.</summary>
        private void At(Rect piece, float x, float y, Color tint, float size = 1f) =>
            _bronze.Centred(piece, x * Sheet.Unit, _height + (y - 1080f) * Sheet.Unit, tint, size);

        /// <summary>A piece turned around its own middle.</summary>
        private void Turned(Rect piece, float x, float y, float degrees, Color tint)
        {
            var before = GUI.matrix;
            GUI.matrix = before * Matrix4x4.TRS(new Vector3(x * Sheet.Unit, _height + (y - 1080f) * Sheet.Unit, 0f), Quaternion.Euler(0f, 0f, degrees), Vector3.one);
            _bronze.Centred(piece, 0f, 0f, tint);
            GUI.matrix = before;
        }

        private static Vector2 OnRim(float radius, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(MapX + radius * Mathf.Cos(a), MapY + radius * Mathf.Sin(a));
        }

        // ---------- the round map ----------

        /// <summary>The ground is copied after the hero has moved, outside the drawing of the HUD.</summary>
        private void CopyGround()
        {
            if (Map == null || Character == null || _hidden || _scale <= 0f) return;
            int side = Mathf.Clamp(Mathf.CeilToInt(2f * MapRadius * Sheet.Unit * _scale), 64, 1024);
            if (_ground != null && _ground.width != side)
            {
                _ground.Release();
                Destroy(_ground);
                _ground = null;
            }
            if (_ground == null)
                _ground = new RenderTexture(side, side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Mapa redondo", wrapMode = TextureWrapMode.Clamp };
            // The painting is large: while it comes from the disc the map is dark, then the ground rises softly.
            if (Map.Copy(Character.transform.position, MapReach, _ground)) _groundShown = Mathf.MoveTowards(_groundShown, 1f, Time.unscaledDeltaTime * 2f);
        }

        private void DrawRoundMap()
        {
            var disc = OnGauge(MapX - MapRadius, MapY - MapRadius, 2f * MapRadius, 2f * MapRadius);
            GUI.DrawTexture(disc, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.04f, 0.10f, 0.12f, 0.92f), 0f, disc.width * 0.5f);
            if (_groundShown > 0f && _ground != null)
                GUI.DrawTexture(disc, _ground, ScaleMode.StretchToFill, true, 0f, new Color(0.74f, 0.74f, 0.76f, 0.94f * _groundShown), 0f, disc.width * 0.5f);
            if (ViewCamera != null)
            {
                // Looking straight down, the right of the view still tells the north.
                var view = ViewCamera.transform;
                var look = view.forward;
                if (look.x * look.x + look.z * look.z < 1e-6f) look = Vector3.Cross(view.right, Vector3.up);
                Turned(Sheet.Sight, MapX, MapY, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, Color.white);
            }
            _bronze.Draw(Sheet.Dial, OnGauge(MapX - 144f, MapY - 144f, 288f, 288f), Color.white);
            Turned(Sheet.Hero, MapX, MapY, Character.transform.eulerAngles.y, Color.white);

            var sky = AtmosphereController.Current;
            if (sky != null) DrawWay(sky.Clock);
            if (Climate != null) DrawHeat();
        }

        /// <summary>The sun climbs the left of the rim from dawn to dusk, the moon from dusk to dawn; beside them, the nights left to the Blood Moon.</summary>
        private void DrawWay(GameClock clock)
        {
            float degrees = Mathf.Lerp(WayFrom, WayTo, clock.SunCycle * 2f % 1f);
            var here = OnRim(BandRadius, degrees);
            // The way rises all along, so a level cut under the disc of the sun is enough to show only what is gone.
            float cut = here.y - (MapY - 130f);
            var gone = Sheet.Way;
            _bronze.Draw(new Rect(gone.x, gone.y + cut, gone.width, gone.height - cut), OnGauge(MapX - 144f, here.y, gone.width, gone.height - cut),
                clock.IsDay ? new Color32(240, 197, 102, 255) : new Color32(158, 178, 222, 255));
            At(clock.IsDay ? Sheet.Sun : Sheet.Moon, here.x, here.y, Color.white);

            // The night belongs to the day it began in; the red one is the last of five.
            int tonight = Mathf.Max(0, clock.Hour < GameClock.DayStartHour ? clock.Day - 1 : clock.Day) % BloodMoon.PeriodDays;
            for (int i = 0; i < BloodMoon.PeriodDays; i++)
            {
                var p = OnRim(BandRadius + 16f, 205f + i * 8.2f);
                At(Sheet.Phase(i == BloodMoon.PeriodDays - 1 ? 3 : i < tonight ? 0 : i == tonight ? 1 : 2), p.x, p.y, Color.white, 0.82f);
            }
        }

        // Where the colours of the heat change: they are the same limits that hurt.
        private static readonly float[] HeatMarks =
        {
            Temperature.SevereHotThreshold + 10f, Temperature.SevereHotThreshold, Temperature.HotThreshold, 20f,
            Temperature.ColdThreshold, Temperature.SevereColdThreshold, Temperature.SevereColdThreshold - 10f
        };

        private int _degrees = int.MinValue;
        private string _reading;

        private void DrawHeat()
        {
            float now = Mathf.Clamp(Climate.Celsius, HeatMarks[6] + 0.5f, HeatMarks[0] - 0.5f);
            int band = 0;
            while (band < 5 && now < HeatMarks[band + 1]) band++;
            float degrees = HeatTop + HeatStep * (band + Mathf.InverseLerp(HeatMarks[band], HeatMarks[band + 1], now));
            var p = OnRim(BandRadius + 11f, degrees);
            var tint = Climate.InDanger ? Climate.ColdLevel > 0 ? Blue : Hot : Color.white;
            // The mark is painted pointing down: at the top of the rim it looks to the middle.
            Turned(Sheet.Heat, p.x, p.y, degrees + 90f, tint);
            if (_degrees != Mathf.RoundToInt(Climate.Celsius))
            {
                _degrees = Mathf.RoundToInt(Climate.Celsius);
                _reading = (_degrees < 0 ? "−" : "") + Mathf.Abs(_degrees) + "°";
            }
            _bronze.Write(_reading, (MapX + 156f) * Sheet.Unit, _height + (MapY - 40f - 1080f) * Sheet.Unit, 0.6f, tint);
        }

        // ---------- flasks ----------

        /// <summary>Part of the ring of a circle, in degrees clockwise from the top.</summary>
        private void Arc(float x, float y, float from, float to, Color tint)
        {
            const float wedge = 30f, sliver = 6f;
            if (to - from < sliver) return;
            bool wide = to - from >= wedge;
            float step = wide ? wedge : sliver;
            var piece = wide ? Sheet.Wedge : Sheet.Sliver;
            for (float a = from; a < to - step; a += step - 0.5f) Turned(piece, x, y, a, tint);
            Turned(piece, x, y, to - step, tint);
        }

        private void DrawCircles()
        {
            float x = CircleX;
            for (int place = 0; place < 2; place++, x += CirclePitch) DrawSips(x, Character.Belt(place));
        }

        /// <summary>A flask, with one part of the ring for each sip; an empty place keeps only the shadow of a bottle.</summary>
        private void DrawSips(float x, FlaskItem flask)
        {
            At(Sheet.Socket, x, CircleY, Color.white);
            var glass = OnGauge(x - 13f, CircleY - 20f, 26f, 39f);
            if (flask == null)
            {
                At(Sheet.Ring, x, CircleY, RingOff);
                _vitals.DrawEmptyFlask(glass);
                return;
            }
            float glow = flask.ActiveNormalized, each = 360f / flask.Sips;
            _vitals.DrawFlask(glass, flask.Definition.Shape, flask.Stored / flask.Sips, FlaskArt.Liquid(flask.Definition), glow, flask.Charges > 0 || glow > 0f ? 1f : 0.55f);
            for (int i = 0; i < flask.Sips; i++)
                Arc(x, CircleY, i * each + 4f, (i + 1) * each - 4f, i < flask.Charges ? Color.white : RingOff);
        }

        // ---------- life, mana, vigour ----------

        /// <summary>One bar in its frame. The enamel ends in a bright point, which closes the frame when the bar is whole.</summary>
        private void Bar(Rect frame, float x, float y, float length, float h, float strip, float level, ref float ghost, Color trail, Color tint)
        {
            _bronze.Draw(frame, OnGauge(x - 12f, y - 12f, frame.width, frame.height), Color.white);
            level = Mathf.Clamp01(level);
            ghost = Mathf.Max(level, Mathf.MoveTowards(ghost, level, Player.PlayerInputReader.PresentationDelta * 0.45f));
            float point = h * 0.5f, body = Mathf.Max(0f, (length + point) * level - point);
            float late = Mathf.Min(length, length * ghost);
            if (ghost > level + 0.004f && late > body) Fill(OnGauge(x + body, y, late - body, h), trail);
            if (level <= 0f) return;
            if (body > 0f) _bronze.Draw(new Rect(0f, strip, body, h), OnGauge(x, y, body, h), tint);
            _bronze.Draw(new Rect(level > 0.995f ? 416f : 400f, strip, point + 1f, h), OnGauge(x + body, y, point + 1f, h), tint);
        }

        private void DrawGauge()
        {
            _bronze ??= new BronzeSheet();
            _bronze.Draw(Sheet.Shade, OnGauge(-190f, 730f, 1010f, 440f), Fade(Color.white, 0.7f));
            DrawRoundMap();
            var health = Character.Health;
            var mana = Character.Mana;
            var vigour = Character.Stamina;

            const float left = 325f, lifeTop = 995f, lifeLong = 392f, lifeHigh = 12f, thinTop = 1017f, thinLong = 188f, thinHigh = 6f, right = 529f;
            float life = health.Max > 0f ? Mathf.Clamp01(health.Current / health.Max) : 0f;
            Bar(Sheet.LifeFrame, left, lifeTop, lifeLong, lifeHigh, 460f, life, ref _lifeGhost, new Color32(246, 196, 160, 235), Color.white);
            if (life <= 0.3f && !health.IsDead)
                Fill(OnGauge(left, lifeTop, lifeLong, lifeHigh), new Color(0.85f, 0.12f, 0.08f, 0.09f + 0.07f * Mathf.Sin(Time.unscaledTime * 4f)));
            // Points above the life of the hero: gold, along the foot of the bar. A shield of energy: a thread of light along its top.
            void Thread(float y, float part, Color color)
            {
                float w = lifeLong * Mathf.Clamp01(part);
                Fill(OnGauge(left, y, w, 3.6f), new Color(0.05f, 0.04f, 0.06f, 0.85f));
                Fill(OnGauge(left, y + 0.6f, Mathf.Max(0f, w - 1f), 2.4f), color);
            }
            if (health.Temporary > 0f) Thread(lifeTop + lifeHigh - 3.6f, health.Temporary / Mathf.Max(1f, health.Max), Gold);
            var ward = health.Ward;
            if (ward.Max > 0f && ward.Current > 0f)
                Thread(lifeTop, ward.Current / ward.Max, ward.Recharging
                    ? Color.Lerp(WardLight, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f)) : WardLight);

            Bar(Sheet.ThinFrame, left, thinTop, thinLong, thinHigh, 480f, mana.Normalized, ref _manaGhost, new Color32(190, 222, 244, 220), Color.white);
            Bar(Sheet.ThinFrame, right, thinTop, thinLong, thinHigh, 492f, vigour.Normalized, ref _vigourGhost, new Color32(240, 226, 190, 200),
                vigour.Exhausted ? new Color(1f, 0.50f, 0.42f) : Color.white);
            // Spent: the part still to fill stays warm, without a pulse, until the bar is whole and he may trot and run again.
            if (vigour.Exhausted)
            {
                float done = thinLong * vigour.Normalized;
                Fill(OnGauge(right + done, thinTop, thinLong - done, thinHigh), new Color(0.80f, 0.20f, 0.12f, 0.34f));
            }
            if (vigour.Temporary > 0f)
                Fill(OnGauge(right, thinTop, thinLong * Mathf.Clamp01(vigour.Temporary / vigour.Max), 2.4f), new Color32(255, 240, 180, 255));
        }

        // ---------- words over the circles ----------

        private float _statusRight = MapRight;

        /// <summary>What the hero feels now, only while it lasts: the Blood Moon, the danger of the air, the fire near, the dish he ate. Spent stamina has no words: its bar says it.</summary>
        private void DrawStatus()
        {
            _statusRight = MapRight;
            float x = 396f * Sheet.Unit, y = _height - BeltTop - 21f;
            void Line(string text, Color color)
            {
                float w = Measure(text, _action) + 2f;
                StruckText(new Rect(x, y, w, 18f), text, _action, color);
                _statusRight = Mathf.Max(_statusRight, x + w + 10f);
                y -= 19f;
            }
            if (Character.ActiveEffect != FoodEffect.None)
            {
                int seconds = Mathf.CeilToInt(Character.EffectRemaining);
                if (seconds != _effectSeconds || _effect != Character.ActiveEffect || _effectLevel != Character.ActiveEffectLevel)
                {
                    _effect = Character.ActiveEffect;
                    _effectLevel = Character.ActiveEffectLevel;
                    _effectSeconds = seconds;
                    _effectText = $"{Cooking.EffectName(_effect)} {_effectLevel}    {seconds / 60}:{seconds % 60:00}";
                }
                Line(_effectText, Mint);
            }
            if (Climate != null && Climate.InDanger) Line(Climate.ColdLevel > 0 ? "Congelando!" : "Calor demais!", Climate.ColdLevel > 0 ? Blue : Hot);
            else if (Climate != null && Climate.NearFire) Line("Perto do fogo", Gold);
            var sky = AtmosphereController.Current;
            if (sky != null && sky.IsBloodMoonNight) Line("Lua de Sangue", Hot);
        }

        // ---------- the bow and the water ----------

        private int _arrows = -1;
        private string _arrowText;

        /// <summary>The arrows left, beside the sight and only while the bow is raised; red when there is none.</summary>
        private void DrawArrowsLeft()
        {
            _bronze ??= new BronzeSheet();
            if (_arrows != Character.Arrows)
            {
                _arrows = Character.Arrows;
                _arrowText = _arrows.ToString();
            }
            var tint = _arrows > 0 ? Color.white : Hot;
            float x = _width * 0.5f + 30f, y = _height * 0.5f + 24f;
            _bronze.Centred(Sheet.Shaft, x, y, tint);
            _bronze.Write(_arrowText, x + 13f, y + 7f, 0.74f, tint);
        }

        private float _breathShown;

        /// <summary>The diver's air, under him: it closes to the middle, and warms when little is left.</summary>
        private void DrawBreath()
        {
            if (Motor == null) return;
            _bronze ??= new BronzeSheet();
            var air = Motor.Breath;
            _breathShown = Mathf.MoveTowards(_breathShown, Motor.Diving || !air.IsFull ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (_breathShown <= 0f) return;
            float k = Sheet.Unit, x = _width * 0.5f, y = Mathf.Min(_height * 0.746f, PromptTop - 28f);
            var plain = Fade(Color.white, _breathShown);
            var tint = air.Low ? Color.Lerp(new Color(1f, 0.42f, 0.34f), Color.white, 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f)) : Color.white;
            tint = Fade(tint, _breathShown);
            _bronze.Draw(Sheet.Breath, new Rect(x - 154f * k, y - 32f * k, 308f * k, 52f * k), plain);
            float half = 124f * Mathf.Clamp01(air.Air);
            if (half < 1f) return;
            float body = Mathf.Max(0f, half - 6f);
            if (body > 0f) _bronze.Draw(new Rect(132f - body, 356f, body * 2f, 8f), new Rect(x - body * k, y - 4.1f * k, body * 2f * k, 8.2f * k), tint);
            float tip = Mathf.Min(10f, half);
            _bronze.Draw(Sheet.AirLeft, new Rect(x - half * k, y - 4.1f * k, tip * k, 8.2f * k), tint);
            _bronze.Draw(Sheet.AirRight, new Rect(x + (half - tip) * k, y - 4.1f * k, tip * k, 8.2f * k), tint);
        }

    }
}
