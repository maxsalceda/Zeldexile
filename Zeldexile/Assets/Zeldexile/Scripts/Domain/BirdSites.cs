namespace Zeldexile.Domain
{
    /// <summary>Where the birds of the southern woods stand by the water: herons wade, gulls rest on the wet sand. In region
    /// metres; stones keep off these spots.</summary>
    public static class BirdSites
    {
        public static readonly (bool gull, int count, float u, float v, float spread)[] South =
        {
            // Herons where the brooks and the river reach the sea, and in the quiet corners.
            (false, 4, 72f, 1004f, 7f), (false, 3, 268f, 366f, 6f), (false, 4, 876f, 577f, 6f), (false, 3, 112f, 820f, 6f), (false, 3, 902f, 1012f, 6f),
            // Gulls along the open beaches.
            (true, 7, 104f, 1098f, 6f), (true, 6, 84f, 700f, 5f), (true, 8, 342f, 346f, 7f), (true, 6, 222f, 396f, 5f), (true, 7, 752f, 360f, 6f), (true, 6, 886f, 720f, 5f), (true, 7, 875f, 962f, 6f)
        };
    }
}
