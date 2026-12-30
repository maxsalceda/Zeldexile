using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Gameplay;
using Zeldexile.World.Underwater;

namespace Zeldexile.World.Region
{
    /// <summary>Everything loose in the region: who runs into it, the pieces of what broke, the dust and the noise.</summary>
    internal sealed class LooseProps : MonoBehaviour
    {
        internal enum Noise { Wood, Clay, Smash, Splinter }

        internal static LooseProps Current { get; private set; }
        /// <summary>Pieces lying around.</summary>
        internal int Pieces => _pieces.Count;
        internal int Broken { get; private set; }
        /// <summary>How much of his speed the hero keeps against what he is pushing.</summary>
        internal static float Yield { get; private set; } = 1f;

        private const int MostPieces = 110;
        private const float PieceLife = 24f, PieceFade = 1.6f;

        private struct Piece
        {
            public Transform Body;
            public Vector3 Size;
            public float Born;
        }

        private RegionWorld _world;
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly System.Random _dice = new System.Random(5);
        private CharacterController _hero;
        private ParticleSystem _dust, _drops;
        private AudioSource[] _voices;
        private AudioClip[][] _clips;
        private int _voice;

        internal static void Begin(RegionWorld world, Transform root)
        {
            var go = new GameObject("Objetos soltos");
            go.transform.SetParent(root, false);
            var all = go.AddComponent<LooseProps>();
            all._world = world;
            all.Prepare();
            Current = all;
        }

        private void Prepare()
        {
            _drops = WaterSplash.Create("Respingos de barril", transform, 90);
            _dust = WaterSplash.Create("Poeira de cacos", transform, 90);
            var main = _dust.main;
            main.gravityModifier = 0.10f;
            var look = _dust.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Billboard;
            var fade = _dust.colorOverLifetime;
            fade.enabled = true;
            var curve = new Gradient();
            curve.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.5f, 0.35f), new GradientAlphaKey(0f, 1f) });
            fade.color = curve;
            var grow = _dust.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.7f));
            _voices = new AudioSource[6];
            for (var i = 0; i < _voices.Length; i++)
            {
                var go = new GameObject("Voz " + i);
                go.transform.SetParent(transform, false);
                var voice = _voices[i] = go.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.minDistance = 2.5f;
                voice.maxDistance = 34f;
                voice.rolloffMode = AudioRolloffMode.Linear;
            }
            _clips = new AudioClip[4][];
            for (var kind = 0; kind < 4; kind++)
            {
                _clips[kind] = new AudioClip[kind < 2 ? 3 : 2];
                for (var i = 0; i < _clips[kind].Length; i++) _clips[kind][i] = RegionAssets.Own(gameObject, Sampled((Noise)kind, i));
            }
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            Yield = 1f;
        }

        // ---------------------------------------------------------------- who runs into what

        private void FixedUpdate()
        {
            var hero = _world != null ? _world.Motor : null;
            var had = Yield;
            Yield = 1f;
            if (hero != null)
            {
                if (_hero == null) _hero = hero.GetComponent<CharacterController>();
                if (_hero != null && _hero.enabled) Meet(hero.transform.position, _hero, Drive(hero, had), true);
            }
            foreach (var enemy in EnemyBrain.Active)
                if (enemy != null && !enemy.IsFar && enemy.Velocity.sqrMagnitude > 0.2f && enemy.TryGetComponent<CharacterController>(out var body)) Meet(enemy.transform.position, body, enemy.Velocity, false);
            for (var i = LooseProp.All.Count - 1; i >= 0; i--)
                if (LooseProp.All[i].Stirred) LooseProp.All[i].Step();
        }

        /// <summary>How the hero means to move. What is left of the velocity at a barrel is next to nothing.</summary>
        private static Vector3 Drive(Player.PlayerMotor hero, float had)
        {
            var going = Vector3.ProjectOnPlane(hero.Velocity, Vector3.up);
            if (!hero.IsGrounded) return going;
            var meant = hero.RequestedGroundSpeed / Mathf.Max(0.3f, had);
            var now = going.magnitude;
            if (now >= meant) return going;
            // Facing an enemy he may walk sideways: what is left of the movement still tells where to.
            return (now > meant * 0.25f ? going / now : hero.transform.forward) * meant;
        }

        private static void Meet(Vector3 foot, CharacterController who, Vector3 speed, bool hero)
        {
            speed.y = 0f;
            float radius = who.radius, low = foot.y + radius, high = foot.y + Mathf.Max(radius, who.height - radius);
            for (var i = LooseProp.All.Count - 1; i >= 0; i--)
            {
                var prop = LooseProp.All[i];
                var middle = prop.transform.position;
                float dx = middle.x - foot.x, dz = middle.z - foot.z;
                if (dx * dx + dz * dz > 4f || Mathf.Abs(middle.y - foot.y) > 2.4f) continue;
                var axis = new Vector3(foot.x, Mathf.Clamp(prop.Body.worldCenterOfMass.y, low, high), foot.z);
                var near = prop.Solid.ClosestPoint(axis);
                if (hero)
                {
                    // The engine forgets this whenever the hero is moved by hand, so it is said again.
                    var above = foot.y > prop.Solid.bounds.max.y - 0.22f;
                    var pass = prop.Thing.Yields || prop.Toppled && !above;
                    if (!pass && !above && (near - axis).sqrMagnitude < radius * radius) pass = Physics.GetIgnoreCollision(who, prop.Solid);
                    if (Physics.GetIgnoreCollision(who, prop.Solid) != pass) Physics.IgnoreCollision(who, prop.Solid, pass);
                }
                if (speed.sqrMagnitude < 0.12f) continue;
                // Under the feet it carries them.
                if (near.y < foot.y + 0.04f) continue;
                var to = near - axis;
                to.y = 0f;
                var gap = to.magnitude;
                if (gap > radius + 0.09f) continue;
                var into = gap > 0.02f ? to / gap : Vector3.ProjectOnPlane(prop.Body.worldCenterOfMass - axis, Vector3.up).normalized;
                var along = Vector3.Dot(speed, into);
                if (along <= 0.3f) continue;
                prop.Shove(near, into, speed, along, Mathf.Max(0f, radius - gap));
                if (hero) Yield = Mathf.Min(Yield, 1f - 0.6f * prop.Body.mass / (prop.Body.mass + 45f));
            }
        }

        /// <summary>Small loose things never stop the hero.</summary>
        internal static void PassBy(Collider small)
        {
            var motor = Current != null && Current._world != null ? Current._world.Motor : null;
            if (motor != null && motor.TryGetComponent<CharacterController>(out var body) && body.enabled) Physics.IgnoreCollision(body, small);
        }

        // ---------------------------------------------------------------- pieces

        internal static void Scatter(Mesh mesh, Transform from, Vector3 middle, Vector3 speed, float mass, float burst = 1f)
        {
            var all = Current;
            if (all == null) return;
            if (all._pieces.Count >= MostPieces)
            {
                if (all._pieces[0].Body != null) Destroy(all._pieces[0].Body.gameObject);
                all._pieces.RemoveAt(0);
            }
            var go = new GameObject("Caco") { layer = 2 };
            go.transform.SetParent(all.transform, false);
            go.transform.SetPositionAndRotation(from.TransformPoint(middle), from.rotation);
            go.transform.localScale = from.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = LooseProp.Wood;
            var box = go.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = Vector3.Max(mesh.bounds.size * 0.86f, Vector3.one * 0.02f);
            PassBy(box);
            var body = go.AddComponent<Rigidbody>();
            body.mass = mass;
            body.angularDamping = 0.4f;
            body.maxDepenetrationVelocity = 1.5f * burst;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var outward = from.TransformDirection(new Vector3(middle.x, 0f, middle.z)).normalized;
            body.linearVelocity = speed + (outward * Random.Range(0.7f, 1.9f) + Vector3.up * Random.Range(0.4f, 1.7f)) * burst;
            body.angularVelocity = Random.insideUnitSphere * 7f;
            all._pieces.Add(new Piece { Body = go.transform, Size = go.transform.localScale, Born = Time.time });
        }

        internal static void Note() { if (Current != null) Current.Broken++; }

        private void Update()
        {
            for (var i = _pieces.Count - 1; i >= 0; i--)
            {
                var piece = _pieces[i];
                var age = Time.time - piece.Born - PieceLife;
                if (piece.Body != null && age < PieceFade)
                {
                    if (age > 0f) piece.Body.localScale = piece.Size * (1f - age / PieceFade);
                    continue;
                }
                if (piece.Body != null) Destroy(piece.Body.gameObject);
                _pieces.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- dust, drops and noise

        internal static void Dust(Vector3 at, Color tint, float size)
        {
            Note();
            Puff(at, tint, size);
        }

        internal static void Puff(Vector3 at, Color tint, float size, int count = 14)
        {
            var all = Current;
            if (all == null) return;
            // Particles are unlit: follow the sun so they do not glow at night.
            var day = Mathf.Lerp(0.18f, 1f, Mathf.Clamp01(Shader.GetGlobalVector("_ZxSunDir").y * 4f));
            tint = new Color(tint.r * day, tint.g * day, tint.b * day, tint.a);
            for (var i = 0; i < count; i++)
            {
                var way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.6f;
                all._dust.Emit(new ParticleSystem.EmitParams
                {
                    position = at + way * (size * 0.2f), velocity = way * Random.Range(0.3f, 1.2f),
                    startLifetime = Random.Range(0.45f, 1.1f), startSize = Random.Range(0.12f, 0.30f), startColor = tint
                }, 1);
            }
        }

        internal static void Splash(Vector3 at, float surface, float force)
        {
            var all = Current;
            if (all != null) WaterSplash.Burst(all._drops, all._dice, at, surface, 34, force);
        }

        internal static void Sound(Noise noise, Vector3 at, float strength)
        {
            var all = Current;
            if (all == null || strength <= 0.02f) return;
            var voice = all._voices[all._voice = (all._voice + 1) % all._voices.Length];
            voice.transform.position = at;
            voice.pitch = Random.Range(0.92f, 1.10f);
            var kinds = all._clips[(int)noise];
            voice.PlayOneShot(kinds[Random.Range(0, kinds.Length)], Mathf.Clamp01(strength) * (noise == Noise.Wood ? 0.62f : noise == Noise.Clay ? 0.42f : 0.8f));
        }

        /// <summary>A hollow knock is a few low tones that die at once; clay rings higher; breaking is many of them, scattered.</summary>
        private static AudioClip Sampled(Noise noise, int take)
        {
            const int rate = 32000;
            var dice = new System.Random(911 + (int)noise * 31 + take * 7);
            float Pick(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            var wood = noise == Noise.Wood || noise == Noise.Splinter;
            var single = noise == Noise.Wood || noise == Noise.Clay;
            var data = new float[(int)(rate * (single ? 0.32f : 0.75f))];
            void Tap(float at, float size, float pitch)
            {
                var tones = wood ? new[] { 116f, 197f, 318f, 512f } : new[] { 540f, 1130f, 1870f, 2960f, 4210f };
                var start = (int)(at * rate);
                float low = 0f, phase = Pick(0f, 6f);
                for (var i = start; i < data.Length; i++)
                {
                    var t = (i - start) / (float)rate;
                    if (t > 0.3f) break;
                    var v = 0f;
                    for (var k = 0; k < tones.Length; k++) v += Mathf.Sin(6.2832f * tones[k] * pitch * t + phase * k) * Mathf.Exp(-t * (wood ? 24f + 13f * k : 17f + 11f * k)) / (1f + 0.55f * k);
                    low += (Pick(-1f, 1f) - low) * (wood ? 0.18f : 0.6f);
                    v += low * Mathf.Exp(-t * (wood ? 95f : 130f)) * (wood ? 2.2f : 0.9f);
                    data[i] += v * size * Mathf.Clamp01(t * 1400f);
                }
            }
            var tune = Pick(0.88f, 1.15f);
            if (single) Tap(0f, 1f, tune);
            else
            {
                Tap(0f, 1f, tune * 0.8f);
                for (var k = 0; k < (wood ? 9 : 22); k++) Tap(Mathf.Pow(Pick(0f, 1f), 1.7f) * 0.46f, Pick(0.12f, 0.6f), tune * Pick(0.8f, wood ? 2.4f : 1.9f));
                float low = 0f;
                for (var i = 0; i < data.Length; i++)
                {
                    var t = i / (float)rate;
                    low += (Pick(-1f, 1f) - low) * (wood ? 0.35f : 0.75f);
                    data[i] += low * Mathf.Exp(-t * (wood ? 17f : 22f)) * (wood ? 1.5f : 1.1f);
                }
            }
            var peak = 0.001f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (var i = 0; i < data.Length; i++) data[i] *= 0.85f / peak * Mathf.Clamp01((data.Length - i) / (rate * 0.03f));
            var clip = AudioClip.Create("Objeto " + noise + " " + take, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
