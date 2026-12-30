using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// A ladder left standing among the trees. Whoever walks into it only stops there; whoever comes running takes it
    /// down. A blade cuts through the staves it meets, and what no longer holds falls by its own weight.
    /// </summary>
    internal sealed class FruitLadder : MonoBehaviour
    {
        internal static readonly List<FruitLadder> All = new List<FruitLadder>();
        /// <summary>The least speed that takes it down (m/s): a walk is 1.6, a run 4.</summary>
        internal const float Running = 2.9f;
        /// <summary>Blows without an edge that it stands before it goes over.</summary>
        private const float Stands = 2.6f;

        internal float Height { get; private set; }
        /// <summary>On its feet, as it was left.</summary>
        internal bool Standing { get; private set; } = true;
        /// <summary>The frames, or what is left of them.</summary>
        internal readonly List<LadderFrame> Frames = new List<LadderFrame>();
        internal MeshCollider Solid { get; private set; }

        private float _shaken, _tilt, _swing, _pace, _fell;
        private Vector3 _over, _way;
        private int _blows, _blasted = -1;

        internal static void Place(Transform space, CampCraft.Block block)
        {
            var go = new GameObject("Escada");
            go.transform.SetParent(space, false);
            go.transform.localPosition = block.Centre - block.Turn * Vector3.up * (block.Size.y * 0.5f);
            go.transform.localRotation = block.Turn;
            go.AddComponent<ClosedToHands>();
            var ladder = go.AddComponent<FruitLadder>();
            ladder.Height = block.Thing.Size.y;
            var (front, back) = CampCraft.LadderStaves(ladder.Height);
            ladder.Solid = go.AddComponent<MeshCollider>();
            ladder.Solid.convex = true;
            ladder.Solid.sharedMesh = Wedge(ladder.Height);
            var a = LadderFrame.Make(ladder, front, ladder.transform.position, ladder.transform.rotation);
            var b = LadderFrame.Make(ladder, back, ladder.transform.position, ladder.transform.rotation);
            a.Pin(b);
        }

        private static readonly Dictionary<int, Mesh> Wedges = new Dictionary<int, Mesh>();

        /// <summary>The outline it stands by, from its four feet to the board on top.</summary>
        private static Mesh Wedge(float height)
        {
            var key = Mathf.RoundToInt(height * 100f);
            if (Wedges.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            mesh = new Mesh { name = "Escada em pé" };
            mesh.vertices = new[]
            {
                new Vector3(-0.27f, 0f, 0.58f), new Vector3(0.27f, 0f, 0.58f), new Vector3(0.26f, 0f, -0.66f), new Vector3(-0.26f, 0f, -0.66f),
                new Vector3(-0.21f, height + 0.02f, 0.09f), new Vector3(0.21f, height + 0.02f, 0.09f), new Vector3(0.21f, height + 0.02f, -0.09f), new Vector3(-0.21f, height + 0.02f, -0.09f)
            };
            mesh.triangles = new[] { 0, 1, 4, 1, 5, 4, 1, 2, 5, 2, 6, 5, 2, 3, 6, 3, 7, 6, 3, 0, 7, 0, 4, 7, 4, 5, 6, 4, 6, 7, 0, 2, 1, 0, 3, 2 };
            Wedges[key] = mesh;
            return mesh;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);
        private void Start() => RegionWorld.Current?.CameraCutouts.Add(Solid);

        // ------------------------------------------------------------------------------------------------ who runs into it

        private void FixedUpdate()
        {
            for (var i = Frames.Count - 1; i >= 0; i--)
                if (Frames[i] == null) Frames.RemoveAt(i);
            var world = RegionWorld.Current;
            var hero = world != null ? world.Motor : null;
            if (hero != null && (hero.transform.position - transform.position).sqrMagnitude < 100f && hero.TryGetComponent<CharacterController>(out var body) && body.enabled)
            {
                var pace = Vector3.ProjectOnPlane(hero.Velocity, Vector3.up);
                // At the very wood there is little left of the speed that brought him.
                if (pace.magnitude >= _pace - 22f * Time.fixedDeltaTime)
                {
                    _pace = pace.magnitude;
                    if (_pace > 0.2f) _way = pace / _pace;
                }
                else _pace -= 22f * Time.fixedDeltaTime;
                if (Standing) Meet(hero.transform.position, body, _way * _pace);
                else foreach (var frame in Frames) frame.LetPass(body);
            }
            if (Standing)
                foreach (var enemy in EnemyBrain.Active)
                    if (enemy != null && !enemy.IsFar && (enemy.transform.position - transform.position).sqrMagnitude < 9f && enemy.TryGetComponent<CharacterController>(out var other)) Meet(enemy.transform.position, other, enemy.Velocity);
            // Whatever holds it on its feet after such a push gives way: not even its stumps stay standing.
            var since = Time.time - _fell;
            if (!Standing && since < 4.5f)
                foreach (var frame in Frames)
                {
                    if (frame.Rises < (since < 1.3f ? 0.66f : 0.45f) || (frame.Cut ? since < 0.12f : since > 1.1f && since < 1.3f)) continue;
                    if (since < 1.3f) frame.Body.AddTorque(_over * (frame.Cut ? 11f : 5f), ForceMode.Acceleration);
                    // What still leans on a wall by then slides along it, a little away from it.
                    else frame.Tip(Vector3.Cross(_over, Vector3.up), Mathf.Lerp(3f, 11f, (since - 1.3f) / 2f));
                }
        }

        private void Meet(Vector3 foot, CharacterController who, Vector3 speed)
        {
            speed.y = 0f;
            var fast = speed.magnitude;
            if (fast < Running || !Standing) return;
            foreach (var high in new[] { 0.35f, 0.85f, 1.35f })
            {
                var axis = foot + Vector3.up * high;
                var near = Solid.ClosestPoint(axis);
                var to = Vector3.ProjectOnPlane(near - axis, Vector3.up);
                var gap = to.magnitude;
                if (gap > who.radius + 0.10f || Mathf.Abs(near.y - axis.y) > 0.5f) continue;
                var into = gap > 0.02f ? to / gap : speed / fast;
                // Brushing past it is not running into it.
                if (Vector3.Dot(speed, into) < Running * 0.72f) continue;
                Topple(speed / fast, fast);
                return;
            }
        }

        /// <summary>Goes over, away from whoever ran into it.</summary>
        internal void Topple(Vector3 way, float speed)
        {
            if (!Standing) return;
            Loosen();
            way = Clear(Vector3.ProjectOnPlane(way, Vector3.up).normalized);
            _over = Vector3.Cross(Vector3.up, way);
            var turn = _over * Mathf.Clamp(speed * 0.46f, 1.7f, 2.7f);
            foreach (var frame in Frames)
            {
                frame.Body.angularVelocity = turn;
                frame.Body.linearVelocity = Vector3.Cross(turn, frame.Body.worldCenterOfMass - transform.position) + way * (speed * 0.10f);
            }
            LooseProps.Sound(LooseProps.Noise.Wood, transform.position + Vector3.up, 0.9f);
        }

        /// <summary>The way it falls: as it was pushed, or aside when a wall or a tree would hold it up.</summary>
        private Vector3 Clear(Vector3 way)
        {
            foreach (var aside in new[] { 0f, 40f, -40f, 75f, -75f, 105f, -105f })
            {
                var to = Quaternion.AngleAxis(aside, Vector3.up) * way;
                var hits = Physics.SphereCastNonAlloc(transform.position + Vector3.up * 1.1f, 0.30f, to, Ahead, Height * 0.85f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var free = true;
                // Its own staves and whoever stands there do not hold it up.
                for (var i = 0; i < hits && free; i++)
                    free = Ahead[i].collider.transform.IsChildOf(transform) || Ahead[i].collider is CharacterController;
                if (free) return to;
            }
            return way;
        }

        private static readonly RaycastHit[] Ahead = new RaycastHit[24];

        /// <summary>Struck anew where it lies: what this leaves on its feet has to go over too.</summary>
        private void Stir() => _fell = Mathf.Max(_fell, Time.time - 1.3f);

        /// <summary>From here on it is loose wood.</summary>
        private void Loosen()
        {
            Standing = false;
            _fell = Time.time;
            _tilt = _swing = 0f;
            Solid.enabled = false;
            foreach (var frame in Frames)
            {
                frame.transform.SetPositionAndRotation(transform.position, transform.rotation);
                frame.Free();
            }
        }

        // ------------------------------------------------------------------------------------------------ blows

        internal static int Swing(Vector3 chest, Vector3 forward, Vector3 centre, float radius, bool armed, bool cuts, float power)
        {
            var struck = 0;
            for (var i = All.Count - 1; i >= 0; i--)
            {
                var ladder = All[i];
                if (ladder.Standing)
                {
                    if (!LooseProp.Reached(ladder.Solid, chest, forward, centre, radius, out var to)) continue;
                    ladder.Struck((to.normalized + forward).normalized, chest, centre, radius, armed, cuts, power);
                    struck++;
                    continue;
                }
                foreach (var frame in ladder.Frames.ToArray())
                {
                    if (frame == null || !frame.Within(centre, radius, out var near)) continue;
                    var to = Vector3.ProjectOnPlane(near - chest, Vector3.up);
                    if (to.sqrMagnitude > 0.16f && Vector3.Dot(to.normalized, forward) < 0.15f) continue;
                    struck++;
                    ladder.Stir();
                    // Lying, it is chopped across.
                    var along = frame.Lies;
                    if (cuts && frame.Slice(new Plane((along + Vector3.up * Random.Range(-0.12f, 0.12f)).normalized, near), centre, radius + 0.15f, forward, power)) continue;
                    frame.Push(forward, near, (armed ? 1.5f : 1.0f) * power);
                }
            }
            return struck;
        }

        internal void Struck(Vector3 way, Vector3 chest, Vector3 centre, float radius, bool armed, bool cuts, float power)
        {
            var near = Solid.ClosestPoint(chest);
            if (!cuts)
            {
                Rattle(way, near, (armed ? 1f : 0.6f) * Mathf.Clamp(power, 0.8f, 1.8f));
                return;
            }
            // The edge comes a little from above, once from each side, and goes through all it reaches.
            var side = ++_blows % 2 == 0 ? 1f : -1f;
            var forward = Vector3.ProjectOnPlane(way, Vector3.up).normalized;
            var plane = new Plane(Quaternion.AngleAxis(side * 13f, forward) * Vector3.up, transform.position + Vector3.up * Mathf.Clamp(near.y - transform.position.y + 0.06f, 0.45f, Height - 0.35f));
            Loosen();
            var fall = Clear(forward);
            _over = Vector3.Cross(Vector3.up, fall);
            var any = false;
            foreach (var frame in Frames.ToArray()) any |= frame.Slice(plane, centre, radius + 0.35f, fall, power);
            if (any) return;
            foreach (var frame in Frames) frame.Push(forward, near, 2.2f * power);
        }

        /// <summary>It shakes on its feet, and goes over when it is struck again and again.</summary>
        private void Rattle(Vector3 way, Vector3 at, float force)
        {
            way = Vector3.ProjectOnPlane(way, Vector3.up).normalized;
            _shaken += force;
            LooseProps.Sound(LooseProps.Noise.Wood, at, 0.55f + 0.2f * force);
            if (_shaken >= Stands)
            {
                Topple(way, 4f);
                return;
            }
            _over = Vector3.Cross(Vector3.up, way);
            _swing += 26f * force;
        }

        internal void Blast(ElementalImpact impact)
        {
            var way = Vector3.ProjectOnPlane(impact.Direction.sqrMagnitude > 0.01f ? impact.Direction : transform.position + Vector3.up - impact.Position, Vector3.up).normalized;
            if (!Standing)
            {
                // Told once for each stave in the way: one push is enough.
                if (_blasted == Time.frameCount) return;
                _blasted = Time.frameCount;
                Stir();
                foreach (var frame in Frames)
                    if (frame != null && frame.Within(impact.Position, Mathf.Max(0.3f, impact.Radius) + 0.3f, out var at)) frame.Push(way, at, 0.5f + impact.Force * 0.25f);
                return;
            }
            var near = Solid.ClosestPoint(impact.Position);
            if (impact.Weapon != null) Struck(way, near - way * 0.6f, near, 0.8f, true, impact.Weapon.Cuts, 1f);
            else if (impact.Force > 5f) Topple(way, 4f + impact.Force * 0.2f);
            else Rattle(way, near, 0.25f + impact.Force * 0.1f);
        }

        private void Update()
        {
            if (!Standing) return;
            _shaken = Mathf.Max(0f, _shaken - Time.deltaTime * 0.32f);
            if (_tilt == 0f && _swing == 0f) return;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (var i = 0; i < 4; i++)
            {
                _swing += (-_tilt * 1100f - _swing * 7f) * dt * 0.25f;
                _tilt += _swing * dt * 0.25f;
            }
            if (Mathf.Abs(_tilt) < 0.01f && Mathf.Abs(_swing) < 0.3f) _tilt = _swing = 0f;
            // A shiver from the ground up: the feet stay where they are.
            var lean = Quaternion.AngleAxis(_tilt, _over);
            foreach (var frame in Frames) frame.transform.SetPositionAndRotation(transform.position, lean * transform.rotation);
        }
    }

    /// <summary>Staves that hold together: the front of a ladder, its legs, or a piece cut from them.</summary>
    internal sealed class LadderFrame : MonoBehaviour
    {
        internal Rigidbody Body { get; private set; }
        internal readonly List<Stave> Staves = new List<Stave>();
        /// <summary>A blade has been through it.</summary>
        internal bool Cut { get; private set; }
        internal FruitLadder Ladder { get; private set; }
        private readonly List<CapsuleCollider> _wood = new List<CapsuleCollider>();
        private HingeJoint _pin;
        private LadderFrame _partner;
        private Mesh _mesh;
        private float _quiet, _settled;
        private Vector3 _aside;
        private static int _salt;

        internal static LadderFrame Make(FruitLadder ladder, List<Stave> staves, Vector3 at, Quaternion turn)
        {
            var go = new GameObject("Pau da escada");
            go.transform.SetParent(ladder.transform, false);
            go.transform.SetPositionAndRotation(at, turn);
            var frame = go.AddComponent<LadderFrame>();
            frame.Ladder = ladder;
            frame.Staves.AddRange(staves);
            frame._mesh = StylizedTree.Finish(CampCraft.LadderShape(staves, _salt++ % 97), "escada");
            go.AddComponent<MeshFilter>().sharedMesh = frame._mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = LooseProp.Wood;
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.007f, new Renderer[] { look }) });
            lod.RecalculateBounds();
            var length = 0f;
            foreach (var one in staves) length += one.Length;
            var body = frame.Body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.mass = Mathf.Max(0.35f, length * 0.62f);
            body.maxDepenetrationVelocity = 1.2f;
            body.angularDamping = 0.35f;
            body.linearDamping = 0.05f;
            ladder.Frames.Add(frame);
            return frame;
        }

        /// <summary>Hangs the legs from the front, on the pin at the top. It closes; it does not open further.</summary>
        internal void Pin(LadderFrame back)
        {
            _partner = back;
            back._partner = this;
        }

        internal bool Pinned => _pin != null;

        private static bool Has(LadderFrame frame, StaveKind kind, float over)
        {
            foreach (var one in frame.Staves) if (one.Kind == kind && one.A.y > over && one.Length > 0.2f) return true;
            return false;
        }

        internal void Free()
        {
            gameObject.layer = 2;
            foreach (var one in Staves)
            {
                var length = one.Length;
                var holder = new GameObject("Madeira") { layer = 2 };
                holder.transform.SetParent(transform, false);
                holder.transform.localPosition = (one.A + one.B) * 0.5f;
                holder.transform.localRotation = Quaternion.FromToRotation(Vector3.up, one.B - one.A);
                var wood = holder.AddComponent<CapsuleCollider>();
                wood.radius = Mathf.Max(0.018f, Mathf.Max(one.Foot, one.Tip));
                // The feet are a hand into the earth.
                wood.height = Mathf.Max(wood.radius * 2f, length - 0.03f);
                if (one.A.y < 0.02f)
                {
                    var buried = Mathf.Min(length * 0.4f, 0.085f);
                    wood.height = Mathf.Max(wood.radius * 2f, length - buried);
                    wood.center = Vector3.up * (buried * 0.5f);
                }
                wood.sharedMaterial = LooseProp.Grip;
                LooseProps.PassBy(wood);
                _wood.Add(wood);
            }
            Body.isKinematic = false;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _quiet = Time.time + 0.15f;
            if (_partner == null || _pin != null || _partner._pin != null || _partner.Body.isKinematic) return;
            Hinge();
        }

        private void Hinge()
        {
            var front = Has(this, StaveKind.Cap, 0f) ? this : _partner;
            var back = front == this ? _partner : this;
            float high = Ladder.Height - 0.05f;
            if (!Has(front, StaveKind.Cap, 0f) || !Has(back, StaveKind.Brace, high - 0.15f)) return;
            foreach (var a in front._wood) foreach (var b in back._wood) Physics.IgnoreCollision(a, b);
            var pin = front._pin = front.gameObject.AddComponent<HingeJoint>();
            back._pin = pin;
            pin.connectedBody = back.Body;
            pin.anchor = new Vector3(0f, high, -0.02f);
            pin.axis = Vector3.right;
            pin.useLimits = true;
            // The angle between them when they stand is the most they open.
            pin.limits = new JointLimits { min = -24f, max = 1.5f };
            pin.enableCollision = false;
        }

        internal void LetPass(CharacterController hero)
        {
            foreach (var wood in _wood)
                if (wood != null && !Physics.GetIgnoreCollision(hero, wood)) Physics.IgnoreCollision(hero, wood);
        }

        /// <summary>The direction of its longest stave.</summary>
        internal Vector3 Lies
        {
            get
            {
                var best = Vector3.forward;
                var most = 0f;
                foreach (var one in Staves)
                {
                    if (one.Length <= most) continue;
                    most = one.Length;
                    best = one.B - one.A;
                }
                return transform.TransformDirection(best).normalized;
            }
        }

        /// <summary>The direction of its longest upright, from the lower end. Rungs alone have no way up.</summary>
        private Vector3 Upright
        {
            get
            {
                var best = Vector3.zero;
                var longest = 0.25f;
                foreach (var one in Staves)
                {
                    if (one.Kind != StaveKind.Stile && one.Kind != StaveKind.Leg || one.Length <= longest) continue;
                    longest = one.Length;
                    best = one.B - one.A;
                }
                best = transform.TransformDirection(best).normalized;
                return best.y < 0f ? -best : best;
            }
        }

        /// <summary>Pushes its upper end aside, as hard as so many metres a second squared of its own weight.</summary>
        internal void Tip(Vector3 way, float force)
        {
            // The way out is chosen and kept for a while: asked anew at every step, it only made the piece circle on its foot.
            if (Time.time > _settled)
            {
                _settled = Time.time + 0.75f;
                var leans = Vector3.ProjectOnPlane(Upright, Vector3.up);
                _aside = leans.sqrMagnitude > 0.004f ? (Vector3.Cross(Vector3.up, leans.normalized) - leans.normalized * 0.45f).normalized : way;
            }
            way = _aside;
            var top = Body.worldCenterOfMass;
            foreach (var one in Staves)
            {
                Vector3 a = transform.TransformPoint(one.A), b = transform.TransformPoint(one.B);
                if (a.y > top.y) top = a;
                if (b.y > top.y) top = b;
            }
            Body.AddForceAtPosition(way * (force * Body.mass), top);
        }

        /// <summary>1 standing, 0 lying.</summary>
        internal float Rises => Upright.y;

        internal bool Within(Vector3 centre, float radius, out Vector3 near)
        {
            near = transform.position;
            var best = float.MaxValue;
            foreach (var one in Staves)
            {
                Vector3 a = transform.TransformPoint(one.A), b = transform.TransformPoint(one.B);
                var t = Mathf.Clamp01(Vector3.Dot(centre - a, b - a) / Mathf.Max(0.0001f, (b - a).sqrMagnitude));
                var p = Vector3.Lerp(a, b, t);
                var gap = (p - centre).sqrMagnitude;
                if (gap >= best) continue;
                best = gap;
                near = p;
            }
            return best < radius * radius;
        }

        /// <summary>Cuts every stave that crosses the blade within its reach. What no longer holds together becomes a piece of
        /// its own, and very short ones only litter the ground for a while.</summary>
        internal bool Slice(Plane blade, Vector3 centre, float radius, Vector3 way, float power)
        {
            Vector3 normal = transform.InverseTransformDirection(blade.normal), on = transform.InverseTransformPoint(blade.ClosestPointOnPlane(centre));
            var local = new Plane(normal, on);
            var kept = new List<Stave>();
            var cuts = new List<Vector3>();
            foreach (var one in Staves)
            {
                float a = local.GetDistanceToPoint(one.A), b = local.GetDistanceToPoint(one.B);
                var t = a * b < 0f ? a / (a - b) : -1f;
                // Not through a knot: just above or below it.
                foreach (var (_, at) in one.Joints)
                    if (t > 0f && Mathf.Abs(at - t) * one.Length < 0.045f) t = at + Mathf.Sign(t - at + 0.0001f) * 0.05f / one.Length;
                var whole = t <= 0f || t >= 1f || Mathf.Min(t, 1f - t) * one.Length < 0.09f || (transform.TransformPoint(one.At(t)) - centre).sqrMagnitude > radius * radius;
                if (whole)
                {
                    kept.Add(one);
                    continue;
                }
                var (low, high) = one.Halve(t);
                kept.Add(low);
                kept.Add(high);
                cuts.Add(transform.TransformPoint(one.At(t)));
            }
            if (cuts.Count == 0) return false;

            // What is joined, directly or through others, goes together.
            var groups = new List<List<Stave>>();
            while (kept.Count > 0)
            {
                var group = new List<Stave> { kept[0] };
                kept.RemoveAt(0);
                for (var i = 0; i < group.Count; i++)
                    for (var k = kept.Count - 1; k >= 0; k--)
                        if (Joined(group[i], kept[k]))
                        {
                            group.Add(kept[k]);
                            kept.RemoveAt(k);
                        }
                groups.Add(group);
            }

            var partner = _partner;
            if (_pin != null) Destroy(_pin);
            Vector3 speed = Body.isKinematic ? Vector3.zero : Body.linearVelocity, turn = Body.isKinematic ? Vector3.zero : Body.angularVelocity, middle = Body.worldCenterOfMass;
            LadderFrame heir = null;
            foreach (var group in groups)
            {
                var length = 0f;
                foreach (var one in group) length += one.Length;
                if (length < 0.42f)
                {
                    Litter(group, speed + way * 1.2f);
                    continue;
                }
                var piece = Make(Ladder, group, transform.position, transform.rotation);
                piece.Cut = true;
                if (partner != null && heir == null && (Has(piece, StaveKind.Cap, 0f) || Has(piece, StaveKind.Brace, Ladder.Height - 0.25f)))
                {
                    heir = piece;
                    piece._partner = partner;
                    partner._partner = piece;
                    partner._pin = null;
                }
                piece.Free();
                var over = local.GetDistanceToPoint(transform.InverseTransformPoint(piece.Body.worldCenterOfMass)) > 0f;
                piece.Body.linearVelocity = speed + Vector3.Cross(turn, piece.Body.worldCenterOfMass - middle) + way * ((over ? 0.95f : 0.45f) * power) + Vector3.up * (over ? 0.35f : 0f);
                piece.Body.angularVelocity = turn + Vector3.Cross(Vector3.up, way) * (over ? 0.6f : 0.9f) + Random.insideUnitSphere * 0.5f;
            }
            if (heir == null && partner != null)
            {
                partner._partner = null;
                partner._pin = null;
            }
            foreach (var at in cuts) LooseProps.Puff(at, new Color(0.86f, 0.70f, 0.46f, 0.30f), 0.35f, 5);
            LooseProps.Sound(LooseProps.Noise.Splinter, cuts[0], 0.85f);
            Ladder.Frames.Remove(this);
            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }

        private static bool Joined(Stave a, Stave b)
        {
            foreach (var (joint, _) in a.Joints) foreach (var (other, _) in b.Joints) if (joint == other) return true;
            return false;
        }

        private void Litter(List<Stave> group, Vector3 speed)
        {
            var shape = CampCraft.LadderShape(group, 40 + _salt++ % 41);
            var box = new Bounds(shape.Vertices[0], Vector3.zero);
            foreach (var v in shape.Vertices) box.Encapsulate(v);
            for (var k = 0; k < shape.Vertices.Count; k++) shape.Vertices[k] -= box.center;
            LooseProps.Scatter(StylizedTree.Finish(shape, "lasca de escada"), transform, box.center, speed, 0.3f);
        }

        internal void Push(Vector3 way, Vector3 at, float force)
        {
            if (Body.isKinematic) return;
            Body.WakeUp();
            Body.AddForceAtPosition((way + Vector3.up * 0.35f) * (force * Mathf.Min(Body.mass, 4f)), at, ForceMode.Impulse);
            LooseProps.Sound(LooseProps.Noise.Wood, at, 0.4f + 0.2f * force);
        }

        private void OnCollisionEnter(Collision hit)
        {
            var force = hit.relativeVelocity.magnitude;
            if (force < 0.9f || Time.time < _quiet) return;
            _quiet = Time.time + 0.14f;
            LooseProps.Sound(LooseProps.Noise.Wood, hit.GetContact(0).point, Mathf.InverseLerp(0.6f, 5f, force) * 0.7f + 0.12f);
            if (force > 2.2f) LooseProps.Puff(hit.GetContact(0).point, new Color(0.66f, 0.56f, 0.42f, 0.24f), 0.5f, 6);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
