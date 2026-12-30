using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The second one-handed weapon on the body: a scabbard on the right hip, the mirror of the one on the left, and the
    /// blade in the left fist while the first is drawn. The left hand comes to the hilt for it and takes it back
    /// (SecondBlade.Hand); when that hand is wanted elsewhere, for the bow or the water, the blade goes home by itself.
    /// </summary>
    [DefaultExecutionOrder(1160)] // After the presenter has hung the first sword and settled the arms.
    public sealed partial class SecondBlade : MonoBehaviour
    {
        /// <summary>Seconds a blade that nobody holds takes to its scabbard.</summary>
        private const float FlyTime = 0.42f;
        /// <summary>From the middle of the fist on the hilt to the mouth of the scabbard, and the part of that flight on which the blade is already in it.</summary>
        private const float Mouth = 0.118f, Inside = 0.5f;
        private static readonly int Revealed = Shader.PropertyToID("_Revealed");

        private HeroPresenter _presenter;
        private CharacterRig _rig;
        private Transform _hips;
        private MeshFilter _blade, _scabbard;
        private SheathSling _sling;
        private readonly HiltAside _hiltAside = new HiltAside();
        private MeshRenderer _surface;
        private MaterialPropertyBlock _mask;
        private Matrix4x4 _mirror;
        private WeaponDefinition _shown;
        private float _clear, _spread, _spreadHold, _spreading;
        /// <summary>From one to nothing while the blade flies home, and where it was last seen in the hand, in the space of the hips.</summary>
        private float _flight;
        private Vector3 _leftAt;
        private Quaternion _leftTurn = Quaternion.identity, _flown = Quaternion.identity;
        private bool _leftInside;
        /// <summary>How far the left hand is closed.</summary>
        private float _grip;
        private SkinnedRigDriver _driver;
        private readonly LegClearance _legs = new LegClearance(left: true);

        /// <summary>The blade in the left hand or on the right hip, for captures and tests; null while there is none.</summary>
        internal Transform Blade => _blade != null && _blade.gameObject.activeSelf ? _blade.transform : null;
        internal Transform Scabbard => _scabbard != null && _scabbard.gameObject.activeSelf ? _scabbard.transform : null;
        /// <summary>0 on the hip, 1 in the guard with the blade out, between them on its way.</summary>
        internal float Reach => _flight > 0f ? _flight * 0.99f : !_inFist ? 0f : _turn == Turn.None || _turn == Turn.Draw && _line <= 0f ? 1f : 0.5f;
        /// <summary>The hand has the hilt.</summary>
        internal bool InFist => _inFist;

        /// <summary>Straight out from the hip this one hangs on.</summary>
        private Vector3 Aside => Vector3.ProjectOnPlane(_rig.LegR.position - _rig.LegL.position, transform.up).normalized;

        public static SecondBlade Attach(HeroPresenter presenter)
        {
            var second = presenter.gameObject.AddComponent<SecondBlade>();
            second._presenter = presenter;
            return second;
        }

        private void Start()
        {
            // The presenter's own Start has run: he still stands at rest, facing forward, with the first scabbard hung.
            _rig = _presenter.Rig;
            var skeleton = _rig != null && _rig.Direct != null ? _rig.Direct.Skeleton : null;
            var first = _presenter.Scabbard;
            if (skeleton == null || first == null || !_rig.HoldL.HasValue || _rig.WristL == null)
            {
                enabled = false;
                return;
            }

            _hips = skeleton.Bones[skeleton.Hips];
            // Across the middle of the body, in the space of the hips.
            var body = _hips.worldToLocalMatrix * transform.localToWorldMatrix;
            _mirror = body * Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) * body.inverse;

            _scabbard = TravelGear.Piece("Bainha da segunda arma", _hips, Vector3.zero, Quaternion.identity, true);
            Place(_hips.worldToLocalMatrix * first.transform.localToWorldMatrix);
            var sling = TravelGear.Piece("Suspensão da segunda arma", _scabbard.transform, Vector3.zero, Quaternion.identity, true);
            var straps = Mirrored(TravelGear.Sling(_rig.Hips, first.transform, _presenter.Fuller));
            _sling = new SheathSling(sling, straps, _hips, _scabbard.transform, _rig.LegR, _rig.KneeR, Aside, _presenter.Fuller);
            Destroy(straps);
            _blade = TravelGear.Piece("Segunda arma", _scabbard.transform, Vector3.zero, Quaternion.identity, true);
            _surface = _blade.GetComponent<MeshRenderer>();
            _mask = new MaterialPropertyBlock();
            _scabbard.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            _sling?.Drop();
        }

        private WeaponInstance Weapon
        {
            get
            {
                var weapon = _presenter.Character != null ? _presenter.Character.SecondWeapon : null;
                return weapon != null && weapon.IsUsable ? weapon : null;
            }
        }

        private void Update()
        {
            // The presenter has already given the arms back to the animation; the roll of the forearm was on top of that.
            var given = _rig.WristL.localRotation;
            _legs.Undo();
            _rig.WristL.localRotation = given;
            var weapon = Weapon;
            var worn = weapon != null;
            if (_scabbard.gameObject.activeSelf != worn)
            {
                _scabbard.gameObject.SetActive(worn);
                _inFist = false;
                _flight = 0f;
            }

            if (_blade.gameObject.activeSelf != worn) _blade.gameObject.SetActive(worn);
            if (worn && weapon.Definition != _shown)
            {
                _shown = weapon.Definition;
                (_blade.sharedMesh, _scabbard.sharedMesh) = TravelGear.For(_shown);
            }

            // It is the last to come and the first to go back: one blade at a time crosses in front of him, and the left hand
            // is free for what the clips have it do about the other sword.
            var dt = Time.deltaTime;
            var animator = _presenter.Animator;
            var combat = _presenter.Combat;
            if (combat != null)
            {
                combat.SheatheLead ??= Lead;
                combat.SecondInHand ??= () => _inFist;
            }

            var clip = combat != null && combat.ClipRunning ? combat.CurrentClip : PlayerCombat.ClipAction.None;
            var armed = animator != null && animator.Armed;
            // The bow, the water or a rope want this hand.
            var able = worn && !_presenter.BowOut && (armed || clip == PlayerCombat.ClipAction.Sheathe && !combat.Aiming);
            if (_flight > 0f) _flight = Mathf.MoveTowards(_flight, 0f, dt / FlyTime);
            else if (_inFist && !able) LetGo();
            Advance(combat, clip, armed, able, dt);
            // The arm that would carry the shield holds the blade: bent, its fist closed whatever the clips recorded.
            _grip = Mathf.MoveTowards(_grip, _inFist ? 1f : 0f, dt / 0.1f);
            if (!worn && _grip <= 0f && _shown == null) return;
            _rig.Direct.ShieldGrip = Mathf.Max(_rig.Direct.ShieldGrip, _grip);
            if (animator == null) return;
            animator.TwoBlades = _inFist;
            animator.ShieldInHand |= _inFist;
        }

        private void LateUpdate()
        {
            var worn = _scabbard.gameObject.activeSelf;
            if (_shown == null || !worn && _chest <= 0f && _arm <= 0f && _clear <= 0f) return;
            FollowRoad();
            Hang();
            if (worn) _sling.Follow(_rig.LegR, _rig.KneeR, Aside, _presenter.Fuller + _presenter.Skirted);
            if (worn && _presenter.Pleats != null) _presenter.Pleats.Press(_scabbard.transform, Aside);
            ClearHilt(worn);
            LeadHand();
            if (!worn) return;
            var hip = _scabbard.transform;
            var wrist = _rig.WristL;
            var hilt = Palm;
            if (_legs.Apply(_rig, hilt, hilt + wrist.rotation * (_rig.HoldL.Value.rotation * Vector3.up) * (Whole * hip.lossyScale.z), _inFist && (_turn == Turn.None || _turn == Turn.Draw && _line <= 0f || _turn == Turn.Stow && _arm < 0.6f), null, Time.deltaTime))
            {
                if (_driver == null) _driver = _rig.GetComponent<SkinnedRigDriver>();
                if (_driver != null) _driver.Apply(wrist);
            }

            // In the hand it belongs to the wrist: whatever still moves the arm this frame carries it along.
            var parent = _inFist ? wrist : hip;
            var blade = _blade.transform;
            if (blade.parent != parent) blade.SetParent(parent, true);
            blade.localScale = Divide(hip.lossyScale, parent.lossyScale);
            var bare = Mouth;
            if (_inFist)
            {
                bare = Carry(blade);
                _leftAt = _hips.InverseTransformPoint(blade.position);
                _leftTurn = _flown = Quaternion.Inverse(_hips.rotation) * blade.rotation;
            }
            else if (_flight > 0f) bare = Fly(blade, hip, Whole);
            else blade.SetPositionAndRotation(hip.position, hip.rotation);
            if (!_inFist) _slip = wrist.InverseTransformVector(Vector3.ClampMagnitude(hip.position - Palm, 0.09f));

            // Sticks rest in open loops; a blade shows only what is out of the scabbard.
            _mask.SetFloat(Revealed, _shown.IsWood ? 2f : bare);
            _surface.SetPropertyBlock(_mask);
        }

        /// <summary>The way home of a blade the hand had to let go: round his front to the mouth, then in along its own length.</summary>
        private float Fly(Transform blade, Transform hip, float whole)
        {
            var from = _hips.TransformPoint(_leftAt);
            var turn = _hips.rotation * _leftTurn;
            if (_leftInside)
            {
                var t = Smooth(_flight);
                var at = Vector3.Lerp(hip.position, from, t);
                // From the way the hand had it, which may still have been on its way round to the mouth.
                var way = Vector3.Slerp((MouthAt - at).normalized, turn * Vector3.forward, Smooth((_flight - 0.75f) / 0.25f));
                blade.SetPositionAndRotation(at, Flown(hip, way));
                return HeroPresenter.Outside(hip, at, way, whole);
            }
            else
            {
                var pulled = 1f - Mathf.Clamp01(_flight / (Inside + 0.06f));
                var free = Mathf.SmoothStep(0f, 1f, (_flight - Inside) / (1f - Inside));
                var at = Vector3.Lerp(hip.position - hip.forward * ((whole - Mouth) * (1f - pulled * pulled)), from, free);
                var front = transform.rotation * new Vector3(0.42f, 0.37f, 0.83f);
                // The point leaves by the outside of the hip, away from the thigh in front of it, and comes round over the knees.
                var side = transform.rotation * new Vector3(0.93f, -0.3f, -0.2f);
                Vector3 a = Vector3.Slerp(hip.forward, side, free), b = Vector3.Slerp(side, front, free), c = Vector3.Slerp(front, turn * Vector3.forward, free);
                var way = Vector3.Slerp(Vector3.Slerp(a, b, free), Vector3.Slerp(b, c, free), free);
                blade.SetPositionAndRotation(at, Flown(hip, way));
                return HeroPresenter.Outside(hip, at, way, whole);
            }
        }

        /// <summary>
        /// The turn of a flying blade, carried on from the last frame and rolled over by the time it is home. Taken anew from either end,
        /// it would turn over at once where its way points against that end.
        /// </summary>
        private Quaternion Flown(Transform hip, Vector3 way)
        {
            var pose = Along(_hips.rotation * _flown, way);
            var over = Vector3.SignedAngle(pose * Vector3.up, Along(hip.rotation, way) * Vector3.up, way);
            pose = Quaternion.AngleAxis(over * Mathf.Clamp01(Time.deltaTime / (FlyTime * Mathf.Max(_flight, 0.001f))), way) * pose;
            _flown = Quaternion.Inverse(_hips.rotation) * pose;
            return pose;
        }

        /// <summary>This pose of the blade, turned the short way until it points there.</summary>
        private static Quaternion Along(Quaternion pose, Vector3 way) => Quaternion.FromToRotation(pose * Vector3.forward, way) * pose;

        /// <summary>
        /// The first scabbard's place this frame, with its tilt when he kneels, on the other side of the hips; and off them,
        /// its point a little more, for the hand that comes to the hilt and while the blade goes in or out.
        /// </summary>
        private void Hang()
        {
            Place(_presenter.HungScabbard);
            var mine = _scabbard.transform;
            if (_rig.LegL == null || _rig.LegR == null || _rig.KneeR == null) return;
            var aside = Aside;
            _hiltAside.Apply(mine, mine, _rig.LegR.position, _rig.KneeR.position, LegClearance.Radii(_rig), aside, transform.up, _rig.Direct.LowStance, _rig.Direct.HighKnees, Time.deltaTime);
            Offer();
            var swing = Mathf.SmoothStep(0f, 1f, _flight / 0.25f) * Mathf.SmoothStep(0f, 1f, (1f - _flight) / 0.25f);
            if (swing <= 0f) return;
            mine.rotation = Quaternion.AngleAxis(12f * swing, Vector3.Cross(mine.forward, aside)) * mine.rotation;
            mine.position += aside * (0.05f * swing);
        }

        private void Place(Matrix4x4 first)
        {
            var mine = _scabbard.transform;
            mine.localPosition = _mirror.MultiplyPoint3x4(first.GetColumn(3));
            mine.localRotation = Quaternion.LookRotation(_mirror.MultiplyVector(first.GetColumn(2)), _mirror.MultiplyVector(first.GetColumn(1)));
            mine.localScale = first.lossyScale;
        }

        /// <summary>The right arm hangs a little out over the second hilt, as the left one does over the first.</summary>
        private void ClearHilt(bool worn)
        {
            Transform arm = _rig.ArmR, elbow = _rig.ElbowR, wrist = _rig.WristR;
            var combat = _presenter.Combat;
            // While the left hand is about that hilt, the right arm makes room for it, with the first blade in its fist.
            var visit = worn ? _swing : 0f;
            var free = visit > 0f || worn && _flight <= 0f && !_inFist && arm != null && elbow != null && wrist != null && combat != null && !combat.Aiming && !combat.ClipRunning &&
                !(_presenter.Animator != null && _presenter.Animator.ActionPlaying) && (combat.Motor == null || combat.Motor.Current == PlayerMotor.State.Grounded);
            _clear = Mathf.MoveTowards(_clear, free ? 1f : 0f, Time.deltaTime * 5f);
            if (_clear <= 0f || arm == null || elbow == null || wrist == null)
            {
                _spread = _spreadHold = _spreading = 0f;
                return;
            }

            var hip = _scabbard.transform;
            Vector3 top = hip.position - hip.forward * 0.13f, run = hip.forward * 0.98f;
            var hold = _rig.HoldR.HasValue ? wrist.TransformPoint(_rig.HoldR.Value.position) : wrist.position;
            var need = Mathf.Max(Opening(hold, 0.088f * _rig.Body.Hand + 0.05f * visit), Opening(hold + (hold - wrist.position) * 0.75f, 0.080f * _rig.Body.Hand + 0.05f * visit));
            need = Mathf.Max(need, Mathf.Max(Opening(wrist.position, 0.072f * _rig.Body.Arm), Opening(Vector3.Lerp(wrist.position, elbow.position, 0.4f), 0.070f * _rig.Body.Arm)));
            var loose = _rig.Direct != null && _rig.Direct.Limbs != null ? _rig.Direct.Limbs.Loosened : 0f;
            need = Mathf.Min(need, 17f + 9f * visit + 6f * loose);
            // It opens at once and closes slowly: one steady opening through a walk, not a flutter at each swing.
            _spreadHold = need >= _spreadHold ? need : Mathf.Lerp(_spreadHold, need, 1f - Mathf.Exp(-0.6f * Time.deltaTime));
            _spread = Mathf.SmoothDamp(_spread, _spreadHold, ref _spreading, 0.028f, float.PositiveInfinity, Time.deltaTime);
            if (_spread * _clear < 0.05f) return;
            arm.rotation = Quaternion.AngleAxis(_spread * _clear, _rig.transform.forward) * arm.rotation;
            if (_driver == null) _driver = _rig.GetComponent<SkinnedRigDriver>();
            if (_driver == null) return;
            _driver.Apply(arm);
            _driver.Apply(elbow);
            _driver.Apply(wrist);

            float Opening(Vector3 point, float away)
            {
                var near = top + run * Mathf.Clamp01(Vector3.Dot(point - top, run) / run.sqrMagnitude);
                var off = point - near;
                var side = Vector3.Dot(off, _rig.transform.right);
                var rest = Mathf.Max(0f, off.sqrMagnitude - side * side);
                // It begins a little before the hand is level with the sword, as on the other side (HeroPresenter.ClearHilt).
                const float early = 0.05f;
                var level = Mathf.SmoothStep(0f, 1f, (away + early - Mathf.Sqrt(rest)) / early);
                if (level <= 0f) return 0f;
                var missing = (Mathf.Sqrt(Mathf.Max(0f, away * away - rest)) - side) * level;
                var drop = Mathf.Max(0.2f, Vector3.Dot(arm.position - point, _rig.transform.up));
                return Mathf.Max(0f, Mathf.Atan2(missing, drop) * Mathf.Rad2Deg);
            }
        }

        private static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);

        /// <summary>A copy turned left to right, its faces still outward.</summary>
        private static Mesh Mirrored(Mesh source)
        {
            var mesh = Instantiate(source);
            mesh.name = source.name + " (direita)";
            var points = mesh.vertices;
            for (var i = 0; i < points.Length; i++) points[i].x = -points[i].x;
            mesh.vertices = points;
            var normals = mesh.normals;
            for (var i = 0; i < normals.Length; i++) normals[i].x = -normals[i].x;
            mesh.normals = normals;
            var hull = mesh.tangents;
            for (var i = 0; i < hull.Length; i++) hull[i].x = -hull[i].x;
            mesh.tangents = hull;
            var faces = mesh.triangles;
            for (var i = 0; i + 2 < faces.Length; i += 3) (faces[i], faces[i + 1]) = (faces[i + 1], faces[i]);
            mesh.triangles = faces;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
