using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// What the hero visibly carries. The model has every piece of gear twice: stowed on the back and held
    /// in the hands. Each frame this shows one or the other from the pouch and the combat state (sword drawn
    /// in a fight, shield on the arm while guarding, bow in hand while aiming), scales the blade to the
    /// weapon class, and feeds the held stances to the animator.
    /// </summary>
    [DefaultExecutionOrder(1150)] // After the clip's skeleton, before the pennant simulation.
    public sealed partial class HeroPresenter : MonoBehaviour
    {
        public PlayerCharacter Character;
        public PlayerCombat Combat;
        public CharacterAnimator Animator;
        public CharacterRig Rig;
        /// <summary>True while a menu that kneels the hero is open (cooking, prayer).</summary>
        public System.Func<bool> Kneeling;
        public System.Func<bool> Praying;
        /// <summary>The motor's crouch toggle; the animator walks crouched while it holds.</summary>
        public System.Func<bool> Crouching;
        /// <summary>The motor's sprint (run button held on the ground): the sprint clip plays while it holds.</summary>
        public System.Func<bool> Sprinting;

        /// <summary>Seconds into the draw clip when the hand takes the hilt out of the sheath (the sword moves to the hand).</summary>
        public float DrawGrab => Slung ? PlayerCombat.BackGrab : _hipGrab;
        /// <summary>Seconds into the sheathe clip when the hand lets go of the hilt in the sheath.</summary>
        public float SheatheRelease => Slung ? PlayerCombat.BackRelease : _hipRelease;
        private float _hipGrab, _hipRelease;

        private readonly Dictionary<GearPart, List<Renderer>> _parts = new Dictionary<GearPart, List<Renderer>>();
        private Transform _bladeRoot;
        /// <summary>The joint the held sword hangs on, and the place on the hips where it rests in its sheath.</summary>
        private Transform _gripParent, _sheath;
        private Vector3 _gripOffset, _hangOrigin, _hangPivot, _hangAxis;
        private Quaternion _hangRotation;
        private Transform _shield, _backSocket, _armSocket, _pennant, _medallion, _harness;
        private BackRest _rest;
        /// <summary>How much further out than over the shirt the clothes on his back hold the strap and the shield now.</summary>
        private float _bulk;
        private float _slack;
        /// <summary>The straps, and those of the scabbard whose loops are further down.</summary>
        private SheathSling _sling, _lowSling;
        private GameObject _straps, _lowStraps;
        private MeshFilter _weaponMesh, _scabbard;
        internal MeshFilter EquippedMesh => _weaponMesh;
        internal MeshFilter Scabbard => _scabbard;
        internal Transform ShieldFace => _armSocket;
        /// <summary>The left hand has the bow, or is wanted for it.</summary>
        internal bool BowOut => _bow != null && (_bow.Called || _bow.Reach > 0f);
        internal HeroBow Bow => _bow;
        private MeshRenderer _weaponRenderer;
        private WeaponDefinition _equipped, _fittedShield;
        private static readonly int ShieldTier = Shader.PropertyToID("_ShieldTier");
        private MaterialPropertyBlock _drawMask;
        private static readonly int Revealed = Shader.PropertyToID("_Revealed");
        private float _visibleLength = 2f;
        private HeroBow _bow;
        private SkinnedRigDriver _driver;
        private KayaRig _kaya;
        private PlayerClimate _climate;
        private float _reach;
        private readonly LegClearance _legs = new LegClearance();
        private readonly HandClearance _handL = new HandClearance(), _handR = new HandClearance();
        private float _thighs;
        private (Transform joint, Quaternion turn)[] _armTurns;
        private bool _armsHeld;
        private Transform _armShield;
        private Vector3 _lean;
        /// <summary>Degrees the sword hand is rolled now to carry the weapon past a leg.</summary>
        internal float SwordRoll => _legs.Roll;
        private int _clipSerial = -1;
        private Vector3 _belt, _beltTip;
        private float _clear, _spread, _spreadHold, _slungL, _slungR, _spreading;

        private void Start()
        {
            if (Rig == null) return;
            _climate = GetComponent<PlayerClimate>();
            _kaya = Rig.GetComponent<KayaRig>();
            foreach (var r in Rig.GetComponentsInChildren<Renderer>(true))
            {
                var part = CharacterRig.Classify(r.name);
                if (part == GearPart.None) continue;
                if (!_parts.TryGetValue(part, out var list)) _parts[part] = list = new List<Renderer>();
                list.Add(r);
            }

            if (_parts.TryGetValue(GearPart.ShieldBack, out var back) &&
                _parts.TryGetValue(GearPart.ShieldHand, out var arm))
            {
                _backSocket = ShieldSocket(back);
                _armSocket = ShieldSocket(arm);
                if (_backSocket != null && _armSocket != null && Rig.ElbowL != null)
                {
                    _shield = new GameObject("Escudo em trânsito").transform;
                    _shield.SetParent(_backSocket, false);
                    // The heroes wear a strap of their own (a skinned piece); the older bodies get the fixed jacket straps.
                    _harness = _kaya != null && _kaya.Renderer(KayaBody.Strap) != null
                        ? ShieldHarness.Catch(Rig, _backSocket) : ShieldHarness.Attach(Rig, _backSocket);
                    if (_kaya != null) _rest = BackRest.Attach(Rig, _backSocket);
                    if (_rest != null)
                    {
                        _backSocket.SetParent(_rest.transform, true);
                        _harness.SetParent(_rest.transform, true);
                    }
                    // The heroes' shield was forged with the medallion in place of its boss.
                    if (!Rig.ShieldLocksWrist)
                    {
                        var boss = TravelGear.Piece("Medalhão solar", _shield, Vector3.zero, Quaternion.identity);
                        boss.sharedMesh = TravelGear.Boss();
                        _medallion = boss.transform;
                    }
                    // The narrow seams between the old planks poke through the enamel.
                    foreach (var parts in new[] { arm, back })
                    {
                        for (int i = parts.Count - 1; i >= 0; i--)
                        {
                            if (!parts[i].name.Contains("Tábua ")) continue;
                            parts[i].enabled = false;
                            parts.RemoveAt(i);
                        }
                    }
                    foreach (var piece in back)
                    {
                        if (piece.name.Contains("Fita")) _pennant = piece.transform;
                        piece.transform.SetParent(_shield, true);
                    }
                }
            }

            _parts.TryGetValue(GearPart.BowHand, out var bowHand);
            _parts.TryGetValue(GearPart.BowBack, out var bowBack);
            _parts[GearPart.BowHand] = HeroBow.Fit(Rig, bowHand);
            // Nothing hangs on his back for it: the bow comes to the hand out of light and goes the same way.
            HeroBow.Discard(bowBack);
            _parts.Remove(GearPart.BowBack);
            if (_parts[GearPart.BowHand]?.Count > 0) _bow = _parts[GearPart.BowHand][0].GetComponent<HeroBow>();
            if (_bow != null)
            {
                _bow.Reach = 0f;
                _bow.Called = false;
            }

            // The blade scales by weapon class around the fist, so every sword part shares one pivot.
            if (_parts.TryGetValue(GearPart.SwordHand, out var sword) && sword.Count > 0)
            {
                // Pivot at the grip (the fist), on the forearm bone that carries the sword.
                var grip = sword.Find(r => ModelLibrary.SlotOf(r.name) == "grip")
                    ?? sword.Find(r => r.name.Contains("Arma Cabo") || r.name.Contains("Arma Punho"))
                    ?? sword[0];
                _bladeRoot = new GameObject("Empunhadura").transform;
                _bladeRoot.SetParent(grip.transform.parent, false);
                _bladeRoot.position = Rig.HoldR.HasValue && Rig.WristR != null
                    ? Rig.WristR.TransformPoint(Rig.HoldR.Value.position) : grip.transform.position;
                foreach (var r in sword) r.transform.SetParent(_bladeRoot, true);
                _gripParent = _bladeRoot.parent;
                _gripOffset = _bladeRoot.localPosition;
                PlaceSheath();
                PlaceBack();
            }

            PlaceStaff();
        }

        /// <summary>
        /// The sheath on the waist is where the draw clip takes the sword from: at the moment its right hand slows to
        /// grip the hilt (the slowest point of the middle of the draw), the held sword's pose, carried by the hips.
        /// Swapping the sword between hand and sheath at that moment moves nothing. The sheathe clip lets go when its
        /// hand comes back closest to that same grip.
        /// </summary>
        private void PlaceSheath()
        {
            var draw = Rig.DrawSword;
            var sheathe = Rig.SheatheSword;
            var direct = Rig.Direct;
            if (draw == null || sheathe == null || direct == null || _gripParent == null) return;
            var skeleton = direct.Skeleton;
            var hand = skeleton.IndexOf("RightHand");
            if (hand < 0) return;
            var handBone = skeleton.Bones[hand];
            var hipsBone = skeleton.Bones[skeleton.Hips];
            // The held sword's joint relative to the hand bone, as rigged (both still at rest here).
            var grip = handBone.worldToLocalMatrix * _gripParent.localToWorldMatrix;

            var rotations = new Quaternion[skeleton.Bones.Count];
            Matrix4x4 HandOnHips(DirectClip clip, float time)
            {
                for (var i = 0; i < rotations.Length; i++) rotations[i] = skeleton.Bones[i].localRotation;
                clip.Sample(time, false, rotations, out var hips);
                return clip.BoneInModel(skeleton.Hips, rotations, hips).inverse * clip.BoneInModel(hand, rotations, hips);
            }

            _hipGrab = Slowest(draw, 0.25f, 0.6f);
            var held = HandOnHips(draw, _hipGrab);
            var place = held * grip;
            // In the sheath the hilt stays where the hand takes it and the blade hangs along the hip, back and down
            // (the hero still stands at rest here, facing his forward): the held sword turned about its hilt.
            var axis = BladeAxis(out var hilt);
            if (axis.sqrMagnitude > 1e-12f)
            {
                var hang = hipsBone.InverseTransformDirection(transform.TransformDirection(new Vector3(0f, -0.75f, -1f)));
                var pivot = place.MultiplyPoint3x4(hilt);
                var turn = Quaternion.FromToRotation(place.MultiplyVector(axis), hang);
                place = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-pivot) * place;
            }

            // In a measured hand the edge leads (the knuckles' side), whatever the hips do: roll the resting blade
            // about its own length until its flat lies against the hip, the short way round.
            var flat = Vector3.zero;
            if (Rig.HoldR.HasValue && axis.sqrMagnitude > 1e-12f)
            {
                flat = _gripParent.InverseTransformDirection(Rig.WristR.TransformDirection(Rig.HoldR.Value.rotation * Vector3.right));
                var blade = place.MultiplyVector(axis).normalized;
                var now = Vector3.ProjectOnPlane(place.MultiplyVector(flat), blade);
                var want = Vector3.ProjectOnPlane(hipsBone.InverseTransformDirection(-transform.right), blade);
                var roll = Vector3.SignedAngle(now, want, blade);
                if (roll > 90f) roll -= 180f;
                else if (roll < -90f) roll += 180f;
                var pivot = place.MultiplyPoint3x4(hilt);
                place = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.AngleAxis(roll, blade)) * Matrix4x4.Translate(-pivot) * place;
            }

            if (flat != Vector3.zero)
            {
                // The clip takes the hilt right beside the left thumb. Hang it a palm further back and lower, the handle
                // leading in front of the hip; the arm makes up the difference on the way to the hilt (ReachHilt).
                var pivot = place.MultiplyPoint3x4(hilt);
                Matrix4x4 hips = Matrix4x4.Rotate(Quaternion.Inverse(hipsBone.rotation) * transform.rotation);
                var turn = hips * Matrix4x4.Rotate(Quaternion.Euler(0f, 6f, 0f) * Quaternion.Euler(-8f, 0f, 0f)) * hips.inverse;
                // Hips wide for the arm have fuller thighs too: there it hangs a finger further out.
                var fuller = 0.35f * Fuller;
                var back = hipsBone.InverseTransformVector(transform.TransformVector(new Vector3(-0.004f, -0.035f, -0.045f) * Rig.Body.Hand + Vector3.left * fuller));
                place = Matrix4x4.Translate(pivot + back) * turn * Matrix4x4.Translate(-pivot) * place;
            }

            _sheath = new GameObject("Bainha").transform;
            _sheath.SetParent(hipsBone, false);
            _sheath.localPosition = place.GetColumn(3);
            _sheath.localRotation = place.rotation;
            _sheath.localScale = place.lossyScale;
            _hangOrigin = _sheath.localPosition;
            _hangPivot = place.MultiplyPoint3x4(hilt);
            _hangAxis = hipsBone.InverseTransformDirection(transform.right);
            _hangRotation = _sheath.localRotation;

            if (axis.sqrMagnitude > 1e-12f)
            {
                var outward = _sheath.InverseTransformDirection(-transform.right);
                var orientation = Quaternion.LookRotation(axis, outward);
                _scabbard = TravelGear.Piece("Bainha", _sheath, hilt, orientation, true);
                var sling = TravelGear.Piece("Suspensão", _scabbard.transform, Vector3.zero, Quaternion.identity, true);
                _sling = new SheathSling(sling, TravelGear.Sling(Rig.Hips, _scabbard.transform, Fuller), hipsBone, _scabbard.transform, Rig.LegL, Rig.KneeL, Aside, Fuller);
                var low = TravelGear.Piece("Suspensão baixa", _scabbard.transform, Vector3.zero, Quaternion.identity, true);
                _lowSling = new SheathSling(low, TravelGear.Sling(Rig.Hips, _scabbard.transform, Fuller, true), hipsBone, _scabbard.transform, Rig.LegL, Rig.KneeL, Aside, Fuller);
                (_straps, _lowStraps) = (sling.gameObject, low.gameObject);
                _lowStraps.SetActive(false);
                _weaponMesh = TravelGear.Piece("Arma equipada", _bladeRoot, Vector3.zero,
                    flat != Vector3.zero ? Quaternion.LookRotation(axis, flat) : orientation, true);
                _weaponRenderer = _weaponMesh.GetComponent<MeshRenderer>();
                _drawMask = new MaterialPropertyBlock();
                _belt = hilt - axis.normalized * (0.13f / Mathf.Max(0.01f, _sheath.lossyScale.x));
                _beltTip = hilt + axis.normalized * (0.85f / Mathf.Max(0.01f, _sheath.lossyScale.x));
            }

            var best = float.MaxValue;
            var target = place.MultiplyPoint3x4(hilt);
            var inHand = grip.MultiplyPoint3x4(hilt);
            for (var t = sheathe.Duration * 0.5f; t <= sheathe.Duration; t += DirectClip.TrackStep)
            {
                var d = (HandOnHips(sheathe, t).MultiplyPoint3x4(inHand) - target).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                _hipRelease = t;
            }
        }

        /// <summary>
        /// The held sword's blade, from the hilt (the grip pivot) toward the middle of the sword's meshes, and the hilt
        /// itself, both in the grip joint's space.
        /// </summary>
        private Vector3 BladeAxis(out Vector3 hilt)
        {
            hilt = _gripParent.InverseTransformPoint(_bladeRoot.position);
            if (Rig.HoldR.HasValue)
                return _gripParent.InverseTransformDirection(Rig.WristR.TransformDirection(Rig.HoldR.Value.rotation * Vector3.up));
            if (!_parts.TryGetValue(GearPart.SwordHand, out var sword) || sword.Count == 0) return Vector3.zero;
            // From the meshes, not Renderer.bounds: the hand gear starts hidden, and hidden renderers report no bounds.
            Bounds? box = null;
            foreach (var r in sword)
            {
                var mesh = r.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (mesh == null) continue;
                var b = mesh.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = _gripParent.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (box == null) box = new Bounds(p, Vector3.zero);
                    else
                    {
                        var grown = box.Value;
                        grown.Encapsulate(p);
                        box = grown;
                    }
                }
            }

            return box.HasValue ? box.Value.center - hilt : Vector3.zero;
        }

        /// <summary>When the right hand moves slowest within a part of a clip (fractions of its length).</summary>
        private static float Slowest(DirectClip clip, float from, float to)
        {
            var track = clip.RightHandTrack;
            if (track == null || track.Length < 3) return clip.Duration * (from + to) * 0.5f;
            var a = Mathf.Max(1, Mathf.FloorToInt(from * (track.Length - 1)));
            var b = Mathf.Min(track.Length - 2, Mathf.CeilToInt(to * (track.Length - 1)));
            var best = float.MaxValue;
            var at = a;
            for (var i = a; i <= b; i++)
            {
                var speed = (track[i + 1] - track[i - 1]).sqrMagnitude;
                if (speed >= best) continue;
                best = speed;
                at = i;
            }

            return at * DirectClip.TrackStep;
        }

        private void Update()
        {
            _legs.Undo();
            FreeArms();
            if (Character == null) return;
            var freeHands = Combat != null && Combat.Motor != null &&
                (Combat.Motor.Current == PlayerMotor.State.Swimming || Combat.Motor.Current == PlayerMotor.State.Climbing);
            var sailing = Combat != null && Combat.Motor != null && Combat.Motor.Current == PlayerMotor.State.Gliding;
            var aiming = !freeHands && Combat != null && Combat.Aiming;
            var guarding = !freeHands && !aiming && Combat != null && Combat.Guarding;
            var kneeling = Kneeling != null && Kneeling();
            var sheath = _sheath != null && Combat != null && Combat.UsesSheath;
            // With the waist sheath the sword is in the hand only between the draw's grab and the sheathe's release.
            var fighting = Combat != null && (Combat.ClipRunning || Animator != null && Animator.ActionPlaying);
            var drawn = (!sailing || fighting) && !freeHands && Combat != null && !aiming &&
                (sheath ? Combat.SwordInHand : Combat.InCombatStance && !kneeling);
            var slung = Slung;

            var hasWeapon = Character.Weapon != null && Character.Weapon.IsUsable;
            var staff = ShowStaff(drawn);
            if (slung) drawn = TakeFromBack((!sailing || fighting) && !freeHands && !aiming);
            else _out = 0f;
            var hasShield = Character.Shield != null && Character.Shield.IsUsable;
            var hasBow = Character.Bow != null && Character.Bow.IsUsable;

            bool custom = sheath && _weaponMesh != null;
            if (_weaponMesh != null)
            {
                bool visible = custom && hasWeapon;
                if (visible && Character.Weapon.Definition != _equipped)
                {
                    _equipped = Character.Weapon.Definition;
                    (_weaponMesh.sharedMesh, _scabbard.sharedMesh) = TravelGear.For(_equipped);
                    var low = TravelGear.WideGuard(_equipped);
                    _straps.SetActive(!low && !slung);
                    _lowStraps.SetActive(low && !slung);
                }
                if (_weaponMesh.gameObject.activeSelf != visible) _weaponMesh.gameObject.SetActive(visible);
                if (_scabbard.gameObject.activeSelf != visible) _scabbard.gameObject.SetActive(visible);
            }
            if (sheath)
            {
                Show(GearPart.SwordHand, hasWeapon && !custom);
                Show(GearPart.SwordBack, false);
                var parent = drawn ? _gripParent : _sheath;
                if (_bladeRoot.parent != parent) _bladeRoot.SetParent(parent, true);
            }
            else
            {
                Show(GearPart.SwordHand, hasWeapon && drawn && !staff);
                Show(GearPart.SwordBack, hasWeapon && !drawn && !staff);
            }

            if (hasShield && Character.Shield.Definition != _fittedShield)
            {
                _fittedShield = Character.Shield.Definition;
                var paint = new MaterialPropertyBlock();
                foreach (var group in new[] { GearPart.ShieldBack, GearPart.ShieldHand })
                {
                    if (!_parts.TryGetValue(group, out var pieces)) continue;
                    foreach (var piece in pieces)
                    {
                        if (!piece.name.Contains("Tábuas")) continue;
                        piece.GetPropertyBlock(paint);
                        paint.SetFloat(ShieldTier, _fittedShield.Tier);
                        piece.SetPropertyBlock(paint);
                    }
                }
            }

            var carried = guarding || drawn;
            if (!hasShield) _reach = 0f;
            else if (_shield == null) _reach = carried ? 1f : 0f;
            else
            {
                var duration = guarding ? 0.14f : carried ? 0.27f : 0.32f;
                _reach = Mathf.MoveTowards(_reach, carried ? 1f : 0f, Time.deltaTime / duration);
            }
            if (Rig.Direct != null) Rig.Direct.ShieldGrip = hasShield ? _reach : 0f;
            if (_harness != null && _harness.gameObject.activeSelf != hasShield) _harness.gameObject.SetActive(hasShield);
            if (_kaya != null)
            {
                _kaya.Match(Character.Head, Character.Body, Character.Legs, Character.Hands, Character.Feet);
                _kaya.WearHair(Character.Hair);
                _kaya.Wear(KayaBody.Strap, hasShield || slung || staff);
                // Over a leather coat the strap lies closer or further out than over the shirt; its catch and the shield go with it.
                if (_harness != null && _bulk != _kaya.BackBulk && _backSocket != null)
                {
                    _harness.position += _backSocket.forward * (_kaya.BackBulk - _bulk);
                    _bulk = _kaya.BackBulk;
                }
            }
            if (_medallion != null)
            {
                var socket = _reach >= 1f ? _armSocket : _shield;
                if (_medallion.parent != socket) _medallion.SetParent(socket, false);
                if (_medallion.gameObject.activeSelf != hasShield) _medallion.gameObject.SetActive(hasShield);
            }
            Show(GearPart.ShieldHand, hasShield && _reach >= 1f);
            Show(GearPart.ShieldBack, hasShield && _reach < 1f);
            // The bow takes shape in the left hand as it rises, once that hand has put its own blade away. It goes the same way,
            // at once when the hand has something else to do.
            if (_bow != null)
            {
                _bow.Called = aiming && hasBow;
                var busy = Rig.Direct != null && Rig.Direct.TwinArm > 0.1f;
                var wanted = freeHands || sailing || drawn || guarding || !hasBow;
                if (_bow.Called) _bow.Reach = busy ? _bow.Reach : Mathf.MoveTowards(_bow.Reach, 1f, Time.deltaTime / HeroBow.Comes);
                else _bow.Reach = Mathf.MoveTowards(_bow.Reach, 0f, Time.deltaTime / (wanted ? HeroBow.Flees : HeroBow.Goes));
            }
            Show(GearPart.BowHand, _bow != null ? _bow.Reach > 0f : hasBow && aiming);

            if (custom) _bladeRoot.localScale = Vector3.one;
            else if (_bladeRoot != null && hasWeapon)
            {
                // The same blade mesh reads as sword, greatsword or spear by its proportions.
                switch (Character.Weapon.Class)
                {
                    case WeaponClass.TwoHanded: _bladeRoot.localScale = new Vector3(1.6f, 1.35f, 1.35f); break;
                    case WeaponClass.Spear: _bladeRoot.localScale = new Vector3(0.5f, 1.8f, 1.8f); break;
                    default: _bladeRoot.localScale = Vector3.one; break;
                }
            }

            if (Animator != null)
            {
                Animator.Guarding = guarding;
                Animator.Aiming = aiming;
                var camera = Combat != null && Combat.Motor != null ? Combat.Motor.CameraRig : null;
                Animator.AimPitch = aiming && camera != null ? camera.Pitch : 0f;
                Animator.Tracking = Combat != null && Combat.Targeting != null && Combat.Targeting.Faced &&
                    (Combat.Motor == null || !Combat.Motor.Sprinting);
                Animator.Kneeling = kneeling;
                Animator.Praying = kneeling && Praying != null && Praying();
                Animator.Crouching = Crouching != null && Crouching();
                Animator.Hearth = _climate != null && Animator.Crouching && !drawn && !fighting && !guarding &&
                    !aiming && !kneeling && !Animator.Tracking ? _climate.Hearth : null;
                Animator.Armed = hasWeapon && drawn;
                Animator.ShieldInHand = hasShield && (guarding || drawn);
            }

            PlayClips();
            // After it: a draw that begins now finds the arms already lent, with no step toward the standing pose first.
            LendArms();
            LoosenArms(guarding || aiming || kneeling);
        }

        /// <summary>
        /// The bone-for-bone clips: combat's full-body clip (draw, sheathe, a basic combo swing) from the moment it
        /// started, else the gait of his pace on the ground, else back to the procedural body.
        /// </summary>
        private void PlayClips()
        {
            var direct = Rig != null ? Rig.Direct : null;
            if (direct == null || Combat == null) return;
            direct.Grounded = Combat.Motor == null || Combat.Motor.IsGrounded && !Combat.Motor.Dodging;
            if (Combat.ClipRunning && !Combat.ArmsOnly)
            {
                if (_clipSerial == Combat.ClipSerial) return;
                // The other hand puts its blade away first: until then he stands in his guard.
                if (Time.time < Combat.ClipStart)
                {
                    if (direct.Playing) direct.Stop(0.2f);
                    return;
                }

                _clipSerial = Combat.ClipSerial;
                DirectClip clip = null;
                switch (Combat.CurrentClip)
                {
                    case PlayerCombat.ClipAction.Draw: clip = Rig.DrawSword; break;
                    case PlayerCombat.ClipAction.Sheathe: clip = Rig.SheatheSword; break;
                    default: clip = Combat.Blow; break;
                }

                var elapsed = Time.time - Combat.ClipStart;
                // The layer adds this frame's time before posing. The motor has walked the blow's travel up to now.
                if (clip != null && clip.Steps) direct.Play(clip, false, Combat.CurrentClip == PlayerCombat.ClipAction.Heavy ? 0.2f : 0.17f, elapsed - Time.deltaTime);
                // Nobody asked for the sheathe that follows some quiet seconds: he turns into it instead of snapping.
                else direct.Play(clip, false, clip == Rig.SheatheSword ? 0.34f : 0.12f, elapsed);
                return;
            }

            _clipSerial = -1;
            if (Steps != null && Steps.Now != null)
            {
                if (_stepSerial != Steps.Serial) direct.PlayStep(Steps.Now, Steps.Fade);
                _stepSerial = Steps.Serial;
                direct.Sync(Steps.Time);
                return;
            }

            var source = Animator != null ? Animator.Source : null;
            var measured = source is Player.PlayerMotor motor ? motor.LocomotionVelocity : source?.Velocity ?? Vector3.zero;
            var speed = new Vector3(measured.x, 0f, measured.z).magnitude;
            var pivoting = source is PlayerMotor mover && Mathf.Abs(mover.TurnRequest) > 38f && !(Steps != null && Steps.Walking);
            // Without a clip of its own, a bare-handed blow would be drawn under the run.
            var bare = Animator != null && Animator.ActionPlaying && Animator.CurrentAction is ActionKind.Punch or ActionKind.Kick;
            var gait = pivoting || bare ? null : GaitFor(source, speed, direct);
            if (gait != null)
            {
                if (direct.Current != gait.Clip || !direct.Playing) direct.Go(gait, speed > 1f && gait != direct.Run ? 0.3f : 0.2f, direct.Moving != null ? direct.StepPhase : Animator.SinceLanding);
                direct.SetPace(speed);
            }
            else if (Stands(source, speed, direct))
            {
                if (direct.OnStep && Steps != null && Steps.RestAt >= 0f) direct.Rest(Steps.RestAt, 0.2f);
                else direct.Settle(0.62f);
            }
            else if (direct.Playing)
            {
                direct.SetPace(speed);
                bool takeoff = direct.Moving != null && source != null && source.Locomotion != Locomotion.Grounded;
                var evade = Combat.Motor != null && Combat.Motor.Dodging;
                var settling = direct.Current != null && direct.Current.Steps && speed < 0.3f && source.Locomotion == Locomotion.Grounded;
                // A blow lands an eighth of a second after the button: the stance lets go before it, or the hit came ahead of the hand.
                direct.Stop(takeoff ? 0.085f : bare ? 0.05f : pivoting ? 0.115f : evade ? 0.145f : settling ? 0.36f : 0.2f);
            }
        }

        /// <summary>
        /// The hero's own stance, for one who has it: at rest, with free hands and nobody to face. Whoever talks, fights, aims,
        /// crouches or holds something keeps the shared one, which looks where the hero looks.
        /// </summary>
        private bool Stands(IAnimationSource source, float speed, DirectLayer direct)
        {
            // The figure of the inventory does nothing else, and has every weapon put away.
            if (Animator != null && Animator.Posed) return direct.Stand != null;
            if (direct.Stand == null || Animator == null || source is not PlayerMotor motor || source.Locomotion != Locomotion.Grounded || !motor.IsGrounded || motor.Dodging) return false;
            if (!HandsFree(motor)) return false;
            if (speed > 0.12f || motor.RequestedGroundSpeed > 0.05f) return false;
            // Once in it, only what is above takes the hero out of it. Until then the stop has to be over.
            return direct.Playing && (direct.AtRest || direct.OnStep) || direct.Weight <= 0f && Animator.AtEase;
        }

        /// <summary>Nothing in the hands, nobody to face and nothing under way: the hero is free to move their own way.</summary>
        private bool HandsFree(PlayerMotor motor) =>
            !(Animator.Armed || Animator.ShieldInHand || Animator.Guarding || Animator.Aiming || Animator.Tracking || Animator.Kneeling || Animator.Crouching ||
                Animator.Gathering.Active || Animator.ActionPlaying || Animator.PreviewClip != null || Animator.Impacts.Flinching || motor.RestAt != null || _reach > 0f || BowOut);

        /// <summary>The hero's own steps (<see cref="HeroBearing.Steps"/>), or null.</summary>
        internal OwnSteps Steps;
        private int _stepSerial = -1;
        internal bool FreeToStep => Animator != null && Combat != null && !Combat.ClipRunning && Animator.Source is PlayerMotor motor && motor.IsGrounded && !motor.Dodging &&
            Rig.Direct.LowStance <= 0f && HandsFree(motor);

        /// <summary>
        /// The recorded gait for this pace: the run while the run button is held, the jog of the trot and, for a hero who has
        /// one, a walk of their own with free hands. The speed crosses the lower bands on the way up and in a fast stop, so what
        /// is asked for counts as much as what is measured.
        /// </summary>
        private Gait GaitFor(IAnimationSource source, float speed, DirectLayer direct)
        {
            if (Animator == null || source == null || source.Locomotion != Locomotion.Grounded || Animator.Guarding || Animator.Aiming) return null;
            var on = direct.Playing ? direct.Moving : null;
            if (direct.Run != null && Sprinting != null && Sprinting() && speed > 3f)
                return !Animator.Tracking || Vector3.Dot(transform.forward, source.Velocity) > 0.9f * speed ? direct.Run : null;

            if (Animator.Tracking || Animator.ActionPlaying || Animator.Kneeling || Animator.Crouching || Animator.PreviewClip != null ||
                direct.LowStance > 0f || Animator.Gathering.Active || Animator.Impacts.Flinching ||
                Combat.Motor != null && Combat.Motor.Dodging) return null;
            var asked = source is PlayerMotor motor ? motor.RequestedGroundSpeed : speed;
            if (direct.Jog != null && asked > (on == direct.Jog ? 1.8f : 2f) && speed > (on == direct.Jog ? 1.65f : 1.9f)) return direct.Jog;
            // Slowing from the run or the trot to the walk, the legs jog until the body goes slowly enough to walk.
            if (direct.Jog != null && (on == direct.Jog || on == direct.Run) && asked > 0.05f && speed > 1.95f) return direct.Jog;
            if (direct.Walk == null || Animator.Armed || Animator.ShieldInHand) return null;
            var top = on == direct.Walk ? 2.05f : 1.9f;
            return asked > 0.05f && asked <= top && speed > (on == direct.Walk ? 0.12f : 0.2f) && speed < top ? direct.Walk : null;
        }

        // Each copy was baked in a different orientation. Construct matching frames
        // from the rim centre, boss and first rivet, even when the renderer is hidden.
        private static Transform ShieldSocket(List<Renderer> parts)
        {
            var rim = parts.Find(p => p.name.Contains("Aro"));
            var marked = rim != null ? rim.transform.parent.Find("Encaixe do escudo") : null;
            if (marked != null) return marked;
            var boss = parts.Find(p => p.name.Contains("Umbo"));
            var rivet = parts.Find(p => p.name.Contains("Rebite 0"));
            if (rim == null || boss == null || rivet == null) return null;
            var center = rim.transform.position;
            var normal = boss.transform.position - center;
            var radial = rivet.transform.position - center;
            if (Vector3.Cross(normal, radial).sqrMagnitude < 1e-9f) return null;
            var socket = new GameObject("Encaixe do escudo").transform;
            socket.SetParent(rim.transform.parent, false);
            socket.SetPositionAndRotation(center, Quaternion.LookRotation(normal, radial));
            return socket;
        }

        private void OnDestroy()
        {
            _sling?.Drop();
            _lowSling?.Drop();
        }

        private void LateUpdate()
        {
            if (Character == null) return;
            if (Rig.ShieldLocksWrist && _reach > 0f && Character.Shield != null)
            {
                // The fist is around the handle: the hand goes where the forearm and the shield go.
                var wrist = Rig.WristL;
                wrist.rotation = Quaternion.Slerp(wrist.rotation, Rig.ElbowL.rotation, Mathf.SmoothStep(0f, 1f, _reach));
                if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
                if (_driver != null) _driver.Apply(wrist);
            }

            HangOnBack();
            if (!_onBack)
            {
                FollowSheath();
                HangSheath();
                (TravelGear.WideGuard(_equipped) ? _lowSling : _sling)?.Follow(Rig.LegL, Rig.KneeL, Aside, Fuller + Skirted);
            }

            if (!_onBack && Pleats != null && _scabbard != null && Combat != null && Combat.UsesSheath && _scabbard.gameObject.activeInHierarchy) Pleats.Press(_scabbard.transform, Aside);
            HoldArms();
            KeepArmsAhead();
            if (Rig.HoldR.HasValue && _sheath != null && Combat != null && !_onBack)
            {
                ReachHilt();
                AimHand();
            }

            if (Rig.HoldR.HasValue && _sheath != null && Combat != null) ClearHilt();
            if (_rest != null) ClearRim();
            ClearThighs();
            ClearBody();
            CarryShield();
            ClearBoard();

            CarryStaff();

            // Flat on the back.
            _slack = Mathf.MoveTowards(_slack, _rest == null ? 0f : -0.005f + _bulk, Time.deltaTime * 0.05f);
            if (_shield != null && _reach < 1f)
            {
                // Both attachment points follow the current frame. On interruption the
                // shield retraces the same outward arc instead of jumping to a socket.
                var t = Mathf.SmoothStep(0f, 1f, _reach);
                var lift = 4f * t * (1f - t);
                var body = Rig.transform;
                // The rim passes just outside the elbow. Adapt the arc to the
                // current arm pose so a relaxed arm never leaves a gap to the grip.
                var elbow = body.InverseTransformPoint(Rig.ElbowL.position);
                var socket = body.InverseTransformPoint(_armSocket.position);
                var reach = Mathf.Clamp(-elbow.x + 0.052f + socket.x * 0.5f, 0.095f, 0.20f);
                var path = Vector3.Lerp(_backSocket.position + _backSocket.forward * _slack, _armSocket.position, t)
                    + body.TransformVector(new Vector3(-reach, 0.036f, -0.128f)) * lift;
                var start = _backSocket.rotation;
                var corner = Quaternion.FromToRotation(_backSocket.forward, -body.right) * start;
                var a = Quaternion.Slerp(start, corner, t);
                var b = Quaternion.Slerp(corner, _armSocket.rotation, t);
                _shield.SetPositionAndRotation(path, Quaternion.Slerp(a, b, t));
                if (_pennant != null) _pennant.localScale = Vector3.one * (1f - t);
            }

            // Keep the blade pivot at the grip through both parent changes. Its
            // direction eases out of the sheath, and into it before the hand releases.
            if (_sheath == null || Combat == null || !Combat.UsesSheath) return;
            if (_onBack)
            {
                CarryFromBack();
                return;
            }

            var hand = _bladeRoot.parent == _gripParent;
            var time = Time.time - Combat.ClipStart;
            var amount = hand ? 1f : 0f;
            if (hand && Combat.CurrentClip == PlayerCombat.ClipAction.Draw)
                amount = Mathf.SmoothStep(0f, 1f, (time - DrawGrab) / 0.115f);
            else if (hand && Combat.CurrentClip == PlayerCombat.ClipAction.Sheathe)
                amount = Mathf.SmoothStep(0f, 1f, (SheatheRelease - time) / 0.12f);
            _bladeRoot.localPosition = _gripOffset;
            _bladeRoot.localRotation = Quaternion.identity;
            SeatHilt(Combat.CurrentClip == PlayerCombat.ClipAction.Draw, amount);
            var line = hand ? _line : 0f;
            var outside = line > 0f ? AimBlade(line) : 2f;
            // Only the part already clear of the scabbard is visible while
            // the hand turns the blade.
            if (_weaponRenderer != null && _equipped != null)
            {
                var length = !Closed ? 2f : line > 0f ? outside : amount < 1f ? Mathf.Lerp(TravelGear.Mouth(_equipped), 1.03f, amount) : 2f;
                if (!Mathf.Approximately(length, _visibleLength))
                {
                    _drawMask.SetFloat(Revealed, length);
                    _weaponRenderer.SetPropertyBlock(_drawMask);
                    _visibleLength = length;
                }
            }
            ClearLegs(hand && amount >= 1f);
            if (line > 0f)
                _bladeRoot.rotation = Quaternion.Slerp(Quaternion.FromToRotation(_scabbard.transform.forward, _weaponMesh.transform.forward) * _sheath.rotation,
                    _bladeRoot.rotation, _rolled);
            else if (hand && amount < 1f) _bladeRoot.rotation = Quaternion.Slerp(_sheath.rotation, _gripParent.rotation, amount);
        }

        /// <summary>
        /// Crouched, the clip has the sword arm only while it is about the hilt: it comes straight from the stance and goes
        /// straight back to it, over the thighs. The other arm keeps its guard.
        /// </summary>
        private void LendArms()
        {
            var direct = Rig != null ? Rig.Direct : null;
            if (direct == null) return;
            float left = 0f, right = 0f;
            // The clip on the body, not the action: it is still there while it fades.
            var draw = direct.Current != null && direct.Current == Rig.DrawSword;
            if (Combat != null && Rig.HoldR.HasValue && (draw || direct.Current != null && direct.Current == Rig.SheatheSword))
            {
                var off = Time.time - Combat.ClipStart - (draw ? DrawGrab : SheatheRelease);
                left = 1f;
                right = draw ? Mathf.SmoothStep(0f, 1f, (-off - 0.12f) / 0.26f) : Mathf.SmoothStep(0f, 1f, (off - 0.05f) / 0.3f);
            }

            var step = direct.Weight <= 0f ? 1f : Time.deltaTime / 0.18f;
            direct.LowArmL = Mathf.MoveTowards(direct.LowArmL, left, step);
            direct.LowArmR = Mathf.MoveTowards(direct.LowArmR, right, step);
        }

        private Vector3 _pass, _passing;
        private SecondBlade _second;
        private float _homeward;

        /// <summary>Over fuller thighs the sheath hangs nearer the arm that swings in a run: the arm opens as it goes by the hilt.</summary>
        private bool PassHilt(float low)
        {
            if (Rig.Body.Fleshed <= 0f) return false;
            Transform arm = Rig.ArmL, elbow = Rig.ElbowL, wrist = Rig.WristL;
            var wanted = Vector3.zero;
            if (_scabbard != null && !_onBack && Combat != null && Combat.UsesSheath && _scabbard.gameObject.activeInHierarchy && Combat.CurrentClip == PlayerCombat.ClipAction.None &&
                Rig.HoldL.HasValue && Rig.Direct.TwinArm <= 0f && _reach <= 0f && low <= 0f)
            {
                var hilt = _scabbard.transform;
                Vector3 from = hilt.position - hilt.forward * 0.1f, run = hilt.forward * 0.22f;
                var need = 0f;
                void Off(Vector3 p, float round)
                {
                    var near = from + run * Mathf.Clamp01(Vector3.Dot(p - from, run) / run.sqrMagnitude);
                    need = Mathf.Max(need, round - Vector3.Distance(p, near));
                }

                var palm = wrist.TransformPoint(Rig.HoldL.Value.position);
                Off(palm, 0.075f);
                Off(wrist.position, 0.07f);
                Off((wrist.position + elbow.position) * 0.5f, 0.07f);
                wanted = Rig.transform.InverseTransformDirection(Aside) * Mathf.Min(need * 1.3f, 0.05f);
            }

            _pass = Vector3.SmoothDamp(_pass, wanted, ref _passing, wanted.sqrMagnitude > _pass.sqrMagnitude ? 0.012f : 0.09f, float.PositiveInfinity, Time.deltaTime);
            if (_pass.sqrMagnitude < 1e-7f) return false;
            LimbReach.Solve(arm, elbow, wrist, wrist.position + Rig.transform.TransformVector(_pass), elbow.position - (arm.position + wrist.position) * 0.5f, 1f);
            return true;
        }

        /// <summary>Crouched, both hands go round the thighs in the blows that were recorded on his feet.</summary>
        private void ClearThighs()
        {
            var low = Rig.Direct != null && Animator != null ? Rig.Direct.LowStance : 0f;
            // Getting up, the hands come past the thighs a moment after the stance has ended.
            low = _thighs = Mathf.Max(low, Mathf.MoveTowards(_thighs, 0f, Time.deltaTime / 0.35f));
            // A hand that kneels, picks something or holds the bow is where it has to be.
            if (low > 0f && (Animator.KneeLoad > 0f || Animator.Gathering.Active || Animator.Aiming || _bow != null && _bow.Reach > 0f ||
                Animator.ActionPlaying && Animator.CurrentAction == ActionKind.Pickup)) low = _thighs = 0f;
            // On her feet too, the hand that has just put the second blade away comes back over a fuller thigh.
            if (Rig.Body.Fleshed > 0f && Rig.Direct != null)
            {
                if (_second == null) TryGetComponent(out _second);
                var away = _second != null && !_second.InFist && Rig.Direct.TwinArm > 0f;
                _homeward = Mathf.MoveTowards(_homeward, away ? 1f : 0f, Time.deltaTime / (away ? 0.1f : 0.35f));
            }

            var moved = _handL.Apply(Rig, true, Mathf.Max(low, _homeward), Time.deltaTime);
            moved |= PassHilt(low);
            if (!_handR.Apply(Rig, false, low, Time.deltaTime) && !moved) return;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            if (_driver == null) return;
            _driver.Apply(Rig.ArmL);
            _driver.Apply(Rig.ElbowL);
            _driver.Apply(Rig.WristL);
            _driver.Apply(Rig.ArmR);
            _driver.Apply(Rig.ElbowR);
            _driver.Apply(Rig.WristR);
        }

        /// <summary>Rolls the sword hand so the weapon passes outside the legs in whatever pose this frame ended in.</summary>
        private void ClearLegs(bool held)
        {
            // On its way out of the sheath and back into it the blade belongs beside the hip.
            held = held && _weaponMesh != null && _weaponMesh.gameObject.activeInHierarchy && _weaponMesh.sharedMesh != null
                && Combat.CurrentClip != PlayerCombat.ClipAction.Draw && (Combat.CurrentClip != PlayerCombat.ClipAction.Sheathe || Time.time < Combat.ClipStart);
            Vector3 hilt = default, tip = default;
            if (held)
            {
                hilt = _weaponMesh.transform.position;
                tip = _weaponMesh.transform.TransformPoint(Vector3.forward * _weaponMesh.sharedMesh.bounds.max.z);
            }

            var board = _reach >= 1f && _armShield != null && Character.Shield != null && Character.Shield.IsUsable ? _armSocket : null;
            if (!_legs.Apply(Rig, hilt, tip, held, board, Time.deltaTime)) return;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            if (_driver != null) _driver.Apply(Rig.WristR);
        }

        /// <summary>The arms as the animation left them, before this frame's gear moved them aside.</summary>
        private void HoldArms()
        {
            _armTurns ??= new (Transform joint, Quaternion turn)[]
            {
                (Rig.ArmL, default), (Rig.ElbowL, default), (Rig.WristL, default), (Rig.ArmR, default), (Rig.ElbowR, default), (Rig.WristR, default)
            };
            for (var i = 0; i < _armTurns.Length; i++)
                if (_armTurns[i].joint != null) _armTurns[i].turn = _armTurns[i].joint.localRotation;
            _armsHeld = true;
        }

        /// <summary>The animator blends from where the joints are: giving them back keeps the openings from piling up frame on frame.</summary>
        private void FreeArms()
        {
            if (!_armsHeld) return;
            _armsHeld = false;
            foreach (var (joint, turn) in _armTurns)
                if (joint != null) joint.localRotation = turn;
        }

        /// <summary>
        /// Walking her own way with a shield on the back, the hero swings the arms less far behind. Without this the elbows
        /// would go round the rim, and the arms open like wings at every step.
        /// </summary>
        private void KeepArmsAhead()
        {
            var direct = Rig.Direct;
            if (direct == null || direct.Walk == null || direct.Moving != direct.Walk) return;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            if (_driver == null) return;
            Keep(Rig.ArmL, Rig.ElbowL, Rig.WristL, _slungL * direct.Weight);
            Keep(Rig.ArmR, Rig.ElbowR, Rig.WristR, _slungR * direct.Weight);

            void Keep(Transform arm, Transform elbow, Transform wrist, float weight)
            {
                const float least = 0.02f, soft = 0.05f;
                if (weight <= 0f || arm == null || elbow == null || wrist == null) return;
                var line = (elbow.position - arm.position).normalized;
                var ahead = Vector3.Dot(line, Rig.transform.forward);
                var kept = least + soft * Mathf.Log(1f + Mathf.Exp((ahead - least) / soft));
                arm.rotation = Quaternion.AngleAxis((Mathf.Asin(Mathf.Clamp(ahead, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(kept, -1f, 1f))) * Mathf.Rad2Deg * weight, Rig.transform.right) * arm.rotation;
                _driver.Apply(arm);
                _driver.Apply(elbow);
                _driver.Apply(wrist);
            }
        }

        /// <summary>
        /// A sword on the hip holds the left arm a little out, as it does on anyone who wears one. The angle is whatever
        /// the hand needs to pass the hilt and the scabbard; it opens at once and closes slowly, so a walk or a run keeps
        /// one steady opening instead of a flutter at each swing.
        /// </summary>
        private void ClearHilt()
        {
            var motor = Combat.Motor;
            var worn = _scabbard != null && _scabbard.gameObject.activeSelf && (_onBack ? _out <= 0f && _scabbard.sharedMesh != null : _bladeRoot.parent == _sheath || _line > 0f) && _reach <= 0f &&
                (_bow == null || _bow.Reach <= 0f) && (motor == null || motor.Current == PlayerMotor.State.Grounded);
            _clear = Mathf.MoveTowards(_clear, worn ? 1f : 0f, Time.deltaTime * 5f);
            Transform arm = Rig.ArmL, elbow = Rig.ElbowL, wrist = Rig.WristL;
            if (_clear <= 0f || arm == null || elbow == null || wrist == null)
            {
                _spread = _spreadHold = _spreading = 0f;
                return;
            }

            var body = Rig.transform;
            Vector3 top = _sheath.TransformPoint(_belt), tip = _sheath.TransformPoint(_beltTip);
            if (_onBack)
            {
                // The point of a long sword comes down behind the left hip, where that hand swings back.
                var bounds = _scabbard.sharedMesh.bounds;
                (top, tip) = (_scabbard.transform.TransformPoint(Vector3.forward * bounds.min.z), _scabbard.transform.TransformPoint(Vector3.forward * bounds.max.z));
            }

            var hold = Rig.HoldL.HasValue ? wrist.TransformPoint(Rig.HoldL.Value.position) : wrist.position;
            // As a gait takes the body the arm falls into its swing at once, a palm in a frame: there it has to begin sooner.
            var taken = Rig.Direct != null && Rig.Direct.Moving != null && Rig.Direct.Weight < 1f;
            // The guard sticks out behind the hilt, and the hilt comes out to the hand that draws it.
            var guard = 0.03f * _swing;
            var need = Mathf.Max(Opening(hold, 0.088f * Rig.Body.Hand + guard), Opening(hold + (hold - wrist.position) * 0.75f, 0.080f * Rig.Body.Hand + guard));
            need = Mathf.Max(need, Mathf.Max(Opening(wrist.position, 0.072f * Rig.Body.Arm), Opening(Vector3.Lerp(wrist.position, elbow.position, 0.4f), 0.070f * Rig.Body.Arm)));
            // No two swings of a loose arm pass at the same place: a wide one may ask for more than the recorded one did.
            var loose = Rig.Direct != null && Rig.Direct.Limbs != null ? Rig.Direct.Limbs.Loosened : 0f;
            need = Mathf.Min(need, 17f + 9f * _swing + 6f * loose);
            var dt = Time.deltaTime;
            // A swing keeps its opening; who poses has none to keep, and must not bring the last one into the next picture.
            var closes = Animator != null && Animator.Posed ? 12f : 0.6f;
            _spreadHold = need >= _spreadHold ? need : Mathf.Lerp(_spreadHold, need, 1f - Mathf.Exp(-closes * dt));
            _spread = Mathf.SmoothDamp(_spread, _spreadHold, ref _spreading, 0.028f, float.PositiveInfinity, dt);
            if (_spread * _clear < 0.05f) return;
            arm.rotation = Quaternion.AngleAxis(-_spread * _clear, body.forward) * arm.rotation;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            if (_driver == null) return;
            _driver.Apply(arm);
            _driver.Apply(elbow);
            _driver.Apply(wrist);

            // Degrees out about the shoulder that take a point this far from the axis of the sword.
            float Opening(Vector3 point, float away)
            {
                var run = tip - top;
                var near = top + run * Mathf.Clamp01(Vector3.Dot(point - top, run) / run.sqrMagnitude);
                var off = point - near;
                var side = Vector3.Dot(off, -body.right);
                var rest = Mathf.Max(0f, off.sqrMagnitude - side * side);
                // From inside the line of the sword the way out is long: it begins a little before the hand is level with it.
                var early = taken ? 0.12f : 0.05f;
                var level = Mathf.SmoothStep(0f, 1f, (away + early - Mathf.Sqrt(rest)) / early);
                if (level <= 0f) return 0f;
                var missing = (Mathf.Sqrt(Mathf.Max(0f, away * away - rest)) - side) * level;
                var drop = Mathf.Max(0.2f, Vector3.Dot(arm.position - point, body.up));
                return Mathf.Max(0f, Mathf.Atan2(missing, drop) * Mathf.Rad2Deg);
            }
        }

        /// <summary>How long before the rim an arm begins to give way (m): the elbow of a run covers 3 cm a frame.</summary>
        private const float Early = 0.1f;
        /// <summary>Who poses for a picture swings nothing: any nearer and her hand goes into the skirt, any farther and the arms open.</summary>
        private const float PosedEarly = 0.05f;
        private Vector3 _pastL, _pastR;
        private float _trails = 22f;

        /// <summary>The elbows swing past the outside of the slung shield, not through its rim.</summary>
        private void ClearRim()
        {
            var motor = Combat != null ? Combat.Motor : null;
            var worn = Character.Shield != null && Character.Shield.IsUsable &&
                (motor == null || motor.Current == PlayerMotor.State.Grounded || motor.Current == PlayerMotor.State.Airborne);
            // The left hand keeps the bow until it is gone; the right one is free as soon as it leaves the string.
            var dt = Time.deltaTime;
            _slungL = Mathf.MoveTowards(_slungL, worn && (_bow == null || _bow.Reach <= 0f) ? 1f : 0f, dt * 5f);
            var pulling = _bow != null && Animator != null && Animator.Aiming;
            _slungR = Mathf.MoveTowards(_slungR, worn && !pulling ? 1f : 0f, dt * (pulling ? 5f : 14f));
            var stowed = 1f - Mathf.SmoothStep(0f, 1f, _reach);
            if (stowed <= 0f) return;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            var centre = _backSocket.position + _backSocket.forward * _slack;
            var frame = Quaternion.Inverse(_backSocket.rotation);
            var direct = Rig.Direct;
            _trails = Mathf.MoveTowards(_trails, direct != null && direct.Weight > 0f && direct.Moving == null ? 0f : 22f, dt * 260f);
            var early = Animator != null && Animator.Posed ? PosedEarly : direct != null && direct.Walk != null && direct.Moving == direct.Walk ? Mathf.Lerp(Early, 0.02f, direct.Weight) : Early;
            Pass(Rig.ArmL, Rig.ElbowL, Rig.WristL, -Rig.transform.right, _slungL * stowed, ref _pastL);
            Pass(Rig.ArmR, Rig.ElbowR, Rig.WristR, Rig.transform.right, _slungR * stowed, ref _pastR);

            void Pass(Transform arm, Transform elbow, Transform wrist, Vector3 side, float weight, ref Vector3 past)
            {
                if (weight <= 0f || arm == null || elbow == null || wrist == null) { past = Vector3.zero; return; }
                var root = arm.position;
                var turn = Mathf.Max(Turn(elbow.position, 0.056f * Rig.Body.Arm), Mathf.Max(Turn(Vector3.Lerp(root, elbow.position, 0.72f), 0.062f * Rig.Body.Arm),
                    Turn(Vector3.Lerp(elbow.position, wrist.position, 0.35f), 0.049f * Rig.Body.Arm)));
                turn = Mathf.Min(turn, 22f);
                if (turn < 0.05f && past.sqrMagnitude < 0.0025f) { past = Vector3.zero; return; }
                var line = (elbow.position - root).normalized;
                var aside = Quaternion.AngleAxis(turn, Vector3.Cross(line, side)) * line;
                // It gives way outward and a little up, not only forward: the swing of a run keeps most of its length on both sides.
                float along = Vector3.Dot(line, Rig.transform.forward), beside = Vector3.Dot(aside, side), hangs = -Vector3.Dot(line, Rig.transform.up);
                var kept = Rig.transform.forward * along + side * beside - Rig.transform.up * Mathf.Sqrt(Mathf.Max(0.01f, 1f - along * along - beside * beside));
                aside = Vector3.Slerp(aside, kept.normalized, 0.4f * Mathf.SmoothStep(0f, 1f, (hangs - 0.1f) / 0.25f));
                // The way round has a weight of its own, as a turn in the body's space: quick to give way and slow to come back, never
                // from one frame to the next. It starts early enough (Early) not to be late at the rim.
                Quaternion.FromToRotation(line, aside).ToAngleAxis(out var angle, out var axis);
                var wanted = angle < 0.01f ? Vector3.zero : Rig.transform.InverseTransformDirection(axis) * angle;
                past = Vector3.Lerp(past, wanted, 1f - Mathf.Exp(-(wanted.sqrMagnitude > past.sqrMagnitude ? 42f : 17f) * dt));
                // A clip that takes the arms gets them where it needs them.
                past = wanted + Vector3.ClampMagnitude(past - wanted, _trails);
                arm.rotation = Quaternion.AngleAxis(past.magnitude * weight, Rig.transform.TransformDirection(past.normalized)) * arm.rotation;
                if (_driver == null) return;
                _driver.Apply(arm);
                _driver.Apply(elbow);
                _driver.Apply(wrist);

                // Degrees about the shoulder that carry a point of the limb, of this radius, clear of the rim.
                float Turn(Vector3 point, float radius)
                {
                    const float back = -0.0145f;
                    var at = frame * (point - centre);
                    // It starts to give way a palm before it gets level with the shield, so the swing stays one curve; two fingers
                    // are enough for the short, slow swing of her own walk.
                    var near = Mathf.SmoothStep(0f, 1f, (at.z - back + radius + early) / early);
                    if (near <= 0f) return 0f;
                    var gap = Mathf.Max(0f, back - at.z);
                    var rim = HeroShield.Rim * 0.001f + radius * Mathf.SmoothStep(0f, 1f, 1f - gap / (1.6f * radius));
                    Vector2 off = at, way = frame * side;
                    way = way.normalized;
                    var along = Vector2.Dot(off, way);
                    var rest = rim * rim - off.sqrMagnitude + along * along;
                    near *= Mathf.SmoothStep(0f, 1f, 1f + (rim - Mathf.Sqrt(Mathf.Max(0f, rim * rim - rest))) / 0.05f);
                    if (near <= 0f) return 0f;
                    var missing = (Mathf.Sqrt(Mathf.Max(0f, rest)) - along) * near;
                    return missing > 0f ? Mathf.Asin(Mathf.Min(0.5f, missing / Mathf.Max(0.12f, Vector3.Distance(point, root)))) * Mathf.Rad2Deg : 0f;
                }
            }
        }

        /// <summary>
        /// The shield rides on the fist and one loose loop: in a wide swing the sleeve pushes its upper edge out, and it
        /// tilts about the fist by as much as the shoulder and the upper arm need to stay behind the boards.
        /// </summary>
        private void ClearBoard()
        {
            if (!Rig.ShieldLocksWrist || _armSocket == null || Rig.ArmL == null || !Rig.HoldL.HasValue) return;
            if (_armShield == null)
            {
                if (!_parts.TryGetValue(GearPart.ShieldHand, out var pieces)) return;
                _armShield = new GameObject("Escudo no braço").transform;
                _armShield.SetParent(Rig.ElbowL, false);
                _armShield.position = Rig.WristL.TransformPoint(Rig.HoldL.Value.position);
                foreach (var piece in pieces) piece.transform.SetParent(_armShield, true);
                _armSocket.SetParent(_armShield, true);
            }

            _armShield.localRotation = Quaternion.identity;
            var dt = Time.deltaTime;
            Vector3 lean = default;
            if (_reach > 0f)
            {
                Vector3 centre = _armSocket.position, face = _armSocket.forward, fist = _armShield.position;
                Vector3 shoulder = Rig.ArmL.position, elbow = Rig.ElbowL.position;
                lean = Wider(Lean(shoulder, 0.088f * Rig.Body.Arm), Wider(Lean(Vector3.Lerp(shoulder, elbow, 0.35f), 0.078f * Rig.Body.Arm),
                    Lean(Vector3.Lerp(shoulder, elbow, 0.6f), 0.068f * Rig.Body.Arm)));

                Vector3 Wider(Vector3 a, Vector3 b) => a.sqrMagnitude > b.sqrMagnitude ? a : b;

                // The turn about the fist, as an axis times degrees, that takes the board past a ball of the body.
                Vector3 Lean(Vector3 ball, float radius)
                {
                    const float rim = HeroShield.Rim * 0.001f, back = (HeroShield.Batten + 4f) * 0.001f;
                    var off = ball - centre;
                    var depth = Vector3.Dot(off, face);
                    var flat = off - face * depth;
                    var beyond = Mathf.Max(0f, flat.magnitude - rim);
                    if (beyond >= radius) return Vector3.zero;
                    var through = depth + Mathf.Sqrt(radius * radius - beyond * beyond) + back;
                    if (through <= 0f) return Vector3.zero;
                    var arm = Vector3.ProjectOnPlane(ball - fist, face);
                    var reach = arm.magnitude;
                    return reach < 0.05f ? Vector3.zero : Vector3.Cross(arm / reach, face) * (Mathf.Min(17f, Mathf.Atan2(through, reach) * Mathf.Rad2Deg));
                }
            }

            lean = Quaternion.Inverse(Rig.ElbowL.rotation) * lean;
            _lean = Vector3.Lerp(_lean, lean, 1f - Mathf.Exp(-(lean.sqrMagnitude > _lean.sqrMagnitude ? 26f : 7f) * dt));
            var turn = _lean.magnitude;
            if (turn > 0.05f) _armShield.localRotation = Quaternion.AngleAxis(turn, _lean / turn);
        }

        private void Show(GearPart part, bool visible)
        {
            if (!_parts.TryGetValue(part, out var renderers) || renderers == null) return;
            foreach (var r in renderers)
                if (r != null && r.enabled != visible)
                    r.enabled = visible;
        }
    }
}
