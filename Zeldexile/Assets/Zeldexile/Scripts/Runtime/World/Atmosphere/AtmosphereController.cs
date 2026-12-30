using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>
    /// Time of day and weather in one place. Every frame it moves the sun (or moon), and writes
    /// the shared shader globals read by the toon, water, grass and sky shaders (Atmosphere.cginc).
    /// One real second is one game minute; weather re-rolls every 4 game hours.
    /// </summary>
    public sealed class AtmosphereController : MonoBehaviour
    {
        /// <summary>The active controller, so world rules (fire in rain, slipping) can ask about the weather.</summary>
        public static AtmosphereController Current { get; private set; }

        public Light Sun;
        [SerializeField] private float startHour = 9f;
        [SerializeField] private float transitionSeconds = 12f;
        /// <summary>Multiplies every fog distance. Large regions raise it so their far side stays readable.</summary>
        public float FogDistanceScale = 1f;

        public GameClock Clock { get; private set; }
        public WeatherTable Weather { get; private set; }
        public WeatherKind CurrentWeather { get; private set; }

        /// <summary>0 dry .. 1 soaked. Rises fast in rain, dries slowly after.</summary>
        public float Wetness { get; private set; }
        public float RainIntensity { get; private set; }
        public bool IsRaining => CurrentWeather == WeatherKind.Rain || CurrentWeather == WeatherKind.Storm;
        public bool IsStorm => CurrentWeather == WeatherKind.Storm;
        public float SunHeight { get; private set; }

        public event System.Action<WeatherKind> WeatherChanged;
        /// <summary>Raised at a blood-moon midnight: every creature and world weapon is back.</summary>
        public event System.Action BloodMoonRose;
        /// <summary>The night leading into a blood moon (red sky, guaranteed critical cooking near midnight).</summary>
        public bool IsBloodMoonNight => BloodMoon.IsBloodMoonNight(Clock);

        private float _cloudCover = 0.3f;
        private float _darken = 1f;
        private float _fogNear = 70f;
        private float _fogFar = 280f;
        private float _flash;
        private Material _sky;
        private bool _forced;

        private static readonly int ZenithId = Shader.PropertyToID("_ZxSkyZenith");
        private static readonly int HorizonId = Shader.PropertyToID("_ZxSkyHorizon");
        private static readonly int GroundId = Shader.PropertyToID("_ZxSkyGround");
        private static readonly int FogColorId = Shader.PropertyToID("_ZxFogColor");
        private static readonly int FogParamsId = Shader.PropertyToID("_ZxFogParams");
        private static readonly int AerialId = Shader.PropertyToID("_ZxAerialTint");
        private static readonly int SunColorId = Shader.PropertyToID("_ZxSunColor");
        private static readonly int SkyTimeId = Shader.PropertyToID("_ZxSkyTime");
        private static readonly int KeyId = Shader.PropertyToID("_ZxKeyLight");
        private static readonly int SunDirId = Shader.PropertyToID("_ZxSunDir");
        private static readonly int AmbientId = Shader.PropertyToID("_ZxAmbient");
        private static readonly int CloudId = Shader.PropertyToID("_ZxCloudParams");
        private static readonly int HemiSkyId = Shader.PropertyToID("_ZxHemiSky");
        private static readonly int HemiGroundId = Shader.PropertyToID("_ZxHemiGround");
        private Vector2 _airTravel;
        private static readonly int TravelId = Shader.PropertyToID("_ZxAirTravel");
        private static readonly int WindId = Shader.PropertyToID("_ZxWind");
        private static readonly int WetId = Shader.PropertyToID("_ZxWetness");
        private static readonly int FlashId = Shader.PropertyToID("_ZxFlash");

        private void Awake()
        {
            Current = this;
            Clock = new GameClock(startHour);
            Weather = WeatherTable.Temperate(new System.Random());
            Weather.At(Clock.TotalHours);
            // Every session starts under a clear sky; later slots roll normally.
            Weather.Force(WeatherKind.Clear);
            CurrentWeather = WeatherKind.Clear;
            var skyShader = Shader.Find("Zeldexile/Sky");
            if (skyShader != null)
            {
                _sky = new Material(skyShader);
                RenderSettings.skybox = _sky;
            }

            RenderSettings.fog = false; // Our shaders do their own sky-colored fog.
            Apply(1f, true);
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
                Shader.SetGlobalVector(KeyId, Vector4.zero);
                Shader.SetGlobalVector(SkyTimeId, Vector4.zero);
                Shader.SetGlobalVector(TravelId, Vector4.zero);
                Shader.SetGlobalVector(WindId, Vector4.zero);
                WindField.Stop();
                Shader.SetGlobalFloat(WetId, 0f);
                Shader.SetGlobalFloat(FlashId, 0f);
            }
            if (_sky != null)
            {
                if (RenderSettings.skybox == _sky) RenderSettings.skybox = null;
                Destroy(_sky);
            }
        }

        /// <summary>Debug and tests: jump to an hour and/or force the weather.</summary>
        public void Set(float? hour, WeatherKind? weather)
        {
            if (hour.HasValue) Clock.SetHour(hour.Value);
            if (weather.HasValue)
            {
                _forced = true;
                Weather.Force(weather.Value);
                CurrentWeather = weather.Value;
            }

            Apply(1f, true);
        }

        /// <summary>The hour and the sky of a saved journey, with the weather its forecast had promised. No moon rises on the way.</summary>
        internal void Restore(SavedSky sky)
        {
            var hours = System.Math.Max(0.0, sky.totalHours);
            var day = (int)(hours / 24.0);
            Clock.Set(day, (float)(hours - day * 24.0));
            var slots = new System.Collections.Generic.List<WeatherKind>();
            foreach (var name in sky.weather)
                if (Saved.TryName(name, out WeatherKind kind)) slots.Add(kind);
            Weather.Restore(Clock.TotalHours, slots);
            _forced = false;
            CurrentWeather = Weather.At(Clock.TotalHours);
            Apply(1f, true);
            Wetness = Mathf.Clamp01(sky.wetness);
        }

        internal void Save(SavedSky sky)
        {
            sky.totalHours = Clock.TotalHours;
            for (var i = 0; i < 3; i++) sky.weather.Add(Weather.Forecast(i).ToString());
            sky.wetness = Wetness;
        }

        /// <summary>A night's rest: the clock jumps ahead, and a blood moon on the way still rises.</summary>
        public void Sleep(float hours)
        {
            var before = Clock.TotalHours;
            Clock.Set(Clock.Day, Clock.Hour + hours);
            if (BloodMoon.Crossed(before, Clock.TotalHours)) BloodMoonRose?.Invoke();
            Apply(1f, true);
        }

        public void Flash(float amount) => _flash = Mathf.Max(_flash, amount);

        private void Update()
        {
            var before = Clock.TotalHours;
            Clock.Advance(Time.deltaTime);
            if (BloodMoon.Crossed(before, Clock.TotalHours)) BloodMoonRose?.Invoke();
            var rolled = _forced ? CurrentWeather : Weather.At(Clock.TotalHours);
            if (rolled != CurrentWeather)
            {
                CurrentWeather = rolled;
                WeatherChanged?.Invoke(rolled);
            }

            Apply(Time.deltaTime, false);
        }

        private void Apply(float dt, bool instant)
        {
            // Weather targets.
            float cover, darken, fogNear, fogFar, rain;
            switch (CurrentWeather)
            {
                case WeatherKind.Cloudy: cover = 0.58f; darken = 0.82f; fogNear = 55f; fogFar = 230f; rain = 0f; break;
                case WeatherKind.Rain: cover = 0.82f; darken = 0.6f; fogNear = 25f; fogFar = 150f; rain = 0.7f; break;
                case WeatherKind.Storm: cover = 0.93f; darken = 0.55f; fogNear = 18f; fogFar = 120f; rain = 1f; break;
                default: cover = 0.4f; darken = 1f; fogNear = 70f; fogFar = 280f; rain = 0f; break;
            }

            var k = instant ? 1f : Mathf.Clamp01(dt / transitionSeconds);
            _cloudCover = Mathf.Lerp(_cloudCover, cover, k);
            _darken = Mathf.Lerp(_darken, darken, k);
            _fogNear = Mathf.Lerp(_fogNear, fogNear, k);
            _fogFar = Mathf.Lerp(_fogFar, fogFar, k);
            RainIntensity = Mathf.Lerp(RainIntensity, rain, k);
            Wetness = instant ? (rain > 0f ? 1f : 0f)
                : rain > 0f ? Mathf.MoveTowards(Wetness, 1f, dt / 20f) : Mathf.MoveTowards(Wetness, 0f, dt / 90f);
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 4f);

            // Azimuth is shared with the sundials and the moon. Keep the physical
            // sunrise at six and sunset at eighteen. Sky colours and indirect light
            // last longer than the light that can still throw a shadow.
            var angle = Clock.SunCycle * 360f;
            var toSun = -(Quaternion.Euler(angle, -60f, 0f) * Vector3.forward);
            SunHeight = toSun.y;
            var morning = toSun.x > 0f;
            var day = Ease(-0.215f, 0.135f, SunHeight);
            var high = Ease(0.018f, 0.54f, SunHeight);
            var sunset = Ease(-0.33f, -0.022f, SunHeight) * (1f - Ease(0.015f, 0.48f, SunHeight));
            var sunBeam = Ease(-0.05f, 0.165f, SunHeight);
            var moonBeam = 1f - Ease(-0.305f, -0.16f, SunHeight);
            var key = sunBeam + moonBeam * 0.92f;
            var transition = Ease(-0.16f, -0.05f, SunHeight);
            var blood = IsBloodMoonNight ? Ease(23.5f, 23.65f, Clock.Hour < 1f ? Clock.Hour + 24f : Clock.Hour)
                * (1f - Ease(0.10f, 0.25f, Clock.Hour > 1f ? Clock.Hour - 24f : Clock.Hour)) : 0f;
            var overcast = Mathf.InverseLerp(1f, 0.55f, _darken);
            var haze = sunset * (1f - 0.77f * overcast);

            var zenith = Sky(new Color(0.030f, 0.055f, 0.171f), new Color(0.185f, 0.218f, 0.495f),
                new Color(0.057f, 0.345f, 0.764f));
            var horizon = Sky(new Color(0.165f, 0.265f, 0.470f),
                morning ? new Color(0.985f, 0.648f, 0.512f) : new Color(1.0f, 0.55f, 0.302f),
                new Color(0.683f, 0.879f, 0.989f));
            var sunColor = Sky(new Color(0.608f, 0.747f, 1.00f),
                morning ? new Color(1.00f, 0.715f, 0.517f) : new Color(1.00f, 0.623f, 0.383f),
                new Color(1.00f, 0.979f, 0.928f));
            var ambient = Sky(new Color(0.458f, 0.578f, 0.806f), new Color(0.865f, 0.771f, 0.907f), Color.white);
            var intensity = Mathf.Lerp(0.524f, 0.864f, day) + 0.195f * high;

            // Keep a little chromatic separation between the ground, weather
            // front and high sky even when the cloud deck is completely closed.
            var gray = new Color(0.59f, 0.67f, 0.755f) * Mathf.Lerp(0.31f, 1f, 0.82f * day + 0.18f * high);
            zenith = Color.Lerp(zenith, gray * 0.68f, overcast * 0.89f);
            horizon = Color.Lerp(horizon, gray, overcast * 0.83f);
            sunColor = Color.Lerp(sunColor, new Color(0.83f, 0.90f, 0.985f), 0.52f * overcast);
            ambient *= 1f - overcast * 0.236f;
            intensity *= Mathf.Lerp(1f, 0.608f, overcast);
            if (blood > 0f)
            {
                zenith = Color.Lerp(zenith, new Color(0.208f, 0.042f, 0.116f), blood);
                horizon = Color.Lerp(horizon, new Color(0.552f, 0.116f, 0.162f), blood);
                sunColor = Color.Lerp(sunColor, new Color(1f, 0.404f, 0.288f), blood * 0.87f);
                ambient = Color.Lerp(ambient, new Color(0.771f, 0.427f, 0.561f), blood * 0.82f);
            }

            if (Sun != null)
            {
                // A single directional light hands over to the moon while only
                // skylight is visible. Never flip a lit shadow at the horizon.
                float a = angle > 270f ? angle - 360f : angle;
                float solar = Mathf.Clamp(a, 9f, 171f);
                float lunar = Mathf.Clamp(a < 90f ? a + 180f : a - 180f, 12f, 168f);
                Sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(lunar, solar, transition), -60f, 0f);
                Sun.color = Color.Lerp(Color.Lerp(sunColor, Color.white, 0.06f), new Color(0.68f, 0.81f, 1f), _flash);
                Sun.intensity = intensity + _flash * 0.87f;
                Sun.shadowStrength = key * Mathf.Lerp(0.91f, 0.44f, overcast);
            }

            var fogColor = Color.Lerp(horizon, zenith, 0.241f + haze * 0.178f);
            var filter = Color.Lerp(new Color(0.102f, 0.186f, 0.412f), new Color(0.302f, 0.514f, 0.818f), day);
            filter = Color.Lerp(filter, new Color(0.563f, 0.383f, 0.591f), haze);
            filter = Color.Lerp(filter, horizon, overcast * 0.53f);
            var density = Mathf.Lerp(0.59f, 0.91f, overcast) + haze * 0.109f;
            Shader.SetGlobalColor(ZenithId, zenith);
            Shader.SetGlobalColor(HorizonId, Opaque(horizon));
            Shader.SetGlobalColor(GroundId, Color.Lerp(horizon, gray * 0.43f, 0.61f));
            Shader.SetGlobalColor(FogColorId, fogColor);
            var scale = Mathf.Max(0.01f, FogDistanceScale);
            Shader.SetGlobalVector(FogParamsId, new Vector4(_fogNear * scale * (0.85f - haze * 0.32f),
                _fogFar * scale, 0.011f / scale, density));
            Shader.SetGlobalColor(AerialId, new Color(filter.r, filter.g, filter.b, Mathf.Lerp(0.69f, 0.25f, overcast)));
            Shader.SetGlobalColor(SunColorId, Opaque(sunColor));
            Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, day));
            Shader.SetGlobalVector(SkyTimeId, new Vector4(Clock.Hour, blood, RainIntensity, haze));
            Shader.SetGlobalVector(KeyId, new Vector4(key, intensity, overcast, 1f));
            Shader.SetGlobalColor(AmbientId, Opaque(ambient + new Color(0.105f,0.164f,0.256f) * _flash));
            var hemiSky = Sky(new Color(0.81f, 0.94f, 1.091f), new Color(0.92f, 0.924f, 1.104f), new Color(0.825f, 0.953f, 1.132f));
            var hemiGround = Sky(new Color(0.955f, 0.924f, 0.978f), new Color(1.13f, 0.914f, 0.805f), new Color(0.97f, 0.969f, 0.816f));
            Shader.SetGlobalColor(HemiSkyId, Opaque(hemiSky));
            Shader.SetGlobalColor(HemiGroundId, hemiGround);
            Shader.SetGlobalVector(CloudId, new Vector4(_cloudCover, 0.008f, 0.014f,
                sunBeam * Mathf.Lerp(0.364f, 0.12f, overcast)));
            // Advect noise in world space. Rotating an offset proportional to the
            // age of the session would whip the entire sky around after a long play.
            float time = Time.time;
            float gust = Mathf.PerlinNoise(time * 0.18f, 9.7f);
            float veer = 0.6435f + 0.34f * Mathf.Sin(time * 0.147f) +
                         (0.23f + 0.31f * RainIntensity) * (Mathf.PerlinNoise(3.7f, time * 0.116f) - 0.5f);
            var wind = new Vector2(Mathf.Cos(veer), Mathf.Sin(veer));
            float strength = Mathf.Lerp(0.22f + gust * 0.6f, 0.69f + gust * 0.37f, RainIntensity);
            if (!instant) _airTravel += wind * ((0.62f + strength * 0.81f) * dt);
            WindField.Advance(wind, strength, instant ? 0f : dt);
            Shader.SetGlobalVector(TravelId, new Vector4(_airTravel.x, _airTravel.y, 0f, 0f));
            Shader.SetGlobalVector(WindId, new Vector4(wind.x, wind.y, strength, gust));
            Shader.SetGlobalFloat(WetId, Wetness);
            Shader.SetGlobalFloat(FlashId, _flash);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = zenith;
            RenderSettings.ambientEquatorColor = horizon;
            RenderSettings.ambientGroundColor = gray * 0.4f;

            Color Sky(Color night, Color edge, Color noon) =>
                Color.Lerp(Color.Lerp(night, edge, Ease(-0.32f, 0.0f, SunHeight)), noon, high);
        }

        private static float Ease(float start, float end, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        private static Color Opaque(Color c) => new(c.r, c.g, c.b, 1f);
    }
}
