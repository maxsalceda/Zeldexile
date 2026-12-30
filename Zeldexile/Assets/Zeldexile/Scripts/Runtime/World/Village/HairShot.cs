using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// While Chiquinha does the hair of the hero, the lens stands by the hero and not by her: from the brow to the hips, three
    /// quarters from the front, on the left of the panel, and the player takes it around. It comes and goes behind closed eyes
    /// (<see cref="VillageLife.Blink"/>), so it never crosses the tent.
    /// </summary>
    [DefaultExecutionOrder(55)] // Over the portrait of who talks (PortraitShot).
    internal sealed class HairShot : MonoBehaviour
    {
        private const float Fov = 34f, Reach = 1.95f, Middle = 1.36f, Lens = 0.14f, Nearest = 0.9f, Speed = 125f, First = -42f;
        /// <summary>Where the hero stands on the screen, from the left: the panel has the right.</summary>
        private const float Across = 0.36f;

        private static HairShot _on;
        internal static bool On => _on != null;
        /// <summary>Degrees around the hero, 0 before the face.</summary>
        internal static float Turn => _on != null ? _on._turn : 0f;

        private ThirdPersonCamera _rig;
        private Camera _view;
        private Transform _hero;
        private float _turn, _wanted, _turning, _open, _fov;

        internal static void Begin(ThirdPersonCamera rig, Transform hero)
        {
            End();
            if (rig == null || !rig.TryGetComponent<Camera>(out var view)) return;
            _on = rig.gameObject.AddComponent<HairShot>();
            (_on._rig, _on._view, _on._hero, _on._fov) = (rig, view, hero, view.fieldOfView);
            _on._turn = _on._wanted = First;
            _on._open = Reach;
        }

        internal static void End()
        {
            if (_on == null) return;
            _on._view.fieldOfView = _on._fov;
            Destroy(_on);
            _on = null;
        }

        /// <summary>The player takes the lens around: 1 to the right, -1 to the left, for this long.</summary>
        internal static void Circle(float way, float dt)
        {
            if (_on != null) _on._wanted += way * Speed * dt;
        }

        private void LateUpdate()
        {
            // Captures hold the camera themselves.
            if (_hero == null || !_rig.isActiveAndEnabled) return;
            var dt = PlayerInputReader.PresentationDelta;
            if (dt > 0f) _turn = Mathf.SmoothDamp(_turn, _wanted, ref _turning, 0.22f, 400f, dt);
            var middle = _hero.position + Vector3.up * Middle;
            var way = Quaternion.Euler(0f, _hero.eulerAngles.y + _turn, 0f) * Vector3.forward;
            // A pole or somebody behind the hero: the lens comes in at once and goes back out slowly.
            var room = Physics.SphereCast(middle, Lens, way, out var hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : Reach;
            room = Mathf.Max(room, Nearest);
            _open = Mathf.MoveTowards(_open, room, dt * (room < _open ? 14f : 1.6f));
            var eye = middle + way * _open + Vector3.up * 0.10f;
            // Closer, it opens: the hero keeps the size.
            var high = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * Reach / _open;
            var aside = Mathf.Atan((1f - 2f * Across) * high * _view.aspect) * Mathf.Rad2Deg;
            _view.fieldOfView = 2f * Mathf.Atan(high) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye) * Quaternion.Euler(0f, aside, 0f));
        }

        private void OnDestroy()
        {
            if (_on == this) _on = null;
        }
    }
}
