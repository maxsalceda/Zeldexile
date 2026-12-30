namespace Zeldexile.Domain
{
    /// <summary>
    /// The sword stuck in a stone behind the Mapinguari, on the northern mesa. It comes out only with him dead, and once out it
    /// never goes back. No map, sign, quest or villager may tell of it, as none tells of him.
    /// </summary>
    public static class SwordInStone
    {
        /// <summary>The unique item, and the name it is saved under: never rename it.</summary>
        public const string Id = "jura_de_guaraci";
        /// <summary>The stone, in the region's own metres, and where its front looks to (degrees, clockwise from north).</summary>
        public const float U = 556.6f, V = 934.2f, Yaw = 172f;
        /// <summary>Metres of the blade inside the stone.</summary>
        public const float Buried = 0.42f;
    }
}
