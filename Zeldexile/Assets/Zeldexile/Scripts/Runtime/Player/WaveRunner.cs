using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World;
using Zeldexile.World.Region;

namespace Zeldexile.Player
{
    /// <summary>
    /// The wave Anahí turns into (<see cref="WaveRun"/>): her body goes to water (<see cref="WaterBody"/>) and sinks into a crest that runs
    /// along the path she takes, with a sheet thrown to each side. When she stops, the body rises out of the ground as water, becomes her
    /// again, and spears of water go out all around. The meshes are rebuilt only while there is water to show.
    /// </summary>
    [DefaultExecutionOrder(1190)]
    internal sealed class WaveRunner : MonoBehaviour
    {
        private const int Long = 30, High = 9, Round = 48, Wide = 49, Over = 26, Spears = 16, SpearLong = 10, SpearRound = 8;
        private const float Tail = 3.6f, Nose = 0.55f, BreakTime = 0.95f, Strike = 0.14f;

        private PlayerMotor _motor;
        private PlayerCharacter _hero;
        private readonly List<Vector3> _path = new(96);
        private readonly List<Vector3> _points = new(1400);
        private readonly List<Vector3> _normals = new(1400);
        private readonly List<Vector4> _flow = new(1400);
        private readonly List<int> _faces = new(8000);
        private Mesh _mesh;
        private MeshRenderer _view;
        private ParticleSystem _drops;
        private AudioSource _voice, _rush;
        private float _swell, _run, _owed, _broke = -10f, _strength;
        private Vector3 _breakAt;
        private float? _breakWater;
        private bool _struck = true;
        private readonly float[] _aim = new float[Spears];
        private readonly List<int> _solid = new(16000);
        private WaterBody _body;

        /// <summary>Water left where she passed, on the ground or on the lake; it dries and closes behind her.</summary>
        private struct Print
        {
            public Vector3 At, Side;
            public float Born, Along;
            public bool Afloat, Starts;
        }

        private const float PrintLife = 4.5f, PrintStep = 0.35f;
        private const int Across = 7;
        private readonly List<Print> _prints = new(140);
        private float _spindrift;

        /// <summary>How much of the wave stands, 0 to 1, and whether it is breaking: for the captures.</summary>
        internal float Swell => _swell;
        internal float Watery => _body.Form;

        internal static WaveRunner Attach(PlayerMotor motor, PlayerCharacter hero, CharacterRig rig)
        {
            var wave = motor.gameObject.AddComponent<WaveRunner>();
            (wave._motor, wave._hero) = (motor, hero);
            motor.WaveKit = () => rig != null && rig.TryGetComponent<KayaRig>(out var body) && body.Hero != HeroModel.Kaya
                && Armor.Whole(ArmorCatalog.Jacaranda, hero.Head, hero.Body, hero.Legs, hero.Hands, hero.Feet);
            wave._body = new WaterBody(rig);
            motor.WaveBroke += wave.Break;
            return wave;
        }

        private void OnDestroy()
        {
            if (_motor != null) _motor.WaveBroke -= Break;
            _body?.Dispose();
            if (_view != null) Destroy(_view.gameObject);
            if (_drops != null) Destroy(_drops.gameObject);
            if (_mesh != null) Destroy(_mesh);
        }

        private void Break(float seconds)
        {
            _broke = Time.time;
            _breakAt = _motor.Feet;
            _breakWater = _motor.WaveWater;
            _strength = seconds;
            _struck = false;
            Prepare();
            // Spread evenly; the spear nearest to each creature in reach turns to it.
            for (var i = 0; i < Spears; i++) _aim[i] = (i + (i % 2 == 0 ? 0f : 0.12f)) * 360f / Spears + transform.eulerAngles.y;
            foreach (var enemy in EnemyBrain.Active)
            {
                var to = enemy.transform.position - _breakAt;
                if (new Vector2(to.x, to.z).sqrMagnitude > 3.6f * 3.6f) continue;
                var turn = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                var best = 0;
                for (var i = 2; i < Spears; i += 2)
                    if (Mathf.Abs(Mathf.DeltaAngle(_aim[i], turn)) < Mathf.Abs(Mathf.DeltaAngle(_aim[best], turn))) best = i;
                _aim[best] = turn;
            }

            for (var i = 0; i < 60; i++)
            {
                var way = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
                Drop(_breakAt + way * Random.Range(0.2f, 0.6f) + Vector3.up * 0.2f, way * Random.Range(0.5f, 2f) + Vector3.up * Random.Range(2f, 5f), Random.Range(0.015f, 0.045f));
            }

            _voice.pitch = Random.Range(0.94f, 1.06f);
            _voice.PlayOneShot(Splash());
        }

        /// <summary>The points of the spears arrive: now it hurts.</summary>
        private void Hit()
        {
            _struck = true;
            ImpactResolver.Resolve(new ElementalImpact
            {
                Element = Element.None, Position = _breakAt + Vector3.up * 0.6f, Radius = WaveRun.Radius, Damage = WaveRun.Damage(_strength),
                Force = WaveRun.Force, Owner = gameObject, OwnLook = true
            });
            GameFeel.AddTrauma(0.12f);
            for (var i = 0; i < Spears; i++)
            {
                var way = Quaternion.Euler(0f, _aim[i], 0f) * Vector3.forward;
                for (var n = 0; n < 6; n++)
                    Drop(_breakAt + way * (Reach(i) * Random.Range(0.7f, 1f)) + Vector3.up * Random.Range(0.5f, 1f), way * Random.Range(0.5f, 3f) + Random.insideUnitSphere + Vector3.up * Random.Range(0.3f, 1.8f), Random.Range(0.012f, 0.04f));
            }
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f || _motor == null) return;
            var standing = _motor.Waving;
            if (!_struck && Time.time - _broke >= Strike) Hit();
            _body.Tick(standing, dt, _motor.WaveWater ?? _motor.Feet.y, _motor.Feet);
            _swell = Mathf.MoveTowards(_swell, standing ? 1f : 0f, dt / (standing ? 0.3f : 0.4f));
            var breaking = Time.time - _broke < BreakTime;
            Leave(standing);
            if (_swell <= 0f && !breaking && _prints.Count == 0)
            {
                if (_view != null && _view.enabled)
                {
                    _view.enabled = false;
                    _rush.Stop();
                }

                _path.Clear();
                return;
            }

            Prepare();
            if (_swell > 0f) Follow();
            else _path.Clear();
            _points.Clear();
            _normals.Clear();
            _flow.Clear();
            _faces.Clear();
            _solid.Clear();
            if (_swell > 0f && _path.Count > 1)
            {
                Crest();
                Run(dt);
            }

            if (breaking) Lances(Time.time - _broke);
            Wet();
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetNormals(_normals);
            _mesh.SetUVs(0, _flow);
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(_solid, 0, false);
            _mesh.SetTriangles(_faces, 1, false);
            _mesh.bounds = new Bounds(_motor.Feet, Vector3.one * 100f);
            _view.enabled = true;
            if (_swell > 0f && !_rush.isPlaying) _rush.Play();
            else if (_swell <= 0f && _rush.isPlaying) _rush.Stop();
            _rush.volume = 0.32f * _swell;
        }

        /// <summary>The newest point is first. The wave lies where she has been, so it bends with her.</summary>
        private void Follow()
        {
            var feet = _motor.Feet;
            if (_path.Count > 0 && (feet - _path[0]).sqrMagnitude > 9f) _path.Clear();
            if (_path.Count == 0)
            {
                _path.Add(feet);
                _path.Add(feet - transform.forward * 0.05f);
                return;
            }

            _path[0] = feet;
            var step = (feet - _path[1]).magnitude;
            if (step < 0.12f) return;
            _run += step;
            _path.Insert(1, feet);
            if (_path.Count > 90) _path.RemoveAt(_path.Count - 1);
        }

        /// <summary>
        /// A point of the wave laid on the ground or on the water. Far from the height she runs at (a bridge, a ledge) it stays at hers.
        /// </summary>
        private static Vector3 Lay(Vector3 p, float? water)
        {
            if (water.HasValue) p.y = Mathf.Max(p.y, water.Value);
            var world = Gameplay.RegionWorld.At(p);
            if (world == null) return p;
            var ground = world.GroundY(p);
            if (water.HasValue) ground = Mathf.Max(ground, water.Value);
            if (Mathf.Abs(ground - p.y) < 1.3f) p.y = ground;
            return p;
        }

        private void Leave(bool standing)
        {
            while (_prints.Count > 0 && Time.time - _prints[0].Born > PrintLife) _prints.RemoveAt(0);
            if (!standing || !_motor.IsGrounded && !_motor.WaveWater.HasValue) return;
            var feet = _motor.Feet;
            // Rising from a swim her feet are still under: the wake lies on the surface.
            if (_motor.WaveWater.HasValue) feet.y = _motor.WaveWater.Value;
            var starts = _prints.Count == 0;
            var along = 0f;
            if (!starts)
            {
                var last = _prints[^1];
                var gone = (feet - last.At).magnitude;
                if (gone < PrintStep) return;
                starts = gone > 1.6f;
                along = last.Along + gone;
            }

            _prints.Add(new Print { At = feet, Side = transform.right, Born = Time.time, Along = along, Afloat = _motor.WaveWater.HasValue, Starts = starts });
        }

        /// <summary>The track: on land a film that shines and dries in patches, on water a wake whose arms open and whose lace dissolves.</summary>
        private void Wet()
        {
            var first = _points.Count;
            for (var i = 0; i < _prints.Count; i++)
            {
                var print = _prints[i];
                var age = Time.time - print.Born;
                var wide = print.Afloat ? 0.75f + 0.42f * Mathf.Sqrt(age) : 0.95f + 0.12f * Mathf.Min(1f, age * 3f);
                var water = print.Afloat ? (float?)(print.At.y) : null;
                var fade = 1f - age / PrintLife;
                if (print.Starts || i + 1 < _prints.Count && _prints[i + 1].Starts) fade = 0f;
                for (var j = 0; j < Across; j++)
                {
                    var w = j / (Across - 1f) * 2f - 1f;
                    _points.Add(Lay(print.At + print.Side * (w * wide), water) + Vector3.up * (print.Afloat ? 0.012f : 0.03f));
                    _normals.Add(Vector3.up);
                    _flow.Add(new Vector4(print.Along, w, fade, print.Afloat ? 7f : 6f));
                }

                if (i == 0 || print.Starts) continue;
                for (var j = 0; j < Across - 1; j++)
                {
                    int b = first + i * Across + j, a = b - Across;
                    _faces.Add(a);
                    _faces.Add(a + 1);
                    _faces.Add(b);
                    _faces.Add(b);
                    _faces.Add(a + 1);
                    _faces.Add(b + 1);
                }
            }
        }

        /// <summary>The section of the crest, ahead and up, from the foot of its face over the lip and down the back.</summary>
        private static readonly Vector2[] Section =
        {
            new(0.62f, 0f), new(0.40f, 0.16f), new(0.24f, 0.44f), new(0.26f, 0.78f), new(0.50f, 1.02f), new(0.84f, 0.98f), new(0.66f, 1.16f),
            new(0.22f, 1.20f), new(-0.35f, 1.02f), new(-1.0f, 0.70f), new(-1.8f, 0.38f), new(-2.7f, 0.14f), new(-3.5f, 0f)
        };

        private static Vector2 Curve(float q)
        {
            var f = Mathf.Clamp01(q) * (Section.Length - 1);
            var i = Mathf.Min((int)f, Section.Length - 2);
            var t = f - i;
            Vector2 a = Section[Mathf.Max(0, i - 1)], b = Section[i], c = Section[i + 1], d = Section[Mathf.Min(Section.Length - 1, i + 2)];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }

        /// <summary>Her body as water: one breaking crest, highest in the middle, its shoulders swept back.</summary>
        private void Crest()
        {
            _spindrift = _motor.Waving ? Mathf.Min(6f, _spindrift + Time.deltaTime * 85f) : 0f;
            var clock = Time.time;
            var water = _motor.WaveWater;
            var first = _points.Count;
            for (var i = 0; i < Wide; i++)
            {
                var w = i / (Wide - 1f) * 2f - 1f;
                var shoulder = Mathf.Pow(Mathf.Max(0f, 1f - w * w), 0.55f);
                // It gathers and spills over and over, and its crowns wander from side to side: never the same wave twice.
                var surge = 1f + 0.10f * Mathf.Sin(clock * 4.3f) + 0.05f * Mathf.Sin(clock * 7.9f + 1f);
                var tall = _swell * surge * (0.08f + 1.12f * shoulder) * (1f + 0.13f * Mathf.Sin(w * 4f + clock * 5f) + 0.08f * Mathf.Sin(w * 9f - clock * 8f));
                var curl = 0.75f + 0.25f * Mathf.Sin(w * 8f + clock * 5f);
                for (var j = 0; j < Over; j++)
                {
                    var q = j / (Over - 1f);
                    var p = Curve(q);
                    var front = p.x > 0f;
                    var ahead = (front ? p.x * Mathf.Lerp(1f, curl, p.y) * (0.35f + 0.65f * shoulder) : p.x * (0.55f + 0.45f * shoulder)) - 0.95f * w * w;
                    // The lip breaks into fingers that reach and droop.
                    var lip = Mathf.Clamp01(1f - Mathf.Abs(q - 0.44f) / 0.10f);
                    var finger = Mathf.Sin(w * 23f + clock * 4f) * 0.6f + Mathf.Sin(w * 41f - clock * 7f) * 0.4f;
                    ahead += lip * finger * 0.15f * shoulder;
                    p.y -= lip * (0.04f + 0.09f * finger) * shoulder;
                    var middle = At(-ahead, out var way);
                    var right = Vector3.Cross(Vector3.up, way);
                    // It narrows toward the tail.
                    var half = 0.98f * (front ? 1f : Mathf.Lerp(1f, 0.55f, -p.x / 3.5f));
                    // Swells run down the back and out at the tail.
                    var heave = front ? 0f : 0.075f * Mathf.Sin(p.x * 5.2f + clock * 11f + w * 2f) * shoulder * Mathf.Clamp01(-p.x * 2f) * Mathf.Clamp01((3.5f + p.x) * 0.8f);
                    var at = Lay(middle + right * (w * half), water) + Vector3.up * Mathf.Max(0f, p.y * tall + heave * _swell);
                    if (lip > 0.75f && _spindrift >= 1f && Random.value < 0.06f)
                    {
                        _spindrift--;
                        Drop(at, way * Random.Range(-1f, 1.5f) + right * (w * 1.4f) + Vector3.up * Random.Range(0.4f, 2.2f) + _motor.Velocity * Random.Range(0.45f, 0.85f), Random.Range(0.010f, 0.034f));
                    }

                    var before = Curve(q - 0.02f);
                    var after = Curve(q + 0.02f);
                    var slope = after - before;
                    _points.Add(at);
                    _normals.Add((way * slope.y - Vector3.up * slope.x + right * (w * 0.5f)).normalized);
                    _flow.Add(new Vector4(w * 1.05f, q, _swell * Mathf.SmoothStep(0f, 1f, (1f - Mathf.Abs(w)) * 5f) * Mathf.SmoothStep(0f, 1f, (1f - q) * 5f), 4f));
                }
            }

            Weave(_solid, first, Wide, Over);
        }

        private static float Reach(int i) => i % 2 == 0 ? WaveRun.Radius : 2.2f;

        /// <summary>Spears of water: the point runs out to the end of the blow, the shaft follows it and falls to drops.</summary>
        private void Lances(float t)
        {
            for (var i = 0; i < Spears; i++)
            {
                var reach = Reach(i);
                var late = i % 2 == 0 ? 0f : 0.05f;
                var going = Mathf.Clamp01((t - 0.02f - late) / 0.15f);
                if (going <= 0f) continue;
                var tip = Mathf.Lerp(0.3f, reach, 1f - (1f - going) * (1f - going));
                var tail = Mathf.Lerp(0.15f, reach * 0.93f, Mathf.SmoothStep(0f, 1f, (t - 0.24f - late) / 0.42f));
                var fade = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.42f - late) / 0.34f);
                if (fade <= 0f) continue;
                var way = Quaternion.Euler(0f, _aim[i], 0f) * Vector3.forward;
                var side = Vector3.Cross(Vector3.up, way);
                var rise = i % 2 == 0 ? 0f : 0.34f;
                var foot = Lay(_breakAt + way * reach, _breakWater).y;
                var first = _points.Count;
                for (var a = 0; a < SpearLong; a++)
                {
                    var k = a / (SpearLong - 1f);
                    var r = Mathf.Lerp(tail, tip, k);
                    var share = r / reach;
                    var centre = _breakAt + way * r;
                    centre.y = Mathf.Lerp(_breakAt.y, foot, share) + 0.72f + rise * share;
                    centre += side * (0.012f * Mathf.Sin(r * 7f + i * 1.7f - t * 14f));
                    // Drawn thin behind, a broad blade past the middle, then the point.
                    var thick = (0.022f + 0.078f * Mathf.Pow(k, 1.6f)) * Mathf.Clamp01((1f - k) / 0.30f) * (i % 2 == 0 ? 1f : 0.75f);
                    for (var b = 0; b <= SpearRound; b++)
                    {
                        var round = b * Mathf.PI * 2f / SpearRound + r * 1.6f;
                        var outward = side * Mathf.Cos(round) + Vector3.up * Mathf.Sin(round);
                        _points.Add(centre + outward * thick);
                        _normals.Add((outward + way * 0.35f).normalized);
                        _flow.Add(new Vector4(b / (float)SpearRound + i * 0.37f, k, fade, 5f));
                    }
                }

                Weave(_solid, first, SpearLong, SpearRound + 1);
            }

            // Foam where she stands.
            var spread = 1.35f * (1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.45f), 2f));
            var gone = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.5f);
            var disc = _points.Count;
            for (var i = 0; i <= Round; i++)
            {
                var a = i * Mathf.PI * 2f / Round;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (var j = 0; j < 5; j++)
                {
                    var w = j / 4f;
                    _points.Add(Lay(_breakAt + way * (Mathf.Lerp(0.05f, 1f, w) * spread), _breakWater) + Vector3.up * 0.05f);
                    _normals.Add(Vector3.up);
                    _flow.Add(new Vector4(i * 8f / Round, w, gone * 0.9f, 3f));
                }
            }

            Weave(_faces, disc, Round + 1, 5);
        }

        private Vector3 At(float behind, out Vector3 way)
        {
            way = transform.forward;
            if (behind <= 0f) return _path[0] - way * behind;
            for (var i = 0; i + 1 < _path.Count; i++)
            {
                var piece = _path[i] - _path[i + 1];
                var far = piece.magnitude;
                if (far < 1e-4f) continue;
                way = new Vector3(piece.x, 0f, piece.z).normalized;
                if (behind <= far) return _path[i] - piece * (behind / far);
                behind -= far;
            }

            // She has not run that far yet: the wave gathers at its end.
            return _path[^1];
        }

        private void Run(float dt)
        {
            var clock = Time.time;
            var water = _motor.WaveWater;
            for (var side = -1; side <= 1; side += 2)
            {
                var first = _points.Count;
                for (var i = 0; i < Long; i++)
                {
                    var u = i / (Long - 1f);
                    var behind = Mathf.Lerp(-Nose, Tail, u);
                    var middle = At(behind, out var way);
                    var right = Vector3.Cross(Vector3.up, way) * side;
                    var wide = 0.42f + 1.15f * Mathf.Pow(u, 0.8f);
                    var tall = _swell * (0.62f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.62f)) + 0.05f) * (1f + 0.13f * Mathf.Sin(u * 11f + clock * 9f + side) + 0.07f * Mathf.Sin(u * 23f + clock * 14f));
                    var foot = Lay(middle + right * wide, water);
                    for (var j = 0; j < High; j++)
                    {
                        var v = j / (High - 1f);
                        // A hollow face that leans out and throws its lip over.
                        var lean = 0.10f * v + 0.42f * v * v * v;
                        _points.Add(foot + right * (lean * tall) + Vector3.up * (tall * (v - 0.22f * v * v * v)));
                        _normals.Add((right * 0.8f + Vector3.up * (0.35f + 0.5f * v)).normalized);
                        _flow.Add(new Vector4(_run - behind, v, _swell * Mathf.SmoothStep(0f, 1f, u * 7f) * Mathf.SmoothStep(0f, 1f, (1f - u) * 3.2f), 0f));
                    }
                }

                Weave(_faces, first, Long, High);
            }

            // The white water she leaves between the two sheets.
            var flat = _points.Count;
            for (var i = 0; i < Long; i++)
            {
                var u = i / (Long - 1f);
                var middle = At(Mathf.Lerp(-Nose * 0.6f, Tail + 0.9f, u), out var way);
                var right = Vector3.Cross(Vector3.up, way);
                for (var j = 0; j < 5; j++)
                {
                    var w = j / 2f - 1f;
                    _points.Add(Lay(middle + right * (w * (0.42f + 1.15f * Mathf.Pow(u, 0.8f))), water) + Vector3.up * (0.035f + 0.05f * _swell * (1f - w * w)));
                    _normals.Add(Vector3.up);
                    _flow.Add(new Vector4(_run - Mathf.Lerp(-Nose * 0.6f, Tail + 0.9f, u), w, _swell * Mathf.SmoothStep(0f, 1f, u * 6f) * (1f - u), 1f));
                }
            }

            Weave(_faces, flat, Long, 5);

            if (!_motor.Waving) return;
            for (_owed += dt * 70f; _owed >= 1f; _owed--)
            {
                var side = Random.value < 0.5f ? -1f : 1f;
                var behind = Random.Range(-0.2f, 1.9f);
                var middle = At(behind, out var way);
                var right = Vector3.Cross(Vector3.up, way) * side;
                var u = Mathf.InverseLerp(-Nose, Tail, behind);
                Drop(middle + right * (0.5f + 1.1f * Mathf.Pow(u, 0.8f)) + Vector3.up * Random.Range(0.3f, 1.15f),
                    right * Random.Range(0.6f, 2f) + Vector3.up * Random.Range(0.8f, 2.3f) + _motor.Velocity * 0.35f, Random.Range(0.012f, 0.035f));
            }
        }

        private static void Weave(List<int> faces, int first, int along, int across)
        {
            for (var i = 0; i < along - 1; i++)
            for (var j = 0; j < across - 1; j++)
            {
                int a = first + i * across + j, b = a + across;
                faces.Add(a);
                faces.Add(a + 1);
                faces.Add(b);
                faces.Add(b);
                faces.Add(a + 1);
                faces.Add(b + 1);
            }
        }

        private void Drop(Vector3 at, Vector3 speed, float size) =>
            _drops.Emit(new ParticleSystem.EmitParams { position = at, velocity = speed, startSize = size, startLifetime = Random.Range(0.35f, 0.8f), startColor = new Color(0.86f, 0.96f, 1f, 0.9f) }, 1);

        private void Prepare()
        {
            if (_view != null) return;
            _mesh = new Mesh { name = "Onda" };
            _mesh.MarkDynamic();
            var go = new GameObject("Onda");
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _view = go.AddComponent<MeshRenderer>();
            _view.shadowCastingMode = ShadowCastingMode.Off;
            _view.receiveShadows = false;
            var material = new Material(Shader.Find("Zeldexile/WaveRun")) { name = "Onda" };
            material.SetTexture("_WaterTex", Waterfalls.Texture);
            // The crest and the spears hide what is behind them, themselves included; the thin sheets do not.
            var solid = new Material(material) { name = "Onda cheia", renderQueue = material.renderQueue - 1 };
            solid.SetFloat("_ZWrite", 1f);
            _view.sharedMaterials = new[] { solid, material };

            _drops = new GameObject("Gotas da onda").AddComponent<ParticleSystem>();
            _drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _drops.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 600;
            var emission = _drops.emission;
            emission.enabled = false;
            var look = _drops.GetComponent<ParticleSystemRenderer>();
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            look.renderMode = ParticleSystemRenderMode.Stretch;
            look.velocityScale = 0.03f;
            look.lengthScale = 1.3f;

            _voice = Source(0.8f, false);
            _rush = Source(0f, true);
            _rush.clip = Rush();
        }

        private AudioSource Source(float volume, bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 3f;
            source.maxDistance = 40f;
            source.volume = volume;
            source.loop = loop;
            return source;
        }

        private const int Rate = 32000;
        private static AudioClip _splash, _stream;

        /// <summary>A heavy sheet of water that lands and runs off.</summary>
        private static AudioClip Splash() => _splash != null ? _splash : _splash = Water("Estouro da onda", 1.1f, t => Mathf.Min(1f, t * 40f) * Mathf.Exp(-t * 4.6f), t => Mathf.Lerp(0.34f, 0.05f, Mathf.Sqrt(t)));

        /// <summary>The run of the wave, a loop: its ends are the same water.</summary>
        private static AudioClip Rush() => _stream != null ? _stream : _stream = Water("Corrida da onda", 2f, t => 0.72f + 0.28f * Mathf.Sin(t * Mathf.PI * 8f), t => 0.13f + 0.05f * Mathf.Sin(t * Mathf.PI * 6f));

        private static AudioClip Water(string name, float seconds, System.Func<float, float> loud, System.Func<float, float> open)
        {
            var data = new float[(int)(Rate * seconds)];
            uint noise = 7919u;
            float low = 0f, body = 0f, peak = 1e-4f;
            for (var lap = 0; lap < 2; lap++)
            {
                noise = 7919u;
                for (var i = 0; i < data.Length; i++)
                {
                    var t = i / (float)data.Length;
                    noise = unchecked(noise * 1664525u + 1013904223u);
                    var hiss = (noise >> 8) / 8388608f - 1f;
                    low += (hiss - low) * open(t);
                    body += (low - body) * 0.03f;
                    data[i] = (low * 0.8f + body * 2.2f) * loud(t);
                    if (lap == 1) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
                }
            }

            for (var i = 0; i < data.Length; i++) data[i] *= 0.8f / peak;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
