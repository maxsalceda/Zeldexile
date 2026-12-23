using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// A barrel, a pot, a crate or a basket. It rests without costing anything until somebody runs into it, strikes it
    /// or another one falls on it; from then on it slides, tips over, rolls downhill, floats and breaks by its own weight.
    /// </summary>
    internal sealed class LooseProp : MonoBehaviour
    {
        internal static readonly List<LooseProp> All = new List<LooseProp>();
        private static readonly Dictionary<string, Mesh> Shapes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, (Mesh mesh, Vector3 middle)[]> Remains = new Dictionary<string, (Mesh, Vector3)[]>();
        private static Material _wood;
        private static PhysicsMaterial _grip;

        internal LooseThing Thing { get; private set; }
        internal Rigidbody Body { get; private set; }
        internal Collider Solid { get; private set; }
        /// <summary>It has lost what it held.</summary>
        internal bool Spent { get; private set; }
        internal bool Stirred => Body != null && !Body.isKinematic;
        /// <summary>Leaning or lying: feet push it along, nobody stops at it or walks up on it.</summary>
        internal bool Toppled => Stirred && Mathf.Abs(transform.up.y) < 0.97f;
        /// <summary>Where it was left, for the paths of the villagers.</summary>
        internal Bounds Home { get; private set; }
        private Vector3 _place;
        private Quaternion _turn;
        private int _blows;
        private float _quiet, _pushed = -9f;
        private bool _wet;

        internal static Material Wood
        {
            get
            {
                if (_wood != null) return _wood;
                _wood = new Material(Shader.Find("Zeldexile/Camp")) { name = "Objetos soltos", enableInstancing = true };
                _wood.SetFloat("_Hearth", 0f);
                return _wood;
            }
        }

        // ---------------------------------------------------------------- standing in the world

        internal static void Place(Transform space, CampCraft.Block block)
        {
            var thing = block.Thing;
            var go = new GameObject(thing.Name);
            go.transform.SetParent(space, false);
            go.transform.localPosition = block.Centre - block.Turn * Vector3.up * (block.Size.y * 0.5f);
            go.transform.localRotation = block.Turn;
            go.transform.localScale = Vector3.one * (block.Size.y / thing.Size.y);
            // The rays that look for ground, walls and the way of the camera pass over what feet simply push aside.
            if (thing.Low) go.layer = 2;
            var prop = go.AddComponent<LooseProp>();
            prop.Thing = thing;
            go.AddComponent<ClosedToHands>();
            go.AddComponent<MeshFilter>().sharedMesh = ShapeOf(thing, true);
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = Wood;
            prop.Solid = Hull(go, thing);
            prop.Solid.sharedMaterial = Grip;
            var body = prop.Body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.mass = thing.Mass(true);
            body.maxDepenetrationVelocity = 1.4f;
            body.maxAngularVelocity = 18f;
            body.angularDamping = 0.25f;
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.011f, new Renderer[] { look }) });
            lod.RecalculateBounds();
            prop.Remember();
        }

        private void Remember()
        {
            _place = transform.position;
            _turn = transform.rotation;
            var reach = Thing.Size * transform.lossyScale.y;
            Home = new Bounds(_place + transform.up * (reach.y * 0.5f), new Vector3(Mathf.Max(reach.x, reach.z), reach.y, Mathf.Max(reach.x, reach.z)));
        }

        private static PhysicsMaterial Grip => _grip != null ? _grip : _grip = new PhysicsMaterial("Madeira e barro")
            { dynamicFriction = 0.42f, staticFriction = 0.5f, bounciness = 0.08f, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Average };

        private static Mesh ShapeOf(LooseThing thing, bool full)
        {
            var key = thing.Key + (full ? "/cheio" : "/vazio");
            if (!Shapes.TryGetValue(key, out var mesh) || mesh == null)
                Shapes[key] = mesh = StylizedTree.Finish(CampCraft.Shape(thing, full), key);
            return mesh;
        }

        private static Collider Hull(GameObject go, LooseThing thing)
        {
            var rings = CampCraft.Outline(thing);
            if (rings == null)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = Vector3.up * (thing.Size.y * 0.5f);
                box.size = thing.Size;
                return box;
            }
            var key = thing.Kind + "/" + thing.Size.y.ToString("F2") + "/casco";
            if (!Shapes.TryGetValue(key, out var mesh) || mesh == null)
            {
                const int sides = 20;
                var points = new List<Vector3>();
                var faces = new List<int>();
                foreach (var (height, radius) in rings)
                    for (var i = 0; i < sides; i++)
                        points.Add(new Vector3(Mathf.Cos(i * Mathf.PI * 2f / sides) * radius, height, Mathf.Sin(i * Mathf.PI * 2f / sides) * radius));
                for (var j = 1; j < rings.Length; j++)
                for (var i = 0; i < sides; i++)
                {
                    int a = (j - 1) * sides + i, b = (j - 1) * sides + (i + 1) % sides;
                    faces.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
                mesh = new Mesh { name = key };
                mesh.SetVertices(points);
                mesh.SetTriangles(faces, 0);
                Shapes[key] = mesh;
            }
            var hull = go.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = mesh;
            return hull;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        // ---------------------------------------------------------------- what moves it

        internal void Stir()
        {
            if (!Body.isKinematic) return;
            Body.isKinematic = false;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _quiet = Time.time + 0.1f;
        }

        /// <summary>Somebody walks into it. Slowly, it slides on its foot; at a run it is taken high and goes over.</summary>
        internal void Shove(Vector3 at, Vector3 into, float speed, float depth)
        {
            Stir();
            _pushed = Time.time;
            var have = Vector3.Dot(Body.linearVelocity, into);
            var want = speed / (1f + Body.mass / 32f);
            if (Mathf.Abs(transform.up.y) < 0.80f)
            {
                // Down. Taken from the side it rolls ahead of the feet. Taken at one end it only slides, and no harder than
                // what would lift it over its far rim, while it swings across the way.
                var lies = Vector3.ProjectOnPlane(transform.up, Vector3.up).normalized;
                var with = Vector3.Dot(lies, into);
                var rolls = Round ? 1f - with * with : 0f;
                var gain = (Mathf.Lerp(want, speed * 1.05f, rolls) + depth * 8f - have) * 0.42f;
                if (gain > 0f) Body.AddForce(into * Mathf.Min(gain, Mathf.Lerp(7f, 60f, rolls * rolls) * Time.fixedDeltaTime), ForceMode.VelocityChange);
                if (Round) Body.AddTorque(Vector3.up * (with * (Vector3.Cross(into, lies).y < 0f ? -1f : 1f) * 24f), ForceMode.Acceleration);
                return;
            }
            want += depth * 5f;
            if (have >= want) return;
            var bounds = Solid.bounds;
            // What is heavy goes over once; taken at the rim it would turn somersaults.
            var rim = Mathf.Lerp(0.80f, 0.64f, Mathf.InverseLerp(10f, 40f, Body.mass));
            at.y = bounds.min.y + bounds.size.y * Mathf.Lerp(0.34f, rim, Mathf.InverseLerp(1.6f, 4.6f, speed));
            Body.AddForceAtPosition(into * ((want - have) * Body.mass * 0.42f), at, ForceMode.Impulse);
        }

        /// <summary>A push given at once, as the change of speed of something of 20 kg, taken above the middle.</summary>
        internal void Knock(Vector3 push, float lift)
        {
            Stir();
            var bounds = Solid.bounds;
            var change = (push + Vector3.up * lift) * (1.6f / (1f + Body.mass / 20f));
            Body.AddForceAtPosition(change * Body.mass, bounds.center + Vector3.up * (bounds.extents.y * 0.55f), ForceMode.Impulse);
        }

        /// <summary>The blow of a hero at everything loose in its reach. Clay breaks at a weapon; a fist only knocks it over.</summary>
        internal static int Swing(Vector3 chest, Vector3 forward, Vector3 centre, float radius, bool armed, float power)
        {
            var struck = 0;
            for (var i = All.Count - 1; i >= 0; i--)
            {
                if (i >= All.Count) continue;
                var prop = All[i];
                var middle = prop.Solid.bounds.center;
                if ((middle - centre).sqrMagnitude > (radius + 0.7f) * (radius + 0.7f)) continue;
                if ((prop.Solid.ClosestPoint(centre) - centre).sqrMagnitude > radius * radius) continue;
                var to = Vector3.ProjectOnPlane(middle - chest, Vector3.up);
                if (to.sqrMagnitude > 0.16f && Vector3.Dot(to.normalized, forward) < 0.15f) continue;
                if (Physics.Linecast(chest, middle, out var wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && wall.collider != prop.Solid && wall.rigidbody == null) continue;
                prop.Struck((to.normalized + forward).normalized, armed, power);
                struck++;
            }
            return struck;
        }

        internal void Struck(Vector3 way, bool armed, float power)
        {
            var push = way * ((armed ? 4.2f : 3.0f) * Mathf.Clamp(power, 0.8f, 1.8f));
            if (armed && ++_blows >= Thing.Blows)
            {
                Break(push);
                return;
            }
            Knock(push, armed ? 1.5f : 1.1f);
            LooseProps.Sound(Thing.Brittle ? LooseProps.Noise.Clay : LooseProps.Noise.Wood, Solid.bounds.center, 0.75f);
        }

        /// <summary>An arrow, a thrown weapon, a rune or a gust.</summary>
        internal void Blast(ElementalImpact impact)
        {
            var way = Solid.bounds.center - impact.Position;
            if (impact.Direction.sqrMagnitude > 0.01f) way = way.normalized + impact.Direction.normalized * 1.5f;
            way.y = Mathf.Max(0f, way.y);
            way = way.sqrMagnitude > 0.0001f ? way.normalized : Vector3.up;
            if (Thing.Brittle && impact.Damage > 0f) Break(way * 3f);
            else Knock(way * Mathf.Clamp(1.5f + impact.Force * 0.45f, 1.5f, 7f), impact.Force * 0.12f);
        }

        private void OnCollisionEnter(Collision hit)
        {
            var force = hit.relativeVelocity.magnitude;
            var other = hit.rigidbody;
            if (Body.isKinematic)
            {
                if (other == null || other.isKinematic || force < 0.5f) return;
                var way = Vector3.ProjectOnPlane(Solid.bounds.center - other.worldCenterOfMass, Vector3.up).normalized;
                Stir();
                Body.AddForce(way * (force * other.mass / (other.mass + Body.mass)), ForceMode.VelocityChange);
            }
            if (force < 0.8f || Time.time < _quiet) return;
            _quiet = Time.time + 0.12f;
            if (Thing.Brittle && force > 4.4f)
            {
                Break(Body.linearVelocity * 0.4f);
                return;
            }
            LooseProps.Sound(Thing.Brittle ? LooseProps.Noise.Clay : LooseProps.Noise.Wood, hit.GetContact(0).point, Mathf.InverseLerp(0.5f, 5f, force) * 0.8f + 0.1f);
        }

        // ---------------------------------------------------------------- each step of the physics

        internal void Step()
        {
            if (Body.IsSleeping()) return;
            // The rays that look for ground and walls pass over it while it lies.
            var layer = Thing.Low || Toppled ? 2 : 0;
            if (gameObject.layer != layer) gameObject.layer = layer;
            var middle = Body.worldCenterOfMass;
            if (middle.y < _place.y - 90f)
            {
                Body.isKinematic = true;
                transform.SetPositionAndRotation(_place, _turn);
                return;
            }
            if (!Spent && (Thing.Spills || Thing.Kind == LooseKind.Barrel && Thing.Full) && transform.up.y < 0.42f) Spill();
            if (Round) Settle();
            Float(middle);
        }

        private bool Round => Thing.Kind == LooseKind.Barrel || Thing.Kind == LooseKind.Pot;

        /// <summary>Under the feet of somebody it falls on its side and stays there, instead of going end over end.</summary>
        private void Settle()
        {
            if (Time.time - _pushed > 0.4f || Mathf.Abs(transform.up.y) > 0.75f) return;
            var turn = Body.angularVelocity;
            var tumble = turn - Vector3.Project(turn, transform.up);
            tumble.y = 0f;
            var rises = transform.up.y * Vector3.Cross(turn, transform.up).y > 0f;
            float most = rises ? 0.15f : 4f, much = tumble.magnitude;
            if (much > most) Body.angularVelocity = turn - tumble * ((1f - most / much) * 0.8f);
        }

        private void Float(Vector3 middle)
        {
            var half = Thing.Size.y * 0.4f;
            var water = WaterVolume.At(middle) ?? WaterVolume.At(middle - Vector3.up * half);
            var under = water == null ? 0f : Mathf.Clamp01((water.HeightAt(middle) - middle.y + half) / (2f * half));
            Body.linearDamping = 0.05f + 2.4f * under;
            Body.angularDamping = 0.25f + 1.8f * under;
            if (under <= 0f) { _wet = false; return; }
            if (!_wet)
            {
                _wet = true;
                var fall = -Body.linearVelocity.y;
                if (fall > 1.2f) LooseProps.Splash(middle, water.HeightAt(middle), Mathf.Clamp(fall / 4f, 0.5f, 1.3f));
            }
            Body.AddForce(Vector3.up * (-Physics.gravity.y * under * (Thing.Brittle ? 0.45f : 1.75f)), ForceMode.Acceleration);
        }

        /// <summary>What it held comes out: water on the ground, or the fruit, which anyone may then pick up.</summary>
        private void Spill()
        {
            Spent = true;
            GetComponent<MeshFilter>().sharedMesh = ShapeOf(Thing, false);
            Body.mass = Thing.Mass(false);
            var mouth = transform.position + transform.up * (Thing.Size.y * transform.lossyScale.y);
            if (Thing.Kind == LooseKind.Barrel)
            {
                LooseProps.Splash(mouth, mouth.y - 0.1f, 1.1f);
                return;
            }
            var material = MaterialCatalog.Find(Thing.Load);
            if (material == null) return;
            var count = Thing.Kind == LooseKind.Crate ? 5 : 4;
            for (var i = 0; i < count; i++)
            {
                var a = i * 2.4f;
                var aside = transform.right * (Mathf.Cos(a) * Thing.Size.x * 0.3f) + transform.forward * (Mathf.Sin(a) * Thing.Size.z * 0.3f);
                RollingFruit.Drop(LooseProps.Current != null ? LooseProps.Current.transform : null, material, mouth + aside + Vector3.up * (0.05f + 0.03f * i),
                    Body.linearVelocity * 0.6f + transform.up * 1.1f + aside * 2.2f);
            }
        }

        internal void Break(Vector3 push)
        {
            if (Thing == null || !enabled) return;
            enabled = false;
            if (!Spent && Thing.Full && Thing.Load != "castanha") Spill();
            if (!Remains.TryGetValue(Thing.Key, out var parts) || parts.Length == 0 || parts[0].mesh == null)
            {
                var shapes = CampCraft.Pieces(Thing);
                parts = new (Mesh, Vector3)[shapes.Count];
                for (var i = 0; i < parts.Length; i++)
                {
                    var box = new Bounds(shapes[i].Vertices[0], Vector3.zero);
                    foreach (var v in shapes[i].Vertices) box.Encapsulate(v);
                    for (var k = 0; k < shapes[i].Vertices.Count; k++) shapes[i].Vertices[k] -= box.center;
                    parts[i] = (StylizedTree.Finish(shapes[i], "caco de " + Thing.Name), box.center);
                }
                Remains[Thing.Key] = parts;
            }
            var carried = Body.isKinematic ? Vector3.zero : Body.linearVelocity * 0.6f;
            foreach (var (mesh, middle) in parts) LooseProps.Scatter(mesh, transform, middle, carried + push * Random.Range(0.35f, 1f), Thing.Brittle ? 0.25f : 0.8f);
            LooseProps.Dust(Solid.bounds.center, Thing.Brittle ? new Color(0.72f, 0.42f, 0.28f, 0.5f) : new Color(0.62f, 0.50f, 0.36f, 0.4f), Thing.Size.y);
            LooseProps.Sound(Thing.Brittle ? LooseProps.Noise.Smash : LooseProps.Noise.Splinter, Solid.bounds.center, 1f);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    /// <summary>A fruit that fell out of a crate: it rolls until it finds rest and can be picked up at any moment.</summary>
    internal sealed class RollingFruit : MonoBehaviour
    {
        private const float Radius = 0.1f;
        private Rigidbody _body;
        private Collider _solid;
        private MaterialPickup _pickup;
        private Transform _art;
        private Vector3 _foot;
        private Quaternion _base, _roll = Quaternion.identity;
        private float _born;

        internal static void Drop(Transform parent, MaterialDefinition material, Vector3 at, Vector3 speed)
        {
            var pickup = MaterialPickup.Create(material, at - Vector3.up * Radius);
            pickup.gameObject.layer = 2;
            pickup.transform.SetParent(parent, true);
            var fruit = pickup.gameObject.AddComponent<RollingFruit>();
            fruit._pickup = pickup;
            fruit._art = GatheredGoods.Build(pickup.transform, material);
            fruit._foot = fruit._art.localPosition - Vector3.up * Radius;
            fruit._base = fruit._art.localRotation;
            fruit._born = Time.time;
            var ball = pickup.gameObject.AddComponent<SphereCollider>();
            ball.radius = Radius * 0.95f;
            ball.center = Vector3.up * Radius;
            ball.sharedMaterial = Skin;
            fruit._solid = ball;
            var body = fruit._body = pickup.gameObject.AddComponent<Rigidbody>();
            body.mass = 0.25f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.linearDamping = 0.55f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearVelocity = speed;
            LooseProps.PassBy(ball);
        }

        private static PhysicsMaterial _skin;
        private static PhysicsMaterial Skin => _skin != null ? _skin : _skin = new PhysicsMaterial("Casca de fruta")
            { dynamicFriction = 0.12f, staticFriction = 0.16f, bounciness = 0.25f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average };

        private void Update()
        {
            if (_pickup == null || _pickup.Taken || _body.IsSleeping() || Time.time - _born > 7f)
            {
                Destroy(_body);
                Destroy(_solid);
                Destroy(this);
                return;
            }
            var v = _body.linearVelocity;
            v.y = 0f;
            _roll = Quaternion.AngleAxis(v.magnitude * Time.deltaTime / Radius * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, v).normalized) * _roll;
            _art.localRotation = _roll * _base;
            _art.localPosition = Vector3.up * Radius + _roll * _foot;
        }
    }
}
