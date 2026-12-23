using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Gameplay;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>The instrument on the Watcher's Rock, without a segment of its graduated bronze rim. Its whole twin on the
    /// northern mesa was taken away at the owner's request: nothing there gives the Mapinguari away.</summary>
    public static class SundialRuins
    {
        public static void Build(RegionWorld world, Transform parent)
        {
            if (world.Data.id != "vale_inicial") return;
            var material = RegionAssets.Own(parent.gameObject,
                new Material(Shader.Find("Zeldexile/Sundial")) { name = "Calcário e bronze" });
            new Site(world, parent, material, true).Build();
        }

        private sealed class Site
        {
            // Vertex alpha selects limestone, copper alloy, foliage or cloth.
            private static readonly Color Chalk = new Color(0.81f, 0.73f, 0.55f, 0f);
            private static readonly Color Ash = new Color(0.49f, 0.51f, 0.47f, 0f);
            private static readonly Color Slate = new Color(0.20f, 0.28f, 0.34f, 0f);
            private static readonly Color Bronze = new Color(0.53f, 0.29f, 0.105f, 0.4f);
            private static readonly Color Gold = new Color(0.88f, 0.59f, 0.205f, 0.4f);
            private static readonly Color Verdigris = new Color(0.075f, 0.51f, 0.49f, 0.4f);
            private static readonly Color Indigo = new Color(0.04f, 0.22f, 0.28f, 0.4f);
            private static readonly Color Peacock = new Color(0.025f, 0.61f, 0.67f, 1f);
            private static readonly Color Ochre = new Color(0.95f, 0.39f, 0.09f, 1f);
            private const float PierX = 2.57f;
            private readonly GameObject _root;
            private readonly Material _material;
            private readonly Builder _mesh = new Builder();
            private readonly List<Vector3> _solid = new List<Vector3>();
            private readonly List<int> _indices = new List<int>();
            private readonly System.Random _rng;
            private readonly bool _broken;
            private readonly float _axis;
            private readonly Vector3 _centre;

            public Site(RegionWorld world, Transform parent, Material material, bool broken)
            {
                _broken = broken;
                _material = material;
                _rng = new System.Random(world.Data.seed + (broken ? 271 : 311));
                _root = new GameObject(broken ? "Astrolábio do Vigia" : "Observatório do Sol");
                _root.transform.SetParent(parent, false);
                var foot = broken ? world.WorldAt(574.6f, 699.8f) : world.WorldAt(550.6f, 906.7f);
                _root.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, broken ? 145f : 172f, 0f));
                _root.transform.localScale = Vector3.one * (broken ? 1f : 2.4f);
                _axis = broken ? 5.31f : 6.03f;
                _centre = Vector3.up * _axis;
            }

            public void Build()
            {
                // One visual mesh per site, no per-block scene objects. The collider
                // retains the open centre of each arc and ignores the fine trim.
                Dais();
                Pier(-1);
                Pier(1);
                Dial();
                Counterweight();
                Remnants();
                // Add the collider first. Unity otherwise tries to cook the
                // filter's GPU-only decorative mesh as soon as it is attached.
                var rock = new Mesh { name = _root.name + " · apoios" };
                rock.SetVertices(_solid);
                rock.SetTriangles(_indices, 0);
                _root.AddComponent<MeshCollider>().sharedMesh = RegionAssets.Own(_root, rock);
                var mesh = new Mesh { name = _root.name };
                mesh.SetVertices(_mesh.Vertices);
                mesh.SetNormals(_mesh.Normals);
                mesh.SetColors(_mesh.Colors);
                mesh.SetUVs(0, _mesh.Marks);
                mesh.SetTriangles(_mesh.Triangles, 0);
                var bounds = mesh.bounds;
                bounds.Expand(1.4f);
                mesh.bounds = bounds;
                mesh.UploadMeshData(true);
                _root.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(_root, mesh);
                _root.AddComponent<MeshRenderer>().sharedMaterial = _material;
            }

            private float Roll(float lo, float hi) => Mathf.Lerp(lo, hi, (float)_rng.NextDouble());
            private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);
            private static Vector3 Ray(float deg) => V(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

            private void Dais()
            {
                // A single low step above the real, uneven summit. The inlays
                // are flush enough for the hero to run straight through.
                float y = _broken ? 0.155f : 0.1f;
                var flat = Quaternion.Euler(-90f, 0f, 0f);
                Band(V(0, y - 0.22f), flat, 0f, 1.51f, 0.44f, Ash, 32, true);
                Band(V(0, y + 0.006f), flat, 1.17f, 1.39f, 0.013f, Slate, 32);
                Band(V(0, y + 0.015f), flat, 1.235f, 1.265f, 0.009f, Gold, 32);
                Band(V(0, y + 0.008f), flat, 0.88f, 0.93f, 0.016f, Verdigris, 32);
                for (int i = 0; i < 8; i++)
                {
                    var dir = flat * Ray(i * 45f + 11f);
                    Spike(V(0, y + 0.012f), dir, Vector3.up, i % 2 == 0 ? 1.11f : 0.78f, 0.12f, 0.027f, Bronze);
                }
                Band(V(0, y + 0.025f), flat, 0.13f, 0.23f, 0.045f, Gold, 16);
            }

            private void Pier(int sign)
            {
                float x = sign * PierX;
                float top = _axis - 0.53f;
                Block(V(x, 0.16f), V(1.42f, 0.91f, 1.64f), Ash);
                Block(V(x, 0.64f), V(1.30f, 0.19f, 1.51f), Slate);
                Block(V(x, 0.81f), V(1.38f, 0.21f, 1.56f), Chalk);
                int courses = _broken ? 6 : 7;
                float level = 0.90f;
                for (int j = 0; j < courses; j++)
                {
                    float next = j + 1 == courses ? top : Mathf.Lerp(0.90f, top, (j + 1f) / courses) + Roll(-0.085f, 0.085f);
                    var mid = V(x + Roll(-0.024f, 0.024f), (level + next) * 0.5f, Roll(-0.03f, 0.03f));
                    float width = 1.22f - 0.19f * j / courses;
                    var size = V(width, next - level + 0.016f, width + 0.14f);
                    var colour = Color.Lerp(Chalk, Ash, Roll(0.04f, 0.54f));
                    if ((j + sign) % 3 == 0)
                    {
                        float split = width * Roll(0.33f, 0.67f);
                        Block(mid - Vector3.right * ((width - split) * 0.5f), V(split, size.y, size.z), colour);
                        Block(mid + Vector3.right * (split * 0.5f), V(width - split, size.y, size.z), Color.Lerp(colour, Ash, 0.35f));
                    }
                    else Block(mid, size, colour);
                    level = next;
                }
                Block(V(x, top + 0.03f), V(1.32f, 0.29f, 1.54f), Ash);
                Block(V(x, top + 0.20f), V(1.29f, 0.11f, 1.47f), Bronze);
                Block(V(x, _axis + 0.10f), V(1.11f, 0.94f, 1.21f), Slate);
                Block(V(x, _axis + 0.62f), V(1.23f, 0.21f, 1.38f), Chalk);
                // Continuous climbing faces underneath the chipped blocks.
                Box(V(x, 0.30f), V(1.38f, 1.17f, 1.54f));
                Box(V(x, (0.87f + top) * 0.5f), V(1.14f, top - 0.87f, 1.26f));
                Box(V(x, _axis + 0.06f), V(1.19f, 1.33f, 1.32f));

                for (int side = -1; side <= 1; side += 2)
                {
                    // The bronze bearings pin both faces of each pier.
                    var axle = V(x, _axis, side * 0.62f);
                    var front = Vector3.forward * side;
                    Band(axle, Quaternion.identity, 0, 0.48f, 0.14f, Bronze, 12);
                    Band(axle + front * 0.08f, Quaternion.identity, 0.29f, 0.38f, 0.09f, Gold, 12);
                    Band(axle + front * 0.10f, Quaternion.identity, 0, 0.28f, 0.15f, Verdigris, 8);
                    Spike(axle + front * 0.18f, Vector3.up, front, 0.19f, 0.075f, 0.048f, Gold);
                    Spike(axle + front * 0.18f, Vector3.down, front, 0.19f, 0.075f, 0.048f, Gold);

                    // The surveyors' mark repeats in low relief at the foot.
                    var seal = V(x, 1.25f, side * 0.67f);
                    Band(seal, Quaternion.identity, 0, 0.225f, 0.092f, Slate, 8);
                    Band(seal + front * 0.044f, Quaternion.identity, 0.15f, 0.193f, 0.045f, Bronze, 8);
                    Spike(seal + front * 0.06f, Vector3.up, front, 0.156f, 0.052f, 0.033f, Verdigris);
                    Spike(seal + front * 0.06f, Vector3.down, front, 0.156f, 0.052f, 0.033f, Verdigris);

                    float length = sign > 0 ? 2.84f : 1.59f;
                    var pin = V(x + 0.09f * sign, top - 0.05f, side * 0.80f);
                    Block(pin, V(0.84f, 0.085f, 0.09f), Bronze);
                    Banner(pin, length, 0.59f, side, sign > 0 ? Peacock : Ochre);
                    Ivy(V(x - 0.41f * sign, top + 0.11f, 0.78f * side), side, 9 + sign * 2);
                    Ivy(V(x + 0.45f * sign, 0.91f, 0.80f * side), side, 6);
                }

                if (sign > 0)
                {
                    // The missing outer block leaves the coping visibly split.
                    Block(V(x + 0.20f, _axis + 0.84f), V(0.46f, 0.30f, 0.77f), Ash, -5f, 0.10f);
                    return;
                }
                float rise = _broken ? 0.68f : 1.62f;
                Block(V(x, _axis + 0.73f + rise * 0.5f), V(0.91f, rise, 1.06f), Chalk);
                Block(V(x, _axis + 0.79f + rise), V(1.13f, 0.18f, 1.31f), Slate);
                Block(V(x - 0.08f, _axis + 0.96f + rise), V(1.11f, 0.22f, 1.18f), Ash, 3f, 0.09f);
                Box(V(x, _axis + 0.87f + rise * 0.5f), V(0.96f, rise + 0.35f, 1.12f));
                if (!_broken)
                {
                    Block(V(x - 0.23f, _axis + rise + 1.47f), V(0.44f, 0.88f, 0.84f), Chalk, 0, 0.25f, true);
                    Block(V(x + 0.18f, _axis + rise + 1.25f), V(0.33f, 0.47f, 0.72f), Ash, 8, -0.14f);
                }
            }

            private void Dial()
            {
                float start = _broken ? 76f : 0f;
                float stop = _broken ? 389f : 360f;
                var q = Quaternion.identity;
                Band(_centre, q, 1.975f, 2.40f, 0.43f, Bronze, 52, true, start, stop);
                Band(_centre, q, 2.03f, 2.34f, 0.49f, Verdigris, 52, false, start, stop);
                Band(_centre, q, 2.32f, 2.43f, 0.54f, Gold, 52, false, start, stop);
                Band(_centre, q, 1.94f, 2.055f, 0.53f, Gold, 52, false, start, stop);
                for (int i = 0; i < 32; i++)
                {
                    float angle = 11.25f * i;
                    if (_broken && angle > 28f && angle < 78f) continue;
                    bool hour = i % 4 == 0;
                    Band(_centre, q, hour ? 1.89f : 2.15f, hour ? 2.48f : 2.34f,
                        hour ? 0.60f : 0.51f, hour ? Indigo : Gold, 1, false, angle - (hour ? 3f : 0.77f), angle + (hour ? 3f : 0.77f));
                    if (!hour) continue;
                    var pivot = _centre + Ray(angle) * 2.18f;
                    Band(pivot, q, 0, 0.108f, 0.64f, Gold, 8);
                }

                // The long needle bears a hollow eight-point rose. The unequal
                // rays and turquoise boss repeat the insignia on the hero's shield.
                int vertex = _mesh.Vertices.Count, index = _mesh.Triangles.Count;
                float tilt = _broken ? -8f : 12f;
                // Four brass trunnions carry the central rose. A thinner
                // graduated orbit runs through the bearings behind the hands.
                var track = _centre - Vector3.forward * 0.09f;
                Band(track, q, 1.414f, 1.492f, 0.10f, Bronze, 40, false, _broken ? 82f : 0f, _broken ? 352f : 360f);
                Band(track, q, 1.463f, 1.495f, 0.112f, Gold, 40, false, _broken ? 82f : 0f, _broken ? 352f : 360f);
                for (int i = 0; i < 4; i++)
                {
                    var dir = Ray(i * 90f + tilt);
                    Rod(_centre + dir * 0.36f, _centre + dir * 2.05f, 0.062f, Indigo);
                    Rod(_centre + dir * 1.71f, _centre + dir * 2.02f, 0.11f, Bronze);
                    Rod(_centre + dir * 1.73f, _centre + dir * 1.79f, 0.124f, Gold);
                    Band(_centre + dir * 1.45f, q, 0f, 0.119f, 0.31f, Verdigris, 8);
                    Band(_centre + dir * 1.45f, q, 0f, 0.062f, 0.34f, Gold, 8);
                }
                for (int i = 0; i < 8; i++)
                {
                    var dir = Ray(i * 45f + tilt);
                    float length = i % 4 == 2 ? 2.09f : i % 2 == 0 ? 1.27f : 0.81f;
                    Spike(_centre + dir * 0.31f, dir, Vector3.forward, length - 0.31f,
                        i % 2 == 0 ? 0.205f : 0.15f, 0.165f, i % 2 == 0 ? Gold : Bronze);
                }
                Band(_centre, q, 0.21f, 0.46f, 0.35f, Indigo, 16);
                Band(_centre, q, 0.18f, 0.275f, 0.41f, Gold, 16);
                Band(_centre, q, 0.40f, 0.49f, 0.39f, Gold, 16);
                if (!_broken)
                {
                    var crown = _centre + Vector3.up * 2.7f;
                    Band(crown, q, 0.22f, 0.39f, 0.31f, Gold, 12);
                    Spike(crown + Vector3.up * 0.32f, Vector3.up, Vector3.forward, 0.62f, 0.17f, 0.12f, Gold);
                }
                KeepSolid(vertex, index);
                // Different stone sizes mark the three sighting positions.
                for (int i = 0; i < (_broken ? 2 : 3); i++)
                {
                    var jewel = track + Ray(i == 0 ? 139f : i == 1 ? 302f : 48f) * 1.45f;
                    float size = 0.205f - 0.032f * i;
                    Band(jewel, q, 0f, size, 0.16f, Indigo, 12);
                    Band(jewel, q, size * 0.62f, size * 0.93f, 0.20f, Gold, 12);
                    Band(jewel, q, 0f, size * 0.59f, 0.223f, i == 1 ? Bronze : Verdigris, 8);
                }
            }

            private void Rod(Vector3 a, Vector3 b, float radius, Color colour)
            {
                var axis = b - a;
                Band((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.forward, axis.normalized),
                    0, radius, axis.magnitude, colour, 8);
            }

            private void Counterweight()
            {
                var arm = V(-PierX - 0.66f, _axis + (_broken ? 1.39f : 2.28f));
                Block(arm, V(1.84f, 0.17f, 0.23f), Bronze, 0, 0, true);
                var wheel = arm - Vector3.right * 0.86f;
                Rod(arm - V(0.56f, 0.03f), arm + V(0.30f, -0.79f), 0.063f, Bronze);
                Band(wheel, Quaternion.identity, 0, 0.20f, 0.31f, Indigo, 12);
                Band(wheel, Quaternion.identity, 0.13f, 0.21f, 0.34f, Gold, 12);
                Band(wheel, Quaternion.identity, 0, 0.071f, 0.41f, Bronze, 10);
                float drop = _broken ? 1.34f : 2.81f;
                var end = wheel - Vector3.up * drop;
                for (int s = -1; s <= 1; s += 2)
                    Rod(wheel + V(0.17f * s, 0), end + V(0.066f * s, -0.03f), 0.022f, Bronze);
                // A turned plumb bob with a copper shoulder, enamel facets,
                // an equatorial collar and a taper to the sighting point.
                int vertex = _mesh.Vertices.Count, index = _mesh.Triangles.Count;
                var heights = new[] { 0.075f, -0.035f, -0.18f, -0.23f, -0.41f, -0.48f, -0.69f, -0.76f, -1.14f };
                var radii = new[] { 0.11f, 0.14f, 0.31f, 0.33f, 0.28f, 0.29f, 0.14f, 0.16f, 0.015f };
                var finish = new[] { Gold, Bronze, Gold, Verdigris, Gold, Indigo, Bronze, Gold };
                for (int j = 0; j < 10; j++)
                {
                    var a = Ray(j * 36f);
                    var b = Ray((j + 1) * 36f);
                    Vector3 Ring(Vector3 ray, int k) => end + V(ray.x * radii[k], heights[k], ray.y * radii[k]);
                    for (int k = 0; k < finish.Length; k++)
                        Quad(Ring(a, k), Ring(b, k), Ring(b, k + 1), Ring(a, k + 1),
                            V(a.x + b.x, 0, a.y + b.y), finish[k]);
                    Tri(end + Vector3.up * heights[0], Ring(a, 0), Ring(b, 0), Vector3.up, Gold);
                    Tri(end + Vector3.up * heights[8], Ring(a, 8), Ring(b, 8), Vector3.down, Gold);
                }
                KeepSolid(vertex, index);
            }

            private void Remnants()
            {
                // Keep the western takeoff lane and both routes under the
                // instrument clear. Fallen masonry gathers on the eastern side.
                Block(V(-2.28f, 0.19f, 1.36f), V(1.07f, 0.57f, 0.71f), Ash, -19f, 0.19f, true);
                Block(V(-2.71f, 0.19f, -1.19f), V(0.64f, 0.61f, 0.53f), Chalk, 15f, -0.11f, true);
                Block(V(2.32f, 0.06f, 1.23f), V(0.70f, 0.38f, 0.53f), Chalk, 29f, 0.08f, true);
                if (_broken)
                {
                    // The fallen arc matches the missing sector in the hoop.
                    var centre = V(-2.69f, 0.29f, -0.30f);
                    var flat = Quaternion.Euler(89f, 0f, 0f);
                    Band(centre, flat, 1.975f, 2.40f, 0.42f, Verdigris, 8, true, 63f, 107f);
                    Band(centre, flat, 2.33f, 2.43f, 0.49f, Gold, 8, false, 63f, 107f);
                }
                else
                {
                    Block(V(-2.49f, 0.45f, 1.57f), V(0.61f, 0.24f, 0.45f), Chalk, -17f, 0.08f, true);
                    Block(V(-2.84f, 0.18f, 2.09f), V(0.65f, 0.34f, 0.57f), Ash, 21, -0.04f, true);
                }
            }

            // Chamfered ends and chipped corners catch the sun. A tilted fracture
            // changes just the top course, so the lower stones stay bedded.
            private void Block(Vector3 centre, Vector3 size, Color colour, float yaw = 0f,
                float fracture = 0f, bool solid = false)
            {
                int vertex = _mesh.Vertices.Count, index = _mesh.Triangles.Count;
                var q = Quaternion.Euler(0f, yaw, 0f);
                var up = Vector3.up;
                float x = size.x * 0.5f, z = size.z * 0.5f, y = size.y * 0.5f;
                float corner = Mathf.Min(x, z) * (colour.a < 0.1f ? 0.33f : 0.18f);
                float trim = Mathf.Min(y * 0.29f, corner * 0.40f);
                float a = corner * Roll(0.6f, 1.3f), b = corner * Roll(0.55f, 1.6f);
                float c = corner * Roll(0.63f, 1.2f), d = corner * Roll(0.75f, 1.55f);
                var rim = new[]
                {
                    V(x-a, 0, z), V(x, 0, z-a), V(x, 0, -z+b), V(x-b, 0, -z),
                    V(-x+c, 0, -z), V(-x, 0, -z+c), V(-x, 0, z-d), V(-x+d, 0, z)
                };
                Vector3 Corner(int i, int row)
                {
                    var p = rim[i];
                    float h = row < 2 ? -y : y + fracture * p.x / size.x;
                    if (row == 0 || row == 3)
                    {
                        p.x *= 1f - trim / x;
                        p.z *= 1f - trim / z;
                    }
                    else h += row == 1 ? trim : -trim;
                    return centre + q * p + up * h;
                }
                for (int i = 0; i < 8; i++)
                {
                    int j = (i + 1) % 8;
                    var normal = q * (rim[i] + rim[j]);
                    Tri(centre - up * y, Corner(i, 0), Corner(j, 0), -up, Tint(colour, 0.66f));
                    for (int row = 0; row < 3; row++)
                    {
                        var shade = row == 0 ? 0.70f : row == 2 ? 1.10f : 1f;
                        Quad(Corner(i, row), Corner(j, row), Corner(j, row + 1), Corner(i, row + 1),
                            normal, Tint(colour, shade));
                    }
                    Tri(centre + up * y, Corner(i, 3), Corner(j, 3), up, colour);
                }
                if (solid) KeepSolid(vertex, index);
            }

            // Annular sectors, also used horizontally for the survey table.
            private void Band(Vector3 centre, Quaternion q, float inner, float outer, float depth,
                Color colour, int steps, bool solid = false, float start = 0f, float stop = 360f)
            {
                int vertex = _mesh.Vertices.Count, index = _mesh.Triangles.Count;
                var axis = q * Vector3.forward;
                var front = centre + axis * (depth * 0.5f);
                var back = centre - axis * (depth * 0.5f);
                var a = q * Ray(start);
                for (int i = 0; i < steps; i++)
                {
                    var b = q * Ray(Mathf.Lerp(start, stop, (i + 1f) / steps));
                    Quad(front + a * outer, back + a * outer, back + b * outer, front + b * outer, a + b, colour);
                    if (inner > 0f)
                    {
                        Quad(front + a * inner, back + a * inner, back + b * inner, front + b * inner,
                            -a - b, Tint(colour, 0.75f));
                        // A pitched metal edge reflects sky and ground in separate bands.
                        if (colour.a > 0.2f && colour.r > 0.75f && steps >= 8)
                        {
                            float mid = (inner + outer) * 0.5f;
                            float relief = (outer - inner) * 0.26f;
                            for (int s = -1; s <= 1; s += 2)
                            {
                                var p = s > 0 ? front : back;
                                var apex = p + axis * (s * relief);
                                Quad(p + a * inner, apex + a * mid, apex + b * mid, p + b * inner, axis * s, colour);
                                Quad(apex + a * mid, p + a * outer, p + b * outer, apex + b * mid, axis * s, colour);
                            }
                        }
                        else
                        {
                            Quad(front + a * inner, front + a * outer, front + b * outer, front + b * inner, axis, colour);
                            Quad(back + a * inner, back + a * outer, back + b * outer, back + b * inner, -axis, colour);
                        }
                    }
                    else
                    {
                        Tri(front, front + a * outer, front + b * outer, axis, colour);
                        Tri(back, back + a * outer, back + b * outer, -axis, colour);
                    }
                    if (stop - start < 359.99f)
                    {
                        if (i == 0) Quad(front + a * inner, back + a * inner, back + a * outer, front + a * outer,
                            Vector3.Cross(a, axis), Tint(colour, 0.72f));
                        if (i == steps - 1) Quad(front + b * inner, back + b * inner, back + b * outer, front + b * outer,
                            Vector3.Cross(axis, b), Tint(colour, 0.72f));
                    }
                    a = b;
                }
                if (solid) KeepSolid(vertex, index);
            }

            private void Spike(Vector3 root, Vector3 dir, Vector3 normal, float height, float width, float thickness, Color colour)
            {
                var tip = root + dir * height;
                var mid = root + dir * (height * 0.19f);
                var wing = Vector3.Cross(normal, dir) * width;
                for (int s = -1; s <= 1; s += 2)
                {
                    var n = normal * s;
                    var ridge = mid + n * thickness;
                    Tri(root, mid - wing, ridge, n, colour);
                    Tri(root, mid + wing, ridge, n, Tint(colour, 0.74f));
                    Tri(tip, mid - wing, ridge, n, colour);
                    Tri(tip, mid + wing, ridge, n, Tint(colour, 0.83f));
                }
            }

            private void Banner(Vector3 pin, float length, float width, int side, Color dye)
            {
                const int rows = 16, columns = 8;
                var normal = Vector3.forward * side;
                for (int row = 0; row <= rows; row++)
                for (int j = 0; j <= columns; j++)
                {
                    float t = (float)row / rows, u = (float)j / columns;
                    float wave = Mathf.Sin(12f * u + t * 3f) * (0.02f + 0.04f * t);
                    float notch = (1f - Mathf.Abs(2f * u - 1f)) * 0.31f * Mathf.InverseLerp(0.81f, 1f, t);
                    var p = pin + V((u - 0.5f) * width, -t * length + notch, side * (t * 0.15f + wave));
                    int a = _mesh.Add(p, normal, dye, Vector4.zero, new Vector2(u, t));
                    if (row == 0 || j == 0) continue;
                    int top = a - columns - 1;
                    Index(a, a - 1, top - 1);
                    Index(a, top - 1, top);
                    Index(a, top - 1, a - 1);
                    Index(a, top, top - 1);
                }
            }

            private void Ivy(Vector3 root, int side, int count)
            {
                var normal = V(0, 0.43f, side).normalized;
                var leaf = new Color(0.19f, 0.51f, 0.22f, 0.7f);
                var sprout = new Color(0.65f, 0.81f, 0.20f, 0.7f);
                for (int i = 0; i < count; i++)
                {
                    float size = Roll(0.11f, 0.19f) * (1f - i * 0.43f / count);
                    var next = root + V(Roll(-0.065f, 0.061f), -size * 0.76f, 0f);
                    var rib = Vector3.right * 0.013f;
                    Quad(root - rib, root + rib, next + rib, next - rib, normal, leaf);
                    var dir = V(i % 2 == 0 ? 1f : -1f, Roll(-0.9f, -0.37f), 0.48f * side);
                    var tail = root + dir * size;
                    var wing = Vector3.Cross(normal, dir).normalized * (size * 0.42f);
                    var fold = Vector3.Lerp(root, tail, 0.34f) + normal * (size * 0.17f);
                    var colour = Color.Lerp(leaf, sprout, Roll(0.03f, 0.89f));
                    Tri(root, tail, fold + wing, normal, colour);
                    Tri(root, tail, fold - wing, normal, Tint(colour, 0.73f));
                    root = next;
                }
            }

            private static Color Tint(Color c, float shade) => new Color(c.r * shade, c.g * shade, c.b * shade, c.a);

            private void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outwards, Color colour)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, outwards) < 0f) { n = -n; (b, c) = (c, b); }
                int i = _mesh.Add(a, n, colour, Vector4.zero);
                _mesh.Add(b, n, colour, Vector4.zero);
                _mesh.Add(c, n, colour, Vector4.zero);
                Index(i, i + 1, i + 2);
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, Color colour)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                bool flip = Vector3.Dot(n, outwards) < 0f;
                if (flip) { n = -n; (b, d) = (d, b); }
                // Soft contact shade along the lower edge of each stone course.
                var foot = colour.a < 0.1f && Mathf.Abs(n.y) < 0.35f ? Tint(colour, 0.75f) : colour;
                int i = _mesh.Add(a, n, foot, Vector4.zero);
                _mesh.Add(b, n, flip ? colour : foot, Vector4.zero);
                _mesh.Add(c, n, colour, Vector4.zero);
                _mesh.Add(d, n, flip ? foot : colour, Vector4.zero);
                Index(i, i + 1, i + 2);
                Index(i, i + 2, i + 3);
            }

            private void Index(int a, int b, int c)
            {
                _mesh.Triangles.Add(a);
                _mesh.Triangles.Add(b);
                _mesh.Triangles.Add(c);
            }

            private void KeepSolid(int vertex, int index)
            {
                int offset = _solid.Count - vertex;
                for (int i = vertex; i < _mesh.Vertices.Count; i++) _solid.Add(_mesh.Vertices[i]);
                for (int i = index; i < _mesh.Triangles.Count; i++) _indices.Add(_mesh.Triangles[i] + offset);
            }

            private void Box(Vector3 centre, Vector3 size)
            {
                var box = _root.AddComponent<BoxCollider>();
                box.center = centre;
                box.size = size;
            }
        }
    }
}
