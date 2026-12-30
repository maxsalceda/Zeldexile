using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Long hair in motion: chains of bones inside the locks ("cadeias" in the rig's json), each a rope of points that
    /// has weight, bends like hair, is carried by the air and slides over the body ("colisores") without entering it.
    /// <para>
    /// This part reads the skeleton after <see cref="KayaRig"/> has finished it, asks <see cref="HairSim"/> for the
    /// next shape and turns the bones to it. A bone only swings: it never turns about its own length, and never
    /// stretches. Standing still in calm air the hair is exactly as it was modelled.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(1205)]
    public sealed class HairChains : MonoBehaviour
    {
        private static readonly int Wet = Shader.PropertyToID("_ZxWetness");
        private static readonly int Wind = Shader.PropertyToID("_ZxWind");

        /// <summary>A frame longer than this is a hitch: the hair is carried with the head instead of being thrown.</summary>
        private const float LongFrame = 0.1f;
        /// <summary>The slung shield (HeroShield): its rim, and how far the back of it stands in from the middle of it.</summary>
        private const float ShieldRim = HeroShield.Rim * 0.001f, ShieldInside = 0.016f;
        /// <summary>How low the catch of the strap lies under long hair, as a share of its height, how far from its origin its top is then, and the dome over it, in metres.</summary>
        private const float ClaspLow = 0.45f, ClaspTop = -0.003f, ClaspDome = 0.05f;

        private HairSim _sim;
        private Transform _body, _head, _hips, _chest;
        private Quaternion _headBind, _hipsBind, _chestBind;
        private float _fitScale, _reach;
        private Transform[] _bones;
        private Quaternion[] _bind;
        private Transform[] _seats;
        private Vector3[] _endA, _endB;
        private int _bodies, _claspAt;
        private HairCloth _cloth;
        private Renderer _look;

        private KayaRig _rig;
        private CharacterAnimator _actor;
        private Transform _shield, _clasp;
        private Renderer _claspFace;
        private Renderer _shieldFace;
        private float _shieldOn, _claspOn;
        /// <summary>How near its place a shield hangs there, and how near it begins to close over the hair, m.</summary>
        private const float ShieldHangs = 0.05f, ShieldNear = 0.30f;
        /// <summary>How far from lying on the back, in degrees, a shield begins to press on the hair, and from where it presses in full.</summary>
        private const float ShieldAslant = 35f, ShieldFlat = 20f;

        private Vector3 _origin;
        private Quaternion _lastTurn;
        private float _immersion;
        private bool _sampled, _gear;

        /// <summary>How many locks have a chain, and how many bones they have in all.</summary>
        public int Count => _sim.Chains;
        public int Bones => _bones.Length;

        /// <summary>How far the most deflected bone is from the way it hangs at rest, in degrees.</summary>
        public float Swing { get; private set; }

        /// <summary>Wind of a photograph, m/s in the world, on top of the weather's.</summary>
        internal Vector3 Blow;
        /// <summary>Leaves the weather's wind and its rain out: for a photograph or a measurement.</summary>
        internal bool Calm;

        /// <summary>
        /// How much of the wind reaches the hair. One with a horse tail has weight: the wind only stirs it, and what lifts it is how she
        /// moves (the owner, 29/12/2026). The air of her own headway comes in whole, by another way (<see cref="HairSim"/>).
        /// </summary>
        private float _windShare = 1f;
        private const float LooseWind = 0.25f;
        /// <summary>Loose it weighs too: the wind stirs its ends and does not lift them.</summary>
        internal void Weighs() => _windShare = LooseWind;

        /// <summary>Milliseconds it took in the last frame.</summary>
        internal float Took { get; private set; }
        /// <summary>How many times it had to start over because a number was lost.</summary>
        internal int Faults { get; private set; }

        /// <summary>Points of the ropes: one at the end of each bone, chain after chain.</summary>
        internal int Points => _sim.Points;
        internal int Chains => _sim.Chains;
        internal Vector3 Point(int i) => _origin + _sim.X[i];
        /// <summary>First point of a chain, and how many it has: the last one is the tip.</summary>
        internal (int first, int count) Chain(int c) => (_sim.First[c], _sim.Length[c]);
        /// <summary>The bone a point is at the end of.</summary>
        internal string NameOf(int i) => _bones[i].name;
        internal HairSim.Place PlaceOf(int c) => _sim.Where[c];

        /// <summary>
        /// How deep, in metres, the deepest point of the hair is in the body, and the bone that part of the body is on. The arms
        /// apart: a lock they catch goes through them for a moment on its way out.
        /// </summary>
        internal float Depth(bool arms, out string where)
        {
            var depth = _sim.Deepest(arms, out var body, out var point);
            where = body < 0 ? "" : _seats[body] == null ? "tecido" : _seats[body].name;
            Deepest = point;
            _deepIn = body;
            return depth;
        }

        private int _deepIn = -1;

        /// <summary>
        /// For the log of a capture, after Depth: the part of the body the deepest point is in and the whole chain of that point,
        /// in the hero's own axes (x to his right, y up, z ahead), and how far the head is turned from the chest.
        /// </summary>
        internal string Report()
        {
            if (Deepest < 0 || _deepIn < 0) return "";
            string At(Vector3 world)
            {
                var p = _body.InverseTransformPoint(world);
                return System.FormattableString.Invariant($"({p.x:F3} {p.y:F3} {p.z:F3})");
            }

            var (a, b, thickA, thickB) = _sim.BodyNow(_deepIn);
            var turned = (Quaternion.Inverse(_chest.rotation * _chestBind) * (_head.rotation * _headBind)).eulerAngles;
            var text = new System.Text.StringBuilder();
            text.Append(_seats[_deepIn] == null ? "bola " + (_deepIn - _bodies) : _seats[_deepIn].name);
            text.Append(System.FormattableString.Invariant($" de {At(_origin + a)} raio {thickA:F3} a {At(_origin + b)} raio {thickB:F3}; "));
            text.Append(System.FormattableString.Invariant($"cabeça virada ({Mathf.DeltaAngle(0f, turned.x):F0} {Mathf.DeltaAngle(0f, turned.y):F0} {Mathf.DeltaAngle(0f, turned.z):F0}) do peito; "));
            for (var c = 0; c < _sim.Chains; c++)
            {
                var (first, count) = Chain(c);
                if (Deepest < first || Deepest >= first + count) continue;
                text.Append("cadeia de " + At(_origin + _sim.RootNow(c)));
                for (var i = first; i < first + count; i++) text.Append(" " + At(Point(i)));
            }

            return text.ToString();
        }

        /// <summary>The point that the last call of Depth found the deepest; -1 when none was inside.</summary>
        internal int Deepest { get; private set; } = -1;

        /// <summary>How far, in metres, the tip that strayed the most is from where it hangs at rest under the head as it stands now.</summary>
        internal float Stray() => _sim.Stray();

        /// <summary>Reads the chains at the bind pose, with the visual standing at the origin and facing +Z; null when the hair has none.</summary>
        internal static HairChains Fit(GameObject owner, KayaRig rig, HairChainData[] chains, HairColliderData[] body, HairCloth cloth = null, string look = KayaBody.Hair)
        {
            if (chains == null || chains.Length == 0) return null;
            if (!rig.Bones.TryGetValue("Head", out var head))
            {
                Debug.LogError("Cabelo: o modelo veio sem o osso Head.");
                return null;
            }

            var root = owner.transform;
            var still = Quaternion.Inverse(root.rotation);
            var scale = Mathf.Max(1e-4f, root.lossyScale.x);
            // Everything below is in the hero's upright axes, in metres as large as he stands now, from the joint of the head.
            Vector3 Place(Vector3 world) => still * (world - head.position);
            Vector3 File(float[] v) => Place(root.TransformPoint(new Vector3(v[0], v[1], v[2])));

            var hips = rig.Bones.TryGetValue("Hips", out var h) ? h : head;
            var chest = rig.Bones.TryGetValue("Spine2", out var s) ? s : hips;
            var sim = new HairSim(Place(hips.position), Place(chest.position));
            var bones = new List<Transform>();
            var bind = new List<Quaternion>();
            var kept = new List<HairChainData>();
            var joints = new List<Vector3>();
            foreach (var chain in chains)
            {
                joints.Clear();
                var first = bones.Count;
                foreach (var name in chain.ossos ?? new string[0])
                {
                    if (!rig.Bones.TryGetValue(name, out var bone))
                    {
                        Debug.LogError("Cabelo: a mecha " + chain.nome + " pede o osso " + name + ", que o modelo não tem.");
                        break;
                    }

                    bones.Add(bone);
                    bind.Add(still * bone.rotation);
                    joints.Add(Place(bone.position));
                }

                if (joints.Count == 0) continue;
                var last = joints[joints.Count - 1];
                var tip = chain.ponta != null && chain.ponta.Length == 3 ? File(chain.ponta) : last;
                // Without a tip of its own the last bone is as long as the one before it.
                if ((tip - last).sqrMagnitude < 1e-6f) tip = last + (joints.Count > 1 ? last - joints[joints.Count - 2] : Vector3.down * 0.05f * scale);
                joints.Add(tip);
                sim.Add(chain.lugar, joints, chain.raios, scale, chain.rigidez, chain.rigidez_ponta);
                kept.Add(chain);
                if (sim.Points != bones.Count) Debug.LogError("Cabelo: a mecha " + chain.nome + " tem ossos sem comprimento.");
            }

            if (sim.Chains == 0) return null;
            for (var a = 0; a < kept.Count; a++)
                foreach (var name in kept[a].vizinhas ?? new string[0])
                {
                    var b = kept.FindIndex(c => c.nome == name);
                    if (b < 0) Debug.LogError("Cabelo: a mecha " + kept[a].nome + " tem por vizinha " + name + ", que não existe.");
                    // Each pair is told by both of its locks, or by one: it is made once.
                    else if (b != a && (a < b || System.Array.IndexOf(kept[b].vizinhas ?? new string[0], kept[a].nome) < 0)) sim.Link(a, b);
                }

            var seats = new List<Transform>();
            var endA = new List<Vector3>();
            var endB = new List<Vector3>();
            foreach (var part in body ?? new HairColliderData[0])
            {
                if (part.a == null || part.a.Length != 3 || !rig.Bones.TryGetValue(part.osso, out var seat))
                {
                    Debug.LogError("Cabelo: o colisor do osso " + part.osso + " não serve: falta o osso ou a posição.");
                    continue;
                }

                var b = part.b != null && part.b.Length == 3 ? part.b : part.a;
                sim.AddBody(File(part.a), File(b), part.raio_a * scale, (part.raio_b > 0f ? part.raio_b : part.raio_a) * scale, LimbOf(part.osso), part.osso != "Head" && part.osso != "Neck");
                seats.Add(seat);
                endA.Add(seat.InverseTransformPoint(root.TransformPoint(new Vector3(part.a[0], part.a[1], part.a[2]))));
                endB.Add(seat.InverseTransformPoint(root.TransformPoint(new Vector3(b[0], b[1], b[2]))));
            }

            var hair = owner.AddComponent<HairChains>();
            hair._bodies = seats.Count;
            if (cloth != null)
            {
                cloth.Follow();
                for (var i = 0; i < cloth.Count; i++)
                {
                    var middle = Place(cloth.Middle(i, scale));
                    sim.AddCloth(middle, still * cloth.Outward(i), cloth.Radius(i) * scale);
                    seats.Add(null);
                }

                hair._cloth = cloth;
            }

            hair._claspAt = sim.AddGear(ClaspDome * scale);
            seats.Add(null);
            sim.Ready();
            hair._sim = sim;
            if (sim.Where.Contains(HairSim.Place.Tail)) hair._windShare = HairSim.TailWind;
            hair._rig = rig;
            hair._body = root;
            hair._head = head;
            hair._hips = hips;
            hair._chest = chest;
            hair._headBind = Quaternion.Inverse(still * head.rotation);
            hair._hipsBind = Quaternion.Inverse(still * hips.rotation);
            hair._chestBind = Quaternion.Inverse(still * chest.rotation);
            hair._fitScale = scale;
            hair._reach = sim.Reach;
            hair._bones = bones.ToArray();
            hair._bind = bind.ToArray();
            hair._seats = seats.ToArray();
            hair._endA = endA.ToArray();
            hair._endB = endB.ToArray();
            hair._look = rig.Renderer(look);
            return hair;
        }

        internal static HairSim.Limb LimbOf(string bone) =>
            bone.Contains("ForeArm") || bone.Contains("Hand") ? HairSim.Limb.Forearm : bone.Contains("Arm") ? HairSim.Limb.Arm : HairSim.Limb.Body;

        private void Start() => _actor = GetComponentInParent<CharacterAnimator>();

        private void OnDisable() => _sampled = false;

        /// <summary>Lets the hair hang at rest from the head as it stands, over the body as it stands, with no speed.</summary>
        public void Restart() => _sampled = false;

        private void LateUpdate() => Tick(Time.deltaTime);

        internal void Tick(float dt)
        {
            if (dt < 1e-5f || _head == null) return;
            if (_look != null && _look.forceRenderingOff)
            {
                // Unseen, under the free camera: it would settle at rest again in every frame of a flight that fast.
                _sampled = false;
                return;
            }

            var began = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!_gear) FindGear();

            var place = _head.position;
            var turn = _head.rotation;
            if (!(place.sqrMagnitude < 1e12f))
            {
                // The skeleton itself is lost: nothing to hang from until it comes back.
                _sampled = false;
                return;
            }

            var travel = place - _origin;
            var scale = _body.lossyScale.x / _fitScale;
            // A door, a bed, a loaded journey: whatever moves the head this far in one frame is not a movement.
            if (!_sampled || !(travel.magnitude < 0.6f + 30f * dt) || Mathf.Abs(scale - _sim.Scale) > 0.001f)
            {
                _origin = place;
                Read(turn);
                _sim.Scale = scale;
                Surroundings(0f, place, false);
                _sim.Settle();
                _sampled = true;
            }
            else
            {
                _sim.Shift(travel);
                _origin = place;
                Read(turn);
                Surroundings(dt, place, true);
                if (dt > LongFrame || Mathf.Abs(Quaternion.Dot(_lastTurn, turn)) < 0.6f) _sim.Carry();
                else _sim.Advance(dt);
                if (!_sim.Sound())
                {
                    Faults++;
                    _sim.Settle();
                }
            }

            _lastTurn = turn;
            Pose(turn);
            Took = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000f / System.Diagnostics.Stopwatch.Frequency;
        }

        /// <summary>Where the head, the trunk and the parts the hair may not enter are at the end of this frame, from the head's joint.</summary>
        private void Read(Quaternion turn)
        {
            _sim.SetFrame(0, _hips.position - _origin, _hips.rotation * _hipsBind);
            _sim.SetFrame(1, _chest.position - _origin, _chest.rotation * _chestBind);
            _sim.SetFrame(2, Vector3.zero, turn * _headBind);
            for (var i = 0; i < _bodies; i++)
                _sim.SetBody(i, _seats[i].TransformPoint(_endA[i]) - _origin, _seats[i].TransformPoint(_endB[i]) - _origin);
            _sim.Coat = _rig.CoatBulk;
            _sim.Held = _rig.TailHeld;
            if (_cloth == null) return;
            _cloth.Follow();
            var size = _body.lossyScale.x;
            for (var i = 0; i < _cloth.Count; i++) _sim.SetCloth(_bodies + i, _cloth.Middle(i, size) - _origin, _cloth.Outward(i));
        }

        /// <summary>The air, the water, the ground and what he carries on his back.</summary>
        private void Surroundings(float dt, Vector3 head, bool goingOn)
        {
            var wind = Calm ? Vector4.zero : World.Atmosphere.WindField.At(head);
            _sim.Air = (new Vector3(wind.x, 0f, wind.y) * (wind.z * (2.1f + wind.w)) + Blow) * _windShare;

            var water = WaterVolume.At(head + Vector3.down * 0.5f);
            _sim.Water = water != null ? water.HeightAt(head) - head.y : float.NegativeInfinity;
            var swims = water != null && _actor != null && _actor.Source != null && _actor.Source.Locomotion == Locomotion.Swimming;
            _immersion = Mathf.MoveTowards(_immersion, swims ? 1f : 0f, dt * (swims ? 3.6f : 0.08f));
            _sim.Wet = Mathf.Max(_immersion, Calm ? 0f : Mathf.Clamp01(Shader.GetGlobalFloat(Wet)));

            // The ground matters only while the head is low enough for the hair to touch it: crouched, rolling, lying.
            RaycastHit floor = default;
            _sim.HasGround = head.y - _body.position.y < _reach * _sim.Scale + 0.25f &&
                Physics.Raycast(head + Vector3.up * 0.1f, Vector3.down, out floor, _reach * _sim.Scale + 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (_sim.HasGround)
            {
                _sim.Ground = floor.point - head;
                _sim.GroundUp = floor.normal;
            }

            // The hair falls along the back and the shield lies over it (the owner's choice): it is never lifted onto the boards nor follows
            // them. All the shield does is close over it like a door, and open again on its way to the arm.
            if (_shield != null)
            {
                var closed = 0f;
                if (_shieldFace.enabled)
                    closed = (1f - Mathf.SmoothStep(0f, 1f, (_shield.localPosition.magnitude - ShieldHangs) / (ShieldNear - ShieldHangs))) *
                        (1f - Mathf.SmoothStep(0f, 1f, (Quaternion.Angle(_shield.localRotation, Quaternion.identity) - ShieldFlat) / (ShieldAslant - ShieldFlat)));
                _shieldOn = Mathf.MoveTowards(goingOn ? _shieldOn : closed, closed, dt * 8f);
                _sim.SetShield(_shield.position - _origin, _shield.forward, _shieldOn, ShieldRim, ShieldInside);
            }

            if (_clasp != null)
            {
                // Over the catch the shield hooks on: a dome as wide as its leaf, no higher than its button.
                var on = _claspFace.enabled && _claspFace.gameObject.activeInHierarchy;
                _claspOn = Mathf.MoveTowards(goingOn ? _claspOn : on ? 1f : 0f, on ? 1f : 0f, dt * 5f);
                var outside = _clasp.forward;
                var middle = _clasp.position + outside * ((ClaspTop - ClaspDome) * _clasp.lossyScale.x) - _origin;
                _sim.SetGear(_claspAt, middle, middle, outside, _claspOn);
            }
        }

        /// <summary>The shield HeroPresenter hangs on the back, as its Start left it.</summary>
        private void FindGear()
        {
            _gear = true;
            // A second head of hair on the same back finds the catch already lowered.
            foreach (var other in GetComponents<HairChains>())
            {
                if (other == this || !other._gear) continue;
                (_shield, _shieldFace, _clasp, _claspFace) = (other._shield, other._shieldFace, other._clasp, other._claspFace);
                return;
            }

            foreach (var shape in _body.GetComponentsInChildren<MeshRenderer>(true))
            {
                var part = CharacterRig.Classify(shape.name);
                if (part == GearPart.ShieldBack && _shield == null && shape.transform.parent != null && shape.transform.parent.name == "Escudo em trânsito")
                {
                    _shield = shape.transform.parent;
                    _shieldFace = shape;
                }
            }

            foreach (var part in _body.GetComponentsInChildren<Transform>(true))
            {
                if (part.name != ShieldHarness.CatchName || !part.TryGetComponent(out _claspFace)) continue;
                _clasp = part;
                // Its button stands 45 mm out of the leather, for the back of the shield to hook on: under long hair it is that much lower.
                var lower = part.localScale;
                part.localScale = new Vector3(lower.x, lower.y, lower.z * ClaspLow);
                part.position += part.forward * (-ShieldHarness.CatchFoot * (1f - ClaspLow) * part.lossyScale.x);
                break;
            }
        }

        /// <summary>Turns each bone from where its parent left it to the way its stretch of the rope runs: the shortest way round.</summary>
        private void Pose(Quaternion head)
        {
            var bend = head * _headBind;
            var least = 1f;
            for (var c = 0; c < _sim.Chains; c++)
            {
                var turn = bend;
                var parent = head;
                for (int i = _sim.First[c], end = i + _sim.Length[c]; i < end; i++)
                {
                    var way = _sim.Posed(i, bend);
                    turn = HairSim.Between(turn * _sim.B[i], way) * turn;
                    var world = turn * _bind[i];
                    _bones[i].localRotation = new Quaternion(-parent.x, -parent.y, -parent.z, parent.w) * world;
                    parent = world;
                    var hung = _sim.Hung(_sim.B[i]);
                    var cos = hung.x * way.x + hung.y * way.y + hung.z * way.z;
                    if (cos < least) least = cos;
                }
            }

            Swing = Mathf.Acos(Mathf.Clamp(least, -1f, 1f)) * Mathf.Rad2Deg;
        }
    }

    /// <summary>
    /// The ropes under <see cref="HairChains"/>: plain numbers, no scene. Positions are measured from the joint of the
    /// head as it stands at the end of the frame (far from the world's origin a float is too coarse for a hair that must
    /// not tremble); speeds are the world's, so the hair feels every start, stop and turn of the head.
    /// <para>
    /// Steps: a frame is cut into equal steps no longer than <see cref="LongestStep"/>, and the head, the trunk and the
    /// arms move evenly through them. No time is carried over to the next frame, so the roots never lag behind the head
    /// and nothing has to be drawn between two states; the forces are integrated with the length of the step in them, so
    /// 30, 60 and 144 frames a second give the same swing.
    /// </para>
    /// <para>
    /// Rest: the pull of each point is not gravity but the exact set of forces that, with the tension of the rope, holds
    /// the modelled shape (<see cref="_weight"/>). It turns with the upright frame of the head, so the hair hangs when the head
    /// nods, and it is what makes a hair standing still keep its shape to a hundredth of a millimetre.
    /// </para>
    /// </summary>
    internal sealed class HairSim
    {
        /// <summary>Tail is the horse tail of Tools/Anahi/a53_rabo.py: it hangs from a band high on the head, free of the head and of the back.</summary>
        internal enum Place { Fringe, Side, Front, Nape, Back, Tail }
        /// <summary>The trunk and the legs hold the hair; an arm moves too fast for that, and the hair gives way to it.</summary>
        internal enum Limb { Body, Arm, Forearm }

        internal const float LongestStep = 1f / 108f;
        /// <summary>A little more than the world's: a lock this long would swing too slowly for a body that moves as quickly as in a game.</summary>
        private const float Gravity = 11.8f;
        /// <summary>
        /// How much of a start, a stop or a jolt of the head the hair feels. The capsule reaches a run in a few frames, as no
        /// neck does: with all of it every start would throw the hair over the head.
        /// </summary>
        private const float Inertia = 0.5f;
        /// <summary>The swing dies out at this rate, 1/s, against the head and not against the ground: running takes nothing from it.</summary>
        private const float Calming = 3f;
        /// <summary>
        /// The same two of a tail, which the owner wants free but heavy: it hangs from one point in the open air, so it feels nearly all of
        /// what the head does and goes on swinging after it.
        /// </summary>
        private const float TailInertia = 0.78f, TailCalming = 1.6f, TailWeight = 1.15f;
        /// <summary>What reaches her hair of the wind of the weather.</summary>
        internal const float TailWind = 0.12f;
        /// <summary>Neighbouring points of a rope agree on a speed at this rate, 1/s: kills what is too fast to be seen as hair.</summary>
        private const float Smoothing = 16f;
        /// <summary>Drag of the air on a dry lock: 1/s, and 1/s for each m/s.</summary>
        private const float Drag = 0.42f, FastDrag = 0.065f;
        /// <summary>The air lifts hair by no more than this, m/s²: a long fall does not stand it up through the glider.</summary>
        private const float MostLift = 12.5f;
        /// <summary>
        /// The gusts: the share of the wind that the slow one and the quick one add and take away, and the rate of the slow one,
        /// rad/s. With half as much the hair leaned into a steady wind and stood there.
        /// </summary>
        private const float SlowGust = 0.40f, QuickGust = 0.24f, SlowRate = 2.3f;
        /// <summary>How much more of the wind the end of a lock meets than its root, which hangs in the lee of the head and of the back.</summary>
        private const float EndWind = 0.8f;
        /// <summary>The ripple across the wind: its share at the root of a lock, and how much more of it at the end.</summary>
        private const float RootRipple = 0.5f, EndRipple = 1.5f;
        /// <summary>How late a gust is at a root, radians for each metre along the wind and across it: it crosses the head a little aslant.</summary>
        private const float LateAlong = 16f, LateAcross = 7f;
        /// <summary>How much later the slow gust and the quick one are at each joint down a lock, radians.</summary>
        private const float SlowLag = 0.14f, QuickLag = 0.24f;
        /// <summary>The most a root that falls away takes off the weight of its hair, m/s².</summary>
        private const float FallSpared = 4.7f;
        /// <summary>How far ahead of where it was modelled a long lock beside the face may swing, m.</summary>
        private const float SideAhead = 0.01f;
        private const float Fastest = 11f;
        /// <summary>
        /// How fast an arm moves the hair aside, m/s; and a front lock, that hangs free before the chest: a forearm that crosses it in the
        /// fast run went through its end, which could not get round the arm in time.
        /// </summary>
        private const float ArmPush = 3.5f, ArmSlip = 8f;
        /// <summary>How soon a lock lifted too high comes down, 1/s.</summary>
        private const float Heaviness = 9f;
        /// <summary>
        /// The way in which a lock slows down as it comes to lie on something, partly before it touches and partly into its own
        /// thickness, and how hard it may brake there: one that stops dead twitches at every breath of the body under it.
        /// </summary>
        /// <summary>How far behind a ball under the clothes a lock is still brought out, in metres, and how fast, in metres a second.</summary>
        private const float Behind = 0.05f, ClothPush = 1.6f;
        /// <summary>
        /// Long hair falls behind the arms: beside the trunk, from WallFrom of its axis and wholly WallOver farther out, a lock of the
        /// back stays this far behind that axis, in metres. When she turned on her heel the outer locks went over the shoulder and
        /// down the outside of the arm, which then showed through the fall as a hole with a strap across it.
        /// </summary>
        private const float BehindArm = 0.075f, WallFrom = 0.13f, WallOver = 0.06f;
        /// <summary>
        /// An arm pins a lock against the trunk only while it swings: how fast it must go past the chest, in metres a second, for any
        /// of that rule, and how much faster for all of it. The arms of a hero who stands and breathes go at 0.03.
        /// </summary>
        private const float SwingFrom = 0.06f, SwingOver = 0.14f;
        /// <summary>
        /// What makes a ball under the clothes send a lock at its side out by its front: the lock this far past its own softness in
        /// it, in metres, or the cloth passing it this fast, in metres a second (none of it below SweepFrom, all of it SweepOver
        /// faster). A lock that sways on a hero who stands and looks around goes at 0.13.
        /// </summary>
        private const float ClothDeep = 0.006f, SweepFrom = 0.35f, SweepOver = 0.45f;
        /// <summary>
        /// A lock on the chest is modelled lying on it, and the forces that hold that shape held it in the air as well: swinging, it went about
        /// with the outline of the bust. From the first of these speeds, in m/s, to the second, of the air or of the head, it lets go of
        /// the shape and hangs by its own weight, turned that much more freely at each joint, in degrees; still again, it lies back down.
        /// Leaning forward by these sines it comes off her and hangs plumb. Upright it would slide to the sides and into the shirt that way: it
        /// takes a slack shape instead (<see cref="Slacken"/>), straight from the jaw to the top of the bust and plumb from there.
        /// </summary>
        private const float LeanFrom = 0.27f, LeanAt = 0.46f;
        /// <summary>
        /// Upright against this much air, in m/s, it keeps the modelled shape: under the glider, with the arms up and the shirt drawn up by them,
        /// a loose lock was pressed into the shirt.
        /// </summary>
        private const float PressedFrom = 3.5f, PressedAt = 5f;
        private const float LooseFrom = 0.4f, LooseAt = 1.3f, LooseTurn = 14f;
        /// <summary>How soon it lets go and how slowly it lies back down, 1/s; and how much of its stiffness and of its rubbing goes meanwhile.</summary>
        private const float LetGo = 7f, LieDown = 1.3f, Softer = 0.6f, Slides = 0.4f;
        /// <summary>
        /// How much more of the ripple of the air a loose lock takes, across the way she goes and along it: it plays with each step. Less the
        /// faster she goes, for the ripple grows by itself.
        /// </summary>
        private const float Plays = 9f, PlaysLess = 0.6f, PlaysAlong = 1.3f;
        private const float Softness = 0.012f, Braking = 2.2f, Slow = 0.1f;

        internal int Chains, Points;
        internal readonly List<int> First = new List<int>(), Length = new List<int>();
        internal readonly List<Place> Where = new List<Place>();
        private readonly List<Vector3> _root = new List<Vector3>();

        /// <summary>For each point: where it is, the way its stretch runs, and the way it ran when it was modelled.</summary>
        internal Vector3[] X = new Vector3[0], D = new Vector3[0], B = new Vector3[0];
        private Vector3[] _v = new Vector3[0], _old = new Vector3[0], _a = new Vector3[0], _breeze = new Vector3[0];
        private Vector3[] _weight = new Vector3[0], _touch = new Vector3[0], _slide = new Vector3[0], _hang = new Vector3[0];
        /// <summary>The way each stretch would run were it not bent at its joint, for the stretch above it as it is now.</summary>
        private Vector3[] _straight = new Vector3[0];
        private float[] _len = new float[0], _bend = new float[0], _cone = new float[0], _open = new float[0], _lift = new float[0], _tension = new float[0], _thick = new float[0], _yield = new float[0];
        /// <summary>How far down its lock each point is: 0 at the scalp, 1 at the end.</summary>
        private float[] _down = new float[0];
        /// <summary>Only of the long locks on the chest: how much of a point can let go; how much it has now; the way its stretch then runs, and its wider limits.</summary>
        private float[] _frees = new float[0], _coneFree = new float[0], _liftFree = new float[0], _gone = new float[0];
        private Vector3[] _free = new Vector3[0], _slack = new Vector3[0], _slackWeight = new Vector3[0];
        private bool[] _slackens = new bool[0];
        private float _loose, _lean;
        private bool[] _touched = new bool[0];

        // What keeps a lock on its own side of the body: planes through the axis of the trunk and of the head.
        private float[] _level = new float[0], _aheadSign = new float[0], _aheadMin = new float[0], _asideSign = new float[0], _asideMin = new float[0], _lowest = new float[0];
        /// <summary>How much of BehindArm a point keeps: none near the scalp, all of it from the shoulders down, and only on long hair.</summary>
        private float[] _wall = new float[0];

        private readonly Vector3[] _frameP = new Vector3[3], _frameP0 = new Vector3[3], _frameP1 = new Vector3[3];
        private readonly Quaternion[] _frameQ = new Quaternion[3], _frameQ0 = new Quaternion[3], _frameQ1 = new Quaternion[3];
        // Maximum deflection from the head in radians, independent of the angle gravity makes with it.
        private float[] _faceLimit = new float[0];
        private readonly Vector3[] _frameZ = new Vector3[3], _frameX = new Vector3[3], _frameY = new Vector3[3], _frameV = new Vector3[3];
        private readonly Vector3 _hipsBind, _chestBind;

        private int _bodies;
        private readonly List<Vector3> _bindA = new List<Vector3>(), _bindB = new List<Vector3>();
        private readonly List<float> _radiusA = new List<float>(), _radiusB = new List<float>(), _on = new List<float>();
        private readonly List<bool> _isGear = new List<bool>(), _isDressed = new List<bool>(), _isCloth = new List<bool>();
        private readonly List<Limb> _limb = new List<Limb>();
        /// <summary>The same lists as they are read every step, and the box each part sweeps in the frame.</summary>
        private float[] _thickA, _thickB, _held;
        private readonly List<float> _depth = new List<float>(), _faces = new List<float>();
        private float[] _behind;
        private bool[] _gear, _dressed, _cloth;
        private Limb[] _kind;
        private int[] _first, _count;
        private Vector3[] _low, _high;
        private Vector3[] _a0, _a1, _b0, _b1, _at, _along, _out;
        private float[] _inverse;
        /// <summary>For each point and part of the body: how much of the part's thickness the modelled hair already takes.</summary>
        private float[] _given;
        private int[] _near, _nearCount;

        private readonly List<(int a, int b, float rest)> _pairs = new List<(int, int, float)>();

        private Vector3[] _n;
        private float[] _diagonal, _side, _push;
        private Vector3[] _rootOld, _rootV;

        private Vector3 _disc0, _disc1, _discOut0, _discOut1, _disc, _discOut;
        private float _discOn, _discRim, _discInside;

        internal float Scale = 1f;
        internal Vector3 Air;
        internal float Wet;
        /// <summary>Metres a coat stands out over the shirt the body was measured in: everywhere but at the head and the neck.</summary>
        internal float Coat;
        /// <summary>The share of the horse tail that a hat holds as it was modelled. Its first stretch, in the band, is always held.</summary>
        internal float Held;
        /// <summary>Height of the water over the joint of the head; minus infinity on land.</summary>
        internal float Water = float.NegativeInfinity;
        internal bool HasGround;
        internal Vector3 Ground, GroundUp;
        /// <summary>The head's turn without its nod and its tilt: the way the hair hangs.</summary>
        internal Quaternion Upright = Quaternion.identity;
        /// <summary>The longest rope, root included, from the joint of the head.</summary>
        internal float Reach { get; private set; }

        private float _clockA, _clockB, _clockC, _speed;
        private Vector3 _uprightX, _uprightY, _uprightZ;

        internal HairSim(Vector3 hips, Vector3 chest)
        {
            _hipsBind = hips;
            _chestBind = chest;
            for (var i = 0; i < 3; i++) _frameQ[i] = _frameQ0[i] = _frameQ1[i] = Quaternion.identity;
        }

        // ---------------------------------------------------------------- making it

        internal void Add(string place, List<Vector3> joints, float[] radii, float scale, float stiff, float stiffTip)
        {
            var where = place == "franja" ? Place.Fringe : place == "lateral" ? Place.Side : place == "mecha" ? Place.Front : place == "nuca" ? Place.Nape : place == "rabo" ? Place.Tail : Place.Back;
            // Long hair comes with its own stiffness (Tools/Anahi/a53_solta.py) and is held closer; the short locks that leave it out keep theirs.
            var longHair = stiff > 0f;
            if (stiff <= 0f) (stiff, stiffTip) = where == Place.Fringe ? (0.85f, 0.65f) : where == Place.Side ? (0.45f, 0.25f) : (0.34f, 0.16f);
            var n = joints.Count - 1;
            var start = Points;
            var grown = Points + n;
            foreach (var resize in new System.Action[]
                     {
                         () => Grow(ref X, grown), () => Grow(ref D, grown), () => Grow(ref B, grown), () => Grow(ref _v, grown), () => Grow(ref _old, grown),
                         () => Grow(ref _a, grown), () => Grow(ref _breeze, grown), () => Grow(ref _weight, grown), () => Grow(ref _touch, grown),
                         () => Grow(ref _slide, grown), () => Grow(ref _len, grown), () => Grow(ref _hang, grown), () => Grow(ref _straight, grown), () => Grow(ref _lift, grown), () => Grow(ref _tension, grown), () => Grow(ref _bend, grown), () => Grow(ref _cone, grown), () => Grow(ref _open, grown),
                         () => Grow(ref _thick, grown), () => Grow(ref _yield, grown), () => Grow(ref _touched, grown), () => Grow(ref _level, grown), () => Grow(ref _aheadSign, grown),
                         () => Grow(ref _aheadMin, grown), () => Grow(ref _asideSign, grown), () => Grow(ref _asideMin, grown), () => Grow(ref _lowest, grown), () => Grow(ref _wall, grown),
                         () => Grow(ref _down, grown), () => Grow(ref _faceLimit, grown),
                         () => Grow(ref _frees, grown), () => Grow(ref _coneFree, grown), () => Grow(ref _liftFree, grown), () => Grow(ref _free, grown), () => Grow(ref _slack, grown), () => Grow(ref _slackWeight, grown), () => Grow(ref _slackens, grown), () => Grow(ref _gone, grown),
                     }) resize();

            var total = 0f;
            for (var k = 0; k < n; k++)
            {
                var i = start + k;
                var step = joints[k + 1] - joints[k];
                _len[i] = Mathf.Max(1e-4f, step.magnitude);
                B[i] = D[i] = step.sqrMagnitude > 1e-10f ? step / _len[i] : Vector3.down;
                X[i] = joints[k + 1];
                total += _len[i];
            }

            // The rope hangs from the head: each stretch bears the weight of what is below it. The force on a point is what
            // it takes for those tensions to balance in the modelled shape, which bends over the shoulders and the back.
            var tension = 0f;
            var below = Vector3.zero;
            for (var k = n - 1; k >= 0; k--)
            {
                var i = start + k;
                tension += Mathf.Max(0.12f, -B[i].y);
                _weight[i] = B[i] * tension - below;
                below = B[i] * tension;
                _tension[i] = tension * Pull(where);
            }

            var run = 0f;
            for (var k = 0; k < n; k++)
            {
                var i = start + k;
                run += _len[i];
                var along = n > 1 ? k / (n - 1f) : 0f;
                var down = _down[i] = run / total;
                // From a lock that barely gives (6 Hz) to one that follows whatever moves it.
                var hertz = Mathf.Lerp(0.35f, 6f, Mathf.Clamp01(Mathf.Lerp(stiff, stiffTip, along)));
                _bend[i] = Square(2f * Mathf.PI * hertz);
                // How far a stretch may turn from the one above it. A fringe that could turn 10 degrees and lift 30 stood out as a beak over the
                // eyes, and a lock on the chest that could turn 40 crossed the face. The long ones on the back keep their 40 to 20: with 24 to 13
                // they could no longer hang from a head that nods and turns, and the whole fall swung with it like a board, level with the
                // shoulders in a run.
                // The ones on the chest open towards the end, from 20 to 36: closing to 12 there, they kept one curve round the bust whatever she did.
                var widest = !longHair ? where == Place.Fringe ? 10f : where == Place.Side ? 32f : Mathf.Lerp(40f, 20f, along)
                    : where == Place.Fringe ? 5f : where == Place.Side ? 12f : where == Place.Front ? Mathf.Lerp(20f, 36f, along)
                    // The arch over the band is tied hair and keeps its bend; from where it falls the tail opens more and more.
                    : where == Place.Tail ? Mathf.Lerp(14f, 48f, Mathf.SmoothStep(0f, 1f, along * 2f)) : Mathf.Lerp(40f, 20f, along);
                _cone[i] = Mathf.Cos(widest * Mathf.Deg2Rad);
                // The fringe is modelled 7.4 mm clear of the brow (Tools/Anahi/a53_solta.py), so its ends may play 4 mm. The first 11 cm at the temple
                // have 7 mm over the cheek. Leave the ends below it free to swing by the jaw.
                if (longHair && (where == Place.Fringe || where == Place.Side))
                    _faceLimit[i] = Mathf.Deg2Rad * (where == Place.Fringe ? 2.6f : k < 2 ? 1.7f : 5.5f);
                _hang[i] = (joints[k + 1] - joints[0]).normalized;
                _lift[i] = Mathf.Cos((where == Place.Fringe ? longHair ? 11f : 30f : where == Place.Side ? longHair ? 14f : 34f : where == Place.Front ? longHair ? Mathf.Lerp(18f, 32f, down) : 18f : where == Place.Tail ? 84f : 58f) * Mathf.Deg2Rad);
                // Near the scalp a lock lies in the lee of the head and of its neighbours.
                _open[i] = (where == Place.Fringe ? 0.55f : where == Place.Side ? 0.75f : where == Place.Front ? longHair ? Mathf.Lerp(0.62f, 1f, down) : 0.62f : 1f) * Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, down * 1.6f));
                // A tail stands out in the wind all the way, and its thin ends more than anything.
                if (where == Place.Tail) _open[i] = Mathf.Lerp(0.55f, 1.1f, Mathf.SmoothStep(0f, 1f, down * 1.4f));
                _thick[i] = (radii != null && radii.Length > k + 1 ? radii[k + 1] : 0.012f) * scale;
                // Of a thin lock hardly anything may sink in: it slows down before it touches.
                _yield[i] = Mathf.Max(0.5f * Softness, Softness - 0.4f * _thick[i]);
                Sides(i, where, joints[k + 1], longHair);
                _frees[i] = longHair && where == Place.Front ? Mathf.SmoothStep(0f, 1f, (down - 0.26f) / 0.26f) : 0f;
                (_coneFree[i], _liftFree[i]) = (_cone[i], _lift[i]);
                _gone[i] = 0f;
                _slackens[i] = false;
                if (_frees[i] <= 0f) continue;
                // Straight, but for a long slack wave that is not the same on both sides.
                var wave = Mathf.Sin(along * 4.2f + Chains * 1.9f) * 0.10f;
                _free[i] = (Vector3.down + 0.35f * new Vector3(_hang[i].x, 0f, _hang[i].z) + new Vector3(wave, 0f, 0.6f * wave)).normalized;
                const float more = LooseTurn * Mathf.Deg2Rad;
                _coneFree[i] = Mathf.Cos(Mathf.Acos(_cone[i]) + more);
                _liftFree[i] = Mathf.Cos(Mathf.Acos(_lift[i]) + more);
            }

            if (longHair && where == Place.Front) Slacken(joints, start, n, total);

            Chains++;
            Points = grown;
            First.Add(start);
            Length.Add(n);
            Where.Add(where);
            _root.Add(joints[0]);
            Reach = Mathf.Max(Reach, joints[0].magnitude + total);
        }

        /// <summary>
        /// The shape a lock of the chest takes upright and on the move: from beside the jaw straight to the top of the bust, over the hollow it
        /// lies in at rest, and plumb from there; and the forces that hold it, found as those of the modelled one.
        /// </summary>
        private void Slacken(List<Vector3> joints, int start, int n, float total)
        {
            int from = 0, top = n;
            var run = 0f;
            for (var k = 0; k < n; k++)
            {
                run += _len[start + k];
                if (run < 0.33f * total) from = k + 1;
            }

            // The bust stands out farthest 6 cm under the joint of the chest.
            for (var k = n; k > from; k--)
                if (joints[k].y < _chestBind.y - 0.05f) top = k;
            for (var k = 0; k < n; k++)
            {
                _slackens[start + k] = true;
                _slack[start + k] = k < from ? B[start + k] : _free[start + k];
            }

            // Pulled tight as a string, round whatever of the collarbone stands before the straight line.
            for (int at = from, next; at < top; at = next)
            {
                next = top;
                var way = Vector3.zero;
                var steepest = float.NegativeInfinity;
                for (var k = at + 1; k <= top; k++)
                {
                    var to = joints[k] + (k == top ? new Vector3(0f, 0f, 0.012f) : Vector3.zero) - joints[at];
                    var slope = to.z / Mathf.Max(0.005f, -to.y);
                    if (slope <= steepest) continue;
                    (steepest, next, way) = (slope, k, to.normalized);
                }

                for (var k = at; k < next; k++) _slack[start + k] = way;
            }

            var tension = 0f;
            var below = Vector3.zero;
            for (var i = start + n - 1; i >= start; i--)
            {
                tension += Mathf.Max(0.12f, -_slack[i].y);
                _slackWeight[i] = _slack[i] * tension - below;
                below = _slack[i] * tension;
            }
        }

        /// <summary>Which side of the trunk a point belongs to, from where it was modelled, and how near the middle it may come.</summary>
        private void Sides(int i, Place where, Vector3 p, bool longHair)
        {
            var low = _hipsBind;
            var mid = _chestBind;
            float level;
            Vector3 axis;
            if (mid.y - low.y < 0.01f || mid.y > -0.01f) (level, axis) = (2f, Vector3.zero);
            else if (p.y < mid.y) (level, axis) = Between(low, mid, 0f);
            else (level, axis) = Between(mid, Vector3.zero, 1f);
            _level[i] = level;
            var off = p - axis;

            (float, Vector3) Between(Vector3 a, Vector3 b, float floor)
            {
                var t = Mathf.Clamp01((p.y - a.y) / (b.y - a.y));
                return (floor + t, Vector3.Lerp(a, b, t));
            }

            // Never more than what the model itself keeps.
            float Least(float rest, float share) => rest > 0.04f ? rest * share : rest - 0.03f;
            _aheadMin[i] = _asideMin[i] = _lowest[i] = -10f;
            _wall[i] = 0f;
            switch (where)
            {
                case Place.Fringe:
                    (_aheadSign[i], _aheadMin[i]) = (1f, Least(off.z, 0.8f));
                    _lowest[i] = p.y - 0.002f;
                    break;
                case Place.Side:
                    // (beside the eye: at three quarters of the way in, the blade crossed its corner)
                    (_asideSign[i], _asideMin[i]) = (Mathf.Sign(off.x), Least(Mathf.Abs(off.x), longHair ? 0.9f : 0.75f));
                    // Nor does it swing forward of the cheek. With her head bowed in a blow it hung 36 mm ahead of its place, and
                    // from three quarters its thin ends lay on the cheek like scratches.
                    if (longHair) (_aheadSign[i], _aheadMin[i]) = (-1f, -(off.z + SideAhead));
                    break;
                case Place.Front:
                    (_aheadSign[i], _aheadMin[i]) = (1f, Least(off.z, 0.45f));
                    // Beside the face a lock stays beside it: it swings over the chest, below the chin, and never across the cheek and the eye.
                    (_asideSign[i], _asideMin[i]) = (Mathf.Sign(off.x), Least(Mathf.Abs(off.x), longHair ? Mathf.Lerp(0.35f, 0.85f, Mathf.SmoothStep(0f, 1f, (p.y + 0.19f) / 0.12f)) : 0.35f));
                    break;
                default:
                    // A tail may come forward as far as over the shoulder, and never before the face.
                    (_aheadSign[i], _aheadMin[i]) = (-1f, Least(-off.z, where == Place.Tail ? 0f : 0.3f));
                    // (what lies on the head and beside the neck goes where the head goes)
                    if (longHair && level < 2f) _wall[i] = 1f - Mathf.SmoothStep(0f, 1f, (p.y - mid.y - 0.06f) / 0.08f);
                    break;
            }
        }

        /// <summary>Two locks of one sheet: each point keeps its distance to the nearest one of the other.</summary>
        internal void Link(int a, int b)
        {
            for (int i = First[a], end = i + Length[a]; i < end; i++)
            {
                var nearest = -1;
                var best = float.MaxValue;
                for (int j = First[b], last = j + Length[b]; j < last; j++)
                {
                    var d = (X[i] - X[j]).sqrMagnitude;
                    if (d < best) (best, nearest) = (d, j);
                }

                // Beside the end of a shorter lock there is nothing to hold on to.
                if (Mathf.Sqrt(best) < 0.14f && !_pairs.Exists(p => p.b == nearest && p.a >= First[a] && p.a < end)) _pairs.Add((i, nearest, Mathf.Sqrt(best)));
            }
        }

        internal int AddBody(Vector3 a, Vector3 b, float radiusA, float radiusB, Limb limb = Limb.Body, bool dressed = false)
        {
            _isDressed.Add(dressed);
            _bindA.Add(a);
            _bindB.Add(b);
            _radiusA.Add(radiusA);
            _radiusB.Add(radiusB);
            _on.Add(1f);
            _isGear.Add(false);
            _isCloth.Add(false);
            _depth.Add(0f);
            _faces.Add(0f);
            _limb.Add(limb);
            return _bodies++;
        }

        /// <summary>A ball under one spot of the clothes. It has an outer side: whatever is in it leaves by there.</summary>
        internal int AddCloth(Vector3 middle, Vector3 outward, float radius)
        {
            // Beside the trunk are the arms, and behind it the shoulder blades: only what the front of the clothes went past is
            // brought back from behind them.
            var behind = outward.z > 0.35f ? Behind : 0f;
            AddBody(middle, middle - outward * (behind * Scale), radius, radius, Limb.Body, true);
            _isCloth[_bodies - 1] = true;
            _depth[_bodies - 1] = behind;
            _faces[_bodies - 1] = outward.z;
            return _bodies - 1;
        }

        internal void SetCloth(int c, Vector3 middle, Vector3 outward)
        {
            SetBody(c, middle, middle - outward * (_behind[c] * Scale));
            _out[c] = outward;
        }

        /// <summary>Something slung on the back, with only an outer side: the hair at the back goes over it.</summary>
        internal int AddGear(float radius)
        {
            AddBody(Vector3.zero, Vector3.zero, radius, radius);
            _isGear[_bodies - 1] = true;
            _on[_bodies - 1] = 0f;
            return _bodies - 1;
        }

        internal void Ready()
        {
            _thickA = _radiusA.ToArray();
            _thickB = _radiusB.ToArray();
            _held = _on.ToArray();
            _gear = _isGear.ToArray();
            _dressed = _isDressed.ToArray();
            _cloth = _isCloth.ToArray();
            _behind = _depth.ToArray();
            _kind = _limb.ToArray();
            _first = First.ToArray();
            _count = Length.ToArray();
            _low = new Vector3[_bodies];
            _high = new Vector3[_bodies];
            _a0 = _bindA.ToArray();
            _a1 = _bindA.ToArray();
            _b0 = _bindB.ToArray();
            _b1 = _bindB.ToArray();
            _at = new Vector3[_bodies];
            _along = new Vector3[_bodies];
            _out = new Vector3[_bodies];
            _inverse = new float[_bodies];
            _near = new int[_bodies * Chains];
            _nearCount = new int[Chains];
            _given = new float[Points * _bodies];
            for (var i = 0; i < Points; i++)
            for (var c = 0; c < _bodies; c++)
            {
                if (_gear[c]) continue;
                // A hair's breadth more, so that rounding does not make it touch what it lies on.
                var lies = Mathf.Max(0f, Inside(i, X[i], c, _bindA[c], _bindB[c] - _bindA[c], out _) + 1e-4f);
                // Clothes that rise with the arms take away the room a lock had at rest: before the chest its middle stays outside.
                if (_isCloth[c] && _depth[c] > 0f) lies = Mathf.Min(lies, 0.4f * _thick[i] * Scale);
                _given[i * _bodies + c] = lies;
            }

            var longest = 0;
            foreach (var n in Length) longest = Mathf.Max(longest, n);
            _n = new Vector3[longest];
            _diagonal = new float[longest];
            _side = new float[longest];
            _push = new float[longest];
            _rootOld = new Vector3[Chains];
            _rootV = new Vector3[Chains];
        }

        /// <summary>How deep a point is in a part of the body with the lock's own thickness, before what the model takes; less than zero outside.</summary>
        private float Inside(int i, Vector3 p, int c, Vector3 a, Vector3 along, out float t)
        {
            var square = along.sqrMagnitude;
            t = square > 1e-9f ? Mathf.Clamp01(Vector3.Dot(p - a, along) / square) : 0f;
            return Mathf.Lerp(_thickA[c], _thickB[c], t) * Scale + _thick[i] * Scale - (p - a - along * t).magnitude;
        }

        // ---------------------------------------------------------------- one frame

        internal void SetFrame(int frame, Vector3 at, Quaternion turn)
        {
            _frameP1[frame] = at;
            _frameQ1[frame] = turn;
        }

        internal void SetBody(int c, Vector3 a, Vector3 b)
        {
            _a1[c] = a;
            _b1[c] = b;
        }

        internal void SetGear(int c, Vector3 a, Vector3 b, Vector3 outward, float on)
        {
            SetBody(c, a, b);
            _out[c] = outward;
            // Hung on him just now, it has no path: it did not come from where the last one was.
            if (_held[c] <= 0f) (_a0[c], _b0[c]) = (a, b);
            _held[c] = on;
        }

        internal void SetShield(Vector3 at, Vector3 outward, float on, float rim, float inside)
        {
            (_disc1, _discOut1) = (at, outward);
            if (_discOn <= 0f) (_disc0, _discOut0) = (at, outward);
            (_discOn, _discRim, _discInside) = (on, rim, inside);
        }

        /// <summary>The head's joint, from which everything is measured, went this far since the last frame.</summary>
        internal void Shift(Vector3 travel)
        {
            for (var i = 0; i < Points; i++) X[i] -= travel;
            for (var k = 0; k < 3; k++) _frameP0[k] -= travel;
            for (var c = 0; c < _bodies; c++)
            {
                _a0[c] -= travel;
                _b0[c] -= travel;
            }

            _disc0 -= travel;
        }

        internal void Advance(float dt)
        {
            var steps = Mathf.Max(1, Mathf.CeilToInt(dt / LongestStep - 0.01f));
            var h = dt / steps;
            var headway = (_frameP1[2] - _frameP0[2]) / dt;
            for (var k = 0; k < 3; k++) _frameV[k] = (_frameP1[k] - _frameP0[k]) / dt;
            Breathe(dt, headway);
            Survey(dt);
            Frames(0f);
            for (var c = 0; c < Chains; c++) _rootOld[c] = Root(c);
            for (var s = 1; s <= steps; s++) Step(h, dt, s / (float)steps);
            Remember();
        }

        /// <summary>A frame too long to be simulated, or a snap of the head: the shape goes with the head as it is.</summary>
        internal void Carry()
        {
            var turn = _frameQ1[2] * Quaternion.Inverse(_frameQ0[2]);
            for (var i = 0; i < Points; i++)
            {
                X[i] = _frameP1[2] + turn * (X[i] - _frameP0[2]);
                D[i] = turn * D[i];
                _straight[i] = turn * _straight[i];
                _v[i] = Vector3.zero;
            }

            Remember();
            Frames(1f);
            Settle(6);
        }

        /// <summary>Hangs the hair at rest from the head, then lets it lie down on the body: no speed, no swing.</summary>
        internal void Settle()
        {
            if (!(Air.sqrMagnitude < 1e6f)) Air = Vector3.zero;
            if (!(_clockA + _clockB + _clockC < 100f)) _clockA = _clockB = _clockC = 0f;
            Remember();
            Frames(1f);
            for (var c = 0; c < Chains; c++)
            {
                var p = Root(c);
                for (int i = _first[c], end = i + _count[c]; i < end; i++)
                {
                    D[i] = _straight[i] = Upright * B[i];
                    X[i] = p += D[i] * (_len[i] * Scale);
                    _v[i] = Vector3.zero;
                }
            }

            _speed = _loose = _lean = 0f;
            System.Array.Clear(_gone, 0, _gone.Length);
            Settle(80);
        }

        private void Settle(int steps)
        {
            for (var k = 0; k < 3; k++) _frameV[k] = Vector3.zero;
            for (var i = 0; i < Points; i++) _breeze[i] = Air * 0.8f;
            // It may fall a long way before it lies down, and over a body that is not upright: every part counts.
            Survey(0f, 2f * Scale);
            for (var c = 0; c < Chains; c++) (_rootOld[c], _rootV[c]) = (Root(c), Vector3.zero);
            for (var s = 0; s < steps; s++)
            {
                Step(LongestStep, LongestStep, 1f);
                for (var i = 0; i < Points; i++) _v[i] *= 0.93f;
            }

            for (var i = 0; i < Points; i++) _v[i] = Vector3.zero;
        }

        private void Remember()
        {
            for (var k = 0; k < 3; k++) (_frameP0[k], _frameQ0[k]) = (_frameP1[k], _frameQ1[k]);
            for (var c = 0; c < _bodies; c++) (_a0[c], _b0[c]) = (_a1[c], _b1[c]);
            (_disc0, _discOut0) = (_disc1, _discOut1);
        }

        /// <summary>False when a number was lost: nothing here may reach the bones.</summary>
        internal bool Sound()
        {
            // The last bad number may be gone from the points and live on in the clocks of the gusts.
            var sum = _speed + _loose + _lean + _clockA + _clockB + _clockC;
            sum *= sum;
            for (var i = 0; i < Points; i++)
            {
                ref var x = ref X[i];
                ref var v = ref _v[i];
                sum += x.x * x.x + x.y * x.y + x.z * x.z + v.x * v.x + v.y * v.y + v.z * v.z;
            }

            return sum < 1e10f;
        }

        // Limit the ribbons against the head, not against the previous joint: even a small bend
        // accumulates and can bury the ends under the cheek. Ease into the limit when posing the
        // mesh. A hard stop fed back to the solver made the temple locks chatter at rest.
        internal Vector3 Posed(int i, Quaternion head)
        {
            var limit = _faceLimit[i];
            if (limit == 0f) return D[i];
            var rest = head * B[i];
            var delta = D[i] - rest;
            return (rest + delta * (limit / Mathf.Sqrt(limit * limit + delta.sqrMagnitude))).normalized;
        }

        /// <summary>A direction of the modelled hair as it hangs now.</summary>
        internal Vector3 Hung(in Vector3 v) => new Vector3(
            _uprightX.x * v.x + _uprightY.x * v.y + _uprightZ.x * v.z,
            _uprightX.y * v.x + _uprightY.y * v.y + _uprightZ.y * v.z,
            _uprightX.z * v.x + _uprightY.z * v.y + _uprightZ.z * v.z);

        private Vector3 Root(int c) => _frameP[2] + _frameQ[2] * (_root[c] * Scale);

        /// <summary>For a report: where a chain hangs from, and a part of the body with how thick it is at each end, as they stand now.</summary>
        internal Vector3 RootNow(int c) => Root(c);
        internal (Vector3 a, Vector3 b, float thickA, float thickB) BodyNow(int c) => (_a0[c], _b0[c], _thickA[c] * Scale, _thickB[c] * Scale);

        /// <summary>Head and trunk at a moment of the frame.</summary>
        private void Frames(float f)
        {
            for (var k = 0; k < 3; k++)
            {
                _frameP[k] = Vector3.LerpUnclamped(_frameP0[k], _frameP1[k], f);
                var q = _frameQ[k] = Blend(_frameQ0[k], _frameQ1[k], f);
                _frameZ[k] = q * Vector3.forward;
                _frameX[k] = q * Vector3.right;
                _frameY[k] = q * Vector3.up;
            }

            var up = _frameQ[2] * Vector3.up;
            // Upside down there is no shortest way to stand the head up: it keeps the last one.
            if (up.y > -0.97f) Upright = Between(up, Vector3.up) * _frameQ[2];
            _uprightX = Upright * Vector3.right;
            _uprightY = Upright * Vector3.up;
            _uprightZ = Upright * Vector3.forward;
        }

        /// <summary>
        /// The air each point meets, once a frame. Wind and headway are never even: gusts reach each lock at its own time and
        /// run down it as a slow wave, quicker and wider the faster the air. Without it a steady run or glide would freeze the hair.
        /// <para>
        /// Those times are not drawn by lot: a gust crosses the head the way the air goes, a little aslant, and then goes down each
        /// lock, so neighbours swing one after the other. With a time of its own for each lock the fall on the back, whose locks hold
        /// on to each other, took the mean of them all, and leaned in the wind as one board. And the ends meet more of the wind than
        /// what hangs in the lee of the head and of the back: the fall bends on its way down, and its ends are what moves the most.
        /// </para>
        /// </summary>
        private void Breathe(float dt, Vector3 headway)
        {
            var flow = Air - headway;
            var speed = flow.magnitude;
            _speed += (speed - _speed) * (1f - Mathf.Exp(-6f * dt));
            var turning = dt > 1e-5f ? Quaternion.Angle(_frameQ0[2], _frameQ1[2]) / dt / 150f : 0f;
            var fore = _frameQ1[1] * Vector3.forward;
            var lean = Mathf.SmoothStep(0f, 1f, (-fore.y - LeanFrom) / (LeanAt - LeanFrom));
            _lean += (lean - _lean) * (1f - Mathf.Exp(-5f * dt));
            var loose = Mathf.SmoothStep(0f, 1f, (Mathf.Max(_speed, turning) - LooseFrom) / (LooseAt - LooseFrom));
            var pressed = Mathf.SmoothStep(0f, 1f, (-Vector3.Dot(flow, fore) - PressedFrom) / (PressedAt - PressedFrom)) * Mathf.Clamp01(1f - 2f * _lean);
            loose *= 1f - pressed;
            _loose += (loose - _loose) * (1f - Mathf.Exp(-(loose > _loose ? LetGo : Mathf.Lerp(LieDown, LetGo, pressed)) * dt));
            for (var i = 0; i < Points; i++) _gone[i] = _loose * _frees[i];
            var quick = Mathf.Min(_speed, 12f);
            _clockA = Mathf.Repeat(_clockA + dt * (2.6f + 1.35f * quick), 2f * Mathf.PI);
            _clockB = Mathf.Repeat(_clockB + dt * (1.9f + 0.97f * quick), 2f * Mathf.PI);
            _clockC = Mathf.Repeat(_clockC + dt * SlowRate, 2f * Mathf.PI);
            var aside = new Vector3(flow.z, 0f, -flow.x);
            var level = aside.magnitude;
            aside = level > 1e-3f ? aside / level : Vector3.right;
            var wide = 0.17f * quick * Mathf.Min(1f, level / (speed + 1e-3f) * 1.4f);
            var ahead = new Vector3(-aside.z, 0f, aside.x);
            var plays = Plays / (1f + PlaysLess * quick);
            // How late the air is at a root, in radians for each metre from the joint of the head. Still air goes no way, and has no gusts.
            var goes = flow / Mathf.Max(speed, 0.3f);
            var late = new Vector3(goes.x * LateAlong + goes.z * LateAcross, goes.y * LateAlong, goes.z * LateAlong - goes.x * LateAcross) / Scale;
            float slowCos = Mathf.Cos(SlowLag), slowSin = Mathf.Sin(SlowLag), quickCos = Mathf.Cos(QuickLag), quickSin = Mathf.Sin(QuickLag);
            for (var c = 0; c < Chains; c++)
            {
                var phase = Vector3.Dot(Root(c) - _frameP[2], late);
                // Two waves across the air, 0.62 and 0.5 of a radian later at each joint, and two gusts along it, later at each joint
                // as well: turned from one joint to the next instead of asked of Sin.
                float a = _clockA - 1.3f * phase, b = _clockB - phase, g = _clockC - 0.6f * phase, q = _clockB - phase + 1.9f;
                float sa = wide * Mathf.Sin(a), ca = wide * Mathf.Cos(a), sb = 0.6f * wide * Mathf.Sin(b), cb = 0.6f * wide * Mathf.Cos(b);
                float sg = SlowGust * Mathf.Sin(g), cg = SlowGust * Mathf.Cos(g), sq = QuickGust * Mathf.Sin(q), cq = QuickGust * Mathf.Cos(q);
                for (int i = _first[c], end = i + _count[c]; i < end; i++)
                {
                    var down = _down[i];
                    var gust = (1f + sg + sq) * (1f + EndWind * down * down);
                    var ripple = RootRipple + EndRipple * down;
                    var play = ripple * plays * _gone[i];
                    ripple += play;
                    play *= PlaysAlong * sb;
                    ref var air = ref _breeze[i];
                    air.x = Air.x * gust + aside.x * sa * ripple + ahead.x * play;
                    air.y = Air.y * gust + sb * (RootRipple + EndRipple * down);
                    air.z = Air.z * gust + aside.z * sa * ripple + ahead.z * play;
                    (sa, ca) = (sa * 0.8138785f - ca * 0.5810352f, ca * 0.8138785f + sa * 0.5810352f);
                    (sb, cb) = (sb * 0.8775826f - cb * 0.4794255f, cb * 0.8775826f + sb * 0.4794255f);
                    (sg, cg) = (sg * slowCos - cg * slowSin, cg * slowCos + sg * slowSin);
                    (sq, cq) = (sq * quickCos - cq * quickSin, cq * quickCos + sq * quickSin);
                }
            }
        }

        /// <summary>Which parts of the body each lock can touch in this frame.</summary>
        private void Survey(float dt, float further = 0f)
        {
            for (var b = 0; b < _bodies; b++)
            {
                if (_held[b] <= 0f) continue;
                var r = Vector3.one * (Mathf.Max(_thickA[b], _thickB[b]) + Coat) * Scale;
                _low[b] = Vector3.Min(Vector3.Min(_a0[b], _b0[b]), Vector3.Min(_a1[b], _b1[b])) - r;
                _high[b] = Vector3.Max(Vector3.Max(_a0[b], _b0[b]), Vector3.Max(_a1[b], _b1[b])) + r;
            }

            for (var c = 0; c < Chains; c++)
            {
                Vector3 low = Root(c), high = low;
                var thick = 0f;
                var fast = 0f;
                for (int i = _first[c], end = i + _count[c]; i < end; i++)
                {
                    ref var x = ref X[i];
                    ref var v = ref _v[i];
                    var speed = v.x * v.x + v.y * v.y + v.z * v.z;
                    if (speed > fast) fast = speed;
                    if (x.x < low.x) low.x = x.x; else if (x.x > high.x) high.x = x.x;
                    if (x.y < low.y) low.y = x.y; else if (x.y > high.y) high.y = x.y;
                    if (x.z < low.z) low.z = x.z; else if (x.z > high.z) high.z = x.z;
                    if (_thick[i] > thick) thick = _thick[i];
                }

                // What it may cover until the end of the frame.
                var margin = Vector3.one * (0.08f + thick * Scale + Mathf.Sqrt(fast) * dt + further);
                low = Vector3.Min(low, low + _frameP1[2] - _frameP0[2]) - margin;
                high = Vector3.Max(high, high + _frameP1[2] - _frameP0[2]) + margin;
                var back = Hangs(Where[c]);
                var count = 0;
                for (var b = 0; b < _bodies; b++)
                {
                    if (_held[b] <= 0f || _gear[b] && !back || _cloth[b] && !Meets(b, Where[c])) continue;
                    ref var from = ref _low[b];
                    ref var to = ref _high[b];
                    if (from.x > high.x || from.y > high.y || from.z > high.z || to.x < low.x || to.y < low.y || to.z < low.z) continue;
                    _near[c * _bodies + count++] = b;
                }

                _nearCount[c] = count;
            }
        }

        /// <summary>
        /// Whether a lock can come to a spot of the clothes: the ones before the shoulders lie on the front, the long ones on the
        /// back. Over the shoulders the long ones have the capsule of the bone, and a ball right above it would fight with it.
        /// </summary>
        private bool Meets(int cloth, Place where) =>
            where == Place.Front ? _faces[cloth] > -0.35f : Hangs(where) && _faces[cloth] < -0.5f;

        private static float Pull(Place where) => where == Place.Tail ? Gravity * TailWeight : Gravity;

        /// <summary>Whether a lock hangs behind: the arms push it back, the shield closes over it, and it never goes before the trunk.</summary>
        private static bool Hangs(Place where) => where == Place.Back || where == Place.Nape || where == Place.Tail;

        // ---------------------------------------------------------------- one step

        private void Step(float h, float frame, float f)
        {
            Forces();
            Frames(f);
            for (var b = 0; b < _bodies; b++)
            {
                if (_held[b] <= 0f) continue;
                _at[b] = Vector3.LerpUnclamped(_a0[b], _a1[b], f);
                _along[b] = Vector3.LerpUnclamped(_b0[b], _b1[b], f) - _at[b];
                var square = _along[b].sqrMagnitude;
                _inverse[b] = square > 1e-9f ? 1f / square : 0f;
            }

            if (_discOn > 0f)
            {
                _disc = Vector3.LerpUnclamped(_disc0, _disc1, f);
                _discOut = Vector3.LerpUnclamped(_discOut0, _discOut1, f).normalized;
            }

            var dry = 1f - 0.6f * Wet;
            var calming = Calming * (1f + 0.9f * Wet);
            for (var c = 0; c < Chains; c++)
            {
                var root = Root(c);
                var rootV = (root - _rootOld[c]) / h;
                var gained = rootV - _rootV[c];
                var tail = Where[c] == Place.Tail;
                var inertia = tail ? TailInertia : Inertia;
                var spared = gained * (1f - inertia);
                // A head that falls away leaves its hair behind, and the hair rises from it. In a jump of hers, which falls
                // at 22 m/s², the hair lost all its weight but a fifteenth: it floated level with her head, and from the
                // front showed as a bun on either side of it. A root that speeds up downward takes off no more than this.
                if (gained.y < 0f) spared.y = gained.y + Mathf.Min(-gained.y * inertia, FallSpared * h);
                _rootV[c] = rootV;
                var front = Where[c] == Place.Front;
                for (int i = _first[c], end = i + _count[c]; i < end; i++)
                {
                    ref var speed = ref _v[i];
                    ref var at = ref X[i];
                    ref var force = ref _a[i];
                    ref var air = ref _breeze[i];
                    float vx = speed.x + spared.x, vy = speed.y + spared.y, vz = speed.z + spared.z;
                    float ax = force.x, ay = force.y, az = force.z, wx = air.x, wy = air.y, wz = air.z;
                    // What lies on the chest rubs on it.
                    float drag, settle = front ? 1.8f * (1f - Slides * _gone[i]) * calming : tail ? calming * (TailCalming / Calming) : calming;
                    var under = Water > at.y ? Mathf.Clamp01((Water - at.y) * 20f) : 0f;
                    if (under > 0f)
                    {
                        // In water a lock weighs nothing, drifts up and is slow to follow; the water sways it a little.
                        var still = new Vector3(Mathf.Sin(_clockC + c), 0f, Mathf.Cos(_clockC * 2f + c * 1.7f)) * 0.10f;
                        var blow = Vector3.LerpUnclamped(air, still, under);
                        var pull = force + (Hung(Weight(i)) * -Pull(Where[c]) + new Vector3(0f, 0.9f, 0f)) * under;
                        (ax, ay, az) = (pull.x, pull.y, pull.z);
                        (wx, wy, wz) = (blow.x, blow.y, blow.z);
                        var against = (blow - new Vector3(vx, vy, vz)).magnitude;
                        drag = Mathf.LerpUnclamped(_open[i] * dry * (Drag + FastDrag * against), 3.2f + 4.5f * against, under);
                        settle *= 1f - 0.8f * under;
                    }
                    else
                    {
                        float ox = wx - vx, oy = wy - vy, oz = wz - vz;
                        drag = _open[i] * dry * (Drag + FastDrag * Mathf.Sqrt(ox * ox + oy * oy + oz * oz));
                        if (oy * drag > MostLift) wy = vy + MostLift / drag;
                    }

                    var slowed = 1f / (1f + (drag + settle) * h);
                    speed.x = (vx + (ax + wx * drag + rootV.x * settle) * h) * slowed;
                    speed.y = (vy + (ay + wy * drag + rootV.y * settle) * h) * slowed;
                    speed.z = (vz + (az + wz * drag + rootV.z * settle) * h) * slowed;
                    _old[i] = at;
                    at.x += speed.x * h;
                    at.y += speed.y * h;
                    at.z += speed.z * h;
                }

                Tighten(c, root);
                _rootOld[c] = root;
            }

            Sheets(h);
            for (var c = 0; c < Chains; c++) Fit(c, h, frame);
        }

        /// <summary>What pulls a point: the force that holds the modelled shape, or its plain weight once it has let go of it.</summary>
        private Vector3 Weight(int i)
        {
            if (!_slackens[i] || _loose < 1e-4f) return _weight[i];
            return Vector3.LerpUnclamped(_weight[i], Vector3.LerpUnclamped(_slackWeight[i], Vector3.down, _lean * _frees[i]), _loose);
        }

        /// <summary>Weight, stiffness and the agreement between neighbours, from the shape at the start of the step.</summary>
        private void Forces()
        {
            for (var c = 0; c < Chains; c++)
            {
                int first = _first[c], n = _count[c];
                var pulls = Pull(Where[c]);
                for (var i = first; i < first + n; i++) _a[i] = Hung(Weight(i)) * pulls;
                for (var k = 0; k < n; k++)
                {
                    var i = first + k;
                    ref var way = ref D[i];
                    ref var straight = ref _straight[i];
                    ref var own = ref _a[i];
                    // A springy rod: what bends it here pushes back on the stretch above, so nothing is gained from it.
                    var stiff = _len[i] * Scale * _bend[i] * (1f - Softer * _gone[i]);
                    float fx = (way.x - straight.x) * stiff, fy = (way.y - straight.y) * stiff, fz = (way.z - straight.z) * stiff;
                    // The pull the stretch bears at rest is taken here and not left to Tighten, which would bring the points back
                    // a hair's breadth off: at rest nothing moves at all.
                    var pull = _tension[i];
                    own.x -= fx + way.x * pull;
                    own.y -= fy + way.y * pull;
                    own.z -= fz + way.z * pull;
                    if (k == 0) continue;
                    ref var above = ref _a[i - 1];
                    ref var v = ref _v[i];
                    ref var w = ref _v[i - 1];
                    var ratio = _len[i] / _len[i - 1];
                    float rx = (w.x - v.x) * Smoothing, ry = (w.y - v.y) * Smoothing, rz = (w.z - v.z) * Smoothing;
                    above.x += fx * (1f + ratio) + way.x * pull - rx;
                    above.y += fy * (1f + ratio) + way.y * pull - ry;
                    above.z += fz * (1f + ratio) + way.z * pull - rz;
                    own.x += rx;
                    own.y += ry;
                    own.z += rz;
                    if (k == 1) continue;
                    ref var top = ref _a[i - 2];
                    top.x -= fx * ratio;
                    top.y -= fy * ratio;
                    top.z -= fz * ratio;
                }
            }
        }

        /// <summary>
        /// Takes the ropes back to their length, all their stretches at once: the tensions are one small linear system, solved
        /// exactly from end to end. The pull of the tip reaches the root in the same step, as in a whip, whatever the step.
        /// </summary>
        private void Tighten(int c, Vector3 root)
        {
            int first = _first[c], n = _count[c];
            float bx = root.x, by = root.y, bz = root.z;
            for (var k = 0; k < n; k++)
            {
                ref var x = ref X[first + k];
                float wx = x.x - bx, wy = x.y - by, wz = x.z - bz;
                var length = Mathf.Sqrt(wx * wx + wy * wy + wz * wz);
                ref var way = ref _n[k];
                if (length > 1e-6f) (way.x, way.y, way.z) = (wx / length, wy / length, wz / length);
                else way = D[first + k];
                _push[k] = length - _len[first + k] * Scale;
                _diagonal[k] = k == 0 ? 1f : 2f;
                (bx, by, bz) = (x.x, x.y, x.z);
            }

            for (var k = 1; k < n; k++)
            {
                ref var up = ref _n[k - 1];
                ref var own = ref _n[k];
                var side = -(up.x * own.x + up.y * own.y + up.z * own.z);
                var m = side / _diagonal[k - 1];
                _side[k - 1] = side;
                _diagonal[k] -= m * side;
                _push[k] -= m * _push[k - 1];
            }

            var next = 0f;
            for (var k = n - 1; k >= 0; k--)
            {
                var pull = (_push[k] - (k < n - 1 ? _side[k] * next : 0f)) / _diagonal[k];
                ref var x = ref X[first + k];
                ref var own = ref _n[k];
                float mx = -own.x * pull, my = -own.y * pull, mz = -own.z * pull;
                if (k < n - 1)
                {
                    ref var below = ref _n[k + 1];
                    mx += below.x * next;
                    my += below.y * next;
                    mz += below.z * next;
                }

                x.x += mx;
                x.y += my;
                x.z += mz;
                next = pull;
            }
        }

        /// <summary>Locks of one sheet neither pile up nor open a gap, and rub against each other.</summary>
        private void Sheets(float h)
        {
            var firm = 1f - Mathf.Exp(-60f * h);
            var soft = 1f - Mathf.Exp(-4f * h);
            var rub = 0.5f * (1f - Mathf.Exp(-2.2f * h)) * h;
            for (var p = 0; p < _pairs.Count; p++)
            {
                var (a, b, rest) = _pairs[p];
                rest *= Scale * (1f - 0.30f * Wet);
                var gap = X[b] - X[a];
                var length = gap.magnitude;
                if (length < 1e-5f) continue;
                float least = rest * 0.7f, most = rest * 1.45f + 0.004f * Scale;
                var off = length < least ? (length - least) * firm : length > most ? (length - most) * firm : 0f;
                off += (length - rest) * soft;
                var move = gap * (0.5f * off / length) + (_v[b] - _v[a]) * rub;
                X[a] += move;
                X[b] -= move;
            }
        }

        /// <summary>
        /// From the root to the tip: each stretch within the bend its hair allows, on its own side of the body, out of the body,
        /// and exactly as long as it is. Then the speed that took it there, without what the body pushed.
        /// </summary>
        private void Fit(int c, float h, float frame)
        {
            var root = Root(c);
            var before = root;
            var turn = _frameQ[2];
            var rootV = _frameV[2];
            var stop = 1f - Mathf.Exp(-45f * h);
            var slips = Mathf.Exp(-7f * h);
            var reach = Fastest * h;
            var heavy = 1f - Mathf.Exp(-Heaviness * h * (Where[c] == Place.Front ? 1.4f : 1f));
            int near = c * _bodies, count = _nearCount[c];
            bool back = Hangs(Where[c]), front = Where[c] == Place.Front;
            var tied = _first[c];
            if (Where[c] == Place.Tail)
                for (var end = tied + _count[c]; tied < end - 1 && (tied == _first[c] || _down[tied] <= Held); tied++)
                {
                    // It goes with the head, like the skull under it.
                    D[tied] = _straight[tied] = turn * B[tied];
                    before += D[tied] * (_len[tied] * Scale);
                    X[tied] = before;
                    _v[tied] = (before - _old[tied]) / h;
                    _touched[tied] = false;
                }

            // Under a hat what is left of the tail swings below the brim, never through it: the lid is where the hat lets go of it.
            var lidded = Held > 0f && Where[c] == Place.Tail;
            Vector3 lid = before, up = turn * Vector3.up;
            for (int i = tied, end = _first[c] + _count[c]; i < end; i++)
            {
                // By hand and not with vectors, as in Clear: every point goes through here in every step.
                var length = _len[i] * Scale;
                ref var x = ref X[i];
                var gone = _gone[i];
                var bone = _slackens[i] && _loose >= 1e-4f ? Vector3.LerpUnclamped(B[i], Vector3.LerpUnclamped(_slack[i], _free[i], _lean * _frees[i]), _loose).normalized : B[i];
                ref var old = ref _old[i];
                float tx = 2f * (turn.y * bone.z - turn.z * bone.y), ty = 2f * (turn.z * bone.x - turn.x * bone.z), tz = 2f * (turn.x * bone.y - turn.y * bone.x);
                float rx = bone.x + turn.w * tx + turn.y * tz - turn.z * ty,
                      ry = bone.y + turn.w * ty + turn.z * tx - turn.x * tz,
                      rz = bone.z + turn.w * tz + turn.x * ty - turn.y * tx;
                float dx = x.x - before.x, dy = x.y - before.y, dz = x.z - before.z;
                var size = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                if (size > 1e-6f) (dx, dy, dz) = (dx / size, dy / size, dz / size);
                else (dx, dy, dz) = (rx, ry, rz);
                var cos = rx * dx + ry * dy + rz * dz;
                var cone = _cone[i] + (_coneFree[i] - _cone[i]) * gone;
                if (cos < cone)
                {
                    float ox = dx - rx * cos, oy = dy - ry * cos, oz = dz - rz * cos;
                    size = Mathf.Sqrt(ox * ox + oy * oy + oz * oz);
                    if (size > 1e-5f)
                    {
                        // It gives a little past the limit: a hard stop would crack the tip like a whip.
                        var wide = Mathf.Sqrt(1f - cone * cone) / size;
                        var most = cos < 0.6f ? 0.9f : stop;
                        dx += (rx * cone + ox * wide - dx) * most;
                        dy += (ry * cone + oy * wide - dy) * most;
                        dz += (rz * cone + oz * wide - dz) * most;
                        size = 1f / Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                        (dx, dy, dz) = (dx * size, dy * size, dz * size);
                    }
                }

                var rest = new Vector3(rx, ry, rz);
                var way = new Vector3(dx, dy, dz);
                var p = new Vector3(before.x + dx * length, before.y + dy * length, before.z + dz * length);
                // In water it floats, and trails along the swimmer's back.
                var lifted = x.y > Water ? Heavy(i, root, p, heavy) : p;
                // No faster than hair goes, seen from the head.
                float hx = lifted.x - old.x - rootV.x * h, hy = lifted.y - old.y - rootV.y * h, hz = lifted.z - old.z - rootV.z * h;
                var hop = hx * hx + hy * hy + hz * hz;
                if (hop > reach * reach || lifted != p)
                {
                    if (hop > reach * reach) lifted = old + rootV * h + new Vector3(hx, hy, hz) * (reach / Mathf.Sqrt(hop));
                    way = Towards(lifted - before, rest);
                    p = before + way * length;
                }

                if (lidded)
                {
                    var over = Vector3.Dot(p - lid, up);
                    if (over > 0f)
                    {
                        way = Towards(p - up * over - before, rest);
                        p = before + way * length;
                    }
                }

                _touched[i] = false;
                // What an arm moves it by is not a speed: it would fly on after the arm has gone.
                var aside = Vector3.zero;
                var lean = Vector3.zero;
                var lead = float.NegativeInfinity;
                for (var pass = 0; pass < 3; pass++)
                {
                    if (!Clear(i, before, ref p, near, count, back, front, ref aside, ref lean, ref lead, h, frame)) break;
                    way = Towards(p - before, rest);
                    p = before + way * length;
                }

                X[i] = p;
                D[i] = way;
                _straight[i] = rest;
                turn = Between(rest, way) * turn;
                before = p;

                var v = (p - aside - _old[i]) / h;
                if (_touched[i])
                {
                    // Pushed out, it goes with the skin and no faster, and drags along it. An arm that swings into the
                    // hair moves it aside without throwing it.
                    var slide = rootV + Vector3.ClampMagnitude(_slide[i] - rootV, 1.2f);
                    var slip = v - slide;
                    var away = Vector3.Dot(slip, _touch[i]);
                    slip -= _touch[i] * away;
                    v = slide + slip * slips + _touch[i] * Mathf.Clamp(away, -Nearing(0f), 0.35f);
                }

                var wild = v - rootV;
                if (lead > float.NegativeInfinity)
                {
                    // It leans on the arm, and does not press on into it.
                    var into = Vector3.Dot(wild, lean) - lead;
                    if (into < 0f) wild -= lean * into;
                    v = rootV + wild;
                }

                var fast = wild.sqrMagnitude;
                if (fast > Fastest * Fastest) v = rootV + wild * (Fastest / Mathf.Sqrt(fast));
                _v[i] = v;
            }
        }

        /// <summary>Keeps a point on its own side of the body.</summary>
        private void Hold(int i, ref Vector3 p, Vector3 from, Vector3[] axes, int k, float t, float sign, float least, float h, ref bool moved)
        {
            ref var a = ref axes[k];
            ref var b = ref axes[k + 1];
            float x = a.x + (b.x - a.x) * t, y = a.y + (b.y - a.y) * t, z = a.z + (b.z - a.z) * t;
            var size = Mathf.Sqrt(x * x + y * y + z * z) * sign;
            var lacks = least * Scale - (from.x * x + from.y * y + from.z * z) / size;
            if (!(lacks > 0f)) return;
            var n = new Vector3(x / size, y / size, z / size);
            var goes = Vector3.LerpUnclamped(_frameV[k], _frameV[k + 1], t);
            lacks -= Sink(i, p, n, goes, lacks, h);
            Touch(i, n, goes);
            if (lacks < 1e-6f) return;
            p += n * lacks;
            moved = true;
        }

        /// <summary>How fast a point may still go in, this deep: a steady brake that lets go little by little below the speed of Slow.</summary>
        private float Nearing(float deep) => Mathf.Sqrt(2f * Braking * Mathf.Max(0f, Softness * Scale - deep) + Slow * Slow) - Slow;

        /// <summary>How much of the depth a point has reached it may keep: it slows down as it sinks, and never passes the limit.</summary>
        private float Sink(int i, in Vector3 p, in Vector3 n, in Vector3 goes, float deep, float h)
        {
            ref var old = ref _old[i];
            var closing = -((p.x - old.x - goes.x * h) * n.x + (p.y - old.y - goes.y * h) * n.y + (p.z - old.z - goes.z * h) * n.z);
            var most = Softness * Scale;
            var was = deep - closing;
            return Mathf.Clamp(was + Mathf.Min(closing, Nearing(was) * h), 0f, most);
        }

        /// <summary>
        /// A front lock whose joint above lies before a forearm hangs over it: sent behind the arm, or straight out of it, the next joint
        /// came to the one above and fell back into the arm once the stretch had its length again. It goes round, down the front.
        /// </summary>
        /// <param name="off">From the middle of the arm to the point.</param>
        private void Drape(int i, in Vector3 before, in Vector3 p, in Vector3 off, in Vector3 arm, float need, ref Vector3 way, ref float gap)
        {
            var above = before - p + off;
            var slant = Vector3.Dot(above, arm);
            above -= arm * slant;
            var far = above.magnitude;
            if (far < need * 0.6f) return;
            var u = above / far;
            var over = Mathf.SmoothStep(0f, 1f, Vector3.Dot(u, _frameZ[1]) * 3f) * Mathf.SmoothStep(0f, 1f, (need * 0.8f - off.magnitude) / (need * 0.2f));
            if (over <= 0f) return;
            // Where the length of the stretch, as it lies across the arm, meets the skin of it.
            var length = _len[i] * Scale;
            var across = length * length - slant * slant;
            var a = (need * need + far * far - across) / (2f * far);
            var round = need * need - a * a;
            if (across <= 0f || round <= 0f) return;
            var w = Vector3.Cross(arm, u);
            if (Vector3.Dot(w, _frameY[1]) > 0f) w = -w;
            var give = Vector3.LerpUnclamped(way * gap, u * a + w * Mathf.Sqrt(round) - off, over);
            gap = give.magnitude;
            way = Towards(give, way);
        }

        /// <summary>Takes a point out of whatever it is in; false when it was in nothing.</summary>
        private bool Clear(int i, in Vector3 before, ref Vector3 p, int near, int count, bool back, bool front, ref Vector3 aside, ref Vector3 lean, ref float lead, float h, float frame)
        {
            var moved = false;
            var level = _level[i];
            var k = level < 1f ? 0 : 1;
            var t = level - k;
            var axis = Vector3.LerpUnclamped(_frameP[k], _frameP[k + 1], t);
            var side = p - axis;
            if (_aheadMin[i] > -9f)
            {
                var least = _aheadMin[i];
                if (_wall[i] > 0f)
                {
                    // The arms hang from the chest, whatever the hips do under it.
                    ref var chest = ref _frameP[1];
                    ref var across = ref _frameX[1];
                    var beside = Mathf.Abs((p.x - chest.x) * across.x + (p.y - chest.y) * across.y + (p.z - chest.z) * across.z) / Scale - WallFrom;
                    if (beside > 0f)
                    {
                        var wall = (BehindArm + Coat) * _wall[i] * Mathf.SmoothStep(0f, 1f, beside / WallOver);
                        ref var ahead = ref _frameZ[1];
                        var lacks = wall * Scale + (p.x - chest.x) * ahead.x + (p.y - chest.y) * ahead.y + (p.z - chest.z) * ahead.z;
                        if (lacks > 0f)
                        {
                            var n = -ahead;
                            lacks -= Sink(i, p, n, _frameV[1], lacks, h);
                            Touch(i, n, _frameV[1]);
                            if (lacks > 1e-6f)
                            {
                                p += n * lacks;
                                side = p - axis;
                                moved = true;
                            }
                        }
                    }
                }

                Hold(i, ref p, side, _frameZ, k, t, _aheadSign[i], least, h, ref moved);
            }

            if (_asideMin[i] > -9f) Hold(i, ref p, side, _frameX, k, t, _asideSign[i], _asideMin[i], h, ref moved);

            if (_lowest[i] > -9f)
            {
                // A fringe is cut to end above the eyes: it lifts and sways, and never comes down over them.
                ref var up = ref _frameY[2];
                var lacks = _lowest[i] * Scale - ((p.x - _frameP[2].x) * up.x + (p.y - _frameP[2].y) * up.y + (p.z - _frameP[2].z) * up.z);
                if (lacks > 0f)
                {
                    p += up * lacks;
                    Touch(i, up, _frameV[2]);
                    moved = true;
                }
            }

            var given = i * _bodies;
            for (var j = 0; j < count; j++)
            {
                var c = _near[near + j];
                // By hand and not with vectors: this is most of the cost of the hair.
                ref var at = ref _at[c];
                ref var along = ref _along[c];
                float qx = p.x - at.x, qy = p.y - at.y, qz = p.z - at.z;
                var s = (qx * along.x + qy * along.y + qz * along.z) * _inverse[c];
                if (s < 0f) s = 0f;
                else if (s > 1f) s = 1f;
                qx -= along.x * s;
                qy -= along.y * s;
                qz -= along.z * s;
                var need = (_thickA[c] + (_thickB[c] - _thickA[c]) * s + _thick[i]) * Scale - _given[given + c];
                need += _yield[i] * Scale;
                if (_dressed[c]) need += Coat * Scale;
                if (_gear[c]) need *= _held[c];
                var square = qx * qx + qy * qy + qz * qz;
                if (need <= 0f || square >= need * need) continue;
                var distance = Mathf.Sqrt(square);
                var n = distance > 1e-5f ? new Vector3(qx / distance, qy / distance, qz / distance) : _frameZ[1] * (back ? -1f : 1f);
                // Between the gear and the back there is room for a lock: only the outer side holds it.
                if (_gear[c] && Vector3.Dot(n, _out[c]) < 0f) continue;
                var goes = Vector3.LerpUnclamped(_a1[c] - _a0[c], _b1[c] - _b0[c], s) / frame;
                if (_kind[c] == Limb.Forearm || _kind[c] == Limb.Arm && back)
                {
                    // An arm swung into the hair would toss it, or pin it to the back. A lock caught before the arm slips behind it,
                    // the long ones at the front to the chest and the others out of the way; whatever else the arm meets, it moves aside
                    // no faster than hair goes.
                    var ahead = Vector3.Dot(n, _frameZ[1]);
                    var way = n;
                    var gap = need - distance;
                    if (ahead > 0.25f)
                    {
                        // Turned over to the other side of the arm, little by little as it lies more before it.
                        way = Towards(n - _frameZ[1] * (2f * ahead * Mathf.SmoothStep(0f, 1f, (ahead - 0.25f) * 2f)), n);
                        var lies = Vector3.Dot(n, way) * distance;
                        gap = Mathf.Sqrt(lies * lies + need * need - square) - lies;
                    }
                    else if (back)
                    {
                        // Between the arm and the trunk the lock was pinned, and came out from under the sleeve: it leaves toward the back
                        // and lies over the arm. From an arm that swings, not from one that hangs: a lock that only leaned on it was sent
                        // backward all the same, and jerked a millimetre whenever the head turned.
                        var swings = Mathf.SmoothStep(0f, 1f, ((goes - _frameV[1]).magnitude - SwingFrom) / SwingOver);
                        if (swings > 0f)
                        {
                            var to = axis - new Vector3(p.x - qx, p.y - qy, p.z - qz);
                            to -= _frameY[1] * Vector3.Dot(to, _frameY[1]);
                            var far = to.magnitude;
                            var pinned = far > 1e-4f ? Vector3.Dot(n, to) / far : 0f;
                            if (pinned > 0.2f)
                            {
                                way = Towards(n - _frameZ[1] * (1.6f * swings * Mathf.SmoothStep(0f, 1f, (pinned - 0.2f) * 2.5f)), n);
                                var lies = Vector3.Dot(n, way) * distance;
                                gap = Mathf.Sqrt(lies * lies + need * need - square) - lies;
                            }
                        }
                    }

                    if (!back && c > 0 && _kind[c] == Limb.Forearm && _kind[c - 1] == Limb.Arm)
                    {
                        // In the crook of the elbow the upper arm lies behind: a lock sent there came back, and stayed between the two.
                        var crook = Mathf.SmoothStep(0f, 1f, (0.6f - s) * 4f);
                        var upper = _along[c - 1] * -Mathf.Sqrt(_inverse[c - 1]);
                        var into = Vector3.Dot(way, upper) * crook;
                        if (into > 0f)
                        {
                            way = Towards(way - upper * into, n);
                            var lies = Vector3.Dot(n, way) * distance;
                            gap = Mathf.Sqrt(lies * lies + need * need - square) - lies;
                        }
                    }

                    if (!back && distance < need * 0.8f) Drape(i, before, p, new Vector3(qx, qy, qz), along * Mathf.Sqrt(_inverse[c]), need, ref way, ref gap);
                    var kept = Sink(i, p, way, goes, gap, h);
                    var give = way * (gap - kept);
                    // An arm that moves slowly takes the lock along. Of two that touch it, the one that holds it the most counts.
                    var takes = Mathf.Min(Vector3.Dot(goes - _frameV[2], way), 0.3f) - Nearing(kept);
                    if (takes > lead)
                    {
                        lead = takes;
                        lean = way;
                    }

                    var size = give.magnitude;
                    var most = (back ? ArmPush : ArmSlip) * h - aside.magnitude;
                    if (most <= 0f || size < 1e-6f) continue;
                    if (size > most) give *= most / size;
                    p += give;
                    aside += give;
                    moved = true;
                    continue;
                }

                var lacks = need - distance;
                if (_cloth[c])
                {
                    // Whatever is beside the ball or behind it leaves by the outer side: arms that go up pull the cloth past a lock.
                    // That is, what the cloth sweeps past and what has gone into it. Where the clothes stand out a lock hangs beside
                    // them and leans on the side of a ball: sent to the front from the first touch, it was thrown three millimetres
                    // in one step whenever the head turned.
                    var turns = s > 0f ? 1f : Mathf.InverseLerp(0.45f, 0f, Vector3.Dot(n, _out[c]));
                    if (turns > 0f)
                    {
                        var sunk = Mathf.SmoothStep(0f, 1f, (lacks - _yield[i] * Scale) / (ClothDeep * Scale));
                        var swept = Mathf.SmoothStep(0f, 1f, (((p - _old[i]) / h - goes).magnitude - SweepFrom) / SweepOver);
                        turns = turns * turns * (3f - 2f * turns) * Mathf.Max(sunk, swept);
                    }

                    if (turns > 0f)
                    {
                        n = Vector3.LerpUnclamped(n, _out[c], turns).normalized;
                        var lies = qx * n.x + qy * n.y + qz * n.z;
                        lacks = Mathf.Sqrt(need * need - square + lies * lies) - lies + turns * s * _behind[c] * Scale;
                        // From far behind it comes out in a few steps and not in one, which would throw it.
                        lacks = Mathf.Min(lacks, Mathf.Max(need - distance, 0f) + ClothPush * h);
                    }
                }

                lacks -= Sink(i, p, n, goes, lacks, h);
                Touch(i, n, goes);
                if (lacks < 1e-6f) continue;
                p += n * lacks;
                moved = true;
                // Between an arm and the body: what the arm pushed and the body gave back was no move at all.
                var undone = Vector3.Dot(aside, n);
                if (undone < 0f) aside -= n * Mathf.Max(undone, -lacks);
            }

            if (back && _discOn > 0f)
            {
                var q = p - _disc;
                var stands = Vector3.Dot(q, _discOut);
                var r = Mathf.Sqrt(Mathf.Max(0f, q.sqrMagnitude - stands * stands));
                var rim = _discRim * Scale;
                // Behind the boards, and round the rim a little beyond it: the stretch that comes in over the edge would cut it.
                var most = -(_discInside + _thick[i]) * Scale + Mathf.Max(0f, r - rim) * 1.2f + (1f - _discOn) * 0.12f * Scale;
                if (stands > most && stands < 0.2f * Scale && r < rim + 0.06f * Scale)
                {
                    var goes = (_disc1 - _disc0) / frame;
                    var lacks = stands - most;
                    Touch(i, -_discOut, goes);
                    if (lacks > 1e-6f)
                    {
                        p -= _discOut * lacks;
                        moved = true;
                    }
                }
            }

            if (HasGround)
            {
                var low = _thick[i] * Scale - Vector3.Dot(p - Ground, GroundUp);
                if (low > 0f)
                {
                    p += GroundUp * low;
                    Touch(i, GroundUp, Vector3.zero);
                    moved = true;
                }
            }

            return moved;
        }

        /// <summary>
        /// The further a lock is lifted from the way it hangs, the harder it is to lift: hair streams behind a runner, and does not
        /// stand up nor cross the face whatever he does.
        /// </summary>
        private Vector3 Heavy(int i, in Vector3 root, in Vector3 p, float firm)
        {
            float x = p.x - root.x, y = p.y - root.y, z = p.z - root.z;
            var length = Mathf.Sqrt(x * x + y * y + z * z);
            var hang = Hung(_hang[i]);
            var along = x * hang.x + y * hang.y + z * hang.z;
            var lift = _lift[i] + (_liftFree[i] - _lift[i]) * _gone[i];
            if (along >= lift * length) return p;
            var line = new Vector3(x, y, z);
            var off = line - hang * along;
            var size = off.magnitude;
            if (size < 1e-4f * length) return p;
            var least = hang * (lift * length) + off * (Mathf.Sqrt(1f - lift * lift) * length / size);
            return p + (least - line) * firm;
        }

        private void Touch(int i, Vector3 n, Vector3 goes)
        {
            _touched[i] = true;
            _touch[i] = n;
            _slide[i] = goes;
        }

        // ---------------------------------------------------------------- measuring it

        /// <summary>How deep a point, without its thickness, is in the body, beyond what the model itself takes.</summary>
        internal float Deepest(bool arms, out int body, out int point)
        {
            var worst = 0f;
            body = point = -1;
            for (var i = 0; i < Points; i++)
            for (var c = 0; c < _bodies; c++)
            {
                if (_gear[c] || arms != (_kind[c] != Limb.Body)) continue;
                var deep = Inside(i, X[i], c, _a0[c], _b0[c] - _a0[c], out _) - Mathf.Max(_thick[i] * Scale, _given[i * _bodies + c]);
                if (deep > worst) (worst, body, point) = (deep, c, i);
            }

            return worst;
        }

        internal float Stray()
        {
            var worst = 0f;
            for (var c = 0; c < Chains; c++)
            {
                var p = Root(c);
                var last = _first[c] + _count[c] - 1;
                for (var i = _first[c]; i <= last; i++) p += Upright * B[i] * (_len[i] * Scale);
                worst = Mathf.Max(worst, (X[last] - p).magnitude);
            }

            return worst;
        }

        // ---------------------------------------------------------------- arithmetic

        private static float Square(float x) => x * x;

        private static void Grow<T>(ref T[] array, int size) => System.Array.Resize(ref array, size);

        private static Vector3 Towards(Vector3 v, Vector3 otherwise)
        {
            var m = v.magnitude;
            return m > 1e-6f ? v / m : otherwise;
        }

        /// <summary>The shortest turn from one direction to another, both of length one.</summary>
        internal static Quaternion Between(Vector3 a, Vector3 b)
        {
            var w = 1f + a.x * b.x + a.y * b.y + a.z * b.z;
            if (w < 1e-4f)
            {
                // Opposite: about anything square to it.
                var side = Mathf.Abs(a.x) < 0.7f ? new Vector3(0f, a.z, -a.y) : new Vector3(-a.z, 0f, a.x);
                side = side.normalized;
                return new Quaternion(side.x, side.y, side.z, 0f);
            }

            float x = a.y * b.z - a.z * b.y, y = a.z * b.x - a.x * b.z, z = a.x * b.y - a.y * b.x;
            var m = 1f / Mathf.Sqrt(x * x + y * y + z * z + w * w);
            return new Quaternion(x * m, y * m, z * m, w * m);
        }

        /// <summary>From one turn to another the short way, a share of it.</summary>
        private static Quaternion Blend(Quaternion a, Quaternion b, float t)
        {
            var s = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f ? -t : t;
            var r = 1f - t;
            float x = a.x * r + b.x * s, y = a.y * r + b.y * s, z = a.z * r + b.z * s, w = a.w * r + b.w * s;
            var m = 1f / Mathf.Sqrt(x * x + y * y + z * z + w * w);
            return new Quaternion(x * m, y * m, z * m, w * m);
        }
    }
}
