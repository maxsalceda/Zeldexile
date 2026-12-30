using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The scarecrow of a field. A stick, a fist or an arrow only shakes it, and now and then it lets go of the moon rust
    /// somebody hid in the straw. A blade cuts it to pieces; days later there is another in its place, never the same.
    /// </summary>
    internal sealed class Scarecrow : MonoBehaviour
    {
        internal static readonly List<Scarecrow> All = new List<Scarecrow>();
        /// <summary>Nobody sees it being set up: this far away, or out of sight and not at hand (m).</summary>
        private const float Away = 48f, Behind = 16f;
        private const string Rust = "lasca_ferrugem";

        internal ScarecrowState State { get; private set; }
        internal ScarecrowLook Look { get; private set; }
        internal CapsuleCollider Solid { get; private set; }
        /// <summary>How far the post leans from its rest, in degrees.</summary>
        internal float Lean => _joints[0].Angle.magnitude;

        /// <summary>A part that swings from another: a weight on a spring, dragged by what it hangs from.</summary>
        private sealed class Joint
        {
            internal ScarecrowJoint Kind;
            internal Transform Body;
            internal int Parent;
            internal Quaternion Rest = Quaternion.identity;
            /// <summary>Turns per second, how soon it stops, how much it lags behind its parent and its limit in degrees.</summary>
            internal float Beat, Drag, Lag, Most;
            /// <summary>1: hangs straight down whatever its parent does.</summary>
            internal float Plumb;
            internal Vector3 Angle, Speed, Pull, Sum;
        }

        private sealed class Made
        {
            internal List<ScarecrowPart> Parts, Pieces;
            internal StylizedTree.Builder Remains;
        }

        private readonly List<Joint> _joints = new List<Joint>();
        private readonly List<Object> _owned = new List<Object>();
        private readonly List<(Mesh mesh, ScarecrowJoint joint, Vector3 middle)> _pieces = new List<(Mesh, ScarecrowJoint, Vector3)>();
        private Task<Made> _making;
        private Made _made;
        private Transform _figure, _remains;
        private ParticleSystem _chaff;
        private float _look, _settle = 1f;
        private int _hits;

        // ------------------------------------------------------------------------------------------------ setting it up

        internal static void Place(Transform space, CampCraft.Block block)
        {
            var go = new GameObject("Espantalho");
            go.transform.SetParent(space, false);
            go.transform.localPosition = block.Centre - block.Turn * Vector3.up * (block.Size.y * 0.5f);
            go.transform.localRotation = block.Turn;
            go.transform.localScale = Vector3.one * (block.Size.y / block.Thing.Size.y);
            var one = go.AddComponent<Scarecrow>();
            one.State = new ScarecrowState(block.Thing.Look);
            go.AddComponent<ClosedToHands>();
            var post = one.Solid = go.AddComponent<CapsuleCollider>();
            post.center = Vector3.up * 0.95f;
            post.height = 1.96f;
            post.radius = 0.19f;
            one.Begin();
        }

        /// <summary>Cuts and stuffs the parts on another thread: only the meshes are left for the game's own.</summary>
        private void Begin()
        {
            var look = Look = ScarecrowLook.Of(State.Seed);
            _made = null;
            _making = Task.Run(() => new Made { Parts = CampCraft.ScarecrowParts(look), Pieces = CampCraft.ScarecrowPieces(look), Remains = CampCraft.ScarecrowRemains(look) });
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Start()
        {
            RegionWorld.Current?.CameraCutouts.Add(Solid);
            _chaff = Chaff();
            Ready();
        }

        /// <summary>The figure as the state says, now.</summary>
        internal void Ready()
        {
            if (_made != null) return;
            _made = _making.Result;
            Clear();
            _figure = new GameObject("Figura").transform;
            _figure.SetParent(transform, false);
            _figure.localScale = Vector3.one * Look.Size;
            var renderers = new List<Renderer>();
            foreach (ScarecrowJoint kind in System.Enum.GetValues(typeof(ScarecrowJoint))) Hang(kind);
            foreach (var part in _made.Parts)
            {
                var joint = _joints[(int)part.Joint];
                Draw(joint.Body, part.Shape, CampCraft.ScarecrowPivot(Look, part.Joint), renderers);
            }
            _remains = new GameObject("Restos").transform;
            _remains.SetParent(transform, false);
            Draw(_remains, _made.Remains, Vector3.zero, renderers);
            var lod = gameObject.TryGetComponent<LODGroup>(out var had) ? had : gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.008f, renderers.ToArray()) });
            lod.RecalculateBounds();
            Show();
        }

        private void Hang(ScarecrowJoint kind)
        {
            var joint = new Joint { Kind = kind };
            switch (kind)
            {
                case ScarecrowJoint.Post: Tune(-1, 1.85f, 0.075f, 0f, 15f, 0f); joint.Rest = Quaternion.Euler(0f, 0f, Look.Lean); break;
                case ScarecrowJoint.Trunk: Tune(0, 2.7f, 0.085f, 0.55f, 14f, 0f); break;
                case ScarecrowJoint.Skirt: Tune(1, 1.25f, 0.13f, 0.75f, 26f, 0.7f); break;
                case ScarecrowJoint.Head: Tune(1, 3.1f, 0.080f, 0.90f, 22f, 0f); break;
                case ScarecrowJoint.Hat: Tune((int)ScarecrowJoint.Head, 4.2f, 0.15f, 0.70f, 9f, 0f); break;
                case ScarecrowJoint.LeftArm: Tune(1, 2.25f, 0.070f, 1.05f, 27f, 0f); break;
                case ScarecrowJoint.RightArm: Tune(1, 2.45f, 0.070f, 1.05f, 27f, 0f); break;
                case ScarecrowJoint.LeftHand: Tune((int)ScarecrowJoint.LeftArm, 1.10f, 0.055f, 1.0f, 60f, 1f); break;
                default: Tune((int)ScarecrowJoint.RightArm, 1.20f, 0.055f, 1.0f, 60f, 1f); break;
            }

            void Tune(int parent, float beat, float drag, float lag, float most, float plumb)
            {
                joint.Parent = parent;
                joint.Beat = beat;
                joint.Drag = drag;
                joint.Lag = lag;
                joint.Most = most;
                joint.Plumb = plumb;
            }

            joint.Body = new GameObject(kind.ToString()).transform;
            joint.Body.SetParent(joint.Parent < 0 ? _figure : _joints[joint.Parent].Body, false);
            joint.Body.localPosition = CampCraft.ScarecrowPivot(Look, kind) - (joint.Parent < 0 ? Vector3.zero : CampCraft.ScarecrowPivot(Look, _joints[joint.Parent].Kind));
            joint.Body.localRotation = joint.Rest;
            _joints.Add(joint);
        }

        private void Draw(Transform parent, StylizedTree.Builder shape, Vector3 pivot, List<Renderer> renderers)
        {
            for (var i = 0; i < shape.Vertices.Count; i++) shape.Vertices[i] -= pivot;
            var mesh = StylizedTree.Finish(shape, "espantalho " + parent.name);
            _owned.Add(mesh);
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = parent.gameObject.AddComponent<MeshRenderer>();
            look.sharedMaterial = LooseProp.Wood;
            renderers.Add(look);
        }

        private void Clear()
        {
            foreach (var thing in new[] { _figure, _remains })
                if (thing != null)
                {
                    thing.gameObject.SetActive(false);
                    Destroy(thing.gameObject);
                }
            foreach (var mesh in _owned) Destroy(mesh);
            _owned.Clear();
            _joints.Clear();
            _pieces.Clear();
        }

        private void OnDestroy()
        {
            foreach (var mesh in _owned) Destroy(mesh);
        }

        private void Show()
        {
            _figure.gameObject.SetActive(State.Standing);
            _remains.gameObject.SetActive(!State.Standing);
            Solid.enabled = State.Standing;
        }

        // ------------------------------------------------------------------------------------------------ blows

        /// <summary>The blow of a hero at every scarecrow in its reach.</summary>
        internal static int Swing(Vector3 chest, Vector3 forward, Vector3 centre, float radius, bool armed, bool cuts, float power)
        {
            var struck = 0;
            foreach (var one in All)
            {
                if (!one.State.Standing || !LooseProp.Reached(one.Solid, chest, forward, centre, radius, out var to)) continue;
                var from = one.Solid.ClosestPoint(chest);
                one.Struck((to.normalized + forward).normalized, from, armed, cuts, power);
                struck++;
            }
            return struck;
        }

        internal void Struck(Vector3 way, Vector3 at, bool armed, bool cuts, float power)
        {
            if (!State.Standing) return;
            Ready();
            if (cuts)
            {
                Fall(way);
                return;
            }
            Shake(way, at, (armed ? 1f : 0.62f) * Mathf.Clamp(power, 0.75f, 1.9f));
            if (!armed) return;
            var chips = State.Shake(Played);
            for (var i = 0; i < chips; i++) Loosen(way, i - (chips - 1) * 0.5f);
        }

        /// <summary>Whatever flies into it: arrows, lightning and thrown weapons.</summary>
        internal void Blast(ElementalImpact impact)
        {
            if (!State.Standing) return;
            var way = impact.Direction.sqrMagnitude > 0.01f ? impact.Direction : Solid.bounds.center - impact.Position;
            way = Vector3.ProjectOnPlane(way, Vector3.up).normalized;
            var at = Solid.ClosestPoint(impact.Position);
            if (impact.Weapon != null) Struck(way, at, true, impact.Weapon.Cuts, 1f);
            else
            {
                Ready();
                Shake(way, at, Mathf.Clamp(0.35f + impact.Force * 0.13f, 0.35f, 1.5f));
            }
        }

        private static double Played => JourneyKeeper.Current != null ? JourneyKeeper.Current.Played : Time.timeAsDouble;
        private static double Hours => AtmosphereController.Current != null ? AtmosphereController.Current.Clock.TotalHours : 0.0;

        /// <summary>The post bends away from the blow and whips back; the rest follows as it can.</summary>
        internal void Shake(Vector3 way, Vector3 at, float force)
        {
            var push = Quaternion.Inverse(transform.rotation) * Vector3.ProjectOnPlane(way, Vector3.up).normalized;
            var over = Vector3.Cross(Vector3.up, push);
            var off = Quaternion.Inverse(transform.rotation) * (at - transform.position);
            off.y = 0f;
            // Taken off its middle, or from one side to the other, it also turns on the post.
            var spin = Vector3.Cross(off, push).y * 900f + (++_hits % 2 == 0 ? 1f : -1f) * Random.Range(35f, 75f);
            _joints[0].Speed += over * (150f * force);
            _joints[1].Speed += over * (95f * force) + Vector3.up * (spin * force);
            foreach (var joint in _joints)
                if (joint.Parent > 0) joint.Speed += new Vector3(Random.Range(-1f, 1f), Random.Range(-0.6f, 0.6f), Random.Range(-1f, 1f)) * (45f * force);
            Puff(at + Vector3.up * 0.1f, way, Mathf.RoundToInt(16f * force), 1f);
            ScarecrowNoise.Play(ScarecrowNoise.Kind.Thump, at, 0.55f + 0.35f * force);
            ScarecrowNoise.Play(ScarecrowNoise.Kind.Creak, transform.position + Vector3.up * 0.4f, 0.30f + 0.25f * force);
            if (Look.Has(ScarecrowExtras.Cans)) ScarecrowNoise.Play(ScarecrowNoise.Kind.Cans, transform.position + Vector3.up * 1.2f, 0.35f + 0.25f * force);
        }

        /// <summary>A chip of moon rust slips out of the straw and drops at the feet of whoever struck.</summary>
        private void Loosen(Vector3 way, float side)
        {
            var back = -Vector3.ProjectOnPlane(way, Vector3.up).normalized;
            var from = transform.position + Vector3.up * (1.02f + 0.10f * side) + back * 0.27f + Vector3.Cross(Vector3.up, back) * (side * 0.12f);
            var turn = Quaternion.AngleAxis(side * 62f + Random.Range(-8f, 8f), Vector3.up) * back;
            TossedGoods.Toss(MaterialCatalog.Find(Rust), from, turn * Random.Range(1.05f, 1.35f) + Vector3.up * Random.Range(1.5f, 2.1f));
        }

        // ------------------------------------------------------------------------------------------------ to pieces

        internal void Fall(Vector3 way)
        {
            Ready();
            if (!State.Standing) return;
            State.Fall(Hours);
            Cut(_made.Pieces.Count);
            var push = Vector3.ProjectOnPlane(way, Vector3.up).normalized;
            foreach (var (mesh, kind, middle) in _pieces)
            {
                var high = Mathf.InverseLerp(0.4f, 1.6f, _joints[(int)kind].Body.TransformPoint(middle).y - transform.position.y);
                LooseProps.Scatter(mesh, _joints[(int)kind].Body, middle, push * (Random.Range(0.25f, 0.9f) + 1.2f * high) + Vector3.up * Random.Range(-0.2f, 0.25f), 0.55f, 0.32f);
            }
            var middleOf = transform.position + Vector3.up * 1.15f;
            for (var i = 0; i < 4; i++) Puff(transform.position + Vector3.up * (0.7f + 0.3f * i), push, 26, 1.6f);
            LooseProps.Puff(middleOf, new Color(0.80f, 0.68f, 0.42f, 0.34f), 1.3f);
            ScarecrowNoise.Play(ScarecrowNoise.Kind.Rip, middleOf, 1f);
            ScarecrowNoise.Play(ScarecrowNoise.Kind.Thump, middleOf, 0.9f);
            LooseProps.Sound(LooseProps.Noise.Splinter, transform.position + Vector3.up * 0.4f, 0.75f);
            if (Look.Has(ScarecrowExtras.Cans)) ScarecrowNoise.Play(ScarecrowNoise.Kind.Cans, middleOf, 1f);
            _settle = 0f;
            Show();
        }

        /// <summary>Turns the next pieces into meshes; at rest, one each frame while the hero is around, so the blow does not wait for them.</summary>
        private void Cut(int until)
        {
            while (_pieces.Count < Mathf.Min(until, _made.Pieces.Count))
            {
                var piece = _made.Pieces[_pieces.Count];
                var box = new Bounds(piece.Shape.Vertices[0], Vector3.zero);
                foreach (var v in piece.Shape.Vertices) box.Encapsulate(v);
                for (var k = 0; k < piece.Shape.Vertices.Count; k++) piece.Shape.Vertices[k] -= box.center;
                var mesh = StylizedTree.Finish(piece.Shape, "pedaço de espantalho");
                _owned.Add(mesh);
                _pieces.Add((mesh, piece.Joint, box.center - CampCraft.ScarecrowPivot(Look, piece.Joint)));
            }
        }

        /// <summary>Somebody set up another one.</summary>
        internal void Rise()
        {
            if (State.Standing) return;
            State.Rise();
            Begin();
        }

        /// <summary>As a journey left it.</summary>
        internal void Restore(SavedScarecrow saved)
        {
            State.Restore(saved.seed, saved.felledAt, saved.rustAt);
            Begin();
        }

        // ------------------------------------------------------------------------------------------------ each frame

        private void Update()
        {
            if (_made == null)
            {
                if (_making.IsCompleted) Ready();
                return;
            }
            var eye = Camera.main;
            var far = eye != null ? Vector3.Distance(eye.transform.position, transform.position) : 0f;
            if (!State.Standing)
            {
                if (_settle < 1f)
                {
                    _settle = Mathf.Min(1f, _settle + Time.deltaTime * 2.4f);
                    var grown = 1f - (1f - _settle) * (1f - _settle);
                    _remains.localScale = new Vector3(0.55f + 0.45f * grown, 0.30f + 0.70f * grown, 0.55f + 0.45f * grown);
                }
                if (Time.time < _look) return;
                _look = Time.time + 0.7f;
                if (State.Due(Hours) && Unseen(eye, far)) Rise();
                return;
            }
            if (far > 60f) return;
            if (far < 22f) Cut(_pieces.Count + 1);
            Sway(Mathf.Min(Time.deltaTime, 0.1f));
        }

        private bool Unseen(Camera eye, float far)
        {
            var hero = RegionWorld.Current != null && RegionWorld.Current.Player != null ? RegionWorld.Current.Player.transform.position : eye != null ? eye.transform.position : transform.position;
            var near = Vector3.Distance(hero, transform.position);
            if (near > Away && far > Away) return true;
            if (near < Behind || far < Behind || eye == null) return false;
            return !GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(eye), new Bounds(transform.position + Vector3.up, Vector3.one * 3.2f));
        }

        private void Sway(float dt)
        {
            var wind = Atmosphere.WindField.At(transform.position);
            var blow = Quaternion.Inverse(transform.rotation) * new Vector3(wind.x, 0f, wind.y);
            var steps = Mathf.Max(1, Mathf.CeilToInt(dt * 120f));
            var h = dt / steps;
            for (var s = 0; s < steps; s++)
            {
                var gust = (0.55f + 0.45f * Mathf.Sin(Time.time * 1.7f + transform.position.x)) * (0.4f + wind.z);
                for (var i = 0; i < _joints.Count; i++)
                {
                    var joint = _joints[i];
                    var parent = joint.Parent < 0 ? null : _joints[joint.Parent];
                    var beat = joint.Beat * 2f * Mathf.PI;
                    var away = joint.Angle + (parent != null ? parent.Sum * joint.Plumb : Vector3.zero);
                    joint.Pull = -beat * beat * away - 2f * joint.Drag * beat * joint.Speed;
                    if (parent != null) joint.Pull -= parent.Pull * (joint.Lag * (1f - 0.5f * joint.Plumb));
                    joint.Pull += Vector3.Cross(Vector3.up, blow) * ((joint.Plumb > 0.9f ? 260f : 26f) * gust);
                    joint.Speed += joint.Pull * h;
                    joint.Angle += joint.Speed * h;
                    var most = joint.Angle.magnitude;
                    if (most > joint.Most)
                    {
                        joint.Angle *= joint.Most / most;
                        joint.Speed *= 0.6f;
                    }
                    joint.Sum = joint.Angle + (parent != null ? parent.Sum : Vector3.zero);
                }
            }
            foreach (var joint in _joints)
            {
                var turn = joint.Angle.magnitude;
                joint.Body.localRotation = turn > 0.001f ? joint.Rest * Quaternion.AngleAxis(turn, joint.Angle / turn) : joint.Rest;
            }
        }

        // ------------------------------------------------------------------------------------------------ straw in the air

        private static Mesh _straws;

        private ParticleSystem Chaff()
        {
            if (_straws == null)
            {
                // Without colours of its own: the particles misread the ones our meshes carry, and are dyed one by one instead.
                // Every corner takes the middle of the soft dot of the dust.
                var loose = CampCraft.Chaff();
                _straws = new Mesh { name = "Palha solta" };
                _straws.SetVertices(loose.Vertices);
                _straws.SetNormals(loose.Normals);
                _straws.SetUVs(0, loose.Vertices.ConvertAll(_ => new Vector2(0.5f, 0.5f)));
                _straws.SetTriangles(loose.Triangles, 0);
                _straws.RecalculateBounds();
            }
            var go = new GameObject("Palha no ar");
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 150;
            main.gravityModifier = 0.30f;
            main.startRotation3D = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.5f;
            drag.limit = 9f;
            var tumble = system.rotationOverLifetime;
            tumble.enabled = true;
            tumble.separateAxes = true;
            tumble.x = new ParticleSystem.MinMaxCurve(-3.2f, 3.2f);
            tumble.y = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f);
            tumble.z = new ParticleSystem.MinMaxCurve(-3.2f, 3.2f);
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.80f, 1f), new Keyframe(1f, 0f)));
            var look = go.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.mesh = _straws;
            look.enableGPUInstancing = false;
            look.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.alignment = ParticleSystemRenderSpace.World;
            return system;
        }

        private static Color Straws(float light)
        {
            var dye = CampCraft.StrawInTheAir * light;
            dye.a = 1f;
            return dye;
        }

        private void Puff(Vector3 at, Vector3 way, int count, float force)
        {
            if (_chaff == null) return;
            // Particles are unlit: follow the sun so they do not glow at night.
            var day = Mathf.Lerp(0.16f, 0.96f, Mathf.Clamp01(Shader.GetGlobalVector("_ZxSunDir").y * 4f));
            for (var i = 0; i < count; i++)
            {
                var spread = Random.onUnitSphere;
                _chaff.Emit(new ParticleSystem.EmitParams
                {
                    position = at + spread * (0.12f * force), velocity = (spread * Random.Range(0.4f, 1.5f) + way * Random.Range(-0.4f, 1.3f) + Vector3.up * Random.Range(0.3f, 1.5f)) * Mathf.Sqrt(force),
                    startLifetime = Random.Range(1.0f, 2.1f), startSize = Random.Range(0.055f, 0.155f), startColor = Straws(day * Random.Range(0.66f, 1.02f)),
                    rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f))
                }, 1);
            }
        }
    }

    /// <summary>Something small let go in the air: it falls in an arc, hops once and lies still, ready to be picked up.</summary>
    internal sealed class TossedGoods : MonoBehaviour
    {
        private const float Gravity = 11f;
        private MaterialPickup _pickup;
        private Transform _art;
        private Quaternion _rest;
        private Vector3 _speed, _axis;
        private float _floor, _spin;
        private bool _hopped;

        internal static MaterialPickup Toss(MaterialDefinition material, Vector3 from, Vector3 speed)
        {
            var pickup = MaterialPickup.Create(material, from);
            if (LooseProps.Current != null) pickup.transform.SetParent(LooseProps.Current.transform, true);
            var toss = pickup.gameObject.AddComponent<TossedGoods>();
            toss._pickup = pickup;
            toss._art = GatheredGoods.Build(pickup.transform, material);
            toss._rest = toss._art.localRotation;
            toss._axis = Vector3.Cross(Vector3.up, speed).normalized;
            toss._speed = speed;
            toss.Aim();
            return pickup;
        }

        /// <summary>The ground where it will come down, and a spin that ends upright there.</summary>
        private void Aim()
        {
            var p = transform.position;
            _floor = Below(p);
            var time = 0f;
            for (var i = 0; i < 2; i++)
            {
                time = (_speed.y + Mathf.Sqrt(Mathf.Max(0f, _speed.y * _speed.y + 2f * Gravity * Mathf.Max(0.01f, p.y - _floor)))) / Gravity;
                _floor = Below(p + new Vector3(_speed.x, 0f, _speed.z) * time);
            }
            _spin = 360f / Mathf.Max(0.2f, time);
        }

        private float Below(Vector3 p)
        {
            var best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 0.3f, Vector3.down, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!(hit.collider is CharacterController) && hit.normal.y > 0.4f && (hit.rigidbody == null || hit.rigidbody.isKinematic)) best = Mathf.Max(best, hit.point.y);
            return float.IsNegativeInfinity(best) ? p.y - 1f : best;
        }

        private float _turned;

        private void Update()
        {
            if (_pickup == null || _pickup.Taken)
            {
                Destroy(this);
                return;
            }
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            _speed.y -= Gravity * dt;
            var p = transform.position + _speed * dt;
            _turned = Mathf.Min(360f, _turned + _spin * dt);
            if (p.y <= _floor && _speed.y < 0f)
            {
                p.y = _floor;
                _turned = 360f;
                if (_hopped)
                {
                    transform.position = p;
                    _art.localRotation = _rest;
                    Destroy(this);
                    return;
                }
                _hopped = true;
                _speed = new Vector3(_speed.x * 0.35f, 1.15f, _speed.z * 0.35f);
                _floor = Below(p + new Vector3(_speed.x, 0f, _speed.z) * 0.2f);
                LooseProps.Sound(LooseProps.Noise.Clay, p, 0.28f);
            }
            transform.position = p;
            _art.localRotation = Quaternion.AngleAxis(_turned, _axis) * _rest;
        }
    }
}
