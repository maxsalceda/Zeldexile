using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The second one-handed weapon on the body: a scabbard on the right hip, the mirror of the one on the left, and the
    /// blade in the left fist while the first is drawn. The clips draw one sword only, so this one crosses from the hip to
    /// the hand along an arc, as the shield does from the back to the arm.
    /// </summary>
    [DefaultExecutionOrder(1160)] // After the presenter has hung the first sword and settled the arms.
    public sealed class SecondBlade : MonoBehaviour
    {
        private const float DrawTime = 0.44f, StowTime = 0.42f;
        /// <summary>Seconds from the first grab until this one leaves its scabbard: the right arm has crossed over by then.</summary>
        private const float After = 0.2f;
        /// <summary>From the middle of the fist on the hilt to the mouth of the scabbard, and the part of the way on which the blade is still in it.</summary>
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
        private float _reach, _clear, _spread, _spreadHold;
        private SkinnedRigDriver _driver;
        private readonly LegClearance _legs = new LegClearance(left: true);

        /// <summary>The blade in the left hand or on the right hip, for captures and tests; null while there is none.</summary>
        internal Transform Blade => _blade != null && _blade.gameObject.activeSelf ? _blade.transform : null;
        internal Transform Scabbard => _scabbard != null && _scabbard.gameObject.activeSelf ? _scabbard.transform : null;
        /// <summary>0 on the hip, 1 in the fist.</summary>
        internal float Reach => _reach;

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
            _legs.Undo();
            var weapon = Weapon;
            if (_scabbard.gameObject.activeSelf != (weapon != null))
            {
                _scabbard.gameObject.SetActive(weapon != null);
                _reach = 0f;
            }

            if (_blade.gameObject.activeSelf != (weapon != null)) _blade.gameObject.SetActive(weapon != null);
            if (weapon == null)
            {
                if (_presenter.Animator != null) _presenter.Animator.TwoBlades = false;
                return;
            }

            if (weapon.Definition != _shown)
            {
                _shown = weapon.Definition;
                (_blade.sharedMesh, _scabbard.sharedMesh) = TravelGear.For(_shown);
            }

            // It is the last to come and the first to go back: the arms never cross with a blade between them, and the left
            // hand is free for what the clips have it do about the other sword.
            var combat = _presenter.Combat;
            var clip = combat != null && combat.ClipRunning ? combat.CurrentClip : PlayerCombat.ClipAction.None;
            var drawn = _presenter.Animator != null && _presenter.Animator.Armed && clip != PlayerCombat.ClipAction.Sheathe &&
                !(clip == PlayerCombat.ClipAction.Draw && Time.time - combat.ClipStart < _presenter.DrawGrab + After);
            _reach = Mathf.MoveTowards(_reach, drawn ? 1f : 0f, Time.deltaTime / (drawn ? DrawTime : StowTime));
            // The arm that would carry the shield holds the blade: bent, its fist closed whatever the clips recorded.
            _rig.Direct.ShieldGrip = _reach;
            if (_presenter.Animator != null) _presenter.Animator.ShieldInHand = _presenter.Animator.TwoBlades = drawn;
        }

        private void LateUpdate()
        {
            if (!_scabbard.gameObject.activeSelf) return;
            Hang();
            _sling.Follow(_rig.LegR, _rig.KneeR, Aside, _presenter.Fuller);
            ClearHilt();
            var hold = _rig.HoldL.Value;
            var wrist = _rig.WristL;
            var combat = _presenter.Combat;
            var held = _reach >= 1f && (combat == null || combat.CurrentClip != PlayerCombat.ClipAction.Draw && combat.CurrentClip != PlayerCombat.ClipAction.Sheathe);
            var hilt = wrist.TransformPoint(hold.position);
            var length = _blade.sharedMesh.bounds.max.z * _scabbard.transform.lossyScale.z;
            if (_legs.Apply(_rig, hilt, hilt + wrist.rotation * (hold.rotation * Vector3.up) * length, held, null, Time.deltaTime))
            {
                if (_driver == null) _driver = _rig.GetComponent<SkinnedRigDriver>();
                if (_driver != null) _driver.Apply(wrist);
            }

            var place = wrist.TransformPoint(hold.position);
            var turn = wrist.rotation * Quaternion.LookRotation(hold.rotation * Vector3.up, hold.rotation * Vector3.right);
            var hip = _scabbard.transform;
            // In the hand it belongs to the wrist: whatever still moves the arm this frame carries it along.
            var parent = _reach > 0f ? wrist : hip;
            var blade = _blade.transform;
            if (blade.parent != parent) blade.SetParent(parent, true);
            blade.localScale = Divide(hip.lossyScale, parent.lossyScale);
            var bare = Mouth;
            if (_reach <= 0f) blade.SetPositionAndRotation(hip.position, hip.rotation);
            else if (_reach >= 1f) blade.SetPositionAndRotation(place, turn);
            else
            {
                // Out along its own length first, the whole of it, then over to the fist, round his front.
                var whole = _blade.sharedMesh.bounds.max.z;
                var pulled = 1f - Mathf.Clamp01(_reach / (Inside + 0.06f));
                var free = Mathf.SmoothStep(0f, 1f, (_reach - Inside) / (1f - Inside));
                var at = Vector3.Lerp(hip.position - hip.forward * ((whole - Mouth) * (1f - pulled * pulled)), place, free);
                var front = transform.rotation * new Vector3(0.42f, 0.37f, 0.83f);
                // The point leaves by the outside of the hip, away from the thigh in front of it, and comes round over the knees.
                var side = transform.rotation * new Vector3(0.93f, -0.3f, -0.2f);
                Vector3 a = Vector3.Slerp(hip.forward, side, free), b = Vector3.Slerp(side, front, free), c = Vector3.Slerp(front, turn * Vector3.forward, free);
                var way = Vector3.Slerp(Vector3.Slerp(a, b, free), Vector3.Slerp(b, c, free), free);
                blade.SetPositionAndRotation(at, Quaternion.Slerp(Along(hip.rotation, way), Along(turn, way), free));
                bare = HeroPresenter.Outside(hip, at, way, whole);
            }

            // Sticks rest in open loops; a blade shows only what is out of the scabbard.
            var shown = _shown.IsWood || _reach >= 1f ? 2f : bare;
            _mask.SetFloat(Revealed, shown);
            _surface.SetPropertyBlock(_mask);
        }

        /// <summary>This pose of the blade, turned the short way until it points there.</summary>
        private static Quaternion Along(Quaternion pose, Vector3 way) => Quaternion.FromToRotation(pose * Vector3.forward, way) * pose;

        /// <summary>
        /// The first scabbard's place this frame, with its tilt when he kneels, on the other side of the hips; and off them,
        /// its point a little more, while the blade goes in or out.
        /// </summary>
        private void Hang()
        {
            Place(_presenter.HungScabbard);
            var mine = _scabbard.transform;
            var swing = Mathf.SmoothStep(0f, 1f, _reach / 0.25f) * Mathf.SmoothStep(0f, 1f, (1f - _reach) / 0.25f);
            if (_rig.LegL == null || _rig.LegR == null || _rig.KneeR == null) return;
            var aside = Vector3.ProjectOnPlane(_rig.LegR.position - _rig.LegL.position, transform.up).normalized;
            _hiltAside.Apply(mine, mine, _rig.LegR.position, _rig.KneeR.position, LegClearance.Radii(_rig), aside, transform.up, _rig.Direct.LowStance, Time.deltaTime);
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
        private void ClearHilt()
        {
            Transform arm = _rig.ArmR, elbow = _rig.ElbowR, wrist = _rig.WristR;
            var combat = _presenter.Combat;
            var free = _reach <= 0f && arm != null && elbow != null && wrist != null && combat != null && !combat.Aiming && !combat.ClipRunning &&
                !(_presenter.Animator != null && _presenter.Animator.ActionPlaying) && (combat.Motor == null || combat.Motor.Current == PlayerMotor.State.Grounded);
            _clear = Mathf.MoveTowards(_clear, free ? 1f : 0f, Time.deltaTime * 5f);
            if (_clear <= 0f || arm == null || elbow == null || wrist == null)
            {
                _spread = _spreadHold = 0f;
                return;
            }

            var hip = _scabbard.transform;
            Vector3 top = hip.position - hip.forward * 0.13f, run = hip.forward * 0.98f;
            var hold = _rig.HoldR.HasValue ? wrist.TransformPoint(_rig.HoldR.Value.position) : wrist.position;
            var need = Mathf.Max(Opening(hold, 0.088f * _rig.Body.Hand), Opening(hold + (hold - wrist.position) * 0.75f, 0.080f * _rig.Body.Hand));
            need = Mathf.Max(need, Mathf.Max(Opening(wrist.position, 0.072f * _rig.Body.Arm), Opening(Vector3.Lerp(wrist.position, elbow.position, 0.4f), 0.070f * _rig.Body.Arm)));
            need = Mathf.Min(need, 17f);
            // It opens at once and closes slowly: one steady opening through a walk, not a flutter at each swing.
            _spreadHold = need >= _spreadHold ? need : Mathf.Lerp(_spreadHold, need, 1f - Mathf.Exp(-1.1f * Time.deltaTime));
            _spread = Mathf.Lerp(_spread, _spreadHold, 1f - Mathf.Exp(-24f * Time.deltaTime));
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
                var rest = off.sqrMagnitude - side * side;
                if (rest >= away * away) return 0f;
                var missing = Mathf.Sqrt(away * away - rest) - side;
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
