using UnityEngine;

namespace Zeldexile.Characters
{
    // The arrow follows the camera pitch. Reach the left wrist out along the
    // sightline and the right wrist to the cheek, preserving both arm lengths.
    internal static class BowPose
    {
        public static void Draw(CharacterRig rig, float pitch, float weight, float release)
        {
            if (rig.ArmL == null || rig.ArmR == null || rig.WristL == null || rig.WristR == null ||
                rig.ElbowL == null || rig.ElbowR == null || rig.Head == null) return;
            var root = rig.transform;
            var aim = root.TransformDirection(Quaternion.Euler(Mathf.Clamp(pitch, -40f, 58f), 0f, 0f) * Vector3.forward);
            var eye = rig.Head.position + root.right * 0.057f + root.up * 0.012f;
            var nock = eye + aim * 0.108f;
            // Intersect the ray from the eye with the reach sphere of the bow arm.
            var toLine = nock - rig.ArmL.position;
            var radius = (rig.ElbowL.localPosition.magnitude + rig.WristL.localPosition.magnitude) * 0.98f;
            var axial = Vector3.Dot(aim, toLine);
            var length = Mathf.Sqrt(Mathf.Max(0f, radius * radius - toLine.sqrMagnitude + axial * axial)) - axial;
            var left = nock + aim * Mathf.Max(0.21f, length);
            var right = nock - aim * (0.076f + 0.052f * release) + root.right * (0.018f + 0.059f * release);
            ArmReach.Solve(rig.ArmL, rig.ElbowL, rig.WristL, left, -root.right - root.up * 0.5f, weight);
            ArmReach.Solve(rig.ArmR, rig.ElbowR, rig.WristR, right, root.right * 0.81f - root.forward - root.up * 0.18f, weight);
        }

    }

    // Used both for holding a drawn bow and for the swimmer's overhead recovery.
    internal static class ArmReach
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
