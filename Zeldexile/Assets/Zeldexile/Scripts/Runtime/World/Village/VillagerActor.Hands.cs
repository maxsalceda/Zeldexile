using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// Hands that hold things. Over the pose of the clip each arm may be taken, with elbow and wrist, to where the work
    /// asks: the pipe to the lips, the hammer to the iron, the fan before the face. The works themselves are in
    /// VillagerActor.Life.cs; the bones of the fingers come from Tools/Moradores/mor_esqueleto.py. Bodies without that card do none of it.
    /// </summary>
    public sealed partial class VillagerActor
    {
#pragma warning disable 0649
        [Serializable]
        private sealed class Grip { public float[] at, along, fingers; }

        [Serializable]
        private sealed class HandsCard
        {
            public Grip D, E;
            /// <summary>The lips, and how far the back is behind the middle of the chest.</summary>
            public float[] boca, olhos;
            public float costas;
        }
#pragma warning restore 0649

        private sealed class Arm
        {
            internal Transform Upper, Lower, Hand, Tool;
            /// <summary>What each bone adds to a frame that looks along it and has the hinge of the elbow for its up.</summary>
            internal Quaternion UpperFrame, LowerFrame, HandRest, Hold;
            internal Vector3 Fist;
            internal VillagerJoints.Palm Palm;
            /// <summary>What the hand is shaped for: nothing, or the thing in it.</summary>
            internal CampCraft.Prop? For;
            internal Fingers Pose;
            internal readonly float[] Around = new float[3];
            internal float Weight, Size, Radius, Swivel, SwivelRate, Slip, SlipRate, Roll, RollRate;
            /// <summary>How far the hand is on its way to something that lies there; below 0 it goes by itself.</summary>
            internal float Drive = -1f;
            internal CampCraft.Prop Kind;

            // The goal of the frame: the fist, its turn and where the elbow points.
            internal bool Busy;
            internal Vector3 At, Pole;
            internal Quaternion Turn;

            /// <summary>Whether it only hangs there, and the goal it leaves for another one, in the axes of the body.</summary>
            internal bool Idle, WasIdle;
            internal float Mix = 1f;
            /// <summary>Just shaped for another thing: what is left of the turn it had before.</summary>
            internal bool Regrip;
            internal Quaternion Was = Quaternion.identity, Drift = Quaternion.identity;
            internal float Left;
            /// <summary>From the wrist to the middle of the fist, in the axes of the body: it goes over from one hold to the next with the turn.</summary>
            internal Vector3 Offset, OffsetFrom;
            /// <summary>How much the wrist is kept within its limits: not while the hand works a tool, where the tool says how it turns.</summary>
            internal float Keep = 1f;
            internal Vector3 FromAt, FromPole, LastAt, LastPole;
            internal Quaternion FromTurn = Quaternion.identity, LastTurn = Quaternion.identity;

            internal Quaternion Held => Hand.rotation * Hold;
            /// <summary>What it holds: a handle slants in the palm where the wrist would have to break sideways.</summary>
            internal Quaternion Carried => Hand.rotation * Quaternion.Inverse(Give) * Hold * Quaternion.AngleAxis(-Roll, Vector3.up);
            internal Quaternion Give => Quaternion.AngleAxis(Slip, Palm.Down);
            internal Vector3 Middle => Hand.position + Hand.rotation * Fist;
        }

        private const float Beat = 1.15f, Impact = 0.72f, Pause = 2.9f;
        private const int Blows = 6;
        /// <summary>How far in front of him the iron lies: on the far half of the anvil, so the hammer has room before it.</summary>
        private const float Iron = 0.510f;

        private Arm _right, _left;
        private VillagerJoints _joints;
        private Transform _chest, _spine, _blade;
        private Vector3 _lips, _bladeAt, _bladeLow;
        /// <summary>Where the two straps are along the blade.</summary>
        private const float Strap = 0.20f;
        private CampCraft.Prop? _keeps;
        /// <summary>Her flounces take room under a quilt.</summary>
        private bool _fan => _keeps == CampCraft.Prop.Fan;
        private float _act, _raise, _sip;
        private bool _struck;
        private Transform _tongue;
        private ParticleSystem _wisp, _breath, _sparks;
        private AudioSource _ring;
        private static AudioClip _tink;
        private static Wayside.CampAir _camp;

        /// <summary>Stays at the work while talking: only the head turns.</summary>
        internal bool Rooted => At.Seat > 0f || _craft.HasValue && _free > 0f;

        /// <summary>For the tests: how far the fist of a busy arm is from where it should be (m).</summary>
        internal float Slack { get; private set; }
        internal string Gap => $"direita {Tell(_right)}, esquerda {Tell(_left)}, chão {_floor - transform.position.y:0.000}";
        private string Tell(Arm arm)
        {
            if (arm == null || !arm.Busy) return "livre";
            Vector3 P(Vector3 p) => transform.InverseTransformPoint(p);
            return $"{Short(arm):0.000} (ombro {P(arm.Upper.position):F2}, braço {Vector3.Distance(arm.Upper.position, arm.Lower.position):0.00}+{Vector3.Distance(arm.Lower.position, arm.Hand.position):0.00}, punho {arm.Fist.magnitude:0.00}, alvo {P(arm.At):F2}, pulso {P(arm.At - arm.Turn * Quaternion.Inverse(arm.Hold) * arm.Fist):F2})";
        }
        /// <summary>For the captures: the skeleton, the skin seen from close by and what is held or worn.</summary>
        internal Animator Body => _animator;
        internal SkinnedMeshRenderer Skin => _near;
        internal IEnumerable<Transform> Things
        {
            get { foreach (var thing in new[] { _right?.Tool, _left?.Tool, _blade }) if (thing != null) yield return thing; }
        }

        private static float Short(Arm arm) => arm != null && arm.Busy && arm.Weight > 0.99f ? Vector3.Distance(arm.Middle, arm.At) : 0f;

        // ------------------------------------------------------------------------------------------------ building

        /// <summary>Called with the body still in the pose of the model, looking at +Z.</summary>
        private void SetHands(TextAsset card, TextAsset rig)
        {
            if (card == null || rig == null) return;
            var c = JsonUtility.FromJson<HandsCard>(card.text);
            _right = Take(c.D, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            _left = Take(c.E, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            _joints = new VillagerJoints(transform, _animator, rig.text);
            for (var i = 0; i < 2; i++)
            {
                _shinOwn[i] = _shin[i].localRotation;
                _thighSide[i] = Quaternion.Inverse(_thigh[i].rotation) * -transform.right;
            }
            _right.Palm = _joints.Right;
            _left.Palm = _joints.Left;
            Grasp(_right, null, true);
            Grasp(_left, null, true);
            _chest = _animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? _animator.GetBoneTransform(HumanBodyBones.Chest) ?? _animator.GetBoneTransform(HumanBodyBones.Spine);
            _spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
            _hipsFrame = Quaternion.Inverse(_hips.rotation) * transform.rotation;
            _chestFrame = Quaternion.Inverse(_chest.rotation) * transform.rotation;
            _lips = Quaternion.Inverse(_head.rotation) * (transform.TransformPoint(Point(c.boca)) - _head.position);
            _between = Quaternion.Inverse(_head.rotation) * (transform.TransformPoint(Point(c.olhos)) - _head.position);

            foreach (var bone in _head.GetComponentsInChildren<Transform>()) if (bone.name == "zx_chapeu") _hat = bone;
            if (_hat != null) (_hatRest, _hatAt, _nip) = (_hat.localRotation, _hat.localPosition, VillagerJoints.Pinch(_right.Palm, 0.008f));
            var smith = false;
            foreach (var stop in Definition.Day)
                foreach (var post in stop.Posts)
                    switch (post.Duty)
                    {
                        case Duty.Smoke: _keeps = CampCraft.Prop.Pipe; break;
                        case Duty.Fan: _keeps = CampCraft.Prop.Fan; break;
                        case Duty.Lick: _keeps = CampCraft.Prop.Lollipop; break;
                        case Duty.Smith: smith = true; break;
                    }

            if (_keeps == CampCraft.Prop.Pipe)
            {
                // Short steps, for his years.
                _short = 0.80f;
                _stride = _scale * _short;
                _wisp = Fume("Fumaça do cachimbo", 4.5f, 0.016f, 0.034f, 0.10f);
                _breath = Fume("Baforada", 0f, 0.022f, 0.042f, 0.62f);
                // Out of the lips in a jet that the air stops within two hands, thick at first; then it hangs and frays.
                var jet = _breath.main;
                jet.maxParticles = 110;
                jet.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.1f);
                var drag = _breath.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.limit = 0.05f;
                drag.dampen = 0.07f;
                var tint = _breath.colorOverLifetime;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.91f, 0.94f, 1f), 1f) },
                    new[] { new GradientAlphaKey(0.25f, 0f), new GradientAlphaKey(0.52f, 0.10f), new GradientAlphaKey(0.22f, 0.42f), new GradientAlphaKey(0f, 1f) });
                tint.color = fade;
            }
            if (Definition.Id == "matinta")
            {
                _short = 0.86f;
                _stride = _scale * _short;
                _joints.Girth = 1.20f;
            }
            if (!smith) return;
            _blade = Thing(CampCraft.Prop.Greatsword);
            // The upper strap goes with the chest and the lower one with the belt; both places were measured on the skin of the back.
            _bladeAt = Quaternion.Inverse(_chest.rotation) * (transform.TransformPoint(new Vector3(0.100f, 1.377f, -c.costas - 0.030f)) - _chest.position);
            _bladeLow = Quaternion.Inverse(_hips.rotation) * (transform.TransformPoint(new Vector3(-0.106f, 1.013f, -0.197f)) - _hips.position);
            _joints.Girth = 1.35f;
            _sparks = CampfireLook.Plume(transform, false);
            _sparks.name = "Faíscas da bigorna";
            _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _sparks.main;
            main.prewarm = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 3.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.020f);
            main.gravityModifier = 0.9f;
            var emission = _sparks.emission;
            emission.rateOverTime = 0f;
            var shape = _sparks.shape;
            shape.radius = 0.02f;
            shape.angle = 64f;
            _sparks.Play();
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _ring = new GameObject("Bigorna") { layer = 2 }.AddComponent<AudioSource>();
            _ring.transform.SetParent(transform, false);
            _ring.playOnAwake = false;
            _ring.spatialBlend = 1f;
            _ring.rolloffMode = AudioRolloffMode.Linear;
            _ring.minDistance = 2.5f;
            _ring.maxDistance = 26f;
            _ring.dopplerLevel = 0f;
        }

        private static Vector3 Point(float[] p) => new Vector3(p[0], p[1], p[2]);

        private Arm Take(Grip grip, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand)
        {
            var arm = new Arm { Upper = _animator.GetBoneTransform(upper), Lower = _animator.GetBoneTransform(lower), Hand = _animator.GetBoneTransform(hand) };
            // An elbow at rest folds to the front.
            Vector3 u = (arm.Lower.position - arm.Upper.position).normalized, f = (arm.Hand.position - arm.Lower.position).normalized;
            var hinge = Vector3.Cross(u, transform.forward).normalized;
            arm.UpperFrame = Quaternion.Inverse(Quaternion.LookRotation(u, hinge)) * arm.Upper.rotation;
            arm.LowerFrame = Quaternion.Inverse(Quaternion.LookRotation(f, hinge)) * arm.Lower.rotation;
            arm.HandRest = Quaternion.Inverse(arm.Lower.rotation) * arm.Hand.rotation;
            return arm;
        }

        /// <summary>The turn of a fist: exactly along the thumb, as near as it gets to where the fingers would point.</summary>
        private static Quaternion Turned(Vector3 along, Vector3 fingers) => Quaternion.LookRotation(Vector3.ProjectOnPlane(fingers, along), along);

        private Transform Thing(CampCraft.Prop kind)
        {
            var thing = new GameObject(kind.ToString()) { layer = 2 }.transform;
            thing.SetParent(transform, false);
            thing.gameObject.AddComponent<MeshFilter>().sharedMesh = CampCraft.PropMesh(kind);
            var renderer = thing.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = VillageLife.PropPaint;
            renderer.forceRenderingOff = !_shown;
            return thing;
        }

        private ParticleSystem Fume(string name, float rate, float small, float large, float speed)
        {
            var ps = CampfireLook.Plume(transform, true);
            ps.name = name;
            FireLook.Whiff(ps);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.prewarm = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed * 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(small, large);
            main.startColor = new Color(0.93f, 0.94f, 0.97f, 0.62f);
            main.gravityModifier = -0.012f;
            var shape = ps.shape;
            shape.radius = 0.005f;
            shape.angle = 9f;
            var size = ps.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 4.2f));
            var emission = ps.emission;
            emission.rateOverTime = rate;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------------------------------------ each frame

        private Vector3 Here(float right, float up, float front)
        {
            var root = transform.position;
            root.y = _floor + up;
            return root + transform.rotation * new Vector3(right, 0f, front);
        }

        private Vector3 Way(float right, float up, float front) => transform.rotation * new Vector3(right, up, front);
        private Vector3 Lips => _head.position + _head.rotation * _lips;
        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);

        private void Hands(float dt)
        {
            if (_right == null) return;
            var settled = Step == Phase.Settled;
            var duty = settled ? Goal.Duty : Duty.Stand;
            var abed = _joints != null ? Abed : Goal.Duty == Duty.Sleep && Step != Phase.Walking && Step != Phase.Rising;
            var post = Goal.Duty == Duty.Smith || Goal.Duty == Duty.Brew || Goal.Duty == Duty.Braid;
            if (post && !_craft.HasValue)
            {
                _benchAt = At.At;
                _benchYaw = At.Yaw;
                // Who braids has no tool that waits by the work.
                _bench = Goal.Duty != Duty.Braid;
                if (settled) _craft = Goal.Duty;
            }
            if (_craft.HasValue) Free(dt, settled && _craft == Goal.Duty && Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, At.Yaw)) < 5f);
            else Free(dt, settled && !abed);
            if (_craft.HasValue && _free <= 0f && !(settled && post)) _craft = null;
            if (_craft.HasValue) duty = _craft.Value;
            _right.Drive = _left.Drive = -1f;
            _right.Busy = _left.Busy = _right.Idle = _left.Idle = false;
            _right.Pose = _left.Pose = Fingers.Rest;
            _spin = 0f;
            _mouth = default;
            _work = null;
            CampCraft.Prop? right = abed || _night || Kept > 0.5f ? (CampCraft.Prop?)null : _keeps, left = Elder && !abed && Caned < 1f ? CampCraft.Prop.Cane : (CampCraft.Prop?)null;
            var reaching = _craft.HasValue && _free > 0f;
            if (reaching && duty == Duty.Smith) { right = CampCraft.Prop.Hammer; left = CampCraft.Prop.Tongs; }
            else if (reaching && duty == Duty.Brew) right = CampCraft.Prop.Ladle;
            var mug = _joints != null && settled && duty == Duty.Drink && At.Seat > 0f && _listener == null && Partner == null;
            Grasp(_right, mug ? CampCraft.Prop.Mug : right);
            Grasp(_left, left);
            if (mug) Sip();
            switch (duty)
            {
                case Duty.Smith: if (reaching) Smith(dt); break;
                case Duty.Brew: if (reaching) Brew(dt); break;
                case Duty.Braid: if (reaching) Braid(); break;
                default:
                    if (_night && !abed) { Evening(dt); break; }
                    if (abed || _keeps == null) break;
                    if (Kept > 0f) { }
                    else if (_keeps == CampCraft.Prop.Fan) Fan(settled);
                    else if (_keeps == CampCraft.Prop.Lollipop) Lick();
                    else if (duty == Duty.Smoke) Smoke();
                    if (Elder) { if (Caned < 1f) Lean(dt); }
                    else if (settled && At.Seat > 0f) OnKnee();
                    break;
            }

            if (_joints != null && !reaching && (_listener == null || Plated && _upFor < 0.8f || _night && _seated > 0.5f) && Partner == null && Time.time >= _waveUntil && _abed < 0.97f && !_marching && _speed < 0.30f)
                foreach (var arm in new[] { _right, _left })
                {
                    if (arm.Busy) continue;
                    arm.Idle = true;
                    var (at, turn, pole) = Hanging(arm);
                    if (_night) Resting(arm, ref at, ref turn, ref pole);
                    (arm.Busy, arm.At, arm.Turn, arm.Pole, arm.Pose) = (true, at, turn, pole, _seated > 0.5f ? Fingers.Knee : Belted(arm) > 0.5f ? Fingers.Waist : Fingers.Rest);
                    // While the legs are being crossed the hands hold the body up from behind.
                    var props = _abed > 0f ? Glided(Mathf.InverseLerp(0f, 0.22f, _abed)) : Span(_cross, 0f, 0.16f, 0.70f, 0.92f);
                    if (props <= 0f) continue;
                    Push(arm, ref arm.At, ref arm.Turn, ref arm.Pole, props);
                    if (_abed <= 0f)
                    {
                        if (props > 0.5f) arm.Pose = Fingers.Flat;
                        continue;
                    }
                    if (_abed > 0.1f) arm.Pose = Fingers.Flat;
                    arm.Drive = 1f - Rise(_abed, 0.70f, 0.96f);
                }
            else if (_joints != null && Plated && _listener != null && !reaching) { Settle(_right, dt); Settle(_left, dt); }
            else _belted[0] = _belted[1] = 0f;

            PutAway();
            Bend(_right, dt);
            Bend(_left, dt);
            Beside(_right);
            Beside(_left);
            Upon(_right);
            Upon(_left);
            Fill(_right, right ?? (Stows && _keeps.HasValue ? _keeps : Left(_right)), dt);
            Fill(_left, Elder ? CampCraft.Prop.Cane : left ?? Left(_left), dt);
            Close(_right, mug || right.HasValue && (!reaching || Armed), dt);
            Close(_left, left.HasValue && (!reaching || Armed) && Caned < Leaned, dt);
            _canedWas = Caned;
            Slack = Mathf.Max(Short(_right), Short(_left));
            if (_blade != null) Sheathe();
            Lap();
            Vapours(dt);
        }

        /// <summary>Sitting down, lying down and getting up the thighs come up between the hands: a hand goes round them, never through.</summary>
        private void Beside(Arm arm)
        {
            if (_joints == null || _seated <= 0.02f && _abed <= 0.02f) return;
            var hand = arm.Hand;
            var kept = hand.rotation;
            var o = arm == _right ? 1f : -1f;
            var round = 0.078f * _scale;
            for (var pass = 0; pass < 2; pass++)
            for (var leg = 0; leg < 2; leg++)
            for (var tip = 0; tip < 2; tip++)
            {
                Vector3 a = _thigh[leg].position, along = _shin[leg].position - a, p = hand.position + kept * (arm.Fist + arm.Palm.Front * (tip * 0.065f * _scale));
                var off = p - a - along * Mathf.Clamp(Vector3.Dot(p - a, along) / along.sqrMagnitude, 0.12f, 1.05f);
                var far = off.magnitude;
                if (far >= round || far < 1e-4f) continue;
                var way = (off / far + (Vector3.up + Way(o * 0.6f, 0f, 0f)) * (1f - far / round)).normalized;
                var shoulder = arm.Upper.position;
                arm.Upper.rotation = Quaternion.FromToRotation(p - shoulder, p + way * (round - far) - shoulder) * arm.Upper.rotation;
                hand.rotation = kept;
            }
        }

        /// <summary>A handle crosses the palm from the root of the little finger to the first joint of the index.</summary>
        private static readonly Quaternion Slant = Quaternion.Euler(24f, 0f, 0f);

        private void Strike()
        {
            if (!_shown || _free < 0.97f) return;
            if (_camp == null) _camp = FindAnyObjectByType<Wayside.CampAir>();
            if (_camp != null) _camp.Stoked = 1f;
            var at = Here(0.09f, 0.915f, Iron);
            _sparks.transform.position = at;
            _sparks.Emit(UnityEngine.Random.Range(9, 17));
            if (_ring == null) return;
            if (_tink == null) _tink = Tink();
            _ring.transform.position = at;
            _ring.pitch = UnityEngine.Random.Range(0.96f, 1.05f);
            _ring.PlayOneShot(_tink, UnityEngine.Random.Range(0.17f, 0.24f));
        }

        /// <summary>Iron on iron: a dull knock and a few partials that die at different paces.</summary>
        private static AudioClip Tink()
        {
            const int rate = 44100;
            var data = new float[(int)(rate * 0.85f)];
            var partials = new[] { (1480f, 0.50f, 6.5f), (2347f, 0.34f, 8.5f), (3610f, 0.20f, 12f), (5230f, 0.10f, 19f), (232f, 0.55f, 46f) };
            uint noise = 91u;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)rate;
                var v = 0f;
                foreach (var (hertz, loud, fade) in partials) v += loud * Mathf.Exp(-fade * t) * Mathf.Sin(2f * Mathf.PI * hertz * t);
                noise = noise * 1664525u + 1013904223u;
                v += ((noise >> 16) / 32768f - 1f) * 0.45f * Mathf.Exp(-190f * t);
                data[i] = v * 0.55f * Mathf.Clamp01(t * 2500f) * Mathf.Clamp01((0.85f - t) * 12f);
            }
            var clip = AudioClip.Create("Bigorna", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }

        /// <summary>The great sword crosses the back; by the bed it leans on the wall.</summary>
        private void Sheathe()
        {
            if (_night && _corner != null && _corner.Hook.HasValue)
            {
                var (peg, hung) = _corner.Hook.Value;
                _blade.SetPositionAndRotation(peg, hung);
                _joints.Lid = null;
                return;
            }
            Yield(_dt);
            var (at, turn) = Blade(Stows ? _stow : 0f);
            _blade.SetPositionAndRotation(at, turn);
            _joints.Lid = Stows && _stow > Takes ? ((Vector3, Vector3, Vector3)?)null : (at, turn * Vector3.down, turn * Vector3.back);
        }

        // ------------------------------------------------------------------------------------------------ arms

        private void Bend(Arm arm, float dt)
        {
            Reach(arm, dt);
            if (_joints == null) return;
            // Taking or leaving a thing the hand turns from one hold to the other, never between two frames.
            if (_snap) arm.Left = 0f;
            else if (arm.Regrip) (arm.Drift, arm.Left) = (arm.Was * Quaternion.Inverse(arm.Hand.localRotation), 1f);
            arm.Regrip = false;
            if (arm.Left > 0f)
            {
                arm.Hand.localRotation = Quaternion.Slerp(Quaternion.identity, arm.Drift, Glided(arm.Left)) * arm.Hand.localRotation;
                arm.Left -= dt / 0.40f;
            }
            arm.Was = arm.Hand.localRotation;
        }

        private void Reach(Arm arm, float dt)
        {
            arm.Weight = arm.Drive >= 0f ? arm.Drive : _snap ? (arm.Busy ? 1f : 0f) : Mathf.MoveTowards(arm.Weight, arm.Busy ? 1f : 0f, dt * 1.9f);
            // Bottles at the belt: her arms keep clear of them whatever the clip does.
            if (_joints != null && Definition.Id == "matinta" && arm.Weight < 1f) arm.Upper.rotation = Quaternion.AngleAxis((arm == _right ? 10f : -7f) * (1f - Ease(arm.Weight)) * (1f - _abed), transform.forward) * arm.Upper.rotation;
            Loosen(arm);
            Pass(arm, dt);
            if (arm.Weight <= 0f) { arm.Slip = arm.SlipRate = arm.Roll = arm.RollRate = 0f; return; }

            Transform upper = arm.Upper, lower = arm.Lower, hand = arm.Hand, collar = upper.parent;
            Quaternion wasCollar = collar.localRotation, wasUpper = upper.localRotation, wasLower = lower.localRotation, wasHand = hand.localRotation;
            var turn = arm.Turn * Quaternion.AngleAxis(arm.Roll, Vector3.up) * Quaternion.Inverse(arm.Hold);
            var plain = turn;
            if (_joints != null) turn *= arm.Give;
            var offset = turn * arm.Fist;
            if (_joints != null)
            {
                var body = transform.rotation;
                if (arm.Regrip) arm.OffsetFrom = arm.Offset;
                if (!_snap && (arm.Regrip || arm.Left > 0f)) offset = Vector3.Lerp(offset, body * arm.OffsetFrom, arm.Regrip ? 1f : Glided(arm.Left));
                arm.Offset = Quaternion.Inverse(body) * offset;
            }
            var wrist = arm.At - offset;
            // The collar bone goes along with an arm that reaches far or high.
            var lead = Quaternion.FromToRotation(upper.position - collar.position, wrist - collar.position);
            collar.rotation = Quaternion.Slerp(Quaternion.identity, lead, 0.13f) * collar.rotation;
            // A hand that goes down does not pull the shoulder after it.
            Square(arm == _right ? 1 : 0);
            Vector3 shoulder = upper.position, to = wrist - shoulder;
            float a = Vector3.Distance(shoulder, lower.position), b = Vector3.Distance(lower.position, hand.position);
            // An arm never locks: the last centimetre is the back's to give.
            var reach = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.02f, a + b - 0.004f);
            // It comes to its full length slower and slower.
            const float soft = 0.022f;
            var whole = a + b - 0.003f;
            if (_joints != null && reach > whole - soft) reach = whole - soft * Mathf.Exp(-(to.magnitude - whole + soft) / soft);
            var way = to.normalized;
            var pole = Vector3.ProjectOnPlane(arm.Pole, way).normalized;
            var cos = Mathf.Clamp((a * a + reach * reach - b * b) / (2f * a * reach), -1f, 1f);
            Vector3 Elbow(float swivel) => shoulder + way * (a * cos) + Quaternion.AngleAxis(swivel, way) * pole * (a * Mathf.Sqrt(1f - cos * cos));
            // The elbow goes where the wrist needs it: a hand bends little to the sides and not much more up and down.
            if (_joints != null && dt > 0f)
            {
                float best = float.MaxValue, turned = 0f, before = 0f, after = 0f, last = 0f;
                for (var s = -77f; s <= 77f; s += 11f)
                {
                    var cost = Strain(arm, turn, shoulder + way * reach - Elbow(s), Elbow(s) - shoulder) + 0.16f * s * s;
                    if (cost < best) { best = cost; turned = s; before = last; after = -1f; }
                    else if (after < 0f) after = cost;
                    last = cost;
                }
                if (turned > -76f && turned < 76f && after > 0f && before + after - 2f * best > 1e-3f) turned += 11f * 0.5f * (before - after) / (before + after - 2f * best);
                arm.Swivel = _snap || arm.Weight < 0.05f ? turned : Mathf.SmoothDamp(arm.Swivel, turned, ref arm.SwivelRate, _craft == Duty.Smith ? 0.55f : 0.16f, 400f, dt);
            }
            var elbow = Elbow(_joints != null ? arm.Swivel : 0f);
            Vector3 u = (elbow - shoulder).normalized, f = (shoulder + way * reach - elbow).normalized;
            if (_joints != null && dt > 0f)
            {
                var (_, aside) = Wrist(arm, plain, f);
                // A turn about the palm: which way takes the hand back in line is asked, not assumed.
                var (_, nudged) = Wrist(arm, plain * Quaternion.AngleAxis(5f, arm.Palm.Down), f);
                var give = arm.Busy ? Mathf.Clamp(Mathf.Sign(aside) * Mathf.Max(0f, Mathf.Abs(aside) - 18f), -34f, 34f) * -Mathf.Sign(nudged - aside) : 0f;
                arm.Slip = _snap || arm.Weight < 0.05f ? give : Mathf.SmoothDamp(arm.Slip, give, ref arm.SlipRate, 0.14f, 300f, dt);
            }
            if (_joints != null && dt > 0f && arm.Kind == CampCraft.Prop.Ladle && arm.Tool != null)
            {
                // A hand may take a round shaft from any side: it goes where the wrist is easy.
                float least = float.MaxValue, best = 0f;
                for (var a0 = -70f; a0 <= 70f; a0 += 10f)
                {
                    var cost = Strain(arm, arm.Turn * Quaternion.AngleAxis(a0, Vector3.up) * Quaternion.Inverse(arm.Hold), f, u) + 0.10f * a0 * a0;
                    if (cost < least) { least = cost; best = a0; }
                }
                arm.Roll = _snap || arm.Weight < 0.05f ? best : Mathf.SmoothDamp(arm.Roll, best, ref arm.RollRate, 0.22f, 200f, dt);
            }
            var hinge = Vector3.Cross(u, f);
            if (hinge.sqrMagnitude < 1e-6f) hinge = Vector3.Cross(way, -pole);
            // The turn of the wrist is spread along the forearm by the joints of the skin.
            upper.rotation = Quaternion.LookRotation(u, hinge) * arm.UpperFrame;
            lower.rotation = Quaternion.LookRotation(f, hinge) * arm.LowerFrame;
            hand.rotation = turn;
            if (_joints != null)
            {
                var keep = _craft.HasValue && _craft != Duty.Braid && _free > 0f && Armed ? 0f : 1f;
                if (_snap) arm.Keep = keep;
                else if (dt > 0f) arm.Keep = Mathf.MoveTowards(arm.Keep, keep, dt / 0.55f);
                if (arm.Keep > 0f) Spare(arm, f, Ease(arm.Keep));
            }
            if (arm.Weight >= 1f) return;
            var w = Ease(arm.Weight);
            collar.localRotation = Quaternion.Slerp(wasCollar, collar.localRotation, w);
            upper.localRotation = Quaternion.Slerp(wasUpper, upper.localRotation, w);
            lower.localRotation = Quaternion.Slerp(wasLower, lower.localRotation, w);
            hand.localRotation = Quaternion.Slerp(wasHand, hand.localRotation, w);
        }

        /// <summary>From rest to a work and back the goal of a hand goes over from one to the other; let go, it stays with the body.</summary>
        private void Pass(Arm arm, float dt)
        {
            var body = transform.rotation;
            var here = transform.position;
            if (!arm.Busy)
            {
                arm.At = here + body * arm.LastAt;
                arm.Turn = body * arm.LastTurn;
                arm.Pole = body * arm.LastPole;
                return;
            }
            if (_snap || arm.Weight < 0.03f) arm.Mix = 1f;
            else if (arm.Idle != arm.WasIdle) (arm.Mix, arm.FromAt, arm.FromTurn, arm.FromPole) = (0f, arm.LastAt, arm.LastTurn, arm.LastPole);
            arm.WasIdle = arm.Idle;
            if (arm.Mix < 1f)
            {
                arm.Mix = Mathf.Min(1f, arm.Mix + dt / 0.85f);
                var k = Glided(arm.Mix);
                arm.At = Vector3.Lerp(here + body * arm.FromAt, arm.At, k) + body * new Vector3((arm == _right ? 0.05f : -0.05f), 0f, 0.05f) * Mathf.Sin(k * Mathf.PI);
                arm.Turn = Quaternion.Slerp(body * arm.FromTurn, arm.Turn, k);
                arm.Pole = Vector3.Slerp(body * arm.FromPole, arm.Pole, k);
            }
            arm.LastAt = Quaternion.Inverse(body) * (arm.At - here);
            arm.LastTurn = Quaternion.Inverse(body) * arm.Turn;
            arm.LastPole = Quaternion.Inverse(body) * arm.Pole;
        }

        /// <summary>The clips hang the empty hands bent to the side, as no wrist does: most of that goes.</summary>
        private void Loosen(Arm arm)
        {
            if (_joints == null) return;
            var f = (arm.Hand.position - arm.Lower.position).normalized;
            var (_, aside) = Wrist(arm, arm.Hand.rotation, f);
            var over = Mathf.Abs(aside) - 10f;
            if (over <= 0f) return;
            var (_, nudged) = Wrist(arm, arm.Hand.rotation * Quaternion.AngleAxis(5f, arm.Palm.Down), f);
            arm.Hand.rotation *= Quaternion.AngleAxis(-Mathf.Sign(aside) * Mathf.Sign(nudged - aside) * over * 0.70f, arm.Palm.Down);
        }

        /// <summary>On the way from one gesture to another no wrist breaks: what is past its limits it does not do.</summary>
        private static void Spare(Arm arm, Vector3 f, float share)
        {
            var hand = arm.Hand.rotation;
            Vector3 fingers = hand * arm.Palm.Front, palm = hand * arm.Palm.Down, thumb = hand * arm.Palm.Toward;
            float t = Vector3.Angle(f, fingers), x = Vector3.Dot(f, palm), y = Vector3.Dot(f, thumb), h = Mathf.Sqrt(x * x + y * y);
            if (t < 20f || h < 1e-4f) return;
            // Straight back towards the forearm, to the edge of an oval: far to the palm and to the back, little to the sides.
            var most = h / Mathf.Sqrt(x * x / (64f * 64f) + y * y / (28f * 28f));
            // It gives in softly, a few degrees before the edge.
            var over = t - most;
            over = over < -8f ? 0f : over > 8f ? over : (over + 8f) * (over + 8f) / 32f;
            if (over > 0f) arm.Hand.rotation = Quaternion.AngleAxis(over * share, Vector3.Cross(fingers, f)) * hand;
        }

        /// <summary>The angle between the forearm and the hand, shared between bending to the palm and to the thumb.</summary>
        private static (float bend, float aside) Wrist(Arm arm, Quaternion hand, Vector3 f)
        {
            Vector3 fingers = hand * arm.Palm.Front, palm = hand * arm.Palm.Down, thumb = hand * arm.Palm.Toward;
            float t = Vector3.Angle(f, fingers), x = -Vector3.Dot(f, palm), y = -Vector3.Dot(f, thumb), h = Mathf.Max(1e-4f, Mathf.Sqrt(x * x + y * y));
            return (t * x / h, t * y / h);
        }

        /// <summary>What a pose of the forearm costs the wrist, and an elbow the ribs it would go through.</summary>
        private float Strain(Arm arm, Quaternion hand, Vector3 forearm, Vector3 upper)
        {
            var (over, off) = Wrist(arm, hand, forearm.normalized);
            float bend = Mathf.Max(0f, Mathf.Abs(over) - 42f), aside = Mathf.Max(0f, Mathf.Abs(off) - 16f);
            var outward = Vector3.Dot(upper, transform.right) * (arm == _right ? 1f : -1f);
            var inside = Mathf.Max(0f, 0.02f - outward) * 900f;
            var high = Mathf.Max(0f, upper.y + 0.03f) * 260f;
            return bend * bend + 2.2f * aside * aside + inside * inside + high * high;
        }

        /// <summary>The tools of a craft stay by the work when nobody holds them.</summary>
        private CampCraft.Prop? Left(Arm arm) => !_bench ? (CampCraft.Prop?)null : _blade != null ? arm == _right ? CampCraft.Prop.Hammer : CampCraft.Prop.Tongs : arm == _right ? CampCraft.Prop.Ladle : (CampCraft.Prop?)null;

        private void Fill(Arm arm, CampCraft.Prop? kind, float dt)
        {
            if (arm.Tool != null && kind != arm.Kind)
            {
                arm.Size = _snap ? 0f : Mathf.MoveTowards(arm.Size, 0f, dt * 5f);
                if (arm.Size <= 0f) { Destroy(arm.Tool.gameObject); arm.Tool = null; }
            }
            if (arm.Tool == null && kind.HasValue)
            {
                arm.Kind = kind.Value;
                arm.Tool = Thing(arm.Kind);
                arm.Size = _snap || Bides(arm.Kind) ? 1f : 0f;
            }
            if (arm.Tool == null) return;
            if (kind == arm.Kind) arm.Size = Mathf.MoveTowards(arm.Size, 1f, dt * 4f);
            if (arm.Kind == CampCraft.Prop.Cane) { arm.Tool.localScale = Vector3.one; Prop(arm); return; }
            if (Bides(arm.Kind))
            {
                arm.Tool.localScale = Vector3.one;
                if (!Armed) { var (at, lies) = Laid(arm.Kind); arm.Tool.SetPositionAndRotation(at, lies); return; }
            }
            var held = arm.Carried * Set(arm.Kind);
            arm.Tool.SetPositionAndRotation(arm.Middle + held * Vector3.up * Lower(arm.Kind), held);
            if (Bides(arm.Kind) && _free < Grab + 0.12f)
            {
                // The fingers close around it where it leans: it does not jump to them.
                var (at, lies) = Laid(arm.Kind);
                var taken = Rise(_free, Grab, Grab + 0.12f);
                arm.Tool.SetPositionAndRotation(Vector3.Lerp(at, arm.Tool.position, taken), Quaternion.Slerp(lies, arm.Tool.rotation, taken));
            }
            arm.Tool.localScale = Vector3.one * Ease(arm.Size);
            var kept = Kept;
            if (arm != _right || kept <= 0.40f || arm.Kind != _keeps) return;
            var (place, turned) = Stowed(arm.Kind);
            var rest = Rise(kept, 0.40f, 0.50f);
            arm.Tool.SetPositionAndRotation(Vector3.Lerp(arm.Tool.position, place, rest), Quaternion.Slerp(arm.Tool.rotation, turned, rest));
        }

        private void Vapours(float dt)
        {
            if (_wisp == null) return;
            var lit = _shown && _right.Tool != null && _right.Size > 0.9f && Kept <= 0f;
            var smoke = _wisp.emission;
            smoke.enabled = lit;
            // The bowl glows and smokes less while he draws, more right after.
            smoke.rateOverTime = Mathf.Lerp(4.5f, 11f, _mouth.Draw);
            if (lit) _wisp.transform.SetPositionAndRotation(_right.Tool.TransformPoint(CampCraft.PipeBowl), Quaternion.Euler(-90f, 0f, 0f));
            var puff = _breath.emission;
            puff.rateOverTime = _shown ? 34f * _mouth.Blow : 0f;
            _breath.transform.SetPositionAndRotation(Lips + Facing * Vector3.forward * 0.014f, Quaternion.LookRotation(Facing * new Vector3(0.20f, 0.06f, 1f)));
        }

        private void ShowHands(bool visible)
        {
            foreach (var thing in new[] { _right?.Tool, _left?.Tool, _blade, _tongue })
                if (thing != null) thing.GetComponent<Renderer>().forceRenderingOff = !visible;
        }

        private void RestHands(bool dormant)
        {
            foreach (var thing in new[] { _right?.Tool, _left?.Tool, _blade, _tongue, _wisp?.transform, _breath?.transform, _sparks?.transform })
                if (thing != null) thing.gameObject.SetActive(!dormant);
        }
    }
}
