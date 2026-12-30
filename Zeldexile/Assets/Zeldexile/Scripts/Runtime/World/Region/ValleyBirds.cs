using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>The birds of the valley by day: flocks of maritacas between the orchards, vultures circling the heights,
    /// herons in the shallows and canaries on the ground that take wing when the hero comes near; over the woods of the
    /// south, the same ones and the gulls of its beaches. Each flock is one moving mesh; far flocks are neither moved nor
    /// drawn.</summary>
    internal sealed class ValleyBirds : MonoBehaviour
    {
        internal RegionWorld World;
        internal Transform Hero;
        private Combat.Health _heroLife;
        /// <summary>The free camera scares no bird.</summary>
        private bool HeroHidden => (_heroLife != null || Hero.TryGetComponent(out _heroLife)) && _heroLife.Untouchable;
        internal readonly List<Flock> Flocks = new List<Flock>();
        private float _awake = 1f;
        private bool _settled;
        private AudioClip _flutter;

        internal static ValleyBirds Build(RegionWorld world, Transform root)
        {
            var south = world.Data.id == RegionIds.South;
            if (world.Data.id != RegionIds.Valley && !south) return null;
            var go = new GameObject(south ? "Aves da mata" : "Aves do vale");
            go.transform.SetParent(root, false);
            var birds = go.AddComponent<ValleyBirds>();
            birds.World = world;
            birds.Hero = world.Player != null ? world.Player.transform : null;
            var plumage = RegionAssets.Own(go, new Material(Shader.Find("Zeldexile/Toon")) { name = "Plumagem" });
            plumage.SetFloat("_Specular", 0f);
            if (south)
            {
                birds.South(plumage);
                return birds;
            }

            // Maritacas, always in company, from orchard to orchard.
            birds.Travel(Species.Maritaca, plumage, 13, 11.5f, 15f, (470, 130), (400, 190), (300, 240), (350, 330), (430, 420), (520, 330), (570, 210));
            birds.Travel(Species.Maritaca, plumage, 11, 11f, 16f, (620, 240), (760, 270), (850, 200), (940, 330), (900, 450), (760, 400), (660, 330));
            birds.Travel(Species.Maritaca, plumage, 12, 11f, 18f, (230, 400), (150, 480), (110, 600), (200, 690), (330, 640), (430, 560), (350, 440));
            birds.Travel(Species.Maritaca, plumage, 10, 11f, 18f, (520, 600), (600, 640), (700, 800), (820, 820), (900, 740), (760, 700), (620, 700));
            // Urubus ride the warm air of the slopes and hardly beat a wing.
            birds.Soar(plumage, 4, 575f, 720f, 62f, 46f);
            birds.Soar(plumage, 3, 300f, 820f, 75f, 60f);
            birds.Soar(plumage, 3, 905f, 560f, 58f, 44f);
            birds.Soar(plumage, 3, 120f, 420f, 66f, 52f);
            // Garças na água rasa.
            birds.Wait(Species.Garca, plumage, 4, 752f, 293f, 7f);
            birds.Wait(Species.Garca, plumage, 3, 632f, 331f, 5f);
            birds.Wait(Species.Garca, plumage, 4, 790f, 604f, 7f);
            birds.Wait(Species.Garca, plumage, 3, 757f, 737f, 6f);
            // Canários-da-terra onde há grão e fruta.
            birds.Wait(Species.Canario, plumage, 9, 391f, 233f, 4.5f);
            birds.Wait(Species.Canario, plumage, 8, 780f, 262f, 5f);
            birds.Wait(Species.Canario, plumage, 8, 497f, 600f, 4f);
            birds.Wait(Species.Canario, plumage, 7, 356f, 296f, 3.5f);
            birds.Wait(Species.Canario, plumage, 8, 497f, 148f, 3.5f);
            birds.Wait(Species.Canario, plumage, 7, 945f, 535f, 4f);
            birds.Wait(Species.Canario, plumage, 8, 468f, 446f, 5f);
            birds.Wait(Species.Canario, plumage, 7, 566f, 164f, 3.5f);
            return birds;
        }

        /// <summary>Mata da Juçara: over the canopy, over the range, along the sand. The spots on the ground are BirdSites.</summary>
        private void South(Material plumage)
        {
            // Maritacas well over the crowns, which stand twenty metres high here.
            Travel(Species.Maritaca, plumage, 13, 11.5f, 27f, (440, 1210), (350, 1130), (300, 1010), (370, 900), (470, 830), (580, 900), (600, 1040), (560, 1160));
            Travel(Species.Maritaca, plumage, 11, 11f, 27f, (560, 780), (660, 830), (740, 760), (800, 660), (720, 560), (600, 540), (530, 640));
            Travel(Species.Maritaca, plumage, 12, 11f, 26f, (240, 860), (190, 760), (240, 640), (330, 560), (430, 520), (470, 640), (400, 760), (320, 830));
            // Urubus in the wind that climbs the walls of the range, and over the two rocks that rise out of the woods.
            Soar(plumage, 4, 330f, 1330f, 78f, 58f);
            Soar(plumage, 3, 620f, 1340f, 84f, 52f);
            Soar(plumage, 3, 860f, 1320f, 70f, 60f);
            Soar(plumage, 3, 475f, 1000f, 46f, 50f);
            Soar(plumage, 3, 828f, 1030f, 44f, 46f);
            // Gulls that ride the wind over the line of the waves, up one beach and down the next.
            Travel(Species.Gaivota, plumage, 7, 8.5f, 9f, (92, 1150), (72, 1060), (58, 960), (92, 850), (74, 720), (96, 620), (40, 700), (24, 860), (40, 1010), (62, 1110));
            Travel(Species.Gaivota, plumage, 8, 8.5f, 10f, (190, 402), (262, 352), (350, 322), (430, 284), (404, 236), (310, 262), (216, 318), (166, 372));
            Travel(Species.Gaivota, plumage, 6, 8.5f, 10f, (680, 306), (760, 340), (836, 372), (898, 470), (882, 590), (938, 590), (950, 440), (850, 300), (740, 262));
            Travel(Species.Gaivota, plumage, 7, 8.5f, 9f, (884, 640), (912, 730), (930, 820), (890, 950), (920, 1070), (926, 1150), (966, 1100), (950, 930), (972, 800), (938, 680));
            foreach (var (gull, count, u, v, spread) in BirdSites.South)
                Wait(gull ? Species.Gaivota : Species.Garca, plumage, count, u, v, spread);
        }

        private void Travel(Species kind, Material material, int count, float speed, float clearance, params (float u, float v)[] stops)
        {
            var flock = new Flock(this, kind, material, count, Flocks.Count) { Speed = speed };
            const int steps = 320;
            var line = new Vector3[steps];
            for (var i = 0; i < steps; i++)
            {
                float t = (float)i / steps * stops.Length;
                int k = (int)t;
                t -= k;
                Vector2 P(int o) => new Vector2(stops[(k + o + stops.Length) % stops.Length].u, stops[(k + o + stops.Length) % stops.Length].v);
                Vector2 a = P(-1), b = P(0), c = P(1), d = P(2);
                var p = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
                line[i] = new Vector3(p.x, Mathf.Max(0f, World.Field.Height(p.x, p.y)), p.y);
            }
            // The highest ground around each point, smoothed: they cross the hills without hugging them.
            var height = new float[steps];
            for (var i = 0; i < steps; i++)
                for (var o = -14; o <= 14; o++) height[i] = Mathf.Max(height[i], line[(i + o + steps) % steps].y);
            for (var i = 0; i < steps; i++)
            {
                var sum = 0f;
                for (var o = -14; o <= 14; o++) sum += height[(i + o + steps) % steps];
                flock.Route.Add(World.Origin + new Vector3(line[i].x, sum / 29f + clearance, line[i].z));
            }
            flock.Measure();
            Flocks.Add(flock);
        }

        private void Soar(Material material, int count, float u, float v, float height, float radius) =>
            Flocks.Add(new Flock(this, Species.Urubu, material, count, Flocks.Count)
            {
                Speed = 8f, Home = World.WorldAt(u, v, height), Radius = radius, Soaring = true
            });

        private void Wait(Species kind, Material material, int count, float u, float v, float spread)
        {
            var flock = new Flock(this, kind, material, count, Flocks.Count)
            {
                Speed = kind == Species.Garca ? 7.5f : 8.5f, Home = World.WorldAt(u, v), Radius = spread, Waiting = true
            };
            flock.Settle();
            Flocks.Add(flock);
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var sky = AtmosphereController.Current;
            var target = sky == null ? 1f : Mathf.Clamp01(sky.SunHeight * 8f + 0.15f) * Mathf.Clamp01(1f - sky.RainIntensity * 5f);
            _awake = Mathf.MoveTowards(_awake, target, _settled ? Time.deltaTime * 0.35f : 1f);
            _settled = true;
            foreach (var flock in Flocks) flock.Move(_awake, cam.transform.position, Time.deltaTime);
        }

        private void OnDestroy()
        {
            foreach (var flock in Flocks) flock.Release();
            if (_flutter != null) Destroy(_flutter);
        }

        /// <summary>A rush of small wings, sixteen beats a second, thinning out.</summary>
        private void Flutter(Vector3 at)
        {
            if (_flutter == null)
            {
                const int rate = 22050;
                var data = new float[(int)(rate * 1.1f)];
                var random = new System.Random(41);
                float low = 0f, high = 0f;
                for (var i = 0; i < data.Length; i++)
                {
                    float t = (float)i / rate, noise = (float)random.NextDouble() * 2f - 1f;
                    low += (noise - low) * 0.33f;
                    high += (low - high) * 0.045f;
                    var beats = 0f;
                    for (var b = 0; b < 4; b++) beats += Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * 2f * t * (14.2f + b * 1.3f) + b * 1.7f)), 3f) * Mathf.Exp(-t * (2.2f + b));
                    data[i] = (low - high) * beats * 0.52f * Mathf.Clamp01(t * 60f) * Mathf.Clamp01((1.1f - t) * 8f);
                }
                _flutter = AudioClip.Create("Revoada", data.Length, 1, rate, false);
                _flutter.SetData(data, 0);
            }
            AudioSource.PlayClipAtPoint(_flutter, at, 0.5f);
        }

        // ---------------------------------------------------------------- the birds

        internal enum Species { Maritaca, Urubu, Garca, Canario, Gaivota }

        /// <summary>One bird at rest, in metres, looking towards +Z. Wings are stored by their place on the span.</summary>
        private sealed class Plan
        {
            internal readonly List<Vector3> Body = new List<Vector3>(), BodyNormals = new List<Vector3>();
            internal readonly List<Color> Colours = new List<Color>();
            internal readonly List<int> Triangles = new List<int>();
            /// <summary>Body vertices that belong to the legs: tucked away in flight.</summary>
            internal int LegsFrom;
            /// <summary>x: place on the span (signed), y: metres behind the shoulder, z: 1 on the face that looks down.</summary>
            internal readonly List<Vector3> Wing = new List<Vector3>();
            internal float Span, Beat, Lift, Standing, Shoulder, Waist, Length;
            internal int Count => Body.Count + Wing.Count;

            private void Tube(params (float z, float y, float r, Color c)[] rings)
            {
                const int sides = 7;
                for (var j = 0; j < rings.Length; j++)
                {
                    var slope = j == 0 ? rings[0].r - rings[1].r : j == rings.Length - 1 ? rings[j - 1].r - rings[j].r : (rings[j - 1].r - rings[j + 1].r) * 0.5f;
                    var run = j == 0 ? rings[1].z - rings[0].z : j == rings.Length - 1 ? rings[j].z - rings[j - 1].z : (rings[j + 1].z - rings[j - 1].z) * 0.5f;
                    for (var i = 0; i < sides; i++)
                    {
                        var a = i * Mathf.PI * 2f / sides;
                        var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                        // Paler underneath.
                        var c = Color.Lerp(rings[j].c, rings[j].c * 1.25f, Mathf.Clamp01(-dir.y));
                        c.a = 1f;
                        Body.Add(new Vector3(0f, rings[j].y, rings[j].z) + dir * rings[j].r);
                        BodyNormals.Add((dir * Mathf.Abs(run) + Vector3.forward * slope).normalized);
                        Colours.Add(c);
                        if (j == 0) continue;
                        int n = Body.Count - 1, side = i == sides - 1 ? n + 1 - sides : n + 1;
                        Triangles.AddRange(new[] { n - sides, n, side, n - sides, side, side - sides });
                    }
                }
            }

            private void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color front, Color back)
            {
                for (var face = 0; face < 2; face++)
                {
                    var n = Vector3.Cross(b - a, d - a).normalized * (face == 0 ? 1f : -1f);
                    var k = Body.Count;
                    Body.AddRange(new[] { a, b, c, d });
                    for (var i = 0; i < 4; i++) { BodyNormals.Add(n); Colours.Add(i < 2 ? front : back); }
                    Triangles.AddRange(face == 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
            }

            private void Wings(int offset, float[] span, float[] lead, float[] trail, Color root, Color tip, Color below)
            {
                for (var side = -1; side <= 1; side += 2)
                for (var face = 0; face < 2; face++)
                {
                    var k = offset + Wing.Count;
                    for (var i = 0; i < span.Length; i++)
                    {
                        Wing.Add(new Vector3(span[i] * side, lead[i], face));
                        Wing.Add(new Vector3(span[i] * side, trail[i], face));
                        var c = Color.Lerp(root, tip, Mathf.Pow(span[i], 1.5f));
                        if (face == 1) c = Color.Lerp(below, tip, span[i] * 0.6f);
                        Colours.Add(c);
                        Colours.Add(Color.Lerp(c, tip, 0.35f));
                        if (i == 0) continue;
                        int n = k + i * 2;
                        var front = side > 0 == (face == 0);
                        Triangles.AddRange(front ? new[] { n - 2, n, n + 1, n - 2, n + 1, n - 1 } : new[] { n - 2, n + 1, n, n - 2, n - 1, n + 1 });
                    }
                }
            }

            private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

            internal static Plan Of(Species kind)
            {
                var p = new Plan();
                switch (kind)
                {
                    case Species.Maritaca:
                    {
                        Color green = C(0.22f, 0.56f, 0.14f), head = C(0.16f, 0.35f, 0.62f), bill = C(0.86f, 0.78f, 0.60f), red = C(0.82f, 0.13f, 0.10f);
                        p.Tube((-0.15f, 0f, 0.012f, red), (-0.11f, 0f, 0.030f, green), (-0.02f, 0f, 0.056f, green), (0.06f, 0.006f, 0.054f, green), (0.105f, 0.016f, 0.040f, head), (0.135f, 0.02f, 0.034f, head), (0.160f, 0.012f, 0.016f, bill), (0.166f, -0.006f, 0.004f, bill));
                        p.Sheet(new Vector3(-0.022f, 0.004f, -0.10f), new Vector3(0.022f, 0.004f, -0.10f), new Vector3(0.034f, 0f, -0.21f), new Vector3(-0.034f, 0f, -0.21f), green, C(0.12f, 0.36f, 0.42f));
                        p.LegsFrom = p.Body.Count;
                        p.Wings(p.Body.Count, new[] { 0f, 0.36f, 0.72f, 1f }, new[] { 0.055f, 0.075f, 0.035f, -0.045f }, new[] { -0.055f, -0.050f, -0.065f, -0.075f }, green, C(0.10f, 0.30f, 0.34f), C(0.45f, 0.66f, 0.28f));
                        p.Span = 0.29f; p.Beat = 41f; p.Lift = 0.62f; p.Standing = 0.07f; p.Waist = 0.05f; p.Length = 0.2f;
                        break;
                    }
                    case Species.Urubu:
                    {
                        Color black = C(0.075f, 0.07f, 0.08f), grey = C(0.34f, 0.31f, 0.31f), pale = C(0.62f, 0.60f, 0.58f);
                        p.Tube((-0.28f, 0f, 0.03f, black), (-0.14f, 0f, 0.085f, black), (0.04f, 0f, 0.10f, black), (0.17f, 0.01f, 0.065f, black), (0.24f, 0.01f, 0.038f, grey), (0.29f, 0.005f, 0.030f, grey), (0.35f, -0.02f, 0.006f, pale));
                        p.Sheet(new Vector3(-0.05f, 0f, -0.2f), new Vector3(0.05f, 0f, -0.2f), new Vector3(0.10f, 0f, -0.38f), new Vector3(-0.10f, 0f, -0.38f), black, black);
                        p.LegsFrom = p.Body.Count;
                        p.Wings(p.Body.Count, new[] { 0f, 0.25f, 0.50f, 0.76f, 1f }, new[] { 0.12f, 0.17f, 0.17f, 0.13f, 0.02f }, new[] { -0.17f, -0.18f, -0.17f, -0.14f, -0.07f }, black, pale, C(0.12f, 0.11f, 0.12f));
                        p.Span = 0.78f; p.Beat = 13f; p.Lift = 0.5f; p.Standing = 0.2f; p.Waist = 0.1f; p.Length = 0.4f;
                        break;
                    }
                    case Species.Garca:
                    {
                        Color white = C(0.97f, 0.97f, 0.95f), bill = C(0.97f, 0.74f, 0.16f), leg = C(0.10f, 0.10f, 0.11f);
                        p.Tube((-0.26f, -0.02f, 0.015f, white), (-0.15f, 0f, 0.070f, white), (0f, 0.02f, 0.088f, white), (0.13f, 0.05f, 0.055f, white));
                        // The neck draws an S up to the dagger of the bill.
                        p.Tube((0.10f, 0.05f, 0.045f, white), (0.19f, 0.12f, 0.030f, white), (0.17f, 0.22f, 0.022f, white), (0.145f, 0.32f, 0.021f, white), (0.18f, 0.40f, 0.024f, white), (0.23f, 0.415f, 0.028f, white), (0.265f, 0.41f, 0.017f, bill), (0.38f, 0.395f, 0.003f, bill));
                        p.LegsFrom = p.Body.Count;
                        for (var s = -1; s <= 1; s += 2)
                        {
                            var hip = new Vector3(0.035f * s, -0.03f, -0.02f);
                            var foot = new Vector3(0.04f * s, -0.52f, 0.01f + 0.04f * s);
                            foreach (var w in new[] { Vector3.right, Vector3.forward })
                                p.Sheet(hip - w * 0.008f, hip + w * 0.008f, foot + w * 0.007f, foot - w * 0.007f, leg, leg);
                        }
                        p.Wings(p.Body.Count, new[] { 0f, 0.25f, 0.52f, 0.78f, 1f }, new[] { 0.10f, 0.15f, 0.13f, 0.07f, -0.04f }, new[] { -0.15f, -0.17f, -0.17f, -0.16f, -0.12f }, white, C(0.93f, 0.94f, 0.96f), white);
                        p.Span = 0.68f; p.Beat = 13.5f; p.Lift = 0.55f; p.Standing = 0.5f; p.Shoulder = 0.04f; p.Waist = 0.085f; p.Length = 0.36f;
                        break;
                    }
                    case Species.Gaivota:
                    {
                        // Gaivotão: white, a slate mantle, black wing tips, a yellow bill.
                        Color white = C(0.97f, 0.97f, 0.96f), slate = C(0.42f, 0.46f, 0.52f), black = C(0.09f, 0.09f, 0.11f), bill = C(0.97f, 0.76f, 0.14f), leg = C(0.88f, 0.72f, 0.34f);
                        p.Tube((-0.21f, 0f, 0.012f, white), (-0.15f, 0f, 0.038f, white), (-0.02f, 0f, 0.072f, white), (0.08f, 0.008f, 0.066f, white), (0.145f, 0.034f, 0.046f, white), (0.185f, 0.052f, 0.042f, white), (0.222f, 0.052f, 0.026f, white), (0.236f, 0.046f, 0.013f, bill), (0.285f, 0.036f, 0.004f, bill));
                        p.Sheet(new Vector3(-0.030f, 0.004f, -0.15f), new Vector3(0.030f, 0.004f, -0.15f), new Vector3(0.058f, 0f, -0.265f), new Vector3(-0.058f, 0f, -0.265f), white, white);
                        p.LegsFrom = p.Body.Count;
                        for (var s = -1; s <= 1; s += 2)
                        {
                            var hip = new Vector3(0.024f * s, -0.05f, 0f);
                            var foot = new Vector3(0.028f * s, -0.165f, 0.012f);
                            foreach (var w in new[] { Vector3.right, Vector3.forward })
                                p.Sheet(hip - w * 0.006f, hip + w * 0.006f, foot + w * 0.007f, foot - w * 0.007f, leg, leg);
                        }
                        // Long and narrow, carried forward to the wrist and swept back to a point.
                        p.Wings(p.Body.Count, new[] { 0f, 0.22f, 0.42f, 0.62f, 0.84f, 1f }, new[] { 0.075f, 0.105f, 0.125f, 0.085f, 0.005f, -0.085f }, new[] { -0.075f, -0.070f, -0.050f, -0.060f, -0.085f, -0.100f }, slate, black, white);
                        p.Span = 0.60f; p.Beat = 15f; p.Lift = 0.46f; p.Standing = 0.158f; p.Shoulder = 0.02f; p.Waist = 0.068f; p.Length = 0.25f;
                        break;
                    }
                    default:
                    {
                        Color yellow = C(0.98f, 0.78f, 0.10f), olive = C(0.50f, 0.50f, 0.16f), crown = C(0.95f, 0.45f, 0.08f), bill = C(0.35f, 0.28f, 0.22f), leg = C(0.55f, 0.36f, 0.26f);
                        p.Tube((-0.062f, 0f, 0.008f, olive), (-0.035f, 0.002f, 0.024f, yellow), (0f, 0.006f, 0.034f, yellow), (0.030f, 0.016f, 0.029f, yellow), (0.046f, 0.030f, 0.024f, yellow), (0.063f, 0.034f, 0.021f, crown), (0.077f, 0.030f, 0.010f, bill), (0.090f, 0.026f, 0.002f, bill));
                        p.Sheet(new Vector3(-0.010f, 0.004f, -0.05f), new Vector3(0.010f, 0.004f, -0.05f), new Vector3(0.018f, 0.002f, -0.115f), new Vector3(-0.018f, 0.002f, -0.115f), olive, C(0.28f, 0.26f, 0.12f));
                        p.LegsFrom = p.Body.Count;
                        for (var s = -1; s <= 1; s += 2)
                        {
                            var hip = new Vector3(0.012f * s, -0.02f, 0f);
                            var foot = new Vector3(0.016f * s, -0.060f, 0.008f);
                            foreach (var w in new[] { Vector3.right, Vector3.forward })
                                p.Sheet(hip - w * 0.0028f, hip + w * 0.0028f, foot + w * 0.0028f, foot - w * 0.0028f, leg, leg);
                        }
                        p.Wings(p.Body.Count, new[] { 0f, 0.36f, 0.70f, 1f }, new[] { 0.030f, 0.038f, 0.018f, -0.022f }, new[] { -0.030f, -0.032f, -0.038f, -0.040f }, olive, C(0.25f, 0.23f, 0.12f), yellow);
                        p.Span = 0.115f; p.Beat = 62f; p.Lift = 0.75f; p.Standing = 0.058f; p.Shoulder = 0.012f; p.Waist = 0.030f; p.Length = 0.085f;
                        break;
                    }
                }
                // A little larger than life, like the fruit and the flowers of the valley.
                var scale = kind == Species.Canario ? 1.7f : kind == Species.Maritaca ? 1.35f : kind == Species.Garca ? 1.15f : kind == Species.Gaivota ? 1.25f : 1.2f;
                for (var i = 0; i < p.Body.Count; i++) p.Body[i] *= scale;
                for (var i = 0; i < p.Wing.Count; i++) p.Wing[i] = new Vector3(p.Wing[i].x, p.Wing[i].y * scale, p.Wing[i].z);
                p.Span *= scale; p.Standing *= scale; p.Shoulder *= scale; p.Waist *= scale; p.Length *= scale;
                return p;
            }
        }

        private static readonly Dictionary<Species, Plan> Plans = new Dictionary<Species, Plan>();

        private struct Bird
        {
            internal Vector3 At, Velocity, Post;
            internal Quaternion Turn;
            internal float Phase, Fold, Alarm, Yaw, Nod, Next, Bank;
            internal bool Aloft;
        }

        internal sealed class Flock
        {
            internal readonly Species Kind;
            internal readonly List<Vector3> Route = new List<Vector3>();
            internal float Speed, Radius;
            internal Vector3 Home;
            internal bool Soaring, Waiting;
            /// <summary>On the wing now, after being startled.</summary>
            internal bool Aloft { get; private set; }
            internal Vector3 Middle => _birds[0].At;
            /// <summary>Where the flock is even while nobody is near enough for it to move.</summary>
            internal Vector3 About => Route.Count > 0 ? Along(_travelled) : Home;
            internal bool Seen => _renderer.enabled;

            private readonly ValleyBirds _owner;
            private readonly Plan _plan;
            private readonly Bird[] _birds;
            private readonly Vector3[] _points, _normals;
            private readonly Mesh _mesh;
            private readonly MeshRenderer _renderer;
            private readonly System.Random _random;
            private float _length, _travelled, _flown;
            private float[] _marks;

            internal Flock(ValleyBirds owner, Species kind, Material material, int count, int index)
            {
                _owner = owner;
                Kind = kind;
                if (!Plans.TryGetValue(kind, out _plan)) Plans[kind] = _plan = Plan.Of(kind);
                _random = new System.Random(owner.World.Data.seed + 977 * index);
                _birds = new Bird[count];
                for (var i = 0; i < count; i++) _birds[i] = new Bird { Phase = Roll(0f, 20f), Turn = Quaternion.identity };
                int n = _plan.Count;
                _points = new Vector3[n * count];
                _normals = new Vector3[n * count];
                var colours = new Color[n * count];
                var triangles = new int[_plan.Triangles.Count * count];
                for (var i = 0; i < count; i++)
                {
                    var tone = Roll(0.9f, 1.08f);
                    for (var k = 0; k < n; k++) colours[i * n + k] = _plan.Colours[k] * tone;
                    for (var k = 0; k < _plan.Triangles.Count; k++) triangles[i * _plan.Triangles.Count + k] = _plan.Triangles[k] + i * n;
                }
                var go = new GameObject(kind == Species.Garca ? "Garças" : kind == Species.Canario ? "Canários-da-terra" : kind + "s");
                go.transform.SetParent(owner.transform, false);
                _mesh = new Mesh { name = go.name };
                _mesh.MarkDynamic();
                _mesh.vertices = _points;
                _mesh.normals = _normals;
                _mesh.colors = colours;
                _mesh.triangles = triangles;
                go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _renderer = go.AddComponent<MeshRenderer>();
                _renderer.sharedMaterial = material;
                _renderer.shadowCastingMode = kind == Species.Garca || kind == Species.Canario || kind == Species.Gaivota ? ShadowCastingMode.On : ShadowCastingMode.Off;
                _renderer.enabled = false;
            }

            private float Roll(float a, float b) => Mathf.Lerp(a, b, (float)_random.NextDouble());

            internal void Release() => Destroy(_mesh);

            internal void Measure()
            {
                _marks = new float[Route.Count + 1];
                for (var i = 0; i < Route.Count; i++) _marks[i + 1] = _marks[i] + Vector3.Distance(Route[i], Route[(i + 1) % Route.Count]);
                _length = _marks[Route.Count];
                _travelled = _length * 0.1f;
            }

            private Vector3 Along(float s)
            {
                s = Mathf.Repeat(s, _length);
                int lo = 0, hi = Route.Count;
                while (hi - lo > 1)
                {
                    var mid = (lo + hi) / 2;
                    if (_marks[mid] <= s) lo = mid;
                    else hi = mid;
                }
                return Vector3.Lerp(Route[lo], Route[(lo + 1) % Route.Count], (s - _marks[lo]) / Mathf.Max(0.001f, _marks[lo + 1] - _marks[lo]));
            }

            /// <summary>Gives every bird its own place to stand: dry ground, or shallows for the herons.</summary>
            internal void Settle()
            {
                var world = _owner.World;
                for (var i = 0; i < _birds.Length; i++)
                {
                    ref var bird = ref _birds[i];
                    for (var attempt = 0; attempt < 60; attempt++)
                    {
                        float a = Roll(0f, 6.283f), r = Radius * Mathf.Sqrt(Roll(0.02f, 1f));
                        var p = Home + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        float ground = world.Field.Height(p.x - world.Origin.x, p.z - world.Origin.z);
                        if (attempt < 59 && (Kind == Species.Garca ? ground > -0.04f || ground < -0.32f : ground < 0.15f || Kind == Species.Gaivota && ground > 1.5f)) continue;
                        p.y = world.Origin.y + ground + _plan.Standing;
                        bird.Post = p;
                        break;
                    }
                    Perch(ref bird);
                    bird.Yaw = Roll(0f, 360f);
                    bird.Next = Roll(0.2f, 4f);
                }
            }

            private static void Perch(ref Bird bird)
            {
                bird.At = bird.Post;
                bird.Velocity = Vector3.zero;
                bird.Aloft = false;
                bird.Fold = 1f;
                bird.Alarm = -1f;
            }

            internal void Move(float awake, Vector3 eye, float dt)
            {
                if (Route.Count > 0) _travelled += Speed * dt;
                var about = Route.Count > 0 ? Along(_travelled) : Home;
                var range = Kind == Species.Urubu ? 520f : Kind == Species.Maritaca ? 260f : Kind == Species.Garca ? 190f : Kind == Species.Gaivota ? (Waiting ? 170f : 300f) : 110f;
                var near = (eye - about).sqrMagnitude < range * range;
                _renderer.enabled = awake > 0.01f && (near || Aloft);
                if (!_renderer.enabled)
                {
                    if (Waiting && Aloft) Land();
                    return;
                }
                if (Route.Count > 0) Cruise(dt);
                else if (Soaring) Circle(dt);
                else Forage(dt);
                // Small birds would shimmer far away: they shrink out of sight before their flock stops moving.
                var size = awake * Mathf.InverseLerp(range, range * 0.82f, Vector3.Distance(eye, about));
                if (Waiting && Aloft) size = awake;
                Pose(size);
            }

            private void Cruise(float dt)
            {
                if (Kind == Species.Gaivota)
                {
                    Sail(dt);
                    return;
                }
                var t = Time.time;
                for (var i = 0; i < _birds.Length; i++)
                {
                    ref var bird = ref _birds[i];
                    var s = _travelled - (i / 2) * 2.1f - Mathf.Sin(t * 0.31f + i * 2.3f) * 1.4f;
                    Vector3 a = Along(s), b = Along(s + 2.5f);
                    var f = (b - a).normalized;
                    var r = Vector3.Cross(Vector3.up, f).normalized;
                    var across = (i % 2 == 0 ? 1f : -1f) * (0.7f + (i / 2) * 0.62f) + Mathf.Sin(t * 0.53f + i * 1.7f) * 1.1f;
                    var at = a + r * across + Vector3.up * (Mathf.Sin(t * 0.77f + i * 2.9f) * 0.9f + Mathf.Sin(i * 5.1f) * 0.8f);
                    var ahead = Along(s + 9f) - b;
                    var bend = Vector3.Dot(ahead.normalized, r);
                    bird.Bank = Mathf.Lerp(bird.Bank, Mathf.Clamp(-bend * 140f, -45f, 45f) + Mathf.Sin(t * 1.3f + i) * 8f, 1f - Mathf.Exp(-3f * dt));
                    bird.At = at;
                    bird.Turn = Quaternion.LookRotation(f) * Quaternion.Euler(0f, Mathf.Cos(t * 0.53f + i * 1.7f) * 3f, bird.Bank);
                    bird.Fold = 0f;
                    // Maritacas beat hard, with a blink of rest.
                    bird.Nod = Mathf.Clamp01(1.4f + 2.6f * Mathf.Sin(t * 1.1f + i * 1.9f));
                }
            }

            /// <summary>Gulls keep loose company: each on its own height and side of the way, long glides on the wind and a
            /// few slow beats now and then.</summary>
            private void Sail(float dt)
            {
                var t = Time.time;
                for (var i = 0; i < _birds.Length; i++)
                {
                    ref var bird = ref _birds[i];
                    var s = _travelled - i * 9.5f - Mathf.Sin(t * 0.13f + i * 2.3f) * 9f;
                    Vector3 a = Along(s), b = Along(s + 4f);
                    var f = (b - a).normalized;
                    var r = Vector3.Cross(Vector3.up, f).normalized;
                    float beside = Mathf.Sin(t * 0.21f + i * 1.7f) * 7f + (i % 3 - 1) * 5f, drift = Mathf.Cos(t * 0.21f + i * 1.7f) * 1.47f;
                    float rise = Mathf.Sin(t * 0.27f + i * 2.9f) * 2.6f + (i * 37 % 7) * 0.8f, climb = Mathf.Cos(t * 0.27f + i * 2.9f) * 0.70f;
                    var bend = Vector3.Dot((Along(s + 16f) - b).normalized, r);
                    bird.Bank = Mathf.Lerp(bird.Bank, Mathf.Clamp(-bend * 70f - Mathf.Sin(t * 0.21f + i * 1.7f) * -9f, -38f, 38f), 1f - Mathf.Exp(-2f * dt));
                    bird.At = a + r * beside + Vector3.up * rise;
                    bird.Turn = Quaternion.LookRotation(f * Speed + r * drift + Vector3.up * climb) * Quaternion.Euler(0f, 0f, bird.Bank);
                    bird.Fold = 0f;
                    // They beat while they climb.
                    bird.Nod = Mathf.Clamp01(climb * 1.5f + Mathf.Sin(t * 0.43f + i * 2.1f) * 2f - 1.2f) * 0.85f;
                }
            }

            private void Circle(float dt)
            {
                var t = Time.time;
                for (var i = 0; i < _birds.Length; i++)
                {
                    ref var bird = ref _birds[i];
                    var way = i % 2 == 0 ? 1f : -1f;
                    var radius = Radius * (0.45f + 0.28f * i) * (1f + 0.12f * Mathf.Sin(t * 0.05f + i));
                    var a = bird.Phase + way * t * Speed / radius;
                    var f = new Vector3(-Mathf.Sin(a) * way, 0f, Mathf.Cos(a) * way);
                    bird.At = Home + new Vector3(Mathf.Cos(a) * radius, i * 7f + Mathf.Sin(t * 0.11f + i * 2f) * 6f, Mathf.Sin(a) * radius);
                    bird.Turn = Quaternion.LookRotation(f) * Quaternion.Euler(0f, 0f, way * (20f + 4f * Mathf.Sin(t * 0.7f + i * 3f)));
                    bird.Fold = 0f;
                    bird.Nod = Mathf.Clamp01(Mathf.Sin(t * 0.23f + i * 2.1f) * 9f - 8f);
                }
            }

            private void Land()
            {
                for (var i = 0; i < _birds.Length; i++) Perch(ref _birds[i]);
                Aloft = false;
            }

            private void Forage(float dt)
            {
                var hero = _owner.Hero != null && !_owner.HeroHidden ? _owner.Hero.position : Vector3.positiveInfinity;
                var shy = Kind == Species.Garca ? 15f : Kind == Species.Gaivota ? 9f : 7.5f;
                var close = (hero - Home).magnitude;
                if (!Aloft)
                {
                    for (var i = 0; i < _birds.Length && !Aloft; i++)
                        if ((hero - _birds[i].At).sqrMagnitude < shy * shy) Aloft = true;
                    if (Aloft)
                    {
                        _flown = 0f;
                        // Fear runs through the flock from the one nearest to the hero.
                        for (var i = 0; i < _birds.Length; i++)
                            _birds[i].Alarm = Mathf.Max(0f, (hero - _birds[i].At).magnitude - shy) * 0.07f + Roll(0.01f, 0.22f);
                        _owner.Flutter(Home + Vector3.up);
                    }
                }
                else _flown += dt;

                var back = _flown > 11f && close > shy * 2f + Radius;
                var still = true;
                var orbit = Kind == Species.Garca ? 34f : Kind == Species.Gaivota ? 27f : 15f;
                var height = Kind == Species.Garca ? 12f : Kind == Species.Gaivota ? 11f : 9f;
                for (var i = 0; i < _birds.Length; i++)
                {
                    ref var bird = ref _birds[i];
                    if (!bird.Aloft)
                    {
                        if (Aloft && bird.Alarm >= 0f && (bird.Alarm -= dt) <= 0f)
                        {
                            bird.Aloft = true;
                            bird.Alarm = -1f;
                            var away = bird.At - hero;
                            away.y = 0f;
                            bird.Velocity = away.normalized * 2.4f + Vector3.up * Roll(3.2f, 4.4f);
                        }
                        else Peck(ref bird, dt);
                        if (Aloft && bird.Alarm >= 0f) still = false;
                        continue;
                    }

                    still = false;
                    bird.Fold = Mathf.MoveTowards(bird.Fold, 0f, dt * 5f);
                    Vector3 goal;
                    var speed = Speed;
                    if (back)
                    {
                        goal = bird.Post;
                        var left = Vector3.Distance(goal, bird.At);
                        if (left < 0.22f)
                        {
                            var yaw = bird.Turn.eulerAngles.y;
                            Perch(ref bird);
                            bird.Yaw = yaw;
                            bird.Fold = 0.4f;
                            continue;
                        }
                        // Come in from above, then brake.
                        goal += Vector3.up * Mathf.Min(4f, left * 0.28f);
                        speed = Mathf.Clamp(left * 1.1f, 1.1f, Speed);
                    }
                    else
                    {
                        var a = Time.time * Speed / orbit * 0.85f + bird.Phase * 0.06f;
                        var reach = orbit * (0.8f + 0.02f * bird.Phase);
                        goal = Home + new Vector3(Mathf.Cos(a) * reach, height + Mathf.Sin(bird.Phase) * 2.2f + Mathf.Sin(Time.time * 0.9f + bird.Phase) * 0.8f, Mathf.Sin(a) * reach);
                    }
                    var wish = (goal - bird.At).normalized * speed;
                    var pull = back && speed < 3f ? 16f : 8f;
                    var before = bird.Velocity;
                    bird.Velocity = Vector3.MoveTowards(bird.Velocity, wish, pull * dt);
                    bird.At += bird.Velocity * dt;
                    var flat = new Vector3(bird.Velocity.x, Mathf.Clamp(bird.Velocity.y, -3f, 3f) * 0.6f, bird.Velocity.z);
                    if (flat.x * flat.x + flat.z * flat.z > 0.04f)
                    {
                        var side = dt > 0f ? Vector3.Dot(Vector3.Cross(Vector3.up, flat.normalized), bird.Velocity - before) / dt : 0f;
                        bird.Bank = Mathf.Lerp(bird.Bank, Mathf.Clamp(-side * 6f, -50f, 50f), 1f - Mathf.Exp(-4f * dt));
                        bird.Turn = Quaternion.Slerp(bird.Turn, Quaternion.LookRotation(flat) * Quaternion.Euler(back && speed < 4f ? -22f : 0f, 0f, bird.Bank), 1f - Mathf.Exp(-9f * dt));
                    }
                    bird.Nod = Kind == Species.Garca || Kind == Species.Gaivota ? Mathf.Clamp01(1.2f + Mathf.Sin(Time.time * 0.8f + bird.Phase) * 2f) : Mathf.Clamp01(0.9f + 1.4f * Mathf.Sin(Time.time * 5.2f + bird.Phase));
                    if (bird.Velocity.y > 1f || back && speed < 4f) bird.Nod = 1f;
                }
                if (Aloft && still) Aloft = false;
            }

            /// <summary>Life on the ground: peck, look around, hop a little. Herons only turn and lean over the water.</summary>
            private void Peck(ref Bird bird, float dt)
            {
                bird.Fold = Mathf.MoveTowards(bird.Fold, 1f, dt * 3f);
                bird.Next -= dt;
                var small = Kind == Species.Canario;
                if (bird.Next <= 0f)
                {
                    bird.Next = small ? Roll(0.7f, 3.2f) : Roll(3f, 9f);
                    bird.Yaw += Roll(-70f, 70f);
                    bird.Alarm = -1f;
                    bird.Bank = Roll(0f, 1f);
                }
                var lean = 0f;
                if (small && bird.Bank < 0.65f) lean = Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(bird.Next / 0.7f) * Mathf.PI * 4f)) * 48f;
                else if (!small && bird.Bank < 0.5f) lean = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(2.2f - bird.Next)) * Mathf.Clamp01(bird.Next * 3f) * 26f;
                bird.Turn = Quaternion.Slerp(bird.Turn, Quaternion.Euler(lean, bird.Yaw, 0f), 1f - Mathf.Exp(-(small ? 16f : 2.4f) * dt));
                var hop = small && bird.Bank > 0.65f ? Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(bird.Next / 0.5f) * Mathf.PI)) * 0.05f : 0f;
                bird.At = bird.Post + Vector3.up * hop;
            }

            private void Pose(float size)
            {
                var body = _plan.Body;
                var bodyNormals = _plan.BodyNormals;
                var wing = _plan.Wing;
                int n = _plan.Count, count = body.Count;
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                for (var i = 0; i < _birds.Length; i++)
                {
                    ref var bird = ref _birds[i];
                    var at = bird.At;
                    var turn = bird.Turn;
                    int k = i * n;
                    min = Vector3.Min(min, at);
                    max = Vector3.Max(max, at);
                    for (var j = 0; j < count; j++)
                    {
                        var p = body[j];
                        if (j >= _plan.LegsFrom)
                        {
                            // In flight the legs trail behind.
                            var trailing = new Vector3(p.x, -0.02f, p.y * 0.8f - 0.05f);
                            p = Vector3.Lerp(Kind == Species.Garca ? trailing : new Vector3(p.x, -0.015f, p.z), p, bird.Fold);
                        }
                        _points[k + j] = at + turn * (p * size);
                        _normals[k + j] = turn * bodyNormals[j];
                    }

                    var beat = Time.time * _plan.Beat + bird.Phase * 3f;
                    var glide = Soaring ? 0.19f : Kind == Species.Gaivota ? 0.15f : 0.10f;
                    var power = _plan.Lift * bird.Nod;
                    // The hand follows the arm a moment later.
                    float arm = Mathf.Lerp(glide, 0.12f, bird.Nod) + power * Mathf.Sin(beat), hand = Mathf.Lerp(glide * 0.4f, 0f, bird.Nod) + power * 1.25f * Mathf.Sin(beat - 0.9f);
                    float armCos = Mathf.Cos(arm), armSin = Mathf.Sin(arm), handCos = Mathf.Cos(hand), handSin = Mathf.Sin(hand);
                    const float wrist = 0.42f;
                    for (var j = 0; j < wing.Count; j++)
                    {
                        var w = wing[j];
                        float s = Mathf.Abs(w.x), side = Mathf.Sign(w.x), inner = Mathf.Min(s, wrist) * _plan.Span, outer = Mathf.Max(0f, s - wrist) * _plan.Span;
                        var open = new Vector3(side * (_plan.Waist * 0.5f + inner * armCos + outer * handCos), _plan.Shoulder + _plan.Waist * 0.35f + inner * armSin + outer * handSin, w.y);
                        var p = open;
                        var normal = new Vector3(-side * (s < wrist ? armSin : handSin), s < wrist ? armCos : handCos, 0f);
                        if (bird.Fold > 0f)
                        {
                            // Folded along the flank, the tips over the tail.
                            var flank = new Vector3(side * _plan.Waist * (1.12f - 0.75f * s), _plan.Shoulder + _plan.Waist * (0.55f - 0.2f * s) + w.y * 0.25f, w.y * 0.45f - s * _plan.Length * 0.62f);
                            p = Vector3.Lerp(open, flank, bird.Fold);
                            normal = Vector3.Lerp(normal, new Vector3(side, 0.45f, 0f), bird.Fold);
                        }
                        // The face below sits a hair under the one above.
                        if (w.z > 0f) normal = -normal;
                        _points[k + count + j] = at + turn * (p * size);
                        _normals[k + count + j] = (turn * normal).normalized;
                    }
                }
                _mesh.SetVertices(_points);
                _mesh.SetNormals(_normals);
                var bounds = new Bounds((min + max) * 0.5f, max - min);
                bounds.Expand(2.5f);
                _mesh.bounds = bounds;
            }
        }
    }
}
