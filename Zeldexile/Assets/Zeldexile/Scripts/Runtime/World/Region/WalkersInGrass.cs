using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Gameplay;
using Zeldexile.World.Village;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The creatures and the villagers around the camera, told to the grass (Grass.shader, ZxTrodden) so that it opens for
    /// them as it does for the hero, and closes behind them. FoliageRustle takes the bushes they push through from here.
    /// </summary>
    [DefaultExecutionOrder(1200)]
    internal sealed class WalkersInGrass : MonoBehaviour
    {
        private const int Most = 8;
        /// <summary>From here on (m) a walker presses less and less, down to nothing: none of them ever joins or leaves the list at once.</summary>
        private const float Whole = 24f, Far = 32f;
        private static readonly int FeetId = Shader.PropertyToID("_ZxPress");
        private static readonly int WakeId = Shader.PropertyToID("_ZxPressWake");
        private static readonly int CountId = Shader.PropertyToID("_ZxPressCount");

        internal struct Walker
        {
            internal Transform Body;
            internal Vector3 Feet, Velocity, Wake;
            internal float Radius, Gap;
            internal int Seen;
        }

        /// <summary>The ones near enough now, the nearest first.</summary>
        internal static readonly List<Walker> Near = new List<Walker>();

        private readonly Dictionary<Transform, Walker> _known = new Dictionary<Transform, Walker>();
        private readonly List<Transform> _gone = new List<Transform>();
        private readonly Vector4[] _feet = new Vector4[Most], _wakes = new Vector4[Most];
        private int _frame;

        private void OnDisable()
        {
            Near.Clear();
            _known.Clear();
            Shader.SetGlobalFloat(CountId, 0f);
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            var dt = Time.deltaTime;
            if (cam == null || dt <= 0f) return;
            var eye = cam.transform.position;
            _frame++;
            Near.Clear();
            foreach (var enemy in EnemyBrain.Active)
                if (enemy != null) Take(enemy.transform, eye, dt, enemy.TryGetComponent<CharacterController>(out var body) ? body.radius * enemy.transform.lossyScale.x : 0.4f);
            var village = VillageLife.Current;
            if (village != null)
                foreach (var person in village.People)
                    if (person != null && person.isActiveAndEnabled) Take(person.transform, eye, dt, 0.28f);

            // The offering lies on it while it is there, and leaves no bare patch by day.
            var offering = NightOffering.Current;
            if (offering != null && offering.Here) Take(offering.transform, eye, dt, 0.42f * offering.Shown);

            var herd = CorralHerd.Current;
            if (herd != null)
                foreach (var cow in herd.Cows) Take(cow.Body.transform, eye, dt, 0.42f);

            var dog = CampDog.Current;
            if (dog != null) Take(dog.transform, eye, dt, 0.24f);

            _gone.Clear();
            foreach (var pair in _known) if (pair.Value.Seen != _frame) _gone.Add(pair.Key);
            foreach (var body in _gone) _known.Remove(body);

            Near.Sort((a, b) => a.Gap.CompareTo(b.Gap));
            var count = Mathf.Min(Most, Near.Count);
            for (var i = 0; i < count; i++)
            {
                var w = Near[i];
                var here = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Whole, Far, w.Gap));
                _feet[i] = new Vector4(w.Feet.x, w.Feet.y, w.Feet.z, 0.62f + w.Radius * 1.5f);
                var trail = Vector3.ClampMagnitude(w.Wake - w.Feet, 2.1f);
                _wakes[i] = new Vector4(trail.x, 0f, trail.z, here);
            }
            if (count > 0)
            {
                Shader.SetGlobalVectorArray(FeetId, _feet);
                Shader.SetGlobalVectorArray(WakeId, _wakes);
            }
            Shader.SetGlobalFloat(CountId, count);
        }

        private void Take(Transform body, Vector3 eye, float dt, float radius)
        {
            var feet = body.position;
            var gap = (feet - eye).magnitude;
            if (gap > Far) return;
            if (!_known.TryGetValue(body, out var w) || (w.Feet - feet).sqrMagnitude > 9f)
                w = new Walker { Body = body, Feet = feet, Wake = feet };
            w.Velocity = (feet - w.Feet) / dt;
            w.Feet = feet;
            w.Wake = Vector3.Lerp(w.Wake, feet, 1f - Mathf.Exp(-3.5f * dt));
            w.Radius = radius;
            w.Gap = gap;
            w.Seen = _frame;
            _known[body] = w;
            Near.Add(w);
        }
    }
}
