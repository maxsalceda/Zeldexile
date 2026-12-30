using UnityEngine;
using Zeldexile.Gameplay;
using Zeldexile.World.Atmosphere;
using UnityEngine.Rendering;

namespace Zeldexile.World.Region
{
    /// <summary>Presentation of the camp in the valley. The fire's interaction
    /// sphere, temperature and cooking range remain under gameplay control.</summary>
    public static class CampfireLook
    {
        internal static readonly (float du, float dv, float yaw)[] Seats = { (2.6f, 0.4f, 80f), (-0.6f, 2.7f, 175f) };

        /// <param name="underground">A fire no daylight reaches burns as bright at noon as at midnight.</param>
        public static int Build(Transform fire, RegionWorld world, RegionWorld wild = null, System.Func<Vector3, float> floor = null,
            bool underground = false)
        {
            var model = new CampCraft(world, fire.position) { Wild = wild, Floor = floor };
            model.Hearth();
            if (world != null) model.Shelter();
            model.Air();
            var look = fire.gameObject.AddComponent<Firelight>();
            look.Underground = underground;
            look.Material = new Material(Shader.Find("Zeldexile/Camp")) { name = "Lona, cobre e brasa" };
            look.AirMaterial = new Material(Shader.Find("Zeldexile/CampAir")) { name = "Calor e sombras de contato" };
            look.Camp = Mount(fire, model.Solid, look.Material, "Pouso dos viajantes", true);
            look.Flame = Mount(fire, model.Flames, FireLook.Flames, "Labaredas", false);
            look.Glow = Mount(fire, model.Haze, look.AirMaterial, "Halo das brasas", false);
            look.Fire = Lamp(fire, "Luz da fogueira", Vector3.up * 0.57f, 6.5f, new Color(1f, 0.52f, 0.19f));
            if (world != null) look.Lantern = Lamp(fire, "Lampião do abrigo", model.LampPosition, 3.6f, new Color(1f, 0.70f, 0.33f));
            look.Sparks = Plume(fire, false);
            look.Steam = Plume(fire, true);
            if (world == null) return 0;
            Canopy = CampCraft.Canopy(fire.position);
            Shader.SetGlobalVector("_ZxCanopy", Canopy);
            Shader.SetGlobalVector("_ZxAwning", CampCraft.Dimensions);
            return model.FitColliders(fire);
        }

        internal static Vector4 Canopy { get; private set; }

        // Trace a falling drop back up to the canvas. One extra projection
        // accounts for the change of height between the ridge and an eave.
        internal static float Shelter(Vector3 point, Vector2 slant)
        {
            var top = Canopy;
            if (top.w < 0.001f || point.y >= top.y + 0.12f) return 0f;
            var d = CampCraft.Dimensions;
            float dx = point.x - top.x, dz = point.z - top.z;
            float h = top.y - point.y;
            float depth = h - top.w * Mathf.Abs((dx - h * slant.x) * d.x + (dz - h * slant.y) * d.y);
            dx -= slant.x * depth;
            dz -= slant.y * depth;
            float edge = Mathf.Min(d.z - Mathf.Abs(dx * d.x + dz * d.y), d.w - Mathf.Abs(dz * d.x - dx * d.y));
            return Mathf.SmoothStep(0f, 1f, (Mathf.Min(depth, edge) + 0.09f) / 0.19f);
        }

        private static Mesh Mount(Transform parent, StylizedTree.Builder source, Material material, string name, bool shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = StylizedTree.Finish(source, name);
            var bounds = mesh.bounds;
            bounds.Expand(0.7f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!shadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(Mathf.Clamp(mesh.bounds.size.magnitude / 300f, 0.006f, 0.04f),
                new Renderer[] { renderer }) });
            lod.RecalculateBounds();
            return mesh;
        }

        private static Light Lamp(Transform parent, string name, Vector3 where, float range, Color color)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = where;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }

        private sealed class Firelight : MonoBehaviour
        {
            internal Light Fire, Lantern;
            internal bool Underground;
            internal ParticleSystem Steam, Sparks;

            private static void Blow(ParticleSystem plume, Vector4 wind, float scale)
            {
                var drift = plume.velocityOverLifetime;
                drift.x = wind.x * scale;
                drift.z = wind.y * scale;
            }
            internal Mesh Camp, Flame, Glow;
            internal Material Material, AirMaterial;

            private void Update()
            {
                var wind = WindField.At(transform.position);
                Blow(Steam, wind, 0.43f * wind.z + 0.21f * wind.w);
                Blow(Sparks, wind, 0.28f * wind.z + 0.13f * wind.w);
                var sky = AtmosphereController.Current;
                float night = Underground ? 1f : sky == null ? 0f : Mathf.InverseLerp(0.28f, -0.08f, sky.SunHeight);
                float pulse = Mathf.PerlinNoise(Time.time * 5f, 0.33f);
                Fire.intensity = Mathf.Lerp(0.17f, 1.84f, night) * (0.77f + pulse * 0.50f);
                if (Lantern != null) Lantern.intensity = night * (1.12f + 0.11f * Mathf.Sin(Time.time * 3f));
            }

            private void OnDestroy()
            {
                if (Canopy == CampCraft.Canopy(transform.position))
                {
                    Canopy = Vector4.zero;
                    Shader.SetGlobalVector("_ZxCanopy", Vector4.zero);
                }
                if (Camp != null) Destroy(Camp);
                if (Flame != null) Destroy(Flame);
                if (Glow != null) Destroy(Glow);
                if (Material != null) Destroy(Material);
                if (AirMaterial != null) Destroy(AirMaterial);
            }
        }

        internal static ParticleSystem Plume(Transform parent, bool steam)
        {
            var go = new GameObject(steam ? "Vapor do caldo" : "Fagulhas");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * (steam ? 0.95f : 0.32f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.72f, steam ? 1.42f : 1.19f);
            main.startSpeed = steam ? new ParticleSystem.MinMaxCurve(0.32f, 0.58f) : new ParticleSystem.MinMaxCurve(0.74f, 1.66f);
            main.startSize = steam ? new ParticleSystem.MinMaxCurve(0.20f, 0.40f) : new ParticleSystem.MinMaxCurve(0.013f, 0.038f);
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = steam ? 12f : 21f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = steam ? 14f : 21f;
            shape.radius = steam ? 0.145f : 0.32f;
            shape.radiusThickness = steam ? 1f : 0.12f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, steam ? 0.5f : 1f, 1f, steam ? 1.44f : 0.22f));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            var a = steam ? new Color(1f, 0.94f, 0.83f) : new Color(1f, 0.99f, 0.52f);
            var b = steam ? new Color(0.91f, 0.94f, 1f) : new Color(1f, 0.22f, 0.03f);
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(steam ? 0.36f : 1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (steam) FireLook.Smoke(ps);
            var drift = ps.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            ps.Play();
            return ps;
        }
    }
}
