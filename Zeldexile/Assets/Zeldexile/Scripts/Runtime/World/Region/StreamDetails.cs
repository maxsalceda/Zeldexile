using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>Small visual details of the stream. Uses the existing terrain and bridge
    /// profiles. No colliders, changes to the height field or separate water volumes.</summary>
    internal static class StreamDetails
    {
        private static Material _stone;

        // Water is built before the bridges. Reproduce BridgeBuilder's pile centres
        // and keep only the ones intersecting the river, in world coordinates.
        internal static List<Vector4> Piles(RegionTerrain terrain, HeightField field, string id, Vector3 origin)
        {
            var piles = new List<Vector4>(8);
            foreach (var span in terrain.Bridges)
            {
                if (span.StreamId != id) continue;
                var axis = span.B - span.A;
                if (axis.Length <= 9f) continue;
                var count = Mathf.FloorToInt(axis.Length / 6f);
                var lateral = axis.Normalized.Left * (span.Data.width * 0.5f - 0.3f);
                for (var k = 1; k <= count; k++)
                for (var side = -1; side <= 1; side += 2)
                {
                    var p = span.A + axis * ((float)k / (count + 1)) + lateral * side;
                    if (field.Height(p.u, p.v) > span.WaterSurface + 0.04f) continue;
                    for (var j = 0; j < terrain.StreamCount; j++)
                    {
                        if (terrain.StreamDataOf(j).id != id) continue;
                        var line = terrain.StreamLineOf(j);
                        line.Nearest(p, out var at);
                        var dir = (line.At(at + 1.5f, out _) - line.At(at - 1.5f, out _)).Normalized;
                        piles.Add(new Vector4(origin.x + p.u, origin.z + p.v, dir.u, dir.v));
                        if (piles.Count == 8) return piles;
                    }
                }
            }
            return piles;
        }

        internal static void Dress(Transform parent, RegionTerrain terrain, HeightField field, int index)
        {
            var line = terrain.StreamLineOf(index);
            var data = terrain.StreamDataOf(index);
            var rng = new System.Random(RegionMath.HashString(data.id));
            var stones = new StylizedTree.Builder();
            float R(float a, float b) => StylizedTree.Range(rng, a, b);
            void Cluster(float s, float bank, float scale)
            {
                var center = line.At(s, out var dir);
                var level = terrain.StreamSurface(index, s, out var width, out _);
                if (!field.Contains(center.u, center.v) || field.Nearest(center.u, center.v).LakeDistance < 0f) return;
                var at = center + dir.Left * (width * bank);
                for (var j = 0; j < 4; j++)
                {
                    var size = scale * (j == 0 ? 1f : R(0.33f, 0.68f));
                    var p = j == 0 ? at : at + dir * (R(-1.8f, 1.8f) * scale) + dir.Left * (R(-0.78f, 0.78f) * scale);
                    var bed = field.Height(p.u, p.v);
                    if (bed < level - size * 1.1f || bed > level + size * 0.7f) continue;
                    var point = new Vector3(p.u, bed - 0.04f * size, p.v);
                    var radii = new Vector3(size, size * R(0.54f, 0.85f), size * R(0.7f, 1.3f));
                    Stone(stones, point, radii, level, R(0f, 360f));
                }
            }

            for (var s = 9f; s < line.Length - 4f; s += R(12f, 29f))
                Cluster(s, (rng.Next(2) == 0 ? -1 : 1) * R(0.34f, 0.44f), R(0.14f, 0.38f));
            foreach (var point in data.points)
            {
                if (point.fall <= 0f) continue;
                line.Nearest(new P2(point.u, point.v), out var s);
                // Surface is interpolated between samples every two metres. Find
                // the downstream end of the drop rather than emitting halfway up it.
                var foot = Mathf.Ceil(s * 0.5f) * 2f;
                var p = line.At(foot + 0.24f, out var dir);
                var y = terrain.StreamSurface(index, foot + 0.24f, out var width, out _);
                Droplets(parent, new Vector3(p.u, y + 0.055f, p.v), new Vector3(dir.u, 0, dir.v), width);
                Cluster(foot + 0.75f, -0.37f, 0.53f);
                Cluster(foot + 1.8f, 0.41f, 0.43f);
                Cluster(foot + 5.4f, -0.39f, 0.36f);
            }

            if (stones.Vertices.Count == 0) return;
            var go = new GameObject("Seixos molhados");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = StylizedTree.Finish(stones, "Seixos do " + data.name);
            if (_stone == null)
            {
                _stone = new Material(Palette.Solid(Color.white)) { name = "Ardósia molhada" };
                _stone.SetFloat("_Specular", 0.22f);
                _stone.SetFloat("_BandSoftness", 0.17f);
            }
            go.AddComponent<MeshRenderer>().sharedMaterial = _stone;
        }

        private static void Stone(StylizedTree.Builder b, Vector3 at, Vector3 radii, float level, float yaw)
        {
            var sphere = StylizedTree.UnitSphere(1);
            var start = b.Vertices.Count;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var v in sphere.Vertices)
            {
                var lump = 0.85f + 0.30f * StylizedTree.Noise(v * 1.3f + at);
                var d = Vector3.Scale(v, radii) * lump;
                d.y = Mathf.Min(d.y, radii.y * 0.67f + d.x * 0.12f);
                var p = at + rotation * d;
                var n = rotation * new Vector3(v.x / radii.x, v.y / radii.y, v.z / radii.z).normalized;
                var dry = Mathf.InverseLerp(level + 0.05f, level + 0.15f, p.y);
                var c = Color.Lerp(new Color(0.15f, 0.24f, 0.31f), new Color(0.37f, 0.42f, 0.46f), dry);
                c *= 0.8f + 0.24f * n.y + 0.14f * Mathf.Sin(yaw);
                c.a = 1f;
                b.Add(p, n, c, default);
            }
            var tris = sphere.Triangles;
            for (var i = 0; i < tris.Count; i += 3)
                b.Tri(start + tris[i], start + tris[i + 1], start + tris[i + 2], at);
        }

        private static void Droplets(Transform parent, Vector3 at, Vector3 current, float width)
        {
            // The existing WaterSpray supplies soft mist. These are smaller,
            // shorter ballistic droplets thrown downstream across the landing zone.
            var go = new GameObject("Gotas da queda");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(Vector3.up + current * 0.62f, Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.092f);
            main.startColor = new Color(0.83f, 0.98f, 1f, 0.79f);
            main.maxParticles = 104;
            main.gravityModifier = 1f;
            var emission = ps.emission;
            emission.rateOverTime = 118f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 1f;
            shape.scale = new Vector3(width * 0.32f, 0.19f, 1f);
            shape.angle = 28f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }
    }
}
