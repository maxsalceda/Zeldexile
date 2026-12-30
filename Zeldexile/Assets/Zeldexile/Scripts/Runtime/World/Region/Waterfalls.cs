using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The falls of a stream: wherever its surface drops about a metre between two profile samples, the flat ribbon
    /// stops at the lip and the water leaves it on a free-fall arc, in two sheets, over a wet rock face, with
    /// splashes, mist and droplets where it lands. Looks only: no colliders and no change to the height field.
    /// </summary>
    internal static class Waterfalls
    {
        private const float Span = 2f;      // the stream profile is sampled every two metres
        private const float MinDrop = 0.85f;
        private const float TallDrop = 2f;
        private const float Gravity = 9.81f;

        internal struct Drop
        {
            /// <summary>Arc length of the lip, of the end of the slope under the fall and of where the water lands.</summary>
            public float Lip, Foot, Landing;
            public float Top, Bottom, Width;
            public float Height => Top - Bottom;
        }

        internal static List<Drop> Find(RegionTerrain terrain, HeightField field, int index)
        {
            var drops = new List<Drop>();
            var line = terrain.StreamLineOf(index);
            for (var s = 0f; s + Span <= line.Length; s += Span)
            {
                var top = terrain.StreamSurface(index, s, out var width, out _);
                var bottom = terrain.StreamSurface(index, s + Span, out _, out _);
                if (top - bottom < MinDrop) continue;
                var p = line.At(s, out _);
                if (!field.Contains(p.u, p.v) || field.Nearest(p.u, p.v).LakeDistance < 0f) continue;
                var next = bottom - terrain.StreamSurface(index, Mathf.Min(s + 2f * Span, line.Length), out _, out _);
                var reach = next > MinDrop * 0.6f ? 0.15f : Mathf.Min(0.3f + 0.13f * (top - bottom), 1.1f);
                drops.Add(new Drop { Lip = s, Foot = s + Span, Landing = s + Span + reach, Top = top, Bottom = bottom, Width = width });
            }
            return drops;
        }

        /// <summary>The ribbon leaves a hole here: the curtain takes over.</summary>
        internal static bool Falls(List<Drop> drops, float s)
        {
            foreach (var d in drops)
                if (s > d.Lip + 0.01f && s < d.Foot - 0.01f) return true;
            return false;
        }

        /// <summary>How churned the pool is at s: full where the water lands, gone some metres downstream.</summary>
        internal static float Churn(List<Drop> drops, float s)
        {
            var churn = 0f;
            foreach (var d in drops)
            {
                if (s < d.Foot - 0.6f) continue;
                var length = 2.4f + 1.1f * d.Height;
                churn = Mathf.Max(churn, (1f - Mathf.SmoothStep(0f, 1f, (s - d.Landing) / length)) * Mathf.Lerp(0.72f, 1f, d.Height * 0.4f));
            }
            return churn;
        }

        internal static void Build(Transform parent, RegionTerrain terrain, HeightField field, int index, List<Drop> drops, GameObject owner)
        {
            var line = terrain.StreamLineOf(index);
            foreach (var drop in drops)
            {
                var go = new GameObject("Queda d'água");
                go.transform.SetParent(parent, false);
                var seed = Mathf.Abs(RegionMath.HashString(terrain.StreamDataOf(index).id) % 97) + drop.Lip * 1.37f;

                go.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(owner, Curtain(line, field, drop, seed));
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = CurtainMaterial();
                renderer.shadowCastingMode = ShadowCastingMode.Off;

                var rock = new GameObject("Rocha molhada");
                rock.transform.SetParent(go.transform, false);
                rock.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(owner, RockFace(line, field, drop, seed));
                rock.AddComponent<MeshRenderer>().sharedMaterial = StreamDetails.StoneMaterial();

                Landing(go.transform, line, drop);
            }
        }

        /// <summary>Distance from the lip and level of the arc after a fraction q of the whole fall time.</summary>
        private static Vector2 Arc(Drop d, float q) => new Vector2((d.Landing - d.Lip) * q, d.Top - (d.Height + 0.22f) * q * q);

        /// <summary>A point at arc length s and a signed distance to the left of the stream.</summary>
        private static P2 Beside(Polyline line, float s, float left)
        {
            var p = line.At(Mathf.Clamp(s, 0f, line.Length), out _);
            var dir = (line.At(Mathf.Min(s + 1.5f, line.Length), out _) - line.At(Mathf.Max(s - 1.5f, 0f), out _)).Normalized;
            return p + dir.Left * left;
        }

        private static float Half(Drop d, float q) => d.Width * 0.5f * (1f + 0.05f * Mathf.Max(0f, q));

        private static Mesh Curtain(Polyline line, HeightField field, Drop d, float seed)
        {
            var tall = d.Height > TallDrop;
            int rows = tall ? 20 : 12, cols = Mathf.Clamp(Mathf.RoundToInt(d.Width * (tall ? 4f : 2.6f)), 8, 30);
            const int ahead = 3; // rows over the river, before the lip
            var time = Mathf.Sqrt(2f * (d.Height + 0.22f) / Gravity);
            var speed = (d.Landing - d.Lip) / time;
            var stride = rows + ahead + 1;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var shape = new List<Vector4>();
            var triangles = new List<int>();
            for (var sheet = 0; sheet < 2; sheet++)
            {
                var back = sheet == 0;
                var start = vertices.Count;
                P2 At(int c, int k, float pushed, out float y)
                {
                    var r = 1f - 2f * c / cols;
                    // The current is faster in the middle and no two strands jump alike.
                    var jump = 1f + 0.10f * (1f - r * r) + 0.16f * (Mathf.PerlinNoise(c * 0.43f + seed, seed * 0.31f) - 0.5f);
                    if (back) jump *= 0.90f;
                    var q = (float)k / rows;
                    var arc = k < 0 ? new Vector2(k * 0.3f, d.Top) : Arc(d, q);
                    y = arc.y + 0.025f;
                    return Beside(line, d.Lip + arc.x * Mathf.Lerp(1f, jump, q) + pushed, r * Half(d, q));
                }

                // The terrain triangles are wider than the fall: keep the water in front of them. The shift is
                // smoothed over the sheet, so it reads as the water leaning out and never as a fold.
                var push = new float[cols + 1, rows + 1];
                for (var c = 0; c <= cols; c++)
                for (var k = 1; k < rows; k++)
                    for (var i = 0; i < 9; i++)
                    {
                        var at = At(c, k, push[c, k], out var y);
                        if (!field.Contains(at.u, at.v) || field.Height(at.u, at.v) <= y - (back ? 0.10f : 0.22f)) break;
                        push[c, k] += 0.12f;
                    }
                for (var pass = 0; pass < 6; pass++)
                {
                    var next = new float[cols + 1, rows + 1];
                    for (var c = 0; c <= cols; c++)
                    for (var k = 1; k <= rows; k++)
                    {
                        int l = Mathf.Max(c - 1, 0), m = Mathf.Min(c + 1, cols), n = Mathf.Min(k + 1, rows);
                        next[c, k] = Mathf.Max(0.8f * push[c, k], (push[c, k] * 2f + push[l, k] + push[m, k] + push[c, k - 1] + push[c, n]) / 6f);
                    }
                    push = next;
                }

                for (var c = 0; c <= cols; c++)
                for (var k = -ahead; k <= rows; k++)
                {
                    var q = (float)k / rows;
                    var r = 1f - 2f * c / cols;
                    var at = At(c, k, k < 0 ? 0f : push[c, k], out var y);
                    vertices.Add(new Vector3(at.u, y, at.v));
                    uv.Add(new Vector2((1f - r) * Half(d, q) + seed, k < 0 ? k * 0.3f / speed : time * q));
                    shape.Add(new Vector4(k < 0 ? k * 0.0741f : q, (1f - Mathf.Abs(r)) * Half(d, q), back ? 1f : 0f, d.Height));
                }
                for (var c = 0; c < cols; c++)
                for (var k = 0; k < stride - 1; k++)
                {
                    int a = start + c * stride + k, b = a + stride;
                    triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                    triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
                }
            }

            var mesh = new Mesh { name = "Véu d'água" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, shape);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // Outward means up and downstream: the middle of the lip always faces the sky.
            var normals = mesh.normals;
            if (normals[cols / 2 * stride + ahead].y < 0f)
                for (var i = 0; i < normals.Length; i++) normals[i] = -normals[i];
            mesh.normals = normals;
            mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.one);
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Broken slabs behind the curtain. They follow the bed between lip and foot, stay under the arc
        /// and sink into the banks at both sides.</summary>
        private static Mesh RockFace(Polyline line, HeightField field, Drop d, float seed)
        {
            var builder = new StylizedTree.Builder();
            var cols = Mathf.Clamp(Mathf.RoundToInt(d.Width * 1.5f) + 3, 7, 16);
            var rows = Mathf.Clamp(Mathf.RoundToInt(d.Height * 1.7f) + 2, 4, 10);
            var reach = d.Width * 0.5f + 0.35f;
            var rough = Mathf.Min(0.34f, 0.10f + 0.06f * d.Height);
            var grid = new Vector3[cols + 1, rows + 1];
            for (var c = 0; c <= cols; c++)
            for (var k = 0; k <= rows; k++)
            {
                var t = (float)k / rows;
                var lump = Mathf.PerlinNoise(c * 0.71f + seed, k * 0.83f + seed * 0.7f);
                var slab = Mathf.PerlinNoise(c * 0.37f + seed * 0.3f, k * 0.29f) - 0.5f;
                var across = reach * (1f - 2f * c / cols) + (c == 0 || c == cols ? 0f : (lump - 0.5f) * 0.35f);
                var down = Mathf.Max(0.02f, Mathf.Lerp(0.02f, Span + 0.25f, t) + slab * rough * 1.6f);
                var at = Beside(line, d.Lip + down, across);
                var y = Mathf.Lerp(d.Top - 0.16f, d.Bottom - 0.35f, t) + (k == 0 ? 0f : (lump - 0.35f) * rough);
                var side = Mathf.InverseLerp(d.Width * 0.5f - 0.2f, reach, Mathf.Abs(across));
                if (field.Contains(at.u, at.v))
                {
                    var ground = field.Height(at.u, at.v);
                    y = Mathf.Lerp(Mathf.Max(y, ground + 0.05f), ground - 0.15f, Mathf.SmoothStep(0f, 1f, side * 1.4f));
                }
                // Never in front of the water.
                if (side < 0.2f) y = Mathf.Min(y, Arc(d, Mathf.Clamp01(down / (d.Landing - d.Lip))).y - 0.12f);
                grid[c, k] = new Vector3(at.u, y, at.v);
            }

            for (var c = 0; c < cols; c++)
            for (var k = 0; k < rows; k++)
            {
                Vector3 a = grid[c, k], b = grid[c + 1, k], e = grid[c, k + 1], f = grid[c + 1, k + 1];
                if ((c + k) % 2 == 0)
                {
                    Face(builder, a, b, f, seed);
                    Face(builder, a, f, e, seed);
                }
                else
                {
                    Face(builder, a, b, e, seed);
                    Face(builder, b, f, e, seed);
                }
            }
            return StylizedTree.Finish(builder, "Rocha da queda");
        }

        private static void Face(StylizedTree.Builder builder, Vector3 a, Vector3 b, Vector3 c, float seed)
        {
            var normal = Vector3.Cross(b - a, c - a).normalized;
            if (normal.y < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            var middle = (a + b + c) / 3f;
            // Rounded by the water: facets stay, their edges soften.
            normal = (normal + Vector3.up * 0.35f).normalized;
            var tone = Mathf.PerlinNoise(middle.x * 1.7f + seed, middle.y * 2.3f + middle.z);
            var color = Color.Lerp(new Color(0.20f, 0.25f, 0.26f), new Color(0.34f, 0.38f, 0.35f), tone);
            // Moss holds on to the ledges the light reaches.
            color = Color.Lerp(color, new Color(0.20f, 0.34f, 0.20f), Mathf.InverseLerp(0.62f, 0.95f, normal.y) * 0.75f);
            color.a = 1f;
            foreach (var v in new[] { a, b, c }) builder.Triangles.Add(builder.Add(v, normal, color, default));
        }

        // ---------------------------------------------------------------- where it lands

        private static void Landing(Transform parent, Polyline line, Drop d)
        {
            var p = line.At(Mathf.Min(d.Landing, line.Length), out var dir);
            var current = new Vector3(dir.u, 0f, dir.v);
            var at = new Vector3(p.u, d.Bottom + 0.05f, p.v);
            var width = d.Width * 0.92f;
            var power = Mathf.Sqrt(d.Height);
            var tall = d.Height > TallDrop;

            // Dense foam leaping along the whole landing line and carried off by the current.
            var splash = Puffs(parent, "Espuma da queda", at, Vector3.up + current * 0.45f, current, new Vector3(width, 0.35f, 0.05f),
                SplashMaterial(), width * (tall ? 15f : 6f), new Vector2(0.5f, 1.05f), new Vector2(0.3f, 1.05f) * power,
                new Vector2(0.28f, 0.62f) * Mathf.Lerp(0.8f, 1.5f, (d.Height - 1f) / 4f), 0.55f, 1.7f);
            var drift = splash.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = current.x * 0.5f;
            drift.y = 0f;
            drift.z = current.z * 0.5f;
            if (!tall) return;

            // Slow mist that climbs in front of the curtain and drifts away.
            var mist = Puffs(parent, "Névoa da queda", at + Vector3.up * 0.25f, Vector3.up + current * 0.7f, current, new Vector3(width * 0.9f, 0.6f, 0.1f),
                MistMaterial(), width * 1.6f, new Vector2(1.8f, 3.4f), new Vector2(0.18f, 0.42f) * power,
                new Vector2(0.9f, 1.5f) * Mathf.Lerp(0.8f, 1.35f, (d.Height - 2f) / 3f), -0.01f, 1.9f);
            mist.gameObject.AddComponent<MistInWind>().Current = current * 0.12f;
            Drops(parent, at, current, width, power);
        }

        /// <summary>The mist of a fall goes where the wind of the moment takes it, further in a gust.</summary>
        private sealed class MistInWind : MonoBehaviour
        {
            internal Vector3 Current;
            private ParticleSystem _mist;
            private Renderer _shown;

            private void Awake()
            {
                _mist = GetComponent<ParticleSystem>();
                _shown = GetComponent<Renderer>();
                var drift = _mist.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
            }

            private void Update()
            {
                if (!_shown.isVisible) return;
                var wind = Atmosphere.WindField.At(transform.position);
                var drift = _mist.velocityOverLifetime;
                var force = 0.10f + 0.95f * wind.z;
                drift.x = Current.x + wind.x * force;
                drift.y = 0f;
                drift.z = Current.z + wind.y * force;
            }
        }

        private static ParticleSystem Emitter(Transform parent, string name, Vector3 at, Vector3 direction, Vector3 current, Vector3 box,
            float rate, Vector2 life, Vector2 speed, Vector2 size, float gravity, float scatter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(direction, current);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.gravityModifier = gravity;
            main.maxParticles = Mathf.CeilToInt(rate * life.y) + 4;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            shape.randomDirectionAmount = scatter;
            go.GetComponent<ParticleSystemRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        private static ParticleSystem Puffs(Transform parent, string name, Vector3 at, Vector3 direction, Vector3 current, Vector3 box,
            Material material, float rate, Vector2 life, Vector2 speed, Vector2 size, float gravity, float growth)
        {
            var ps = Emitter(parent, name, at, direction, current, box, rate, life, speed, size, gravity, 0.16f);
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, growth));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.16f), new GradientAlphaKey(0.75f, 0.45f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomXY
            });
            ps.Play();
            return ps;
        }

        /// <summary>Small ballistic drops, drawn out along their own path.</summary>
        private static void Drops(Transform parent, Vector3 at, Vector3 current, float width, float power)
        {
            var ps = Emitter(parent, "Gotas da queda", at, Vector3.up + current * 0.55f, current, new Vector3(width, 0.3f, 0.05f),
                width * 16f, new Vector2(0.35f, 0.75f), new Vector2(1.1f, 2.3f) * power, new Vector2(0.008f, 0.024f), 1f, 0.3f);
            var main = ps.main;
            main.startColor = new Color(0.92f, 0.99f, 1f, 0.85f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f;
            renderer.lengthScale = 1.4f;
            ps.Play();
        }

        private static Material _curtain, _splash, _mist;
        private static Texture2D _texture;

        /// <summary>Strands, foam lace and soft patches (Tools/Agua/textura.py).</summary>
        internal static Texture2D Texture => _texture != null ? _texture : _texture = Resources.Load<Texture2D>("Textures/agua_queda");

        private static Material CurtainMaterial() => _curtain != null ? _curtain : _curtain = Make("Zeldexile/Waterfall", "Véu d'água");

        private static Material SplashMaterial() => _splash != null ? _splash : _splash = Make("Zeldexile/WaterMist", "Espuma da queda");

        private static Material MistMaterial()
        {
            if (_mist != null) return _mist;
            _mist = Make("Zeldexile/WaterMist", "Névoa da queda");
            _mist.SetFloat("_Density", 0.40f);
            _mist.SetFloat("_Edge", 0.85f);
            _mist.SetFloat("_Contact", 0.9f);
            return _mist;
        }

        private static Material Make(string shader, string name)
        {
            var material = new Material(Shader.Find(shader)) { name = name };
            material.SetTexture("_WaterTex", Texture);
            return material;
        }
    }
}
