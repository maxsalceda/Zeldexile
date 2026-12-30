using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The left hand that draws the second weapon and puts it away. The clips draw one sword only, from the left hip. Here he
    /// plays the same ones in a mirror, from the hips up, right after the first draw and right before the first sheathe: the
    /// chest turns and leans to the right hip, the left hand takes the hilt there and pulls the blade out at the mouth of the
    /// scabbard. What is then missing between the hand, the hilt and the mouth is made up the way the presenter does it for
    /// the first sword (HeroPresenter.Sheath).
    /// </summary>
    public sealed partial class SecondBlade
    {
        /// <summary>Seconds from the first grab until this arm sets out: the first blade is out of its way by then.</summary>
        private const float After = 0.27f;
        /// <summary>Where in the clips the mirrored turn starts, and how much faster than them it goes: to the hilt, out with the blade, and home.</summary>
        private const float DrawFrom = 0.3f, ReachPace = 1.18f, DrawPace = 0.92f, StowFrom = 0.36f, StowPace = 1.4f, StowFromLow = 0.26f;
        /// <summary>Seconds in the clip after the grab when the chest goes back to the first turn, and then the arm: the blade is out,
        /// and he does not swing it overhead like the first.</summary>
        private const float ChestLeaves = 0.18f, ArmLeaves = 0.32f;
        /// <summary>From here on the drawn hand slows down, and how much further the clip still takes it: it stays up there, the point
        /// turns to the front under it, and it comes down into his guard.</summary>
        private const float Slows = 0.2f, SlowsBy = 0.08f;
        /// <summary>Seconds the chest and the arm take to come, empty or with the blade, and to go.</summary>
        private const float ChestIn = 0.18f, ArmIn = 0.17f, BladeIn = 0.3f, ChestOut = 0.28f, ArmOut = 0.34f, ArmDown = 0.42f, ArmLate = 0.6f, HandOut = 0.24f;
        /// <summary>The clip that puts away the first sword starts this long before the hand has let go of the second.</summary>
        private const float Overlap = 0.22f;

        /// <summary>How far the scabbard stays off a hip that is wider than Kaya's while the hand is at the hilt, for each part of that width.</summary>
        private const float HipRoom = 0.1f;

        /// <summary>Degrees the fist may turn round the hilt to spare the wrist.</summary>
        private const float EaseWrist = 28f;

        private enum Turn { None, Draw, Stow }

        private Turn _turn;
        /// <summary>The left hand is on its way to the hilt or back from it.</summary>
        internal bool OnTheWay => _turn != Turn.None;
        /// <summary>Seconds into the mirrored clip, and how much of the chest and of the arm it has.</summary>
        private float _clock, _chest, _arm;
        private bool _struck;
        /// <summary>The hand has the hilt.</summary>
        private bool _inFist;

        /// <summary>As for the first sword: how much the blade is on the line through the mouth, how much the scabbard is out for the
        /// hand, how much the hand belongs on the hilt, how much of its own roll the blade has, how far the point has let go.</summary>
        private float _line, _swing, _atHilt, _rolled = 1f, _loose, _back, _fore, _low;
        private Vector3 _round, _slip;
        /// <summary>How far he stretches across to the hilt: the shoulder comes forward and the hilt with it. And the swing of the elbow round his belly.</summary>
        private float _stretch, _elbow;
        /// <summary>How far the arm with the first sword opens to let this blade by.</summary>
        private float _room;
        /// <summary>The way round the hip on the way to the hilt, and the turn of the fist to it, in the space of the wrist; both ease off when he is cut short.</summary>
        private Vector3 _detour;
        private Quaternion _aimed = Quaternion.identity;
        private float _opens;
        /// <summary>Out of the scabbard the point swings round in front of him, while the arm comes back from the other hip. Crouched it
        /// comes down in front as well before it goes home, under the arm with the first sword.</summary>
        private float _sweep;
        private Vector3 _front = Vector3.forward;

        private static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, t);

        private float Low => _rig.Direct.LowStance;

        /// <summary>The whole length of the blade from the middle of the fist, and what of it the scabbard has to make room for.</summary>
        private float Whole => _blade.sharedMesh.bounds.max.z;

        private float Spare => _shown.IsWood ? 0f : Whole;

        /// <summary>Crouched the first sword stands in the way, and he opens that arm before.</summary>
        private float StowStart => Mathf.Lerp(StowFrom, StowFromLow, Low);

        /// <summary>Seconds since the hand was on the hilt in the scabbard, in the time of the clip.</summary>
        private float Since => _clock - (_turn == Turn.Stow ? _presenter.SheatheRelease : _presenter.DrawGrab);

        /// <summary>The second of the clip that the arm shows.</summary>
        private float Shown
        {
            get
            {
                var drawn = _clock - _presenter.DrawGrab;
                return _rig.Direct.Twin != _rig.DrawSword || drawn <= Slows ? _clock : _presenter.DrawGrab + Slows + SlowsBy * (1f - Mathf.Exp((Slows - drawn) / SlowsBy));
            }
        }

        /// <summary>The seconds he stands in his guard while this hand puts its blade away, before the clip for the other starts.</summary>
        private float Lead()
        {
            if (!_inFist || _flight > 0f) return 0f;
            return Mathf.Max(_chest * ChestOut, _arm * ArmOut) + Mathf.Max(0f, (_presenter.SheatheRelease - StowStart) / StowPace - Overlap);
        }

        /// <summary>The hand opens where it is, and the blade goes home from there.</summary>
        private void LetGo()
        {
            _leftInside = _line > 0.5f;
            _flight = 1f;
            _inFist = false;
            _opens = 1f;
        }

        /// <summary>Whose turn it is, and how far it has come.</summary>
        private void Advance(PlayerCombat combat, PlayerCombat.ClipAction clip, bool armed, bool able, float dt)
        {
            var direct = _rig.Direct;
            var sheathing = clip == PlayerCombat.ClipAction.Sheathe;
            var quiet = clip == PlayerCombat.ClipAction.None || clip == PlayerCombat.ClipAction.Draw;
            // Two hands on a heavy blow, or a bow about to come: the left one sets out when that is over. A hand on its way goes on,
            // or whoever strikes again and again would never have the blade.
            var busy = clip == PlayerCombat.ClipAction.Heavy && combat.PendingHits > 0 || combat != null && combat.DrawingBow;
            if (_turn == Turn.Draw && (!able || sheathing) || _turn == Turn.Stow && (!able || !sheathing && _inFist))
            {
                // Almost home when he thinks better of it: it goes the rest of the way, and he draws it anew.
                if (_turn == Turn.Stow && able && Vector3.Distance(Palm, _scabbard.transform.position) < 0.3f) LetGo();
                _turn = Turn.None;
            }

            if (_turn == Turn.None && able && _chest <= 0f && _arm <= 0f && _flight <= 0f)
            {
                var motor = combat != null ? combat.Motor : null;
                if (_inFist && sheathing) (_turn, _clock) = (Turn.Stow, StowStart);
                else if (!_inFist && armed && !busy && !sheathing && (motor == null || motor.IsGrounded && !motor.Dodging) &&
                    (clip != PlayerCombat.ClipAction.Draw || Time.time - combat.ClipStart >= _presenter.DrawGrab + After))
                    (_turn, _clock) = (Turn.Draw, DrawFrom);
                if (_turn != Turn.None) direct.Twin = _turn == Turn.Draw ? _rig.DrawSword : _rig.SheatheSword;
            }

            bool chest = false, arm = false;
            if (_turn != Turn.None)
            {
                _clock += dt * (_turn == Turn.Stow ? StowPace : _inFist ? DrawPace : ReachPace);
                var since = Since;
                if (_turn == Turn.Draw)
                {
                    if (since >= 0f) _inFist = true;
                    (chest, arm) = (since < ChestLeaves && quiet, since < ArmLeaves);
                }
                else
                {
                    if (since >= 0f) _inFist = false;
                    (chest, arm) = (since < 0f, since < 0.04f);
                }

                if (!arm && _chest <= 0f && _arm <= 0f) _turn = Turn.None;
            }

            // The bow wants this hand sooner.
            var hurry = _turn == Turn.None && _presenter.BowOut ? 1.6f : 1f;
            var loaded = _turn == Turn.Stow && _inFist;
            _chest = Mathf.MoveTowards(_chest, chest ? 1f : 0f, dt * (chest ? 1f / (loaded ? BladeIn : ChestIn) : hurry / ChestOut));
            // Coming out of a blow his whole body rises, and a leap throws the empty hand up: then the arm takes longer to go.
            _struck = _turn == Turn.Draw && (_struck || !quiet);
            var aloft = combat != null && combat.Motor != null && !combat.Motor.IsGrounded;
            var leaves = !_inFist ? !_presenter.BowOut && (aloft || _turn == Turn.None) ? ArmDown : HandOut : _turn == Turn.Draw && quiet ? _struck ? ArmLate : ArmDown : ArmOut;
            // Until the other arm has opened, this one waits in the guard.
            if (!arm || !loaded || _room >= 0.8f * Low) _arm = Mathf.MoveTowards(_arm, arm ? 1f : 0f, dt * (arm ? 1f / (loaded ? BladeIn : ArmIn) : hurry / leaves));
            _stretch = _turn == Turn.None ? Mathf.MoveTowards(_stretch, 0f, dt / 0.2f) : Smooth(1.5f - Mathf.Abs(Since) / 0.2f);
            // Crouched, this hand sets out right beside the one that comes down with the first sword.
            var room = _turn == Turn.Stow && _inFist && Since < -0.42f ? Mathf.Lerp(0.3f, 1f, Low) : _turn == Turn.Draw && !_inFist ? 0.22f * Low : 0f;
            _room = Mathf.MoveTowards(_room, room, dt / (room > _room ? 0.12f : 0.24f));
            direct.TwinRoom = Smooth(_room);
            (direct.TwinTime, direct.TwinChest, direct.TwinArm, direct.TwinReach) = (Shown, Smooth(_chest), Smooth(_arm), _stretch);
        }

        /// <summary>The road of the blade at this moment of the clip: HeroPresenter.FollowSheath, for the other hip.</summary>
        private void FollowRoad()
        {
            var dt = Time.deltaTime;
            if (_turn == Turn.None)
            {
                _sweep = Mathf.MoveTowards(_sweep, 0f, dt / 0.12f);
                _line = Mathf.MoveTowards(_line, 0f, dt / 0.12f);
                _atHilt = Mathf.MoveTowards(_atHilt, 0f, dt / 0.12f);
                _rolled = Mathf.MoveTowards(_rolled, 1f, dt / 0.12f);
                _swing = Mathf.MoveTowards(_swing, 0f, dt / 0.2f);
                _back = Mathf.MoveTowards(_back, 0f, dt * 0.6f);
                _fore = Mathf.MoveTowards(_fore, 0f, dt * 0.6f);
                _low = Mathf.MoveTowards(_low, Low, dt / 0.2f);
                return;
            }

            var since = Since;
            var draw = _turn == Turn.Draw;
            var fuller = _presenter.Fuller;
            var closed = !_shown.IsWood;
            // A leap has him on his feet at once.
            _low = Mathf.MoveTowards(_low, Low, dt / 0.2f);
            _sweep = 0f;
            _front = draw ? new Vector3(0.5f, Mathf.Lerp(0.2f, 0.5f, _low), 0.8f) : new Vector3(0.35f, 0f, 0.93f);
            // Coming home it is led in from further out: the mirrored hand goes past this hilt.
            _atHilt = draw || since > 0f ? HeroPresenter.AtHilt(draw, since) : Smooth(1f + since / 0.3f);
            _rolled = HeroPresenter.Rolled(draw, since);
            _round = draw ? new Vector3(0.3f, 2.5f * fuller, 0.3f) * _low : new Vector3(0f, -0.18f * _low, 0.4f * (1f - _low));
            var near = Mathf.Min(1f, _atHilt * 1.7f);
            if (draw)
            {
                if (since < 0.15f) _loose = 0f;
                else if (_loose > 0f || since > (closed || Whole < 0.83f ? 0.3f : 0.18f) || Vector3.Distance(Palm, MouthAt) > Whole - _back * 0.5f)
                    _loose = Mathf.MoveTowards(_loose, 1f, dt * DrawPace / 0.14f);
                _line = 1f - Smooth(_loose);
                _sweep = Smooth(_loose) * Smooth(_arm * 1.6f);
                _swing = since < 0f ? near : Smooth((0.46f - since) / 0.2f);
                var pulled = Smooth((since - 0.06f) / 0.19f) * Smooth((0.66f - since) / 0.24f);
                _back = Mathf.Clamp(Spare - 0.83f * _rig.Body.Arm, 0f, _presenter.PullBack) * pulled;
                _fore = _back * (1f + 5f * fuller) + (closed ? _presenter.Forward * (1f - _low) * pulled : 0f);
                return;
            }

            // From wherever his guard had it: the arm has to be up there first.
            _line = Smooth((since + 0.78f) / 0.26f);
            _sweep = _low * Smooth((since + 0.96f) / 0.16f);
            _swing = since < 0f ? Smooth((since + Mathf.Lerp(0.52f, 0.92f, _low)) / Mathf.Lerp(0.3f, 0.16f, _low)) : near;
            _back = Mathf.Clamp(Spare - Mathf.Lerp(0.86f, 0.785f, _low) * _rig.Body.Arm, 0f, _presenter.PullBack) * Smooth((_clock - StowStart) / 0.16f) * Smooth((-0.28f - since) / 0.28f);
            _fore = (_presenter.Forward + _back * (0.3f + 6f * fuller)) * (1f - _low) * _line * Smooth((-0.1f - since) / 0.28f);
        }

        private Vector3 Palm => _rig.WristL.TransformPoint(_rig.HoldL.Value.position);

        /// <summary>The hilt of the blade in the hand. In the last moment it goes home ahead of the palm, and in the first it comes to it,
        /// instead of leaping either way.</summary>
        private Vector3 HiltAt => _turn switch
        {
            Turn.Draw => Palm + _rig.WristL.TransformVector(_slip) * (1f - Smooth(Since / 0.115f)),
            Turn.Stow => Vector3.Lerp(_scabbard.transform.position, Palm, Smooth(-Since / 0.1f)),
            _ => Palm
        };

        private Vector3 MouthAt => _scabbard.transform.position + _scabbard.transform.forward * Mouth;

        /// <summary>The scabbard swings out from the hip for the hand, leans to the blade that comes, and makes room for a long one.</summary>
        private void Offer()
        {
            var mine = _scabbard.transform;
            var aside = Aside;
            // What the hand asks for while he still bends to it changes at a leap; the scabbard goes there at the pace of an arm.
            var room = _swing > 0f ? HiltRoom(mine.position, aside * Mathf.Lerp(HeroPresenter.SwingOut, HeroPresenter.SwingOutLow, _low), _low) * _swing : Vector3.zero;
            _offered = Vector3.MoveTowards(_offered, Quaternion.Inverse(_hips.rotation) * room, 1.8f * Time.deltaTime);
            mine.position += _hips.rotation * _offered;
            if (_swing > 0f)
            {
                // On his feet the fist that closes on the hilt still has the fuller hip beside it.
                mine.position += aside * (HipRoom * _presenter.Fuller * (1f - _low) * _swing);
                if (_inFist) mine.position += aside * (0.35f * (1f + _low) * _presenter.Fuller * _swing * (1f - _atHilt));
                mine.rotation = Quaternion.AngleAxis(Mathf.Lerp(HeroPresenter.FlareOut, HeroPresenter.FlareOutLow, _low) * _swing, Vector3.Cross(mine.forward, aside)) * mine.rotation;
            }

            // Straight from the shoulder to the hip, the arm would go through him: the hilt comes forward. Crouched, the thigh is there, and it comes up.
            mine.position += (Vector3.Cross(aside, _rig.transform.up) * (1f - _low) + (_rig.transform.up * 1.4f + Vector3.Cross(aside, _rig.transform.up) * 0.4f) * _low) * (0.03f * _stretch);
            var hips = _hips.rotation;
            if (_line > 0f && _inFist && _turn == Turn.Stow)
            {
                var way = mine.position - Palm;
                var share = 0.6f * _line * Smooth(way.magnitude / 0.25f) * (1f - _atHilt);
                _tip = Quaternion.Inverse(hips) * Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(mine.forward, way), share) * hips;
            }
            else _tip = Quaternion.Slerp(_tip, Quaternion.identity, 1f - Mathf.Exp(-14f * Time.deltaTime));
            mine.rotation = hips * _tip * Quaternion.Inverse(hips) * mine.rotation;
            if (_back > 0f || _fore > 0f) mine.position += mine.forward * _back + Vector3.Cross(aside, _rig.transform.up) * _fore;
            if (_line > 0f || _back > 0f || _swing > 0f) HeroPresenter.KeepOffGround(mine, _scabbard);
        }

        private Quaternion _tip = Quaternion.identity;
        private Vector3 _offered;

        /// <summary>
        /// From where the hilt hangs to where a fist fits round it and this arm still gets to it: across the body that is the
        /// whole length of the arm, and the hilt comes up to meet the hand.
        /// </summary>
        private Vector3 HiltRoom(Vector3 hilt, Vector3 aside, float low)
        {
            Transform shoulder = _rig.ArmL, elbow = _rig.ElbowL, wrist = _rig.WristL;
            var palm = Palm - wrist.position;
            var reach = (Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, wrist.position)) * Mathf.Lerp(0.94f, 0.97f, low);
            var at = hilt + aside;
            for (var pass = 0; pass < 4; pass++)
            {
                if (low > 0f)
                {
                    // Not the fist only: the forearm comes over the raised thigh.
                    at += HandClearance.Room(_rig, at, true) * low;
                    at += HandClearance.SleeveRoom(_rig, at - palm, elbow.position + (at - palm - wrist.position) * 0.5f, true) * low;
                }

                var arm = at - palm - shoulder.position;
                var far = arm.magnitude;
                if (far > reach) at -= arm * (1f - reach / far);
            }

            return Vector3.ClampMagnitude(at - hilt, Mathf.Lerp(0.11f, 0.2f, low));
        }

        /// <summary>Takes the left hand onto the hilt for the moment of the grab and of the release, and turns the fist to the line of the blade.</summary>
        private void LeadHand()
        {
            if (_atHilt > 0f)
            {
                // It comes over the belly: round the hip, not over its edge.
                var round = _atHilt * (1f - _atHilt);
                if (_inFist) _detour = Aside * (0.06f * round * (1f - _low));
                else if (_turn == Turn.Draw && Since < 0f) _detour = (_rig.transform.forward * (0.3f * (1f - _low)) + _rig.transform.up * Mathf.Lerp(0.1f, 0.3f, _low)) * round;
                else _detour = Vector3.MoveTowards(_detour, Vector3.zero, Time.deltaTime * 0.7f);
                CarryHand((_scabbard.transform.position - Palm) * _atHilt + _detour, Quaternion.identity);
            }
            else _detour = Vector3.zero;

            if (_opens > 0f)
            {
                // Let go in midair: what turned the fist to the blade eases off.
                _opens = Mathf.MoveTowards(_opens, 0f, Time.deltaTime / 0.12f);
                var from = _rig.WristL.rotation;
                TurnHand(Quaternion.Slerp(Quaternion.identity, from * _aimed * Quaternion.Inverse(from), Smooth(_opens)));
            }
            else AimHand(_inFist ? _line : _atHilt);

            // Already on the way there the forearm passes his belly.
            var share = Smooth(_arm * 3f);
            var need = share > 0f ? TrunkClearance.Turn(_rig, true) : 0f;
            _elbow = Mathf.Lerp(_elbow, need, 1f - Mathf.Exp(-(need > _elbow ? 28f : 9f) * Time.deltaTime));
            if (_elbow * share > 0.1f) CarryHand(Vector3.zero, Quaternion.identity, TrunkClearance.Pole(_rig, true, _elbow * share));
        }

        private void AimHand(float weight)
        {
            _aimed = Quaternion.identity;
            if (weight <= 0f && _sweep <= 0f) return;
            var wrist = _rig.WristL;
            var palm = Palm;
            var axis = wrist.rotation * (_rig.HoldL.Value.rotation * Vector3.up);
            var way = _inFist ? ToMouth(HiltAt, Vector3.Slerp(axis, _rig.transform.rotation * _front, _sweep), weight) : Vector3.Slerp(axis, _scabbard.transform.forward, weight);
            var turn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(axis, way), 42f);
            // A fist goes round a hilt either way: it turns to where the forearm comes from, as far as the wrist is not at ease.
            axis = turn * axis;
            var bent = Vector3.SignedAngle(Vector3.ProjectOnPlane(turn * (palm - wrist.position), axis), Vector3.ProjectOnPlane(wrist.position - _rig.ElbowL.position, axis), axis);
            turn = Quaternion.AngleAxis(Mathf.Clamp(bent, -EaseWrist, EaseWrist) * weight, axis) * turn;
            _aimed = Quaternion.Inverse(wrist.rotation) * turn * wrist.rotation;
            TurnHand(turn);
        }

        /// <summary>Turns the hand about its own palm.</summary>
        private void TurnHand(Quaternion turn)
        {
            var palm = Palm - _rig.WristL.position;
            CarryHand(palm - turn * palm, turn);
        }

        /// <summary>Moves the left wrist from the shoulder and the elbow, and turns the hand on it.</summary>
        private void CarryHand(Vector3 by, Quaternion turn, Vector3? pole = null)
        {
            Transform arm = _rig.ArmL, elbow = _rig.ElbowL, wrist = _rig.WristL;
            var hand = turn * wrist.rotation;
            LimbReach.Solve(arm, elbow, wrist, wrist.position + by, pole ?? elbow.position - (arm.position + wrist.position) * 0.5f, 1f);
            wrist.rotation = hand;
            if (_driver == null) _driver = _rig.GetComponent<SkinnedRigDriver>();
            if (_driver == null) return;
            _driver.Apply(arm);
            _driver.Apply(elbow);
            _driver.Apply(wrist);
        }

        /// <summary>The way of a blade held here: to the mouth of the scabbard, as far as it is bound to it.</summary>
        private Vector3 ToMouth(Vector3 palm, Vector3 free, float bound)
        {
            var way = Vector3.Slerp(free, (MouthAt - palm).normalized, bound);
            // Crouched he turns it over under the other arm, and has it level again before it gets to the thigh.
            var early = _turn == Turn.Stow ? _low : 0f;
            var loose = 1f - bound;
            return (way + _rig.transform.rotation * _round * (bound * loose * Mathf.Lerp(4f, 9.5f * loose * loose, early))).normalized;
        }

        /// <summary>Lays the blade in the fist, on its line while it is bound to the mouth. Returns how much of it shows.</summary>
        private float Carry(Transform blade)
        {
            var hold = _rig.HoldL.Value;
            var wrist = _rig.WristL;
            var turn = wrist.rotation * Quaternion.LookRotation(hold.rotation * Vector3.up, hold.rotation * Vector3.right);
            var at = HiltAt;
            if (_line <= 0f)
            {
                blade.SetPositionAndRotation(at, turn);
                return 2f;
            }

            var hip = _scabbard.transform;
            var way = ToMouth(at, turn * Vector3.forward, _line);
            blade.SetPositionAndRotation(at, Quaternion.Slerp(Along(hip.rotation, way), Along(turn, way), _rolled));
            return HeroPresenter.Outside(hip, at, way, Whole);
        }
    }
}
