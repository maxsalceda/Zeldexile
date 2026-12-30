using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Kaya's hair answers to how he moves, to the wind, to the rain and to the water: eight bones inside the locks
    /// (fringe, temples, nape and top, kaya_rig.json "mechas"), each a damped spring. The roots stay on the head, the
    /// skin weights grow toward the tips (Tools/Kaya/kaya_cabelo.py). Runs after <see cref="KayaRig"/>, on the pose the
    /// head ended up in.
    /// </summary>
    [DefaultExecutionOrder(1205)]
    public sealed class KayaHair : MonoBehaviour
    {
        private static readonly int Wet = Shader.PropertyToID("_ZxWetness");
        private static readonly int Wind = Shader.PropertyToID("_ZxWind");

        /// <summary>How far a lock swings with the spring at its end: the tangent of the angle.</summary>
        private const float Reach = 0.24f;

        private enum Place { Fringe, Temple, Nape, Top }

        private sealed class Lock
        {
            public Transform Bone;
            public Quaternion Rest;
            public Place Place;
            /// <summary>-1 on his left, 1 on his right, 0 in the middle.</summary>
            public float Side;
            /// <summary>Which way it hangs, in the head's upright axes (x to his right, y up, z ahead).</summary>
            public Vector3 Hang;
            public HeroLocks.Strand Spring;
        }

        private Transform _head;
        /// <summary>From the head's upright axes to the head bone's own.</summary>
        private Quaternion _upright = Quaternion.identity;
        private Lock[] _locks = new Lock[0];
        private CharacterAnimator _actor;
        private float _immersion;
        private bool _sampled, _warm;
        private Quaternion _lastTurn;
        private Vector3 _lastPlace;

        public int Count => _locks.Length;

        /// <summary>Wind of a photograph, m/s in the world, on top of the weather's.</summary>
        internal Vector3 Blow;

        /// <summary>The widest swing of any lock now, in degrees.</summary>
        public float Swing { get; private set; }

        /// <summary>Reads the locks at the bind pose, with the visual standing at the origin and facing +Z.</summary>
        internal static KayaHair Fit(GameObject owner, KayaRig rig, string[] names)
        {
            if (names == null || names.Length == 0 || !rig.Bones.TryGetValue("Head", out var head)) return null;
            var hair = owner.AddComponent<KayaHair>();
            hair._head = head;
            hair._upright = Quaternion.Inverse(head.rotation);
            var found = new System.Collections.Generic.List<Lock>();
            foreach (var name in names)
            {
                if (!rig.Bones.TryGetValue(name, out var bone))
                {
                    Debug.LogError(rig.Hero.Name + ": falta o osso de cabelo " + name + ".");
                    continue;
                }

                var place = name.Contains("Franja") ? Place.Fringe : name.Contains("Tempora") ? Place.Temple : name.Contains("Nuca") ? Place.Nape : Place.Top;
                var hang = place switch
                {
                    Place.Fringe => new Vector3(0f, -1f, 0.10f),
                    Place.Nape => new Vector3(0f, -1f, -0.25f),
                    Place.Top => new Vector3(0f, 0.35f, -1f),
                    _ => Vector3.down,
                };
                found.Add(new Lock
                {
                    Bone = bone, Rest = bone.localRotation, Place = place, Hang = hang.normalized,
                    Side = name.EndsWith("E") ? -1f : name.EndsWith("D") ? 1f : 0f,
                    Spring = new HeroLocks.Strand
                    {
                        Arm = Quaternion.Inverse(hair._upright) * (bone.localPosition * head.lossyScale.x) + hang.normalized * 0.05f,
                        // The short locks of the fringe answer faster than the heavy ones of the nape; no two in step.
                        Frequency = (place == Place.Fringe ? 23f : place == Place.Temple ? 20f : place == Place.Nape ? 17f : 26f) + found.Count % 3 * 0.9f,
                    },
                });
            }

            hair._locks = found.ToArray();
            return hair;
        }

        private void Start() => _actor = GetComponentInParent<CharacterAnimator>();

        private void OnDisable() => _sampled = false;

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (_head == null || dt <= 0f) return;
            var place = _head.position;
            var turn = _head.rotation * _upright;
            var travel = place - _lastPlace;
            var previous = _lastTurn;
            _lastPlace = place;
            _lastTurn = turn;
            // A jump of the camera's subject (a door, a bed, a loaded journey) is not a gust.
            if (!_sampled || dt > 0.14f || travel.magnitude > 0.5f + 24f * dt || Mathf.Abs(Quaternion.Dot(previous, turn)) < 0.62f)
            {
                _sampled = true;
                _warm = false;
                foreach (var l in _locks)
                {
                    l.Spring.Reset();
                    l.Bone.localRotation = l.Rest;
                }

                Swing = 0f;
                return;
            }

            var wind = World.Atmosphere.WindField.At(transform.position);
            var air = new Vector3(wind.x, 0f, wind.y) * (wind.z * (2.1f + wind.w));
            var swims = _actor != null && _actor.Source != null && _actor.Source.Locomotion == Locomotion.Swimming;
            // Under the surface there is no wind: the hair drifts up and sways with the water.
            if (swims && _actor.Source is PlayerMotor { Diving: true })
                air = new Vector3(Mathf.Sin(Time.time * 0.7f) * 0.9f, 9f, Mathf.Cos(Time.time * 0.53f) * 0.4f);
            air += Blow;
            _immersion = Mathf.MoveTowards(_immersion, swims ? 1f : 0f, dt * (swims ? 3.6f : 0.08f));
            var wet = Mathf.Max(_immersion, Mathf.Clamp01(Shader.GetGlobalFloat(Wet)));
            var back = Quaternion.Inverse(turn);
            var widest = 1f;
            for (var i = 0; i < _locks.Length; i++)
            {
                var l = _locks[i];
                var speed = (travel + (turn * l.Spring.Arm - previous * l.Spring.Arm)) / dt;
                var gust = Mathf.PerlinNoise(Time.time * 3.4f + place.x * 0.2f, 7.1f + i * 0.33f + place.z * 0.21f) * 2f - 1f;
                var bend = Within(l, back * l.Spring.Follow(speed, air, gust, wet, dt, _warm));
                var to = (l.Hang + bend * Reach).normalized;
                widest = Mathf.Min(widest, Vector3.Dot(l.Hang, to));
                var swing = Quaternion.FromToRotation(l.Hang, to);
                l.Bone.localRotation = _upright * swing * Quaternion.Inverse(_upright) * l.Rest;
            }

            Swing = Mathf.Acos(Mathf.Clamp(widest, -1f, 1f)) * Mathf.Rad2Deg;
            _warm = true;
        }

        /// <summary>The head is solid: a lock may leave it, but only gives a little toward it.</summary>
        private static Vector3 Within(Lock l, Vector3 bend)
        {
            switch (l.Place)
            {
                case Place.Fringe:
                    // A headwind lifts the fringe instead of pushing it through the forehead.
                    bend.y = Mathf.Max(-0.26f, bend.y + 0.29f * Mathf.Max(0f, -bend.z));
                    bend.z = Mathf.Max(-0.12f, bend.z);
                    break;
                case Place.Temple:
                    bend.x = l.Side < 0f ? Mathf.Min(0.12f, bend.x) : Mathf.Max(-0.12f, bend.x);
                    // A gust from behind stops short of drawing it across the eye.
                    bend.z = Mathf.Min(0.34f, bend.z);
                    break;
                case Place.Nape:
                    bend.z = Mathf.Min(0.12f, bend.z);
                    bend.x = Mathf.Clamp(bend.x, l.Side > 0f ? -0.4f : -0.8f, l.Side < 0f ? 0.4f : 0.8f);
                    break;
                default:
                    bend.y = Mathf.Max(-0.15f, bend.y);
                    break;
            }

            return Vector3.ClampMagnitude(bend, 1f);
        }
    }
}
