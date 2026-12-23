using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// A place of the world as people write it, in meters from the milestone zero (the middle of the Central Bridge).
    /// Same axes as FiveM: X = east is positive, Y = north is positive, Z = altitude (100 on the bridge's deck),
    /// H = heading, 0 to 360 counterclockwise (0 north, 90 west, 180 south, 270 east), the opposite of the engine's yaw.
    /// Z and H may be left out: without Z a thing stands on the ground.
    /// </summary>
    public readonly struct Cds
    {
        public readonly float X, Y;
        public readonly float? Z, H;

        public Cds(float x, float y, float? z = null, float? h = null)
        {
            X = x;
            Y = y;
            Z = z;
            H = h.HasValue ? Wrap(h.Value) : (float?)null;
        }

        private static float Wrap(float degrees)
        {
            var turn = degrees % 360f;
            if (turn < 0f) turn += 360f;
            return turn >= 360f ? 0f : turn;
        }

        private static readonly Regex Vector = new Regex(@"^\s*vec(?:tor)?[234]?\s*\(", RegexOptions.IgnoreCase);
        private static readonly Regex Number = new Regex(@"^[+-]?(\d+(\.\d*)?|\.\d+)$");

        /// <summary>
        /// Reads "x,y", "x,y,z" or "x,y,z,h", also with spaces or semicolons between the numbers or inside
        /// vector3(...) / vector4(...). The decimal mark is the point.
        /// </summary>
        public static bool TryParse(string text, out Cds cds)
        {
            cds = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var inner = Vector.Replace(text, "").Trim().TrimEnd(')');
            // "1,,2" is a mistake, not two numbers; "1, 2" and "1 2" are two.
            var parts = Regex.Split(inner.Trim(), @"\s*[,;]\s*|\s+");
            if (parts.Length < 2 || parts.Length > 4) return false;
            var n = new float[parts.Length];
            for (var i = 0; i < n.Length; i++)
                if (!Number.IsMatch(parts[i]) ||
                    !float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]) || Math.Abs(n[i]) > 1e6f) return false;
            cds = new Cds(n[0], n[1], n.Length > 2 ? n[2] : (float?)null, n.Length > 3 ? n[3] : (float?)null);
            return true;
        }

        private static string Text(float v, string format)
        {
            var s = v.ToString(format, CultureInfo.InvariantCulture);
            return s == "-0.00" ? "0.00" : s;
        }

        /// <summary>"12.50, -3.00, 101.20, 35.0", ready to be pasted back.</summary>
        public override string ToString()
        {
            var text = Text(X, "0.00") + ", " + Text(Y, "0.00");
            if (!Z.HasValue) return text;
            text += ", " + Text(Z.Value, "0.00");
            if (!H.HasValue) return text;
            var h = Text(H.Value, "0.0");
            return text + ", " + (h == "360.0" ? "0.0" : h);
        }
    }

    /// <summary>
    /// The one place that ties the written coordinates to the engine's axes (X east, Y up, Z north). These numbers
    /// are frozen: every coordinate ever written down depends on them. New regions grow around the milestone and
    /// never move it; RegionTests keeps the Central Bridge on it.
    /// </summary>
    public static class WorldCoords
    {
        /// <summary>Engine position of the milestone: the middle of the Central Bridge, on its planks.</summary>
        public const float ZeroEast = 480f, ZeroUp = 27.1916f, ZeroNorth = 540f;
        /// <summary>Altitude of the milestone, so that lower lands still have positive altitudes.</summary>
        public const float ZeroAltitude = 100f;

        public static Cds FromEngine(float x, float y, float z, float yaw) =>
            new Cds(x - ZeroEast, z - ZeroNorth, y - ZeroUp + ZeroAltitude, -yaw);

        public static float EngineX(Cds c) => c.X + ZeroEast;
        public static float EngineZ(Cds c) => c.Y + ZeroNorth;
        public static float EngineY(float altitude) => altitude - ZeroAltitude + ZeroUp;
        /// <summary>Engine yaw, clockwise from north, of a written heading.</summary>
        public static float EngineYaw(float heading) => (360f - heading) % 360f;
    }
}
