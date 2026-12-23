using UnityEngine;

namespace Zeldexile.Characters
{
    // The arrow follows the camera pitch. Reach the left wrist out along the
    // sightline and the right wrist to the cheek, preserving both arm lengths.
    internal static class BowPose
    {
        // Contact points in the palms of the older bodies (CharacterRig.BowGrip and BowHook
        // carry each body's own), and the arrow shelf in the bow's frame. The IK and the
        // rendered grip and string use the same points.
        internal static readonly Vector3 Grip = new(0.008f, -0.092f, 0.010f);
        internal static readonly Vector3 Hook = new(-0.012f, -0.106f, 0.016f);
        internal static readonly Vector3 Shelf = new(-0.021f, 0.046f, 0f);

        // The centre of a stowed bow is behind the shield, out of reach.
        // Take hold of the exposed lower limb, then slide to the handle.
        internal static Vector3 CarryPoint(float reach)
        {
            float t = 1f - Mathf.SmoothStep(0f, 1f, (reach - 0.22f) / 0.44f);
            return new Vector3(0f, -0.379f * t, -0.103f * t * t * t);
        }

        internal static float Transfer(float reach) => Mathf.SmoothStep(0f, 1f, (reach - 0.2f) / 0.8f);

        internal static void Carry(CharacterRig rig, Transform socket, float reach)
        {
            if (rig.ArmL == null || rig.ElbowL == null || rig.WristL == null) return;
            var root = rig.transform;
            float t = Transfer(reach);
            float grasp = Mathf.SmoothStep(0f, 1f, reach / 0.2f);
            var pickup = socket.TransformPoint(CarryPoint(0f));
            var grip = Vector3.Lerp(pickup, rig.WristL.TransformPoint(rig.BowGrip), t);
            grip += root.TransformVector(new Vector3(-0.33f, 0.04f, 0f) * rig.Body.Arm) * (4f * t * (1f - t));
            var hand = Quaternion.Slerp(root.rotation * Quaternion.Euler(30f, -15f, 0f), rig.WristL.rotation, t);
            var target = grip - hand * rig.BowGrip;
            var guide = -root.right - root.up * 0.68f - root.forward * 0.72f;
            LimbReach.Solve(rig.ArmL, rig.ElbowL, rig.WristL, target, guide, grasp * (1f - t * t * t));
            rig.WristL.rotation = Quaternion.Slerp(rig.WristL.rotation, hand, grasp);
            if (rig.FingersL != null)
                rig.FingersL.localRotation = Quaternion.Slerp(rig.FingersL.localRotation, Quaternion.Euler(-65f, 0f, 0f), grasp * (1f - t));
        }

        /// <summary>How far up (negative) and down the arms can point the bow, in degrees. The view goes no further up than this while aiming.</summary>
        internal const float Highest = -60f, Lowest = 58f;

        public static void Draw(CharacterRig rig, float pitch, float weight, float release)
        {
            if (rig.ArmL == null || rig.ArmR == null || rig.WristL == null || rig.WristR == null ||
                rig.ElbowL == null || rig.ElbowR == null || rig.Head == null) return;
            var root = rig.transform;
            var sight = root.rotation * Quaternion.Euler(Mathf.Clamp(pitch, Highest, Lowest), 0f, 0f);
            var aim = sight * Vector3.forward;
            // The string hand hooks inward along the forearm. Pivot the bow
            // around the cheek instead of levering this wrist with the camera.
            var stringHand = root.rotation * Quaternion.Euler(-77f, -31f, 0f);
            var bowHand = sight * rig.BowHand;
            var cheek = rig.Head.position + root.TransformVector(new Vector3(0.127f, 0.016f, 0.047f) * rig.Body.Head);
            var nock = cheek + stringHand * rig.BowHook;
            // Move the ray down by the shelf height and back by the palm length
            // before intersecting it with the reach sphere of the bow arm.
            var origin = nock - sight * Shelf - bowHand * rig.BowGrip;
            var toLine = origin - rig.ArmL.position;
            var radius = (Vector3.Distance(rig.ArmL.position, rig.ElbowL.position) +
                          Vector3.Distance(rig.ElbowL.position, rig.WristL.position)) * 0.98f;
            var axial = Vector3.Dot(aim, toLine);
            var length = Mathf.Sqrt(Mathf.Max(0f, radius * radius - toLine.sqrMagnitude + axial * axial)) - axial;
            var left = origin + aim * Mathf.Max(0.21f, length);
            var right = cheek + (root.right * 0.059f - aim * 0.052f) * release;
            LimbReach.Solve(rig.ArmL, rig.ElbowL, rig.WristL, left, -root.right - root.up * 0.5f, weight);
            LimbReach.Solve(rig.ArmR, rig.ElbowR, rig.WristR, right, root.right * 0.75f - root.forward - root.up * 0.42f, weight);
            rig.WristL.rotation = Quaternion.Slerp(rig.WristL.rotation, bowHand, weight);
            rig.WristR.rotation = Quaternion.Slerp(rig.WristR.rotation, stringHand * Quaternion.Euler(-18f * release, 0f, 0f), weight);
        }

    }

    // Two-bone solver shared by archery, swimming and climbing.
    internal static class LimbReach
    {
        public static void Solve(Transform arm, Transform elbow, Transform wrist, Vector3 target, Vector3 pole, float weight)
        {
            var a = arm.position;
            float upper = Vector3.Distance(a, elbow.position), lower = Vector3.Distance(elbow.position, wrist.position);
            var direction = (target - a).normalized;
            var span = Mathf.Clamp((target - a).magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.004f);
            float along = (upper * upper - lower * lower + span * span) / (2f * span);
            float off = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            var bend = Vector3.ProjectOnPlane(pole, direction).normalized;
            var pivot = direction * along + bend * off;
            var end = a + direction * span;
            var before = arm.localRotation;
            var bent = elbow.localRotation;
            arm.rotation = Quaternion.FromToRotation(elbow.position - a, pivot) * arm.rotation;
            elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position, end - elbow.position) * elbow.rotation;
            arm.localRotation = Quaternion.Slerp(before, arm.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(bent, elbow.localRotation, weight);
        }
    }
}
