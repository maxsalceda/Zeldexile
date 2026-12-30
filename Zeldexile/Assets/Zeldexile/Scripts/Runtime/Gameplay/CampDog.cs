using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;
using Zeldexile.World.Village;
using Doing = Zeldexile.Domain.DogMind.Doing;

namespace Zeldexile.Gameplay
{
    /// <summary>Sereno, the Fila Brasileiro of the camp and everybody's friend. What he does is of <see cref="DogMind"/>; here he gets a body, a voice,
    /// ground to walk on and a hand on his head. He fights nobody and nothing hurts him. Model of Tools/Cachorro.</summary>
    [DefaultExecutionOrder(60)]
    internal sealed class CampDog : Interactable, IDogGround
    {
        internal const string Title = "Sereno";
        internal static CampDog Current { get; private set; }

        // One for each DogMind.Doing.
        internal static readonly string[] Files =
        {
            "parado", "andar", "trotar", "correr", "girar", "sentar", "sentado", "levantar_s", "deitar", "deitado", "levantar_d", "dormir", "acordar", "brincar",
            "pular", "rolar", "latir", "cocar", "sacudir", "farejar", "pegar", "largar", "carinho", "pata"
        };
        /// <summary>Seconds of cachorro_acordar at which he yawns.</summary>
        private const float YawnAt = 1.75f;

        internal DogMind Mind { get; private set; }
        internal TameAnimal Body { get; private set; }
        internal DogBody Soul { get; private set; }
        internal DogStick Stick { get; private set; }
        internal Transform Roof { get; private set; }
        /// <summary>For the captures: what he does, whatever the hour (-1: as he likes).</summary>
        internal int Held = -1;
        /// <summary>How far before the hero a palm gets (m): the wrist goes to 0.85 in GatherMotion.</summary>
        private const float Arm = 0.90f;
        /// <summary>Where a hand touches him now.</summary>
        internal Vector3 Touch { get; private set; }
        /// <summary>He lies, and the hero is where a hand gets to him: the use key is for the caress, not for the stick beside his bed.</summary>
        internal bool AtHand { get; private set; }
        /// <summary>The hand of the hero is on him.</summary>
        internal bool Stroked => _hand != null && _hand.Active;

        private RegionWorld _world;
        private VillageLife _life;
        private PlayerInputReader _input;
        private CharacterAnimator _hero;
        private Vector3 _middle;
        private CapsuleCollider _solid;
        private DogVoice _voice;
        private GatherMotion _hand;
        private Doing _was = (Doing)(-1);
        private float _since, _caress, _sniff, _whine = 20f;
        private bool _settled;
        private readonly List<P2> _others = new List<P2>();
        private readonly List<P2> _corners = new List<P2>();
        private NavMeshPath _path;

        public override string Prompt => Mind.Carrying ? "Elogiar " + Title : "Fazer carinho em " + Title;

        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Village == null || world.Player == null) return;
            var go = new GameObject(Title) { layer = 2 };
            go.transform.SetParent(root, false);
            var middle = world.WorldAt(Encampment.U, Encampment.V);
            go.transform.SetPositionAndRotation(world.WorldAt(Encampment.U + Encampment.Den.East, Encampment.V + Encampment.Den.North), Quaternion.Euler(0f, Encampment.Den.Yaw, 0f));
            var body = TameAnimal.Stand("cachorro", Files, go);
            if (body == null) { Destroy(go); return; }
            var soul = go.AddComponent<DogBody>();
            if (!soul.Setup(body.Model)) { Debug.LogError("Sereno: faltam ossos (Tools/Cachorro/refaz.sh)."); Destroy(go); return; }

            var dog = go.AddComponent<CampDog>();
            dog._world = world;
            dog._life = world.Village;
            dog._middle = middle;
            dog._input = world.Player.GetComponent<PlayerInputReader>();
            dog._hero = world.Player.GetComponent<CharacterAnimator>();
            dog._path = new NavMeshPath();
            dog.Body = body;
            dog.Soul = soul;
            dog.Range = 1.9f;
            body.Eased = true;
            var lengths = new float[Files.Length];
            for (var i = 0; i < lengths.Length; i++) lengths[i] = body.Length(i);
            var (east, north) = Encampment.Den.Out(Encampment.DenStick.right, Encampment.DenStick.front);
            dog.Mind = new DogMind(lengths, dog, new P2(east, north), 1931);
            dog._voice = new DogVoice(go);

            // Nobody walks through him, and no camera or arrow minds him: the layer of what rays ignore.
            dog._solid = go.AddComponent<CapsuleCollider>();
            dog._solid.direction = 2;
            dog._solid.radius = 0.19f;
            dog._solid.height = 1.10f;
            dog._solid.center = new Vector3(0f, 0.52f, -0.06f);
            go.AddComponent<NoHolds>();
            go.AddComponent<Rigidbody>().isKinematic = true;
            var block = go.AddComponent<NavMeshObstacle>();
            block.shape = NavMeshObstacleShape.Capsule;
            block.radius = 0.42f;
            block.height = 1.1f;
            block.center = Vector3.up * 0.55f;
            block.carving = false;

            // The cloth of his awning: nobody puts the head through it or stands on it. He is lower than it.
            var roof = CampCraft.DogRoof;
            var cloth = new GameObject("Toldo do Sereno");
            cloth.transform.SetParent(root, false);
            cloth.transform.SetPositionAndRotation(go.transform.position + Vector3.up * ((roof.low + roof.high) * 0.5f - 0.03f),
                Quaternion.Euler(0f, Encampment.Den.Yaw, 0f) * Quaternion.Euler(-Mathf.Atan2(roof.high - roof.low, roof.depth * 2f) * Mathf.Rad2Deg, 0f, 0f));
            cloth.AddComponent<BoxCollider>().size = new Vector3(roof.side * 2f, 0.10f, roof.depth * 2f);
            Slippery.Mark(cloth, 1.2f);
            dog.Roof = cloth.transform;

            dog.Stick = DogStick.Lay(dog, world, root, world.WorldAt(Encampment.U + east, Encampment.V + north));
            Current = dog;
            Debug.Log("Exzel: Sereno está no Pouso da Lua Mansa.");
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public override void Interact(PlayerCharacter player)
        {
            Mind.Pet(Local(player.transform.position));
            _caress = 7f;
        }

        // ------------------------------------------------------------------------------------------------ ground

        internal P2 Local(Vector3 p) => new P2(p.x - _middle.x, p.z - _middle.z);
        internal Vector3 World(P2 p) => _world.WorldAt(Encampment.U + p.u, Encampment.V + p.v);
        private NavMeshQueryFilter Filter => _life.Paths.Filter;

        /// <summary>The nearest open ground to a point: never a roof, a bed or a table.</summary>
        internal bool Stand(P2 p, float reach, out P2 at)
        {
            at = p;
            var ground = World(p);
            if (!NavMesh.SamplePosition(ground, out var hit, reach, Filter)) return false;
            at = Local(hit.position);
            return Mathf.Abs(hit.position.y - World(at).y) < 0.16f;
        }

        public IReadOnlyList<P2> Way(P2 from, P2 to)
        {
            _corners.Clear();
            if (!Stand(from, 0.9f, out var a) || !Stand(to, 0.9f, out var b)) return _corners;
            if (!NavMesh.CalculatePath(World(a), World(b), Filter, _path) || _path.status == NavMeshPathStatus.PathInvalid) return _corners;
            var corners = _path.corners;
            for (var i = 1; i < corners.Length; i++) _corners.Add(Local(corners[i]));
            if (corners.Length == 1) _corners.Add(b);
            return _corners;
        }

        /// <summary>Metres on foot, or -1 when there is no whole way.</summary>
        internal float Length(P2 from, P2 to)
        {
            if (Way(from, to).Count == 0 || _path.status != NavMeshPathStatus.PathComplete) return -1f;
            var sum = P2.Distance(from, _corners[0]);
            for (var i = 1; i < _corners.Count; i++) sum += P2.Distance(_corners[i - 1], _corners[i]);
            return sum;
        }

        public P2 Slide(P2 from, P2 to)
        {
            if (!NavMesh.SamplePosition(World(from), out var start, 0.25f, Filter)) return to;
            var goal = World(to);
            if (!NavMesh.Raycast(start.position, goal, out var hit, Filter)) return to;
            // What is left of the step goes along the edge, and a finger away from it: whoever cuts a corner brushes it and goes on.
            var edge = hit.normal;
            edge.y = 0f;
            var rest = goal - hit.position;
            rest.y = 0f;
            if (edge.sqrMagnitude < 0.01f) return Local(hit.position);
            edge.Normalize();
            rest -= edge * Mathf.Min(0f, Vector3.Dot(rest, edge));
            var along = hit.position + rest + edge * 0.004f;
            return NavMesh.Raycast(hit.position + edge * 0.004f, along, out var second, Filter) ? Local(second.position) : Local(along);
        }

        // ------------------------------------------------------------------------------------------------ his day

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f) return;
            var sky = AtmosphereController.Current;
            var hour = sky != null ? sky.Clock.Hour : 10f;
            var hero = _world.Player.transform;
            var eye = Camera.main != null ? Camera.main.transform : null;
            var ready = _life.Paths != null && _life.Paths.ReadyAt(_middle);
            if (Held >= 0) Mind.Force((Doing)Held, dt);
            else if (ready || !_settled)
            {
                var near = Mathf.Abs(hero.position.y - _middle.y) < 6f && (hero.position - transform.position).sqrMagnitude < DogMind.TooFar * DogMind.TooFar;
                _others.Clear();
                foreach (var person in _life.People)
                    if (person != null && person.isActiveAndEnabled && (person.transform.position - transform.position).sqrMagnitude < 16f) _others.Add(Local(person.transform.position));
                Mind.HeroWish = Wish();
                // Until there are paths he is where the hour finds him.
                Mind.Step(ready ? dt : 0.0001f, hour, ready && near ? Local(hero.position) : (P2?)null, _others, sky != null && sky.IsRaining);
                _settled = true;
            }
            Show(dt, eye, hero);
            Speak(dt, hero);
            Caress(dt, hero);
        }

        private P2 Wish()
        {
            if (_input == null || _input.Move.sqrMagnitude < 0.04f || _world.Motor == null || _world.Motor.CameraRig == null) return default;
            var way = Quaternion.Euler(0f, _world.Motor.CameraRig.Yaw, 0f) * new Vector3(_input.Move.x, 0f, _input.Move.y) * 2f;
            return new P2(way.x, way.z);
        }

        private void Show(float dt, Transform eye, Transform hero)
        {
            var now = Mind.Now;
            float u = Encampment.U + Mind.At.u, v = Encampment.V + Mind.At.v;
            var low = now == Doing.Lie || now == Doing.Sleep || now == Doing.LieDown || now == Doing.Roll;
            var up = Vector3.Slerp(Vector3.up, _world.GroundNormal(u, v, 0.8f), 0.8f);
            transform.SetPositionAndRotation(_world.WorldAt(u, v, Blanket()), Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, Mind.Yaw, 0f));
            _solid.center = new Vector3(0f, Mathf.MoveTowards(_solid.center.y, low ? 0.22f : 0.52f, dt * 0.4f), -0.06f);

            if (now != _was)
            {
                // Every clip begins in the pose in which the one before is left; the gaits and the sleep take their time.
                Body.Fade = now == Doing.Sleep ? 2.4f : now == Doing.Lie && _was == Doing.Sleep ? 1.6f
                    : now == Doing.Sniff || _was == Doing.Sniff ? 0.55f : now == Doing.Caress || _was == Doing.Caress ? 0.45f : now == Doing.Leap || _was == Doing.Leap ? 0.22f : 0.26f;
                _was = now;
                _since = 0f;
            }
            _since += dt;
            Body.Rest();
            Body.Want((int)now, 1f);
            foreach (var gait in new[] { Doing.Walk, Doing.Trot, Doing.Run }) Body.At((int)gait, Mind.Stride * Body.Length((int)gait));
            if (!Mind.Moves) Body.At((int)now, Mind.Time);
            if (Mind.Jumped) Body.Snap();

            var flying = Stick != null && Stick.Flying;
            var gaze = Mind.Watches || flying && !Mind.Moves;
            Body.Attend(gaze, gaze ? Mathf.Clamp(Body.Bearing(flying ? Stick.transform.position : hero.position), -72f, 72f) : 0f, gaze && !flying, Body.Bearing(hero.position));
            Body.Show(dt, eye);

            Soul.Awake = Body.Awake;
            Soul.Joy = Mind.Joy;
            Soul.Pant = Mind.Asleep ? 0f : Mind.Pant;
            Soul.Up = now == Doing.Stand || Mind.Moves || now == Doing.Bow || now == Doing.Leap || now == Doing.Bark;
            Soul.Quiet = now == Doing.Wake || now == Doing.Shake || now == Doing.Roll || now == Doing.Bark || now == Doing.Grab || now == Doing.Release || now == Doing.Caress && Mind.Joy < 0.1f;
            Soul.Grip = !Mind.Carrying || now == Doing.Grab || now == Doing.Release ? 0f : now == Doing.Trot ? 3f : now == Doing.Run ? 0.01f : 9f;
            Soul.Shut = Stroked && now == Doing.Lie;
            Soul.Face = Mind.Watches && _hero != null && _hero.Rig != null && (hero.position - transform.position).sqrMagnitude < 12f ? _hero.Rig.Head : null;
        }

        // His blanket is two fingers thick, and he lies on it.
        private float Blanket()
        {
            var yaw = Encampment.Den.Yaw * Mathf.Deg2Rad;
            float east = Mind.At.u - Encampment.Den.East, north = Mind.At.v - Encampment.Den.North, c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            var beyond = Mathf.Max(Mathf.Abs(east * c - north * s) * 1.15f, Mathf.Abs(east * s + north * c));
            return 0.026f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.25f, 0.75f, beyond));
        }

        private bool Passed(float second) => _since >= second && _since - Time.deltaTime < second;

        private void Speak(float dt, Transform hero)
        {
            if ((hero.position - transform.position).sqrMagnitude > 1600f) return;
            switch (Mind.Now)
            {
                case Doing.Bark: foreach (var at in DogMind.Barks) if (Passed(at)) _voice.Say(DogVoice.Line.Bark); break;
                case Doing.Wake: if (Passed(YawnAt)) _voice.Say(DogVoice.Line.Yawn); break;
                case Doing.Shake: if (Passed(0.3f)) _voice.Say(DogVoice.Line.Flap); break;
                case Doing.Leap: if (Passed(0.15f)) _voice.Say(DogVoice.Line.Whine); break;
                case Doing.Sniff:
                    if ((_sniff -= dt) > 0f) break;
                    _sniff = Random.Range(0.9f, 2.2f);
                    _voice.Say(DogVoice.Line.Sniff);
                    break;
            }
            // He asks for the stick to be thrown, once or twice.
            if (Mind.Expects && (_whine -= dt) <= 0f) { _whine = Random.Range(6f, 11f); _voice.Say(DogVoice.Line.Whine); }
            if (Soul.Breathed && Mind.Now != Doing.Run) _voice.Say(DogVoice.Line.Breath, Mind.Pant);
        }

        // The hand of whoever asked for it goes to his head when he is ready for it, and along with him.
        private void Caress(float dt, Transform hero)
        {
            var low = Mind.Now == Doing.Lie || Mind.Now == Doing.Sleep;
            Touch = Place(hero.position);
            var gap = Touch - hero.position;
            gap.y = 0f;
            // Who lies does not come: the key is there only for an arm that gets to him.
            AtHand = low && gap.magnitude <= Arm;
            Range = low && !AtHand ? 0f : 1.9f;
            var on = Touch + transform.forward * (0.045f * Mathf.Sin(Time.time * 4.6f));
            if (Stroked)
            {
                _hand.Follow(on);
                if (Mind.Now != Doing.Caress && Mind.Now != Doing.Lie && Mind.Now != Doing.Sleep || (hero.position - Soul.Head.position).sqrMagnitude > 3.2f) _hand.LetGo();
                return;
            }
            _hand = null;
            if ((_caress -= dt) <= 0f || _hero == null) return;
            if (Mind.Now != Doing.Caress && Mind.Now != Doing.Lie && Mind.Now != Doing.Sleep || Mind.Now == Doing.Caress && Mind.Time < 0.15f) return;
            if (gap.magnitude > (low ? Arm + 0.05f : 1.15f)) return;
            if (!_hero.Gathering.Stroke(_hero, on, 3.2f)) return;
            _hand = _hero.Gathering;
            _caress = 0f;
            PalmOnFur.Lay(_hero, _hand, Body.Model, () => Place(hero.position));
        }

        private Vector3 Place(Vector3 from) => Mind.Now == Doing.Lie || Mind.Now == Doing.Sleep ? Nearest(from) : Soul.Head.position + Vector3.up * 0.15f - transform.forward * 0.055f;

        // Lying: the brow, the nape or the back, whichever is nearest to the hand.
        private Vector3 Nearest(Vector3 from)
        {
            Vector3 brow = Vector3.Lerp(Soul.Head.position, Soul.Bite.position, 0.45f) + Vector3.up * 0.08f, nape = Soul.Head.position + Vector3.up * 0.10f;
            var back = transform.position - transform.forward * 0.15f + Vector3.up * 0.36f;
            Vector3 a = On(brow, nape, from), b = On(nape, back, from);
            return Flat(a, from) < Flat(b, from) ? a : b;
        }

        private static Vector3 On(Vector3 a, Vector3 b, Vector3 from)
        {
            float x = b.x - a.x, z = b.z - a.z;
            return Vector3.Lerp(a, b, ((from.x - a.x) * x + (from.z - a.z) * z) / Mathf.Max(0.0001f, x * x + z * z));
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>For the captures and tests: here, now, standing.</summary>
        internal void Put(P2 at, float yaw)
        {
            Mind.Put(at, yaw);
            Show(0.0001f, null, _world.Player.transform);
            Body.Snap();
        }
    }
}
