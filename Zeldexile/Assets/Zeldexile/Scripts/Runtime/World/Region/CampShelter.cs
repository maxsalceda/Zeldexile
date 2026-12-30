using UnityEngine;

namespace Zeldexile.World.Region
{
    internal sealed partial class CampCraft
    {
        // Tuck the open-front shelter between the two benches, on the side
        // opposite the road. D points away from the kitchen, A along the eaves.
        private static readonly Vector3 D = V(1f, 0f, 1f).normalized;
        private static readonly Vector3 A = Vector3.Cross(Y, D);
        private const float Half = 1.72f, Depth = 1.075f;
        private static Vector3 At(float x, float y, float z) => V(2.65f, y, 3.84f) + A * x + D * z;
        private static Vector3 Roof(float u, float v)
        {
            float edge = Mathf.Abs(2f * u - 1f);
            float sag = 4f * v * (1f - v);
            float fold = Mathf.Sin(49f * u + 1.5f * v) * Mathf.Sin(4f * u * Mathf.PI);
            float y = 2.58f - 0.86f * edge - 0.096f * sag - 0.12f * edge * (1f - edge) + 0.022f * fold;
            return At((2f * u - 1f) * Half, y, (2f * v - 1f) * Depth);
        }

        // Share the canvas geometry with the rain pass. D is perpendicular
        // to A so the two axes need only one pair of coordinates.
        internal static Vector4 Canopy(Vector3 fire)
        {
            var peak = fire + Roof(0.5f, 0.5f);
            return new Vector4(peak.x, peak.y, peak.z, 0.86f / Half);
        }

        internal static Vector4 Dimensions => new Vector4(A.x, A.z, Half, Depth);

        internal static Vector3 Drip(Vector3 fire, int side, float along) =>
            fire + Roof(side, along) + A * (side == 0 ? -0.043f : 0.043f);

        // The woven cover is passable in the middle, lower at the eaves.
        // Derive all solid edges from the same frame that holds the canvas.
        internal int FitColliders(Transform parent)
        {
            int count = 0;
            Transform Place(string name, Vector3 center, Quaternion rotation)
            {
                var t = new GameObject(name).transform;
                t.gameObject.AddComponent<NoHolds>();
                t.SetParent(parent, false);
                t.localPosition = center;
                t.localRotation = rotation;
                count++;
                return t;
            }

            void Round(string name, Vector3 start, float radius, float height)
            {
                var post = Place(name, start + Y * (height * 0.5f), Quaternion.identity)
                    .gameObject.AddComponent<CapsuleCollider>();
                _world.CameraCutouts.Add(post);
                post.radius = radius;
                post.height = height;
            }
            Round("Tripé", Vector3.zero, 0.57f, 1.52f);
            var facing = Quaternion.LookRotation(D);
            for (int i = 0; i < 2; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    var top = Roof(i, j);
                    var basePoint = Ground(top, -0.056f);
                    Round("Esteio", basePoint, 0.059f, top.y + 0.19f - basePoint.y);
                }
                var edge = Roof(i, 0.5f);
                var ridge = Roof(0.5f, 0.5f);
                var along = (2 * i - 1) * (edge - ridge);
                var panel = Place("Toldo", (edge + ridge) * 0.5f + 0.013f * Y,
                    Quaternion.LookRotation(D, Vector3.Cross(D, along))).gameObject.AddComponent<BoxCollider>();
                panel.size = V(along.magnitude, 0.045f, Depth * 2f);
            }
            Round("Jarro", Ground(At(1.14f, 0f, -0.126f)), 0.174f, 0.52f);
            var pack = Place("Bagagem", Ground(At(0.99f, 0f, 0.56f)) + 0.45f * Y, facing);
            var bag = pack.gameObject.AddComponent<BoxCollider>();
            bag.size = V(0.88f, 0.90f, 0.47f);
            _world.CameraCutouts.Add(bag);
            return count;
        }

        internal void Shelter()
        {
            // The two inclined front spars meet above the doorway, with no
            // central mast or guy rope crossing the route to the cauldron.
            for (int j = 0; j <= 1; j++)
            {
                var peak = Roof(0.5f, j);
                for (int i = 0; i <= 1; i++)
                {
                    var top = Roof(i, j);
                    var foot = Ground(top, -0.056f);
                    Rod(foot, top + Y * 0.17f, 0.058f, Timber, 0.041f);
                    Rod(top + Y * 0.13f, top + Y * 0.19f, 0.059f, Brass, 0.044f);
                    Rod(foot + Y * 0.06f, foot + Y * 0.25f, 0.068f, Iron);
                    Lash(top - Y * 0.044f, Y, 0.067f, 4, 0.014f);
                    Rod(top - Y * 0.044f, peak - Y * 0.048f, 0.044f, Timber, 0.037f);
                    if (j == 0)
                    {
                        Rod(top - Y * 0.08f, Roof(i, 1f) - Y * 0.08f, 0.046f, Walnut);
                        Curtain(i == 0 ? -1 : 1);
                    }
                }
                Rod(peak - Y * 0.077f, peak + Y * 0.13f, 0.058f, Timber);
                Rod(peak + Y * 0.086f, peak + Y * 0.15f, 0.091f, Brass, 0.078f);
                Rod(peak + Y * 0.15f, peak + Y * 0.30f, 0.078f, Copper, 0.015f);
            }
            Bend(t => Roof(0.5f, t) - Y * 0.059f, Y, 0.054f, Walnut, 10, 7);
            Fabric(32, 9, Roof, Finish(Peacock, 0.5f),
                (u, v) => Mathf.Abs(Mathf.Sin(u * Tau)) * Mathf.Sin(v * Mathf.PI) * 0.51f, true);

            // Curved valance with an embroidered rising sun over the threshold.
            Fabric(32, 9, (u, v) =>
            {
                float edge = Mathf.Abs(u * 2f - 1f);
                var top = Roof(u, 0f);
                float drop = 0.085f * Mathf.Pow(Mathf.Abs(Mathf.Sin(u * Tau * 2f)), 1.42f);
                var hem = At((u * 2f - 1f) * Half, 1.55f + 0.079f * edge - drop, -Depth - 0.024f);
                return Vector3.Lerp(top, hem, v) - D * (v * (0.049f + 0.024f * Mathf.Sin(u * 45f)));
            }, Finish(Indigo, 0.55f), (u, v) => Mathf.Sin(u * Mathf.PI) * v * 0.68f, true);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var p = At(sign * 0.85f, 1.59f, -Depth - 0.072f);
                Ring(p - Y * 0.042f, D, 0.066f, 0.014f, Brass);
                Rod(p - Y * 0.102f, p - Y * 0.243f, 0.026f, Russet, 0.073f);
                Rod(p - Y * 0.092f, p - Y * 0.136f, 0.039f, Brass, 0.036f);
            }
            Lantern();
            Bedding();
            Kit();
        }

        private void Curtain(int side)
        {
            // The front fly is caught up around the two corner poles. A wide
            // loose lower hem and narrow waist give the folded cloth weight.
            Vector3 Fold(float u, float v)
            {
                float seam = 1f - Mathf.Abs(v - 0.58f) * 1.72f;
                float pinch = Mathf.Pow(Mathf.Clamp01(seam), 2f);
                float width = Mathf.Lerp(0.64f, 0.15f, pinch);
                float z = -Depth - 0.083f - (u - 0.64f) * width * 0.26f
                    + (0.045f - 0.031f * pinch) * Mathf.Sin(u * 18f + v);
                float x = Half + 0.034f + (u - 0.74f) * width;
                float fray = Mathf.Cos(u * 11f) * 0.035f * v * v;
                return At(side * x, 1.706f - 1.69f * v + fray, z);
            }
            Fabric(12, 12, Fold, Finish(Russet, 0.6f),
                (u, v) => Mathf.Clamp01((v - 0.58f) * 2.3f) * (0.42f + 0.52f * u), true);
            var band = At(side * (Half + 0.031f), 0.725f, -Depth - 0.018f);
            Lash(band, Y, 0.119f, 3, 0.013f);
            var end = band - D * 0.12f;
            Ring(end - Y * 0.061f, D, 0.061f, 0.009f, Brass);
            Rod(end - Y * 0.12f, end - Y * 0.25f, 0.010f, Rope);
            Rod(end - Y * 0.235f, end - Y * 0.325f, 0.022f, Peacock, 0.052f);
        }

        private void Lantern()
        {
            var pin = At(-1.143f, 1.508f, -Depth + 0.028f);
            Rod(pin - A * 0.585f, pin + A * 0.072f, 0.025f, Iron);
            Rod(pin - A * 0.585f - Y * 0.28f, pin - A * 0.071f, 0.018f, Iron);
            Ring(pin - Y * 0.07f, D, 0.078f, 0.012f, Brass);
            var p = pin - Y * 0.588f;
            LampPosition = p + Y * 0.176f;
            var glass = new Color(1f, 0.67f, 0.17f, 0.8f);
            Vessel(p, 8, (0f, 0f, Iron), (0f, 0.15f, Brass), (0.046f, 0.15f, Iron),
                (0.061f, 0.124f, glass), (0.186f, 0.139f, glass), (0.312f, 0.124f, Brass), (0.326f, 0.177f, Copper),
                (0.357f, 0.173f, Iron), (0.432f, 0.074f, Brass), (0.46f, 0.056f, Brass), (0.46f, 0f, Brass));
            for (int i = 0; i < 4; i++)
            {
                var spoke = Radial(i * Tau / 4f);
                // Follow the bulge of the glass instead of cutting through it.
                Bend(t => p + spoke * (0.13f + 0.016f * Mathf.Sin(t * Mathf.PI)) +
                    Y * (0.035f + t * 0.295f), Vector3.Cross(Y, spoke), 0.011f, Iron, 6);
            }
            Ring(LampPosition, Y, 0.141f, 0.009f, Copper, 8);
        }

        private void Bedding()
        {
            // The quilt follows the real slope, with turned edges and fringing.
            Vector3 Quilt(float u, float v)
            {
                var p = At(-1.51f + u * 1.05f, 0f, -0.90f + v * 1.88f);
                return Ground(p, 0.037f + Mathf.Sin(u * 26f + v * 3f) * 0.009f + Mathf.Sin(v * 19f) * 0.005f);
            }
            Fabric(12, 18, Quilt, Finish(Peacock, 0.6f));
            for (int i = 0; i < 15; i++)
            {
                var p = Quilt((i + 0.5f) / 15f, 0f);
                Rod(p, Ground(p - D * Roll(0.066f, 0.104f), 0.018f), 0.012f, Linen, 0.009f, 4);
            }
            var roll = Ground(At(-0.986f, 0f, 0.681f), 0.216f);
            Bedroll(roll, 0.50f, 0.175f, Russet);
            // A half-unfurled route chart weighed down by a cup.
            var map = Ground(At(-0.97f, 0f, -0.35f), 0.078f);
            Fabric(14, 6, (u, v) => map + A * ((u - 0.5f) * 0.65f) + D * ((v - 0.5f) * 0.44f)
                + Y * (0.018f * Mathf.Pow(Mathf.Abs(u * 2f - 1f), 4f)), Finish(Linen, 0.45f));
            Rod(map - A * 0.315f - D * 0.24f + Y * 0.042f, map - A * 0.315f + D * 0.24f + Y * 0.042f, 0.031f, Linen);
            var cup = map + A * 0.236f + D * 0.13f + Y * 0.005f;
            Vessel(cup, 10, (0f, 0f, Copper), (0f, 0.057f, Copper), (0.13f, 0.074f, Brass),
                (0.135f, 0.065f, Iron), (0.076f, 0.059f, Walnut), (0.076f, 0f, Walnut));
            Ring(cup + A * 0.076f + Y * 0.072f, D, 0.041f, 0.012f, Copper);
        }

        private void Bedroll(Vector3 mid, float half, float radius, Color cloth)
        {
            Rod(mid - A * half, mid + A * half, radius, cloth, radius, 12);
            for (int side = -1; side <= 1; side += 2)
            {
                var axis = A * side;
                var end = mid + axis * (half + 0.003f);
                Bend(t => end + (D * Mathf.Cos(t * Tau * 2.7f) + Y * Mathf.Sin(t * Tau * 2.7f)) * (radius * (0.93f - 0.84f * t)),
                    axis, 0.006f, Tint(cloth, 0.48f), 28, 4);
                var band = mid + axis * half * 0.66f;
                Rod(band - axis * 0.031f, band + axis * 0.031f, radius + 0.009f, Leather, radius + 0.009f, 12);
                Ring(band - D * (radius + 0.014f), D, 0.035f, 0.007f, Brass, 8);
            }
        }

        private void Kit()
        {
            // A leather frame pack with a strapped blanket, flap, catches and
            // side pockets. Keep its silhouette clear of the entrance and seats.
            var p = Ground(At(0.99f, 0f, 0.56f));
            Lump(p + Y * 0.362f, V(0.364f, 0.36f, 0.231f), Leather, 45f, 0.039f, 10);
            Lump(p + Y * 0.53f - D * 0.145f, V(0.34f, 0.149f, 0.129f), Tint(Leather, 1.32f), 45f, 0.018f);
            for (int side = -1; side <= 1; side += 2)
            {
                var edge = p + A * side * 0.33f;
                Rod(edge + Y * 0.054f + D * 0.15f, edge + Y * 0.787f + D * 0.15f, 0.024f, Timber);
                Lump(edge + Y * 0.263f, V(0.115f, 0.18f, 0.158f), Tint(Leather, 1.21f), 45f, 0.038f);
                var strap = p - D * 0.225f + A * (0.147f * side);
                Bend(t => strap + Y * (0.13f + 0.52f * t) - D * (0.044f * Mathf.Sin(t * 2.2f)), A, 0.022f, Walnut, 6);
                Ring(strap + Y * 0.377f - D * 0.052f, D, 0.036f, 0.008f, Brass, 8);
            }
            Bedroll(p + Y * 0.772f, 0.442f, 0.132f, Indigo);
            var jar = Ground(At(1.14f, 0f, -0.126f), -0.01f);
            Vessel(jar, 14, (0f, 0f, Clay), (0f, 0.12f, Clay), (0.071f, 0.151f, Clay),
                (0.184f, 0.19f, Peacock), (0.261f, 0.186f, Linen), (0.288f, 0.177f, Clay),
                (0.377f, 0.089f, Clay), (0.445f, 0.079f, Copper), (0.473f, 0.093f, Clay),
                (0.492f, 0.076f, Walnut), (0.472f, 0f, Walnut));
            Ring(jar + Y * 0.32f + A * 0.155f, D, 0.102f, 0.022f, Clay);
            Rod(jar + Y * 0.472f, jar + Y * 0.523f, 0.063f, Split, 0.071f);
            var coil = Ground(At(0.51f, 0f, -0.31f), 0.042f);
            Bend(t => coil + Radial(5f * Tau * t) * (0.216f - t * 0.136f), Y, 0.015f, Rope, 58);
        }
    }
}
