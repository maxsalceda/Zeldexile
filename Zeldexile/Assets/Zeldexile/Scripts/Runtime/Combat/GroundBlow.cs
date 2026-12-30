using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.World.Region;

namespace Zeldexile.Combat
{
    /// <summary>
    /// A club as heavy as a man meets the floor: a low ring of dust runs out from under it and pebbles jump, bounce once
    /// or twice and lie still. One mesh for all the blows there are, drawn once, and nothing at all while there are none.
    /// </summary>
    internal sealed class GroundBlow : MonoBehaviour
    {
        /// <summary>The puffs one full blow raises, and the most that is drawn at a time.</summary>
        private const int Puffs = 15, MostPuffs = 60, MostStones = 52;
        /// <summary>How long a pebble stays after it lies still, and how long it takes to sink out of sight (s).</summary>
        private const float Lies = 1.6f, Sinks = 0.5f;
        /// <summary>The earth of the floor: dust is paler than stone.</summary>
        private static readonly Color Earth = new Color(0.80f, 0.71f, 0.57f), Pebble = new Color(0.50f, 0.44f, 0.37f);

        private struct Puff
        {
            internal Vector3 At, Speed;
            internal float Born, Life, Size, Seed, Turn;
            internal Color Tint;
        }

        private struct Stone
        {
            internal Vector3 At, Speed, Spin;
            internal Quaternion Turn;
            internal float Floor, Size, Born, Still;
            internal Color Tint;
        }

        private static GroundBlow _current;

        private readonly List<Puff> _puffs = new List<Puff>(MostPuffs);
        private readonly List<Stone> _stones = new List<Stone>(MostStones);
        private readonly List<Vector3> _points = new List<Vector3>(1024);
        private readonly List<Color> _colors = new List<Color>(1024);
        private readonly List<Vector2> _uv = new List<Vector2>(1024), _ages = new List<Vector2>(1024);
        private readonly List<int> _faces = new List<int>(2048);
        private Mesh _mesh;
        private Material _look;
        private MeshRenderer _view;

        /// <summary>
        /// The head of a club <paramref name="along"/> (its half length and way, flat) comes down at <paramref name="at"/>,
        /// on the floor, under a light of that color. <paramref name="force"/> 1 is the blow of a Troll; a fall and a
        /// heavy step raise less.
        /// </summary>
        internal static void Strike(Vector3 at, Vector3 along, Color light, float force = 1f, int stones = 13)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (_current == null) _current = new GameObject("Poeira das pancadas").AddComponent<GroundBlow>();
            _current.Raise(at, along, light, force, stones);
        }

        /// <summary>A long breath from a mouth: small pale puffs that run after one another along <paramref name="way"/> and open as they slow down.</summary>
        internal static void Breathe(Vector3 mouth, Vector3 way, Color light)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (_current == null) _current = new GameObject("Poeira das pancadas").AddComponent<GroundBlow>();
            var most = Mathf.Max(light.r, Mathf.Max(light.g, light.b));
            light *= (Mathf.Min(most, 0.85f) * 0.72f + 0.30f) / Mathf.Max(most, 0.01f);
            for (var i = 0; i < 11; i++)
            {
                if (_current._puffs.Count >= MostPuffs) _current._puffs.RemoveAt(0);
                _current._puffs.Add(new Puff
                {
                    At = mouth, Speed = (way + Random.insideUnitSphere * 0.11f) * Random.Range(3.6f, 5.0f), Born = Time.time + i * 0.035f, Life = Random.Range(0.42f, 0.62f),
                    Size = Random.Range(0.045f, 0.075f), Seed = Random.Range(0f, 90f), Turn = Random.Range(-0.5f, 0.5f), Tint = new Color(0.93f, 0.91f, 0.88f) * light
                });
            }

            _current.enabled = true;
        }

        private void Awake()
        {
            _mesh = new Mesh { name = "Poeira das pancadas" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _look = new Material(Shader.Find("Zeldexile/BlowDust")) { name = "Poeira das pancadas" };
            _view = gameObject.AddComponent<MeshRenderer>();
            _view.sharedMaterial = _look;
            _view.shadowCastingMode = ShadowCastingMode.Off;
            _view.receiveShadows = false;
            _view.lightProbeUsage = LightProbeUsage.Off;
            _view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _view.enabled = false;
        }

        private void OnDestroy()
        {
            if (_current == this) _current = null;
            if (_mesh != null) Destroy(_mesh);
            if (_look != null) Destroy(_look);
        }

        private void Raise(Vector3 at, Vector3 along, Color light, float force, int stones)
        {
            // Dust hangs in the light: a little clearer than the floor it came from, never brighter than day.
            var most = Mathf.Max(light.r, Mathf.Max(light.g, light.b));
            light *= (Mathf.Min(most, 0.85f) * 0.72f + 0.18f) / Mathf.Max(most, 0.01f);
            var puffs = Mathf.CeilToInt(Puffs * force);
            for (var i = 0; i < puffs; i++)
            {
                if (_puffs.Count >= MostPuffs) _puffs.RemoveAt(0);
                var way = Quaternion.Euler(0f, (i + Random.value) * 360f / puffs, 0f) * Vector3.forward;
                // Every third one stays over the blow and rises; the others run out along the floor.
                var stays = i % 3 == 0;
                _puffs.Add(new Puff
                {
                    At = at + along * Random.Range(-1f, 1f) + way * 0.16f + Vector3.up * 0.06f,
                    Speed = way * ((stays ? Random.Range(0.4f, 1.1f) : Random.Range(1.7f, 3.3f)) * force) + Vector3.up * ((stays ? Random.Range(0.9f, 1.7f) : Random.Range(0.25f, 0.65f)) * force),
                    Born = Time.time + (stays ? Random.Range(0.02f, 0.09f) : 0f), Life = Random.Range(0.62f, 1.05f), Size = Random.Range(0.17f, 0.30f) * force,
                    Seed = Random.Range(0f, 90f), Turn = Random.Range(-0.5f, 0.5f), Tint = Earth * light * Random.Range(0.92f, 1.08f)
                });
            }

            for (var i = 0; i < stones; i++)
            {
                if (_stones.Count >= MostStones) _stones.RemoveAt(0);
                var way = Quaternion.Euler(0f, (i + Random.value) * 360f / stones, 0f) * Vector3.forward;
                _stones.Add(new Stone
                {
                    At = at + along * Random.Range(-1f, 1f) + way * 0.10f + Vector3.up * 0.05f, Speed = way * (Random.Range(0.8f, 2.6f) * force) + Vector3.up * (Random.Range(1.6f, 4.0f) * force),
                    Spin = Random.onUnitSphere * Random.Range(300f, 900f), Turn = Random.rotation, Floor = at.y, Size = Random.Range(0.026f, 0.072f) * force, Born = Time.time, Still = -1f,
                    Tint = Pebble * light * Random.Range(0.80f, 1.25f)
                });
            }

            enabled = true;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            var now = Time.time;
            var camera = Camera.main;
            _points.Clear();
            _colors.Clear();
            _uv.Clear();
            _ages.Clear();
            _faces.Clear();
            if (camera == null) return;
            for (var i = _stones.Count - 1; i >= 0; i--)
            {
                var s = _stones[i];
                if (s.Still < 0f)
                {
                    s.Speed.y -= 9.8f * dt;
                    s.At += s.Speed * dt;
                    s.Turn = Quaternion.Euler(s.Spin * dt) * s.Turn;
                    if (s.At.y < s.Floor + s.Size * 0.6f && s.Speed.y < 0f)
                    {
                        s.At.y = s.Floor + s.Size * 0.6f;
                        if (s.Speed.y > -0.7f) s.Still = now;
                        s.Speed = new Vector3(s.Speed.x * 0.55f, -s.Speed.y * 0.34f, s.Speed.z * 0.55f);
                        s.Spin *= 0.5f;
                    }
                }

                var sunk = s.Still < 0f ? 0f : (now - s.Still - Lies) / Sinks;
                if (sunk >= 1f || now - s.Born > 6f)
                {
                    _stones.RemoveAt(i);
                    continue;
                }

                _stones[i] = s;
                Draw(s, Mathf.Max(0f, sunk));
            }

            Vector3 right = camera.transform.right, up = camera.transform.up;
            for (var i = _puffs.Count - 1; i >= 0; i--)
            {
                var p = _puffs[i];
                var age = (now - p.Born) / p.Life;
                if (age >= 1f)
                {
                    _puffs.RemoveAt(i);
                    continue;
                }

                if (age < 0f) continue;
                p.At += p.Speed * dt;
                p.Speed *= Mathf.Exp(-4.6f * dt);
                _puffs[i] = p;
                Draw(p, age, right, up);
            }

            _view.enabled = _faces.Count > 0;
            _mesh.Clear();
            if (_view.enabled)
            {
                _mesh.SetVertices(_points);
                _mesh.SetColors(_colors);
                _mesh.SetUVs(0, _uv);
                _mesh.SetUVs(1, _ages);
                _mesh.SetTriangles(_faces, 0);
            }

            if (_puffs.Count == 0 && _stones.Count == 0) enabled = false;
        }

        private void Draw(in Puff p, float age, Vector3 right, Vector3 up)
        {
            // It opens at once and then grows slowly.
            var size = p.Size * (0.55f + 1.35f * Mathf.Sqrt(age));
            var turn = p.Turn * (0.4f + age);
            Vector3 x = (right * Mathf.Cos(turn) + up * Mathf.Sin(turn)) * size, y = (up * Mathf.Cos(turn) - right * Mathf.Sin(turn)) * (size * 0.86f);
            var first = _points.Count;
            var tint = p.Tint;
            tint.a = 0.58f;
            for (var k = 0; k < 4; k++)
            {
                float a = k == 1 || k == 2 ? 1f : -1f, b = k > 1 ? 1f : -1f;
                _points.Add(p.At + x * a + y * b);
                _colors.Add(tint);
                _uv.Add(new Vector2(a, b));
                _ages.Add(new Vector2(p.Seed, age));
            }

            _faces.Add(first);
            _faces.Add(first + 1);
            _faces.Add(first + 2);
            _faces.Add(first);
            _faces.Add(first + 2);
            _faces.Add(first + 3);
        }

        /// <summary>A chip of rock: a crooked double pyramid, each face in the tone its slope takes.</summary>
        private static readonly Vector3[] Corners =
        {
            new Vector3(0.1f, 0.8f, 0f), new Vector3(1.1f, 0.1f, 0.3f), new Vector3(0.1f, -0.1f, 1f), new Vector3(-0.9f, 0.15f, 0.2f), new Vector3(-0.1f, 0f, -0.9f), new Vector3(0f, -0.7f, 0.1f)
        };

        private void Draw(in Stone s, float sunk)
        {
            var at = s.At + Vector3.down * (s.Size * 1.4f * sunk);
            for (var k = 0; k < 8; k++)
            {
                int side = 1 + k % 4, next = 1 + (k + 1) % 4, tip = k < 4 ? 0 : 5;
                Vector3 a = s.Turn * Corners[tip] * s.Size, b = s.Turn * Corners[side] * s.Size, c = s.Turn * Corners[next] * s.Size;
                var face = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(face, a + b + c) < 0f) face = -face;
                var tint = s.Tint * (0.72f + 0.42f * Mathf.Clamp01(face.y * 0.6f + 0.4f));
                tint.a = 1f;
                var first = _points.Count;
                _points.Add(at + a);
                _points.Add(at + b);
                _points.Add(at + c);
                for (var j = 0; j < 3; j++)
                {
                    _colors.Add(tint);
                    _uv.Add(Vector2.zero);
                    _ages.Add(new Vector2(0f, -1f));
                    _faces.Add(first + j);
                }
            }
        }
    }
}
