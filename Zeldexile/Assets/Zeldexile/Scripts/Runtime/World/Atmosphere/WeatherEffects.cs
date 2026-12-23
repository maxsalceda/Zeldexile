using System;
using UnityEngine;
using Zeldexile.Domain;
using Random = UnityEngine.Random;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>
    /// Rain particles around the camera and lightning during storms. Lightning prefers metal:
    /// if the target carries metal gear, sparks warn first and the bolt strikes the target.
    /// Every bolt is a real lightning impact, so it powers copper and hurts what it hits.
    /// </summary>
    public sealed class WeatherEffects : MonoBehaviour
    {
        public AtmosphereController Atmosphere;
        public Transform Target;
        public Func<bool> TargetCarriesMetal;
        public Action<string> Log;

        [SerializeField] private float minStrikeInterval = 7f;
        [SerializeField] private float maxStrikeInterval = 16f;
        [SerializeField] private float warningSeconds = 5f;
        [SerializeField] private float strikeDamage = 20f; // 5 hearts, ignores armor.

        private static readonly int Wind = Shader.PropertyToID("_ZxWind");
        private static readonly int RainSlant = Shader.PropertyToID("_ZxRainSlant");
        private static readonly int Exposure = Shader.PropertyToID("_ZxExposure");
        private static readonly int BoltId = Shader.PropertyToID("_ZxBolt");
        private const float FallSpeed = 25f;
        private ParticleSystem _rain, _spray;
        private Material _streaks;
        private StormSound _sound;
        private float _drops, _drips;
        private bool _wasRaining;
        private readonly System.Random _shower = new(23773);
        internal float Sheltered { get; private set; }
        internal int Drips { get; private set; }
        internal int Splashes { get; private set; }
        private float _nextStrike;
        private float _warningUntil = -1f;
        private float _nextSpark;

        private void Start()
        {
            _rain = CreateRain();
            _spray = CreateSpray();
            _sound = gameObject.AddComponent<StormSound>();
            _nextStrike = Time.time + maxStrikeInterval;
        }

        private void Update()
        {
            if (Atmosphere == null) return;
            Rainfall(Atmosphere.RainIntensity, Time.deltaTime);

            if (!Atmosphere.IsStorm || Target == null)
            {
                _warningUntil = -1f;
                return;
            }

            // Metal gear: sparks crackle for a moment, then the bolt hits the carrier.
            if (_warningUntil > 0f)
            {
                if (Time.time >= _nextSpark)
                {
                    _nextSpark = Time.time + 0.18f;
                    Effects.Flash(Target.position + Vector3.up * 1.6f + Random.insideUnitSphere * 0.4f, 0.25f,
                        Palette.ForElement(Element.Lightning));
                }

                if (Time.time >= _warningUntil)
                {
                    _warningUntil = -1f;
                    if (TargetCarriesMetal != null && TargetCarriesMetal()) Strike(Target.position, true);
                }

                return;
            }

            if (Time.time < _nextStrike) return;
            _nextStrike = Time.time + Random.Range(minStrikeInterval, maxStrikeInterval);

            if (TargetCarriesMetal != null && TargetCarriesMetal() && Random.value < 0.6f)
            {
                _warningUntil = Time.time + warningSeconds;
                Log?.Invoke("Seu equipamento de metal está faiscando! Tire-o ou fuja.");
                return;
            }

            var offset = Random.insideUnitCircle.normalized * Random.Range(14f, 45f);
            var ground = Target.position + new Vector3(offset.x, 0f, offset.y);
            if (Physics.Raycast(ground + Vector3.up * 80f, Vector3.down, out var hit, 200f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                ground = hit.point;
            Strike(ground, false);
        }

        internal void Strike(Vector3 point, bool onTarget)
        {
            Shader.SetGlobalVector(BoltId, new Vector4(point.x, point.y, point.z, 1f));
            StormBolt.Show(point);
            Atmosphere.Flash(1f);
            if (_sound != null) _sound.Thunder(Target == null ? 0f : Vector3.Distance(Target.position, point));
            ImpactResolver.Resolve(new ElementalImpact
            {
                Element = Element.Lightning, Position = point + Vector3.up * 0.5f, Radius = 3f,
                Damage = strikeDamage, Chains = 2, ChainRange = 8f, FixedDamage = true
            });
            if (onTarget) Log?.Invoke("Um raio caiu em você!");
        }

        private void Rainfall(float rain, float dt)
        {
            var wind = Shader.GetGlobalVector(Wind);
            if (rain < 0.002f)
            {
                _sound.Tick(0f, wind, Sheltered, dt);
                if (!_wasRaining) return;
                _wasRaining = false;
                Sheltered = 0f;
                var quiet = _rain.emission;
                quiet.rateOverTime = 0f;
                Shader.SetGlobalFloat(Exposure, 0f);
                return;
            }
            _wasRaining = true;
            // Drops end at the surface: nothing falls around a camera that is under it.
            var dry = !Underwater.UnderwaterView.Submerged;
            _rain.GetComponent<ParticleSystemRenderer>().enabled = dry;
            _spray.GetComponent<ParticleSystemRenderer>().enabled = dry;
            var velocity = new Vector2(wind.x, wind.y) * (1.1f + 4.75f * wind.z * wind.z);
            var slant = velocity / FallSpeed;
            var cam = Camera.main;
            var anchor = Target != null ? Target.position : cam != null ? cam.transform.position : transform.position;
            Sheltered = Mathf.Max(Region.CampfireLook.Shelter(anchor + Vector3.up * 1.47f, slant), Region.Indoors.Cover(anchor + Vector3.up));
            Shader.SetGlobalVector(RainSlant, new Vector4(slant.x, slant.y, 0f, 0f));
            Shader.SetGlobalFloat(Exposure, rain * (1f - Sheltered));
            _sound.Tick(rain, wind, Sheltered, dt);
            var emission = _rain.emission;
            emission.rateOverTime = 3540f * rain;
            if (cam == null) return;
            var forward = cam.transform.forward;
            var focus = cam.transform.position + new Vector3(forward.x, 0f, forward.z) * 6f;
            _rain.transform.position = focus + new Vector3(-slant.x, 1f, -slant.y) * 13.5f;
            var drift = _rain.velocityOverLifetime;
            drift.x = velocity.x;
            drift.z = velocity.y;

            // Only close drops need an impact. Raycasts include wooden decks,
            // ledges, stone and the canvas itself. No physics bodies per drop.
            _drops = Mathf.Min(14f, _drops + dt * 116f * rain);
            while (_drops >= 1f)
            {
                _drops--;
                var angle = Next() * 6.283185f;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var origin = Vector3.Lerp(anchor, focus, Next()) + radial * (0.45f + 6.2f * Next()) + Vector3.up * 4f;
                if (!Physics.Raycast(origin, Vector3.down, out var hit, 12f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || hit.normal.y < 0.4f || hit.collider is CharacterController) continue;
                if (Region.CampfireLook.Shelter(hit.point, slant) > 0.71f || Region.Indoors.Around(hit.point + Vector3.up * 0.1f) != null) continue;
                float speed = 0.52f + Next() * 0.71f;
                Drop(hit.point + 0.025f * hit.normal, (radial * 0.64f + hit.normal) * speed, speed * 0.20f, 0.026f);
                Drop(hit.point + 0.018f * hit.normal, (hit.normal * 0.73f - radial * 0.57f) * speed, speed * 0.15f, 0.018f);
                Splashes++;
            }

            var ridge = Region.CampfireLook.Canopy;
            if (ridge.w <= 0f || (focus - (Vector3)ridge).sqrMagnitude > 28f * 28f) return;
            var fire = (Vector3)ridge - (Vector3)Region.CampCraft.Canopy(Vector3.zero);
            _drips = Mathf.Min(6f, _drips + dt * rain * 35f);
            while (_drips >= 1f)
            {
                _drips--;
                int side = Drips++ % 2;
                var start = Region.CampCraft.Drip(fire, side, Next());
                var speed = new Vector3(velocity.x * 0.043f, -0.6f - Next(), velocity.y * 0.043f);
                Drop(start, speed, 0.56f, 0.019f + Next() * 0.019f);
            }
        }

        private float Next() => (float)_shower.NextDouble();

        private void Drop(Vector3 point, Vector3 velocity, float life, float size)
        {
            _spray.Emit(new ParticleSystem.EmitParams
            {
                position = point, velocity = velocity, startLifetime = life, startSize = size,
                startColor = new Color(0.75f, 0.89f, 1f, 0.53f)
            }, 1);
        }

        private ParticleSystem CreateSpray()
        {
            var ps = new GameObject("Pingos e beirais").AddComponent<ParticleSystem>();
            ps.transform.SetParent(transform, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 156;
            main.gravityModifier = 1f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.36f));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Region.WaterSpray.SoftMaterial(Color.white);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.16f;
            renderer.velocityScale = 0.013f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(Exposure, 0f);
            Shader.SetGlobalVector(RainSlant, Vector4.zero);
            if (_streaks != null) Destroy(_streaks);
        }

        private ParticleSystem CreateRain()
        {
            var go = new GameObject("Chuva");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = FallSpeed;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.028f);
            main.maxParticles = 4200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.81f, 0.9f, 1f, 0.23f), new Color(1f, 1f, 1f, 0.54f));

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 36f, 1f); // thin along Z, which the rotation turns into Y
            shape.rotation = new Vector3(90f, 0f, 0f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 5f;
            renderer.velocityScale = 0.0135f;
            var drift = ps.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            _streaks = new Material(Shader.Find("Zeldexile/Rain")) { name = "Cortina de chuva" };
            renderer.sharedMaterial = _streaks;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ps.Play();
            return ps;
        }
    }
}
