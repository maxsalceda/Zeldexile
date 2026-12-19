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
    public sealed class HeroPresenter : MonoBehaviour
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
        public float DrawGrab { get; private set; }
        /// <summary>Seconds into the sheathe clip when the hand lets go of the hilt in the sheath.</summary>
        public float SheatheRelease { get; private set; }

        private readonly Dictionary<GearPart, List<Renderer>> _parts = new Dictionary<GearPart, List<Renderer>>();
        private Transform _bladeRoot;
        /// <summary>The joint the held sword hangs on, and the place on the hips where it rests in its sheath.</summary>
        private Transform _gripParent, _sheath;
        private Vector3 _gripOffset, _hangOrigin, _hangPivot, _hangAxis;
        private Quaternion _hangRotation;
        private bool _raisedSheath;
        private Transform _shield, _backSocket, _armSocket, _pennant, _medallion, _harness;
        private MeshFilter _weaponMesh, _scabbard;
        internal MeshFilter EquippedMesh => _weaponMesh;
        internal Transform ShieldFace => _armSocket;
        private MeshRenderer _weaponRenderer;
        private WeaponDefinition _equipped, _fittedShield;
        private static readonly int ShieldTier = Shader.PropertyToID("_ShieldTier");
        private MaterialPropertyBlock _drawMask;
        private static readonly int Revealed = Shader.PropertyToID("_Revealed");
        private float _visibleLength = 2f;
        private HeroBow _bow;
        private PlayerClimate _climate;
        private float _reach;
        private int _clipSerial = -1;

        private void Start()
        {
            if (Rig == null) return;
            _climate = GetComponent<PlayerClimate>();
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
                    _harness = ShieldHarness.Attach(Rig, _backSocket);
                    var boss = TravelGear.Piece("Medalhão solar", _shield, Vector3.zero, Quaternion.identity);
                    boss.sharedMesh = TravelGear.Boss();
                    _medallion = boss.transform;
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
            _parts[GearPart.BowHand] = HeroBow.Fit(Rig, bowHand, true);
            _parts[GearPart.BowBack] = HeroBow.Fit(Rig, bowBack, false);
            if (_parts[GearPart.BowHand]?.Count > 0 && _parts[GearPart.BowBack]?.Count > 0)
            {
                _bow = _parts[GearPart.BowHand][0].GetComponent<HeroBow>();
                if (_bow != null)
                {
                    _bow.BackSocket = _parts[GearPart.BowBack][0].transform;
                    _bow.Reach = 0f;
                }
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
                _bladeRoot.position = grip.transform.position;
                foreach (var r in sword) r.transform.SetParent(_bladeRoot, true);
                _gripParent = _bladeRoot.parent;
                _gripOffset = _bladeRoot.localPosition;
                PlaceSheath();
            }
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

            DrawGrab = Slowest(draw, 0.25f, 0.6f);
            var held = HandOnHips(draw, DrawGrab);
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
                _scabbard = TravelGear.Piece("Bainha", _sheath, hilt, orientation);
                var sling = TravelGear.Piece("Suspensão", _scabbard.transform, Vector3.zero, Quaternion.identity);
                sling.sharedMesh = TravelGear.Sling(Rig.Hips, _scabbard.transform);
                _weaponMesh = TravelGear.Piece("Arma equipada", _bladeRoot, Vector3.zero, orientation);
                _weaponRenderer = _weaponMesh.GetComponent<MeshRenderer>();
                _drawMask = new MaterialPropertyBlock();
            }

            var best = float.MaxValue;
            var target = place.MultiplyPoint3x4(hilt);
            var inHand = grip.MultiplyPoint3x4(hilt);
            for (var t = sheathe.Duration * 0.5f; t <= sheathe.Duration; t += DirectClip.TrackStep)
            {
                var d = (HandOnHips(sheathe, t).MultiplyPoint3x4(inHand) - target).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                SheatheRelease = t;
            }
        }

        /// <summary>
        /// The held sword's blade, from the hilt (the grip pivot) toward the middle of the sword's meshes, and the hilt
        /// itself, both in the grip joint's space.
        /// </summary>
        private Vector3 BladeAxis(out Vector3 hilt)
        {
            hilt = _gripParent.InverseTransformPoint(_bladeRoot.position);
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

            var hasWeapon = Character.Weapon != null && Character.Weapon.IsUsable;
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
                Show(GearPart.SwordHand, hasWeapon && drawn);
                Show(GearPart.SwordBack, hasWeapon && !drawn);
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
            if (_harness != null && _harness.gameObject.activeSelf != hasShield) _harness.gameObject.SetActive(hasShield);
            if (_medallion != null)
            {
                var socket = _reach >= 1f ? _armSocket : _shield;
                if (_medallion.parent != socket) _medallion.SetParent(socket, false);
                if (_medallion.gameObject.activeSelf != hasShield) _medallion.gameObject.SetActive(hasShield);
            }
            Show(GearPart.ShieldHand, hasShield && _reach >= 1f);
            Show(GearPart.ShieldBack, hasShield && _reach < 1f);
            if (_bow != null)
                _bow.Reach = hasBow ? Mathf.MoveTowards(_bow.Reach, aiming ? 1f : 0f, Time.deltaTime / 0.23f) : 0f;
            var drawingBow = _bow != null ? _bow.Reach > 0f : aiming;
            Show(GearPart.BowHand, hasBow && drawingBow);
            Show(GearPart.BowBack, hasBow && !drawingBow);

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
                Animator.Tracking = Combat != null && Combat.Targeting != null && Combat.Targeting.Target != null;
                Animator.Kneeling = kneeling;
                Animator.Praying = kneeling && Praying != null && Praying();
                Animator.Crouching = Crouching != null && Crouching();
                Animator.Hearth = _climate != null && Animator.Crouching && !drawn && !fighting && !guarding &&
                    !aiming && !kneeling && !Animator.Tracking ? _climate.Hearth : null;
                Animator.Armed = hasWeapon && drawn;
                Animator.ShieldInHand = hasShield && (guarding || drawn);
            }

            PlayClips();
        }

        /// <summary>
        /// The bone-for-bone clips: combat's full-body clip (draw, sheathe, a basic combo swing) from the moment it
        /// started, else the sprint loop while the run button sprints on the ground, else back to the procedural body.
        /// </summary>
        private void PlayClips()
        {
            var direct = Rig != null ? Rig.Direct : null;
            if (direct == null || Combat == null) return;
            direct.Grounded = Combat.Motor == null || Combat.Motor.IsGrounded && !Combat.Motor.Dodging;
            if (Combat.ClipRunning)
            {
                if (_clipSerial == Combat.ClipSerial) return;
                _clipSerial = Combat.ClipSerial;
                DirectClip clip = null;
                switch (Combat.CurrentClip)
                {
                    case PlayerCombat.ClipAction.Draw: clip = Rig.DrawSword; break;
                    case PlayerCombat.ClipAction.Sheathe: clip = Rig.SheatheSword; break;
                    case PlayerCombat.ClipAction.Attack1: clip = Rig.BasicAttack1; break;
                    case PlayerCombat.ClipAction.Attack2: clip = Rig.BasicAttack2; break;
                    case PlayerCombat.ClipAction.Heavy: clip = Rig.HeavyAttack; break;
                }

                var striking = clip == Rig.BasicAttack1 || clip == Rig.BasicAttack2;
                var elapsed = Time.time - Combat.ClipStart;
                // The layer adds this frame's time before posing. The motor has walked the blow's travel up to now.
                if (clip == Rig.HeavyAttack) direct.Play(clip, false, 0.2f, elapsed - Time.deltaTime);
                else direct.Play(clip, false, striking ? 0.17f : 0.12f, elapsed);
                return;
            }

            _clipSerial = -1;
            var source = Animator != null ? Animator.Source : null;
            var measured = source is Player.PlayerMotor motor ? motor.LocomotionVelocity : source?.Velocity ?? Vector3.zero;
            var speed = new Vector3(measured.x, 0f, measured.z).magnitude;
            var pivoting = source is PlayerMotor mover && Mathf.Abs(mover.TurnRequest) > 38f;
            var sprint = !pivoting && Rig.Sprint != null && Sprinting != null && Sprinting() && source != null
                         && source.Locomotion == Locomotion.Grounded && speed > 3f
                         && !Animator.Guarding && !Animator.Aiming && (!Animator.Tracking ||
                             Vector3.Dot(transform.forward, source.Velocity) > 0.9f * speed);
            if (sprint)
            {
                direct.GroundRig = Rig;
                if (direct.Current != Rig.Sprint || !direct.Playing) direct.Play(Rig.Sprint, true, 0.2f, Animator.SprintStart * Rig.Sprint.Duration);
                direct.SetLoopRate(Mathf.Clamp(speed / 4.90f, 0.86f, 1.49f) / Rig.StrideScale);
            }
            else if (direct.Playing)
            {
                bool takeoff = direct.Current == Rig.Sprint && source != null && source.Locomotion != Locomotion.Grounded;
                var evade = Combat.Motor != null && Combat.Motor.Dodging;
                var settling = direct.Current == Rig.HeavyAttack && speed < 0.3f && source.Locomotion == Locomotion.Grounded;
                direct.Stop(takeoff ? 0.085f : pivoting ? 0.115f : evade ? 0.145f : settling ? 0.36f : 0.2f);
                if (takeoff) direct.GroundRig = null;
            }
        }

        // Each copy was baked in a different orientation. Construct matching frames
        // from the rim centre, boss and first rivet, even when the renderer is hidden.
        private static Transform ShieldSocket(List<Renderer> parts)
        {
            var rim = parts.Find(p => p.name.Contains("Aro"));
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

        private void LateUpdate()
        {
            if (Character == null) return;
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
                var path = Vector3.Lerp(_backSocket.position, _armSocket.position, t)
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
            // Tip the belt loop about the hilt so the point clears the dirt
            // when the hero settles on one knee. Restore the exact draw grip.
            var load = Animator != null ? Animator.KneeLoad : 0f;
            if (load > 0f || _raisedSheath)
            {
                var tilt = Quaternion.AngleAxis(22f * load, _hangAxis);
                _sheath.localPosition = _hangPivot + tilt * (_hangOrigin - _hangPivot);
                _sheath.localRotation = tilt * _hangRotation;
                _raisedSheath = load > 0f;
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
            // Only the part already clear of the scabbard is visible while
            // the hand turns the blade. Sticks and polearms rest in open loops.
            if (_weaponRenderer != null && _equipped != null)
            {
                bool closed = _equipped.Class != WeaponClass.Spear && !_equipped.IsWood
                    && !(_equipped.Class == WeaponClass.TwoHanded && _equipped.Tier == 1);
                var length = closed && amount < 1f ? Mathf.Lerp(0.118f, 1.03f, amount) : 2f;
                if (!Mathf.Approximately(length, _visibleLength))
                {
                    _drawMask.SetFloat(Revealed, length);
                    _weaponRenderer.SetPropertyBlock(_drawMask);
                    _visibleLength = length;
                }
            }
            if (!hand || amount >= 1f) return;
            if (Combat.CurrentClip == PlayerCombat.ClipAction.Sheathe)
                _bladeRoot.position = Vector3.Lerp(_sheath.TransformPoint(_gripOffset), _bladeRoot.position, amount);
            _bladeRoot.rotation = Quaternion.Slerp(_sheath.rotation, _gripParent.rotation, amount);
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
