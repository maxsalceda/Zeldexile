using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>Secondary motion on the existing Meshy hair. The exposed ends bend while
    /// roots, face and ears follow the skinned head. All distances in the fit are atlas mm.</summary>
    [DefaultExecutionOrder(1200)]
    public sealed class HeroLocks : MonoBehaviour
    {
        private static readonly int Wet = Shader.PropertyToID("_ZxWetness");
        private static readonly int Wind = Shader.PropertyToID("_ZxWind");

        // Each patch has its own lever arm at the exposed tips. In particular, the
        // fringe and nape move in opposite directions when the hero turns his head.
        private enum Patch { Nape, Fringe, Crown, Left, Right }

        internal struct Strand
        {
            public Vector3 Arm;
            public float Frequency;
            private Vector3 _velocity, _offset, _rate;

            public void Reset()
            {
                _velocity = _offset = _rate = Vector3.zero;
            }

            // Integrate the damped spring in world space. The exact underdamped
            // solution avoids a stiffer or more jittery fringe at low frame rates.
            public Vector3 Follow(Vector3 velocity, Vector3 air, float gust, float wet, float dt, bool warm)
            {
                var flow = air - velocity;
                var stream = new Vector2(flow.x, flow.z).magnitude;
                flow.y += stream * (0.31f + 0.32f * gust);
                var target = flow * (0.113f - 0.045f * wet) + Vector3.down * (wet * 0.48f);
                target = Vector3.ClampMagnitude(target, 0.88f);
                if (warm) _rate -= Vector3.ClampMagnitude(velocity - _velocity, 5.5f) * 5.4f;
                _velocity = velocity;

                float drag = Frequency * (0.56f + 0.33f * wet);
                float k = Frequency * Frequency;
                float w = Mathf.Sqrt(k - drag * drag);
                float decay = Mathf.Exp(-drag * dt);
                float cs = Mathf.Cos(w * dt) * decay;
                float sn = Mathf.Sin(w * dt) * decay / w;
                var gap = _offset - target;
                _offset = target + gap * (cs + drag * sn) + _rate * sn;
                _rate = _rate * (cs - drag * sn) - gap * (k * sn);
                if (_offset.sqrMagnitude > 1f)
                {
                    _offset.Normalize();
                    _rate -= _offset * Mathf.Max(0f, Vector3.Dot(_offset, _rate));
                }
                return _offset;
            }
        }

        private SkinnedMeshRenderer _skin;
        private Mesh _owned;
        private Transform _head;
        private CharacterAnimator _actor;
        private float _immersion;
        private int _first;
        private bool _sampled, _warm;
        private Quaternion _lastRotation;
        private Vector3 _lastPosition;
        private Strand[] _locks;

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

            // Convert through the repaired bind pose. The FBX lateral axis may
            // be mirrored relative to the standing joints.
            var toHead = rig.Head.worldToLocalMatrix * bones[head].localToWorldMatrix * binds[head];
            var toMesh = toHead.inverse;
            var bounds = source.bounds;
            var mm = 1640f / bounds.size.y;
            var origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var vertices = source.vertices;
            var portrait = new Vector3[vertices.Length];
            var right = toMesh.MultiplyVector(Vector3.right).normalized / mm;
            var up = toMesh.MultiplyVector(Vector3.up).normalized / mm;
            var forward = toMesh.MultiplyVector(Vector3.forward).normalized / mm;
            var mirror = Mathf.Sign(right.x);
            var part = 0f;
            for (var i = 0; i < vertices.Length; i++)
            {
                // Keep the undeformed rest coordinates for the painted facial
                // features, even across UV islands and split normals.
                var p = portrait[i] = (vertices[i] - origin) * mm;
                if (p.y > 1493f && p.y < 1501f && p.z > 57f && Mathf.Abs(p.x) < 20f)
                    part += p.x;
            }
            float partSign = Mathf.Sign(part);
            float tipX = partSign * 8f;
            // The source has two disconnected scraps beyond the silhouette.
            // Tuck the entire islands under the hair without editing the FBX,
            // changing the topology, or depending on imported vertex indices.
            var looseNape = new Vector3(-partSign * 20.5f, 1484.4f, -134.8f);
            var looseTemple = new Vector3(-partSign * 96.7f, 1523.8f, -87.8f);
            for (var i = 0; i < vertices.Length; i++)
            {
                var p = portrait[i];
                // A thin strip of the import hangs from one earlobe. Fold it
                // up inside the lobe so it doesn't cut a line across the neck.
                if (p.x*partSign > 52f && p.x*partSign < 63f && p.y > 1433f && p.y < 1453f
                    && p.z > -22f && p.z < -10f)
                {
                    var lobe = new Vector3(partSign*55f,1456f,-18f);
                    vertices[i] += (lobe-p)*(0.97f*Ramp(p.y,1453f,1448f)/mm);
                }
                if (p.y < 1477f) continue;
                if ((p - looseNape).sqrMagnitude < 6f * 6f)
                    vertices[i] += Vector3.forward * (22f / mm);
                else if ((p - looseTemple).sqrMagnitude < 8f * 8f)
                    vertices[i] += new Vector3(partSign * 28f, 0f, 20f) / mm;
                if (p.y < 1488f || p.z < 34f) continue;
                // Leave the central point long, but lift both edges away from
                // the eyebrows, including the small lock beside the part.
                float fringe = Mask(Patch.Fringe, p);
                float tip = fringe * Ramp(Mathf.Abs(p.x), 34f, 15f);
                float middle = Ramp(Mathf.Abs(p.x - tipX), 11f, 1f);
                vertices[i] += new Vector3((tipX - p.x) * 0.32f * tip,
                    3.4f * (fringe - tip * middle), 1.4f * fringe) / mm;
            }

            // Bindposes and textures are shared. Only this actor owns the copy.
            var copy = Instantiate(source);
            copy.name = source.name;
            var normals = source.normals;
            if (normals.Length == vertices.Length)
            {
                HeroFaceMesh.ShapeProfile(vertices, normals, portrait, mm);
                copy.normals = normals;
            }
            copy.vertices = vertices;
            copy.SetUVs(2, portrait);
            var first = source.blendShapeCount;
            var oldWeights = new float[first];
            for (var i = 0; i < first; i++) oldWeights[i] = skin.GetBlendShapeWeight(i);
            var strands = new Strand[5];
            // Reuse the three dense buffers. Unity copies them into each sparse
            // shape at creation time. No per-vertex work runs during animation.
            var side = new Vector3[vertices.Length];
            var lift = new Vector3[vertices.Length];
            var trail = new Vector3[vertices.Length];
            void Bend(Patch patch, string label, float omega, Vector3 reach)
            {
                Vector3 arm = Vector3.zero;
                float total = 0f;
                for (var i = 0; i < vertices.Length; i++)
                {
                    var p = portrait[i];
                    if (p.y < 1424f) continue;
                    p.x *= mirror;
                    float w = Mask(patch, p);
                    // Let the fringe run tangentially along the curved forehead.
                    var lateral = patch == Patch.Fringe ? right - forward * (0.0092f * p.x) : right;
                    side[i] = lateral * (reach.x * w);
                    lift[i] = up * (reach.y * w);
                    trail[i] = forward * (reach.z * w);
                    if (w <= 0f) continue;
                    arm += toHead.MultiplyPoint3x4(vertices[i]) * (w * w);
                    total += w * w;
                }
                strands[(int)patch] = new Strand { Arm = arm / Mathf.Max(0.001f, total), Frequency = omega };
                copy.AddBlendShapeFrame(label + "Side", 100f, side, null, null);
                copy.AddBlendShapeFrame(label + "Lift", 100f, lift, null, null);
                copy.AddBlendShapeFrame(label + "Trail", 100f, trail, null, null);
            }
            Bend(Patch.Nape, "Locks", 18f, new Vector3(11f, 10f, 7.5f));
            Bend(Patch.Fringe, "Fringe", 24f, new Vector3(4.8f, 3.8f, 3.4f));
            Bend(Patch.Crown, "Crown", 27f, new Vector3(9f, 3.5f, 10f));
            Bend(Patch.Left, "TempleL", 21f, new Vector3(5.5f, 10.5f, 11f));
            Bend(Patch.Right, "TempleR", 23f, new Vector3(5.5f, 10.5f, 11f));
            HeroExpression.FitJaw(copy, portrait, mm * 0.001f);

            skin.sharedMesh = copy;
            for (var i = 0; i < first; i++) skin.SetBlendShapeWeight(i, oldWeights[i]);
            var driver = skin.gameObject.AddComponent<HeroLocks>();
            driver._owned = copy;
            driver._skin = skin;
            driver._head = rig.Head;
            driver._first = first;
            driver._locks = strands;
        }

        private static float Ramp(float value, float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        private static float Mask(Patch patch, Vector3 p)
        {
            switch (patch)
            {
                case Patch.Fringe:
                    // Same curved hairline as Forelock in ToonOutlineTextured.
                    float depth = p.z - (52.6f - 0.0046f * p.x * p.x);
                    return Ramp(depth, 0f, 7.8f) * Ramp(Mathf.Abs(p.x), 63f, 43f)
                        * Ramp(p.y, 1488f, 1493f) * Ramp(p.y, 1549f, 1496f);
                case Patch.Nape:
                    return Ramp(-p.z, 99f, 138f) * Ramp(p.y, 1424f, 1454f) * Ramp(p.y, 1584f, 1511f);
                case Patch.Crown:
                    return Ramp(p.y, 1586f, 1635f);
                default:
                    var side = patch == Patch.Left ? -p.x : p.x;
                    return Ramp(side, 76f, 105f) * Ramp(p.y, 1464f, 1487f) * Ramp(p.y, 1581f, 1542f);
            }
        }

        private void Start() => _actor = GetComponentInParent<CharacterAnimator>();

        private void OnDestroy()
        {
            if (_owned != null) Destroy(_owned);
        }

        private void OnDisable() => _sampled = false;

        private void LateUpdate()
        {
            if (_head == null || _skin == null || _skin.sharedMesh != _owned) return;
            var dt = Time.deltaTime;
            if (dt <= 0f) return;
            var position = _head.position;
            var rotation = _head.rotation;
            var travel = position - _lastPosition;
            var previous = _lastRotation;
            _lastPosition = position;
            _lastRotation = rotation;
            if (!_sampled || dt > 0.14f || travel.magnitude > 0.5f + 24f * dt ||
                Mathf.Abs(Quaternion.Dot(previous, rotation)) < 0.62f)
            {
                _sampled = true;
                _warm = false;
                for (int i = 0; i < _locks.Length; i++)
                {
                    _locks[i].Reset();
                    Write(i, Vector3.zero);
                }
                return;
            }

            var wind = Shader.GetGlobalVector(Wind);
            var air = new Vector3(wind.x, 0f, wind.y) * (wind.z * (2.1f + wind.w));
            // Swimming saturates the locks quickly. Water still weighs them
            // down on the bank, even on a dry day.
            bool immersed = _actor != null && _actor.Source?.Locomotion == Locomotion.Swimming;
            // Under the surface there is no wind: the hair drifts up and sways with the water.
            if (immersed && _actor.Source is Player.PlayerMotor { Diving: true })
                air = new Vector3(Mathf.Sin(Time.time * 0.7f) * 0.9f, 9f, Mathf.Cos(Time.time * 0.53f) * 0.4f);
            _immersion = Mathf.MoveTowards(_immersion, immersed ? 1f : 0f, dt * (immersed ? 3.6f : 0.08f));
            float wet = Mathf.Max(_immersion, Mathf.Clamp01(Shader.GetGlobalFloat(Wet)));
            var inverse = Quaternion.Inverse(rotation);
            for (int i = 0; i < _locks.Length; i++)
            {
                var arm = _locks[i].Arm;
                var velocity = (travel + (rotation * arm - previous * arm)) / dt;
                // Turbulence is coherent across the head and only acts in moving air.
                var ripple = Mathf.PerlinNoise(Time.time * 3.4f + position.x * 0.2f,
                    7.1f + i * 0.33f + position.z * 0.21f) * 2f - 1f;
                var local = inverse * _locks[i].Follow(velocity, air, ripple, wet, dt, _warm);
                if (i == (int)Patch.Fringe)
                {
                    // A headwind lifts the fringe instead of pushing it through the face.
                    local.y = Mathf.Max(-0.26f, local.y + 0.29f * Mathf.Max(0f, -local.z));
                    local.z = Mathf.Max(-0.25f, local.z);
                }
                else if (i == (int)Patch.Nape) local.z = Mathf.Min(0.58f, local.z);
                Write(i, Vector3.ClampMagnitude(local, 1f));
            }
            _warm = true;
        }

        private void Write(int index, Vector3 value)
        {
            var first = _first + index * 3;
            _skin.SetBlendShapeWeight(first, value.x * 100f);
            _skin.SetBlendShapeWeight(first + 1, value.y * 100f);
            _skin.SetBlendShapeWeight(first + 2, value.z * 100f);
        }
    }
}
