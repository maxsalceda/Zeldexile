using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>The stick of Sereno. The use key picks it up and tosses it ahead of the view, over open ground of the camp; he goes after it and
    /// brings it back. It never enters the bag: it is his.</summary>
    [DefaultExecutionOrder(1260)]
    internal sealed class DogStick : Interactable
    {
        private enum Hold { Ground, Reached, Hand, Air, Mouth }

        /// <summary>Seconds in the hand before it goes, and how fast it goes over the ground (m/s).</summary>
        private const float InHand = 0.24f, Swift = 8.2f;
        private static readonly float[] Throws = { 11f, 9f, 7.2f, 5.6f }, Aside = { 0f, 14f, -14f, 30f, -30f, 50f, -50f, 78f, -78f, 115f, -115f, 160f, -160f };

        internal bool Flying => _state == Hold.Air;
        internal bool OnGround => _state == Hold.Ground;
        /// <summary>The last place it was thrown to.</summary>
        internal P2 Aim { get; private set; }

        private CampDog _dog;
        private Hold _state;
        private CharacterAnimator _hero;
        private GatherMotion _reach;
        private float _clock, _contact, _air, _spin;
        private Vector3 _from, _to, _axis;
        private Quaternion _turn;
        private bool _bounced;

        private const float Near = 1.7f;

        public override string Prompt => $"Jogar o graveto para {CampDog.Title}";

        internal static DogStick Lay(CampDog dog, RegionWorld world, Transform root, Vector3 at)
        {
            var go = new GameObject("Graveto do Sereno") { layer = 2 };
            go.transform.SetParent(root, false);
            var stick = go.AddComponent<DogStick>();
            stick._dog = dog;
            stick._hero = world.Player.GetComponent<CharacterAnimator>();
            stick.Range = Near;
            var look = new GameObject("Galho") { layer = 2 };
            look.transform.SetParent(go.transform, false);
            look.AddComponent<MeshFilter>().sharedMesh = CampCraft.PropMesh(CampCraft.Prop.DogStick);
            var paint = RegionAssets.Own(go, new Material(Shader.Find("Zeldexile/Camp")) { name = "Graveto" });
            paint.SetFloat("_Hearth", 0f);
            look.AddComponent<MeshRenderer>().sharedMaterial = paint;
            look.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.006f, new[] { look.GetComponent<Renderer>() }) });
            stick.Settle(at, 40f);
            return stick;
        }

        private void Settle(Vector3 at, float yaw)
        {
            _state = Hold.Ground;
            var flat = at;
            flat.y = _dog.World(_dog.Local(at)).y + CampCraft.StickThick * 1.1f;
            transform.SetPositionAndRotation(flat, Quaternion.Euler(0f, yaw, 0f));
        }

        public override void Interact(PlayerCharacter player)
        {
            if (_state != Hold.Ground || _dog.Mind.Asleep || !Target(player.transform, out var aim)) return;
            Aim = aim;
            _reach = _hero != null && _hero.Gathering.Begin(_hero, transform.position + Vector3.up * 0.05f) ? _hero.Gathering : null;
            _contact = _reach != null ? _reach.Contact : 0.05f;
            _clock = 0f;
            _state = Hold.Reached;
        }

        /// <summary>Open ground ahead of the view, that he can get to and nothing stands before.</summary>
        internal bool Target(Transform hero, out P2 aim)
        {
            var view = Camera.main != null ? Camera.main.transform.forward : hero.forward;
            var yaw = Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg;
            var from = _dog.Local(hero.position);
            foreach (var aside in Aside)
            foreach (var far in Throws)
            {
                var a = (yaw + aside) * Mathf.Deg2Rad;
                if (!_dog.Stand(new P2(from.u + Mathf.Sin(a) * far, from.v + Mathf.Cos(a) * far), 0.35f, out aim) || !DogMind.Clear(aim)) continue;
                var gap = P2.Distance(from, aim);
                var walk = _dog.Length(from, aim);
                if (gap < 4.6f || walk < 0f || walk > gap * 1.6f + 1f) continue;
                Vector3 start = hero.position + Vector3.up * 1.25f, end = _dog.World(aim) + Vector3.up * 0.25f, top = (start + end) * 0.5f + Vector3.up * 1.1f;
                if (Physics.Linecast(start, top) || Physics.Linecast(top, end)) continue;
                return true;
            }

            aim = from;
            return false;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f || _dog == null) return;
            _clock += dt;
            var mind = _dog.Mind;
            // Nobody throws it for one who sleeps.
            Range = mind.Asleep || _dog.AtHand ? 0f : Near;
            switch (_state)
            {
                case Hold.Ground:
                    // He took it, or the hour jumped and it is where he left it.
                    if (mind.Carrying) { _state = Hold.Mouth; _clock = 0f; _from = transform.position; _turn = transform.rotation; goto case Hold.Mouth; }
                    if (mind.Stick.HasValue && P2.Distance(mind.Stick.Value, _dog.Local(transform.position)) > 0.3f) Settle(_dog.World(mind.Stick.Value), mind.Yaw + 90f);
                    break;
                case Hold.Reached:
                    if (mind.Carrying) { _state = Hold.Mouth; _clock = 1f; break; }
                    if (_clock < _contact) break;
                    _state = Hold.Hand;
                    _clock = 0f;
                    _from = transform.position;
                    _turn = transform.rotation;
                    break;
                case Hold.Hand:
                    var hand = _reach != null && _reach.Active && _reach.Wrist != null ? _reach.Wrist.position - _reach.Wrist.up * 0.09f : _hero.transform.position + Vector3.up * 1.0f + _hero.transform.forward * 0.35f;
                    transform.SetPositionAndRotation(Vector3.Lerp(_from, hand, Mathf.SmoothStep(0f, 1f, _clock / 0.10f)), Quaternion.Slerp(_turn, _hero.transform.rotation * Quaternion.Euler(0f, 12f, -18f), _clock / 0.12f));
                    if (_clock >= InHand) Toss();
                    break;
                case Hold.Air: Fly(); break;
                case Hold.Mouth:
                    if (!mind.Carrying)
                    {
                        // It falls the last few centimetres and lies as it fell.
                        Settle(mind.Stick.HasValue ? _dog.World(mind.Stick.Value) : transform.position, transform.eulerAngles.y);
                        break;
                    }
                    var bite = _dog.Soul.Bite.position;
                    var across = _dog.Soul.Head.TransformDirection(_across);
                    var held = Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up);
                    var take = Mathf.SmoothStep(0f, 1f, _clock / 0.08f);
                    transform.SetPositionAndRotation(Vector3.Lerp(_from, bite, take), Quaternion.Slerp(_turn, held, take));
                    break;
            }
        }

        private Vector3 _across;

        private void Start() => _across = _dog.Soul.Head.InverseTransformDirection(_dog.transform.right);

        private void Toss()
        {
            _state = Hold.Air;
            _clock = 0f;
            _bounced = false;
            _from = transform.position;
            _to = _dog.World(Aim) + Vector3.up * CampCraft.StickThick;
            _turn = transform.rotation;
            var way = _to - _from;
            way.y = 0f;
            _air = Mathf.Clamp(way.magnitude / Swift, 0.7f, 1.45f);
            _axis = Vector3.Cross(Vector3.up, way.normalized);
            _spin = 620f;
            _dog.Mind.Thrown(Aim);
        }

        private void Fly()
        {
            var t = Mathf.Clamp01(_clock / _air);
            // A parabola from the hand to the ground: gravity is the same for a stick.
            var rise = 0.5f * 9.81f * _air * _air;
            var p = Vector3.Lerp(_from, _to, t) + Vector3.up * (rise * t * (1f - t));
            transform.SetPositionAndRotation(p, Quaternion.AngleAxis(_spin * _clock, _axis) * _turn);
            if (t < 1f) return;
            if (!_bounced)
            {
                // Once more off the ground, a hand high and a step further.
                _bounced = true;
                var way = _to - _from;
                way.y = 0f;
                _from = _to;
                var further = _dog.Slide(_dog.Local(_to), _dog.Local(_to + way.normalized * 0.75f));
                _to = _dog.World(further) + Vector3.up * CampCraft.StickThick;
                _turn = transform.rotation;
                _clock = 0f;
                _air = 0.30f;
                _spin = 380f;
                return;
            }
            Settle(_to, transform.eulerAngles.y);
            _dog.Mind.Landed(_dog.Local(_to));
        }
    }
}
