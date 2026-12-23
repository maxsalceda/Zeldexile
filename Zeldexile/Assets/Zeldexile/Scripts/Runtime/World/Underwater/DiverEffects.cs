using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.World.Underwater
{
    /// <summary>What the hero does to the water when he dives: the cloud of air of the plunge, the breath let out in
    /// pulses, a trail of fizz when he hurries, and the spray when he breaks the surface.</summary>
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class DiverEffects : MonoBehaviour
    {
        private PlayerMotor _motor;
        private CharacterAnimator _animator;
        private ParticleSystem _air, _spray;
        private readonly System.Random _dice = new System.Random(8803);
        private float _breath, _pulse, _owed;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _motor.Dived += Plunge;
            _motor.Surfaced += Emerge;
        }

        private void OnDestroy()
        {
            if (_motor != null)
            {
                _motor.Dived -= Plunge;
                _motor.Surfaced -= Emerge;
            }
            if (_air != null) Destroy(_air.gameObject);
            if (_spray != null) Destroy(_spray.gameObject);
        }

        private float R(float from, float to) => Mathf.Lerp(from, to, (float)_dice.NextDouble());

        private void Prepare()
        {
            if (_air == null) _air = Bubbles.Create("Bolhas do herói", null, 420);
            if (_spray == null) _spray = WaterSplash.Create("Respingos do mergulho", null, 160);
        }

        private float Surface => _motor.SwimWater != null ? _motor.SwimWater.SurfaceY : transform.position.y + 1.6f;

        private void Plunge()
        {
            Prepare();
            _breath = 1.6f;
            var surface = Surface;
            var middle = new Vector3(transform.position.x, surface - 0.55f, transform.position.z) + transform.forward * 0.25f;
            for (var i = 0; i < 95; i++)
            {
                var a = R(0f, Mathf.PI * 2f);
                var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var at = middle + out_ * R(0.05f, 0.60f) + Vector3.down * R(-0.25f, 0.95f);
                Bubbles.Release(_air, at, out_ * R(0f, 0.5f) + transform.forward * R(0f, 0.5f) + Vector3.down * R(0f, 0.35f), R(0.012f, 0.055f), surface);
            }
            Splash(middle, surface, 34, 1f);
        }

        private void Emerge()
        {
            Prepare();
            var at = Head();
            Splash(at, Surface, 52, 1.25f);
            _pulse = 0f;
        }

        private void Splash(Vector3 at, float surface, int count, float force) => WaterSplash.Burst(_spray, _dice, at, surface, count, force);

        private Vector3 Head()
        {
            if (_animator == null) _animator = GetComponentInChildren<CharacterAnimator>();
            var head = _animator != null && _animator.Rig != null ? _animator.Rig.Head : null;
            return head != null ? head.position + head.forward * 0.13f + head.up * 0.05f : transform.position + Vector3.up * 1.4f;
        }

        private void LateUpdate()
        {
            if (!_motor.Diving) return;
            Prepare();
            var dt = Time.deltaTime;
            var surface = Surface;
            _breath -= dt * (_motor.DiveSprinting ? 1.8f : 1f) * (_motor.Breath.Choking ? 3f : 1f);
            if (_breath <= 0f)
            {
                _breath = R(3.1f, 4.4f);
                _pulse = 0.62f;
            }

            if (_pulse > 0f)
            {
                _pulse -= dt;
                _owed += dt * 24f;
                var mouth = Head();
                while (_owed >= 1f)
                {
                    _owed--;
                    Bubbles.Release(_air, mouth + Random() * 0.035f, _motor.Velocity * 0.35f + Random() * 0.16f, R(0.014f, 0.062f), surface);
                }
            }
            else if (_motor.DiveSprinting)
            {
                _owed += dt * 34f;
                while (_owed >= 1f)
                {
                    _owed--;
                    var at = transform.position + Vector3.up * R(0.7f, 1.1f) - transform.forward * R(0.1f, 0.8f) + Random() * 0.22f;
                    Bubbles.Release(_air, at, _motor.Velocity * 0.12f, R(0.006f, 0.018f), surface);
                }
            }
        }

        private Vector3 Random() => new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f));
    }
}
