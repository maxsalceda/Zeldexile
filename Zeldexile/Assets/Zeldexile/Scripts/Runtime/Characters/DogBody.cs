using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>What no clip of Sereno can hold: the tail that wags as much as he is happy, each bone a little after the one before it,
    /// the breath of whoever has run, the jaw that holds the stick, the blink, and the eyes that go up to a face. It works on the pose the clip and
    /// <see cref="TameAnimal"/> left, so nothing here ever repeats together with it.</summary>
    [DefaultExecutionOrder(45)]
    internal sealed class DogBody : MonoBehaviour
    {
        private const int TailBones = 7;
        private readonly Transform[] _tail = new Transform[TailBones], _tongue = new Transform[3], _lids = new Transform[2];
        private Transform _jaw, _head, _neck;
        private Vector3 _side;
        private float _wag, _wagPhase, _breath, _lift, _blink = 2f, _raise, _rhythm = 1f, _nextRhythm;

        /// <summary>0..1: how happy the tail is, and how much he pants. What the jaw opens to hold something (degrees).</summary>
        internal float Joy, Pant, Grip;
        /// <summary>He stands on his four feet: the tail is free to rise.</summary>
        internal bool Up;
        /// <summary>The mouth and the tail are left to the clip (barking, yawning, shaking).</summary>
        internal bool Quiet;
        internal bool Shut;
        /// <summary>The face he looks up to, or null.</summary>
        internal Transform Face;
        internal bool Awake = true;
        /// <summary>Between the teeth.</summary>
        internal Transform Bite { get; private set; }
        internal Transform Head => _head;
        internal Transform Tip => _tail[TailBones - 1];
        /// <summary>One breath out, for the voice.</summary>
        internal bool Breathed { get; private set; }

        internal bool Setup(Transform model)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Length == 5 && t.name.StartsWith("rabo") && t.name[4] >= '1' && t.name[4] <= '7') _tail[t.name[4] - '1'] = t;
                else if (t.name.Length == 7 && t.name.StartsWith("lingua")) _tongue[t.name[6] - '1'] = t;
                else if (t.name == "mandibula") _jaw = t;
                else if (t.name == "cabeca") _head = t;
                else if (t.name == "pescoco3") _neck = t;
                else if (t.name == "presa") Bite = t;
                else if (t.name == "palpebraE") _lids[0] = t;
                else if (t.name == "palpebraD") _lids[1] = t;
            }
            foreach (var t in _tail) if (t == null) return false;
            foreach (var t in _tongue) if (t == null) return false;
            if (_jaw == null || _head == null || _neck == null || Bite == null || _lids[0] == null || _lids[1] == null) return false;
            _side = Quaternion.Inverse(_head.rotation) * transform.right;
            return true;
        }

        private void LateUpdate()
        {
            Breathed = false;
            var dt = Time.deltaTime;
            if (!Awake || dt <= 0f) return;
            var up = transform.up;

            // The wag: wider and quicker with joy, and never at one steady beat.
            _wag = Mathf.Lerp(_wag, Quiet ? 0f : Joy, 1f - Mathf.Exp(-4f * dt));
            if ((_nextRhythm -= dt) <= 0f)
            {
                _nextRhythm = Random.Range(0.7f, 2.2f);
                _rhythm = Random.Range(0.8f, 1.15f);
            }
            _wagPhase += dt * Mathf.Lerp(1.1f, 3.3f, _wag) * _rhythm * 2f * Mathf.PI;
            if (_wag > 0.02f)
            {
                var width = Mathf.Lerp(3f, 15f, _wag);
                for (var i = 0; i < TailBones; i++) _tail[i].rotation = Quaternion.AngleAxis(Mathf.Sin(_wagPhase - i * 0.52f) * width * (i == 0 ? 1.15f : 1f - 0.05f * i), up) * _tail[i].rotation;
            }
            _raise = Mathf.Lerp(_raise, Up && !Quiet ? Mathf.InverseLerp(0.4f, 1f, Joy) * 24f : 0f, 1f - Mathf.Exp(-3f * dt));
            if (_raise > 0.1f) _tail[0].rotation = Quaternion.AngleAxis(_raise, transform.right) * _tail[0].rotation;

            // The eyes of whoever stands before him are higher than his.
            var pitch = 0f;
            if (Face != null)
            {
                var to = Face.position - _head.position;
                pitch = Mathf.Clamp(Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg * 0.62f, -8f, 26f);
            }
            _lift = Mathf.Lerp(_lift, pitch, 1f - Mathf.Exp(-3.5f * dt));
            if (Mathf.Abs(_lift) > 0.1f)
            {
                _neck.rotation = Quaternion.AngleAxis(-_lift * 0.4f, transform.right) * _neck.rotation;
                _head.rotation = Quaternion.AngleAxis(-_lift * 0.6f, _head.rotation * _side) * _head.rotation;
            }

            // Panting: the jaw and the tongue go with the breath.
            var before = Mathf.Repeat(_breath, 1f);
            _breath += dt * Mathf.Lerp(1.6f, 3.4f, Pant);
            var beat = 0.5f - 0.5f * Mathf.Cos(_breath * 2f * Mathf.PI);
            Breathed = Pant > 0.2f && before > Mathf.Repeat(_breath, 1f);
            var open = Quiet ? 0f : Grip > 0f ? Grip : Mathf.SmoothStep(0f, 1f, Pant * 1.6f) * (9f + 6f * beat);
            if (open > 0.05f)
            {
                var axis = _head.rotation * _side;
                _jaw.rotation = Quaternion.AngleAxis(open, axis) * _jaw.rotation;
                if (Grip <= 0f) for (var i = 1; i < 3; i++) _tongue[i].rotation = Quaternion.AngleAxis(open * (0.35f + 0.5f * beat), axis) * _tongue[i].rotation;
            }

            _blink -= dt;
            var closed = Shut ? 0.88f : _blink < 0f ? 1f - Mathf.Abs(_blink + 0.09f) / 0.09f : 0f;
            if (_blink < -0.18f) _blink = Random.value < 0.2f ? 0.12f : Random.Range(1.6f, 5.5f);
            foreach (var lid in _lids) if (closed > lid.localScale.x) lid.localScale = Vector3.one * closed;
        }
    }
}
