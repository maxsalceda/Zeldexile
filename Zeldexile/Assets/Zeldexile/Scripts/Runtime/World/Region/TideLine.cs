using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// What lies along a sea beach: the broken line of weed, shells and starfish where the last tide stopped, an older and
    /// drier one above it, and the nuts and fronds under the coconut palms. The scatter only knows one sample per terrain
    /// cell; this line follows the exact height of the sand. Nothing here has a collider, an id or a place in the journey.
    /// </summary>
    internal static class TideLine
    {
        private const float Step = 1.15f;

        internal static void Build(RegionWorld world)
        {
            var data = world.Data;
            if (data.lake == null || !data.lake.sea) return;
            var field = world.Field;
            var seed = data.seed + 5200;
            var weed = Kinds(world, "alga_da_praia", 3);
            var shells = Kinds(world, "concha_da_praia", 4);
            var stars = Kinds(world, "estrela_do_mar", 2);
            var twigs = Kinds(world, "madeira_do_mar", 2);
            for (var z = 0; z * Step < data.sizeV; z++)
            for (var x = 0; x * Step < data.sizeU; x++)
            {
                float R(int n) => RegionMath.Hash01(seed, x, z, n);
                float u = (x + R(0)) * Step, v = (z + R(1)) * Step;
                if (!field.Contains(u, v)) continue;
                ref var s = ref field.Nearest(u, v);
                if (s.Sand < 0.5f || s.LakeDistance < 1.5f || s.LakeDistance > 26f || s.Water != WaterKind.None || s.StreamDistance < 2f || s.Path > 0.3f) continue;
                var h = field.Height(u, v);
                // The reach of the last tide wanders in lobes; the line breaks where the noise says so.
                var reach = 0.66f + 0.15f * RegionMath.Noise(u / 17f, v / 17f, seed + 1) + 0.06f * RegionMath.Noise(u / 4.3f, v / 4.3f, seed + 2);
                var thick = RegionMath.SmoothStep(-0.35f, 0.35f, RegionMath.Fbm(u / 26f, v / 26f, seed + 3, 2));
                var off = Mathf.Abs(h - reach);
                var old = Mathf.Abs(h - reach - 0.36f);
                var line = (1f - RegionMath.SmoothStep(0.02f, 0.075f, off)) * thick;
                var above = (1f - RegionMath.SmoothStep(0.02f, 0.06f, old)) * RegionMath.SmoothStep(0.1f, 0.4f, RegionMath.Noise(u / 15f, v / 15f, seed + 4));
                if (R(2) < line * 0.72f || R(2) < above * 0.24f)
                {
                    // Laid along the shore, as the wave left it.
                    var slope = world.GroundNormal(u, v, 1.6f);
                    var down = Mathf.Atan2(slope.x, slope.z) * Mathf.Rad2Deg;
                    Put(weed[(int)(R(3) * 2.99f)], u, v, 0.004f, down + (R(4) - 0.5f) * 46f + (R(5) < 0.5f ? 180f : 0f), 0.6f + 0.75f * R(6), 1f);
                }

                var beach = 1f - RegionMath.SmoothStep(0.05f, 0.5f, off);
                if (R(7) < 0.012f + 0.13f * beach * (0.35f + 0.65f * thick))
                    Put(shells[(int)(R(8) * R(8) * 3.99f)], u + 0.4f * (R(9) - 0.5f), v + 0.4f * (R(10) - 0.5f), -0.004f, R(11) * 360f, 0.42f + 0.5f * R(12), 0.2f);
                if (R(13) < 0.010f * beach) Put(stars[R(14) < 0.68f ? 0 : 1], u, v, -0.004f, R(15) * 360f, 0.55f + 0.45f * R(16), 0.25f);
                if (R(17) < 0.022f * line + 0.03f * above) Put(twigs[1], u, v, -0.01f, R(18) * 360f, 0.22f + 0.24f * R(19), 0.7f);
            }

            UnderPalms(world, Put);

            void Put(InstancedNature.Kind kind, float u, float v, float lift, float yaw, float scale, float reach)
            {
                if (kind.Near == null) return;
                var lie = Quaternion.FromToRotation(Vector3.up, world.GroundNormal(u, v, Mathf.Max(0.4f, reach * scale))) * Quaternion.Euler(0f, yaw, 0f);
                world.Nature.Add(kind, Matrix4x4.TRS(world.WorldAt(u, v, lift), lie, Vector3.one * scale), reach * scale);
            }
        }

        private static InstancedNature.Kind[] Kinds(RegionWorld world, string model, int count)
        {
            var kinds = new InstancedNature.Kind[count];
            for (var i = 0; i < count; i++) kinds[i] = world.Kind(model + "_" + i);
            return kinds;
        }

        private static void UnderPalms(RegionWorld world, System.Action<InstancedNature.Kind, float, float, float, float, float, float> put)
        {
            var nuts = Kinds(world, "coco_caido", 4);
            var fronds = Kinds(world, "palma_seca", 2);
            var layers = ScatterCatalog.Of(world.Data);
            foreach (var palm in world.Scatter)
            {
                if (layers[palm.Layer].Id != ScatterCatalog.CoconutPalm) continue;
                float R(int n) => RegionMath.Hash01(world.Data.seed + 5300, palm.CellU, palm.CellV, n);
                // The nuts fall where the head is, not where the foot is.
                var lean = (world.PalmYaw(palm) + StylizedTree.LeanOf(palm.Variant)) * Mathf.Deg2Rad;
                var bow = new[] { 1.1f, 2.4f, 3.4f, 5.4f, 5.0f }[palm.Variant] * palm.Scale * 0.8f;
                float cu = palm.U + Mathf.Sin(lean) * bow, cv = palm.V + Mathf.Cos(lean) * bow;
                var count = (int)(R(0) * R(1) * 5.5f);
                for (var i = 0; i < count; i++)
                {
                    float a = R(10 + i) * 6.2832f, r = 0.5f + 2.4f * R(20 + i);
                    float u = cu + Mathf.Cos(a) * r, v = cv + Mathf.Sin(a) * r;
                    if (!Dry(world, u, v)) continue;
                    var pick = R(30 + i);
                    put(nuts[pick < 0.55f ? 0 : pick < 0.8f ? 1 : pick < 0.92f ? 3 : 2], u, v, -0.02f, R(40 + i) * 360f, 0.85f + 0.3f * R(50 + i), 0.25f);
                }

                if (R(2) > 0.34f) continue;
                {
                    float a = R(3) * 6.2832f, r = 1.2f + 1.8f * R(4);
                    float u = cu + Mathf.Cos(a) * r, v = cv + Mathf.Sin(a) * r;
                    if (Dry(world, u, v)) put(fronds[R(5) < 0.65f ? 0 : 1], u, v, 0.01f, R(6) * 360f, 0.8f + 0.3f * R(7), 1.7f);
                }
            }
        }

        private static bool Dry(RegionWorld world, float u, float v)
        {
            if (!world.Field.Contains(u, v)) return false;
            ref var s = ref world.Field.Nearest(u, v);
            return s.Water == WaterKind.None && s.LakeDistance > 6f && s.StreamDistance > 1f && s.Path < 0.3f && world.GroundNormal(u, v).y > 0.86f;
        }
    }
}
