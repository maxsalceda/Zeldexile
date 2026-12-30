using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Stands the hero on soles taller than the sandals the body was built on. The poses and the contacts of the feet are measured with
    /// those sandals, so heels went into the ground by the difference: the finished pose, gear included, goes up by it last of all, and
    /// comes back down before anything reads it for the next one.
    /// <para>
    /// In high heels (<see cref="KayaRig.Heel"/>) the feet stand on their toes too: each foot pitches at the ankle until its ball is
    /// back where it was before he went up, whatever the step was doing with it, and the toes turn back and lie as they lay. A foot
    /// that is already rolling off its toes has little left to give, so there the pitch stops at what an ankle can do.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(1380)]
    internal sealed class HeelLift : MonoBehaviour
    {
        /// <summary>How far past the pitch of the heel a foot goes at the end of a step, degrees.</summary>
        private const float Beyond = 20f;

        private sealed class Foot
        {
            public Transform Knee, Ankle, Toes;
            /// <summary>Degrees the line from the ankle to the ball falls when the sole is flat.</summary>
            public float Flat;
            public Quaternion AnkleWas, ToesWas;
        }

        private CharacterRig _rig;
        private KayaRig _kaya;
        private Transform _hips;
        private Foot[] _feet;
        private Player.PlayerMotor _motor;
        private float _built, _raised, _loose;
        private bool _pitched;
        /// <summary>The drawn shoe on the ground, for the hero whose feet are measured by it.</summary>
        private SoleFit _fit;
        /// <summary>What hangs on the back (<see cref="BackRest"/>) is no child of the hips: it goes up and down with them here.</summary>
        internal Transform Back;

        internal static void Attach(CharacterRig rig)
        {
            if (rig == null || rig.Hips == null || !rig.TryGetComponent<KayaRig>(out var kaya) || !kaya.Bones.TryGetValue("Hips", out var hips)) return;
            var lift = rig.gameObject.AddComponent<HeelLift>();
            (lift._rig, lift._kaya, lift._hips, lift._built) = (rig, kaya, hips, kaya.Sole);
            var feet = new System.Collections.Generic.List<Foot>();
            foreach (var side in new[] { "Left", "Right" })
            {
                if (!kaya.Bones.TryGetValue(side + "Leg", out var knee) || !kaya.Bones.TryGetValue(side + "Foot", out var ankle) || !kaya.Bones.TryGetValue(side + "ToeBase", out var toes)) continue;
                // He stands here as he was modelled, soles on the ground.
                feet.Add(new Foot { Knee = knee, Ankle = ankle, Toes = toes, Flat = Fall(toes.position - ankle.position, -rig.transform.up) });
            }

            lift._feet = feet.ToArray();
            if (rig.Bearing.FitsSoles) lift._fit = new SoleFit(rig, kaya);
        }

        /// <summary>How far the whole body goes up once every pose is done (m): what has to end on the ground is posed this much under it.</summary>
        internal float Raises => !isActiveAndEnabled || _kaya == null ? 0f : _fit != null ? _kaya.Sole - _built + _fitted : Mathf.Max(0f, _kaya.Sole - _built);
        /// <summary>What the drawn shoe added to it last frame.</summary>
        private float _fitted;

        private void Start() => _motor = GetComponentInParent<Player.PlayerMotor>();

        private void Update() => Undo();

        private void LateUpdate()
        {
            Undo();
            _fit?.Look(Stands, _motor != null, Time.deltaTime);
            Move(_fit != null ? _kaya.Sole - _built : Raises);
            if (_kaya.Heel > 0f) Pitch(_kaya.Heel);
            _fitted = 0f;
            if (_fit == null || !_fit.Settle(_hips, Time.deltaTime, out var by)) return;
            _rig.Hips.position += Vector3.up * by;
            if (Back != null) Back.position += Vector3.up * by;
            _raised += by;
            _fitted = by;
            // The half joints and the twists follow the legs that moved.
            _kaya.Solve();
        }

        private void OnDisable() => Undo();

        /// <summary>On his feet: not in the water, on a rock face or in the air.</summary>
        private bool Stands => _motor == null || _motor.IsGrounded && _motor.Current != Player.PlayerMotor.State.Swimming && _motor.Current != Player.PlayerMotor.State.Climbing;

        private void Undo()
        {
            _fit?.Undo();
            if (_pitched)
                foreach (var foot in _feet)
                {
                    if (foot.Ankle == null || foot.Toes == null) continue;
                    foot.Ankle.localRotation = foot.AnkleWas;
                    foot.Toes.localRotation = foot.ToesWas;
                }

            _pitched = false;
            Move(0f);
        }

        private void Move(float height)
        {
            if (Mathf.Approximately(height, _raised) || _hips == null || _rig.Hips == null) return;
            var by = Vector3.up * (height - _raised);
            _hips.position += by;
            _rig.Hips.position += by;
            if (Back != null) Back.position += by;
            _raised = height;
        }

        /// <summary>Degrees a direction falls towards <paramref name="down"/> from square to it.</summary>
        private static float Fall(Vector3 way, Vector3 down) => Mathf.Asin(Mathf.Clamp(Vector3.Dot(way.normalized, down), -1f, 1f)) * Mathf.Rad2Deg;

        private void Pitch(float heel)
        {
            // On the ground down is down. In the water, on a rock face or in the air the feet hang from the shins.
            _loose = Mathf.MoveTowards(_loose, Stands ? 0f : 1f, Time.deltaTime / 0.18f);
            foreach (var foot in _feet)
            {
                foot.AnkleWas = foot.Ankle.localRotation;
                foot.ToesWas = foot.Toes.localRotation;
                var way = (foot.Toes.position - foot.Ankle.position).normalized;
                var shin = (foot.Ankle.position - foot.Knee.position).normalized;
                var down = _loose > 0f ? Vector3.Slerp(Vector3.down, shin, _loose).normalized : Vector3.down;
                var axis = Vector3.Cross(way, down);
                if (axis.sqrMagnitude < 0.01f) continue;
                var now = Fall(way, down);
                var add = Added(now, foot.Flat, heel);
                if (add <= 0f) continue;
                var toes = foot.Toes.rotation;
                foot.Ankle.rotation = Quaternion.AngleAxis(add, axis.normalized) * foot.Ankle.rotation;
                foot.Toes.rotation = toes;
            }

            _pitched = true;
        }

        /// <summary>
        /// Degrees a foot already high on its toes has to come back, about its ball, for the heel worn to find the ankle room:
        /// past its stop the ball would stay off the ground.
        /// </summary>
        internal float Spare(bool left, Vector3 ankle, Vector3 toes)
        {
            var side = left ? 0 : 1;
            if (_kaya == null || _kaya.Heel <= 0f || _feet == null || side >= _feet.Length) return 0f;
            float flat = _feet[side].Flat, heel = _kaya.Heel;
            var stop = Mathf.Min(82f, flat + heel + Beyond) - Soft;
            var most = Mathf.Asin(Mathf.Clamp(Mathf.Sin(stop * Mathf.Deg2Rad) - Rise(flat, heel), -1f, 1f)) * Mathf.Rad2Deg;
            return Mathf.Max(0f, Fall(toes - ankle, Vector3.down) - most);
        }

        private const float Soft = 8f;

        /// <summary>How much further the ball falls from the ankle in the heel, for a foot one long.</summary>
        private static float Rise(float flat, float heel) => Mathf.Sin((flat + heel) * Mathf.Deg2Rad) - Mathf.Sin(flat * Mathf.Deg2Rad);

        /// <summary>What the heel adds to a foot that falls <paramref name="now"/> degrees: all of it on a flat sole, and always what brings the ball back down by the height of the heel, as far as an ankle goes.</summary>
        internal static float Added(float now, float flat, float heel)
        {
            var rise = Rise(flat, heel);
            var most = Mathf.Min(82f, flat + heel + Beyond);
            var wanted = Mathf.Asin(Mathf.Clamp(Mathf.Sin(now * Mathf.Deg2Rad) + rise, -1f, 1f)) * Mathf.Rad2Deg;
            // Eased into the stop, so the foot does not hit it.
            var over = wanted - (most - Soft);
            if (over > 0f) wanted = most - Soft + Soft * (1f - Mathf.Exp(-over / Soft));
            return Mathf.Max(0f, wanted - now);
        }
    }
}
