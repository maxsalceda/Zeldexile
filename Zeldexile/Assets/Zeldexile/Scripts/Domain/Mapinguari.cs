using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>The blows of the Mapinguari. Each one is a clip of Tools/Mapinguari/map_anima.py.</summary>
    public enum GiantMove { Cut, CutBack, Spin, Overhead, Thrust, Bash, Stomp }

    /// <summary>One blow: its length, when it hurts (seconds of the clip), its power and the distances it is made for (m).</summary>
    public readonly struct GiantBlow
    {
        public readonly GiantMove Move;
        public readonly float Seconds, From, To, Power, Near, Far;

        public GiantBlow(GiantMove move, float seconds, float from, float to, float power, float near, float far)
        {
            Move = move;
            Seconds = seconds;
            From = from;
            To = to;
            Power = power;
            Near = near;
            Far = far;
        }
    }

    /// <summary>
    /// The Mapinguari, one-eyed giant of the forest tales, guards the top of the northern mesa. Slow and very strong: long
    /// wind-ups, few blows, and each cut of the sword ends an ordinary hero. It attacks whoever comes, weak or strong.
    /// </summary>
    public static class MapinguariFight
    {
        public const float Scale = 3.2f;
        /// <summary>Home on the northern mesa, in the region's own metres.</summary>
        public const float HomeU = 558f, HomeV = 922f, HomeYaw = 188f, Clearing = 15f;
        /// <summary>The flat top of the mesa: the giant never steps out of it.</summary>
        public const float WestU = 529f, EastU = 595f, SouthV = 894f, NorthV = 940f;
        /// <summary>Who comes this near is noticed; who goes farther than Leash from its home has fled.</summary>
        public const float Notice = 26f, Leash = 52f;
        private static readonly GiantBlow[] Blows =
        {
            new GiantBlow(GiantMove.Cut, 2.1f, 0.96f, 1.34f, 1.0f, 2.4f, 6.6f),
            new GiantBlow(GiantMove.CutBack, 1.9f, 0.70f, 1.00f, 0.9f, 2.4f, 6.6f),
            new GiantBlow(GiantMove.Spin, 2.6f, 0.92f, 1.64f, 1.1f, 2.0f, 6.4f),
            new GiantBlow(GiantMove.Overhead, 2.8f, 1.22f, 1.42f, 1.5f, 3.0f, 7.2f),
            new GiantBlow(GiantMove.Thrust, 2.3f, 0.94f, 1.24f, 1.2f, 4.0f, 8.0f),
            new GiantBlow(GiantMove.Bash, 1.6f, 0.60f, 0.92f, 0.8f, 0f, 4.0f),
            new GiantBlow(GiantMove.Stomp, 2.0f, 1.02f, 1.08f, 0.7f, 0f, 5.0f)
        };

        /// <summary>What a cut of the sword takes at the very least, whatever the hero wears.</summary>
        public const int SwordLeast = 300;
        /// <summary>The ray is a channel: life it takes for each second it stays on him, in small sips.</summary>
        public const float RayPerSecond = 30f, RaySip = 3f;

        /// <summary>
        /// Whoever pulls at the sword while it lives gets one ray, from the eye straight to him: it always finds him and nothing he
        /// has holds it. Seconds the eye takes to fill, the ray takes to end him, and the light takes to go.
        /// </summary>
        public const float DoomWarning = 0.55f, DoomBurn = 0.22f, DoomFade = 0.4f;

        public static bool IsSword(GiantMove move) => move != GiantMove.Bash && move != GiantMove.Stomp;

        /// <summary>The attack that leaves at least SwordLeast after the armor, for the blows of the blade.</summary>
        public static int AttackOf(GiantMove move, int attack, int defense)
        {
            var strength = (int)Math.Round(attack * Blow(move).Power);
            return IsSword(move) ? Math.Max(strength, SwordLeast + Math.Max(0, defense)) : strength;
        }

        public static GiantBlow Blow(GiantMove move) => Blows[(int)move];

        /// <summary>The blow for this distance; behind it only the spin and the stomp reach. Never the same twice in a row.</summary>
        public static GiantMove? Choose(float distance, bool behind, GiantMove? last, double roll)
        {
            var fit = new List<GiantMove>();
            foreach (var blow in Blows)
            {
                if (blow.Move == GiantMove.CutBack || blow.Move == last) continue;
                if (distance < blow.Near || distance > blow.Far) continue;
                if (behind && blow.Move != GiantMove.Spin && blow.Move != GiantMove.Stomp) continue;
                fit.Add(blow.Move);
            }

            if (fit.Count == 0) return null;
            return fit[Math.Min(fit.Count - 1, (int)(roll * fit.Count))];
        }

        // ---------------------------------------------------------------- words

        private static readonly string[] Greeting =
        {
            "Quem subiu na minha mesa? Vai descer em pedaços!",
            "Isso é uma arma ou um palito de dente?",
            "Um graveto com pernas! Hah! Venha, que eu acabo rápido.",
            "Já pisei em formiga que batia mais forte.",
            "Hmm... {Esse|Essa} tem cheiro de batalha. Venha!",
            "Está fazendo sombra no meu sol, bichinho."
        };

        public const string Furious = "Chega! Agora o meu olho vai te ver por inteiro!";
        public const string Fled = "Fugiu. Todos fogem.";
        public const string Theft = "Larga! Ela só sai daí por cima do meu corpo!";
        public const string Won = "Virou adubo de capim.";
        public const string Fallen = "A pedra... enfim... descansa.";

        public static string Greet(int turn) => Greeting[Math.Abs(turn) % Greeting.Length];
    }

    /// <summary>The ways the rays of the eye sweep the mesa: one circle, a circle that opens and closes, two that cross.</summary>
    public enum PrismDance { Sweep, Spiral, Cross }

    /// <summary>
    /// The red ray leaves the eye split like light in a prism: a cone of rays that turns around a thicker one, and the whole
    /// circle sweeps the ground from one side to the other and back. Each figure is fixed, so it can be learned: a foot is
    /// given by an angle from the giant's front and a distance from it. "aim" is how far away the middle of the sweep falls.
    /// </summary>
    public static class PrismPattern
    {
        public const float Seconds = 6.4f, Nearest = 3f, Farthest = 27f;
        /// <summary>The middle of the sweep follows the hero's distance between these (m), at this speed (m/s).</summary>
        public const float NearAim = 7.5f, FarAim = 20f, AimSpeed = 2.5f;
        /// <summary>How far to each side it sweeps (degrees) and how many turns the circle makes meanwhile.</summary>
        public const float Side = 40f, Turns = 3f;
        public const int Most = 12;

        public static int Rays(PrismDance dance, bool furious) => dance == PrismDance.Cross ? furious ? 12 : 10 : furious ? 11 : 9;

        /// <summary>The thick rays run through the middle of a circle; the others turn around it.</summary>
        public static bool IsMiddle(PrismDance dance, int i, int n) => i == 0 || dance == PrismDance.Cross && i == n / 2;

        /// <summary>Where the sweep is, in degrees to the right of the giant's front: from one side to the other and back.</summary>
        public static float Sweep(float k) => -Side * (float)Math.Cos(2.0 * Math.PI * Math.Max(0f, Math.Min(1f, k)));

        /// <summary>Foot of ray <paramref name="i"/> of <paramref name="n"/> at <paramref name="k"/> (0 to 1).</summary>
        public static void Foot(PrismDance dance, int i, int n, float k, float aim, out float angle, out float radius)
        {
            k = Math.Max(0f, Math.Min(1f, k));
            aim = Math.Max(NearAim, Math.Min(FarAim, aim));
            var second = dance == PrismDance.Cross && i >= n / 2;
            var side = Sweep(k) * (second ? -1f : 1f) * Math.PI / 180.0;
            double x = Math.Sin(side) * aim, z = Math.Cos(side) * aim;
            if (!IsMiddle(dance, i, n))
            {
                var wide = dance == PrismDance.Cross ? 2.6 : dance == PrismDance.Spiral ? 3.4 - 1.6 * Math.Cos(4.0 * Math.PI * k) : 3.6;
                wide = Math.Min(wide, aim - Nearest);
                var around = dance == PrismDance.Cross ? n / 2 - 1 : n - 1;
                var place = dance == PrismDance.Cross ? i % (n / 2) - 1 : i - 1;
                var turn = 2.0 * Math.PI * (place / (double)around + Turns * k * (second ? -1f : 1f));
                x += wide * Math.Sin(turn);
                z += wide * Math.Cos(turn);
            }

            angle = (float)(Math.Atan2(x, z) * 180.0 / Math.PI);
            radius = (float)Math.Sqrt(x * x + z * z);
        }
    }
}
