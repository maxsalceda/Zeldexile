using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Keeps one hand and its forearm out of the body and of what is worn on it (<see cref="BodyOutline"/>). The arm opens from the
    /// shoulder and the elbow by what the deepest point asks and no more. It opens at once and closes slowly, so a walk or a run
    /// keeps one steady opening instead of a flutter at each swing. A hand that only touches is not moved. Under an open coat it leaves the
    /// cloth the room it asks for (<see cref="PetalSkirt.Room"/>): the larger of the two needs counts, never their sum.
    /// </summary>
    internal sealed class BodyClearance
    {
        /// <summary>Half a palm and half a finger, bare, and the air left between them and the cloth, m; the most a hand is carried.</summary>
        private const float Palm = 0.017f, Finger = 0.009f, Air = 0.003f, Limit = 0.11f, CoatLimit = 0.075f;

        private Transform[] _points;
        private float[] _thick;
        private Vector3 _hold, _push, _speed;
        private float _weight;

        /// <summary>How far the hand is carried now, in metres.</summary>
        internal float Push => _push.magnitude * _weight;

        /// <summary>Moves the arm by what the body asks now; at once if he is <paramref name="posed"/>. True if it moved.</summary>
        internal bool Apply(CharacterRig rig, KayaRig kaya, BodyOutline body, PetalSkirt coat, bool left, float weight, bool posed, float dt)
        {
            Transform arm = left ? rig.ArmL : rig.ArmR, elbow = left ? rig.ElbowL : rig.ElbowR, wrist = left ? rig.WristL : rig.WristR;
            if (arm == null || elbow == null || wrist == null) return false;
            if (_points == null) Find(kaya, left ? "Left" : "Right");
            var space = rig.transform;
            var wanted = Vector3.zero;
            _weight = weight;
            if (weight <= 0f)
            {
                // An act of its own has the arm, to the last degree.
                _hold = _push = _speed = Vector3.zero;
                return false;
            }

            for (var pass = 0; pass < 3; pass++)
            {
                var most = Vector3.zero;
                void Ask(Vector3 point, float radius, float share)
                {
                    // What a point on the way to the elbow needs, the wrist needs more of.
                    var need = body.Out(point + wanted * share, radius + Air) / share;
                    if (need.sqrMagnitude > most.sqrMagnitude) most = need;
                }

                for (var i = 0; i < _points.Length; i++) Ask(_points[i].position, _thick[i] + body.Glove, 1f);
                if (coat != null)
                    for (var i = 0; i < _points.Length; i++)
                    {
                        var need = coat.Room(_points[i].position + wanted, _thick[i]);
                        if (need.sqrMagnitude > most.sqrMagnitude) most = need;
                    }

                Ask(wrist.position, body.Sleeve * 0.75f, 1f);
                Ask(Vector3.Lerp(wrist.position, elbow.position, 0.3f), body.Sleeve * 0.9f, 0.7f);
                Ask(Vector3.Lerp(wrist.position, elbow.position, 0.55f), body.Sleeve, 0.45f);
                if (most.sqrMagnitude < 1e-8f) break;
                wanted += most;
            }

            wanted = space.InverseTransformDirection(Vector3.ClampMagnitude(wanted, coat != null ? CoatLimit : Limit));

            if (wanted == Vector3.zero && _hold.sqrMagnitude < 1e-7f && _push.sqrMagnitude < 1e-7f)
            {
                _hold = _push = _speed = Vector3.zero;
                return false;
            }

            // The figure of the inventory stands in one pose: nothing to smooth, it is there from the first look.
            if (posed) (_hold, _push, _speed) = (wanted, wanted, Vector3.zero);
            else if (dt > 0f)
            {
                // Between two swings it stays open.
                _hold = wanted.sqrMagnitude >= _hold.sqrMagnitude ? wanted : Vector3.Lerp(_hold, wanted, 1f - Mathf.Exp(-0.9f * dt));
                _push = Vector3.SmoothDamp(_push, _hold, ref _speed, _hold.sqrMagnitude > _push.sqrMagnitude ? 0.022f : 0.1f, float.PositiveInfinity, dt);
            }

            LimbReach.Solve(arm, elbow, wrist, wrist.position + space.TransformDirection(_push) * weight, elbow.position - (arm.position + wrist.position) * 0.5f, 1f);
            return true;
        }

        private void Find(KayaRig kaya, string side)
        {
            var points = new List<Transform>();
            var thick = new List<float>();
            foreach (var (name, radius) in new[]
                     {
                         ("Hand", Palm), ("HandIndex1", Palm), ("HandPinky1", Palm), ("HandIndex2", Finger), ("HandPinky2", Finger), ("HandIndex3", Finger), ("HandMiddle3", Finger),
                         ("HandPinky3", Finger), ("HandIndex4", Finger), ("HandMiddle4", Finger), ("HandPinky4", Finger), ("HandThumb2", Finger), ("HandThumb3", Finger), ("HandThumb4", Finger)
                     })
                if (kaya.Bones.TryGetValue(side + name, out var bone))
                {
                    points.Add(bone);
                    thick.Add(radius);
                }

            _points = points.ToArray();
            _thick = thick.ToArray();
        }
    }
}
