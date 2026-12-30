using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>The cattle of the corral and the horse of the drover, tied outside. What each cow does is of <see cref="CattleMind"/>;
    /// here it gets a body. They are nobody's enemies: people walk around them and they stop for people.</summary>
    [DefaultExecutionOrder(60)]
    internal sealed class CorralHerd : MonoBehaviour
    {
        internal static CorralHerd Current { get; private set; }

        private enum Cow { Stand, Graze, Walk, Lie, Sleep, LieDown, Rise }
        private static readonly string[] CowFiles = { "parado", "pastar", "andar", "deitada", "dormir", "deitar", "levantar" };
        // One for each HorseMind.Doing.
        internal static readonly string[] HorseFiles = { "parado", "comer", "sacudir", "escarvar", "dormir", "baixar", "erguer", "olhar", "descansar", "aliviar", "espantar", "adormecer", "acordar" };
        /// <summary>Ground covered by one cycle of vaca_andar (m), and the arc the feet follow when it turns on the spot.</summary>
        private const float Cycle = 1.05f, Arc = 0.75f;
        /// <summary>The rope of the horse (m), and from how far it is worth bending.</summary>
        internal const float RopeLength = 1.05f;
        private const float RopeSeen = 32f;

        internal sealed class Head
        {
            internal string Name;
            internal CattleMind Mind;
            internal TameAnimal Body;
            internal CapsuleCollider Solid;
            internal CattleMind.Doing Was;
            internal float Since;
        }

        internal readonly List<Head> Cows = new List<Head>();
        internal TameAnimal Steed { get; private set; }
        internal HorseMind SteedMind { get; private set; }
        /// <summary>From the halter to the rail (m): the rope is no longer than <see cref="RopeLength"/>.</summary>
        internal float RopeSpan => _halter != null ? Vector3.Distance(_halter.position, _knot) : 0f;
        /// <summary>For the captures: what the horse does, whatever the hour (-1: as it likes).</summary>
        internal int Held = -1;
        private readonly List<CattleMind> _minds = new List<CattleMind>();
        private RegionWorld _world;
        private float _hour = -1f;
        private Transform _halter;
        private Vector3 _knot;
        private Mesh _rope;
        private Vector3[] _tube, _bent, _shine;
        private Renderer _ropeView;

        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Data.id != "vale_inicial") return;
            var go = new GameObject("Gado do Rosalino");
            go.transform.SetParent(root, false);
            var herd = go.AddComponent<CorralHerd>();
            herd._world = world;
            Current = herd;
            var seed = 400;
            foreach (var (name, at, yaw, size, r, g, b, a) in Corral.Herd)
            {
                var cow = new GameObject(name);
                cow.transform.SetParent(go.transform, false);
                var body = TameAnimal.Stand("vaca", CowFiles, cow);
                if (body == null) { Destroy(cow); continue; }
                cow.transform.localScale = Vector3.one * size;
                body.Dye(new Color(r, g, b, a));
                var solid = Solidify(cow, 0.37f, 2.3f, 0.92f);
                var mind = new CattleMind(at, yaw, size, seed += 17);
                herd._minds.Add(mind);
                herd.Cows.Add(new Head { Name = name, Mind = mind, Body = body, Solid = solid, Was = (CattleMind.Doing)(-1), Since = seed % 7f });
                for (var i = 0; i < CowFiles.Length; i++) body.At(i, seed * 0.37f % body.Length(i));
            }
            herd.Tie();
            Debug.Log($"Curral: {herd.Cows.Count} cabeças de gado e {(herd.Steed != null ? 1 : 0)} cavalo.");
        }

        private static CapsuleCollider Solidify(GameObject go, float radius, float length, float height)
        {
            var solid = go.AddComponent<CapsuleCollider>();
            solid.direction = 2;
            solid.radius = radius;
            solid.height = length;
            solid.center = new Vector3(0f, height, 0f);
            go.AddComponent<NoHolds>();
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            return solid;
        }

        private void Tie()
        {
            var at = Corral.Horse;
            var go = new GameObject("Sete-Estrelo");
            go.transform.SetParent(transform, false);
            Steed = TameAnimal.Stand("cavalo", HorseFiles, go);
            if (Steed == null) { Destroy(go); return; }
            go.transform.SetPositionAndRotation(_world.WorldAt(Corral.U + at.East, Corral.V + at.North), Quaternion.Euler(0f, at.Yaw, 0f));
            Solidify(go, 0.36f, 2.3f, 1.12f);
            var lengths = new float[HorseFiles.Length];
            for (var i = 0; i < lengths.Length; i++) lengths[i] = Steed.Length(i);
            SteedMind = new HorseMind(lengths, 2207);
            Steed.Eased = true;
            Steed.Fade = 0.35f;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "laco") _halter = t;
            var (east, north) = at.Out(CampCraft.HorseKnot.x, Corral.Manger + CampCraft.HorseKnot.z - 0.02f);
            var (mx, mz) = at.Out(0f, Corral.Manger);
            _knot = new Vector3(_world.Origin.x + Corral.U + east, _world.WorldAt(Corral.U + mx, Corral.V + mz).y + CampCraft.HorseKnot.y, _world.Origin.z + Corral.V + north);
            if (_halter == null) { Debug.LogError("Cavalo: falta o osso do cabresto."); return; }

            var craft = new CampCraft(null, Vector3.zero, 5);
            craft.Tether();
            var rope = new GameObject("Cabo do cabresto");
            rope.transform.SetParent(transform, false);
            _rope = RegionAssets.Own(rope, StylizedTree.Finish(craft.Solid, "Cabo do cabresto"));
            _rope.MarkDynamic();
            _tube = _rope.vertices;
            _bent = new Vector3[_tube.Length];
            _shine = new Vector3[_tube.Length];
            rope.AddComponent<MeshFilter>().sharedMesh = _rope;
            var view = rope.AddComponent<MeshRenderer>();
            view.sharedMaterial = RegionAssets.Own(rope, new Material(Shader.Find("Zeldexile/Camp")) { name = "Corda" });
            view.sharedMaterial.SetFloat("_Hearth", 0f);
            _ropeView = view;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Whether some cow has its muzzle, its flank or its rump where a door asks.</summary>
        internal static bool InTheWay(Func<Vector3, bool> hit)
        {
            if (Current == null) return false;
            foreach (var cow in Current.Cows)
            {
                var t = cow.Body.transform;
                var f = t.forward * (CattleMind.Half * cow.Mind.Size);
                if (hit(t.position) || hit(t.position + f) || hit(t.position - f)) return true;
            }
            return false;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f) return;
            var sky = AtmosphereController.Current;
            var hour = sky != null ? sky.Clock.Hour : 10f;
            var hero = _world.Player != null ? _world.Player.transform : null;
            var middle = _world.WorldAt(Corral.U, Corral.V);
            P2? near = null;
            if (hero != null && (hero.position - middle).sqrMagnitude < 400f) near = new P2(hero.position.x - middle.x, hero.position.z - middle.z);
            var eye = Camera.main != null ? Camera.main.transform : null;
            var gap = Mathf.Abs(hour - _hour);
            var jump = _hour < 0f || Mathf.Min(gap, 24f - gap) > 0.25f;
            _hour = hour;
            foreach (var cow in Cows) Live(cow, dt, hour, near, hero, eye, jump);
            if (Steed != null) Steady(dt, hour, hero, eye);
        }

        private void Live(Head cow, float dt, float hour, P2? near, Transform hero, Transform eye, bool jump)
        {
            var mind = cow.Mind;
            // A slow frame is taken in small steps: nobody goes through anybody.
            for (var rest = Mathf.Min(dt, 0.5f); rest > 0f; rest -= 0.05f) mind.Step(Mathf.Min(rest, 0.05f), hour, near, _minds);
            var body = cow.Body;
            var t = body.transform;
            if (mind.Now != cow.Was)
            {
                cow.Was = mind.Now;
                cow.Since = 0f;
            }
            cow.Since += dt;
            float u = Corral.U + mind.At.u, v = Corral.V + mind.At.v;
            var up = Vector3.Slerp(Vector3.up, _world.GroundNormal(u, v, 1.1f), mind.IsDown ? 1f : 0.7f);
            t.SetPositionAndRotation(_world.WorldAt(u, v), Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, mind.Yaw, 0f));
            cow.Solid.center = new Vector3(0f, Mathf.MoveTowards(cow.Solid.center.y, mind.IsDown ? 0.46f : 0.92f, dt * 0.3f), 0f);

            body.Rest();
            body.Fade = 0.55f;
            var step = Mathf.Max(mind.Speed, Mathf.Abs(mind.Spin) * Mathf.Deg2Rad * Arc * mind.Size);
            switch (mind.Now)
            {
                case CattleMind.Doing.Graze: body.Want((int)Cow.Graze, 1f); body.Fade = 0.9f; break;
                // The muzzle halfway down: over the brim of the trough.
                case CattleMind.Doing.Drink: body.Want((int)Cow.Graze, 0.56f); body.Want((int)Cow.Stand, 0.44f); body.Fade = 0.9f; break;
                case CattleMind.Doing.Walk:
                    var go = Mathf.Clamp01(step / 0.18f);
                    body.Want((int)Cow.Walk, go);
                    body.Want((int)Cow.Stand, 1f - go);
                    break;
                case CattleMind.Doing.LieDown: body.Want((int)Cow.LieDown, 1f); body.Fade = 0.3f; break;
                case CattleMind.Doing.Lie: body.Want((int)Cow.Lie, 1f); body.Fade = 0.7f; break;
                case CattleMind.Doing.Sleep: body.Want((int)Cow.Sleep, 1f); body.Fade = 1.4f; break;
                case CattleMind.Doing.Rise: body.Want((int)Cow.Rise, 1f); body.Fade = 0.3f; break;
                default: body.Want((int)Cow.Stand, 1f); break;
            }
            if (jump) body.Snap();
            body.Loop((int)Cow.Stand, dt);
            body.Loop((int)Cow.Graze, dt);
            body.Loop((int)Cow.Lie, dt);
            body.Loop((int)Cow.Sleep, dt);
            body.Loop((int)Cow.Walk, step * dt / (Cycle * mind.Size) * body.Length((int)Cow.Walk));
            if (mind.Now == CattleMind.Doing.LieDown) body.At((int)Cow.LieDown, cow.Since);
            if (mind.Now == CattleMind.Doing.Rise) body.At((int)Cow.Rise, cow.Since);

            var turns = mind.Now == CattleMind.Doing.Stand || mind.Now == CattleMind.Doing.Walk || mind.Now == CattleMind.Doing.Lie;
            body.Look(turns ? Glance(body, hero, 5.5f, 58f) : 0f);
            body.Show(dt, eye);
        }

        /// <summary>The head follows whoever comes near, as far as the neck goes.</summary>
        private static float Glance(TameAnimal body, Transform hero, float from, float most)
        {
            if (hero == null || (hero.position - body.transform.position).sqrMagnitude > from * from) return 0f;
            var turn = body.Bearing(hero.position);
            return Mathf.Abs(turn) > 135f ? 0f : Mathf.Clamp(turn, -most, most);
        }

        /// <summary>What the horse does is of <see cref="HorseMind"/>. Every clip begins in the pose in which the one before is left, so a short fade is enough.</summary>
        private void Steady(float dt, float hour, Transform hero, Transform eye)
        {
            float? company = null;
            if (hero != null && (hero.position - Steed.transform.position).sqrMagnitude < HorseMind.Notices * HorseMind.Notices) company = Steed.Bearing(hero.position);
            if (Held >= 0) SteedMind.Force((HorseMind.Doing)Held, dt);
            else SteedMind.Step(dt, hour, company);
            Steed.Rest();
            Steed.Want((int)SteedMind.Now, 1f);
            Steed.At((int)SteedMind.Now, SteedMind.Time);
            if (SteedMind.Jumped) Steed.Snap();
            Steed.Attend(SteedMind.Watches, SteedMind.Gaze, SteedMind.Listens, company ?? 0f);
            Steed.Show(dt, eye);
        }

        // After the neck of the horse has turned (TameAnimal.LateUpdate runs at 40; this one at 60).
        private void LateUpdate()
        {
            if (_rope == null || _halter == null) return;
            var eye = Camera.main;
            var near = eye != null && (eye.transform.position - _knot).sqrMagnitude < RopeSeen * RopeSeen;
            if (_ropeView.enabled != near) _ropeView.enabled = near;
            if (!near) return;
            Vector3 a = _halter.position, b = _knot, line = b - a;
            var span = line.magnitude;
            // A rope as long as it is: the closer the ends, the deeper it hangs.
            var sag = Mathf.Sqrt(Mathf.Max(0.0004f, RopeLength * RopeLength - span * span) * 0.375f);
            var side = Vector3.Cross(Vector3.up, line).normalized;
            if (side.sqrMagnitude < 0.5f) side = Vector3.right;
            for (var i = 0; i < _tube.Length; i++)
            {
                var p = _tube[i];
                var along = (line - Vector3.up * (sag * 4f * (1f - 2f * p.x))).normalized;
                var up = Vector3.Cross(along, side);
                var out_ = up * p.y + side * p.z;
                _shine[i] = out_.normalized;
                _bent[i] = a + line * p.x - Vector3.up * (sag * 4f * p.x * (1f - p.x)) + out_;
            }
            _rope.SetVertices(_bent);
            _rope.SetNormals(_shine);
            _rope.RecalculateBounds();
        }
    }
}
