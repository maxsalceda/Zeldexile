using UnityEngine;

namespace Zeldexile.Characters
{
    public sealed partial class CharacterAnimator
    {
        private float _bearing, _freeHands, _bearStill, _bearTime, _bearSway;

        /// <summary>The leg that carries the weight at rest is the one behind: 1 the right, -1 the left.</summary>
        private float RestSide => _standRight ? -1f : 1f;

        /// <summary>Settled on both feet with empty hands and nothing to do: only then does the hero take up a stance of their own.</summary>
        internal bool AtEase => _stillTime > 0.42f && _settleTime >= 0.33f && _easyStance >= 0.98f && _recovery > 0.45f && _crouchWeight <= 0f && _duel.Weight <= 0.01f &&
            _rest <= 0f && Mathf.Abs(_pivot) < 0.02f && Mathf.Abs(_yawRate) < 12f && !Posed && !ActionPlaying && PreviewClip == null;

        /// <summary>The hero's own way of standing, inside the relaxed stance: how wide, and on which leg.</summary>
        private void BearStance(ref Pose neutral, Quaternion hips)
        {
            var own = Rig.Bearing;
            // Half the width comes with the stop, while the boots still move; the rest and the soft knee come afterwards.
            float wide = own.Base * Mathf.SmoothStep(0f, 1f, _bearing) * Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0f, 1f, _bearStill));
            float free = own.FreeKnee * Mathf.SmoothStep(0f, 1f, _bearing) * Mathf.SmoothStep(0f, 1f, _bearStill);
            neutral.LegL = hips * E(_standRight ? -4f : -13f - free * 0.5f, -6f, -3f - wide);
            neutral.LegR = hips * E(_standRight ? -13f - free * 0.5f : -4f, 6f, 3f + wide);
            neutral.KneeL = E(_standRight ? 16f - free * 0.7f : 14f + free);
            neutral.KneeR = E(_standRight ? 14f + free : 16f - free * 0.7f);
        }

        /// <summary>
        /// The hero's own carriage over the finished ground pose. The pelvis turns under the trunk without turning the
        /// legs a second time: the feet stay where the stance or the stride put them.
        /// </summary>
        private void Bear(ref Pose pose, float moving, float dt)
        {
            var own = Rig.Bearing;
            // A weapon on its way to the sheath still belongs to the clip: the bearing waits for free hands.
            var busy = _easyStance < 0.98f || ActionPlaying || Rig.Direct != null && Rig.Direct.Weight > 0.02f && Rig.Direct.Moving == null && !Rig.Direct.AtRest;
            _freeHands = busy ? 0f : _freeHands + dt;
            var waiting = _freeHands < 0.5f;
            _bearing = Mathf.MoveTowards(_bearing, waiting ? 0f : 1f, dt * (waiting ? 6f : 1.6f));
            var weight = Mathf.SmoothStep(0f, 1f, _bearing) * _easyStance * (1f - _crouchWeight) * (1f - _duel.Weight) * (1f - Mathf.Abs(_pivot));
            _bearStill = Mathf.MoveTowards(_bearStill, _stillTime > 0.35f ? 1f : 0f, dt * (_stillTime > 0f ? 1.1f : 4f));
            _bearTime += dt;
            if (own == HeroBearing.Plain || weight <= 0f) { _bearSway = 0f; return; }

            var still = Mathf.SmoothStep(0f, 1f, _bearStill) * (1f - moving) * weight;
            var walk = moving * weight * (_settleTime < 0.33f ? 0f : 1f);
            var run = Mathf.Max(RunBlend, JogShare);
            // Nobody stands like a statue: now and then part of the weight goes back to the other leg, never on a beat.
            var given = Posed ? 0f : Mathf.SmoothStep(0f, 1f, (Mathf.PerlinNoise(_bearTime / own.Settle * 1.7f, 0.37f) - 0.42f) * 3.2f) * own.Ease;
            var load = RestSide * (1f - given) * still;

            // Walking, the side without support drops and goes ahead with its leg.
            var phase = (StepPhase(0f) + Mathf.Lerp(0.07f, 0.09f, RunBlend)) * 2f * Mathf.PI;
            var roll = own.Hip * load - own.Swing * Mathf.Sin(phase) * walk * Mathf.Lerp(1f, 0.45f, run);
            var turn = own.Turn * Mathf.Cos(phase) * walk * (1f - run);
            _bearSway = own.Shift * load;

            var old = N(pose.Hips);
            var chest = old * N(pose.Torso);
            var head = chest * N(pose.Head);
            var pelvis = E(0f, turn, roll) * old;
            // The pelvis goes over the loaded foot; the legs lean back by as much, so that no foot is dragged along.
            var lean = E(0f, 0f, -Mathf.Atan(_bearSway / 0.82f) * Mathf.Rad2Deg);
            var rebase = Quaternion.Inverse(pelvis) * lean * old;
            pose.LegL = rebase * N(pose.LegL);
            pose.LegR = rebase * N(pose.LegR);
            pose.Hips = pelvis;

            // The shoulders answer the hips the other way round; the eyes stay on the horizon.
            var shoulders = own.Shoulders * Mathf.Sin(phase) * walk * Mathf.Lerp(1f, 0.5f, run);
            var upright = -own.Chest * Mathf.Max(still, walk * (1f - run) * 0.7f);
            var trunk = E(upright, -turn * 0.5f, -roll * 0.42f + shoulders) * chest;
            pose.Torso = Quaternion.Inverse(pelvis) * trunk;
            pose.Head = Quaternion.Inverse(trunk) * E(0f, 0f, own.HeadTilt * load) * head;

            // A pace that has the runner's arms keeps them.
            var arms = still + walk * (1f - JogShare);
            if (arms <= 0f) return;
            var outward = own.ArmsOut * still + own.WalkArms * walk * (1f - JogShare);
            // The arms hang from a trunk that has just leaned: they keep to the plumb line.
            var plumb = Quaternion.Inverse(trunk) * chest;
            pose.ArmR = plumb * E(0f, 0f, outward) * N(pose.ArmR);
            pose.ElbowR = N(pose.ElbowR) * E(-own.Elbow * still);
            pose.WristR = N(pose.WristR) * E(-own.Wrist * arms, 0f, 0f);
            pose.FingersR = N(pose.FingersR) * E(-own.Fist * arms);
            if (ShieldInHand) return;
            pose.ArmL = plumb * E(0f, 0f, -outward) * N(pose.ArmL);
            pose.ElbowL = N(pose.ElbowL) * E(-own.Elbow * still);
            pose.WristL = N(pose.WristL) * E(-own.Wrist * arms, 0f, 0f);
            pose.FingersL = N(pose.FingersL) * E(-own.Fist * arms);
        }
    }
}
