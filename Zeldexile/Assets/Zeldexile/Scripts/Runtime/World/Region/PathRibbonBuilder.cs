using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The earth of every road, laid as a strip over the terrain: smooth curves, a ragged edge and the relief the 2.5 m
    /// terrain faces alone cannot draw. The columns of the strip follow the wheel beds of RoadProfile, so their floor, walls
    /// and lips are real shape. Past the road's width the strip keeps going down to the meadow and fades, in patches, into
    /// the exact color of the ground beside it, so earth gives way to grass gradually. It is cut along the terrain's own
    /// creases and carries its own colliders: what is seen is what is walked on (RoadGround).
    /// </summary>
    public static class PathRibbonBuilder
    {
        /// <summary>Holds the colliders of the roads.</summary>
        internal const string Beds = "Terra das estradas";

        // Past the trodden earth, in half widths: the fade into the ground.
        private const float Fade = 1.25f, Out = 1.55f;
        private const float Approach = 6f;
        // Beyond this many metres a stretch is drawn with fewer faces.
        private const float Plain = 62f;
        /// <summary>Height of the main road's earth above the terrain where it has no relief, in metres. The lesser paths run under it.</summary>
        internal const float Lift = 0.010f;

        private enum Scrap : byte { Chip, Flint, Clod }

        /// <summary>One road as its thread leaves it: the strip and what the shared drawing must learn from it, in order.</summary>
        private sealed class Course
        {
            public RoadStrip Strip;
            public readonly List<(P2 center, P2 left, P2 right, float half, bool crowded, bool joined, bool tip)> Rows = new();
            public readonly List<(P2 at, float size, float rise, int salt, int key, Scrap kind, float s)> Stones = new();
            public readonly List<Vector3> Sprigs = new();
            public bool Open;
        }

        // Distances along the path increase in the opposite direction to the Foz bridge.
        // Resolve each end by arc length, including the extra boards over the two banks.
        private readonly struct Crossing
        {
            public readonly float Entry, Exit, HalfWidth, Deck;
            public readonly P2 Start, End, Axis;

            public Crossing(RegionTerrain.BridgeSpan span, float a, float b)
            {
                Axis = (a < b ? span.B - span.A : span.A - span.B).Normalized;
                Entry = Mathf.Min(a, b) - BridgeBuilder.Overlap;
                Exit = Mathf.Max(a, b) + BridgeBuilder.Overlap;
                Start = (a < b ? span.A : span.B) - Axis * BridgeBuilder.Overlap;
                End = (a < b ? span.B : span.A) + Axis * BridgeBuilder.Overlap;
                HalfWidth = span.Data.width * 0.5f;
                Deck = span.Deck;
            }
        }

        /// <summary>Everything about the roads that needs no scene: worked out aside while the scene is being raised.</summary>
        internal sealed class Survey
        {
            internal readonly TrailWear.Ledger Edges = new TrailWear.Ledger();
            internal RoadMap Map;
            internal RoadTangle Tangle;
            internal RoadGround Ground;
            internal List<RoadStrip.Piece>[] Pieces, Meetings;
        }

        /// <summary>Starts on the roads. The field must be complete, and nobody may change it until Build has taken the result.</summary>
        internal static Task<Survey> Begin(RegionTerrain terrain, HeightField field) => Task.Run(() => Plan(terrain, field));

        internal static Survey Plan(RegionTerrain terrain, HeightField field)
        {
            var survey = new Survey();
            // Roads do not depend on each other until they meet in the shared drawing: work them out on every core.
            var count = terrain.PathCount;
            List<RoadJunction> meetings = null;
            var near = new Course[count];
            var far = new Course[count];
            // The longest first and one at a time: the main road takes as long as all the others together.
            var work = new List<int>();
            for (var k = 0; k < count * 2; k++) work.Add(k);
            work.Sort((a, b) => Weight(b).CompareTo(Weight(a)));
            work.Insert(1, -1);
            float Weight(int k) => terrain.PathLineOf(k / 2).Length * (k % 2 == 0 ? 1f : 0.3f);
            Parallel.ForEach(Partitioner.Create(work, EnumerablePartitionerOptions.NoBuffering), k =>
            {
                if (k < 0)
                {
                    meetings = RoadJunction.Find(terrain);
                    return;
                }

                var i = k / 2;
                var plain = k % 2 == 1;
                (plain ? far : near)[i] = BuildPath(terrain, field, i, new GroundColors(field), plain);
            });
            var map = survey.Map = new RoadMap(field);
            for (var i = 0; i < count; i++)
            {
                foreach (var row in near[i].Rows)
                {
                    survey.Edges.Add(row.center, row.left, row.right);
                    map.Add(row.center, row.left, row.right, row.half, row.crowded, row.joined, row.tip);
                }

                map.Close(near[i].Open && !terrain.PathLineOf(i).Closed);
            }

            var tangle = survey.Tangle = new RoadTangle(terrain, field, meetings);
            map.Draw(tangle);
            var seed = terrain.Data.seed;
            Parallel.For(0, count * 2, k => (k % 2 == 1 ? far : near)[k / 2].Strip.Settle(map, tangle, seed));
            tangle.Lay(map, Lift * 1.12f);
            Parallel.For(0, count * 2, k => (k % 2 == 1 ? far : near)[k / 2].Strip.Yield(tangle));
            var strips = new List<RoadStrip>(tangle.Near);
            foreach (var road in near) strips.Add(road.Strip);
            var ground = survey.Ground = new RoadGround(field, strips);
            var pieces = survey.Pieces = new List<RoadStrip.Piece>[count * 3];
            var nets = survey.Meetings = new List<RoadStrip.Piece>[tangle.Near.Count * 3];
            Parallel.For(0, count, i => LayStones(near[i], field, ground));
            Parallel.For(0, count * 3 + nets.Length, k =>
            {
                if (k < count * 3) pieces[k] = (k % 3 == 1 ? far : near)[k / 3].Strip.Pieces(k % 3 == 2);
                else
                {
                    k -= count * 3;
                    nets[k] = (k % 3 == 1 ? tangle.Far : tangle.Near)[k / 3].Pieces(k % 3 == 2);
                }
            });
            foreach (var road in near)
                foreach (var sprig in road.Sprigs)
                {
                    map.At(sprig.x, sprig.y, out var meet);
                    if (meet < 0.35f || tangle.Grass(sprig.x, sprig.y) > 0.5f) survey.Edges.Sprigs.Add(sprig);
                }

            return survey;
        }

        internal static GameObject Build(Transform parent, RegionTerrain terrain, HeightField field, Material material, Task<Survey> work)
        {
            var data = terrain.Data;
            var root = new GameObject("Trilhas");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(data.originX, data.lakeLevel, data.originZ);
            var verge = root.AddComponent<TrailWear>();
            var survey = work.GetAwaiter().GetResult();
            verge.Edges = survey.Edges;
            verge.Map = survey.Map;
            field.Laid = survey.Ground.Over;
            var count = terrain.PathCount;
            var pieces = survey.Pieces;
            var drawing = RegionAssets.Own(root, survey.Map.Finish());
            var shader = Shader.Find("Zeldexile/Trail");
            if (shader != null)
            {
                material = RegionAssets.Own(root, new Material(shader) { name = "Terra batida" });
                var fire = TrailWear.Hearth(field);
                // Only the valley has the camp of the entrance.
                material.SetVector("_Hearth", data.id == "vale_inicial" ? new Vector4(fire.u + data.originX, fire.v + data.originZ, 0f, 0f) : new Vector4(1e6f, 1e6f, 0f, 0f));
                material.SetTexture("_Roads", drawing);
                material.SetVector("_RoadsFrame", survey.Map.Frame(data));
            }

            var beds = new List<(GameObject host, Mesh shape)>();
            var earth = new GameObject(Beds);
            earth.transform.SetParent(root.transform, false);
            for (var i = 0; i < count; i++)
            {
                var name = terrain.PathDataOf(i).name;
                foreach (var piece in pieces[i * 3])
                    Stretch(name, terrain.PathDataOf(i).id, piece, pieces[i * 3 + 1].Find(p => p.Part == piece.Part));
                foreach (var piece in pieces[i * 3 + 2]) Bed(piece);
            }

            var nets = survey.Meetings;
            for (var i = 0; i < nets.Length; i += 3)
            {
                foreach (var piece in nets[i]) Stretch("Encontro de estradas", "encontro", piece, nets[i + 1].Count > 0 ? nets[i + 1][0] : null);
                foreach (var piece in nets[i + 2]) Bed(piece);
            }

            RoadGround.Prepare(beds.ConvertAll(bed => bed.shape));
            foreach (var (host, shape) in beds) host.AddComponent<MeshCollider>().sharedMesh = shape;
            var ground = new GroundColors(field);
            if (field.Data.id == "vale_inicial") Draw("Clareira da fogueira", CampGround(field, ground));
            if (field.Data.id == "vale_inicial") Draw("Chão do curral", CorralGround(field, ground));
            Draw("Encontros das trilhas", Corners(terrain, field, ground, survey.Map));
            return root;

            void Bed(RoadStrip.Piece piece)
            {
                var go = new GameObject("Terra da estrada");
                go.transform.SetParent(earth.transform, false);
                beds.Add((go, RegionAssets.Own(root, piece.ToMesh("Terra da estrada"))));
            }

            // One stretch and its simpler drawing for when it is far.
            void Stretch(string name, string id, RoadStrip.Piece piece, RoadStrip.Piece plain)
            {
                var go = Draw(name, piece.ToMesh("Trilha " + id));
                if (plain == null) return;
                var other = Draw(name + " ao longe", plain.ToMesh("Trilha ao longe " + id));
                other.transform.SetParent(go.transform, false);
                var levels = go.AddComponent<LODGroup>();
                levels.SetLODs(new[]
                {
                    new LOD(0.5f, new Renderer[] { go.GetComponent<MeshRenderer>() }),
                    new LOD(0.0001f, new Renderer[] { other.GetComponent<MeshRenderer>() })
                });
                levels.RecalculateBounds();
                var turn = levels.size / (2f * Plain * Mathf.Tan(27.5f * Mathf.Deg2Rad)) * QualitySettings.lodBias;
                var steps = levels.GetLODs();
                steps[0].screenRelativeTransitionHeight = Mathf.Clamp(turn, 0.01f, 0.99f);
                levels.SetLODs(steps);
            }

            GameObject Draw(string name, Mesh mesh)
            {
                if (mesh == null) return null;
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(root, mesh);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            }
        }

        // Where the columns of one row stand, from the right edge to the left one: metres from the centreline and the share of
        // the ragged edge. They follow the marks of the wheels, so the walls stay sharp wherever the carts wander.
        private static int Columns(RoadProfile profile, in RoadProfile.Section c, float bare, float left, float right, bool plain, float[] x, float[] a)
        {
            var foot = profile.Use == RoadUse.Foot;
            if (!foot && !plain)
            {
                // Out, fade, edge and bank on each side; between them every turn of the marks, in the order they lie here.
                var turns = profile.Turns(c, x);
                x[turns++] = (c.Plus + c.Minus) * 0.5f;
                System.Array.Sort(x, 0, turns);
                var count = turns + 8;
                for (var k = turns - 1; k >= 0; k--) x[k + 4] = Mathf.Clamp(x[k], -right + 0.06f, left - 0.06f);
                x[0] = -right - (Out - 1f) * bare;
                x[1] = -right - (Fade - 1f) * bare;
                x[2] = -right;
                x[3] = (x[4] - right) * 0.5f;
                x[count - 4] = (x[count - 5] + left) * 0.5f;
                x[count - 3] = left;
                x[count - 2] = left + (Fade - 1f) * bare;
                x[count - 1] = left + (Out - 1f) * bare;
                for (var k = 4; k < count - 3; k++) x[k] = Mathf.Max(x[k], x[k - 1] + 0.008f);
                for (var k = count - 4; k > 2; k--) x[k] = Mathf.Min(x[k], x[k + 1] - 0.008f);
                for (var k = 0; k < count; k++)
                    a[k] = Mathf.Sign(x[k]) * RoadMap.Across(Mathf.Abs(x[k]), x[k] > 0f ? left : right, bare);
                a[count - 3] = 1f;
                a[2] = -1f;
                return count;
            }

            var each = foot ? plain ? 3 : 6 : 5;
            var middle = (c.Plus + c.Minus) * 0.5f;
            x[each] = middle;
            for (var side = -1; side <= 1; side += 2)
            {
                var edge = side > 0 ? left : right;
                var bed = side > 0 ? c.Plus : -c.Minus;
                var last = side * middle;
                var n = 0;
                if (foot)
                {
                    if (!plain) Put(bed + 0.17f * c.Trough);
                    Put(bed + 0.36f * c.Trough);
                    if (!plain) Put(bed + 0.60f * c.Trough);
                }
                else
                {
                    var wall = profile.Reach(c, side > 0);
                    Put(bed - (side > 0 ? c.InPlus : c.InMinus) - (wall - bed - (side > 0 ? c.OutPlus : c.OutMinus)));
                    Put(bed);
                    Put(wall);
                }

                Put(edge);
                if (!plain) Put(edge + (Fade - 1f) * bare);
                Put(edge + (Out - 1f) * bare);

                void Put(float at)
                {
                    last = Mathf.Max(at, last + 0.012f);
                    x[each + side * ++n] = side * last;
                }
            }

            for (var k = 0; k <= each * 2; k++)
                a[k] = Mathf.Sign(x[k]) * RoadMap.Across(Mathf.Abs(x[k]), x[k] > 0f ? left : right, bare);
            a[each * 2 - (plain ? 1 : 2)] = 1f;
            a[plain ? 1 : 2] = -1f;
            return each * 2 + 1;
        }

        private static Course BuildPath(RegionTerrain terrain, HeightField field, int index, GroundColors ground, bool plain)
        {
            var line = terrain.PathLineOf(index);
            var data = terrain.PathDataOf(index);
            var profile = RoadProfile.Of(terrain, index);
            var lift = Lift * (data.kind == "principal" ? 1f : data.kind == "secundaria" ? 0.86f : 0.72f);
            var traffic = profile.Use == RoadUse.Cart ? 1f : profile.Use == RoadUse.Farm ? 0.72f : 0f;
            var survey = new Course { Strip = new RoadStrip(data.name) };
            var strip = survey.Strip;
            var vertices = strip.Vertices;
            var marks = strip.Marks;
            float[] columns = new float[48], shares = new float[48];
            var open = false;
            var step = plain ? 1.8f : 0.9f;
            var surveyed = float.NaN;
            var crowded = false;
            var previous = 0f;
            var seed = terrain.Data.seed + index * 13;
            var crossings = new List<Crossing>();
            foreach (var span in terrain.Bridges)
                if (line.Nearest(span.A, out var a) < 0.25f && line.Nearest(span.B, out var b) < 0.25f)
                    crossings.Add(new Crossing(span, a, b));

            // Where the road goes on in the region beside this one, both strips end on the shared line in the same section.
            var meets = !data.meets ? float.NaN : AtTheEdge(line.At(0f, out _)) ? 0f : line.Length;
            bool AtTheEdge(P2 p) => p.u < 0.05f || p.v < 0.05f || p.u > field.Data.sizeU - 0.05f || p.v > field.Data.sizeV - 0.05f;
            var common = new RoadProfile(data, line.Length, 4021);

            for (var row = 0; row * step < line.Length - 0.01f; row++)
            {
                var s = row * step;
                var crossing = default(Crossing);
                var distance = float.PositiveInfinity;
                var entering = false;
                foreach (var candidate in crossings)
                {
                    var d = Mathf.Max(candidate.Entry - s, s - candidate.Exit);
                    if (d >= distance) continue;
                    crossing = candidate;
                    distance = d;
                    entering = candidate.Entry - s > s - candidate.Exit;
                }

                if (distance < -step * 0.5f)
                {
                    open = false;
                    continue;
                }

                // Replace the nearest row by an exact transverse seam. Extra close rows let the
                // compacted shoulder roll down into contact shadow just below the last plank.
                if (distance < step * 0.5f)
                {
                    var at = entering ? crossing.Entry : crossing.Exit;
                    if (entering) Row(at - 0.22f, crossing, 0.22f, true);
                    Row(at, crossing, 0f, entering);
                    if (!entering) Row(at + 0.22f, crossing, 0.22f, false);
                }
                else
                {
                    // Follow the steeper banks at half pitch without shifting the sample phase
                    // anywhere else along the path.
                    var refine = distance >= step && distance <= Approach;
                    if (refine && !entering) Row(s - step * 0.5f, crossing, distance - step * 0.5f, false);
                    Row(s, crossing, distance, entering);
                    if (refine && entering) Row(s + step * 0.5f, crossing, distance - step * 0.5f, true);
                }
            }
            // Meet the very first row again, including width, edge noise and tangent.
            if (line.Closed && open) Row(0f, default, float.PositiveInfinity, false);
            if (meets > 0f && open) Row(line.Length, default, float.PositiveInfinity, false);
            survey.Open = open;

            // kind: 0 a row of the survey; 1 one more of a tight bend; 2 one between two of the survey, only for the relief.
            void Row(float s, Crossing crossing, float distance, bool entering, int kind = 0)
            {
                var p = line.At(Mathf.Clamp(s, 0f, line.Length), out var dir);
                var tight = false;
                var limit = distance >= Approach ? line.Round(s, ref p, ref dir, out tight) : 0f;
                if (kind == 0 && s >= step * 0.99f && distance > Approach + step)
                {
                    if (tight)
                    {
                        Row(s - step * (2f / 3f), crossing, distance, entering, 1);
                        Row(s - step / 3f, crossing, distance, entering, 1);
                    }
                    else if (!plain && open) Row(s - step * 0.5f, crossing, distance, entering, 2);
                }
                if (distance >= Approach && OverWater(terrain, field, p))
                {
                    open = false;
                    return;
                }

                var meet = float.IsNaN(meets) ? 0f : 1f - RegionMath.SmoothStep(0f, 9f, Mathf.Abs(s - meets));
                if (meet > 0f)
                {
                    // Square to the border, so the last row lies along it.
                    var square = p.v < 20f || p.v > field.Data.sizeV - 20f ? new P2(0f, Mathf.Sign(dir.v)) : new P2(Mathf.Sign(dir.u), 0f);
                    dir = P2.Lerp(dir, square, meet * meet).Normalized;
                }

                var seam = line.Closed ? RegionMath.SmoothStep(line.Length - 5f, line.Length, s) : 0f;
                var half = terrain.PathHalfWidth(index, s);
                if (seam > 0f) half = Mathf.Lerp(half, terrain.PathHalfWidth(index, 0f), seam);
                float Wander(float at, float side) =>
                    RegionMath.Noise(at / 1.7f, side * 5f, seed) * 0.32f +
                    RegionMath.Noise(at / 6f, side * 9f, seed + 1) * 0.25f;
                var positive = Wander(s, 1f);
                var negative = Wander(s, -1f);
                if (seam > 0f)
                {
                    positive = Mathf.Lerp(positive, Wander(0f, 1f), seam);
                    negative = Mathf.Lerp(negative, Wander(0f, -1f), seam);
                }

                if (meet > 0f)
                {
                    half = Mathf.Lerp(half, data.width * 0.5f, meet);
                    positive *= 1f - meet;
                    negative *= 1f - meet;
                }

                var grade = (terrain.PathHeight(index, s + 2f) - terrain.PathHeight(index, s - 2f)) * 0.25f;
                var free = RegionMath.SmoothStep(0f, Approach, distance);
                var section = profile.Straighten(profile.At(s, half, grade), free);
                if (meet > 0f)
                {
                    section = RoadProfile.Section.Lerp(section, common.At(0f, half, 0f), meet);
                    section.S = s;
                }

                // The earth reaches past the wheels, however ragged its edge.
                var bare = half * 1.05f;
                var leftWidth = Mathf.Max(bare + positive, profile.Reach(section, true) + 0.14f);
                var rightWidth = Mathf.Max(bare + negative, profile.Reach(section, false) + 0.14f);
                var across = Columns(profile, section, bare, leftWidth, rightWidth, plain, columns, shares);
                // No relief on a bridge's doorstep, and it dies away where a road ends in the open.
                var settle = RegionMath.SmoothStep(0.4f, 4.5f, distance);
                var tail = line.Closed ? 1f : RegionMath.SmoothStep(0f, 3.2f, Mathf.Min(s, line.Length - s));
                if (meet > 0f) tail = RegionMath.SmoothStep(0f, 3.2f, meets > 0f ? s : line.Length - s);
                var closing = line.Closed && s < previous - step;
                var told = closing ? line.Length : s;
                var left = dir.Left;
                var start = vertices.Count;

                P2 Spot(float x, float a, out float squeeze)
                {
                    var reach = (x > 0f ? leftWidth : rightWidth) + (Out - 1f) * bare;
                    squeeze = limit * x > 0f ? Mathf.Clamp01(Mathf.Abs(limit) / reach) : 1f;
                    var point = p + left * (x * squeeze);
                    if (distance >= Approach) return point;
                    var lip = entering ? crossing.Start : crossing.End;
                    var run = crossing.Axis * ((entering ? -1f : 1f) * distance * 0.65f);
                    var aligned = lip + run + crossing.Axis.Left * (a * crossing.HalfWidth);
                    return P2.Lerp(aligned, point, free);
                }

                for (var k = 0; k < across; k++)
                {
                    var a = shares[k];
                    var point = Spot(columns[k], a, out var squeeze);
                    var u = point.u;
                    var v = point.v;
                    if (!field.Contains(u, v))
                    {
                        u = Mathf.Clamp(u, 0f, field.Data.sizeU);
                        v = Mathf.Clamp(v, 0f, field.Data.sizeV);
                    }

                    a *= squeeze;
                    var x = columns[k] * squeeze;
                    var camp = TrailWear.CampEdge(field, point);
                    var calm = settle * RegionMath.SmoothStep(0.1f, 1.7f, camp);
                    var here = calm * tail;
                    profile.Cut(section, x, a, out var height, out var bed, out var turf);
                    strip.Relief.Add(new Vector4(height * here, bed * Mathf.Lerp(0.45f, 1f, here), turf * here, calm));
                    var top = field.Bare(u, v) + lift * Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(0.7f, Out, Mathf.Abs(a)));
                    var color = ground.At(u, v);
                    if (distance < Approach)
                    {
                        var shade = 1f - RegionMath.SmoothStep(0f, 0.62f, distance);
                        var wear = 1f - RegionMath.SmoothStep(0.8f, 1.35f, Mathf.Abs(a));
                        top = Mathf.Lerp(top, Mathf.Min(top, crossing.Deck - 0.025f), shade * wear);
                        color *= 1f - (0.26f * shade + 0.07f * (1f - free)) * wear;
                    }
                    vertices.Add(new Vector3(u, top, v));
                    strip.Normals.Add(Normal(field, u, v));
                    strip.Colors.Add(color);
                    marks.Add(new Vector4(a, told, camp, traffic));
                }

                if (!plain && kind != 2)
                {
                    P2 Edge(float x, float a)
                    {
                        var point = Spot(x, a, out var squeeze);
                        return squeeze < 1f ? p + left * x : point;
                    }

                    var centerline = Spot(0f, 0f, out _);
                    var leftEdge = Edge(leftWidth, 1f);
                    var rightEdge = Edge(-rightWidth, -1f);
                    if (float.IsNaN(surveyed) || Mathf.Abs(s - surveyed) > 5f)
                    {
                        surveyed = s;
                        crowded = Company(p, 17f);
                    }
                    survey.Rows.Add((centerline, leftEdge, rightEdge, half, crowded, open, s < 0.01f && !line.Closed));

                    // Runoff leaves the occasional little bank of larger stones along one
                    // shoulder. Keep the walking lane, bridge mouths and camp apron clear.
                    var salt = RegionMath.Hash(seed, Mathf.RoundToInt(s * 10f));
                    if (distance > Approach && limit == 0f && s > 0.1f &&
                        (salt & 1023) < 41f + 35f * traffic && TrailWear.CampEdge(field, centerline) > 2f && !(crowded && Company(p, 7f)))
                    {
                        var edge = (salt & 1024) == 0 ? rightEdge : leftEdge;
                        var offset = (edge - centerline).Normalized;
                        if (field.Contains(edge.u, edge.v) && field.NormalY(edge.u, edge.v) > 0.97f)
                            for (var i = 0; i < 3; i++)
                            {
                                float RandomAt(int key) => RegionMath.Hash01(unchecked((int)salt), i, key);
                                var size = i == 0 ? 0.11f + RandomAt(0) * 0.096f : 0.034f + RandomAt(0) * 0.062f;
                                var along = (i == 0 ? 0f : i == 1 ? -1f : 1f) * (0.18f + 0.27f * RandomAt(1));
                                survey.Stones.Add((edge + offset * ((RandomAt(2) - 0.48f) * 0.32f) + offset.Left * along, size,
                                    size * 0.23f, unchecked((int)salt), i, Scrap.Flint, s));
                            }
                    }
                }

                if (!plain && limit == 0f && distance > 1.2f && tail > 0.5f) Litter(s, section, bare, leftWidth, rightWidth);

                if (open)
                {
                    var prev = start - across;
                    var part = Mathf.FloorToInt((closing ? previous : (previous + s) * 0.5f) / RoadStrip.Stretch);
                    for (var k = 0; k < across - 1; k++)
                    {
                        // Follow crests by choosing the diagonal closest to the actual soil.
                        // Both splits wind clockwise seen from above.
                        var a = prev + k;
                        var b = start + k;
                        if (Deviation(a, b + 1) > Deviation(a + 1, b) + 0.004f)
                        {
                            strip.Add(a, a + 1, b, part);
                            strip.Add(a + 1, b + 1, b, part);
                        }
                        else
                        {
                            strip.Add(a, b + 1, b, part);
                            strip.Add(a, a + 1, b + 1, part);
                        }
                    }
                }

                open = true;
                previous = s;

                // What gathers where no wheel passes: chips thrown out of the beds and tufts that got hold of the crown and banks.
                void Litter(float at, RoadProfile.Section c, float width, float plus, float minus)
                {
                    var salt = unchecked((int)RegionMath.Hash(seed + 5, Mathf.RoundToInt(at * 20f)));
                    var wheels = profile.Use != RoadUse.Foot;
                    // Grass between the wheels.
                    if (wheels)
                        for (var i = 16; i < 25; i++)
                            Tuft(Mathf.Lerp(c.Minus + 0.38f, c.Plus - 0.38f, RegionMath.Hash01(salt, i, 0)), i, 0.70f);
                    // And on the banks, where the meadow comes in.
                    for (var i = 5; i < 9; i++)
                    {
                        var side = (i & 1) == 0 ? 1f : -1f;
                        Tuft(side * ((side > 0f ? plus : minus) + Mathf.Lerp(-0.45f, 0.30f, RegionMath.Hash01(salt, i, 0))), i, 0.60f);
                    }

                    // Stones the wheels threw out, lying where none passes.
                    for (var i = 9; i < 11; i++)
                    {
                        var x = Mathf.Lerp(-minus, plus, RegionMath.Hash01(salt, i, 0)) * 1.06f;
                        var free = 1f - Mathf.Clamp01(profile.Bed(c, x));
                        if (RegionMath.Hash01(salt, i, 2) > free * (0.10f + 0.24f * traffic)) continue;
                        var size = Mathf.Lerp(0.014f, 0.062f, Mathf.Pow(RegionMath.Hash01(salt, i, 3), 2.6f));
                        Drop(x, i, size, size * 0.30f, Scrap.Flint);
                    }

                    // Crumbs of the walls, in little heaps along the lips.
                    if (wheels)
                        for (var i = 11; i < 16; i++)
                        {
                            var heap = RegionMath.Noise(at / 1.6f, i & 3, seed + 77);
                            if (RegionMath.Hash01(salt, i, 2) > (0.16f + 0.55f * Mathf.Clamp01(heap)) * (0.45f + 0.55f * traffic)) continue;
                            var side = (i & 1) == 0 ? 1f : -1f;
                            var bed = side > 0f ? c.Plus : -c.Minus;
                            var inside = (i & 2) != 0;
                            var wall = profile.Reach(c, side > 0f) - bed - (side > 0f ? c.OutPlus : c.OutMinus);
                            var reach = (wall + (inside ? side > 0f ? c.InPlus : c.InMinus : side > 0f ? c.OutPlus : c.OutMinus)
                                         + Mathf.Lerp(-0.08f, 0.14f, RegionMath.Hash01(salt, i, 4))) * (inside ? -1f : 1f);
                            var size = Mathf.Lerp(0.014f, 0.050f, Mathf.Pow(RegionMath.Hash01(salt, i, 3), 1.8f));
                            Drop(side * (bed + reach), i, size, size * 0.34f, Scrap.Clod);
                        }

                    P2 Place(float x, int i) => p + left * x + dir * ((RegionMath.Hash01(salt, i, 1) - 0.5f) * 0.45f);

                    void Tuft(float x, int i, float share)
                    {
                        var a = Mathf.Sign(x) * RoadMap.Across(Mathf.Abs(x), x > 0f ? plus : minus, width);
                        var point = Place(x, i);
                        if (RegionMath.Hash01(salt, i, 2) > profile.Turf(c, x, a) * share) return;
                        if (!field.Contains(point.u, point.v) || TrailWear.CampEdge(field, point) < 1f) return;
                        survey.Sprigs.Add(new Vector3(point.u, point.v, 0.35f + 0.65f * RegionMath.Hash01(salt, i, 3)));
                    }

                    void Drop(float x, int i, float size, float rise, Scrap kind)
                    {
                        var point = Place(x, i);
                        if (field.Contains(point.u, point.v) && TrailWear.CampEdge(field, point) > 1f)
                            survey.Stones.Add((point, size, rise, salt, i, kind, at));
                    }
                }
            }

            // Whether another path passes near.
            bool Company(P2 p, float within)
            {
                for (var other = 0; other < terrain.PathCount; other++)
                    if (other != index && terrain.PathLineOf(other).Nearest(p, out _) < within) return true;
                return false;
            }

            float Deviation(int a, int b)
            {
                var mid = (vertices[a] + vertices[b]) * 0.5f;
                var reach = Mathf.Abs((marks[a].x + marks[b].x) * 0.5f);
                var raised = lift * Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(0.7f, Out, reach));
                return Mathf.Abs(field.Bare(mid.x, mid.z) + raised - mid.y);
            }

            strip.Drape(field);
            if (plain) return survey;
            foreach (var crossing in crossings)
            {
                Gravel(crossing.Start, crossing.Axis * -1f, crossing.HalfWidth, seed + (int)crossing.Entry, crossing.Entry);
                Gravel(crossing.End, crossing.Axis, crossing.HalfWidth, seed + (int)crossing.Exit, crossing.Exit);
            }

            return survey;

            // Tiny chips pressed into the earth gather in two loose fans by each pair of posts.
            // They share the trail mesh, material and culling, with no extra colliders or draws.
            void Gravel(P2 lip, P2 outward, float half, int salt, float s)
            {
                for (var i = 0; i < 48; i++)
                {
                    float RandomAt(int key) => RegionMath.Hash01(salt, i, key);
                    var size = Mathf.Lerp(0.018f, 0.076f, RandomAt(0) * RandomAt(0));
                    var lateral = half * (i % 2 == 0 ? 1f : -1f) * (0.18f + 0.93f * Mathf.Sqrt(RandomAt(1)));
                    var p = lip + outward * (0.12f + RandomAt(2) * RandomAt(2) * 1.25f) + outward.Left * lateral;
                    survey.Stones.Add((p, size, size * 0.42f, salt, i, Scrap.Chip, s));
                }
            }
        }

        /// <summary>Loose stones on the finished relief: part of the drawing of their stretch, nothing to stumble on.</summary>
        private static void LayStones(Course survey, HeightField field, RoadGround ground)
        {
            var strip = survey.Strip;
            var known = new HashSet<int>(strip.Part);
            foreach (var (at, size, rise, salt, key, kind, s) in survey.Stones)
            {
                var flat = kind == Scrap.Flint;
                var part = Mathf.FloorToInt(s / RoadStrip.Stretch);
                if (!known.Contains(part) || !field.Contains(at.u, at.v)) continue;
                float RandomAt(int k) => RegionMath.Hash01(salt, key, k);
                var y = field.Bare(at.u, at.v) + ground.Over(at.u, at.v);
                var c = Color.Lerp(new Color(0.41f, 0.34f, 0.27f, 0f), new Color(0.85f, 0.75f, 0.57f, 0f), RandomAt(3));
                if (flat) c = Color.Lerp(c, new Color(0.57f, 0.55f, 0.48f, 0f), 0.49f);
                if (kind == Scrap.Clod) c = Color.Lerp(new Color(0.42f, 0.29f, 0.205f, 0f), new Color(0.60f, 0.43f, 0.30f, 0f), RandomAt(3));
                var center = strip.Vertices.Count;
                var top = new Vector3(at.u, y + rise, at.v);
                Point(top, Vector3.up, c);
                for (var n = 0; n < 5; n++)
                {
                    var angle = RandomAt(4) * (Mathf.PI * 2f) + n * (Mathf.PI * 0.4f);
                    var r = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle) * 0.72f);
                    var extent = r * (size * (1f + RandomAt(5 + n) * 0.42f));
                    Point(top + extent * 0.72f - Vector3.up * (size * (flat ? 0.076f : 0.21f)), (Vector3.up + r).normalized, c * 0.89f);
                    Point(new Vector3(at.u, y - 0.028f, at.v) + extent, r.normalized, c * 0.59f);
                    var cur = center + 1 + n * 2;
                    var next = center + 1 + (n + 1) % 5 * 2;
                    strip.Add(center, next, cur, part);
                    strip.Add(cur, next, next + 1, part);
                    strip.Add(cur, next + 1, cur + 1, part);
                }
            }

            void Point(Vector3 at, Vector3 normal, Color color)
            {
                strip.Vertices.Add(at);
                strip.Normals.Add(normal);
                strip.Colors.Add(color);
                strip.Marks.Add(new Vector4(0f, 0f, 0f, -2f)); // modelled gravel
            }
        }

        /// <summary>On a bridge span or in a stream ford there is no earth to draw.</summary>
        private static bool OverWater(RegionTerrain terrain, HeightField field, P2 p)
        {
            foreach (var b in terrain.Bridges)
            {
                var d = RegionMath.SegmentDistance(p, b.A, b.B, out var t);
                if (d < b.Data.width && t > 0.0f && t < 1f) return true;
            }

            return field.Contains(p.u, p.v) && field.Nearest(p.u, p.v).Water != WaterKind.None;
        }

        internal static Vector3 Normal(HeightField field, float u, float v)
        {
            const float e = 0.5f;
            var dx = (field.Bare(u + e, v) - field.Bare(u - e, v)) / (2f * e);
            var dz = (field.Bare(u, v + e) - field.Bare(u, v - e)) / (2f * e);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        // Earth between the strips of two paths that meet, and past the end of one: whole faces of the terrain, with its own
        // corners and creases. What they show comes from the shared drawing, so only the open curve of the corner is seen.
        private static Mesh Corners(RegionTerrain terrain, HeightField field, GroundColors ground, RoadMap map)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var marks = new List<Vector4>();
            var faces = new List<int>();
            var made = new Dictionary<(int, int), int>();
            var cell = field.Cell;
            foreach (var (i, j) in map.Bare(cell))
            {
                if (!field.Contains(i * cell, j * cell) || !field.Contains((i + 1) * cell, (j + 1) * cell)) continue;
                if (field.IsCut(i, j) || UnderDeck(terrain, i * cell, j * cell, cell)) continue;
                if (field.Nearest((i + 0.5f) * cell, (j + 0.5f) * cell).Water != WaterKind.None) continue;
                int a = Corner(i, j), b = Corner(i, j + 1), c = Corner(i + 1, j + 1), d = Corner(i + 1, j);
                faces.AddRange(field.MainDiagonal(i, j) ? new[] { a, b, c, a, c, d } : new[] { a, b, d, b, c, d });
            }

            if (faces.Count == 0) return null;
            var mesh = new Mesh { name = "Encontros das trilhas" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, marks);
            mesh.SetUVs(1, new List<Vector4>(new Vector4[vertices.Count])); // no beds, no turf
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            return mesh;

            int Corner(int i, int j)
            {
                if (made.TryGetValue((i, j), out var known)) return known;
                float u = i * cell, v = j * cell;
                vertices.Add(new Vector3(u, field.Bare(u, v) + Lift * 0.10f, v));
                normals.Add(Normal(field, u, v));
                colors.Add(ground.At(u, v));
                marks.Add(new Vector4(2f, 0f, TrailWear.CampEdge(field, new P2(u, v)), 0f));
                return made[(i, j)] = vertices.Count - 1;
            }
        }

        /// <summary>Does this square of ground reach under the boards of a bridge, the ones over the banks included?</summary>
        private static bool UnderDeck(RegionTerrain terrain, float u, float v, float cell)
        {
            foreach (var span in terrain.Bridges)
            {
                var axis = (span.B - span.A).Normalized;
                var half = span.Data.width * 0.5f;
                var length = P2.Distance(span.A, span.B) + BridgeBuilder.Overlap * 2f;
                var start = span.A - axis * BridgeBuilder.Overlap;
                float near = float.MaxValue, far = float.MinValue, left = float.MaxValue, right = float.MinValue;
                for (var k = 0; k < 4; k++)
                {
                    var d = new P2(u + (k & 1) * cell, v + (k >> 1) * cell) - start;
                    float along = P2.Dot(d, axis), across = P2.Cross(axis, d);
                    near = Mathf.Min(near, along);
                    far = Mathf.Max(far, along);
                    left = Mathf.Min(left, across);
                    right = Mathf.Max(right, across);
                }
                if (far > 0f && near < length && right > -half && left < half) return true;
            }
            return false;
        }

        private static Mesh CampGround(HeightField field, GroundColors ground)
        {
            const float step = 1f / 3f;
            int side = Mathf.CeilToInt((TrailWear.CampEast - TrailWear.CampWest) / step) + 1, rows = Mathf.CeilToInt((TrailWear.CampNorth - TrailWear.CampSouth) / step) + 1;
            var hearth = TrailWear.Hearth(field);
            var strip = new RoadStrip("Clareira da fogueira");
            var marks = strip.Marks;
            for (var j = 0; j < rows; j++)
            for (var i = 0; i < side; i++)
            {
                var p = hearth + new P2(TrailWear.CampWest + i * step, TrailWear.CampSouth + j * step);
                var edge = TrailWear.CampEdge(field, p);
                strip.Vertices.Add(new Vector3(p.u, field.Bare(p.u, p.v) + Lift * 0.23f, p.v));
                strip.Normals.Add(Normal(field, p.u, p.v));
                var soil = ground.At(p.u, p.v);
                soil.a *= TrailWear.CampShade(p - hearth);
                strip.Colors.Add(soil);
                marks.Add(new Vector4(Corral.Mud(p), P2.Distance(p, hearth), edge, -1f));
                strip.Relief.Add(Vector4.zero);
                if (i == 0 || j == 0) continue;
                var at = j * side + i;
                if (edge > 1.12f && marks[at - 1].z > 1.12f &&
                    marks[at - side].z > 1.12f && marks[at - side - 1].z > 1.12f) continue;
                strip.Add(at, at - side, at - side - 1, 0);
                strip.Add(at, at - side - 1, at - 1, 0);
            }

            strip.Drape(field);
            return strip.Pieces()[0].ToMesh("Terra junto ao fogo");
        }

        /// <summary>The trodden earth and the mud of the corral, on the same grid as the ground of the camp and only where that one
        /// does not reach, so the two meet without a seam. The first number of each mark is how much mud there is (Trail.shader).</summary>
        private static Mesh CorralGround(HeightField field, GroundColors ground)
        {
            const float step = 1f / 3f;
            var corner = TrailWear.Hearth(field) + new P2(TrailWear.CampWest, TrailWear.CampSouth);
            int campSide = Mathf.CeilToInt((TrailWear.CampEast - TrailWear.CampWest) / step), campRows = Mathf.CeilToInt((TrailWear.CampNorth - TrailWear.CampSouth) / step);
            int west = Mathf.FloorToInt((Corral.U + Corral.West - corner.u) / step), south = Mathf.FloorToInt((Corral.V + Corral.South - corner.v) / step);
            int side = Mathf.CeilToInt((Corral.East - Corral.West) / step) + 2, rows = Mathf.CeilToInt((Corral.North - Corral.South) / step) + 2;
            var strip = new RoadStrip("Chão do curral");
            var marks = strip.Marks;
            for (var j = 0; j < rows; j++)
            for (var i = 0; i < side; i++)
            {
                var p = corner + new P2((west + i) * step, (south + j) * step);
                var edge = TrailWear.CampEdge(field, p);
                strip.Vertices.Add(new Vector3(p.u, field.Bare(p.u, p.v) + Lift * 0.23f, p.v));
                strip.Normals.Add(Normal(field, p.u, p.v));
                strip.Colors.Add(ground.At(p.u, p.v));
                marks.Add(new Vector4(Corral.Mud(p), 0f, edge, -1f));
                strip.Relief.Add(Vector4.zero);
                if (i == 0 || j == 0) continue;
                // This square belongs to the camp.
                if (west + i > 0 && west + i <= campSide && south + j > 0 && south + j <= campRows) continue;
                var at = j * side + i;
                if (edge > 1.12f && marks[at - 1].z > 1.12f && marks[at - side].z > 1.12f && marks[at - side - 1].z > 1.12f) continue;
                strip.Add(at, at - side, at - side - 1, 0);
                strip.Add(at, at - side - 1, at - 1, 0);
            }

            strip.Drape(field);
            return strip.Pieces()[0].ToMesh("Terra do curral");
        }

        // Sample the same triangle and vertex colours as the surrounding terrain. A nearest
        // sample would leave a 2.5 m checkerboard at the edge of a narrow trail.
        internal sealed class GroundColors
        {
            private readonly HeightField _field;
            private readonly Dictionary<int, Color> _cache = new();

            public GroundColors(HeightField field) => _field = field;

            public Color At(float u, float v)
            {
                var x = u / _field.Cell;
                var z = v / _field.Cell;
                var i = Mathf.FloorToInt(x);
                var j = Mathf.FloorToInt(z);
                x -= i;
                z -= j;
                var diagonal = _field.MainDiagonal(i, j);
                var a = diagonal ? 1f - Mathf.Max(x, z) : Mathf.Max(0f, 1f - x - z);
                var c = diagonal ? Mathf.Min(x, z) : Mathf.Max(0f, x + z - 1f);
                return Corner(i, j) * a + Corner(i + 1, j + 1) * c +
                       Corner(i + 1, j) * (x - c) + Corner(i, j + 1) * (z - c);
            }

            private Color Corner(int i, int j)
            {
                i = Mathf.Clamp(i, 0, _field.CountU - 1);
                j = Mathf.Clamp(j, 0, _field.CountV - 1);
                var key = i + j * _field.CountU;
                if (_cache.TryGetValue(key, out var color)) return color;
                var u = i * _field.Cell;
                var v = j * _field.Cell;
                var hash = Mathf.Abs(Mathf.Sin(u * 12.9898f + v * 78.233f) * 43758.5453f) % 1f;
                ref var s = ref _field.At(i, j);
                color = NaturePalette.Ground(s, s.H, _field.NormalY(u, v), hash);
                var water = 1f - RegionMath.SmoothStep(0.5f, 5f, Mathf.Min(s.StreamDistance, s.LakeDistance));
                color.a = 1f - water * 0.20f - Mathf.Max(s.Forest, 0.5f * s.SparseForest) * 0.19f;
                _cache.Add(key, color);
                return color;
            }
        }
    }
}
