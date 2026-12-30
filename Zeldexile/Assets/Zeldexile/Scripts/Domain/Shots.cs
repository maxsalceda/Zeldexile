namespace Zeldexile.Domain
{
    /// <summary>What flies from the hand or from the bow: an arrow or a thrown weapon.</summary>
    public struct ShotStats
    {
        public float Damage;
        public float Radius;
        public float Speed;
        public float Range;
        public float Force;
        /// <summary>Damage multiplier against creatures that have not noticed who shot.</summary>
        public float SneakMultiplier;
    }
}
