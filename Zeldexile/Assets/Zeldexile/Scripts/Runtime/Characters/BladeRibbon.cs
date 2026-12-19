using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>A short exposure of the weapon itself. Capture the fist and
    /// the working edge after the presenter has finished posing the equipment.</summary>
    [DefaultExecutionOrder(1220)]
    public sealed class BladeRibbon : MonoBehaviour
    {
        private enum Stroke { None, First, Second, Light, Heavy, Thrust }
        private struct Sample
        {
            public Vector3 Hand, Lever, Player;
            public float Time, Strength;
        }

        private const int Capacity = 48;
        private readonly Sample[] _samples = new Sample[Capacity];
        private readonly List<Vector3> _vertices = new(200);
        private readonly List<Vector2> _coords = new(200);
        private readonly List<Color32> _colors = new(200);
        private readonly List<int> _faces = new(600);
        private int _first, _count;
        private Stroke _stroke;
        private float _progress, _lifetime;
        private CharacterAnimator _animator;
        private CharacterRig _rig;
        private HeroPresenter _presenter;
        private PlayerCombat _combat;
        private float[] _heavyHits;
        private MeshRenderer _renderer;
        private Mesh _strip, _weapon;
        private Material _paint;
        private Vector3 _tip;
        private Color _tint;

        public static BladeRibbon Attach(CharacterRig rig, CharacterAnimator animator, PlayerCombat combat)
        {
            var presenter = combat.GetComponent<HeroPresenter>();
            if (rig == null || presenter == null || animator == null) return null;
            var go = new GameObject("Arco do golpe");
            go.transform.SetParent(combat.transform, false);
            var ribbon = go.AddComponent<BladeRibbon>();
            ribbon._rig = rig;
            ribbon._combat = combat;
            ribbon._animator = animator;
            ribbon._presenter = presenter;
            ribbon._heavyHits = animator.HeavyStrikeTimes();
            ribbon._strip = new Mesh { name = "Rastro da lâmina" };
            ribbon._strip.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = ribbon._strip;
            ribbon._paint = new Material(Shader.Find("Zeldexile/BladeRibbon")) { name = "Fio de luz" };
            var renderer = ribbon._renderer = go.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.sharedMaterial = ribbon._paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return ribbon;
        }

        private void OnDestroy()
        {
            if (_strip != null) Destroy(_strip);
            if (_paint != null) Destroy(_paint);
        }

        private void OnDisable() => ResetStroke();

        private void ResetStroke()
        {
            if (_renderer != null && _renderer.enabled) _renderer.enabled = false;
            _stroke = Stroke.None;
            _first = _count = 0;
        }

        // Read the actual end ring. A branch curves off axis and the cutting
        // edge of the short axe is on its side, a little below the shaft cap.
        private void Fit(Mesh mesh, WeaponDefinition item)
        {
            _weapon = mesh;
            bool axe = item.Class == WeaponClass.TwoHanded && item.Tier == 1 && !item.IsWood;
            var end = mesh.bounds.max;
            _tip = Vector3.zero;
            int n = 0;
            mesh.GetVertices(_vertices);
            foreach (var point in _vertices)
            {
                if ((axe ? end.x - point.x : end.z - point.z) > 0.0008f) continue;
                _tip += point;
                n++;
            }
            _tip = n > 0 ? _tip / n : Vector3.forward * end.z;
            _tint = item.Material == WeaponMaterial.Ancient ? new Color(0.29f, 1f, 0.91f) :
                item.IsWood ? new Color(1f, 0.76f, 0.40f) : new Color(0.45f, 0.88f, 1f);
        }

        // The direct clips can each contain several distinct cuts. Gate on
        // their hand-speed peaks to leave both wind-up and recovery clean.
        private Stroke ReadStroke(out float progress, out float weight)
        {
            progress = weight = 0f;
            if (_combat.Sword != PlayerCombat.SwordState.Drawn || _combat.Motor.Dodging ||
                !_animator.Armed || _animator.Crouching || _animator.Kneeling || _animator.Guarding ||
                _animator.Aiming || _animator.CurrentAction == ActionKind.Hurt) return Stroke.None;

            if (_combat.ClipRunning)
            {
                var first = _combat.CurrentClip == PlayerCombat.ClipAction.Attack1;
                var heavy = _combat.CurrentClip == PlayerCombat.ClipAction.Heavy;
                if (!first && !heavy && _combat.CurrentClip != PlayerCombat.ClipAction.Attack2) return Stroke.None;
                var clip = heavy ? _rig.HeavyAttack : first ? _rig.BasicAttack1 : _rig.BasicAttack2;
                if (clip == null || !_combat.Motor.IsGrounded) return Stroke.None;
                progress = Time.time - _combat.ClipStart;
                weight = Pulse(progress, clip.Strikes, clip.Duration * 0.40f, heavy ? 0.169f : 0.144f);
                return heavy ? Stroke.Heavy : first ? Stroke.First : Stroke.Second;
            }

            if (!_animator.ActionPlaying) return Stroke.None;
            progress = _animator.ActionProgress;
            switch (_animator.CurrentAction)
            {
                case ActionKind.SlashHeavy:
                    weight = Pulse(progress * _animator.HeavyDuration(), _heavyHits, 0.31f, 0.169f);
                    return Stroke.Heavy;
                case ActionKind.SlashLight:
                    weight = Pulse(progress, null, 0.42f, 0.23f);
                    return Stroke.Light;
                case ActionKind.Thrust:
                    weight = Pulse(progress, null, 0.38f, 0.23f);
                    return Stroke.Thrust;
                default:
                    return Stroke.None;
            }
        }

        private static float Pulse(float time, IList<float> hits, float fallback, float radius)
        {
            float distance = Mathf.Abs(time - fallback);
            if (hits != null && hits.Count > 0)
            {
                distance = float.MaxValue;
                for (int i = 0; i < hits.Count; i++)
                    distance = Mathf.Min(distance, Mathf.Abs(time - hits[i]));
            }
            return Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(radius * 0.42f, radius, distance));
        }

        private void LateUpdate()
        {
            var stroke = ReadStroke(out float progress, out float weight);
            var filter = _presenter.EquippedMesh;
            var item = _combat.Character.Weapon;
            if (stroke == Stroke.None || filter == null || !filter.gameObject.activeInHierarchy ||
                filter.sharedMesh == null || item == null || !item.IsUsable)
            {
                if (_stroke != Stroke.None) ResetStroke();
                return;
            }
            if (_weapon != filter.sharedMesh || stroke != _stroke || progress < _progress)
            {
                ResetStroke();
                if (_weapon != filter.sharedMesh) Fit(filter.sharedMesh, item.Definition);
                _stroke = stroke;
                _lifetime = stroke == Stroke.Heavy ? 0.148f : stroke == Stroke.Thrust ? 0.074f : 0.107f;
            }
            _progress = progress;
            var blade = filter.transform;
            var now = new Sample
            {
                Time = Time.time, Player = transform.position,
                Hand = blade.position, Lever = blade.TransformVector(_tip)
            };
            if (_count > 0)
            {
                var last = _samples[(_first + _count - 1) % Capacity];
                float dt = now.Time - last.Time;
                if (dt <= 0f) return;
                var travel = now.Player - last.Player;
                var swing = now.Hand - last.Hand + now.Lever - last.Lever - travel;
                if (dt > _lifetime || travel.sqrMagnitude > 1f || swing.sqrMagnitude > 4f)
                    _count = 0;
                else
                {
                    float speed = swing.magnitude / dt;
                    now.Strength = weight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 8f, speed));
                }
            }

            // Retain one sample just beyond the fade to avoid stepping the tail.
            while (_count == Capacity || _count > 1 && now.Time - _samples[(_first + 1) % Capacity].Time >= _lifetime)
            {
                _first = (_first + 1) % Capacity;
                _count--;
            }
            _samples[(_first + _count++) % Capacity] = now;
            if (_count < 2 || (!_renderer.enabled && now.Strength < 0.015f))
            {
                _renderer.enabled = false;
                return;
            }
            Draw(now.Time);
        }

        private void Draw(float now)
        {
            _vertices.Clear();
            _coords.Clear();
            _colors.Clear();
            _faces.Clear();
            var local = transform.worldToLocalMatrix;
            bool visible = false;
            // Interpolate the sweep around the fist, not a chord between tips.
            // This matters at 24 Hz when a single frame can cover half a metre.
            for (int i = 1; i < _count; i++)
            {
                var a = _samples[(_first + i - 1) % Capacity];
                var b = _samples[(_first + i) % Capacity];
                int steps = Mathf.Clamp(Mathf.CeilToInt((b.Lever - a.Lever).magnitude * 10f), 1, 12);
                for (int j = i == 1 ? 0 : 1; j <= steps; j++)
                {
                    float t = (float)j / steps;
                    float age = Mathf.Clamp01((now - Mathf.Lerp(a.Time, b.Time, t)) / _lifetime);
                    float strength = Mathf.Lerp(a.Strength, b.Strength, t);
                    if (age < 0.98f && strength > 0.01f) visible = true;
                    var hand = Vector3.Lerp(a.Hand, b.Hand, t);
                    var lever = Vector3.Slerp(a.Lever, b.Lever, t);
                    var tip = hand + lever;
                    var width = _stroke == Stroke.Heavy ? 0.57f : _stroke == Stroke.Thrust ? 0.10f : 0.37f;
                    width *= (1f - age * age) * (0.52f + strength * 0.48f);
                    var inset = lever * width;
                    if (_stroke == Stroke.Thrust)
                    {
                        // A straight thrust has little swept area along the shaft.
                        // Use the flared edge of the spearhead instead.
                        inset = Vector3.Cross(lever, Vector3.up).normalized * (0.48f * width);
                    }
                    var tint = _tint;
                    tint.a = strength * (_stroke == Stroke.Heavy ? 0.94f : 0.67f);
                    int k = _vertices.Count;
                    _vertices.Add(local.MultiplyPoint3x4(tip - inset));
                    _vertices.Add(local.MultiplyPoint3x4(tip));
                    _coords.Add(new Vector2(age, 0f));
                    _coords.Add(new Vector2(age, 1f));
                    _colors.Add(tint);
                    _colors.Add(tint);
                    if (k == 0) continue;
                    _faces.Add(k - 2);
                    _faces.Add(k - 1);
                    _faces.Add(k);
                    _faces.Add(k);
                    _faces.Add(k - 1);
                    _faces.Add(k + 1);
                }
            }

            _renderer.enabled = visible;
            if (!visible) return;
            _strip.Clear();
            _strip.SetVertices(_vertices);
            _strip.SetUVs(0, _coords);
            _strip.SetColors(_colors);
            _strip.SetTriangles(_faces, 0);
        }
    }
}
