namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// The offering somebody leaves at the crossroads of the Vila dos Pomareiros: it is there from dusk to dawn, its candles
    /// burning, and by day there is no trace of it. The place is the one the owner gave, in written coordinates.
    /// </summary>
    public static class OfferingSite
    {
        public const string Region = "vale_inicial";
        public static readonly Cds Place = new Cds(-130.89f, -273.58f, 106.22f, 5.4f);

        /// <summary>Height of the sun (-1 to 1) under which it is night here: about 18:14 to 5:46, as for what is hidden by night.</summary>
        public const float Dusk = -0.06f;
        /// <summary>Seconds it takes to come or to go, and between one candle and the next.</summary>
        public const float Coming = 2.4f, Between = 0.28f, Catching = 0.7f;
        /// <summary>Metres around it that must be free of the hero for it to come.</summary>
        public const float Room = 1.1f;

        public static bool IsNight(float sunHeight) => sunHeight < Dusk;

        /// <summary>How much a candle burns (0 to 1) some seconds after the first one began to be lit; they are lit one by one.</summary>
        public static float Burning(int candle, float seconds)
        {
            var t = (seconds - candle * Between) / Catching;
            return t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);
        }

        /// <summary>Seconds until the last of so many candles burns whole.</summary>
        public static float AllLit(int candles) => (candles - 1) * Between + Catching;
    }
}
