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

        public static int Build(Transform fire, RegionWorld world)
        {
            var model = new CampCraft(world, fire.position);
            model.Hearth();
            model.Shelter();
            model.Air();
            var look = fire.gameObject.AddComponent<Firelight>();
            look.Material = new Material(Shader.Find("Zeldexile/Camp")) { name = "Lona, cobre e brasa" };
            look.AirMaterial = new Material(Shader.Find("Zeldexile/CampAir")) { name = "Calor e sombras de contato" };
            look.Camp = Mount(fire, model.Solid, look.Material, "Pouso dos viajantes", true);
            look.Flame = Mount(fire, model.Flames, look.Material, "Labaredas", false);
            look.Glow = Mount(fire, model.Haze, look.AirMaterial, "Halo das brasas", false);
            look.Fire = Lamp(fire, "Luz da fogueira", Vector3.up * 0.57f, 6.5f, new Color(1f, 0.52f, 0.19f));
            look.Lantern = Lamp(fire, "Lampião do abrigo", model.LampPosition, 3.6f, new Color(1f, 0.70f, 0.33f));
            Plume(fire, false);
            Plume(fire, true);
            return model.FitColliders(fire);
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
            internal Mesh Camp, Flame, Glow;
            internal Material Material, AirMaterial;

            private void Update()
            {
                var sky = AtmosphereController.Current;
                float night = sky == null ? 0f : Mathf.InverseLerp(0.28f, -0.08f, sky.SunHeight);
                float pulse = Mathf.PerlinNoise(Time.time * 5f, 0.33f);
                Fire.intensity = Mathf.Lerp(0.17f, 1.84f, night) * (0.77f + pulse * 0.50f);
                Lantern.intensity = night * (1.12f + 0.11f * Mathf.Sin(Time.time * 3f));
            }

            private void OnDestroy()
            {
                if (Camp != null) Destroy(Camp);
                if (Flame != null) Destroy(Flame);
                if (Glow != null) Destroy(Glow);
                if (Material != null) Destroy(Material);
                if (AirMaterial != null) Destroy(AirMaterial);
            }
        }

        private static void Plume(Transform parent, bool steam)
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
            main.startSize = steam ? new ParticleSystem.MinMaxCurve(0.142f, 0.31f) : new ParticleSystem.MinMaxCurve(0.013f, 0.038f);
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
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(steam ? 0.23f : 1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }
    }
}
