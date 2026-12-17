using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Tests
{
    /// <summary>Sample the live controller, its directional light and the inputs actually
    /// published to Sky and ToonLighting. No scene loads or elapsed wall time required.</summary>
    public sealed class SkyFlowTests
    {
        private static readonly string[] Vectors =
        {
            "_ZxSkyZenith", "_ZxSkyHorizon", "_ZxSkyGround", "_ZxFogColor", "_ZxFogParams",
            "_ZxAerialTint", "_ZxSunColor", "_ZxSkyTime", "_ZxKeyLight", "_ZxSunDir",
            "_ZxAmbient", "_ZxCloudParams", "_ZxHemiSky", "_ZxHemiGround", "_ZxWind", "_ZxAirTravel"
        };

        private readonly Vector4[] _saved = new Vector4[Vectors.Length];
        private AtmosphereController _controller, _previous;
        private GameObject _root;
        private Material _sky;
        private AmbientMode _mode;
        private Color _zenith, _horizon, _ground;
        private bool _fog;
        private float _wet, _flash;

        [SetUp]
        public void SetUp()
        {
            // A previous fixture may have left a world running. Do not force its
            // weather, advance its clock, trigger its respawns or overwrite its sun.
            _previous = AtmosphereController.Current;
            _sky = RenderSettings.skybox;
            _mode = RenderSettings.ambientMode;
            _zenith = RenderSettings.ambientSkyColor;
            _horizon = RenderSettings.ambientEquatorColor;
            _ground = RenderSettings.ambientGroundColor;
            _fog = RenderSettings.fog;
            _wet = Shader.GetGlobalFloat("_ZxWetness");
            _flash = Shader.GetGlobalFloat("_ZxFlash");
            for (int i = 0; i < Vectors.Length; i++) _saved[i] = Shader.GetGlobalVector(Vectors[i]);

            _root = new GameObject("SkyFlowTests");
            var light = _root.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            _controller = _root.AddComponent<AtmosphereController>();
            _controller.Sun = light;
            Assert.That(AtmosphereController.Current, Is.SameAs(_controller));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            RenderSettings.skybox = _sky;
            RenderSettings.ambientMode = _mode;
            RenderSettings.ambientSkyColor = _zenith;
            RenderSettings.ambientEquatorColor = _horizon;
            RenderSettings.ambientGroundColor = _ground;
            RenderSettings.fog = _fog;
            Shader.SetGlobalFloat("_ZxWetness", _wet);
            Shader.SetGlobalFloat("_ZxFlash", _flash);
            for (int i = 0; i < Vectors.Length; i++) Shader.SetGlobalVector(Vectors[i], _saved[i]);
            if (_previous != null)
            {
                // Restore the previous singleton without calling Awake a second time.
                typeof(AtmosphereController).GetProperty(nameof(AtmosphereController.Current))
                    .SetValue(null, _previous);
            }
        }

        private readonly struct Frame
        {
            public readonly Vector4 Solar, Clock, Key;
            public readonly Vector3 Lamp, Horizon, Ambient;
            public readonly float Intensity, Shadow;

            public Frame(Light sun)
            {
                Solar = Shader.GetGlobalVector("_ZxSunDir");
                Clock = Shader.GetGlobalVector("_ZxSkyTime");
                Key = Shader.GetGlobalVector("_ZxKeyLight");
                Horizon = Shader.GetGlobalVector("_ZxSkyHorizon");
                Ambient = Shader.GetGlobalVector("_ZxAmbient");
                Lamp = -sun.transform.forward;
                Intensity = sun.intensity;
                Shadow = sun.shadowStrength;
            }
        }

        private Frame Read(float hour, WeatherKind weather = WeatherKind.Clear, int day = 0)
        {
            _controller.Clock.Set(day, hour);
            _controller.Set(null, weather);
            var f = new Frame(_controller.Sun);
            Assert.That(f.Key.w, Is.EqualTo(1f), "Lighting globals were not published.");
            Assert.That(f.Key.y, Is.EqualTo(f.Intensity).Within(0.001f));
            Assert.That(f.Solar.y, Is.EqualTo(_controller.SunHeight).Within(0.0001f));
            Assert.That(f.Clock.x, Is.EqualTo(hour).Within(0.0001f));
            Assert.That(f.Clock.z, Is.EqualTo(_controller.RainIntensity).Within(0.0001f));
            return f;
        }

        [Test]
        public void SolarOrbitAndLightSourceAgreeAtTheCardinalHours()
        {
            Assert.That(RenderSettings.skybox, Is.Not.Null);
            Assert.That(RenderSettings.skybox.shader.name, Is.EqualTo("Zeldexile/Sky"));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                Assert.That(RenderSettings.skybox.shader.isSupported, Is.True);

            var dawn = Read(GameClock.DayStartHour);
            var noon = Read(12f);
            var dusk = Read(GameClock.NightStartHour);
            var midnight = Read(0f);
            Assert.That(dawn.Solar.x, Is.GreaterThan(0.80f));
            Assert.That(dusk.Solar.x, Is.LessThan(-0.80f));
            Assert.That(Mathf.Abs(dawn.Solar.y) + Mathf.Abs(dusk.Solar.y), Is.LessThan(0.0001f));
            Assert.That(dawn.Clock.w, Is.GreaterThan(0.95f));
            Assert.That(dusk.Clock.w, Is.GreaterThan(0.95f));
            Assert.That(dawn.Horizon.z, Is.GreaterThan(dusk.Horizon.z));
            Assert.That(noon.Solar.y, Is.GreaterThan(0.999f));
            Assert.That(midnight.Solar.y, Is.LessThan(-0.999f));
            Assert.That(noon.Solar.w, Is.EqualTo(1f).Within(0.001f));
            Assert.That(midnight.Solar.w, Is.EqualTo(0f).Within(0.001f));
            Assert.That(noon.Lamp.y, Is.GreaterThan(0.999f));
            Assert.That(midnight.Lamp.y, Is.GreaterThan(0.999f));
            Assert.That(noon.Intensity, Is.GreaterThan(midnight.Intensity * 1.5f));
            Assert.That(noon.Shadow, Is.GreaterThan(0.8f));
            Assert.That(midnight.Shadow, Is.GreaterThan(0.7f));
            Assert.That(midnight.Shadow, Is.LessThan(noon.Shadow));
        }

        [TestCase(6, 1)]
        [TestCase(18, -1)]
        public void ShadowsFadeBeforeTheLightChangesSides(int hour, int sign)
        {
            // One game minute per sample. The solar direction moves by a quarter
            // degree, but the physical lamp has to cross the sky between sources.
            var last = Read(hour - 2f);
            float peakLitTurn = 0f, peakShadowStep = 0f;
            int unlitMinutes = 0;
            for (int minute = -119; minute <= 120; ++minute)
            {
                var now = Read(hour + minute / 60f);
                float turn = Vector3.Angle(last.Lamp, now.Lamp);
                float step = Mathf.Abs(now.Shadow - last.Shadow);
                peakShadowStep = Mathf.Max(peakShadowStep, step);
                Assert.That(now.Lamp.y, Is.GreaterThan(0.14f), "Light pointed below the horizon.");
                Assert.That(now.Shadow, Is.EqualTo(now.Key.x * 0.91f).Within(0.001f));
                Assert.That(now.Key.x, Is.InRange(0f, 1f));
                Assert.That((now.Solar.w - last.Solar.w) * sign, Is.InRange(-0.0001f, 0.024f));
                Assert.That(Vector3.Distance(now.Solar, last.Solar), Is.LessThan(0.0046f));
                Assert.That(Vector3.Distance(now.Horizon, last.Horizon), Is.LessThan(0.030f));
                Assert.That(Vector3.Distance(now.Ambient, last.Ambient), Is.LessThan(0.022f));
                Assert.That(Mathf.Abs(now.Intensity - last.Intensity), Is.LessThan(0.012f));
                if (now.Key.x <= 0.001f)
                {
                    unlitMinutes++;
                    Assert.That(now.Shadow, Is.LessThan(0.002f));
                    Assert.That(Shader.GetGlobalVector("_ZxCloudParams").w, Is.LessThan(0.001f));
                }
                else
                {
                    var expected = now.Solar.y < -0.15f ? -(Vector3)now.Solar : (Vector3)now.Solar;
                    Assert.That(Vector3.Dot(now.Lamp, expected), Is.GreaterThan(0.965f),
                        $"Light on the wrong side at {hour}h {minute:+0;-0;0} min.");
                    if (last.Key.x > 0.001f) peakLitTurn = Mathf.Max(peakLitTurn, turn);
                }
                last = now;
            }
            Debug.Log($"Sky {hour}h, {unlitMinutes} min indirect, max turn under light {peakLitTurn:F3}°, shadow step {peakShadowStep:F4}.");
            Assert.That(unlitMinutes, Is.InRange(20, 32));
            Assert.That(peakLitTurn, Is.LessThan(0.35f));
            Assert.That(peakShadowStep, Is.LessThan(0.045f));
        }

        [Test]
        public void BloodMoonRisesAndFadesWithoutAJumpAcrossMidnight()
        {
            int day = BloodMoon.PeriodDays;
            Assert.That(Read(23.9f, day: day - 2).Clock.y, Is.Zero);
            Assert.That(Read(0.1f, day: day + 1).Clock.y, Is.Zero);
            var last = Read(23.4f, day: day - 1);
            float rise = 0f, fall = 0f;
            // Quarter-minute steps include both ends of the cooking window.
            for (int tick = -143; tick <= 76; tick++)
            {
                float hour = tick < 0 ? 24f + tick / 240f : tick / 240f;
                var now = Read(hour, day: tick < 0 ? day - 1 : day);
                Assert.That(_controller.IsBloodMoonNight, Is.EqualTo(tick >= -120 && tick < 60));
                Assert.That(now.Clock.y, Is.InRange(0f, 1f));
                if (tick <= -120 || tick >= 60) Assert.That(now.Clock.y, Is.EqualTo(0f).Within(0.001f));
                if (tick >= -84 && tick <= 24)
                {
                    Assert.That(now.Clock.y, Is.EqualTo(1f).Within(0.001f));
                    Assert.That(now.Horizon.x, Is.GreaterThan(2f * now.Horizon.y));
                }
                float delta = now.Clock.y - last.Clock.y;
                if (tick < 0) rise += delta;
                else fall -= delta;
                Assert.That(delta * (tick < 0 ? 1f : -1f), Is.InRange(-0.0001f, 0.046f));
                Assert.That(Vector3.Angle(last.Lamp, now.Lamp), Is.LessThan(0.13f));
                Assert.That(Mathf.Abs(now.Shadow - last.Shadow), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(last.Horizon, now.Horizon), Is.LessThan(0.036f));
                Assert.That(Vector3.Distance(last.Ambient, now.Ambient), Is.LessThan(0.027f));
                last = now;
            }
            Assert.That(rise, Is.EqualTo(1f).Within(0.001f));
            Assert.That(fall, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void ScrubbingWeatherDoesNotScrollTheCloudsOrGrass()
        {
            var start = Shader.GetGlobalVector("_ZxAirTravel");
            foreach (var weather in new[] { WeatherKind.Rain, WeatherKind.Storm, WeatherKind.Clear })
            {
                _controller.Set(17.5f, weather);
                var wind = Shader.GetGlobalVector("_ZxWind");
                Assert.That(new Vector2(wind.x, wind.y).magnitude, Is.EqualTo(1f).Within(0.0001f));
                Assert.That(wind.z, Is.InRange(0.10f, 1.10f));
                Assert.That(Shader.GetGlobalVector("_ZxAirTravel"), Is.EqualTo(start));
            }
        }

        [Test]
        public void WeatherChangesTransmissionAndWetnessButKeepsTheSolarOrbit()
        {
            var clear = Read(12f);
            var previous = clear;
            float lastRange = Shader.GetGlobalVector("_ZxFogParams").y;
            float lastCover = Shader.GetGlobalVector("_ZxCloudParams").x;
            foreach (var weather in new[] { WeatherKind.Cloudy, WeatherKind.Rain, WeatherKind.Storm })
            {
                var now = Read(12f, weather);
                var cloud = Shader.GetGlobalVector("_ZxCloudParams");
                var fog = Shader.GetGlobalVector("_ZxFogParams");
                bool wet = weather != WeatherKind.Cloudy;
                Assert.That(_controller.CurrentWeather, Is.EqualTo(weather));
                Assert.That(_controller.IsRaining, Is.EqualTo(wet));
                Assert.That(_controller.IsStorm, Is.EqualTo(weather == WeatherKind.Storm));
                Assert.That(now.Clock.z, Is.EqualTo(weather == WeatherKind.Storm ? 1f : wet ? 0.7f : 0f).Within(0.001f));
                Assert.That(Shader.GetGlobalFloat("_ZxWetness"), Is.EqualTo(wet ? 1f : 0f));
                Assert.That(now.Solar, Is.EqualTo(clear.Solar));
                Assert.That(now.Lamp, Is.EqualTo(clear.Lamp));
                Assert.That(now.Intensity, Is.LessThan(previous.Intensity));
                Assert.That(now.Shadow, Is.LessThan(previous.Shadow));
                Assert.That(now.Key.z, Is.GreaterThan(previous.Key.z));
                Assert.That(cloud.x, Is.GreaterThan(lastCover));
                Assert.That(fog.y, Is.GreaterThan(fog.x).And.LessThan(lastRange));
                previous = now;
                lastRange = fog.y;
                lastCover = cloud.x;
            }
            var dry = Read(12f);
            Assert.That(dry.Intensity, Is.EqualTo(clear.Intensity).Within(0.001f));
            Assert.That(dry.Shadow, Is.EqualTo(clear.Shadow).Within(0.001f));
            Assert.That(_controller.Wetness, Is.Zero);
            Assert.That(dry.Clock.z, Is.Zero);
        }
    }
}
