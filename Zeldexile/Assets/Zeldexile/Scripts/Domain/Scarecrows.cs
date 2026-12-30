using System;

namespace Zeldexile.Domain
{
    public enum ScarecrowHead { Sack, Gourd, Pumpkin, Pot, Bucket, Straw }
    public enum ScarecrowHat { WideStraw, TallStraw, Leather, Felt, Kerchief, Basket, Hair }
    public enum ScarecrowClothes { Striped, Checked, Vest, Dress, Poncho, Sackcloth }
    public enum ScarecrowArms { Straight, Drooping, Waving, Crooked, Elbows }
    public enum ScarecrowMouth { Smile, Stitched, Grin, Round, Moustache, Grumpy }
    public enum ScarecrowEyes { Dots, Buttons, Crosses, Odd, Closed }
    public enum ScarecrowNose { None, Patch, Cob, Cork }

    [Flags]
    public enum ScarecrowExtras
    {
        None = 0, Scarf = 1, Cans = 2, Ribbons = 4, Cobs = 8, Sunflower = 16, Broom = 32, Gloves = 64, Patches = 128, Cheeks = 256, Trousers = 512, Braces = 1024
    }

    /// <summary>
    /// How one scarecrow was put together: whoever makes it takes what is at hand. The same number always gives the same
    /// one, so a saved journey only keeps the number.
    /// </summary>
    public sealed class ScarecrowLook
    {
        /// <summary>Dyes to choose from; the runtime knows their colours.</summary>
        public const int Dyes = 10;

        public readonly int Seed;
        public readonly ScarecrowHead Head;
        public readonly ScarecrowHat Hat;
        public readonly ScarecrowClothes Clothes;
        public readonly ScarecrowArms Arms;
        public readonly ScarecrowMouth Mouth;
        public readonly ScarecrowEyes Eyes;
        public readonly ScarecrowNose Nose;
        public readonly ScarecrowExtras Extras;
        /// <summary>Main cloth, the one that goes with it, and hems, bands and patches: three different dyes.</summary>
        public readonly int Main, Second, Trim;
        /// <summary>1 is about 1.9 m to the top of the head.</summary>
        public readonly float Size;
        /// <summary>How far it leans to its side, in degrees: nobody drives a post in quite straight.</summary>
        public readonly float Lean;
        /// <summary>The side of the raised arm, of the broom and of whatever hangs on one side only: -1 or 1.</summary>
        public readonly int Side;

        private ScarecrowLook(int seed)
        {
            Seed = seed;
            var dice = new Dice(seed);
            Head = (ScarecrowHead)dice.Next(6);
            Hat = (ScarecrowHat)dice.Next(7);
            Clothes = (ScarecrowClothes)dice.Next(6);
            Arms = (ScarecrowArms)dice.Next(5);
            Mouth = (ScarecrowMouth)dice.Next(6);
            Eyes = (ScarecrowEyes)dice.Next(5);
            Nose = (ScarecrowNose)dice.Next(4);
            Main = dice.Next(Dyes);
            Second = (Main + 1 + dice.Next(Dyes - 1)) % Dyes;
            do Trim = dice.Next(Dyes); while (Trim == Main || Trim == Second);
            Size = 0.94f + 0.12f * dice.Unit();
            Lean = -4.5f + 9f * dice.Unit();
            Side = dice.Next(2) * 2 - 1;

            var extras = ScarecrowExtras.None;
            void Maybe(ScarecrowExtras one, float chance) { if (dice.Unit() < chance) extras |= one; }
            Maybe(ScarecrowExtras.Scarf, 0.40f);
            Maybe(ScarecrowExtras.Cans, 0.38f);
            Maybe(ScarecrowExtras.Ribbons, 0.35f);
            Maybe(ScarecrowExtras.Cobs, 0.28f);
            Maybe(ScarecrowExtras.Sunflower, 0.35f);
            Maybe(ScarecrowExtras.Broom, 0.25f);
            Maybe(ScarecrowExtras.Gloves, 0.35f);
            Maybe(ScarecrowExtras.Patches, 0.70f);
            Maybe(ScarecrowExtras.Cheeks, 0.45f);
            Maybe(ScarecrowExtras.Trousers, 0.50f);
            Maybe(ScarecrowExtras.Braces, 0.45f);
            // What the clothes and the arms leave no room for.
            if (Clothes == ScarecrowClothes.Dress) extras &= ~(ScarecrowExtras.Trousers | ScarecrowExtras.Braces);
            if (Clothes == ScarecrowClothes.Poncho || Clothes == ScarecrowClothes.Vest) extras &= ~ScarecrowExtras.Braces;
            if ((extras & ScarecrowExtras.Trousers) == 0) extras &= ~ScarecrowExtras.Braces;
            if (Arms == ScarecrowArms.Elbows || Arms == ScarecrowArms.Drooping) extras &= ~ScarecrowExtras.Broom;
            if ((extras & ScarecrowExtras.Scarf) != 0) extras &= ~ScarecrowExtras.Cobs;
            Extras = extras;
            // A pot, a bucket or a gourd is as bald as they come: hair needs something to be stuffed into.
            if (Hat == ScarecrowHat.Hair && (Head == ScarecrowHead.Pot || Head == ScarecrowHead.Bucket || Head == ScarecrowHead.Gourd)) Hat = ScarecrowHat.WideStraw;
            // A cork or a cob over a moustache, never a second patch of straw on a face of straw.
            if (Mouth == ScarecrowMouth.Moustache && Nose == ScarecrowNose.None) Nose = ScarecrowNose.Cork;
        }

        public static ScarecrowLook Of(int seed) => new ScarecrowLook(seed);

        public bool Has(ScarecrowExtras one) => (Extras & one) != 0;

        /// <summary>Nobody would take one for the other: another head, hat, clothes and dye.</summary>
        public bool Unlike(ScarecrowLook other) =>
            Head != other.Head && Hat != other.Hat && Clothes != other.Clothes && Main != other.Main && (Arms != other.Arms || Mouth != other.Mouth);

        /// <summary>The one set up in the place of another: always a different one.</summary>
        public static int After(int seed)
        {
            var old = Of(seed);
            var dice = new Dice(seed ^ 0x5CA7EC70);
            while (true)
            {
                var next = dice.Next(int.MaxValue);
                if (Of(next).Unlike(old)) return next;
            }
        }

        /// <summary>Small dice of its own: System.Random may change from one version of the engine to another.</summary>
        private sealed class Dice
        {
            private uint _state;

            public Dice(int seed)
            {
                _state = unchecked((uint)seed * 2654435761u) ^ 0x9E3779B9u;
                if (_state == 0) _state = 1;
                for (var i = 0; i < 4; i++) Step();
            }

            private uint Step()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return _state;
            }

            public int Next(int sides) => (int)((Step() >> 1) % (uint)sides);
            public float Unit() => (Step() >> 8) / 16777216f;
        }
    }

    /// <summary>The scarecrow of one field through the journey: the one that stands, or how long ago it was cut to pieces.</summary>
    public sealed class ScarecrowState
    {
        /// <summary>Days of the game until somebody sets up another one.</summary>
        public const int DaysWithout = 7;
        /// <summary>Played time between two gifts of moon rust.</summary>
        public const double RustEverySeconds = 2.0 * 3600.0;
        public const int RustChips = 2;

        public int Seed { get; private set; }
        /// <summary>Hour of the game when it fell, or -1 while it stands.</summary>
        public double FelledAt { get; private set; } = -1.0;
        /// <summary>Played seconds when it last let go of moon rust, or -1.</summary>
        public double RustAt { get; private set; } = -1.0;

        public ScarecrowState(int seed) => Seed = seed;

        public bool Standing => FelledAt < 0.0;

        public void Fall(double hours)
        {
            if (Standing) FelledAt = Math.Max(0.0, hours);
        }

        public bool Due(double hours) => !Standing && hours >= FelledAt + DaysWithout * 24.0;

        /// <summary>Another one takes its place. The rust it may hold still waits for the hours since the last.</summary>
        public void Rise()
        {
            if (Standing) return;
            Seed = ScarecrowLook.After(Seed);
            FelledAt = -1.0;
        }

        /// <summary>Struck by a weapon that does not cut: how many chips of moon rust come loose now.</summary>
        public int Shake(double played)
        {
            if (!Standing || RustAt >= 0.0 && played < RustAt + RustEverySeconds) return 0;
            RustAt = Math.Max(0.0, played);
            return RustChips;
        }

        public void Restore(int seed, double felledAt, double rustAt)
        {
            Seed = seed;
            FelledAt = felledAt < 0.0 ? -1.0 : felledAt;
            RustAt = rustAt < 0.0 ? -1.0 : rustAt;
        }
    }
}
