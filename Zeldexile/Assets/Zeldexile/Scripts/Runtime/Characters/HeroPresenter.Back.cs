using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// What is wielded with both hands is carried on the back (the staff has a way of its own, <see cref="CarryStaff"/>). A long
    /// blade hangs in its scabbard across the shoulder blades, the hilt over the right shoulder: the hand goes up for it, pulls it
    /// as far as an arm goes, and the rest of it comes out through the open side of the scabbard as it swings round over the
    /// shoulder. A lance and an axe hang head up in open loops: the hand takes the shaft under the head and slides down it. No clip
    /// was recorded for any of it, so the legs go on with what they were doing.
    /// </summary>
    public sealed partial class HeroPresenter
    {
        /// <summary>Of the whole way from the back to the hand, the part before the hand is on the weapon.</summary>
        private const float Taken = PlayerCombat.BackGrab / PlayerCombat.BackDraw;
        /// <summary>How far along the shaft from the grip the hand takes a weapon that hangs head up, m.</summary>
        private const float UnderHead = 0.42f;
        /// <summary>What it hangs from, and there: a point behind the right shoulder and the way from the other hip up to it.</summary>
        private Transform _spine;
        /// <summary>The bone of the hips the sheath was hung from, and goes back to.</summary>
        private Transform _hipBone;
        private Vector3 _overShoulder, _across, _steep, _facing;
        private Vector3 _hangScale;
        private bool _onBack;
        /// <summary>0 on the back with the hand free, <see cref="Taken"/> with the hand on it, 1 in the hand.</summary>
        private float _out;

        /// <summary>0 on the back, 1 in the hand.</summary>
        internal float OutOfBack => _out;
        /// <summary>It is carried on the back, in the hand or not.</summary>
        internal bool Slung => _spine != null && _sheath != null && _scabbard != null && Combat != null && Combat.Slung;
        /// <summary>It hangs from its loops with the head up; a blade or a log hangs hilt up.</summary>
        private bool HeadUp => _equipped != null && (_equipped.Class == WeaponClass.Spear || Axe);

        /// <summary>Finds the place, on the resting pose.</summary>
        private void PlaceBack()
        {
            if (_sheath == null || _scabbard == null || Rig.Chest == null || Rig.ArmR == null || Rig.ElbowR == null || !Rig.HoldR.HasValue) return;
            _spine = _rest != null ? _rest.transform : Rig.Chest;
            _hangScale = _sheath.localScale;
            _hipBone = _sheath.parent;
            var body = Rig.transform;
            var shoulder = body.InverseTransformPoint(Rig.ArmR.position);
            var back = _backSocket != null ? body.InverseTransformPoint(_backSocket.position).z : body.InverseTransformPoint(Rig.Chest.position).z - 0.13f;
            // On the strap that crosses the back, flat on the shirt; long hair hangs between the two.
            var hair = Rig.GetComponentInChildren<HairChains>(true) != null ? 0.022f : -0.018f;
            _overShoulder = _spine.InverseTransformPoint(body.TransformPoint(new Vector3(shoulder.x - 0.088f, shoulder.y - 0.005f, back - hair)));
            _facing = _spine.InverseTransformDirection(body.forward);
            _across = _spine.InverseTransformDirection(body.TransformDirection(new Vector3(0.63f, 1f, 0.03f).normalized));
            // A bare shaft would end where the left hand swings.
            _steep = _spine.InverseTransformDirection(body.TransformDirection(new Vector3(0.50f, 1f, 0.03f).normalized));
        }

        /// <summary>One more frame of its way to the hand or home. True while the hand has it.</summary>
        private bool TakeFromBack(bool free)
        {
            var wanted = Combat.Sword is PlayerCombat.SwordState.Drawing or PlayerCombat.SwordState.Drawn;
            // Water, a wall or the bow want both hands at once.
            if (!free) _out = 0f;
            else
            {
                var pace = 1f / (wanted ? PlayerCombat.BackDraw : PlayerCombat.BackSheathe);
                if (Combat.Blow != null || Animator != null && Animator.ActionPlaying) pace *= 3f;
                _out = Mathf.MoveTowards(_out, wanted ? 1f : 0f, Time.deltaTime * pace);
            }

            // The recorded gaits have an open hand.
            if (Rig.Direct != null && _out < 1f) Rig.Direct.StaffGrip = Mathf.SmoothStep(0f, 1f, _out / Taken * 1.6f - 0.6f);
            return _out >= Taken;
        }

        /// <summary>The scabbard, or the loops, goes from the hip to the back and home as the weapon in use changes.</summary>
        private void HangOnBack()
        {
            var slung = Slung;
            if (slung != _onBack)
            {
                _onBack = slung;
                _line = _swing = _atHilt = _back = _fore = 0f;
                _rolled = 1f;
                _tip = Quaternion.identity;
                if (slung) _sheath.SetParent(_spine, true);
                else
                {
                    _sheath.SetParent(_hipBone, false);
                    _sheath.localPosition = _hangOrigin;
                    _sheath.localRotation = _hangRotation;
                    _sheath.localScale = _hangScale;
                }
            }

            if (!slung) return;
            var body = Rig.transform;
            var size = body.lossyScale.x;
            var up = _spine.TransformDirection(Closed ? _across : _steep);
            // Over a coat it lies further out.
            var at = _spine.TransformPoint(_overShoulder) - body.forward * (Mathf.Max(0f, _bulk) * size);
            var outward = Vector3.ProjectOnPlane(-(_spine.TransformDirection(_facing)), up).normalized;
            var sheath = _scabbard.transform;
            var turn = Quaternion.LookRotation(HeadUp ? up : -up, outward);
            _sheath.rotation = turn * Quaternion.Inverse(sheath.localRotation);
            _sheath.position += at + up * ((HeadUp ? 0.13f - UnderHead : TravelGear.Mouth(_equipped) + 0.03f) * size) - sheath.position;
            if (!HeadUp) KeepOffGround(_sheath, _scabbard);
        }

        /// <summary>The right arm and the weapon on their way between the back and the hand. False once it is simply in the hand.</summary>
        private void CarryFromBack()
        {
            var body = Rig.transform;
            var size = body.lossyScale.x;
            var sheath = _scabbard.transform;
            Vector3 restAt = sheath.position, along = sheath.forward;
            var restTurn = sheath.rotation;
            var held = _bladeRoot.parent == _gripParent;
            _bladeRoot.localPosition = _gripOffset;
            _bladeRoot.localRotation = Quaternion.identity;
            if (_out <= 0f || _out >= 1f)
            {
                if (!held) Seat(restAt, restTurn);
                Reveal(held || !Closed ? 2f : TravelGear.Mouth(_equipped));
                ClearLegs(held && _out >= 1f);
                return;
            }

            ClearLegs(false);
            var wrist = Rig.WristR;
            Vector3 Palm() => wrist.TransformPoint(Rig.HoldR.Value.position);
            // As the hand would have it with nothing of this: where it all ends.
            var free = _weaponMesh.transform.rotation;
            var palm = Palm();
            var up = HeadUp ? along : -along;
            var hold = restAt + (HeadUp ? along * (UnderHead * size) : Vector3.zero);
            var shoulder = Rig.ArmR.position;
            Vector3 right = body.right, ahead = body.forward, above = body.up;
            // Crouched, the back leans and what hangs on it leans over the arm.
            var chest = _spine.TransformDirection(_facing);
            float weight;
            Vector3 target;
            var turn = restTurn;
            var slide = HeadUp ? UnderHead * size : 0f;
            if (!held)
            {
                // Up past the outside of the shoulder.
                var k = Mathf.SmoothStep(0f, 1f, _out / Taken);
                weight = k;
                target = hold + (right * 0.10f + ahead * 0.16f) * (size * 4f * k * (1f - k));
            }
            else
            {
                var p = (_out - Taken) / (1f - Taken);
                var pulled = hold + (up * (HeadUp ? 0.12f : 0.34f) + right * 0.03f + (HeadUp ? chest * -0.05f : ahead * 0.05f)) * size;
                var front = shoulder + (right * 0.17f + above * 0.13f + ahead * 0.27f) * size;
                target = Vector3.Lerp(Vector3.Lerp(hold, pulled, Smooth(p / 0.38f)), front, Smooth((p - 0.26f) / 0.40f));
                weight = 1f - Smooth((p - 0.52f) / 0.48f);
                if (HeadUp)
                {
                    turn = Quaternion.Slerp(restTurn, free, Smooth((p - 0.12f) / 0.88f));
                    slide *= 1f - Smooth((p - 0.2f) / 0.7f);
                }
                else
                {
                    // Round behind the shoulder and over it, never across the head.
                    var over = (right * 0.34f + above * 0.62f - ahead * 0.70f).normalized;
                    var mid = Quaternion.FromToRotation(along, over) * restTurn;
                    // The two flats of a blade are the same: it turns the short way in the hand.
                    if (Quaternion.Angle(mid, free) > Quaternion.Angle(mid * Quaternion.AngleAxis(180f, Vector3.forward), free)) free *= Quaternion.AngleAxis(180f, Vector3.forward);
                    turn = Quaternion.Slerp(Quaternion.Slerp(restTurn, mid, Smooth((p - 0.20f) / 0.36f)), free, Smooth((p - 0.46f) / 0.54f));
                }
            }

            // Behind the head the elbow points up and out, not down through the ribs.
            var hand = wrist.rotation;
            var bend = Rig.ElbowR.position - (shoulder + wrist.position) * 0.5f;
            var raised = Mathf.SmoothStep(0f, 1f, (Vector3.Dot(Vector3.Lerp(palm, target, weight) - shoulder, above) / size + 0.22f) / 0.24f) * weight;
            bend = Vector3.Slerp(bend.normalized, (HeadUp ? right * 0.7f + chest * 1.1f : right * 0.75f + above * 0.25f + ahead * 0.55f).normalized, raised);
            LimbReach.Solve(Rig.ArmR, Rig.ElbowR, wrist, wrist.position + (target - palm) * weight, bend, 1f);
            wrist.rotation = hand;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            if (_driver != null)
            {
                _driver.Apply(Rig.ArmR);
                _driver.Apply(Rig.ElbowR);
                _driver.Apply(wrist);
            }

            // The fist turns to the weapon's line as far as a wrist goes; past it the hilt turns in the fingers.
            var axis = wrist.rotation * (Rig.HoldR.Value.rotation * Vector3.up);
            var fist = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(axis, turn * Vector3.forward), 60f * weight);
            var pivot = Palm() - wrist.position;
            CarryHand(pivot - fist * pivot, fist);
            if (!held)
            {
                Seat(restAt, restTurn);
                Reveal(Closed ? TravelGear.Mouth(_equipped) : 2f);
                return;
            }

            // Where the arm does not quite get to it, it comes to the hand instead of leaping there.
            var line = turn * Vector3.forward;
            if (!HeadUp && Rig.Head != null)
            {
                turn = PastTheHead(line, Palm(), size) * turn;
                line = turn * Vector3.forward;
            }

            var place = Palm() - line * slide;
            Seat(Vector3.Lerp(restAt, place, Smooth((_out - Taken) / 0.09f)), turn);
            Reveal(Closed ? Mathf.Max(TravelGear.Mouth(_equipped), Outside(sheath, _bladeRoot.position, line, 2f) + TravelGear.Mouth(_equipped) - Mouth) : 2f);

            static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, t);

            void Seat(Vector3 position, Quaternion rotation) => _bladeRoot.SetPositionAndRotation(position, rotation * Quaternion.Inverse(_weaponMesh.transform.localRotation));
        }

        /// <summary>Crouched he leans, and has his head where a long blade comes over the shoulder: it goes round outside of it.</summary>
        private Quaternion PastTheHead(Vector3 line, Vector3 fist, float size)
        {
            var room = 0.23f * size;
            var to = Rig.Head.position + Rig.Head.up * (0.09f * size) - fist;
            var along = Vector3.Dot(to, line);
            if (along <= 0f || along > _weaponMesh.sharedMesh.bounds.max.z * size + room) return Quaternion.identity;
            var side = Vector3.ProjectOnPlane(Rig.transform.right, line).normalized;
            var beside = Vector3.Dot(to, side);
            var off = (to - line * along - side * beside).sqrMagnitude;
            if (off >= room * room) return Quaternion.identity;
            var shift = beside + Mathf.Sqrt(room * room - off);
            if (shift <= 0f) return Quaternion.identity;
            var angle = Mathf.Min(40f, Mathf.Atan2(shift, Mathf.Max(along, 0.12f * size)) * Mathf.Rad2Deg);
            // It gives way little by little, and in the guard it lies as the guard has it.
            angle *= Mathf.SmoothStep(0f, 1f, (room - Mathf.Sqrt(off)) / (0.09f * size)) * Mathf.SmoothStep(0f, 1f, along / (0.16f * size)) * (1f - Mathf.SmoothStep(0f, 1f, (_out - 0.80f) / 0.20f));
            return Quaternion.AngleAxis(angle, Vector3.Cross(line, side));
        }

        /// <summary>Hides what of the blade is in the scabbard, from this far from the fist.</summary>
        private void Reveal(float length)
        {
            if (_weaponRenderer == null || _equipped == null || Mathf.Approximately(length, _visibleLength)) return;
            _drawMask.SetFloat(Revealed, length);
            _weaponRenderer.SetPropertyBlock(_drawMask);
            _visibleLength = length;
        }
    }
}
