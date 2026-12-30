using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The way of the weapon in and out of its sheath. The clips bring the hand to where the point meets the mouth of the
    /// sheath and then to the hilt; recorded on another body and on his feet, they leave the blade to pass beside it, through
    /// the thigh. Here it goes in at the mouth: from the moment the point arrives until the hand closes the hilt on it, the
    /// blade lies on the line from the fist to the mouth, and the sheath swings out from the hip to meet it, as it does on
    /// anyone who wears one.
    /// </summary>
    public sealed partial class HeroPresenter
    {
        /// <summary>From the middle of the fist on the hilt to the mouth of the sheath, in metres.</summary>
        private const float Mouth = 0.118f;
        /// <summary>How far the sheath swings out from the hip for the hand, standing, and how much of that it keeps crouched, over what the thigh asks.</summary>
        internal const float SwingOut = 0.06f, SwingOutLow = 0.02f;
        /// <summary>And how many degrees its point goes further out than the hilt, standing and crouched.</summary>
        internal const float FlareOut = 9f, FlareOutLow = 13f;

        /// <summary>How much further from the mouth than the arm takes it a long blade may be: the sheath goes back that much along itself.</summary>
        internal float PullBack => 0.14f + 0.35f * Fuller;
        /// <summary>And how far a sheath comes forward for the blade, on his feet: the line from the hand to its mouth goes over the front of the thigh.</summary>
        internal float Forward => 0.035f + 0.5f * Fuller;
        /// <summary>The reach of this arm, over the one all this was measured on.</summary>
        private float Arm => Rig.Body.Arm;
        /// <summary>How much wider than the arm is long these hips are: the blade has that much more leg to pass.</summary>
        internal float Fuller => Mathf.Max(0f, Rig.Body.Hips / Rig.Body.Arm - 1f);

        /// <summary>How much the weapon is on the line through the mouth of the sheath, and how much the sheath is out for it.</summary>
        private float _line, _swing;
        /// <summary>How much the hand belongs on the hilt in the sheath, how much of the blade's own roll the hand has, and how far
        /// the point has let go of the mouth. All of them, like the two above, end gently when a jump cuts the clip short.</summary>
        private float _atHilt, _rolled = 1f, _loose;
        /// <summary>How low he was, and which way the point swings round him, in the clip that plays or was cut short.</summary>
        private float _low;
        private Vector3 _round;
        /// <summary>How far the sheath is back along itself, in metres, and where the hilt was from the fist that took it.</summary>
        private float _back;
        /// <summary>And how far forward.</summary>
        private float _fore;
        private Vector3 _slip;
        /// <summary>The sword is not where the clip has it.</summary>
        private bool _parted;
        /// <summary>How far the shield is held off for the hand that comes in behind it.</summary>
        private float _carried;
        /// <summary>How the sheath leans to the weapon that comes, in the space of the hips.</summary>
        private Quaternion _tip = Quaternion.identity;
        private bool _movedSheath;
        private readonly HiltAside _hiltAside = new HiltAside();
        /// <summary>The first scabbard in the space of the hips as it hangs, before it swings out for the hand.</summary>
        internal Matrix4x4 HungScabbard { get; private set; }

        /// <summary>
        /// How much the flat of the blade is still as the hand has it, not as the sheath does. The guard is a palm to each
        /// side: it lies along the hip before it gets there, and turns away from it only once it is off.
        /// </summary>
        internal static float Rolled(bool draw, float since) => Mathf.SmoothStep(0f, 1f, draw ? (since - 0.05f) / 0.18f : (-0.1f - since) / 0.18f);

        /// <summary>The draw or the sheathe that plays now, and the seconds since its hand was on the hilt in the sheath.</summary>
        private bool AtSheath(out bool draw, out float since)
        {
            draw = Combat != null && Combat.CurrentClip == PlayerCombat.ClipAction.Draw;
            since = 0f;
            if (Combat == null || !Combat.ClipRunning || !draw && Combat.CurrentClip != PlayerCombat.ClipAction.Sheathe) return false;
            since = Time.time - Combat.ClipStart - (draw ? DrawGrab : SheatheRelease);
            return true;
        }

        /// <summary>How much he is down on his thighs.</summary>
        private float Low => Rig.Direct != null && Rig.LegL != null && Rig.LegR != null && Rig.KneeL != null ? Rig.Direct.LowStance : 0f;

        private float HighKnees => Rig.Direct != null && Rig.LegL != null && Rig.LegR != null && Rig.KneeL != null ? Rig.Direct.HighKnees : 0f;

        /// <summary>Straight out from the left hip. The hips say where that is, not the chest: they turn half away from him as he puts the weapon up.</summary>
        private Vector3 Aside => Vector3.ProjectOnPlane(Rig.LegL != null && Rig.LegR != null ? Rig.LegL.position - Rig.LegR.position : -Rig.transform.right, Rig.transform.up).normalized;

        /// <summary>From nothing to one as the hand comes to the hilt in the sheath, and back as it leaves.</summary>
        internal static float AtHilt(bool draw, float since) => Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(since) / (since < 0f == draw ? 0.24f : 0.19f));

        /// <summary>The whole length of the weapon in the hand, from the middle of the fist.</summary>
        private float Whole => _weaponMesh != null && _weaponMesh.sharedMesh != null ? _weaponMesh.sharedMesh.bounds.max.z : 0.8f;

        /// <summary>A closed sheath hides what is in it. Sticks and polearms rest in open loops: they show whole, and slide through without its moving back.</summary>
        private bool Closed => _equipped != null && _equipped.Class != WeaponClass.Spear && !_equipped.IsWood && !Axe;

        private bool Axe => _equipped != null && _equipped.Class == WeaponClass.TwoHanded && _equipped.Tier == 1 && !_equipped.IsWood;

        /// <summary>What of it a sheath has to make room for.</summary>
        private float Spare => Closed ? Whole : 0f;

        private void FollowSheath()
        {
            if (_sheath == null || !Rig.HoldR.HasValue) return;
            var dt = Time.deltaTime;
            // Aiming the bow, or deep water, sends the sword home by itself, whatever the clip goes on doing: then no hand and no
            // blade comes to the sheath, and it stays where it hangs.
            var plays = AtSheath(out var draw, out var since);
            var home = _bladeRoot.parent != _gripParent;
            if (!plays) _parted = false;
            else if (draw) _parted = since < 0f ? Combat.Aiming : home || _parted;
            else if (since < 0f) _parted = home;
            if (!plays || _parted)
            {
                // Cut short by a jump: they let go of each other without a leap.
                _line = Mathf.MoveTowards(_line, 0f, dt / 0.12f);
                _atHilt = Mathf.MoveTowards(_atHilt, 0f, dt / 0.12f);
                _rolled = Mathf.MoveTowards(_rolled, 1f, dt / 0.12f);
                _swing = Mathf.MoveTowards(_swing, 0f, dt / 0.2f);
                _back = Mathf.MoveTowards(_back, 0f, dt * 0.6f);
                _fore = Mathf.MoveTowards(_fore, 0f, dt * 0.6f);
                _low = Mathf.MoveTowards(_low, Low, dt / 0.2f);
                return;
            }

            _low = Low;
            _atHilt = AtHilt(draw, since);
            _rolled = Rolled(draw, since);
            // Out of the sheath the blade swings to the front: crouched, the knee is there and the point goes round it.
            // On its way to it, standing, it is the left hand that is there. The head of an axe is wide: it goes round the knee both ways.
            _round = draw ? new Vector3(-0.3f, 2.5f * Fuller, 0.3f) * _low : new Vector3((Axe ? -0.3f : 0f) * _low, 0.12f * _low, 0.4f * (1f - _low));
            var near = Mathf.Min(1f, _atHilt * 1.7f);
            if (draw)
            {
                // The point lets go of the mouth when it is out, not before: the hand is then a blade's length away. A polearm
                // is longer than the arm takes it, and comes off its open loop sideways.
                if (since < 0.15f) _loose = 0f;
                else if (_loose > 0f || since > (Closed || Whole < 0.83f ? 0.34f : 0.18f) || Rig.WristR != null && _scabbard != null &&
                    Vector3.Distance(Rig.WristR.TransformPoint(Rig.HoldR.Value.position), _scabbard.transform.position + _scabbard.transform.forward * Mouth) > Whole - _back * 0.5f)
                    _loose = Mathf.MoveTowards(_loose, 1f, dt / 0.14f);
                _line = 1f - Mathf.SmoothStep(0f, 1f, _loose);
                _swing = since < 0f ? near : Mathf.SmoothStep(0f, 1f, (0.46f - since) / 0.2f);
                var pulled = Mathf.SmoothStep(0f, 1f, (since - 0.06f) / 0.19f) * Mathf.SmoothStep(0f, 1f, (0.66f - since) / 0.24f);
                _back = Mathf.Clamp(Spare - 0.83f * Arm, 0f, PullBack) * pulled;
                // A long blade crosses his belly on its way: its sheath comes forward as well as back.
                _fore = _back * (1f + 5f * Fuller) + (Closed ? Forward * (1f - _low) * pulled : 0f);
                return;
            }

            // The point comes to the mouth with the hand as far from it: on its way down from the front.
            _line = Mathf.SmoothStep(0f, 1f, (since + Mathf.Lerp(0.84f, 0.86f, _low)) / Mathf.Lerp(0.2f, 0.16f, _low));
            // Crouched the sheath is out before the point comes to it: the thigh is in the way. Standing it waits for the hand.
            _swing = since < 0f ? Mathf.SmoothStep(0f, 1f, (since + Mathf.Lerp(0.52f, 0.92f, _low)) / Mathf.Lerp(0.3f, 0.16f, _low)) : near;
            _back = Mathf.Clamp(Spare - Mathf.Lerp(0.86f, 0.785f, _low) * Arm, 0f, PullBack) * Mathf.SmoothStep(0f, 1f, (since + 1.08f) / 0.24f) * Mathf.SmoothStep(0f, 1f, (-0.28f - since) / 0.28f);
            _fore = (Forward + _back * (0.3f + 6f * Fuller)) * (1f - _low) * _line * Mathf.SmoothStep(0f, 1f, (-0.1f - since) / 0.28f);
        }

        /// <summary>The short skirt she has on, if any: it stands off the thighs, and the sheath hangs outside it.</summary>
        internal PetalSkirt Pleats { get; private set; }

        /// <summary>How far out of its place a sheath hangs over that skirt, m, and how much wider that makes the leg for its straps.</summary>
        internal const float OverPleats = 0.034f;
        /// <summary>Over a skirt or a fuller thigh the sheath hangs that much further out, m, and its straps go round it.</summary>
        private float Out => (Pleats != null ? OverPleats : 0f) + Rig.Body.Fleshed;
        internal float Skirted => ((Pleats != null ? OverPleats : 0f) + Rig.Body.Fleshed * 3f) / 0.3f;

        private void HangSheath()
        {
            if (_sheath == null || Combat == null || !Combat.UsesSheath) return;
            var skirt = _kaya != null ? _kaya.Skirt : null;
            Pleats = skirt != null && skirt.GoesRound && skirt.Worn ? skirt : null;
            // Tip the belt loop about the hilt so the point clears the dirt
            // when the hero settles on one knee. Restore the exact draw grip.
            // A two-handed blade is longer than his leg and always hangs flatter.
            var load = Mathf.Max(22f * (Animator != null ? Animator.KneeLoad : 0f), _equipped != null && _equipped.Class == WeaponClass.TwoHanded ? 15f : 0f);
            var turned = Quaternion.Angle(_tip, Quaternion.identity) > 0.01f;
            var moves = load > 0f || _swing > 0f || turned || _line > 0f || _back > 0f || _fore > 0f || _hiltAside.Active || Low > 0f || HighKnees > 0f || Out > 0f;
            if (moves || _movedSheath)
            {
                var tilt = Quaternion.AngleAxis(load, _hangAxis);
                _sheath.localPosition = _hangPivot + tilt * (_hangOrigin - _hangPivot);
                _sheath.localRotation = tilt * _hangRotation;
                if (Out > 0f) _sheath.position += Aside * (Out * Rig.transform.lossyScale.x);
            }

            if (_scabbard != null) HungScabbard = _sheath.parent.worldToLocalMatrix * _scabbard.transform.localToWorldMatrix;
            _movedSheath = moves;
            if (!moves) return;
            if (_scabbard != null && Rig.LegL != null && Rig.KneeL != null)
                _hiltAside.Apply(_sheath, _scabbard.transform, Rig.LegL.position, Rig.KneeL.position, LegClearance.Radii(Rig), Aside, Rig.transform.up, Low, HighKnees, Time.deltaTime);
            if (_swing > 0f)
            {
                // Crouched, the thigh comes up beside the hilt and leaves no room for a fist round it: while the hand is there
                // the hilt is held off the leg by as much as the fist needs.
                var low = _low;
                var aside = Aside;
                _sheath.position += HiltRoom(aside * Mathf.Lerp(SwingOut, SwingOutLow, low), low) * _swing;
                // While the blade passes, and the hand is not yet at the hilt, there is more to clear: fuller thighs, the head of an axe.
                if (_bladeRoot.parent == _gripParent) _sheath.position += aside * ((0.35f * (1f + low) * Fuller + (Axe ? 0.03f * low : 0f)) * _swing * (1f - _atHilt));
                // The hip is wider than the waist: the mouth has to stand off it more than the hilt does.
                if (_scabbard != null)
                    TurnSheath(Quaternion.AngleAxis(Mathf.Lerp(FlareOut, FlareOutLow, low) * _swing, Vector3.Cross(_scabbard.transform.forward, aside)));
            }

            LeanSheath();
            if ((_back > 0f || _fore > 0f) && _scabbard != null)
                _sheath.position += _scabbard.transform.forward * _back + Vector3.Cross(Rig.transform.up, Aside) * _fore;
            if ((_line > 0f || _back > 0f || _swing > 0f) && _scabbard != null) KeepOffGround(_sheath, _scabbard);
        }

        /// <summary>A long sheath that stands on end for its blade would go into the dirt: there it turns up about its mouth.</summary>
        internal static void KeepOffGround(Transform holder, MeshFilter scabbard)
        {
            if (scabbard.sharedMesh == null) return;
            var sheath = scabbard.transform;
            Vector3 mouth = sheath.position + sheath.forward * Mouth, run = sheath.TransformPoint(0f, 0f, scabbard.sharedMesh.bounds.max.z) - mouth;
            const float room = 0.035f;
            if (run.y > -0.1f || !Physics.Raycast(mouth + new Vector3(run.x, 0f, run.z), Vector3.down, out var ground, room - run.y, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            var whole = run.magnitude;
            var turn = Mathf.Asin(Mathf.Clamp((room - ground.distance) / whole, -1f, 1f)) - Mathf.Asin(run.y / whole);
            holder.rotation = Quaternion.AngleAxis(Mathf.Clamp(turn * Mathf.Rad2Deg, 0f, 30f), Vector3.Cross(run, Vector3.up)) * holder.rotation;
            holder.position += mouth - (sheath.position + sheath.forward * Mouth);
        }

        /// <summary>Turns the sheath about the hilt.</summary>
        private void TurnSheath(Quaternion turn)
        {
            var hilt = _sheath.TransformPoint(_gripOffset);
            _sheath.rotation = turn * _sheath.rotation;
            _sheath.position += hilt - _sheath.TransformPoint(_gripOffset);
        }

        /// <summary>
        /// From where the hilt hangs to where a fist fits round it and the arm still gets to it: across the body that is the
        /// whole length of the arm, and the hilt comes up to meet the hand. Crouched, it is beside the raised thigh, and the
        /// chest leans away over the knees.
        /// </summary>
        private Vector3 HiltRoom(Vector3 aside, float low)
        {
            var hilt = _sheath.TransformPoint(_gripOffset);
            var shoulder = Rig.ArmR.position;
            var palm = Rig.WristR.TransformPoint(Rig.HoldR.Value.position) - Rig.WristR.position;
            var reach = (Vector3.Distance(shoulder, Rig.ElbowR.position) + Vector3.Distance(Rig.ElbowR.position, Rig.WristR.position)) * 0.97f;
            var at = hilt + aside;
            for (var pass = 0; pass < 4; pass++)
            {
                if (low > 0f) at += HandClearance.Room(Rig, at) * low;
                var arm = at - palm - shoulder;
                var far = arm.magnitude;
                if (far > reach) at -= arm * (1f - reach / far);
            }

            return Vector3.ClampMagnitude(at - hilt, Mathf.Lerp(0.09f, 0.14f, low));
        }

        /// <summary>The sheath turns about the hilt part of the way to the blade that comes in, and hangs straight again as it closes.</summary>
        private void LeanSheath()
        {
            var hips = _sheath.parent.rotation;
            if (_scabbard != null && _line > 0f && _bladeRoot.parent == _gripParent && AtSheath(out var draw, out var since) && !draw)
            {
                var way = _sheath.TransformPoint(_gripOffset) - Rig.WristR.TransformPoint(Rig.HoldR.Value.position);
                var share = 0.6f * _line * Mathf.SmoothStep(0f, 1f, way.magnitude / 0.25f);
                var turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(_scabbard.transform.forward, way), share);
                _tip = Quaternion.Inverse(hips) * turn * hips;
            }
            else _tip = Quaternion.Slerp(_tip, Quaternion.identity, 1f - Mathf.Exp(-14f * Time.deltaTime));

            TurnSheath(hips * _tip * Quaternion.Inverse(hips));
        }

        /// <summary>
        /// Takes the right hand onto the hilt where it hangs, for the moment of the grab and of the release: the clips
        /// close and open the fist a palm in front of it.
        /// </summary>
        private void ReachHilt()
        {
            if (Rig.ArmR == null || Rig.ElbowR == null) return;
            var weight = _atHilt;
            if (weight <= 0f) return;
            var by = (_sheath.TransformPoint(_gripOffset) - Rig.WristR.TransformPoint(Rig.HoldR.Value.position)) * weight;
            // With the weapon in it, the hand comes over the belly: it goes round the hip, not over its edge.
            if (_bladeRoot.parent == _gripParent) by += Aside * (0.12f * weight * (1f - weight) * (1f - _low));
            CarryHand(by, Quaternion.identity);
        }

        /// <summary>Moves the right wrist from the shoulder and the elbow, and turns the hand on it.</summary>
        private void CarryHand(Vector3 by, Quaternion turn) => CarryHand(Rig.ArmR, Rig.ElbowR, Rig.WristR, by, turn);

        private void CarryHand(Transform arm, Transform elbow, Transform wrist, Vector3 by, Quaternion turn)
        {
            var hand = turn * wrist.rotation;
            LimbReach.Solve(arm, elbow, wrist, wrist.position + by, elbow.position - (arm.position + wrist.position) * 0.5f, 1f);
            wrist.rotation = hand;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            if (_driver == null) return;
            _driver.Apply(arm);
            _driver.Apply(elbow);
            _driver.Apply(wrist);
        }

        /// <summary>Turns the fist about its own middle to the weapon's line, so that the hilt never turns inside it.</summary>
        private void AimHand()
        {
            if (Rig.ArmR == null || Rig.ElbowR == null || _scabbard == null || _bladeRoot == null) return;
            var held = _bladeRoot.parent == _gripParent;
            var weight = held ? _line : _atHilt;
            if (weight <= 0f) return;
            var wrist = Rig.WristR;
            var palm = wrist.TransformPoint(Rig.HoldR.Value.position);
            var axis = wrist.rotation * (Rig.HoldR.Value.rotation * Vector3.up);
            var way = held ? ToMouth(palm, axis, weight) : Vector3.Slerp(axis, _scabbard.transform.forward, weight);
            // A wrist gives this much; past it the hilt turns in the fingers, as it does while the blade swings round.
            var turn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(axis, way), 42f);
            CarryHand(palm - wrist.position - turn * (palm - wrist.position), turn);
        }

        /// <summary>The way of a blade held here: to the mouth of the sheath, as far as it is bound to it.</summary>
        private Vector3 ToMouth(Vector3 palm, Vector3 free, float bound)
        {
            var sheath = _scabbard.transform;
            var way = Vector3.Slerp(free, (sheath.position + sheath.forward * Mouth - palm).normalized, bound);
            return (way + Rig.transform.rotation * _round * (4f * bound * (1f - bound))).normalized;
        }

        /// <summary>
        /// Where the hilt is from the fist. The hand goes round the thigh and may not quite get to where the hilt hangs: in the
        /// last moment the sword goes home ahead of it, and in the first it comes to it, instead of leaping either way.
        /// </summary>
        private void SeatHilt(bool draw, float amount)
        {
            var sheath = _sheath.TransformPoint(_gripOffset);
            if (_bladeRoot.parent != _gripParent)
            {
                _slip = _gripParent.InverseTransformVector(Vector3.ClampMagnitude(sheath - _gripParent.TransformPoint(_gripOffset), 0.09f));
                return;
            }

            if (amount >= 1f) return;
            _bladeRoot.position = draw ? _bladeRoot.position + _gripParent.TransformVector(_slip) * (1f - amount) : Vector3.Lerp(sheath, _bladeRoot.position, amount);
        }

        /// <summary>
        /// The hand that puts the sword away on his feet comes in behind the shield on the other arm, with the guard and the
        /// mouth of the sheath: that arm holds the board as far in front of them as they need.
        /// </summary>
        private void CarryShield()
        {
            Transform arm = Rig.ArmL, elbow = Rig.ElbowL, wrist = Rig.WristL;
            var need = 0f;
            if (_reach > 0f && _swing > 0f && _armShield != null && _armSocket != null && _scabbard != null && Rig.HoldR.HasValue && elbow != null)
            {
                _armShield.localRotation = Quaternion.identity;
                Vector3 centre = _armSocket.position, face = _armSocket.forward;
                Transform blade = _weaponMesh.transform, sheath = _scabbard.transform;
                need = Mathf.Max(Behind(Rig.WristR.TransformPoint(Rig.HoldR.Value.position), 0.06f), Behind(blade.TransformPoint(0f, 0f, -0.1f), 0.03f));
                need = Mathf.Max(need, Mathf.Max(Behind(blade.TransformPoint(0.085f, 0f, 0.12f), 0.02f), Behind(blade.TransformPoint(-0.085f, 0f, 0.12f), 0.02f)));
                need = Mathf.Max(need, Mathf.Max(Behind(sheath.TransformPoint(0f, 0f, 0.13f), 0.055f), Behind(sheath.TransformPoint(0f, 0f, 0.22f), 0.055f)));
                need = Mathf.Min(need, 0.16f) * Mathf.Min(1f, _swing * 3f);

                // How far the board has to go for a ball of this size to be behind it. What is well in front of it is not coming in behind.
                float Behind(Vector3 point, float radius)
                {
                    var off = point - centre;
                    var depth = Vector3.Dot(off, face);
                    if (depth > 0.14f || (off - face * depth).magnitude > HeroShield.Rim * 0.001f + radius) return 0f;
                    return Mathf.Max(0f, depth + radius + (HeroShield.Batten + 6f) * 0.001f);
                }
            }

            _carried = Mathf.Lerp(_carried, need, 1f - Mathf.Exp(-(need > _carried ? 28f : 9f) * Time.deltaTime));
            if (_carried < 0.001f || arm == null || elbow == null || wrist == null || _armSocket == null) return;
            var hand = wrist.rotation;
            LimbReach.Solve(arm, elbow, wrist, wrist.position + _armSocket.forward * _carried, elbow.position - (arm.position + wrist.position) * 0.5f, 1f);
            wrist.rotation = Rig.ShieldLocksWrist ? Quaternion.Slerp(hand, elbow.rotation, Mathf.SmoothStep(0f, 1f, _reach)) : hand;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            if (_driver == null) return;
            _driver.Apply(arm);
            _driver.Apply(elbow);
            _driver.Apply(wrist);
        }

        /// <summary>Lays the weapon on its line into the sheath. Returns how much of it, from the fist, is outside.</summary>
        private float AimBlade(float bound)
        {
            var blade = _weaponMesh.transform;
            var way = ToMouth(_bladeRoot.position, blade.forward, bound);
            _bladeRoot.rotation = Quaternion.FromToRotation(blade.forward, way) * _bladeRoot.rotation;
            return Mathf.Max(TravelGear.Mouth(_equipped), Outside(_scabbard.transform, _bladeRoot.position, way, Whole) + TravelGear.Mouth(_equipped) - Mouth);
        }

        /// <summary>How much of a blade held here shows. Only what goes in at the mouth of the sheath is hidden: one that points past it is whole.</summary>
        internal static float Outside(Transform sheath, Vector3 hilt, Vector3 way, float whole)
        {
            var mouth = sheath.position + sheath.forward * Mouth - hilt;
            var far = mouth.magnitude;
            return Vector3.Cross(way, mouth).magnitude < 0.035f ? Mathf.Max(Mouth, far) : Mathf.Max(whole, far);
        }
    }
}
