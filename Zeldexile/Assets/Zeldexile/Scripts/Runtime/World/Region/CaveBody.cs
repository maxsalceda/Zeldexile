using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The shade of whoever stands in the cave. No sun reaches it and its light is baked in the rock: without this a big
    /// body looks pasted on the floor. A body is a few limbs, each a line between two joints as thick as the flesh around
    /// it. Close to them Cave.shader takes from the rock the light of the air, and behind them, seen from the fire of the
    /// den, the light of that fire: the long soft shades that move over the floor and up the walls.
    /// </summary>
    [DefaultExecutionOrder(1265)]
    internal sealed class CaveBody : MonoBehaviour
    {
        /// <summary>A stretch of the body: from one joint to another (or to a point of it), and how thick it is at each end (m).</summary>
        internal readonly struct Limb
        {
            internal readonly Transform From, To;
            internal readonly Vector3 Past;
            internal readonly float Thick, Thin;

            internal Limb(Transform from, Transform to, float thick, float thin, Vector3 past = default)
            {
                From = from;
                To = to;
                Past = past;
                Thick = thick;
                Thin = thin;
            }
        }

        /// <summary>As many as Cave.shader counts.</summary>
        private const int Bodies = 6, Limbs = 14;
        /// <summary>The middle of the flames, above the floor of the den; and from how far away their light still throws a shade (m).</summary>
        private const float Flames = 0.80f, FireReach = 12f;

        private static readonly int FireId = Shader.PropertyToID("_ZxDenFire"), BodyId = Shader.PropertyToID("_ZxBody"), TakesId = Shader.PropertyToID("_ZxBodyTakes"),
            FromId = Shader.PropertyToID("_ZxLimbFrom"), ToId = Shader.PropertyToID("_ZxLimbTo");

        private static readonly Vector4[] Middle = new Vector4[Bodies], Takes = new Vector4[Bodies], Froms = new Vector4[Bodies * Limbs], Tos = new Vector4[Bodies * Limbs];
        private static int _frame = -1, _count;

        private readonly List<Limb> _limbs = new List<Limb>();
        private Transform _measure;
        private float _air;

        /// <summary>How much of the body is left: turning to dust it stops taking the light.</summary>
        internal float Solid { get; set; } = 1f;

        /// <summary>The fire of the den is lit on this floor.</summary>
        internal static void Light(Vector3 hearth) => Shader.SetGlobalVector(FireId, new Vector4(hearth.x, hearth.y + Flames, hearth.z, 1f));

        internal static void PutOut()
        {
            Shader.SetGlobalVector(FireId, Vector4.zero);
            _count = 0;
            Publish();
        }

        /// <param name="measure">Whose scale the thickness of the limbs follows: the joints of a model may carry one of their own.</param>
        /// <param name="air">How much of the light of the air it takes from the rock beside it; the hero has a shade of its own and takes none.</param>
        internal static CaveBody Attach(GameObject to, Transform measure, IEnumerable<Limb> limbs, float air)
        {
            var body = to.AddComponent<CaveBody>();
            body._measure = measure;
            body._air = air;
            foreach (var limb in limbs)
                if (limb.From != null && limb.To != null && body._limbs.Count < Limbs) body._limbs.Add(limb);
            return body;
        }

        /// <summary>The hero beside that fire throws a shade like everyone else.</summary>
        internal static void Attach(CharacterRig rig)
        {
            if (rig == null || rig.TryGetComponent<CaveBody>(out _)) return;
            Attach(rig.gameObject, rig.transform, new[]
            {
                new Limb(rig.Hips, rig.Chest, 0.15f, 0.16f), new Limb(rig.Neck, rig.Head, 0.07f, 0.12f), new Limb(rig.ArmL, rig.ArmR, 0.07f, 0.07f),
                new Limb(rig.ArmL, rig.ElbowL, 0.055f, 0.045f), new Limb(rig.ElbowL, rig.WristL, 0.045f, 0.045f),
                new Limb(rig.ArmR, rig.ElbowR, 0.055f, 0.045f), new Limb(rig.ElbowR, rig.WristR, 0.045f, 0.045f),
                new Limb(rig.LegL, rig.KneeL, 0.09f, 0.06f), new Limb(rig.KneeL, rig.AnkleL, 0.06f, 0.045f), new Limb(rig.AnkleL, rig.ToesL, 0.05f, 0.04f),
                new Limb(rig.LegR, rig.KneeR, 0.09f, 0.06f), new Limb(rig.KneeR, rig.AnkleR, 0.06f, 0.045f), new Limb(rig.AnkleR, rig.ToesR, 0.05f, 0.04f)
            }, 0f);
        }

        private void LateUpdate()
        {
            if (Time.frameCount != _frame)
            {
                _frame = Time.frameCount;
                _count = 0;
            }

            var cave = CaveWorld.Current;
            if (cave == null || !cave.IsAwake || _limbs.Count == 0 || Solid <= 0f) { Publish(); return; }
            // Whoever only throws the shade of the fire has nothing to do away from it.
            var fire = 1f - Mathf.InverseLerp(FireReach * 0.75f, FireReach, Vector3.Distance(transform.position, cave.DenFire));
            if (_count >= Bodies || _air <= 0f && fire <= 0f) { Publish(); return; }

            var size = Mathf.Abs(_measure.lossyScale.y);
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            for (var i = 0; i < Limbs; i++)
            {
                var k = _count * Limbs + i;
                if (i >= _limbs.Count) { Froms[k] = Vector4.zero; continue; }
                var limb = _limbs[i];
                Vector3 a = limb.From.position, b = limb.To.TransformPoint(limb.Past);
                Froms[k] = new Vector4(a.x, a.y, a.z, limb.Thick * size);
                Tos[k] = new Vector4(b.x, b.y, b.z, limb.Thin * size);
                low = Vector3.Min(low, Vector3.Min(a, b));
                high = Vector3.Max(high, Vector3.Max(a, b));
            }

            var middle = (low + high) * 0.5f;
            var reach = 0f;
            for (var i = 0; i < _limbs.Count; i++)
            {
                var k = _count * Limbs + i;
                reach = Mathf.Max(reach, Mathf.Max(Vector3.Distance(middle, Froms[k]) + Froms[k].w, Vector3.Distance(middle, Tos[k]) + Tos[k].w));
            }

            Middle[_count] = new Vector4(middle.x, middle.y, middle.z, reach);
            Takes[_count] = new Vector4(_air * Solid, fire * Solid, 0f, 0f);
            _count++;
            Publish();
        }

        /// <summary>Everyone hands over what is known so far: the last of the frame leaves the list whole.</summary>
        private static void Publish()
        {
            for (var i = _count; i < Bodies; i++) Middle[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(BodyId, Middle);
            Shader.SetGlobalVectorArray(TakesId, Takes);
            Shader.SetGlobalVectorArray(FromId, Froms);
            Shader.SetGlobalVectorArray(ToId, Tos);
        }

        private void OnDisable()
        {
            _count = 0;
            Publish();
        }
    }
}
