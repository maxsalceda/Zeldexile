using UnityEngine;
using Zeldexile.World.Terrain;

namespace Zeldexile.Gameplay
{
    // Sample the same triangle as the controller, even along a steep bank.
    // The analytic height function alone leaves plants suspended between vertices.
    internal static class IslandGround
    {
        private const float Cell = 2f;
        private static readonly float[,] Heights = Corners();

        private static float[,] Corners()
        {
            int nx = Mathf.RoundToInt((IslandShape.MaxX - IslandShape.MinX) / Cell);
            int nz = Mathf.RoundToInt((IslandShape.MaxZ - IslandShape.MinZ) / Cell);
            var grid = new float[nx+1,nz+1];
            for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
                grid[i,j] = IslandShape.Height(IslandShape.MinX + i * Cell, IslandShape.MinZ + j * Cell);
            return grid;
        }

        internal static float At(float x, float z)
        {
            float u = (x - IslandShape.MinX) / Cell, v = (z - IslandShape.MinZ) / Cell;
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, Heights.GetLength(0)-2);
            int j = Mathf.Clamp(Mathf.FloorToInt(v), 0, Heights.GetLength(1)-2);
            u = Mathf.Clamp01(u-i);
            v = Mathf.Clamp01(v-j);
            float a = Heights[i,j], b = Heights[i,j+1], c = Heights[i+1,j+1], d = Heights[i+1,j];
            if (((i+j) & 1) == 0)
                return v >= u ? a + v*(b-a) + u*(c-b) : a + u*(d-a) + v*(c-d);
            return u + v <= 1f ? a + u*(d-a) + v*(b-a) : c + (1f-u)*(b-c) + (1f-v)*(d-c);
        }

        internal static bool Soil(Vector3 p) => IslandShape.Trail(p.x, p.z) > 0.28f ||
            (p.y >= IslandShape.WaterSurface && p.y < IslandShape.WaterSurface + 0.58f &&
             IslandShape.SignedDistance(new Vector2(p.x, p.z), IslandShape.Lake, 10f) < 6f);

        internal static bool Print(Vector3 p, out float y, out Vector3 normal)
        {
            y = At(p.x, p.z);
            normal = Vector3.up;
            if (y <= IslandShape.WaterSurface || !Soil(p)) return false;
            normal = new Vector3(At(p.x-0.08f,p.z)-At(p.x+0.08f,p.z),0.16f,
                At(p.x,p.z-0.08f)-At(p.x,p.z+0.08f)).normalized;
            return normal.y > 0.82f;
        }
    }
}
