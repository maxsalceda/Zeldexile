using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;

namespace Zeldexile.World
{
    /// <summary>Swimmable water. Its collider is a trigger; the top of the box is the water surface.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WaterVolume : MonoBehaviour
    {
        private static readonly List<WaterVolume> Active = new List<WaterVolume>();
        private static readonly Collider[] Buffer = new Collider[64];

        private BoxCollider _box;

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _box.isTrigger = true;
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        public float SurfaceY => _box.bounds.max.y;

        /// <summary>Set when this is the sea: it has waves of its own and an outline, not just a box.</summary>
        internal Region.SeaSurface Sea;
        /// <summary>Reach of lightning in the sea, in metres: it is too large to carry it whole.</summary>
        private const float SeaCharge = 18f;

        private Vector3 _grid;
        private float _waveHeight, _waveScale, _waveSpeed, _cell;

        // The controller sees a level plane. The visible swimmer, hands and
        // splashes follow the two triangles actually drawn by Water.shader.
        public void FollowWaves(GameObject surface, float cell)
        {
            if (surface == null || cell <= 0f || Sea != null) return;
            var material = surface.GetComponent<MeshRenderer>().sharedMaterial;
            _waveHeight = material.GetFloat("_WaveHeight");
            _waveScale = material.GetFloat("_WaveScale");
            _waveSpeed = material.GetFloat("_WaveSpeed");
            _grid = surface.transform.TransformPoint(surface.GetComponent<MeshFilter>().sharedMesh.bounds.min);
            _cell = cell;
        }

        public float HeightAt(Vector3 point)
        {
            var plane = SurfaceY;
            if (Sea != null) return plane + Sea.WaveAt(point.x, point.z);
            if (_cell <= 0f) return plane;
            var dx = (point.x - _grid.x) / _cell;
            var dz = (point.z - _grid.z) / _cell;
            var i = Mathf.Floor(dx);
            var j = Mathf.Floor(dz);
            var x = _grid.x + i * _cell;
            var z = _grid.z + j * _cell;
            var u = dx - i;
            var v = dz - j;
            var t = Time.timeSinceLevelLoad * _waveSpeed;
            float Wave(float a, float b) => Mathf.Sin(a * _waveScale + t) * Mathf.Cos(b * _waveScale * 0.8f + t * 1.3f)
                + 0.5f * Mathf.Sin((a + b) * _waveScale * 1.7f - t * 0.9f);
            var h = Wave(x, z) * (1f - Mathf.Max(u, v)) + Wave(x + _cell, z + _cell) * Mathf.Min(u, v);
            h += v > u ? Wave(x, z + _cell) * (v - u) : Wave(x + _cell, z) * (u - v);
            return plane + h * _waveHeight;
        }

        public bool Contains(Vector3 point)
        {
            var b = _box.bounds;
            return point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z &&
                   point.y >= b.min.y && point.y <= b.max.y && (Sea == null || Sea.Holds(point.x, point.z));
        }

        /// <summary>Returns the water containing the point, if any.</summary>
        public static WaterVolume At(Vector3 point)
        {
            foreach (var water in Active)
                if (water.Contains(point))
                    return water;
            return null;
        }

        /// <summary>Lightning in water hurts every creature in it.</summary>
        public void Electrify(float damage, Vector3 point)
        {
            var b = _box.bounds;
            if (Sea != null) b = new Bounds(new Vector3(point.x, SurfaceY - 3f, point.z), new Vector3(SeaCharge * 2f, 7f, SeaCharge * 2f));
            var count = Physics.OverlapBoxNonAlloc(b.center, b.extents, Buffer, Quaternion.identity, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            var hit = new HashSet<Health>();
            for (var i = 0; i < count; i++)
            {
                var health = Buffer[i].GetComponentInParent<Health>();
                if (health != null && hit.Add(health)) health.TakeDamage(damage * 1.5f, Element.Lightning);
            }

            Effects.Flash(new Vector3(b.center.x, SurfaceY, b.center.z), Mathf.Max(b.extents.x, b.extents.z),
                Palette.ForElement(Element.Lightning));
        }
    }
}
