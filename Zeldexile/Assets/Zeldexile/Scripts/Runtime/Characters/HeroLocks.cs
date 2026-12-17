using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>Small elastic deflections of the exposed tips on the Meshy hero.
    /// The driver only writes weights. Skinning still carries the hair with the skull.</summary>
    [DefaultExecutionOrder(1200)]
    public sealed class HeroLocks : MonoBehaviour
    {
        private static readonly int Wet = Shader.PropertyToID("_ZxWetness");
        private static readonly int Wind = Shader.PropertyToID("_ZxWind");
        private SkinnedMeshRenderer _skin;
        private Mesh _owned;
        private Transform _head;
        private int _first;
        private bool _sampled;
        private Quaternion _lastRotation = Quaternion.identity;
        private Vector3 _lastPosition, _lastVelocity, _offset, _rate;

        public static void Fit(CharacterRig rig, SkinnedMeshRenderer skin)
        {
            if (rig == null || rig.Head == null || skin == null || skin.GetComponent<HeroLocks>() != null) return;
            var source = skin.sharedMesh;
            if (source == null || !source.isReadable || source.bounds.size.y < 1e-5f) return;
            var bones = skin.bones;
            var binds = source.bindposes;
            var head = -1;
            for (var i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                var name = bones[i].name;
                if (name.Substring(name.LastIndexOf(':') + 1) != "Head") continue;
                head = i;
                break;
            }
            if (head < 0 || head >= binds.Length) return;

            // Convert directions back through the repaired bind pose. The imported
            // mesh's lateral axis may be mirrored relative to the straightened rig.
            var toMesh = (rig.Head.worldToLocalMatrix * bones[head].localToWorldMatrix * binds[head]).inverse;
            var bounds = source.bounds;
            var scale = 1.64f / bounds.size.y;
            var origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var vertices = source.vertices;
            var portrait = new Vector3[vertices.Length];
            var side = new Vector3[vertices.Length];
            var lift = new Vector3[vertices.Length];
            var trail = new Vector3[vertices.Length];
            var amount = 0.0064f / scale;
            var right = toMesh.MultiplyVector(Vector3.right).normalized * amount;
            var up = toMesh.MultiplyVector(Vector3.up).normalized * amount;
            var forward = toMesh.MultiplyVector(Vector3.forward).normalized * amount;
            // Infer which side the part falls on, even with mirrored FBX axes.
            var part = 0f;
            foreach (var vertex in vertices)
            {
                var p = (vertex - origin) * scale;
                if (p.y > 1.493f && p.y < 1.501f && p.z > 0.057f && Mathf.Abs(p.x) < 0.02f)
                    part += p.x;
            }
            var positionSign = Mathf.Sign(part);
            var count = 0;
            for (var i = 0; i < vertices.Length; i++)
            {
                // Position alone defines the falloff, including across UV/normal splits.
                // The tips in front of the forehead clear the skin by over 5 mm.
                var p = (vertices[i] - origin) * scale;
                // Rest-space coordinates in mm distinguish the front locks from the
                // skin behind them even where the original painting bridges both.
                portrait[i] = p * 1000f;
                if (p.y < 1.427f) continue;
                var tuft = Ramp(p.y, 1.598f, 1.618f);
                var lockSide = Ramp(Mathf.Abs(p.x), 0.085f, 0.099f) *
                               Ramp(p.y, 1.460f, 1.474f) * Ramp(p.y, 1.575f, 1.559f);
                var nape = Ramp(-p.z, 0.112f, 0.131f) *
                           Ramp(p.y, 1.427f, 1.441f) * Ramp(p.y, 1.563f, 1.547f);
                var fringe = Ramp(p.z, 0.052f, 0.058f) * Ramp(p.y, 1.525f, 1.495f) * Ramp(p.y, 1.477f, 1.491f);
                var tip = fringe * Ramp(Mathf.Abs(p.x), 0.034f, 0.015f);
                // Narrow the blunt end of the central bang on the actor's copy.
                if (tip > 0f)
                {
                    var end = positionSign * 0.008f;
                    vertices[i] += new Vector3((end - p.x) * 0.39f, -0.003f, 0f) * (tip / scale);
                }
                var mask = Mathf.Max(Mathf.Max(tuft, fringe * 0.58f), Mathf.Max(lockSide, nape));
                if (mask <= 0f) continue;
                count++;
                // Slide along the outer locks rather than inflating the whole head.
                side[i] = right * (mask * (1f - 0.46f * lockSide));
                lift[i] = up * (mask * (1f - 0.38f * tuft));
                trail[i] = forward * (mask * (1f - 0.48f * nape));
            }
            if (count == 0) return;

            // RepairBindposes can share a mesh between actors. Leave that cache and
            // any face shapes intact, and dispose only the copy owned by this actor.
            var copy = Instantiate(source);
            copy.name = source.name;
            copy.vertices = vertices;
            copy.SetUVs(2, portrait);
            var first = source.blendShapeCount;
            var oldWeights = new float[first];
            for (var i = 0; i < first; i++) oldWeights[i] = skin.GetBlendShapeWeight(i);
            copy.AddBlendShapeFrame("LocksSide", 100f, side, null, null);
            copy.AddBlendShapeFrame("LocksLift", 100f, lift, null, null);
            copy.AddBlendShapeFrame("LocksTrail", 100f, trail, null, null);
            skin.sharedMesh = copy;
            for (var i = 0; i < first; i++) skin.SetBlendShapeWeight(i, oldWeights[i]);
            var driver = skin.gameObject.AddComponent<HeroLocks>();
            driver._owned = copy;
            driver._skin = skin;
            driver._head = rig.Head;
            driver._first = first;
        }

        private static float Ramp(float value, float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        private void OnDestroy()
        {
            if (_owned != null) Destroy(_owned);
        }

        private void OnDisable() => _sampled = false;

        private void LateUpdate()
        {
            if (_head == null || _skin == null) return;
            var dt = Time.deltaTime;
            var position = _head.position;
            var rotation = _head.rotation;
            var travel = position - _lastPosition;
            var turn = Quaternion.Inverse(_lastRotation) * rotation;
            _lastPosition = position;
            _lastRotation = rotation;
            if (!_sampled || dt <= 0f || dt > 0.14f || travel.sqrMagnitude > 1f)
            {
                _sampled = true;
                _lastVelocity = Vector3.zero;
                _rate = Vector3.zero;
                return;
            }

            var velocity = travel / dt;
            var inverse = Quaternion.Inverse(rotation);
            var kick = inverse * (velocity - _lastVelocity);
            _lastVelocity = velocity;
            // Shortest signed angular velocity in head space. Yaw displaces the nape
            // opposite to the turn, while pitching the head leads the tuft.
            var spin = new Vector3(turn.x, turn.y, turn.z) * ((turn.w >= 0f ? 2f : -2f) / dt);
            var wind = Shader.GetGlobalVector(Wind);
            var wave = Mathf.Sin(Time.time * 3.7f + position.x * 0.63f + position.z * 0.35f);
            var air = new Vector3(wind.x, 0.15f * wave, wind.y) * (wind.z * (1.6f + wave * 0.74f + wind.w));
            var target = inverse * (air - velocity) * 0.088f;
            target += new Vector3(spin.y * 0.105f + spin.z * 0.08f, -spin.x * 0.042f, -spin.x * 0.08f);
            float wet = Shader.GetGlobalFloat(Wet);
            // Heavier strands cling together and hang towards world down.
            target = target * (1f - wet * 0.29f) + inverse * Vector3.down * (wet * 0.56f);
            target = Vector3.ClampMagnitude(target, 0.93f);

            _rate -= Vector3.ClampMagnitude(kick, 6f) * 5.1f;
            var steps = Mathf.CeilToInt(dt * 120f);
            var h = dt / steps;
            for (var i = 0; i < steps; i++)
            {
                _rate += ((target - _offset) * 441f - _rate * (23f + 9f * wet)) * h;
                _offset = Vector3.ClampMagnitude(_offset + _rate * h, 1f);
            }
            // This project allows negative blend weights. A single signed channel
            // per axis covers both directions without doubling the shape buffers.
            _skin.SetBlendShapeWeight(_first, _offset.x * 100f);
            _skin.SetBlendShapeWeight(_first + 1, _offset.y * 100f);
            _skin.SetBlendShapeWeight(_first + 2, _offset.z * 100f);
        }
    }
}
