using UnityEngine;

namespace Zeldexile.Characters
{
    public sealed partial class CharacterAnimator
    {
        // Walking is authored as a path for the ankle, not joint targets competing
        // with a second constraint on the sole. Time zero is heel contact. The
        // first 54% rolls around a stationary point, then the leg passes through.
        private float _strideMetres;
        private Quaternion _toeL, _toeR;
        private const float ToeOff = 0.54f;
        private const float PushAngle = 57f, PushRate = 340f, ToeFlex = 0.4f;

        private static Keyframe WalkKey(float t, float v, float rate = 0f) => new Keyframe(t, v, rate, rate);

        // Degrees, slopes in degrees per cycle. Keeping a shared tangent across
        // lift-off and the loop seam is important for the speed of the knee.
        private static readonly AnimationCurve BootAngle = new AnimationCurve(
            WalkKey(0f, -12f, 52f), WalkKey(0.105f, 0f), WalkKey(0.246f, 0f),
            WalkKey(0.385f, 12.4f, 158f), WalkKey(0.455f, 26f, 258f),
            WalkKey(0.505f, 43f, 402f), WalkKey(ToeOff, PushAngle, PushRate),
            WalkKey(0.582f, 64f), WalkKey(0.68f, 42f, -262f),
            WalkKey(0.785f, 14f, -238f), WalkKey(0.88f, -5f, -122f),
            WalkKey(0.96f, -13f), WalkKey(1f, -12f, 52f));

        // Clearance in metres. The trailing toe clears the surface, comes close
        // again as it passes the stance foot, then the heel leads into contact.
        private static readonly AnimationCurve FreeSole = new AnimationCurve(
            WalkKey(ToeOff, 0f), WalkKey(0.625f, 0.053f), WalkKey(0.751f, 0.042f, -0.105f),
            WalkKey(0.805f, 0.037f), WalkKey(0.873f, 0.043f),
            WalkKey(0.96f, 0.013f, -0.53f), WalkKey(1f, 0f));

        private float WalkSize => Mathf.InverseLerp(0.865f, 1.55f, _strideMetres);
        private float HeelPhase => Mathf.Repeat(_clipProgress - 0.146f, 1f);

        private float WalkHeight()
        {
            // In the source clip both hips and head travel about 8 cm. Re-fit the
            // arc to our femur and tibia and keep the unequal peaks of the take.
            float t = HeelPhase * (Mathf.PI * 2f);
            float step = Mathf.Sin(t + 0.136f);
            return Rig.HipsHeight - Mathf.Lerp(0.019f, 0.041f, WalkSize)
                + Mathf.Lerp(0.013f, 0.030f, WalkSize) * step * step
                + 0.0013f * Mathf.Sin(t - 0.2f);
        }

        // Flexion in degrees, relative to heel strike. Finish swinging the shin
        // forward, yield under weight, then extend a second time over the foot.
        private static readonly AnimationCurve SupportKnee = new AnimationCurve(
            WalkKey(-0.10f, 23f, -260f), WalkKey(-0.026f, 6.5f),
            WalkKey(0f, 8.5f, 112f), WalkKey(0.095f, 17f),
            WalkKey(0.19f, 12.4f, -76f), WalkKey(0.284f, 6.8f),
            WalkKey(0.35f, 12.5f, 139f), WalkKey(0.4f, 21f, 161f));

        private float WalkSupport(float height, float weight, float incline, float dyL, Vector3 dxL, float dyR, Vector3 dxR)
        {
            // Between supports let the pelvis follow its free arc. Use the
            // grounded ankle target, including heel/toe roll, to calculate how
            // high the hip should be. The leg lengths and foot pin stay intact.
            float t = Mathf.Repeat(HeelPhase + 0.10f, 1f);
            bool left = t < 0.5f;
            float phase = (left ? t : t - 0.5f) - 0.10f;
            weight *= Mathf.SmoothStep(0f, 1f, (phase + 0.10f) / 0.055f)
                    * Mathf.SmoothStep(0f, 1f, (0.40f - phase) / 0.073f);
            var hip = left ? Rig.LegL.position : Rig.LegR.position;
            var knee = left ? Rig.KneeL.position : Rig.KneeR.position;
            var ankle = left ? Rig.AnkleL.position : Rig.AnkleR.position;
            var span = ankle - hip + (left ? dxL : dxR);
            float a = (hip - knee).magnitude, b = (knee - ankle).magnitude;
            // With a short step the heel is closer to the body. Finish
            // extending later instead of lifting the pelvis to chase it.
            float bend = SupportKnee.Evaluate(phase) + 8f * incline
                + Mathf.Clamp(_grade * 60f, 0f, 6f) * Mathf.SmoothStep(0f, 1f, (0.20f - phase) / 0.15f)
                + (1f - WalkSize) * 18f * Mathf.SmoothStep(0f, 1f, (0.006f - phase) / 0.064f);
            float lengthSq = a * a + b * b + 2f * a * b * Mathf.Cos(bend * Mathf.Deg2Rad);
            float rise = Mathf.Sqrt(Mathf.Max(0f, lengthSq - span.x * span.x - span.z * span.z));
            float desired = span.y + (left ? dyL : dyR) + rise;
            // Allow for the difference between the uphill heel and the lower
            // support plane, but don't pull the body up a ledge with the boot.
            float uphill = Mathf.Clamp(_grade * 0.25f, 0f, 0.016f);
            return height + weight * Mathf.Clamp(desired - height, -0.018f, 0.018f + uphill);
        }

        // Upper-arm arcs fitted to the two sides of heroi_andar in Blender.
        // The left elbow folds twice. The other arm sweeps through a wider
        // backswing before extending. Preserve the timing when shortening a step.
        private static readonly AnimationCurve LeftArm = new AnimationCurve(
            WalkKey(0f, -16f, -72f), WalkKey(0.074f, -20f), WalkKey(0.20f, -12f, 103f),
            WalkKey(0.33f, -1f, 66f), WalkKey(0.49f, 14f, 62f), WalkKey(0.625f, 17f),
            WalkKey(0.706f, 15f, -68f), WalkKey(0.83f, 1f, -149f), WalkKey(1f, -16f, -72f));
        private static readonly AnimationCurve RightArm = new AnimationCurve(
            WalkKey(0f, 18f), WalkKey(0.095f, 12f, -118f), WalkKey(0.22f, -1f, -76f),
            WalkKey(0.38f, -11f, -81f), WalkKey(0.561f, -22f), WalkKey(0.68f, -16f, 91f),
            WalkKey(0.83f, 0f, 119f), WalkKey(0.94f, 15f, 92f), WalkKey(1f, 18f));
        private static readonly AnimationCurve LeftFlex = new AnimationCurve(
            WalkKey(0f, 12f, 30f), WalkKey(0.14f, 19f), WalkKey(0.237f, 16f),
            WalkKey(0.39f, 26f, 55f), WalkKey(0.53f, 31f), WalkKey(0.74f, 15f, -32f),
            WalkKey(0.92f, 11f), WalkKey(1f, 12f, 30f));
        private static readonly AnimationCurve RightFlex = new AnimationCurve(
            WalkKey(0f, 25f, 37f), WalkKey(0.125f, 31f), WalkKey(0.258f, 22f, -110f),
            WalkKey(0.412f, 11f), WalkKey(0.56f, 14f, 38f), WalkKey(0.74f, 17f, 24f),
            WalkKey(0.881f, 24f), WalkKey(1f, 25f, 37f));

        // Reframe the asymmetric action in body space. The imported upper arms
        // hang well behind the ribcage and the elbows carry a permanent bend.
        // The hands trail the elbows, while the clavicles glide independently.
        private void WalkArms(ref Pose pose, float moving)
        {
            float w = _walkShare * moving * (1f - _duel.Weight)
                * (1f - Mathf.Abs(_pivot)) * (1f - _turnWeight * 0.6f);
            if (w <= 0f || Tracking) return;
            float scale = Mathf.Lerp(0.56f, 1f, WalkSize);
            var relative = Quaternion.Inverse(N(pose.Hips) * N(pose.Torso));
            float phase = _clipProgress;
            void Swing(float side, ref Quaternion arm, ref Quaternion elbow, ref Quaternion wrist)
            {
                var arc = side < 0f ? LeftArm : RightArm;
                float reach = arc.Evaluate(phase);
                float swing = (reach + 2f) / 20f;
                float swingAngle = Mathf.Lerp(-5f, reach - Mathf.Max(0f, -swing) * 4.5f, scale);
                float bend = Mathf.Lerp(15f, (side < 0f ? LeftFlex : RightFlex).Evaluate(phase), scale);
                bend -= 3.6f * Mathf.Max(0f, -swing) * scale;
                float outward = 5.5f + scale * (3.4f * (1f - swing * swing) - 1.6f * swing);
                var upper = E(-swingAngle, -side * (5f + 7f * swing), side * outward);
                arm = S(N(arm), relative * upper, 0.81f * w);
                elbow = S(N(elbow), E(-bend, side * 3f, -side * 4f), 0.83f * w);
                wrist = S(N(wrist), E(-4f + 0.23f * arc.Evaluate(Mathf.Repeat(phase - 0.085f, 1f)), -side * 7f, -side * 4f), 0.56f * w);
            }
            if (!Armed) Swing(1f, ref pose.ArmR, ref pose.ElbowR, ref pose.WristR);
            if (!ShieldInHand) Swing(-1f, ref pose.ArmL, ref pose.ElbowL, ref pose.WristL);
        }

        // The boot angles belong to the foot they were authored on. A longer one
        // lifts its heel as high with a smaller turn; eased in from the flat sole.
        private float HeelLift(float pitch) => pitch <= 0f ? pitch
            : pitch * Mathf.Lerp(1f, Rig.FootRoll, Mathf.SmoothStep(0f, 1f, pitch / 15f));

        // The feet point five degrees out, counting what the model already gives them.
        private Quaternion Outward(float side) => E(0f, side * Mathf.Max(0f, 5f - Rig.FootTurn));

        private readonly struct WalkTarget
        {
            public readonly Vector3 Shift;
            public readonly float Clearance;
            public WalkTarget(Vector3 shift, float clearance) { Shift = shift; Clearance = clearance; }
        }

        private WalkTarget PlaceBoot(Transform ankle, Transform toes, float side, float weight)
        {
            if (weight <= 0f || toes == null) return default;
            float size = WalkSize;
            float phase = Mathf.Repeat(HeelPhase + (side > 0f ? 0.5f : 0f), 1f);
            float support = Mathf.Lerp(0.603f, ToeOff, size);
            float swing = Mathf.InverseLerp(support, 1f, phase);
            float p = phase <= support ? phase * ToeOff / support : Mathf.Lerp(ToeOff, 1f, swing);
            float scale = Mathf.Lerp(0.55f, 1f, size);
            // When stepping uphill the next heel is higher. Roll the trailing
            // boot sooner to keep that knee yielding during the weight transfer.
            // Match the same launch angle and velocity at toe-off.
            float climb = Mathf.Clamp(_grade * 135f, 0f, 10f)
                        * Mathf.SmoothStep(0f, 1f, (p - 0.32f) / 0.135f)
                        * Mathf.SmoothStep(0f, 1f, (ToeOff - p) / 0.08f);
            float pitch = HeelLift((BootAngle.Evaluate(p) + climb) * scale);
            float toe = -Mathf.Max(0f, pitch) * Mathf.Lerp(ToeFlex, 0f, Mathf.SmoothStep(0f, 1f, swing * 3.5f));
            var outward = Outward(side);
            var facing = transform.rotation * outward;
            ankle.rotation = S(ankle.rotation, facing * E(pitch), weight);
            toes.localRotation = S(toes.localRotation, E(toe), weight);

            // Use the actual rig's material points. A positive pitch rolls the
            // boot around the toe, a negative pitch around the heel.
            var heel = Vector3.zero;
            var tip = Vector3.zero;
            foreach (var (joint, offset) in Rig.Contacts)
            {
                if (joint == ankle && offset.z < heel.z) heel = offset;
                if (joint == toes) tip = offset;
            }
            Vector3 Roll(float angle, float curl)
            {
                if (angle < 0f) return heel - E(angle) * heel;
                return toes.localPosition + tip - E(angle) * (toes.localPosition + E(curl) * tip);
            }

            Vector3 heelStart = Roll(-12f * scale, 0f);
            Vector3 roll = Roll(pitch, toe);
            float travel = _strideMetres;
            float lead = travel * Mathf.Lerp(0.19f, 0.178f, size);
            Vector3 step = new Vector3(side * Mathf.Lerp(0.074f, 0.061f, size), 0f, lead);
            step -= outward * Vector3.ProjectOnPlane(heelStart, Vector3.up);
            float gap = 0f;
            if (phase <= support)
            {
                step += outward * Vector3.ProjectOnPlane(roll, Vector3.up) - Vector3.forward * (travel * phase);
            }
            else
            {
                // Quintic travel in ground coordinates. Account for the boot
                // turning about the toe at departure and the heel at arrival.
                Vector3 Push(float angle)
                {
                    angle = HeelLift(angle * scale);
                    return Roll(angle, -ToeFlex * angle);
                }
                var launch = Push(PushAngle);
                var launchRate = (Push(PushAngle + 0.1f) - launch) * (10f * PushRate * ToeOff / support);
                var catchRate = (Roll(-12f * scale, 0f) - Roll(-12.1f * scale, 0f)) * (520f * scale);
                float u = swing, v = 1f - u;
                float easing = u * u * u * (10f + u * (-15f + 6f * u));
                // Let the thigh come forward as soon as the toes leave the ground.
                easing += 2.03f * u * u * v * v * v * v;
                Vector3 turn = Vector3.Lerp(launch, heelStart, easing)
                    + (launchRate * v - catchRate * u) * (u * v * (1f - support));
                float middle = Mathf.SmoothStep(0f, 1f, (Mathf.Min(u, v) - 0.06f) / 0.3f);
                turn = Vector3.Lerp(roll, turn, middle);
                step += outward * Vector3.ProjectOnPlane(turn, Vector3.up)
                    + Vector3.forward * (travel * (easing - phase));
                float passing = 16f * u * u * v * v;
                step.x += side * 0.017f * passing;
                gap = FreeSole.Evaluate(p) * Mathf.Lerp(0.91f, 1f, size);
                // Round the change of lowest point in mid-air. The hard minimum
                // would otherwise reverse the knee velocity as the sole levels.
                float delta = (E(pitch) * (heel - toes.localPosition - E(toe) * tip)).y;
                const float radius = 0.045f;
                float edge = Mathf.Max(0f, radius - Mathf.Abs(delta));
                gap += middle * edge * edge / (4f * radius);
            }
            var desired = transform.TransformPoint(step);
            return new WalkTarget(Vector3.ProjectOnPlane(desired - ankle.position, Vector3.up), gap);
        }
    }
}
