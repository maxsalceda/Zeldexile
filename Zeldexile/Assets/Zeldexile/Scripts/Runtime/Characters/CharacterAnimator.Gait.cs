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
            float pitch = HeelLift(JogPitch.Evaluate(phase));
            var facing = transform.rotation * Outward(side);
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

        private void CoordinateStride(ref Pose pose, float moving, float rate, float dt)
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
            float clock = 0f, reach = 1f, turning = forward;
            if (JogShare > 0f)
            {
                // Under the runner's arms the pelvis turns on their clock too, with
                // the forward thigh and against the chest; on the stride's phase the
                // filter left it some 100 ms behind both.
                clock = JogClock(rate, dt, out _, out reach);
                turning = Mathf.Lerp(forward, Mathf.Cos(clock), JogShare);
            }
            var yaw = Mathf.Lerp(4.7f, 5.8f, RunBlend) * turning;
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
            var twist = (counter - turn) * Mathf.Lerp(0.24f, 0.53f, RunBlend);
            // Under the runner's arms the chest takes the whole turn, on their
            // clock: each shoulder comes forward with its own fist, not after it.
            if (JogShare > 0f)
                twist = Mathf.Lerp(twist, -Mathf.Lerp(9f, 18f, RunBlend) * reach * Mathf.Cos(clock) - turn, JogShare);
            var trunk = E(lean * amount, (twist + 0.13f * _lead) * amount,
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

        // A runner's arms, authored in body space like the walking arcs. One arc
        // serves both sides half a stride apart, which the two shoulders of the
        // take never were. The elbow stays folded while the fist passes the hip,
        // where the hilt juts forward on the left and the satchel hangs on the
        // right, opens at the end of the backswing and folds again coming forward.
        private void JogArms(ref Pose pose, float rate, float dt)
        {
            float w = JogShare * (1f - _crouchWeight) * (1f - _duel.Weight) * (1f - Mathf.Abs(_pivot)) * (1f - _turnWeight * 0.6f);
            if (w <= 0f || Tracking) return;
            float clock = JogClock(rate, dt, out float lead, out float reach);
            float pace = _jogPace;
            // Values at 2 m/s, at the trot (2.8) and at the run (4).
            float Paced(float slow, float trot, float run) =>
                pace < 0.4f ? Mathf.Lerp(slow, trot, pace / 0.4f) : Mathf.Lerp(trot, run, (pace - 0.4f) / 0.6f);
            var relative = Quaternion.Inverse(N(pose.Hips) * N(pose.Torso));
            // Curves that are not sines are aimed at their value plus their slope
            // over the filter rate, which undoes the filter exactly.
            float ahead = 20f * Mathf.PI * rate / blend;
            void Swing(float side, ref Quaternion arm, ref Quaternion elbow, ref Quaternion wrist)
            {
                float t = clock + (side < 0f ? Mathf.PI : 0f);
                // 1 with the fist ahead, 0 with the elbow behind.
                float front = 0.5f + 0.5f * reach * Mathf.Cos(t);
                float swing = Mathf.LerpUnclamped(-Paced(34.3f, 52f, 66f), Mathf.Lerp(4.3f, 11f, pace), front);
                // The fist passes over the pommel with the arm some 40 degrees back,
                // on the way back and on the way forward: an open elbow there drops
                // it onto the hilt. The elbow opens in one smooth pulse around the end
                // of the backswing, a little late so the fist is past the pommel
                // first, and wide enough that the forearm never whips (a narrow one
                // snaps the wrist).
                float seen = t - lead * 2f * Mathf.PI;
                float late = seen - 0.2f;
                float bend = Elbow(late) + (Elbow(late + 0.05f) - Elbow(late - 0.05f)) * ahead;
                // The shoulder rises at both ends of the swing, most behind, and
                // settles as the arm passes the hip.
                float lift = w * (Raise(seen) + (Raise(seen + 0.05f) - Raise(seen - 0.05f)) * ahead);
                if (side < 0f) _liftL = lift; else _liftR = lift;
                float back = 0.5f - 0.5f * Mathf.Cos(seen);
                // Squared, the backswing still eases in and out like a sine.
                float behind = back * back;
                float open = Pulse(late);
                float cocked = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.8f, back)) * (1f - open);
                // Behind, the elbow flares past the satchel and the sheath. Ahead,
                // the forearm turns in without the fist reaching the midline.
                float inward = Mathf.LerpUnclamped(8f, 11f, front);
                float outward = 6.5f + 17f * behind;
                // Turning the bent arm out swings the fist around the hilt and the
                // satchel on the way back without flaring the elbow any further.
                float twist = Mathf.Lerp(10f, 13f, pace) * Mathf.Max(0f, front) - 18f * behind * (1f - 0.5f * open);
                var upper = E(-swing, -side * inward, side * outward) * E(0f, -side * twist);
                arm = S(N(arm), relative * upper, w);
                elbow = S(N(elbow), E(-bend, side * 3f, -side * 4f), w);
                // The fist rides level, not hanging, while it clears the hip.
                wrist = S(N(wrist), E(-6f - 5f * Mathf.Cos(t - 0.9f) - 24f * cocked, -side * 6f, -side * 3f), w);
            }
            // A raised cosine centred on the end of the backswing, over some two
            // fifths of the stride: narrower snaps the wrist, wider opens the
            // elbow while the fist is still over the pommel.
            float Pulse(float phase)
            {
                float width = Paced(0.4f, 0.4f, 0.44f);
                float d = Mathf.Repeat(phase, 2f * Mathf.PI) - Mathf.PI;
                return Mathf.Abs(d) < Mathf.PI * width ? 0.5f + 0.5f * Mathf.Cos(d / width) : 0f;
            }
            // Folding most at the front and easing open on the way back, the elbow
            // keeps breathing between the pulses; over the pommel it stays bent.
            // A slow jog opens it less than a run: its short backswing meets the
            // pommel nearer the pulse.
            float Elbow(float phase) => Mathf.Lerp(Mathf.Lerp(90.5f, 97f, pace) + Mathf.Lerp(6.5f, 8f, pace) * Mathf.Cos(phase),
                Paced(74f, 60f, 64f), Pulse(phase));
            float Raise(float phase) => 3f * Mathf.Cos(2f * phase) - Mathf.Cos(phase);
            if (!Armed) Swing(1f, ref pose.ArmR, ref pose.ElbowR, ref pose.WristR);
            if (!ShieldInHand) Swing(-1f, ref pose.ArmL, ref pose.ElbowL, ref pose.WristL);
        }

        // The runner's arms keep their own clock and the chest turns on it too.
        // Returns the phase (radians) of the right arm, zero with that fist
        // farthest forward on screen. The pose filter delays whatever cycles with
        // the stride and trims its arc: the clock runs ahead by that delay (in
        // strides) and arcs are widened by reach, so the fist peaks together with
        // the opposite knee.
        private float JogClock(float rate, float dt, out float lead, out float reach)
        {
            float lag = rate * 2f * Mathf.PI / blend;
            // The filter steps once a frame towards that frame's own target, so
            // it trails its continuous form by half a frame less.
            lead = Mathf.Atan(lag) / (2f * Mathf.PI) - rate * dt * 0.5f;
            reach = Mathf.Sqrt(1f + lag * lag);
            // Progress at which the left thigh is farthest forward.
            float peak = Mathf.Lerp(0.009f, -0.088f, RunBlend) - lead;
            return (_clipProgress - peak) * 2f * Mathf.PI;
        }

        // From the walking arms to the runner's, by ground speed.
        private float JogShare => _jogShare;

        // Shares of the walking and the runner's arms, and the runner's pace (0 at
        // 2 m/s, 1 at 4), following the ground speed but over 0.3 s at least: a
        // step of the stick crosses the whole blend in two frames, and the elbow
        // would fold or drop 60 degrees at once. A ramp is followed exactly.
        // Through a stop the runner's arms fade on their own after the walking
        // layers are cut.
        private float _jogShare, _walkShare = 1f, _jogPace;

        private void FollowArmShares(bool active, float dt)
        {
            float step = dt / 0.3f;
            float jog = active ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.68f, 2.3f, _groundSpeed)) : 0f;
            _jogShare = Mathf.MoveTowards(_jogShare, jog, step);
            _walkShare = Mathf.MoveTowards(_walkShare, Mathf.InverseLerp(2.65f, 1.68f, _groundSpeed), step);
            // A fading runner keeps the carriage he had.
            if (active) _jogPace = Mathf.MoveTowards(_jogPace, Mathf.InverseLerp(2f, 4f, _groundSpeed), step);
        }

        // Clavicle lift asked for by the runner's arms, in degrees. Arm() spends
        // it once a frame, so it lapses whenever the arms stop asking.
        private float _liftL, _liftR;

        private float ClavicleLift(float side)
        {
            float lift = side < 0f ? _liftL : _liftR;
            if (side < 0f) _liftL = 0f; else _liftR = 0f;
            return lift;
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
