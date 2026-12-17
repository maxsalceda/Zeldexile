using UnityEngine;

namespace Zeldexile.Characters
{
    public sealed partial class CharacterAnimator
    {
        internal float RunBlend;
        private float _grade, _camber, _cruise, _lead, _balancedTime, _terrainHold;

        // At steady speed use a high point at walking midstance. In a run the
        // leg acts as a spring: lowest under load, highest during suspension.
        private float PelvicHeight(float jogPath)
        {
            float cycle = (StepPhase(0f) + 0.042f) * 4f * Mathf.PI;
            // The ankle rolls ahead of the forefoot as the heel unloads.
            float ankleRoll = Mathf.Max(0f, -Mathf.Sin(cycle));
            float walk = 0.016f + 0.0078f * Mathf.Cos(cycle) + 0.005f * ankleRoll * ankleRoll;
            float loaded = Mathf.Cos((StepPhase(0f) - 0.119f) * 4f * Mathf.PI);
            float run = Mathf.Lerp(0.034f, 0.069f, RunBlend) + Mathf.Lerp(0.019f, 0.028f, RunBlend) * loaded;
            run += (1f - RunBlend) * 0.011f * (1f - loaded);
            // Keep more height on landing and through compression. Leave the
            // trailing leg room to push back during the flight phase.
            float rise = 0.024f + 0.016f * Mathf.Cos((StepPhase(0f) - 0.107f) * 4f * Mathf.PI);
            // On an incline the lower contact can be well ahead of the body.
            // During flight follow the slope under the runner, easing back
            // towards the lower support as the next leg accepts the load.
            rise += (1f - loaded) * Mathf.Min(0.005f, Mathf.Abs(_footLiftL - _footLiftR) * 0.25f);
            return Rig.HipsHeight - Mathf.Lerp(walk, run, Pace) + rise * jogPath;
        }

        // Pitch relative to the ground. Catch on the heel, roll across the
        // sole, then let the foot trail the shin until recovery.
        private static readonly AnimationCurve JogPitch = new AnimationCurve(
            WalkKey(0f, -6f, 158f), WalkKey(0.056f, 0f),
            WalkKey(0.10f, 2.7f, 112f), WalkKey(0.15f, 10f, 154f),
            WalkKey(0.21f, 19.5f, 226f), WalkKey(0.29f, 46f, 340f),
            WalkKey(0.41f, 79f, 164f), WalkKey(0.521f, 89f),
            WalkKey(0.65f, 74f, -249f), WalkKey(0.81f, 14f, -335f),
            WalkKey(0.93f, -13f), WalkKey(1f, -6f, 158f));

        private void JogBoot(Transform ankle, Transform toes, float side, float weight)
        {
            float phase = StepPhase(side > 0f ? 0.5f : 0f);
            float pitch = JogPitch.Evaluate(phase);
            var facing = transform.rotation * E(0f, side * 5f);
            ankle.rotation = S(ankle.rotation, facing * E(pitch), weight);
            float curl = -Mathf.Max(0f, pitch) * ToeFlex * Mathf.SmoothStep(0f, 1f, (0.41f - phase) / 0.14f);
            toes.localRotation = S(toes.localRotation, E(curl), weight);
        }

        // Bring the recovering ankle slightly farther forward in the mixed gait.
        // This gives the trailing leg room to unroll rather than pulling down
        // the pelvis as the next heel is about to arrive.
        private Vector3 Approach(float offset, float guide, Vector3 contact, float jogPath)
        {
            float t = StepPhase(offset);
            float arrive = Mathf.SmoothStep(0f, 1f, (t - 0.67f) / 0.24f);
            float foot = Mathf.Lerp(0.016f * Mathf.InverseLerp(0.6f, 1.6f, _groundSpeed),
                Mathf.Lerp(0.159f, -0.026f, RunBlend), Pace);
            float release = Mathf.SmoothStep(0f, 1f, (t - SupportFraction - 0.025f) / 0.155f)
                * Mathf.SmoothStep(0f, 1f, (0.645f - t) / 0.20f);
            // Retract the heel before impact so the ankle is already travelling
            // back relative to the pelvis when the sole takes weight.
            float retract = Mathf.InverseLerp(0.835f, 1f, t);
            float advance = arrive * foot + 0.052f * Pace * release
                - retract * retract * Mathf.Lerp(0.146f, 0.091f, RunBlend) * Pace;
            // Align the heel's backward speed with the ground before the pin.
            // Otherwise the frame that acquires contact determines how far the
            // knee can extend as the toe pushes off.
            float remaining = Mathf.Repeat(0.5f - t, 1f) - 0.5f;
            if (jogPath > 0f && remaining < 0.115f && remaining > -0.05f)
            {
                // Integrate a linear change of heel speed over the last part of swing.
                const float ramp = 0.045f;
                float slow = Mathf.Max(0f, remaining - 0.03f);
                float landing = _strideMetres * (0.051f + remaining - slow * slow / (2f * ramp));
                float lead = Vector3.Dot(contact - transform.position, transform.forward);
                float weight = Mathf.SmoothStep(0f, 1f, (0.115f - remaining) / 0.04f);
                advance = Mathf.Lerp(advance, landing - lead, jogPath * weight);
            }
            return transform.forward * (advance * guide);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public double PoseMicroseconds { get; private set; }
        public double FeetMicroseconds { get; private set; }
#endif

        // The sole curves precede the physical contact because the captured
        // joints are filtered. The running loop catches the ground earlier.
        private float LandingPhase => Mathf.Lerp(0.172f, 0.112f, Pace);
        private float Pace => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.85f, 3.05f, _groundSpeed));
        private float SupportFraction => Mathf.Lerp(Mathf.Lerp(0.563f, 0.508f,
            Mathf.InverseLerp(0.6f, 1.64f, _groundSpeed)), Mathf.Lerp(0.336f, 0.29f, RunBlend), Pace);
        private float StepPhase(float offset) => Mathf.Repeat(_clipProgress + offset - LandingPhase, 1f);

        private void ReadPath(Vector3 velocity, float dt)
        {
            float slope = 0f, cross = 0f;
            if (_groundSpeed > 0.08f && Rig.Walk != null && AdaptFeet)
            {
                var ahead = velocity.normalized;
                var centre = transform.position + Vector3.up * 0.55f;
                bool Surface(Vector3 origin, out RaycastHit h) => Physics.Raycast(origin, Vector3.down,
                    out h, 1.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.normal.y > 0.6f;
                if (Surface(centre + ahead * 0.48f, out var high) && Surface(centre - ahead * 0.25f, out var low))
                {
                    slope = Mathf.Clamp((high.point.y - low.point.y) / 0.73f, -0.5f, 0.5f);
                    cross = Mathf.Clamp(Vector3.Dot((high.normal + low.normal) * 0.5f, transform.right), -0.4f, 0.4f);
                }
            }
            float k = 1f - Mathf.Exp(-11f * dt);
            _grade = Mathf.Lerp(_grade, slope, k);
            _camber = Mathf.Lerp(_camber, cross, k);
        }

        // Lateral weight is maximal over the loaded boot. Less time to transfer
        // in a run means a narrower excursion. Account for the 19/s sway filter.
        private float Transfer(float speed)
        {
            var t = StepPhase(0f) + Mathf.Lerp(0.045f, 0.072f, RunBlend);
            return -Mathf.Cos((t - SupportFraction * 0.5f) * Mathf.PI * 2f)
                * Mathf.Lerp(0.024f, 0.012f, Mathf.InverseLerp(1.2f, 4f, speed));
        }

        private void CoordinateStride(ref Pose pose, float moving, float dt)
        {
            var amount = moving * (1f - _duel.Weight) * (1f - _crouchWeight)
                * (1f - Mathf.Abs(_pivot)) * (1f - _turnWeight * 0.7f);
            if (amount <= 0f || Tracking) return;

            // Left leg forward rotates the pelvis to the right. The unsupported
            // side drops during single support. The chest resists that rotation.
            var phase = (StepPhase(0f) + Mathf.Lerp(0.07f, 0.09f, RunBlend)) * 2f * Mathf.PI;
            var forward = Mathf.Cos(phase);
            var weight = Mathf.Sin(phase);
            var extension = Mathf.Sin(2f * phase);
            var yaw = Mathf.Lerp(4.7f, 5.8f, RunBlend) * forward;
            var roll = -Mathf.Lerp(2.6f, 3.4f, RunBlend) * weight - 6f * _camber;
            var pitch = Mathf.Lerp(3f, 6f, RunBlend) + 1.15f * extension;
            var old = N(pose.Hips);
            var pelvis = S(old, E(pitch, yaw, roll), amount * 0.82f);
            // Change the pelvis without rotating either femur a second time.
            var rebase = Quaternion.Inverse(pelvis) * old;
            pose.LegL = rebase * N(pose.LegL);
            pose.LegR = rebase * N(pose.LegR);
            pose.Hips = pelvis;
            pose.HipsOffsetZ -= 0.0075f * extension * amount;

            var anticipation = Source is Player.PlayerMotor m ? Mathf.Clamp(m.TurnRequest, -45f, 45f) : 0f;
            _lead = Mathf.Lerp(_lead, anticipation, 1f - Mathf.Exp(-18f * dt));
            float lean = _grade * (_grade > 0f ? 19f : 10f);
            var chest = old * N(pose.Torso);
            float turn = Mathf.DeltaAngle(0f, chest.eulerAngles.y);
            var counter = Mathf.Lerp(-6f, -14f, RunBlend) * Mathf.Cos(phase - 0.33f);
            var trunk = E(lean * amount, ((counter - turn) * Mathf.Lerp(0.24f, 0.53f, RunBlend) + 0.13f * _lead) * amount,
                (0.7f * weight + 4f * _camber) * amount) * chest;
            pose.Torso = Quaternion.Inverse(pelvis) * trunk;
            var gaze = chest * N(pose.Head);
            var keepLevel = E(lean * 0.29f, Mathf.DeltaAngle(0f, gaze.eulerAngles.y) * -0.50f + 0.24f * _lead,
                -0.58f * Mathf.DeltaAngle(0f, gaze.eulerAngles.z));
            pose.Head = Quaternion.Inverse(trunk) * S(gaze, keepLevel * gaze, amount);

            // Relax the hands in the walk and bring the forearms in as pace rises.
            var close = Mathf.Lerp(Relaxed, -46f, RunBlend);
            var flex = Mathf.Sin(phase - 0.42f);
            if (!Armed)
            {
                pose.ElbowR = S(N(pose.ElbowR), E(-90f - 11f * forward), amount * RunBlend * 0.44f);
                pose.WristR = N(pose.WristR) * E(0, (4f + 3f * flex) * amount);
                pose.FingersR = S(N(pose.FingersR), E(close - 3f * flex), amount * 0.67f);
            }
            if (!ShieldInHand)
            {
                pose.ElbowL = S(N(pose.ElbowL), E(-90f + 11f * forward), amount * RunBlend * 0.44f);
                pose.WristL = N(pose.WristL) * E(0, (-4f + 3f * flex) * amount);
                pose.FingersL = S(N(pose.FingersL), E(close + 3f * flex), amount * 0.67f);
            }
        }

        // An envelope in normalised swing time defines clearance throughout
        // double support, toe-off, knee recovery and terminal extension.
        private float SwingHeight(float offset, float gap, float jogPath)
        {
            float p = StepPhase(offset), duty = SupportFraction;
            // In a jog unload the trailing toe before the knee reaches its
            // extension limit. Leave enough time to bring the heel back under
            // the body before committing to the next support.
            float jog = Mathf.SmoothStep(0f, 1f, (_groundSpeed - 2.2f) / 0.55f);
            duty -= 0.038f * jog;
            float t = Mathf.InverseLerp(duty, 1f, p);
            // Spread the heel descent over more of the swing and ease off as
            // the leg extends. The midpoint of the descent stays in phase.
            float descent = (1f - t) / (0.295f - 0.11f * jog);
            descent = Mathf.Lerp(descent, descent * 1.25f / (1f + 0.5f * descent), jogPath);
            float amount = Mathf.SmoothStep(0f, 1f, t / (0.285f - 0.085f * jog))
                         * Mathf.SmoothStep(0f, 1f, descent);
            float walk = Mathf.Lerp(0.05f, 0.061f, Mathf.InverseLerp(0.35f, 1.6f, _groundSpeed));
            float recover = Mathf.SmoothStep(0f, 1f, t / 0.45f) * Mathf.SmoothStep(0f, 1f, (1f - t) / 0.31f);
            var height = Mathf.Lerp(walk, Mathf.Max(0.069f + 0.070f * recover, gap), RunBlend);
            return (height + 0.085f * Mathf.Abs(_grade)) * amount;
        }

        // At an edge a reach-limited IK solution can put the boot on the
        // neighbouring tread. Re-check its final footprint before rendering.
        private bool ResolveEdge(Transform hip, Transform knee, Transform ankle, Transform toes, float plane, ref Vector3 target)
        {
            float dy = SoleFloor(ankle, toes, Quaternion.identity, Vector3.zero, plane, 0f, 0f);
            if (dy < 0.002f) return dy > -0.014f;
            target = ankle.position + dy * Vector3.up;
            Reach(hip, knee, ankle, dy, Quaternion.identity, Vector3.zero);
            return true;
        }

        // Test all load-bearing patches after applying horizontal anchoring and
        // ankle rotation. The upper edge of a tread may only touch one corner.
        private float SoleFloor(Transform ankle, Transform toes, Quaternion tilt, Vector3 shift,
            float plane, float fallback, float clearance)
        {
            float floor = float.NegativeInfinity;
            var origin = ankle.position;
            foreach (var (joint, local) in Rig.Contacts)
            {
                if (joint != ankle && joint != toes) continue;
                var p = origin + shift + tilt * (joint.TransformPoint(local) - origin);
                if (Physics.Raycast(new Vector3(p.x, plane + 0.56f, p.z), Vector3.down, out var hit,
                    1.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.55f)
                    floor = Mathf.Max(floor, hit.point.y - p.y);
            }
            if (float.IsNegativeInfinity(floor)) return fallback;
            var target = Mathf.Clamp(floor + clearance, -0.41f, 0.42f);
            // Never ease through the solid tread.
            return Mathf.Max(floor, target);
        }
    }
}
