using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The earth of the roads as something to stand on. The strips are also what is stepped on: the same faces make the
    /// colliders, and this answers how high they are at a point, so boots, prints, grass and dropped things agree with
    /// what is seen. Every face lies inside one half cell of the terrain (RoadStrip.Drape), so a cell's list is enough.
    /// </summary>
    internal sealed class RoadGround
    {
        private readonly float _cell;
        private readonly int _width, _depth;
        private readonly int[] _from, _faces;
        private readonly Vector3[] _corners;

        internal RoadGround(HeightField field, IReadOnlyList<RoadStrip> strips)
        {
            _cell = field.Cell;
            _width = field.CountU;
            _depth = field.CountV;
            var total = 0;
            foreach (var strip in strips) total += strip.SoilFaces;
            _corners = new Vector3[total];
            var home = new int[total / 3];
            _from = new int[_width * _depth + 1];
            var starts = new int[strips.Count];
            for (var i = 1; i < strips.Count; i++) starts[i] = starts[i - 1] + strips[i - 1].SoilFaces;
            System.Threading.Tasks.Parallel.For(0, strips.Count, i =>
            {
                var strip = strips[i];
                // Six faces share a corner: its height over the terrain is worked out once.
                var over = new Vector3[strip.Soil];
                for (var k = 0; k < over.Length; k++)
                {
                    over[k] = strip.Vertices[k];
                    over[k].y -= field.Bare(over[k].x, over[k].z);
                }

                for (var k = 0; k < strip.SoilFaces; k++) _corners[starts[i] + k] = over[strip.Faces[k]];
            });
            var at = 0;
            foreach (var strip in strips)
            {
                for (var k = at; k < at + strip.SoilFaces; k += 3)
                {
                    var middle = (_corners[k] + _corners[k + 1] + _corners[k + 2]) / 3f;
                    home[k / 3] = Home(middle.x, middle.z);
                    _from[home[k / 3] + 1]++;
                }

                at += strip.SoilFaces;
            }

            for (var i = 1; i < _from.Length; i++) _from[i] += _from[i - 1];
            _faces = new int[home.Length];
            var next = (int[])_from.Clone();
            for (var f = 0; f < home.Length; f++) _faces[next[home[f]]++] = f * 3;
        }

        private int Home(float u, float v) =>
            Mathf.Clamp((int)(v / _cell), 0, _depth - 1) * _width + Mathf.Clamp((int)(u / _cell), 0, _width - 1);

        /// <summary>Metres of earth over the bare terrain; 0 away from the roads. Where two strips overlap, the one that is seen.</summary>
        internal float Over(float u, float v)
        {
            var home = Home(u, v);
            var best = 0f;
            for (var i = _from[home]; i < _from[home + 1]; i++)
            {
                var k = _faces[i];
                Vector3 a = _corners[k], b = _corners[k + 1], c = _corners[k + 2];
                float bu = b.x - a.x, bv = b.z - a.z, cu = c.x - a.x, cv = c.z - a.z, pu = u - a.x, pv = v - a.z;
                var area = bu * cv - bv * cu;
                if (area > -1e-9f && area < 1e-9f) continue;
                float s = (pu * cv - pv * cu) / area, t = (bu * pv - bv * pu) / area;
                if (s < -1e-3f || t < -1e-3f || s + t > 1.001f) continue;
                best = Mathf.Max(best, a.y + (b.y - a.y) * s + (c.y - a.y) * t);
            }

            return best;
        }

        private struct Cook : IJobParallelFor
        {
            [ReadOnly] public NativeArray<EntityId> Meshes;
            public void Execute(int i) => Physics.BakeMesh(Meshes[i], false);
        }

        /// <summary>Cooks the shapes on every core before any collider asks for one.</summary>
        internal static void Prepare(List<Mesh> meshes)
        {
            using var ids = new NativeArray<EntityId>(meshes.Count, Allocator.TempJob);
            var fill = ids;
            for (var i = 0; i < meshes.Count; i++) fill[i] = meshes[i].GetEntityId();
            new Cook { Meshes = ids }.Schedule(meshes.Count, 1).Complete();
        }
    }
}
