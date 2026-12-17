using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Wooden footbridges in one building language: planks across two beams, posts with a rope rail, piles in the
    /// water on long spans and stones at the abutments. Decorative joinery is drawn in two batches per crossing.
    /// The walkable part is one continuous box, so feet never catch between planks.
    /// </summary>
    public static class BridgeBuilder
    {
        public const float DeckThickness = 0.4f;
        public const float RailHeight = 1.0f;
        /// <summary>The deck runs this far into the ground at each end, so the path meets it without a gap.</summary>
        public const float Overlap = 1.2f;

        public sealed class Built
        {
            public string Id;
            public string Name;
            public GameObject Root;
            public Vector3 A;
            public Vector3 B;
            public float Width;
            /// <summary>World Y of the walking surface.</summary>
            public float DeckY;
        }

        public static List<Built> Build(Transform parent, RegionTerrain terrain, HeightField field, InstancedNature nature,
            Func<string, InstancedNature.Kind> kindOf)
        {
            var list = new List<Built>();
            var root = new GameObject("Pontes").transform;
            root.SetParent(parent, false);
            var data = terrain.Data;
            var origin = new Vector3(data.originX, data.lakeLevel, data.originZ);
            foreach (var span in terrain.Bridges)
                list.Add(BuildOne(root, span, field, origin, nature, kindOf));
            return list;
        }

        private static Built BuildOne(Transform root, RegionTerrain.BridgeSpan span, HeightField field, Vector3 origin,
            InstancedNature nature, Func<string, InstancedNature.Kind> kindOf)
        {
            var rng = new System.Random(RegionMath.HashString(span.Data.id));
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var a = origin + new Vector3(span.A.u, span.Deck, span.A.v);
            var b = origin + new Vector3(span.B.u, span.Deck, span.B.v);
            var axis = b - a;
            axis.y = 0f;
            var length = axis.magnitude;
            var forward = axis / length;
            var rotation = Quaternion.LookRotation(forward, Vector3.up);
            var right = rotation * Vector3.right;
            var mid = (a + b) * 0.5f;
            var width = span.Data.width;
            var deckY = mid.y;
            var total = length + Overlap * 2f;

            var go = new GameObject(span.Data.name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(mid, rotation);

            // Walking surface: one box under the planks' top, running into the ground at both ends.
            var deck = go.AddComponent<BoxCollider>();
            deck.center = new Vector3(0f, -DeckThickness / 2f, 0f);
            deck.size = new Vector3(width, DeckThickness, total);

            var joinery = go.AddComponent<BridgeCarpentry>();
            joinery.Build(width, length, origin.y + span.WaterSurface, rng);

            foreach (var side in new[] { -1f, 1f })
            {
                // Rail collider: posts and rope keep the player on the deck.
                var rail = go.AddComponent<BoxCollider>();
                rail.center = new Vector3(side * (width / 2f + 0.1f), RailHeight / 2f, 0f);
                rail.size = new Vector3(0.2f, RailHeight, length);
            }

            // Piles in the water on long spans.
            if (length > 9f)
            {
                var count = Mathf.FloorToInt(length / 6f);
                for (var i = 1; i <= count; i++)
                {
                    var z = -length / 2f + length * i / (count + 1);
                    var depth = float.PositiveInfinity;
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var p = mid + forward * z + right * side * (width / 2f - 0.3f);
                        var ground = field.WorldY(p.x - origin.x, p.z - origin.z) - 0.4f;
                        var topY = deckY - BridgeCarpentry.BeamDepth;
                        depth = Mathf.Min(depth, topY - ground);
                        if (topY - ground < 0.3f) continue;
                        joinery.Pile(new Vector3(side * (width / 2f - 0.3f), ground - deckY, z));
                        var col = new GameObject("Pilar").AddComponent<CapsuleCollider>();
                        col.transform.SetParent(go.transform, false);
                        col.transform.position = new Vector3(p.x, (ground + topY) / 2f, p.z);
                        col.height = topY - ground;
                        col.radius = 0.15f;
                    }
                    if (depth > 0.3f) joinery.Trestle(z, depth);
                }
            }

            joinery.Finish();

            // Stepped, moss-covered banks. Follow the ground rather than the
            // deck plane, leaving the full width of the approach to the road.
            var stones = new[] { kindOf("rocha_0"), kindOf("rocha_1"), kindOf("rocha_2") };
            var fern = kindOf("samambaia_0");
            foreach (var end in new[] { -1f, 1f })
            foreach (var side in new[] { -1f, 1f })
            {
                for (var i = 0; i < 5; i++)
                {
                    var scale = (1f - 0.13f * i) * R(0.81f, 1.04f);
                    var p = mid + forward * end * (length / 2f - 0.45f + i * 0.66f)
                        + right * side * (width / 2f + 0.66f + i * 0.18f + R(-0.12f, 0.12f));
                    p.y = field.WorldY(p.x - origin.x, p.z - origin.z);
                    if (p.y < origin.y + span.WaterSurface) continue;
                    var size = new Vector3(0.92f, R(0.65f, 0.99f), 1.14f) * scale;
                    Put(nature, stones[rng.Next(stones.Length)], p - Vector3.up * scale * 0.14f,
                        rotation * Quaternion.Euler(0f, R(-22f, 22f), 0f), size, scale);
                    if (i == 0 || i == 3) continue;
                    p += right * side * R(0.24f, 0.52f) - forward * end * 0.32f;
                    p.y = field.WorldY(p.x - origin.x, p.z - origin.z) - 0.03f;
                    Put(nature, fern, p, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one * R(0.7f, 1.2f), 1f);
                }
            }

            return new Built { Id = span.Data.id, Name = span.Data.name, Root = go, A = a, B = b, Width = width, DeckY = deckY };
        }

        private static void Put(InstancedNature nature, InstancedNature.Kind kind, Vector3 position, Quaternion rotation, Vector3 scale, float radius)
        {
            if (kind == null || kind.Near == null) return;
            nature.Add(kind, Matrix4x4.TRS(position, rotation, scale), radius);
        }
    }
}
