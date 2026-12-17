using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.World
{
    /// <summary>Visual reactions shared by the terrain, weather and combat.</summary>
    public static class Effects
    {
        public static GameObject Flames(Transform parent, float topY) =>
            ThermalEffects.Flames(parent, topY);

        public static void UpdraftColumn(Transform parent, float radius, float height) =>
            ThermalEffects.UpdraftColumn(parent, radius, height);

        public static void Flash(Vector3 position, float radius, Color color)
        {
            var element = color == Palette.ForElement(Element.Lightning) ? Element.Lightning : Element.None;
            ElementEchoes.Area(position, radius, color, element);
        }

        public static void Arc(Vector3 from, Vector3 to) => ElementEchoes.Chain(from, to);

        public static GameObject Primitive(PrimitiveType type, Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (parent != null) go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }
    }

    /// <summary>Draws impact flashes and lightning arcs for every resolved impact.</summary>
    public sealed class EffectsPresenter : MonoBehaviour
    {
        private void OnEnable()
        {
            ImpactResolver.Resolved += OnResolved;
            ImpactResolver.Chained += Effects.Arc;
        }

        private void OnDisable()
        {
            ImpactResolver.Resolved -= OnResolved;
            ImpactResolver.Chained -= Effects.Arc;
        }

        private static void OnResolved(ElementalImpact impact)
        {
            if (impact.SkipSurfaces || impact.Radius <= 0f) return;
            ElementEchoes.Area(impact.Position, impact.Radius, Palette.ForElement(impact.Element),
                impact.Element, impact.Direction);
        }
    }
}
