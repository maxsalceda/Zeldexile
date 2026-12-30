using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Random = UnityEngine.Random;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// A Dormideira-brava: a plant that eats meat and stays where it grows. It dozes with its trap ajar, turns to whoever
    /// comes near, and bites who comes within reach of its neck, after drawing back with its jaws wide. A blow, an arrow or
    /// a perfect guard makes it fold up for a while. It is no creature to fight: no life, no loot, no lock-on.
    /// </summary>
    internal sealed class Dormideira : MonoBehaviour
    {
        internal enum Mood { Doze, Watch, Coil, Lunge, Hold, Chew, Miss, Fold }

        internal static readonly List<Dormideira> All = new List<Dormideira>();
        /// <summary>Set by the captures that are about something else: the plants stand there and bite nobody.</summary>
        internal static bool Quiet;
        /// <summary>A plant closed its jaws: on the hero, or on nothing.</summary>
        internal static event Action<Dormideira, bool> Snapped;
        private static float _turn;
        private static Material[] _skins;

        internal Mood Now { get; private set; }
        internal CapsuleCollider Solid { get; private set; }
        internal float Size { get; private set; }
        internal string Clump { get; private set; }
        /// <summary>How far the jaws are open (degrees between them), and how far the leaves are folded (0..1).</summary>
        internal float Gape => _pose.Open;
        internal float Folded => _folded;
        /// <summary>The middle of the trap, in the world.</summary>
        internal Vector3 Jaws => _bones[DormideiraMesh.Head].TransformPoint(0f, 0f, 0.2f);

        /// <summary>Where the head is: ahead of the foot and above it (m at size 1), its pitch, roll and gape in degrees.</summary>
        private struct Pose
        {
            internal float Ahead, High, Pitch, Roll, Open;

            internal Pose(float ahead, float high, float pitch, float roll, float open)
            {
                Ahead = ahead;
                High = high;
                Pitch = pitch;
                Roll = roll;
                Open = open;
            }

            internal static Pose Mix(Pose a, Pose b, float k) => new Pose(Mathf.LerpUnclamped(a.Ahead, b.Ahead, k), Mathf.LerpUnclamped(a.High, b.High, k),
                Mathf.LerpUnclamped(a.Pitch, b.Pitch, k), Mathf.LerpUnclamped(a.Roll, b.Roll, k), Mathf.LerpUnclamped(a.Open, b.Open, k));
        }

        private readonly Transform[] _bones = new Transform[DormideiraMesh.Bones];
        private DormideiraMesh.Shape _shape;
        private Pose _pose, _speed, _from, _aim;
        private float _yaw, _yawSpeed, _home, _since, _seed, _folded, _perk, _foldFor, _met;
        private Vector3 _way;
        private Transform _hero;
        private Health _life;
        private IDamageInterceptor _shield;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Fresh()
        {
            All.Clear();
            Snapped = null;
            _turn = 0f;
            _skins = null;
            var args = Environment.GetCommandLineArgs();
            Quiet = Array.IndexOf(args, "-zxshot") >= 0 && Array.IndexOf(args, "-zxdormideira") < 0;
        }

        // ---------------------------------------------------------------- planting

        /// <summary>The clumps of a region. Before the ground is shaded: the grass opens around each plant.</summary>
        internal static void Build(RegionWorld world, Transform root)
        {
            Physics.SyncTransforms();
            var reserved = Scatterer.ReservesOf(world.Data);
            var total = 0;
            foreach (var clump in DormideiraSites.Of(world.Data.id))
            {
                var group = new GameObject(clump.Id).transform;
                group.SetParent(root, false);
                var taken = new List<P2>();
                for (var i = 0; i < clump.Count; i++)
                {
                    if (!DormideiraSites.TrySpot(world.Terrain, clump, reserved, taken, (u, v) => Crowded(world.WorldAt(u, v, 0f)), out var at)) break;
                    taken.Add(at);
                    var seed = RegionMath.Hash01(world.Data.seed, RegionMath.HashString(clump.Id), i, 5);
                    var up = Vector3.Slerp(Vector3.up, world.GroundNormal(at.u, at.v), 0.75f);
                    Plant(group, clump.Id, world.WorldAt(at.u, at.v, -0.015f), up, seed * 360f, Mathf.Lerp(0.92f, 1.2f, RegionMath.Hash01(world.Data.seed, 71, i, (int)clump.U)), total);
                    world.AddContact(at.u, at.v, 0.95f, 0.30f);
                    total++;
                }
                if (taken.Count < clump.Count) Debug.LogWarning($"Dormideira-brava: {taken.Count} de {clump.Count} em {clump.Id} ({clump.U}, {clump.V}).");
            }
            Debug.Log($"Dormideira-brava: {total} em {world.Data.name}.");
        }

        /// <summary>No room for the leaves here: a trunk, a stone or a wall within them, a bush around them, or the inside of a rock.</summary>
        internal static bool Crowded(Vector3 foot)
        {
            const QueryTriggerInteraction solid = QueryTriggerInteraction.Ignore;
            if (Physics.CheckSphere(foot + Vector3.up * 1.05f, 0.74f, Physics.DefaultRaycastLayers, solid)) return true;
            // A stone is hollow to the sphere above; from the sky its top comes before the ground.
            if (Physics.Raycast(foot + Vector3.up * 30f, Vector3.down, out var top, 40f, Physics.DefaultRaycastLayers, solid) && top.point.y > foot.y + 0.6f) return true;
            if (InstancedNature.ThicketAt(foot, out _)) return true;
            for (var k = 0; k < 8; k++)
                if (InstancedNature.ThicketAt(foot + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 0.8f, out _)) return true;
            return false;
        }

        internal static Dormideira Plant(Transform parent, string clump, Vector3 at, Vector3 up, float yaw, float size, int which)
        {
            var go = new GameObject("Dormideira-brava");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, up));
            go.transform.localScale = Vector3.one * size;
            var one = go.AddComponent<Dormideira>();
            one.Size = size;
            one.Clump = clump;
            one._home = one._yaw = yaw;
            one._seed = yaw * 0.37f + which * 1.7f;
            go.AddComponent<ClosedToHands>();
            var stem = one.Solid = go.AddComponent<CapsuleCollider>();
            stem.radius = 0.11f;
            stem.height = 0.92f;
            stem.center = Vector3.up * 0.46f;
            one.Raise(which);
            return one;
        }

        private static Material Skin(int which)
        {
            if (_skins == null || _skins[0] == null)
            {
                _skins = new Material[2];
                for (var i = 0; i < _skins.Length; i++)
                {
                    _skins[i] = new Material(Shader.Find("Zeldexile/Dormideira")) { name = "Dormideira-brava " + i };
                    _skins[i].SetFloat("_Throat", i);
                }
            }
            return _skins[which % 3 == 2 ? 1 : 0];
        }

        private void Raise(int which)
        {
            _shape = DormideiraMesh.Of(which);
            for (var i = 0; i < _bones.Length; i++)
            {
                _bones[i] = new GameObject("osso " + i).transform;
                _bones[i].SetParent(transform, false);
            }
            var body = new GameObject("Corpo");
            body.transform.SetParent(transform, false);
            var skin = body.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = _shape.Mesh;
            skin.bones = _bones;
            skin.sharedMaterial = Skin(which);
            skin.quality = SkinQuality.Bone2;
            skin.updateWhenOffscreen = false;
            skin.localBounds = new Bounds(Vector3.up * 0.5f, new Vector3(2.8f, 2.2f, 2.8f));
            var lod = gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.0105f, new Renderer[] { skin }) });
            lod.RecalculateBounds();
            lod.size = 1.3f;
            _pose = Want(0f);
            Show();
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Start()
        {
            var world = RegionWorld.Current;
            if (world == null) return;
            world.CameraCutouts.Add(Solid);
            if (world.Player == null) return;
            Meet(world.Player.transform);
        }

        private void Meet(Transform hero)
        {
            _hero = hero;
            _life = hero.GetComponent<Health>();
            _shield = hero.GetComponent<IDamageInterceptor>();
        }

        // ---------------------------------------------------------------- blows

        /// <summary>The blow of a hero at every plant in its reach.</summary>
        internal static int Swing(Vector3 chest, Vector3 forward, Vector3 centre, float radius)
        {
            var struck = 0;
            foreach (var one in All)
            {
                if ((one.transform.position - centre).sqrMagnitude > 25f || !LooseProp.Reached(one.Solid, chest, forward, centre, radius, out _)) continue;
                one.Shut(DormideiraSites.FoldSeconds);
                struck++;
            }
            return struck;
        }

        internal void Blast(ElementalImpact impact) => Shut(DormideiraSites.FoldSeconds);

        /// <summary>Touched too hard: the leaves close one after the other, the trap shuts and hangs.</summary>
        internal void Shut(float seconds)
        {
            var again = Now == Mood.Fold;
            _foldFor = seconds;
            Turn(Mood.Fold);
            _speed.High -= 2.2f;
            _speed.Roll += Random.Range(-260f, 260f);
            _speed.Ahead += again ? 0.6f : -0.8f;
            LooseProps.Puff(Jaws, new Color(0.36f, 0.50f, 0.20f, 0.30f), 0.6f, 8);
            DormideiraNoise.Play(DormideiraNoise.Kind.Thwack, Jaws, 0.8f);
            if (!again) DormideiraNoise.Play(DormideiraNoise.Kind.Fold, transform.position + Vector3.up * 0.4f, 0.8f);
        }

        // ---------------------------------------------------------------- what it does

        private void Turn(Mood mood)
        {
            Now = mood;
            _since = 0f;
        }

        /// <summary>Flat distance to the hero's middle, in metres of a plant of size 1; far when there is nobody to see.</summary>
        private float Near(out Vector3 to)
        {
            to = Vector3.zero;
            if (Quiet || _hero == null || _life == null || _life.IsDead || _life.Untouchable) return 99f;
            to = _hero.position - transform.position;
            if (Mathf.Abs(to.y) > 1.5f * Size) return 99f;
            to.y = 0f;
            return to.magnitude / Size;
        }

        private void Update()
        {
            var eye = Camera.main;
            if (eye != null && (eye.transform.position - transform.position).sqrMagnitude > 60f * 60f) return;
            var dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            Think(dt);
            Move(dt);
            Show();
        }

        private void Think(float dt)
        {
            _since += dt;
            var near = Near(out var to);
            var bearing = near < 90f && to.sqrMagnitude > 0.0001f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : _home;
            switch (Now)
            {
                case Mood.Doze:
                    if (near > DormideiraSites.Notice) break;
                    Turn(Mood.Watch);
                    DormideiraNoise.Play(DormideiraNoise.Kind.Rustle, transform.position + Vector3.up * 0.6f, 0.6f);
                    break;
                case Mood.Watch:
                    // A step back from the line before it loses interest, so it does not nod off and on again.
                    if (near > DormideiraSites.Notice + 0.7f)
                    {
                        if (_since > 1.2f) Turn(Mood.Doze);
                        break;
                    }
                    if (near <= DormideiraSites.Reach && _since > 0.18f && Time.time >= _turn && Mathf.Abs(Mathf.DeltaAngle(_yaw, bearing)) < 40f)
                    {
                        _turn = Time.time + DormideiraSites.Turn;
                        Turn(Mood.Coil);
                        DormideiraNoise.Play(DormideiraNoise.Kind.Creak, Jaws, 0.55f);
                    }
                    break;
                case Mood.Coil:
                    if (_since < DormideiraSites.CoilSeconds) break;
                    _way = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
                    _from = _pose;
                    // At the hip of who is there, or as far as the neck goes.
                    var foot = near < 90f ? (_hero.position.y - transform.position.y) / Size : 0f;
                    _aim = new Pose(Mathf.Clamp(near - 0.52f, 0.30f, 0.98f), Mathf.Clamp(foot + 0.80f, 0.45f, 1.15f), 6f, 0f, 104f);
                    Turn(Mood.Lunge);
                    break;
                case Mood.Lunge:
                    if (_since < DormideiraSites.LungeSeconds) break;
                    Strike(near, to);
                    break;
                case Mood.Hold:
                    if (_since > DormideiraSites.HoldSeconds) Turn(Mood.Chew);
                    break;
                case Mood.Chew:
                    if (_since > DormideiraSites.ChewSeconds) Turn(Mood.Watch);
                    break;
                case Mood.Miss:
                    if (_since > DormideiraSites.MissSeconds) Turn(Mood.Watch);
                    break;
                default:
                    if (_since > _foldFor) Turn(Mood.Doze);
                    break;
            }

            // The head follows who is there; once it springs it no longer can.
            var follows = Now == Mood.Watch || Now == Mood.Coil && _since < DormideiraSites.CoilSeconds - 0.10f;
            if (Now == Mood.Lunge || Now == Mood.Hold) return;
            var wanted = follows ? bearing : Now == Mood.Doze ? _home : _yaw;
            // The shorter way round, at a pace of its own.
            var pull = Mathf.DeltaAngle(_yaw, wanted) * (follows ? 46f : 5f);
            _yawSpeed += (pull - _yawSpeed * (follows ? 12f : 4.2f)) * dt;
            _yawSpeed = Mathf.Clamp(_yawSpeed, -420f, 420f);
            _yaw += _yawSpeed * dt;
        }

        /// <summary>The jaws close. Whoever stepped aside, dodged or jumped away is not between them.</summary>
        private void Strike(float near, Vector3 to)
        {
            _pose = _aim;
            _pose.Open = 14f;
            _speed = default;
            var caught = near <= DormideiraSites.Reach + 0.22f && (near < 0.45f || Vector3.Dot(to.normalized, _way) > 0.80f) && !_life.IsInvulnerable;
            DormideiraNoise.Play(DormideiraNoise.Kind.Snap, Jaws, caught ? 1f : 0.8f);
            if (!caught)
            {
                Turn(Mood.Miss);
                Snapped?.Invoke(this, false);
                return;
            }

            var attack = DormideiraSites.Bite;
            if (_shield != null && _shield.TryIntercept(attack, transform.position, out var through, out var perfect))
            {
                if (perfect)
                {
                    Shut(DormideiraSites.FoldSeconds);
                    Snapped?.Invoke(this, false);
                    return;
                }
                attack = through;
                // Teeth on wood: it is thrown back from the shield.
                _speed.Ahead = -5f;
                Turn(Mood.Miss);
            }
            else Turn(Mood.Hold);

            if (attack > 0) _life.TakeDamage(attack, Element.None, direction: _way);
            Snapped?.Invoke(this, attack > 0);
        }

        // ---------------------------------------------------------------- how it moves

        /// <summary>The pose each mood asks for.</summary>
        private Pose Want(float time)
        {
            var breath = Mathf.Sin(time * 1.15f + _seed);
            var slow = Mathf.Sin(time * 0.62f + _seed * 2.1f);
            switch (Now)
            {
                case Mood.Watch:
                    // Up, wide open, trembling a little.
                    return new Pose(0.10f + 0.025f * slow, 0.95f + 0.020f * breath, 4f + 4f * slow, 7f * Mathf.Sin(time * 1.9f + _seed), 66f + 4f * breath + 2.2f * Mathf.Sin(time * 23f));
                case Mood.Coil:
                    return new Pose(-0.20f, 0.90f, -16f, 0f, 106f);
                case Mood.Hold:
                    // It worries what it holds.
                    return new Pose(_aim.Ahead * 0.96f, _aim.High - 0.02f, 8f, 15f * Mathf.Sin(_since * 38f), 13f);
                case Mood.Chew:
                {
                    var gulp = Mathf.Max(0f, Mathf.Sin(_since * 9.5f));
                    return new Pose(0.12f, 0.86f - 0.03f * gulp, -10f + 9f * gulp, 9f * Mathf.Sin(_since * 4.7f), 4f + 13f * gulp);
                }
                case Mood.Miss:
                    return new Pose(0.24f, 0.84f, 10f, 0f, _since < 0.35f ? 3f : 40f);
                case Mood.Fold:
                    return new Pose(0.24f, 0.36f + 0.010f * breath, 58f, 10f * Mathf.Sin(_seed), 0f);
                default:
                    return new Pose(0.25f + 0.020f * slow, 0.70f + 0.016f * breath, 30f + 3f * breath, 6f * Mathf.Sin(_seed) + 2f * slow, 25f + 5f * breath);
            }
        }

        private void Move(float dt)
        {
            var time = Time.time;
            if (Now == Mood.Lunge)
            {
                // Slow for an instant, then all at once; the jaws only close at the end.
                var k = Mathf.Clamp01(_since / DormideiraSites.LungeSeconds);
                _pose = Pose.Mix(_from, _aim, k * k * (2.1f - 1.1f * k));
                _pose.Open = Mathf.Lerp(_from.Open, 60f, k * k * k);
            }
            else
            {
                var want = Want(time);
                var wind = Atmosphere.WindField.At(transform.position);
                var gust = (0.35f + 0.65f * Mathf.Sin(time * 1.6f + _seed + transform.position.x * 0.3f)) * wind.z;
                want.Ahead += 0.030f * gust;
                want.Roll += 4f * gust;
                float beat, drag;
                switch (Now)
                {
                    case Mood.Coil: beat = 15f; drag = 0.72f; break;
                    case Mood.Hold: beat = 34f; drag = 0.45f; break;
                    case Mood.Watch: beat = 8f; drag = 0.62f; break;
                    case Mood.Chew: beat = 11f; drag = 0.55f; break;
                    case Mood.Miss: beat = 12f; drag = 0.42f; break;
                    case Mood.Fold: beat = 7f; drag = 0.40f; break;
                    default: beat = 3.6f; drag = 0.75f; break;
                }
                var steps = Mathf.Max(1, Mathf.CeilToInt(dt * 180f));
                var h = dt / steps;
                for (var i = 0; i < steps; i++)
                {
                    Spring(ref _pose.Ahead, ref _speed.Ahead, want.Ahead, beat, drag, h);
                    Spring(ref _pose.High, ref _speed.High, want.High, beat, drag, h);
                    Spring(ref _pose.Pitch, ref _speed.Pitch, want.Pitch, beat, drag, h);
                    Spring(ref _pose.Roll, ref _speed.Roll, want.Roll, beat * 1.1f, drag * 0.8f, h);
                    // The hinge is quicker than the neck.
                    Spring(ref _pose.Open, ref _speed.Open, want.Open, beat * 1.5f, drag + 0.1f, h);
                }
                _pose.High = Mathf.Max(0.26f, _pose.High);
            }
            // The two lobes meet: the trap never closes past itself.
            if (_pose.Open < 0f)
            {
                _pose.Open = 0f;
                _speed.Open = Mathf.Max(0f, _speed.Open);
            }

            _folded = Mathf.MoveTowards(_folded, Now == Mood.Fold ? 1f : 0f, dt * (Now == Mood.Fold ? 1.9f : 0.45f));
            _perk = Mathf.MoveTowards(_perk, Now == Mood.Doze || Now == Mood.Fold ? 0f : 1f, dt * 2.4f);
            if (Now == Mood.Chew)
            {
                var beatNow = Mathf.Floor(_since * 9.5f / (Mathf.PI * 2f));
                if (beatNow != _met && _since > 0.2f) DormideiraNoise.Play(DormideiraNoise.Kind.Chew, Jaws, 0.5f);
                _met = beatNow;
            }
        }

        private static void Spring(ref float at, ref float speed, float want, float beat, float drag, float h)
        {
            speed += ((want - at) * beat * beat - 2f * drag * beat * speed) * h;
            at += speed * h;
        }

        /// <summary>Lays the neck along a curve from the foot to the head and turns each leaf on its foot.</summary>
        private void Show()
        {
            var turn = Quaternion.Inverse(transform.rotation) * Quaternion.Euler(0f, _yaw, 0f);
            var ahead = turn * Vector3.forward;
            var side = turn * Vector3.right;
            var up = turn * Vector3.up;
            var head = ahead * _pose.Ahead + up * _pose.High;
            var look = turn * Quaternion.Euler(_pose.Pitch, 0f, _pose.Roll);
            var nose = look * Vector3.forward;

            Vector3 a = Vector3.up * 0.01f, b = Vector3.up * (0.46f * Mathf.Clamp(_pose.High, 0.45f, 1f)) - ahead * (0.10f + 0.10f * Mathf.Max(0f, _pose.Ahead));
            var d = head - nose * 0.055f;
            var c = d - nose * 0.20f - up * 0.10f;
            for (var i = 0; i < DormideiraMesh.Neck; i++)
            {
                var k = i / (DormideiraMesh.Neck - 1f);
                var q = 1f - k;
                var at = q * q * q * a + 3f * q * q * k * b + 3f * q * k * k * c + k * k * k * d;
                var along = (3f * q * q * (b - a) + 6f * q * k * (c - b) + 3f * k * k * (d - c)).normalized;
                var front = Vector3.Cross(side, along);
                _bones[i].localPosition = at;
                _bones[i].localRotation = Quaternion.LookRotation(front.sqrMagnitude > 1e-6f ? front : ahead, along);
            }
            Set(DormideiraMesh.Head, head, look);
            // The lower jaw drops more than the upper one lifts.
            Set(DormideiraMesh.Upper, head, look * Quaternion.Euler(-_pose.Open * 0.44f, 0f, 0f));
            Set(DormideiraMesh.Lower, head, look * Quaternion.Euler(_pose.Open * 0.56f, 0f, 0f));

            var time = Time.time;
            var wind = Atmosphere.WindField.At(transform.position).z;
            for (var i = 0; i < DormideiraMesh.Leaves; i++)
            {
                var leaf = _shape.Leaf[i];
                // One after the other, like the leaflets of a dormideira under a finger.
                var shut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_folded * 2.2f - i * 0.13f));
                var stir = Mathf.Sin(time * (1.3f + 0.13f * i) + _seed + i * 2.4f) * (1f + 2.2f * wind);
                var rise = Mathf.Lerp(leaf.Rise + (i < 5 ? 4f : 9f) * _perk, 66f + i % 3 * 5f, shut) + stir * (1f - 0.7f * shut) + _perk * 0.7f * Mathf.Sin(time * 21f + i);
                Set(DormideiraMesh.FirstLeaf + i, Vector3.up * (i < 5 ? 0.002f : 0.020f), Quaternion.Euler(0f, leaf.Yaw, 0f) * Quaternion.Euler(-rise, 0f, stir * 1.5f));
            }
            for (var i = 0; i < DormideiraMesh.Buds; i++)
            {
                var stir = Mathf.Sin(time * 1.7f + _seed * 1.3f + i * 2f) * (1.4f + 2.6f * wind);
                Set(DormideiraMesh.FirstBud + i, Vector3.zero, Quaternion.Euler(0f, _shape.Bud[i].Yaw, 0f) * Quaternion.Euler(stir + 14f * _folded, 0f, stir * 0.7f));
            }
        }

        private void Set(int bone, Vector3 at, Quaternion turn)
        {
            _bones[bone].localPosition = at;
            _bones[bone].localRotation = turn;
        }
    }
}
