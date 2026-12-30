using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.World
{
    // Inventory transfer is immediate. Move only the model, after the wrists
    // and satchel have reached their rendered positions for this frame.
    [DefaultExecutionOrder(1250)]
    internal sealed class PickupFlight : MonoBehaviour
    {
        private Transform _body, _art;
        private CharacterRig _rig;
        private GatherMotion _reach;
        private PickupCue _cue;
        private Vector3 _origin, _size, _from, _scale;
        private Quaternion _rotation, _turn;
        private bool _keep, _gear, _touched;
        private float _start, _contact, _height, _duration, _side, _grip;

        internal static void Lift(Transform root, PlayerCharacter player, bool gear, bool respawn)
        {
            if (root.childCount == 0)
            {
                if (!respawn) Destroy(root.gameObject);
                return;
            }
            if (!root.TryGetComponent<PickupFlight>(out var flight)) flight = root.gameObject.AddComponent<PickupFlight>();
            flight.StartLift(root.GetChild(0), player, gear, respawn);
        }

        private void StartLift(Transform art, PlayerCharacter player, bool gear, bool respawn)
        {
            enabled = true;
            _body = player.transform;
            _art = art;
            _gear = gear;
            _keep = respawn;
            _start = Time.time;
            _origin = _from = art.localPosition;
            _rotation = _turn = art.localRotation;
            _size = _scale = art.localScale;
            _touched = false;
            _cue = player.TryGetComponent<PlayerInteractor>(out var use) ? use.Cue : null;
            _height = gear ? 0f : 0.098f;
            _grip = gear ? 1f : 0.66f;
            if (!gear && TryGetComponent<MaterialPickup>(out var goods) && FruitModels.TryFind(goods.Material.Id, out var fruit))
            {
                // A pear goes to the bag as it is; what is larger than the hand shrinks to be carried.
                _height = Mathf.Min(_height, fruit.Middle);
                _grip = Mathf.Clamp(0.17f / fruit.Spread, 0.5f, 1f);
            }
            var actor = player.GetComponent<CharacterAnimator>();
            _rig = actor != null ? actor.Rig : null;
            _reach = actor != null && actor.Gathering.Begin(actor, art.position + Vector3.up * _height)
                ? actor.Gathering : null;
            _contact = _reach?.Contact ?? 0f;
            _duration = _contact + 0.43f;
            _side = _reach != null && _reach.Left ? -1f : 1f;
        }

        private void LateUpdate()
        {
            float t = Time.time - _start;
            if (_body == null || _art == null || t > _duration)
            {
                if (!_keep) Destroy(gameObject);
                else
                {
                    ReturnToGround();
                    if (_art != null) _art.gameObject.SetActive(false);
                }
                return;
            }

            var start = transform.TransformPoint(_from);
            var rest = transform.rotation * _turn;
            var toward = _rig != null && _rig.Bag != null ? _rig.Bag.position : _body.position + Vector3.up;
            float elapsed = t - _contact;
            var leave = _reach != null ? _contact + 0.145f : 0f;
            var toBag = Mathf.SmoothStep(0f, 1f, (t - leave) / (_duration - leave));
            float close = Mathf.SmoothStep(0f, 1f, 1f + elapsed / 0.14f);
            var scale = (1f - toBag) * (_reach == null ? 1f : Mathf.Lerp(1f, _grip, close));
            var pos = start;
            var rot = rest;
            if (_reach != null && _reach.Active)
            {
                var hand = _reach.Wrist;
                var hold = hand.position - hand.up * (_gear ? 0.084f : 0.112f);
                float gap = Vector3.Distance(start, hold);
                float interval = Mathf.Lerp(0.104f, 0.229f, Mathf.InverseLerp(0.18f, 1.39f, gap));
                float draw = Mathf.SmoothStep(0f, 1f, 1f + elapsed / interval);
                pos = Vector3.Lerp(start, hold - Vector3.up * (_height * scale), draw);
                if (_gear)
                {
                    var carrying = _body.rotation * Quaternion.Euler(-21f, _reach.Left ? -35f : 35f, 0f);
                    rot = Quaternion.Slerp(rest, carrying, Mathf.SmoothStep(0f, 1f, elapsed / 0.21f));
                }
            }
            else if (_reach != null)
            {
                // Interrupted by combat or leaving the ground. Continue from
                // the last visible point without taking over either hand.
                _reach = null;
                _from = _art.localPosition;
                _turn = _art.localRotation;
                _scale = _art.localScale;
                _duration = Mathf.Min(0.34f, _duration - t);
                _contact = 0f;
                _start = Time.time;
                return;
            }

            if (!_touched && elapsed >= 0f)
            {
                _touched = true;
                if (_cue != null) _cue.Touch(pos + Vector3.up * (_gear ? 0.03f : _height), _gear);
            }
            float curve = toBag * (1f - toBag);
            var offset = _body.right * (_side * 0.74f) + Vector3.up * (_reach == null ? 1.41f : 0.47f);
            _art.SetPositionAndRotation(Vector3.Lerp(pos, toward, toBag) + offset * curve, rot);
            _art.localScale = _scale * scale;
        }

        internal void ReturnToGround()
        {
            enabled = false;
            if (_art == null) return;
            _art.localPosition = _origin;
            _art.localRotation = _rotation;
            _art.localScale = _size;
            _art.gameObject.SetActive(true);
            _reach = null;
            _body = null;
            _rig = null;
            _cue = null;
        }
    }
}
