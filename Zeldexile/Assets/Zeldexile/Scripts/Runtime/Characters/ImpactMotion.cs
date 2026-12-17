using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using static Zeldexile.Characters.CharacterAnimator;

namespace Zeldexile.Characters
{
    /// <summary>Short reactions layered on the live stride, aim or swing. The incoming
    /// direction stays fixed in the world as the player steers through the recovery.</summary>
    internal sealed class ImpactMotion
    {
        private struct Impulse
        {
            public Vector3 Travel;
            public float Start, Power;
            public bool Block, Perfect;
        }

        private readonly Impulse[] _hits = new Impulse[3];
        private int _next, _leakFrame = -1;
        private float _end, _blinkUntil, _parryUntil;
        private Vector3 _leakDirection;
        private Quaternion _spine, _neck;
        private bool _onClip;
        internal bool Flinching => Time.time < _blinkUntil;
        internal bool Parrying => Time.time < _parryUntil;
        internal float Drop { get; private set; }
        internal Vector3 Push { get; private set; }

        internal void Clear()
        {
            System.Array.Clear(_hits, 0, _hits.Length);
            _end = _blinkUntil = _parryUntil = Drop = 0f;
            _leakFrame = -1;
            _onClip = false;
            Push = Vector3.zero;
        }

        internal void Hit(CharacterAnimator actor, Vector3 travel, float damage, Element element)
        {
            var body = actor.transform;
            var planar = Vector3.ProjectOnPlane(travel, Vector3.up).normalized;
            _blinkUntil = Time.time + 0.16f;
            // Shield damage is forwarded through Health in the same strike.
            // Keep the original contact on the shield, including its sound.
            if (_leakFrame == Time.frameCount && Vector3.Dot(planar, _leakDirection) > 0.98f)
            {
                _leakFrame = -1;
                return;
            }
            var power = Mathf.Min(1f, 0.43f + 0.078f * damage);
            if (travel.sqrMagnitude > 0.01f)
            {
                var chest = actor.Rig != null ? actor.Rig.Chest : null;
                var center = chest != null ? chest.position : body.position + Vector3.up * 1.15f;
                ImpactCues.Emit(body, center - travel * 0.18f, travel, power, element, false, false);
            }
            else power *= 0.52f;
            Add(planar == Vector3.zero ? body.forward : planar, power, false, false);
        }

        internal void Block(CharacterAnimator actor, Vector3 travel, int attack, bool perfect, int through)
        {
            var body = actor.transform;
            var face = actor.GetComponent<HeroPresenter>()?.ShieldFace;
            var center = face != null ? face.position + face.forward * 0.10f :
                body.position + Vector3.up * 1.15f + body.forward * 0.52f;
            var planar = travel.sqrMagnitude > 0.01f ? travel.normalized : -body.forward;
            if (through > 0)
            {
                _leakFrame = Time.frameCount;
                _leakDirection = planar;
            }
            if (perfect) _parryUntil = Time.time + 0.32f;
            var strength = perfect ? 1f : Mathf.Min(1f, 0.57f + 0.036f * attack + 0.052f * through);
            ImpactCues.Emit(body, center, planar, strength, Element.None, true, perfect);
            Add(planar, strength, true, perfect);
        }

        private void Add(Vector3 travel, float power, bool block, bool perfect)
        {
            _hits[_next] = new Impulse
            {
                Travel = travel, Start = Time.time, Power = power, Block = block, Perfect = perfect
            };
            _next = (_next + 1) % _hits.Length;
            _end = Time.time + 0.54f;
        }

        private static float Pulse(float t, float peak, float end) =>
            Mathf.SmoothStep(0f, 1f, t < peak ? t / peak : (end - t) / (end - peak));

        internal void Apply(CharacterAnimator actor, ref CharacterAnimator.Pose pose, bool grounded, float low)
        {
            Drop = 0f;
            Push = Vector3.zero;
            _onClip = false;
            var now = Time.time;
            if (now >= _end || actor.PreviewClip != null) return;

            var body = actor.transform;
            var kick = Vector3.zero;
            var lag = Vector3.zero;
            float recoil = 0f, guard = 0f, propel = 0f;
            for (int i = 0; i < _hits.Length; i++)
            {
                ref var hit = ref _hits[i];
                var t = now - hit.Start;
                if (hit.Power <= 0f || t >= 0.54f) continue;
                var direction = body.InverseTransformDirection(hit.Travel);
                var power = hit.Power;
                // The shoulder takes the load first. The knees yield a moment later.
                var shoulder = Pulse(t, 0.052f, 0.254f);
                var head = Pulse(t, 0.092f, 0.286f);
                var seat = Pulse(t, 0.115f, 0.385f);
                var counter = Pulse(t - 0.185f, 0.122f, 0.345f);
                var catchWeight = hit.Perfect ? 0.24f : hit.Block ? 0.55f : 1f;
                var thrust = hit.Perfect ? Pulse(t - 0.030f, 0.095f, 0.265f) : 0f;
                kick += direction * (power * (catchWeight * (shoulder - 0.24f * counter) - 0.57f * thrust));
                lag += direction * (power * catchWeight * (head - shoulder * 0.77f - 0.23f * counter));
                recoil += power * head * catchWeight;
                if (hit.Block) guard += power * shoulder;
                propel += thrust;
                if (grounded)
                {
                    Drop += power * seat * (hit.Perfect ? 0.041f : 0.106f);
                    Push += hit.Travel * (power * 0.091f * (seat * catchWeight - thrust));
                }
            }
            Drop = Mathf.Min(0.106f, Drop) * (1f - low * 0.72f);
            Push = Vector3.ClampMagnitude(Push, 0.09f) * (1f - low * 0.53f);
            var freedom = actor.Aiming ? 0.30f : grounded ? 1f : 0.39f;
            kick = Vector3.ClampMagnitude(kick, 1f) * freedom;
            lag = Vector3.ClampMagnitude(lag, 0.65f) * freedom;
            recoil = Mathf.Min(1f, recoil) * freedom;
            guard = Mathf.Min(1f, guard);
            propel = Mathf.Min(1f, propel);
            var bend = Quaternion.Euler(37f * kick.z, -19f * kick.x + 8f * guard - 24f * propel, -39f * kick.x - 6f * guard);
            var nod = Quaternion.Euler(18f * lag.z + recoil * 14f, -9f * kick.x - 8f * guard + 15f * propel, -22f * lag.x);
            var hip = N(pose.Hips);
            pose.Torso = Quaternion.Inverse(hip) * bend * hip * N(pose.Torso);
            pose.Head = nod * N(pose.Head);
            if (grounded && !actor.Aiming)
            {
                var reach = actor.ActionPlaying && !Parrying ? 0.30f : 1f;
                var left = Mathf.Max(0f, kick.x + lag.x * 0.45f) * reach;
                var right = Mathf.Max(0f, -kick.x - lag.x * 0.45f) * reach;
                var both = recoil * reach;
                var catchChest = actor.Armed ? 0f : Mathf.Max(0f, -kick.z) * reach;
                if (actor.Guarding || guard > 0f || propel > 0f)
                {
                    pose.ArmL = Quaternion.Euler(3f * guard - 5f * propel, 13f * guard - 24f * propel,
                        -5f * guard + 9f * propel) * N(pose.ArmL);
                    pose.ElbowL = Quaternion.Euler(-9f * guard, 0f, 0f) * N(pose.ElbowL);
                }
                else
                {
                    pose.ArmL = Quaternion.Euler(-33f * left - 21f * catchChest, 28f * left + 23f * catchChest, -19f * both) * N(pose.ArmL);
                    pose.ElbowL = Quaternion.Euler(-39f * both - 28f * left - 25f * catchChest, 0f, 0f) * N(pose.ElbowL);
                }
                pose.ArmR = Quaternion.Euler(-35f * right + 15f * kick.z * reach, -25f * right, 22f * both + 25f * propel) * N(pose.ArmR);
                pose.ElbowR = Quaternion.Euler(-34f * both - 25f * right, 0f, 0f) * N(pose.ElbowR);
            }
            if (actor.Rig.Direct == null) return;
            _onClip = true;
            var frame = body.rotation;
            var inverse = Quaternion.Inverse(frame);
            _spine = frame * bend * inverse;
            _neck = frame * nod * inverse;
        }

        // Full-body clips replace the procedural rotations. Add just the missing
        // fraction, attenuated so an active blade still follows its swing.
        internal void OnClip(HeroSkeleton rig, float weight)
        {
            if (!_onClip) return;
            Tilt(rig, "Spine", _spine, 0.52f * weight);
            Tilt(rig, "Neck", _neck, 0.72f * weight);
        }

        private static void Tilt(HeroSkeleton rig, string name, Quaternion delta, float amount)
        {
            int i = rig.IndexOf(name);
            if (i < 0) return;
            var bone = rig.Bones[i];
            bone.rotation = Quaternion.Slerp(Quaternion.identity, delta, amount) * bone.rotation;
        }
    }
}
