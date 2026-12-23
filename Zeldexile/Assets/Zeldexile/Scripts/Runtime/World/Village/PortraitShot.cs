using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// While somebody of the valley talks, the camera comes close to the face, or nobody would see it change. It works over
    /// the camera of the game, after it: from what that one decided, the lens slides around the person into a portrait to
    /// the left of the panel, and slides back when the talk ends. The side and the angle are chosen once, where nothing (a
    /// post, a neighbour, the hero) stands between the lens and the face; with no such place, the usual shot stays.
    /// </summary>
    [DefaultExecutionOrder(50)] // After the villagers moved their heads.
    internal sealed class PortraitShot : MonoBehaviour
    {
        private const float Fov = 29f, Far = 1.50f, Near = 1.08f, Lens = 0.16f, Arrive = 1.05f, Depart = 0.75f;
        /// <summary>Where the face stands on the screen, from the left and from the bottom.</summary>
        private const float Across = 0.365f, Above = 0.56f;
        private static readonly float[] Angles = { 26f, 34f, 18f, 44f, 56f, 70f }, Reaches = { Far, 1.27f, Near }, Lifts = { 0.02f, 0.30f, 0.62f };
        private static PortraitShot _shown;

        /// <summary>0 the usual camera .. 1 the portrait.</summary>
        internal float Weight => Mathf.SmoothStep(0f, 1f, _way);
        internal VillagerActor Who => _who;
        /// <summary>There is a place for the lens.</summary>
        internal bool Framed => _framed;
        /// <summary>Degrees between the lens and the way the person looks.</summary>
        internal float Angle { get; private set; }

        private ThirdPersonCamera _rig;
        private Camera _view;
        private VillagerActor _who;
        private bool _framed, _touched;
        private float _way, _fov, _open;
        /// <summary>The place of the lens around the face, the one it is going to and how fast it goes.</summary>
        private float _turn, _reach, _lift, _toTurn, _toReach, _toLift, _turning, _reaching, _lifting, _again, _over;
        private Vector3 _face, _drift, _chosenAt, _chosenFor, _eye;

        internal static PortraitShot On(ThirdPersonCamera rig)
        {
            if (rig == null) return null;
            if (rig.TryGetComponent<PortraitShot>(out var shot)) return shot;
            shot = rig.gameObject.AddComponent<PortraitShot>();
            shot._rig = rig;
            shot._view = rig.GetComponent<Camera>();
            return shot;
        }

        /// <summary>The lens, and how much of the portrait is there, for the one it looks at.</summary>
        internal static bool Sees(VillagerActor who, out Vector3 lens, out float weight)
        {
            var on = _shown != null && _shown._who == who && _shown._way > 0f;
            lens = on ? _shown._eye : Vector3.zero;
            weight = on ? _shown.Weight : 0f;
            return on;
        }

        private void OnEnable() => _shown = this;

        private void Update()
        {
            // The usual camera eases its own opening from the last one it set.
            if (_touched && _view != null) _view.fieldOfView = _fov;
            _touched = false;
        }

        private void LateUpdate()
        {
            if (_view == null) return;
            // Free flight and captures hold the camera themselves.
            if (!_rig.isActiveAndEnabled) { _way = 0f; _who = null; return; }
            var talk = VillageLife.Current != null ? VillageLife.Current.Talk : null;
            var who = talk != null ? talk.Who : null;
            var dt = PlayerInputReader.PresentationDelta;
            if (who != null && who != _who)
            {
                _who = who;
                _face = FaceOf(who);
                _drift = Vector3.zero;
                _open = float.MaxValue;
                _over = 0f;
                _eye = transform.position;
                Choose();
            }
            // Somebody getting up, or walking: another place may be better, or the first one appear.
            else if (who != null && ((_who.transform.position - _chosenAt).sqrMagnitude > 0.36f || (FaceOf(_who) - _chosenFor).sqrMagnitude > 0.03f || !_framed && Time.time > _again)) Choose();
            _way = Mathf.MoveTowards(_way, who != null && _framed ? 1f : 0f, dt / (who != null ? Arrive : Depart));
            if (who == null && _way <= 0f) _who = null;
            if (_who == null || _way <= 0f) return;

            // Somebody still getting up, or sitting down again, takes the lens along.
            _face = Vector3.SmoothDamp(_face, FaceOf(_who), ref _drift, 0.28f, 6f, Mathf.Max(dt, 1e-4f));
            if (dt > 0f)
            {
                _turn = Mathf.SmoothDampAngle(_turn, _toTurn, ref _turning, 0.30f, 200f, dt);
                _reach = Mathf.SmoothDamp(_reach, _toReach, ref _reaching, 0.30f, 6f, dt);
                _lift = Mathf.SmoothDamp(_lift, _toLift, ref _lifting, 0.30f, 6f, dt);
            }

            var w = Weight;
            Vector3 eye = transform.position, from = eye - _face;
            var flat = new Vector2(from.x, from.z);
            // Around the person, turning before coming near: a straight line would cross the hero.
            var turn = Mathf.LerpAngle(Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg, _turn, 1f - (1f - w) * (1f - w));
            var reach = Mathf.Lerp(flat.magnitude, _reach, w);
            var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward * reach + Vector3.up * Mathf.Lerp(from.y, _lift, w);
            // Over the counter somebody leans on, not along its boards.
            _over = Mathf.MoveTowards(_over, _who.At.Seat > 0f && Hidden(_face + way + Vector3.up * _over, _face) ? 0.6f : 0f, dt * (w < 0.98f ? 2.4f : 0.8f));
            way += Vector3.up * _over;
            var length = way.magnitude;
            // A trunk or a post on the way: passes before it, coming in at once and going back out slowly.
            var free = Mathf.Max(Room(_face, way / length, length), Near * 0.8f);
            _open = _open > 99f ? length : Mathf.MoveTowards(_open, free, dt * (free < _open ? 14f : 2.5f));
            way *= Mathf.Lerp(1f, Mathf.Min(1f, _open / length), Mathf.SmoothStep(0f, 1f, w * 3f));

            // Where the usual shot has the face; from there it travels to its place without ever leaving the picture.
            _fov = _view.fieldOfView;
            _touched = true;
            var seen = Quaternion.Inverse(transform.rotation) * (_face - eye);
            var open = Mathf.Tan(_fov * 0.5f * Mathf.Deg2Rad) * Mathf.Max(seen.z, 0.05f);
            var u = Mathf.Lerp(Mathf.Clamp(seen.x / (open * _view.aspect), -0.7f, 0.5f), Across * 2f - 1f, w);
            var v = Mathf.Lerp(Mathf.Clamp(seen.y / open, -0.6f, 0.6f), Above * 2f - 1f, w);
            // Closer, the opening grows: the face keeps its size.
            var fov = Mathf.Lerp(_fov, 2f * Mathf.Atan(Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * Far / _reach) * Mathf.Rad2Deg, w);
            var high = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var wide = high * _view.aspect;
            var look = Quaternion.LookRotation(-way, Vector3.up);
            var aside = Quaternion.Euler(Mathf.Atan(v * high) * Mathf.Rad2Deg, Mathf.Atan(-u * wide) * Mathf.Rad2Deg, 0f);
            _eye = _face + way;
            transform.SetPositionAndRotation(_eye, Quaternion.Slerp(transform.rotation, look * aside, Mathf.SmoothStep(0f, 1f, w * 5f)));
            _view.fieldOfView = fov;
        }

        /// <summary>The middle of the face; the head bone is at the neck.</summary>
        private static Vector3 FaceOf(VillagerActor who) => who.Head.position + who.transform.up * 0.085f;

        private void Settle()
        {
            _turn = _toTurn;
            _reach = _toReach;
            _lift = _toLift;
            _turning = _reaching = _lifting = 0f;
        }

        private void Choose()
        {
            _again = Time.time + 0.25f;
            _chosenAt = _who.transform.position;
            var hero = _who.Hero.position;
            var to = Vector3.ProjectOnPlane(hero - _chosenAt, Vector3.up);
            var axis = to.sqrMagnitude > 0.01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : _who.transform.eulerAngles.y;
            // Who stands turns to the hero; who sits only turns the head.
            if (_who.At.Seat > 0f && _who.Step == VillagerActor.Phase.Settled)
                axis = _who.At.Yaw + Mathf.Clamp(Mathf.DeltaAngle(_who.At.Yaw, axis), -50f, 50f);
            var seated = _who.At.Seat > 0f;
            var face = _chosenFor = FaceOf(_who);
            var best = float.MaxValue;
            // The side where the camera already is: the way to the other one goes through the hero.
            var lens = transform.position - face;
            var here = Mathf.DeltaAngle(axis, Mathf.Atan2(lens.x, lens.z) * Mathf.Rad2Deg);
            _framed = false;
            foreach (var angle in Angles)
                for (var side = -1; side <= 1; side += 2)
                {
                    var turn = axis + side * angle;
                    foreach (var lift in Lifts)
                    {
                        // From above it sees over whatever stands on a table, and meets the eyes of who looks up from a chair.
                        var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward + Vector3.up * (lift / Far);
                        var room = Room(face, way.normalized, (Far + 0.12f) * way.magnitude) / way.magnitude - 0.12f;
                        foreach (var reach in Reaches)
                        {
                            if (room < reach || Hidden(face + way * reach, face)) continue;
                            var crowd = Crowd(face + way * reach, face, hero);
                            if (crowd < 0f) continue;
                            // Nearly in front, from as far as wanted, and with the person looking towards the panel.
                            var cost = Mathf.Abs(angle - 26f) + (Far - reach) * 30f + (side > 0 ? 5f : 0f) + (side * here < -4f ? 11f : 0f) + (lift > 0.1f != seated ? 9f : 0f) + (lift > 0.5f ? 14f : 0f) + crowd;
                            if (cost >= best) continue;
                            best = cost;
                            _framed = true;
                            _toTurn = turn;
                            _toReach = reach;
                            _toLift = lift * reach / Far;
                            Angle = side * angle;
                        }
                    }
                }
            if (_framed && _way <= 0f) Settle();
        }

        /// <summary>How much a neighbour or the hero spoils the picture; below zero, somebody or a vase hides the face.</summary>
        private float Crowd(Vector3 eye, Vector3 face, Vector3 hero)
        {
            var sight = face - eye;
            var far = sight.magnitude;
            sight /= far;
            if (_who.At.House != null)
                foreach (var vase in _who.At.House.Bouquets)
                {
                    var ahead = Vector3.Dot(vase - eye, sight);
                    if (ahead > -0.1f && ahead < far && (eye + sight * ahead - vase).magnitude < 0.19f + 0.15f * ahead / far) return -1f;
                }

            var forward = Vector3.ProjectOnPlane(sight, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var length = Vector3.Dot(face - eye, forward);
            float Stands(Vector3 who)
            {
                var rel = Vector3.ProjectOnPlane(who - eye, Vector3.up);
                float ahead = Vector3.Dot(rel, forward), aside = Vector3.Dot(rel, right), off = Mathf.Abs(aside);
                if (ahead < -0.32f || ahead > length + 0.1f) return 0f;
                if (off < 0.32f + 0.14f * Mathf.Clamp01(ahead / length) || ahead < 0.35f && off < 0.46f) return -1f;
                // To the right there is the panel, which covers a shoulder.
                return off < 0.40f + Mathf.Max(0f, ahead) * 0.45f ? aside > 0f ? 9f : 24f : 0f;
            }
            var crowd = Stands(hero);
            if (crowd < 0f) return -1f;
            foreach (var other in VillageLife.Current.People)
            {
                if (other == _who || !other.Shown || Mathf.Abs(other.transform.position.y - _who.transform.position.y) > 1.2f) continue;
                var more = Stands(other.transform.position);
                if (more < 0f) return -1f;
                crowd += more;
            }
            return crowd;
        }

        /// <summary>From the lens: what the face itself touches, such as the counter it leans on, is not seen from the face.</summary>
        private static bool Hidden(Vector3 eye, Vector3 face)
        {
            var sight = face - eye;
            var length = sight.magnitude;
            return Physics.SphereCast(eye, 0.05f, sight / length, out _, length - 0.12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private static float Room(Vector3 from, Vector3 way, float length) =>
            Physics.SphereCast(from, Lens, way, out var hit, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : length;
    }
}
