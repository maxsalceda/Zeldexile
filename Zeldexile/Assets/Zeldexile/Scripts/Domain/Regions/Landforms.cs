using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// The broken ground between the roads: ridges and gullies drawn in the region's data, and knolls of rock and
    /// hollows strewn over the fields. Nothing here touches what people or water made: roads, brooks, the shore,
    /// houses, sites and the cave keep the ground they had, so every distance and every saved place stays true.
    /// </summary>
    public sealed class Landforms
    {
        private struct Quiet
        {
            public P2 At;
            public float Radius, Fade;
        }

        private readonly RegionData _data;
        private readonly int _seed;
        private readonly List<Quiet> _quiet = new List<Quiet>();
        private readonly List<Polyline> _lines = new List<Polyline>();
        private readonly SegmentIndex _roads, _brooks;
        [ThreadStatic] private static List<SegmentIndex.Hit> _hits;

        public Landforms(RegionData data, List<Polyline> roads, List<Polyline> brooks)
        {
            _data = data;
            _seed = data.seed;
            _roads = new SegmentIndex(roads, 18f);
            _brooks = new SegmentIndex(brooks, 26f);
            foreach (var form in data.landforms) _lines.Add(new Polyline(form.points));

            Keep(data.spawn.u, data.spawn.v, 24f);
            foreach (var poi in data.pois) Keep(poi.u, poi.v, poi.kind == "arvore_ancia" ? 40f : 13f);
            foreach (var site in ValleySites.Of(data.id)) if (!site.AsFound) Keep(site.U, site.V, site.Clearing + 2f);
            foreach (var house in BuildingSites.Of(data.id)) Keep(house.U, house.V, house.Clearing + 4f);
            foreach (var pad in GroundPad.Of(data.id)) Keep(pad.U, pad.V, Math.Max(pad.HalfX, pad.HalfZ) + pad.Blend);
            foreach (var troop in BugioSites.Of(data.id)) Keep(troop.U, troop.V, BugioTroopSite.Clearing + 1f);
            foreach (var spot in HiddenSites.Of(data.id)) Keep(spot.U, spot.V, 9f);
            foreach (var clump in DormideiraSites.Of(data.id)) Keep(clump.U, clump.V, 9f);
            foreach (var camp in GoblinCampSites.Of(data.id)) 
            {
                Keep(camp.U, camp.V, camp.Ground.Outer - 2f);
                // The way in stays open past its end.
                var way = camp.Ground.At(0f, camp.Ground.GateEnd + 3f);
                Keep(way.u, way.v, 9f);
            }

            if (data.id != LapaSite.Region) return;
            // The rock of the cave was cut out of this very ground.
            Keep(880f, 880f, 118f);
            Keep(MapinguariFight.HomeU, MapinguariFight.HomeV, 48f);
        }

        private void Keep(float u, float v, float radius) => _quiet.Add(new Quiet { At = new P2(u, v), Radius = radius, Fade = 9f });

        /// <summary>0..1 how free a spot is of roads, water and the region's border.</summary>
        public float Open(P2 p)
        {
            var hits = _hits ??= new List<SegmentIndex.Hit>();
            float road = 18f, brook = 26f;
            _roads.Query(p, hits);
            foreach (var hit in hits) road = Math.Min(road, hit.Distance);
            var free = RegionMath.SmoothStep(6.5f, 17f, road);
            if (free <= 0f) return 0f;
            _brooks.Query(p, hits);
            foreach (var hit in hits) brook = Math.Min(brook, hit.Distance);
            free = Math.Min(free, RegionMath.SmoothStep(12f, 24f, brook));
            if (free <= 0f) return 0f;
            var border = Math.Min(Math.Min(p.u, _data.sizeU - p.u), Math.Min(p.v, _data.sizeV - p.v));
            free = Math.Min(free, RegionMath.SmoothStep(4f, 34f, border));
            if (free > 0f && _data.lake != null && _data.lake.shore.Length > 2)
                free = Math.Min(free, RegionMath.SmoothStep(16f, 40f, Polygon.SignedDistance(_data.lake.shore, p)));
            return free;
        }

        /// <summary>The land with its ridges, gullies, knolls and hollows.</summary>
        /// <param name="crag">0..1 where loose rock belongs: on the broken ground and a little past its foot.</param>
        /// <param name="lift">How much of the height is a hill's: the hills already have their own steps.</param>
        public float Shape(P2 p, float h, float lift, ref float cliff, ref float crag)
        {
            var open = Open(p);
            foreach (var quiet in _quiet)
            {
                if (open <= 0f) return h;
                open = Math.Min(open, RegionMath.SmoothStep(quiet.Radius, quiet.Radius + quiet.Fade, P2.Distance(p, quiet.At)));
            }

            if (open <= 0f) return h;
            var taken = 0f;
            // Nothing in the land runs straight: the lines are read through a bend of their own.
            var bent = new P2(p.u + 17f * RegionMath.Fbm(p.u / 75f, p.v / 75f, _seed + 5900, 2), p.v + 17f * RegionMath.Fbm(p.u / 75f, p.v / 75f, _seed + 5950, 2));
            float up = 0f, down = 0f;
            for (var i = 0; i < _lines.Count; i++)
            {
                var form = _data.landforms[i];
                var d = _lines[i].Nearest(bent, out var along);
                if (d > form.foot * 2.6f) continue;
                // Wide here, narrow there.
                d += form.foot * (0.5f * RegionMath.Fbm(p.u / 34f, p.v / 34f, _seed + 5000 + i * 13, 2) + 0.05f * RegionMath.Fbm(p.u / 9f, p.v / 9f, _seed + 5007 + i * 13, 2));
                // One side breaks off in a cliff, the other comes down as a slope, and they trade places along the way.
                var on = _lines[i].At(along, out var dir);
                var left = dir.Left;
                var side = ((bent.u - on.u) * left.u + (bent.v - on.v) * left.v) / Math.Max(4f, d);
                var lee = RegionMath.Clamp01(0.5f + 0.9f * side * (RegionMath.Fbm(along / 90f, i * 3.1f, _seed + 5700, 2) + 0.35f > 0f ? 1f : -1f));
                var foot = form.foot * RegionMath.Lerp(0.95f, 1.75f, lee);
                // The crest rises and sinks, with passes one can walk over, and runs out at both ends.
                var saddle = RegionMath.Fbm(along / 34f, i * 5.3f, _seed + 5500, 2);
                var ends = Math.Min(along, _lines[i].Length - along);
                var tall = 0.92f + 0.75f * saddle;
                tall *= 0.45f + 0.55f * RegionMath.SmoothStep(0f, form.foot, ends);
                crag = Math.Max(crag, (1f - RegionMath.SmoothStep(foot * 0.8f, foot * 1.25f, d)) * open * (form.kind == "grota" ? 0.6f : 1f));
                var t = (1f - RegionMath.SmoothStep(form.crest, foot, d)) * open;
                if (t <= 0f) continue;
                taken = Math.Max(taken, t);
                if (form.kind == "grota") down = Math.Max(down, form.height * CampGround.Step(t, 1));
                else
                {
                    up = Math.Max(up, form.height * RegionMath.Clamp(tall, 0.25f, 1.35f) * RegionMath.Lerp(CampGround.Step(t, form.ledges), t, lee * 0.85f));
                    if (lee < 0.5f && t > 0.05f && t < 0.97f) cliff = 1f;
                }
            }

            var relief = _data.relief;
            if (relief.knollHeight > 0f && taken < 1f)
            {
                var k = RegionMath.Fbm(p.u / relief.knollWavelength, p.v / relief.knollWavelength, _seed + 6000, 3);
                var tame = (1f - RegionMath.SmoothStep(9f, 24f, lift)) * (1f - taken);
                var size = 0.7f + 0.75f * RegionMath.Fbm(p.u / 110f, p.v / 110f, _seed + 6100, 2);
                crag = Math.Max(crag, RegionMath.SmoothStep(relief.knollFrom - 0.08f, relief.knollFrom + 0.06f, k) * open * tame);
                var t = RegionMath.SmoothStep(relief.knollFrom, relief.knollFrom + 0.26f, k) * open * tame;
                if (t > 0f)
                {
                    up = Math.Max(up, relief.knollHeight * RegionMath.Clamp(size, 0.35f, 1.3f) * CampGround.Step(t, 1));
                    if (t > 0.08f && t < 0.95f && size > 0.5f) cliff = 1f;
                }

                down = Math.Max(down, relief.hollowDepth * RegionMath.SmoothStep(relief.knollFrom, relief.knollFrom + 0.3f, -k) * open * tame);
            }

            return h + up - down;
        }
    }
}
