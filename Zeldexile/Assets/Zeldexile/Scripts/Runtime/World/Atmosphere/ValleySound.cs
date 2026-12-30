using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Region;
using Zeldexile.World.Terrain;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>
    /// Fair-weather ambience. The air moves with the vegetation, and the local
    /// layers follow the ground near the hero, independent of camera zoom.
    /// </summary>
    internal sealed class ValleySound : MonoBehaviour
    {
        internal Transform Target;

        private const int Rate = 22050;
        private const int Chunk = 8192;
        private enum Kind { Air, Leaves, Fire, Water, Surf, Insects }

        private sealed class Layer
        {
            internal readonly Kind Kind;
            internal readonly string Name;
            internal readonly int Parts, Channels;
            internal AudioClip Clip;
            internal AudioSource Source;
            internal float Gain;

            internal Layer(Kind kind, string name, int parts, int channels)
            {
                Kind = kind;
                Name = name;
                Parts = parts;
                Channels = channels;
            }

            internal void Mix(float desired, float pitch, float ease)
            {
                if (Source == null) return;
                Gain = Mathf.Lerp(Gain, desired, ease);
                if (Gain < 0.00012f)
                {
                    Gain = 0f;
                    Source.volume = 0f;
                    if (Source.isPlaying) Source.Stop();
                    return;
                }
                Source.volume = Gain;
                Source.pitch = pitch;
                if (!Source.isPlaying) Source.Play();
            }

            internal void Release()
            {
                if (Source != null) Destroy(Source.gameObject);
                if (Clip != null) Destroy(Clip);
                Source = null;
                Clip = null;
                Gain = 0f;
            }
        }

        private readonly Layer _air = new(Kind.Air, "Brisa nas colinas", 27, 2);
        private readonly Layer _leaves = new(Kind.Leaves, "Folhas ao vento", 23, 2);
        private readonly Layer _fire = new(Kind.Fire, "Lenha em brasa", 19, 1);
        private readonly Layer _water = new(Kind.Water, "Água nas pedras", 17, 1);
        // Only a region with a sea, and its woods, ever bake these two.
        private readonly Layer _surf = new(Kind.Surf, "Arrebentação", 37, 2);
        private readonly Layer _insects = new(Kind.Insects, "Grilos da mata", 21, 2);
        private readonly AudioClip[] _songs = new AudioClip[4];
        private AudioSource _bird;
        private PlayerClimate _climate;
        private PlayerMotor _motor;
        private Transform _bound, _ear;
        private float _trees, _green, _shore, _brook, _falls, _shelter, _sea, _seaSide, _jungle;
        private float _probe, _nextCall = 4.7f, _songLevel, _motion;
        private int _lastSong = -1;
        private uint _seed = 874913u;

        private void LateUpdate()
        {
            if (Target == null)
            {
                if (_air.Clip != null) Release();
                return;
            }
            if (Target != _bound)
            {
                _bound = Target;
                Target.TryGetComponent(out _climate);
                Target.TryGetComponent(out _motor);
                _probe = 0f;
            }
            var sky = AtmosphereController.Current;
            if (sky == null) return;
            var dt = Time.deltaTime;
            // The sea is heard through the rain, only less.
            float storm = Mathf.Clamp01(sky.RainIntensity);
            float dry = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.015f, 0.64f, sky.RainIntensity));
            if (dry == 0f && _sea == 0f && _air.Gain + _leaves.Gain + _fire.Gain + _water.Gain + _surf.Gain + _insects.Gain == 0f &&
                (_bird == null || !_bird.isPlaying)) return;

            Vector3 p = Target.position;
            _probe -= dt;
            if (_probe <= 0f)
            {
                _probe = 0.12f;
                ReadGround(p);
                _shelter = Mathf.Max(CampfireLook.Shelter(p + Vector3.up * 1.40f, Vector2.zero), Indoors.Cover(p + Vector3.up));
                if (_ear == null && Camera.main != null) _ear = Camera.main.transform;
            }
            Vector3? hearth = _climate != null ? _climate.Hearth : null;
            // Keep the crackle audible at the bedroll, 4.3 m from the fire.
            // Both envelopes reach zero at the edge of the heat query.
            float distance = hearth.HasValue ? Vector3.Distance(p, hearth.Value) : 5f;
            float heat = 0.45f * Near(distance, 1.3f, 5f) + 0.55f * Near(distance, 3.5f, 5f);
            float bank = Mathf.Max(_shore, _brook);
            if (dry > 0.01f || _sea > 0f) Prepare(heat, bank);

            var breeze = WindField.At(p);
            float gust = Mathf.Clamp01(breeze.z * (0.62f + 0.70f * breeze.w));
            float speed = _motor != null && _motor.IsGrounded ? _motor.Velocity.magnitude : 0f;
            _motion = Mathf.Lerp(_motion, Mathf.Clamp01(speed / 4.8f), 1f - Mathf.Exp(-6f * dt));
            float outside = dry * (1f - 0.49f * _shelter);
            if (_motor != null && _motor.Current == PlayerMotor.State.Gliding) outside *= 0.31f;

            // Leave room for the boot transients, while passing through tall
            // grass adds the finer brushing frequencies to the canopy wash.
            float ease = 1f - Mathf.Exp(-4.8f * dt);
            float lift = 0.42f + gust + 0.12f * Mathf.Sin(0.81f * Time.time);
            _air.Mix(outside * (0.018f + 0.022f * gust) * (1f - _motion * 0.31f),
                0.81f + 0.34f * gust, ease);
            _leaves.Mix(outside * (_trees * 0.034f * lift + _green * (0.006f + _motion * 0.011f)),
                0.77f + 0.33f * gust + 0.082f * _motion, ease);
            if (_ear != null && _air.Source != null)
            {
                var right = _ear.right;
                _air.Source.panStereo = -0.24f * (breeze.x * right.x + breeze.y * right.z);
            }

            if (hearth.HasValue && _fire.Source != null)
                _fire.Source.transform.position = hearth.Value + Vector3.up * 0.38f;
            _fire.Mix(dry * heat * 0.097f * (1f - 0.24f * _motion),
                0.94f + 0.057f * gust + 0.036f * Mathf.Sin(Time.time * 0.73f), ease);

            float lap = 0.78f + 0.22f * Mathf.Sin(Time.time * 1.64f + Mathf.Sin(Time.time * 0.43f));
            float flow = Mathf.Max(_shore * lap * 0.032f, _brook * (0.056f + 0.023f * _falls));
            if (_motor != null && _motor.Current == PlayerMotor.State.Swimming) flow *= 0.66f;
            _water.Mix(dry * flow * (1f - 0.18f * _motion), 0.71f + 0.35f * _brook + 0.07f * gust, ease);

            // The breakers come in one after another, never two alike: a rush that gathers, falls and draws back over the sand.
            float set = 2f * Mathf.PI * Time.time / SeaWaves.Period + 0.6f * Mathf.Sin(Time.time * 0.071f);
            float rush = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(set + 0.55f * Mathf.Sin(set)), 1.7f);
            float second = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(set * 0.613f + 2.1f), 2f);
            // Close by each wave is heard; from the woods only the breath of all of them together.
            float swell = Mathf.Lerp(0.62f, 0.30f + 0.62f * rush + 0.22f * second, _sea);
            float muffled = _motor != null && _motor.Diving ? 0.18f : 1f;
            _surf.Mix(_sea * swell * 0.098f * (1f + 0.45f * storm) * (1f - 0.55f * _shelter) * (1f - 0.14f * _motion) * muffled,
                0.86f + 0.10f * rush * _sea, ease);
            if (_ear != null && _surf.Source != null)
                _surf.Source.panStereo = 0.38f * Mathf.Clamp(_seaSide, -1f, 1f) * (1f - 0.6f * _sea);

            // Crickets under the trees, a thread by day and a little more at nightfall.
            float late = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, 0.22f, sky.SunHeight));
            _insects.Mix(outside * _jungle * (0.0055f + 0.0105f * late) * (0.8f + 0.2f * Mathf.Sin(Time.time * 0.23f)) * (1f - 0.35f * _motion), 0.98f, ease * 0.4f);
            Sing(p, sky.SunHeight, outside, dt);
        }

        private static float Near(float distance, float close, float far) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(far, close, distance));

        private void ReadGround(Vector3 p)
        {
            var region = RegionWorld.At(p);
            _trees = _green = _shore = _brook = _falls = _sea = _jungle = 0f;
            if (region == null)
            {
                // The trial island has a basin and a small island in its middle.
                Rect lake = IslandShape.Lake;
                float dx = p.x - Mathf.Clamp(p.x, lake.xMin, lake.xMax);
                float dz = p.z - Mathf.Clamp(p.z, lake.yMin, lake.yMax);
                _shore = Near(Mathf.Sqrt(dx * dx + dz * dz), 1f, 9f)
                    * Near(Mathf.Abs(p.y - IslandShape.WaterSurface), 1.1f, 7f);
                if (IslandShape.IsGrassy(p.x, p.z))
                {
                    _green = Near(p.y - IslandShape.Height(p.x, p.z), 0.4f, 3.5f);
                    _trees = _green * 0.32f;
                }
                return;
            }

            var q = p - region.Origin;
            var field = region.Field;
            if (field == null || !field.Contains(q.x, q.z)) return;
            ref var ground = ref field.Nearest(q.x, q.z);
            float altitude = Mathf.Max(0f, q.y - ground.H);
            float woods = Mathf.Max(ground.Forest, ground.SparseForest * 0.72f);
            woods = Mathf.Max(woods, Mathf.Max(ground.OrangeOrchard, ground.PearOrchard));
            woods = Mathf.Max(woods, ground.WoodedShore * 0.76f);
            _trees = woods * (1f - ground.Clearing) * Near(altitude, 6f, 18f);
            if (ground.Water == WaterKind.None)
                _green = (1f - Mathf.Max(ground.Path, Mathf.Max(ground.Rock, ground.Beach))) * Near(altitude, 0.4f, 3f);
            _shore = Near(ground.LakeDistance, 0f, 12f) * Near(Mathf.Abs(q.y), 1.5f, 9f)
                * Mathf.Lerp(0.48f, 1f, Near(Mathf.Abs(ground.LakeDistance), 1f, 13f));
            var basin = region.Data.lake;
            if (basin != null && basin.sea)
            {
                // Breakers, not ripples on pebbles. They sound where they break, a few metres out.
                _shore = 0f;
                float away = Mathf.Abs(ground.LakeDistance + 8f);
                float near = Near(away, 0f, 125f);
                _sea = near * near * Near(altitude, 25f, 110f) * Mathf.Lerp(1f, 0.72f, woods);
                if (_sea > 0f && _ear != null)
                {
                    const float span = 20f;
                    float Offing(float u, float v) => field.Nearest(Mathf.Clamp(u, 0f, region.Data.sizeU), Mathf.Clamp(v, 0f, region.Data.sizeV)).LakeDistance;
                    var outward = new Vector3(Offing(q.x - span, q.z) - Offing(q.x + span, q.z), 0f, Offing(q.x, q.z - span) - Offing(q.x, q.z + span)).normalized;
                    _seaSide = Mathf.Lerp(_seaSide, Vector3.Dot(outward, _ear.right), 0.25f);
                }
                _jungle = Mathf.Max(ground.Jungle, ground.Forest * 0.8f) * Near(altitude, 6f, 18f);
            }
            float height = ground.Water == WaterKind.Stream ? q.y - ground.WaterSurface : altitude;
            _brook = Near(ground.StreamDistance, 0f, 9f) * Near(height, 2.5f, 11f);
            _falls = ground.Falls;
        }

        private AudioSource Source(string label, float spatial, float reach)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            source.spatialBlend = spatial;
            source.minDistance = reach;
            source.maxDistance = reach * 3f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.priority = 172;
            return source;
        }

        // Each loop uses an exact number of interleaved blocks. Fill only two
        // per frame. No large temporary recording or loading-time synthesis.
        private readonly float[] _block = new float[Chunk];
        private readonly float[] _prefix = new float[2048];
        private Layer _baking;
        private int _part;
        private Filter _left, _right;

        private void Prepare(float heat, float bank)
        {
            if (_baking == null)
            {
                _baking = _air.Clip == null ? _air
                    : heat > 0f && _fire.Clip == null ? _fire
                    : bank > 0f && _water.Clip == null ? _water
                    : _sea > 0f && _surf.Clip == null ? _surf
                    : _leaves.Clip == null ? _leaves
                    : _jungle > 0f && _insects.Clip == null ? _insects : null;
                if (_baking == null) return;
                int parts = _baking.Parts;
                _baking.Clip = AudioClip.Create(_baking.Name, Chunk * parts / _baking.Channels,
                    _baking.Channels, Rate, false);
                _left = new Filter { Seed = (uint)(parts * 7127) };
                _right = new Filter { Seed = (uint)(parts * 1471) };
                _part = 0;
                Render(_prefix);
            }

            int channels = _baking.Channels;
            for (int n = 0; n < 2; n++)
            {
                Render(_block);
                if (_part + 1 == _baking.Parts)
                {
                    // Equal-power overlap with the noise preceding the first
                    // frame. Both channels use the same envelope at the join.
                    for (int j = 0; j < _prefix.Length; j += channels)
                    {
                        float t = j / (float)(_prefix.Length - channels);
                        float fadeIn = Mathf.Sqrt(t), fadeOut = Mathf.Sqrt(1f - t);
                        int tail = Chunk - _prefix.Length + j;
                        for (int c = 0; c < channels; c++)
                            _block[tail + c] = _block[tail + c] * fadeOut + _prefix[j + c] * fadeIn;
                    }
                }
                _baking.Clip.SetData(_block, _part * Chunk / channels);
                if (++_part < _baking.Parts) continue;
                var source = Source(_baking.Name, _baking == _fire ? 0.58f : 0f, 8f);
                source.loop = true;
                source.clip = _baking.Clip;
                _baking.Source = source;
                _baking = null;
                break;
            }
        }

        private void Render(float[] samples)
        {
            var kind = _baking.Kind;
            if (_baking.Channels == 1)
            {
                for (int i = 0; i < samples.Length; i++) samples[i] = _left.Sample(kind);
                return;
            }
            for (int i = 0; i < samples.Length; i += 2)
            {
                float a = _left.Sample(kind), b = _right.Sample(kind);
                samples[i] = 0.83f * a + 0.17f * b;
                samples[i + 1] = 0.83f * b + 0.17f * a;
            }
        }

        // Independent noise generators keep the ecology, loot and combat
        // random streams unchanged when the mix or frame rate changes.
        private static float Noise(ref uint state)
        {
            state = unchecked(state * 1664525u + 1013904223u);
            return unchecked((int)state) * (1f / 2147483648f);
        }

        private struct Filter
        {
            internal uint Seed;
            private float _high, _mid, _low, _base, _drift;
            private float _hit, _decay, _pulse, _velocity, _resonance;
            private int _rest;

            internal float Sample(Kind kind)
            {
                float n = Noise(ref Seed);
                _drift += (n - _drift) * 0.00038f;
                if (kind == Kind.Air)
                {
                    _high += (n - _high) * 0.139f;
                    _mid += (_high - _mid) * 0.059f;
                    _low += (_mid - _low) * 0.019f;
                    _base += (_low - _base) * 0.012f;
                    float air = (_mid - _low) * 1.35f + (_low - _base) * 0.9f + (_high - _mid) * 0.31f;
                    return air * (0.88f + _drift * 10f);
                }
                if (kind == Kind.Leaves)
                {
                    _high += (n - _high) * 0.52f;
                    _mid += (_high - _mid) * 0.28f;
                    _low += (_mid - _low) * 0.09f;
                    if (_rest-- <= 0)
                    {
                        _rest = 1450 + (int)(1290f * Noise(ref Seed));
                        _hit = 0.56f + 0.40f * Noise(ref Seed);
                    }
                    _pulse += (_hit - _pulse) * 0.007f;
                    _hit *= 0.9987f;
                    return ((_mid - _low) * 0.64f + (_high - _mid) * 0.43f) *
                        (0.51f + _pulse + _drift * 12f);
                }
                if (kind == Kind.Fire)
                {
                    // Duller bursts of combustion under short, bright wood snaps.
                    _high += (n - _high) * 0.27f;
                    _mid += (_high - _mid) * 0.064f;
                    _low += (_mid - _low) * 0.015f;
                    if (_rest-- <= 0)
                    {
                        float size = Mathf.Abs(Noise(ref Seed));
                        _rest = 96 + (int)(3600f * size * size);
                        _hit = 0.064f + 0.47f * size * size * size;
                        _decay = 0.982f + 0.014f * Noise(ref Seed);
                    }
                    _hit = _hit > 0.000001f ? _hit * _decay : 0f;
                    _pulse += (_hit - _pulse) * 0.029f;
                    return (_mid - _low) * (0.82f + 14f * _drift) + (_high - _mid) * (0.09f + _pulse)
                        + (n - _high) * _hit;
                }

                if (kind == Kind.Surf)
                {
                    // Broad low rumble of water falling, with a hiss of foam that comes and goes over it.
                    _high += (n - _high) * 0.34f;
                    _mid += (_high - _mid) * 0.115f;
                    _low += (_mid - _low) * 0.024f;
                    _base += (_low - _base) * 0.013f;
                    if (_rest-- <= 0)
                    {
                        _rest = 5200 + (int)(3900f * Noise(ref Seed));
                        _hit = 0.35f + 0.6f * Mathf.Abs(Noise(ref Seed));
                    }
                    _pulse += (_hit - _pulse) * 0.00042f;
                    return (_low - _base) * 2.6f + (_mid - _low) * (0.62f + 0.5f * _pulse) + (_high - _mid) * (0.10f + 0.34f * _pulse);
                }
                if (kind == Kind.Insects)
                {
                    // Trills of two or three voices: a thin tone that opens and closes quickly, with rests of its own.
                    if (_rest-- <= 0)
                    {
                        _hit = _hit > 0.5f ? 0f : 1f;
                        _rest = _hit > 0.5f ? 9000 + (int)(6000f * Noise(ref Seed)) : 7000 + (int)(5200f * Noise(ref Seed));
                        if (_hit > 0.5f) _decay = 4150f + 420f * Noise(ref Seed);
                    }
                    _pulse += (_hit - _pulse) * 0.0011f;
                    _velocity += _decay * (2f * Mathf.PI / Rate);
                    if (_velocity > 2f * Mathf.PI) _velocity -= 2f * Mathf.PI;
                    _resonance += 31f * (2f * Mathf.PI / Rate);
                    if (_resonance > 2f * Mathf.PI) _resonance -= 2f * Mathf.PI;
                    float wing = Mathf.Max(0f, Mathf.Sin(_resonance));
                    _high += (n - _high) * 0.30f;
                    return Mathf.Sin(_velocity) * wing * wing * _pulse * 0.42f + (n - _high) * 0.05f;
                }

                // Air bubbles ringing at a rising pitch over filtered turbulence.
                _high += (n - _high) * 0.42f;
                _mid += (_high - _mid) * 0.164f;
                _low += (_mid - _low) * 0.049f;
                if (_rest-- <= 0)
                {
                    _rest = 760 + (int)(687f * Noise(ref Seed));
                    _resonance = 0.037f + 0.027f * Noise(ref Seed);
                    _velocity += n * 0.029f;
                }
                _resonance += 0.000016f;
                _velocity = (_velocity - _pulse * _resonance) * 0.991f;
                _pulse += _velocity;
                return _pulse * 0.81f + ((_mid - _low) * 0.64f + (_high - _mid) * 0.12f) * (0.9f + _drift * 19f);
            }
        }

        private void Sing(Vector3 p, float sun, float outside, float dt)
        {
            float light = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.24f, sun));
            if (_bird != null && _bird.isPlaying)
            {
                _bird.volume = _songLevel * outside * light;
                if (_bird.volume < 0.0001f) _bird.Stop();
            }
            if (outside * light < 0.45f) return;
            _nextCall -= dt;
            if (_nextCall > 0f) return;
            if (_bird == null) _bird = Source("Cantos entre as ramas", 0.76f, 15f);

            // A different phrase and perch each time. The gaps lengthen over
            // open ground and in the middle of the day.
            int offset = 1 + Mathf.Min(2, (int)(Mathf.Abs(Noise(ref _seed)) * 3f));
            _lastSong = (_lastSong + offset) % _songs.Length;
            if (_songs[_lastSong] == null) _songs[_lastSong] = Song(_lastSong);
            float azimuth = Mathf.PI * Noise(ref _seed);
            var direction = new Vector3(Mathf.Cos(azimuth), 0f, Mathf.Sin(azimuth));
            _bird.transform.position = p + direction * (12f + 5f * Noise(ref _seed)) + Vector3.up * 5f;
            _bird.clip = _songs[_lastSong];
            _bird.pitch = 0.98f + 0.078f * Noise(ref _seed);
            _songLevel = (0.048f + 0.009f * Noise(ref _seed)) * (1f - 0.25f * _motion);
            _bird.volume = _songLevel * outside * light;
            _bird.Play();
            _nextCall = (13.8f + 5.9f * Noise(ref _seed)) * (1f - 0.27f * _trees) * (0.77f + 0.41f * sun);
        }

        private static AudioClip Song(int index)
        {
            uint seed = (uint)(41171 + index * 197);
            var data = new float[Rate];
            void Note(float at, float duration, float from, float to, float bend, float gain)
            {
                float phase = 0f;
                int first = (int)(Rate * at);
                int count = (int)(Rate * duration);
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)Rate, u = i / (float)count;
                    float air = Noise(ref seed);
                    float hz = from + (to - from) * u + 4f * u * (1f - u) * bend
                        + 39f * Mathf.Sin(102f * t) + 19f * air;
                    phase += hz * (2f * Mathf.PI / Rate);
                    if (phase > 2f * Mathf.PI) phase -= 2f * Mathf.PI;
                    float envelope = Mathf.Min(1f, t * 82f) * Mathf.Min(1f, (1f - u) * 2.1f);
                    float throat = Mathf.Sin(phase) + 0.097f * Mathf.Sin(phase * 2f + 0.4f) + 0.041f * air;
                    data[i + first] += throat * (gain * envelope * (0.86f + 0.14f * Mathf.Sin(74f * t)));
                }
            }

            switch (index)
            {
                case 0:
                    Note(0f, 0.14f, 2180, 3020, 470, 0.31f);
                    Note(0.19f, 0.089f, 3100, 2400, 206, 0.26f);
                    Note(0.38f, 0.17f, 2570, 1860, 485, 0.27f);
                    break;
                case 1:
                    Note(0f, 0.23f, 1760, 2220, -295, 0.35f);
                    Note(0.33f, 0.14f, 2150, 1690, 312, 0.29f);
                    break;
                case 2:
                    Note(0f, 0.078f, 2620, 3570, 345, 0.22f);
                    Note(0.14f, 0.071f, 2850, 3400, 280, 0.23f);
                    Note(0.26f, 0.073f, 2920, 3260, 152, 0.20f);
                    Note(0.51f, 0.17f, 3010, 2320, 365, 0.22f);
                    break;
                default:
                    Note(0f, 0.086f, 2480, 2310, 384, 0.25f);
                    Note(0.21f, 0.18f, 2050, 3360, -380, 0.26f);
                    Note(0.49f, 0.13f, 3120, 2040, 250, 0.22f);
                    break;
            }
            // Two faint, dark early reflections leave space around each syllable.
            for (int i = data.Length - 1; i >= 1792; i--)
                data[i] += 0.054f * (data[i - 1791] + data[i - 1792]) + (i >= 3198 ? 0.039f * data[i - 3198] : 0f);
            var clip = AudioClip.Create("Canto do vale", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDisable() => Release();

        private void Release()
        {
            _air.Release();
            _leaves.Release();
            _fire.Release();
            _water.Release();
            _surf.Release();
            _insects.Release();
            _baking = null;
            if (_bird != null) Destroy(_bird.gameObject);
            _bird = null;
            for (int i = 0; i < _songs.Length; i++)
            {
                if (_songs[i] != null) Destroy(_songs[i]);
                _songs[i] = null;
            }
        }
    }
}
