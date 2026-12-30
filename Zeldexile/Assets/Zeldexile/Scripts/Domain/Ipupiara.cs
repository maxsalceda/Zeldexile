using System;

namespace Zeldexile.Domain
{
    /// <summary>The blows the Ipupiara strikes with its feet on the ground. Each one is a clip of Tools/Ipupiara/ipu_anima.py.</summary>
    public enum DeepMove { Bite, Lunge, Tail, TailTwice }

    /// <summary>What it may choose to do next: one of its blows, or to go under the sand and come out somewhere else.</summary>
    public enum DeepPlan { Bite, Lunge, Tail, TailTwice, Ambush, Breach }

    /// <summary>One blow: its length, when it hurts (seconds of the clip), its power and the distances it is made for (m, from the middle of the body).</summary>
    public readonly struct DeepBlow
    {
        public readonly DeepMove Move;
        public readonly float Seconds, From, To, Power, Near, Far;

        public DeepBlow(DeepMove move, float seconds, float from, float to, float power, float near, float far)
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
    /// The Ipupiara, the man-eater of the sea that the first chronicles of the coast tell of, comes out of the water on the beach
    /// of the Mata da Juçara. It walks up to the edge of the sand, goes under it, and from then on nobody knows where it will come
    /// out. All its numbers: where it arrives, how long its clips take, how hard it hits and what it does next.
    /// </summary>
    public static class IpupiaraFight
    {
        // ---------------------------------------------------------------- places, in metres of the Mata da Juçara

        /// <summary>cds 455.34, -1292.19, 77.33, 92.5: where it rises out of the sea.</summary>
        public const float RiseU = 935.34f, RiseV = 747.81f, RiseYaw = 267.5f;
        /// <summary>cds 423.23, -1294.98, 78.82, 93.1: where it goes under the sand.</summary>
        public const float DiveU = 903.23f, DiveV = 745.02f, DiveYaw = 266.9f;
        /// <summary>The deep water it waits in, and where it goes back to.</summary>
        public const float HomeU = 985f, HomeV = 752f;
        /// <summary>The open sand it fights on. It never comes out of the ground beyond it.</summary>
        public const float ArenaU = 893f, ArenaV = 747f, Arena = 26f;
        /// <summary>Whoever steps on the sand this near to where it dives wakes it; whoever goes farther than Leash from the middle has fled.</summary>
        public const float Notice = 36f, Leash = 46f;
        /// <summary>Highest and lowest ground it stands on, over the sea (m): neither up the dune nor out of its depth.</summary>
        public const float Highest = 4.4f, Deepest = 1.15f;

        // ---------------------------------------------------------------- its clips (ipu_anima.py, clipes.json)

        /// <summary>Metres from the snout to the tip of the tail.</summary>
        public const float Length = 9f;
        public const float WalkSpeed = 1.9f, RunSpeed = 7.4f, SwimSpeed = 6.5f, TurnSpeed = 52f;
        public const float WalkSeconds = 1.1667f, RunSeconds = 0.6333f;
        public const float RoarSeconds = 3.4f, RoarAt = 0.92f;
        /// <summary>Going under: when the claws break the sand, when nothing is left outside, and how far ahead of it the hole is (m).</summary>
        public const float DiveSeconds = 1.9f, DiveBreaks = 0.98f, DiveGone = 1.72f, DiveAhead = 3.6f;
        /// <summary>Coming out: when the sand bursts, when the jaws shut, when it lands, and how far behind the landing the hole is (m).</summary>
        public const float BurstSeconds = 2.6f, BurstBreaks = 0.2f, BurstSnaps = 0.5f, BurstLands = 1.46f, BurstBehind = 4.6f;
        /// <summary>The great leap out of the sand: the same times, and the roar that ends it.</summary>
        public const float BreachSeconds = 3.5f, BreachBreaks = 0.24f, BreachLands = 1.92f, BreachRoars = 2.55f, BreachBehind = 7.95f;
        /// <summary>The lunge covers ground between these two moments.</summary>
        public const float LungeLeaves = 0.7f, LungeLands = 1.1f, LungeFarthest = 6.2f, LungeMouth = 3.9f;
        public const float DeathSeconds = 4.2f, DeathFalls = 2.3f;

        private static readonly DeepBlow[] Blows =
        {
            new DeepBlow(DeepMove.Bite, 1.73f, 0.60f, 0.84f, 1.0f, 3.2f, 5.9f),
            new DeepBlow(DeepMove.Lunge, 1.9f, 0.82f, 1.18f, 1.2f, 5.6f, 10.4f),
            new DeepBlow(DeepMove.Tail, 2.03f, 0.64f, 1.26f, 0.9f, 0f, 5.6f),
            new DeepBlow(DeepMove.TailTwice, 2.5f, 0.64f, 1.68f, 0.9f, 0f, 5.6f)
        };

        public static DeepBlow Blow(DeepMove move) => Blows[(int)move];

        // ---------------------------------------------------------------- how hard

        /// <summary>Coming out of the ground under him, the wave of its great landing, and being fallen upon.</summary>
        public const float BurstPower = 1.15f, WavePower = 0.6f, CrushPower = 0.8f;
        /// <summary>How near the hole he has to be to go up with the sand (m), and how fast he is thrown up and on (m/s).</summary>
        public const float BurstReach = 2.3f, ThrowUp = 12.2f, ThrowOn = 6.4f;
        /// <summary>The ring of sand of the great landing: metres a second, and how far it runs.</summary>
        public const float RingSpeed = 11f, RingReach = 10.5f;
        /// <summary>Blows it takes before it falls dazed, how long it stays so, and what a perfect guard counts for.</summary>
        public const float Poise = 100f, DazedSeconds = 5f, GuardShakes = 34f;

        public static int AttackOf(DeepMove move, int attack) => Strength(attack, Blow(move).Power);
        public static int Strength(int attack, float power) => Math.Max(1, (int)Math.Round(attack * power));

        // ---------------------------------------------------------------- under the sand

        /// <summary>How fast it swims under the sand (m/s), calm and furious. A hero at a run is slower; one who turns gains ground.</summary>
        public static float TunnelSpeed(bool furious) => furious ? 11f : 9f;
        /// <summary>
        /// Seconds from the first tremor under his feet to the burst. The place is settled <see cref="Settles"/> before the end:
        /// from then on it comes out there, wherever he is.
        /// </summary>
        public static float Trembles(bool furious) => furious ? 0.95f : 1.2f;
        public const float Settles = 0.42f;
        /// <summary>How fast the tremor keeps up with him until it settles (m/s): slower than a run.</summary>
        public const float TremorSpeed = 4.6f;
        /// <summary>The tremor before the great leap. It comes from the side, to be seen.</summary>
        public const float BreachTrembles = 0.85f;
        /// <summary>How far from him it lands (m), from its middle: near enough to feel it, not on him.</summary>
        public const float BreachStops = 6.8f;

        /// <summary>How long it fights over the ground before it wants to go under again (s).</summary>
        public static float Patience(bool furious) => furious ? 9f : 14f;

        /// <summary>
        /// What next. <paramref name="angle"/> is how far he is from straight ahead (degrees, 0 to 180); <paramref name="above"/>, the
        /// seconds since it last came out of the sand. Null: get nearer or turn first.
        /// </summary>
        public static DeepPlan? Choose(float distance, float angle, DeepPlan? last, float above, bool furious, double roll)
        {
            if (above > Patience(furious) || above > 5f && distance > 12f)
                return last == DeepPlan.Breach || roll < 0.62 ? DeepPlan.Ambush : DeepPlan.Breach;
            // Beside or behind it only the tail reaches.
            if (distance <= Blow(DeepMove.Tail).Far && (angle > 60f || distance < Blow(DeepMove.Bite).Near)) return Spin(furious, roll);
            if (angle < 22f && distance <= Blow(DeepMove.Bite).Far)
                return last == DeepPlan.Bite ? roll < 0.3 ? DeepPlan.Bite : Spin(furious, roll) : roll < 0.7 ? DeepPlan.Bite : Spin(furious, roll);
            // Never two lunges running: after one it comes on foot, to bite.
            var lunge = Blow(DeepMove.Lunge);
            if (angle < 14f && distance >= lunge.Near && distance <= lunge.Far && last != DeepPlan.Lunge) return DeepPlan.Lunge;
            return null;
        }

        private static DeepPlan Spin(bool furious, double roll) => furious && roll * 10 % 1 < 0.55 ? DeepPlan.TailTwice : DeepPlan.Tail;

        public static DeepMove? MoveOf(DeepPlan plan) => plan < DeepPlan.Ambush ? (DeepMove)(int)plan : (DeepMove?)null;

        /// <summary>Whether a point of the region lies on the sand it fights on.</summary>
        public static bool InArena(double u, double v, double margin = 0) => (u - ArenaU) * (u - ArenaU) + (v - ArenaV) * (v - ArenaV) <= (Arena - margin) * (Arena - margin);
    }
}
