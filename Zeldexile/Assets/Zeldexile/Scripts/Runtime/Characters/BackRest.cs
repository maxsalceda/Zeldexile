using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The cradle of what hangs on Kaya's back. The strap lies across both ends of the rib cage, so its load follows
    /// neither the upper joint alone (the shield then nodded into the nape and opened a gap at the waist when he leaned)
    /// nor the lower one: it rides half way between the two, and turns mostly with the shoulders, whose arms swing past it.
    /// </summary>
    [DefaultExecutionOrder(1120)] // After the clips wrote the skeleton, before the presenter moves the shield.
    internal sealed class BackRest : MonoBehaviour
    {
        private Transform _low, _high;
        private Vector3 _fromLow, _fromHigh;
        private Quaternion _turn;

        /// <summary>Built on the resting pose, where every joint of the rig stands unturned, around a socket of the upper joint.</summary>
        internal static BackRest Attach(CharacterRig rig, Transform seat)
        {
            if (rig.Torso == null || rig.Chest == null || seat == null || rig.Chest.parent != rig.Torso) return null;
            var rest = new GameObject("Costas").AddComponent<BackRest>();
            rest.transform.SetParent(rig.transform, false);
            rest._low = rig.Torso;
            rest._high = rig.Chest;
            rest._fromHigh = rig.Chest.InverseTransformPoint(seat.position);
            rest._fromLow = rig.Chest.localPosition + rest._fromHigh;
            rest._turn = Quaternion.Inverse(rig.Chest.rotation) * seat.rotation;
            rest.Settle();
            if (rig.TryGetComponent<HeelLift>(out var lift)) lift.Back = rest.transform;
            return rest;
        }

        internal void Settle()
        {
            var bend = Quaternion.Inverse(_low.rotation) * _high.rotation;
            var twist = new Quaternion(0f, bend.y, 0f, bend.w).normalized;
            var nod = bend * Quaternion.Inverse(twist);
            transform.SetPositionAndRotation(
                Vector3.Lerp(_low.TransformPoint(_fromLow), _high.TransformPoint(_fromHigh), 0.5f),
                _low.rotation * Quaternion.Slerp(Quaternion.identity, nod, 0.5f) * Quaternion.Slerp(Quaternion.identity, twist, 0.8f) * _turn);
        }

        private void LateUpdate() => Settle();
    }
}
