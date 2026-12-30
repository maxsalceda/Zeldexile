using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Puts the shoe that is drawn on the ground, whatever shoe it is. The poses place the feet by three points measured on the first
    /// sandal; here the lowest points of the mesh worn now, read once from the mesh itself, take the same clearance over the ground
    /// that those points were given: none while the foot carries, and what the step asks while it swings. A foot that stands also
    /// lies along its piece of ground, heel and ball. The leg follows from the hip and the knee; the hips give way when it has no length left.
    /// </summary>
    internal sealed class SoleFit
    {
        /// <summary>The points of a shoe that can be its lowest, whichever way the foot is turned: under the heel, under the ball of the foot (the ankle carries both) and under the toes.</summary>
        private sealed class Shape
        {
            public Vector3[] Heel, Ball, Front;
        }

        private sealed class Foot
        {
            public Transform Thigh, Knee, Ankle, Toes;
            public Quaternion AnkleRest, ToesRest;
            public Transform RigAnkle, RigToes;
            public Shape Sole;
            public Quaternion ThighWas, KneeWas, AnkleWas;
            public bool Moved;
            /// <summary>0..1: this foot carries; what it needs, metres up; how much it is turned to lie along the ground, degrees.</summary>
            public float Carries, Need, Pitch, Roll;
            /// <summary>0..1: it is on its way while the other foot carries, and brushes nothing.</summary>
            public float Goes, Clear, Speed;
            public Vector3 Last, Normal = Vector3.up, Ground;
            public bool Seen;
        }

        private static readonly Dictionary<string, Shape[]> Read = new Dictionary<string, Shape[]>();

        /// <summary>A shoe that leaves the ground is this far over it as soon as it goes forward, in metres: the tip does not drag.</summary>
        private const float Brush = 0.014f;

        private readonly CharacterRig _rig;
        private readonly KayaRig _kaya;
        private readonly Foot[] _feet = new Foot[2];
        private readonly bool _whole;
        private int _dressing = -1;
        private string _worn;
        private float _weight, _hips;

        /// <summary>He stands as he was modelled: this is where a sole looks when it is flat.</summary>
        internal SoleFit(CharacterRig rig, KayaRig kaya)
        {
            (_rig, _kaya) = (rig, kaya);
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? "Left" : "Right";
                if (!kaya.Bones.TryGetValue(side + "UpLeg", out var thigh) || !kaya.Bones.TryGetValue(side + "Leg", out var knee) ||
                    !kaya.Bones.TryGetValue(side + "Foot", out var ankle) || !kaya.Bones.TryGetValue(side + "ToeBase", out var toes)) return;
                var back = Quaternion.Inverse(rig.transform.rotation);
                _feet[i] = new Foot
                {
                    Thigh = thigh, Knee = knee, Ankle = ankle, Toes = toes,
                    AnkleRest = Quaternion.Inverse(back * ankle.rotation), ToesRest = Quaternion.Inverse(back * toes.rotation),
                    RigAnkle = i == 0 ? rig.AnkleL : rig.AnkleR, RigToes = i == 0 ? rig.ToesL : rig.ToesR
                };
            }

            _whole = true;
        }

        internal void Undo()
        {
            if (!_whole) return;
            foreach (var foot in _feet)
            {
                if (!foot.Moved || foot.Ankle == null) continue;
                foot.Thigh.localRotation = foot.ThighWas;
                foot.Knee.localRotation = foot.KneeWas;
                foot.Ankle.localRotation = foot.AnkleWas;
                foot.Moved = false;
            }
        }

        /// <summary>
        /// Before the heel lifts the pose: how high the planned points are, and on what. <paramref name="grounded"/> is false in the air, in
        /// the water and on a rock face. Without <paramref name="world"/> (a figure on no ground) the ground is his own plane.
        /// </summary>
        internal void Look(bool grounded, bool world, float dt)
        {
            if (!_whole) return;
            _weight = Mathf.MoveTowards(_weight, grounded ? 1f : 0f, dt / 0.1f);
            if (_weight <= 0f)
            {
                foreach (var foot in _feet) foot.Seen = false;
                return;
            }

            var plane = _rig.transform.TransformPoint(Vector3.up * _rig.GroundY).y;
            foreach (var foot in _feet)
            {
                var middle = (foot.Ankle.position + foot.Toes.position) * 0.5f;
                (foot.Ground, foot.Normal) = (new Vector3(middle.x, plane, middle.z), Vector3.up);
                if (world)
                {
                    // On an edge the higher side carries.
                    var heel = Under(foot.Ankle.position, plane, out var h, out var hn);
                    var ball = Under(foot.Toes.position, plane, out var b, out var bn);
                    if (heel && ball && Mathf.Abs(Vector3.Dot(b - h, hn)) < 0.01f) (foot.Ground, foot.Normal) = (h, hn);
                    else if (ball && (!heel || b.y >= h.y)) (foot.Ground, foot.Normal) = (b, bn);
                    else if (heel) (foot.Ground, foot.Normal) = (h, hn);
                }

                var clear = float.PositiveInfinity;
                foreach (var (bone, local) in _rig.Contacts)
                    if (bone == foot.RigAnkle || bone == foot.RigToes) clear = Mathf.Min(clear, Height(foot, bone.TransformPoint(local)));
                if (float.IsInfinity(clear)) clear = 0f;
                var speed = foot.Seen && dt > 0f ? Vector3.ProjectOnPlane(foot.Toes.position - foot.Last, Vector3.up).magnitude / dt : 0f;
                (foot.Last, foot.Seen) = (foot.Toes.position, true);
                var stands = Mathf.InverseLerp(0.35f, 0.1f, speed) * Mathf.InverseLerp(0.045f, 0.02f, clear);
                foot.Carries = Mathf.MoveTowards(foot.Carries, stands, dt / 0.12f);
                foot.Need = Mathf.Max(0f, clear) * (1f - foot.Carries);
                (foot.Clear, foot.Speed) = (clear, speed);
            }

            for (var i = 0; i < 2; i++)
            {
                // The other one carries, or is about to land: lower than this and no faster. Two feet that slide together both stay down.
                var (foot, other) = (_feet[i], _feet[1 - i]);
                var lands = Mathf.InverseLerp(0.05f, 0.02f, other.Clear) * Mathf.InverseLerp(1.15f, 0.8f, other.Speed / Mathf.Max(0.05f, foot.Speed));
                foot.Goes = Mathf.Lerp(foot.Goes, Mathf.InverseLerp(0.3f, 0.6f, foot.Speed) * Mathf.Max(other.Carries, lands), 1f - Mathf.Exp(-60f * dt));
                foot.Need = Mathf.Max(foot.Need, Brush * foot.Goes);
            }
        }

        /// <summary>After it: the shoe takes that height. True if a leg moved.</summary>
        internal bool Settle(Transform hips, float dt, out float lifted)
        {
            lifted = 0f;
            if (!_whole || _weight <= 0f) return false;
            var changed = Dress();
            Span<float> up = stackalloc float[2];
            for (var i = 0; i < 2; i++)
            {
                var foot = _feet[i];
                if (foot.Sole == null) return false;
                var (heel, front) = (Lowest(foot, foot.Ankle, foot.Sole.Heel), Ahead(foot));
                // Heel and ball both touch when he stands; a step that rolls over the foot keeps its own angle.
                var way = Vector3.ProjectOnPlane(foot.Toes.position - foot.Ankle.position, foot.Normal);
                var pitch = Mathf.Clamp(Mathf.Atan2(front.height - heel.height, Mathf.Max(0.05f, Vector3.Dot(front.point - heel.point, way.normalized))) * Mathf.Rad2Deg, -16f, 16f) * foot.Carries;
                foot.Pitch = changed ? pitch : Mathf.Lerp(foot.Pitch, pitch, 1f - Mathf.Exp(-22f * dt));
                (foot.ThighWas, foot.KneeWas, foot.AnkleWas) = (foot.Thigh.localRotation, foot.Knee.localRotation, foot.Ankle.localRotation);
                foot.Moved = true;
                if (Mathf.Abs(foot.Pitch) > 0.02f) foot.Ankle.rotation = Quaternion.AngleAxis(foot.Pitch * _weight, Vector3.Cross(foot.Normal, way).normalized) * foot.Ankle.rotation;
                var low = Mathf.Min(Lowest(foot, foot.Ankle, foot.Sole.Heel).height, Ahead(foot).height);
                up[i] = Mathf.Clamp((foot.Need - low) / Mathf.Max(0.6f, foot.Normal.y), -0.12f, 0.12f) * _weight;
            }

            // The body goes with the foot that has to come down the most, as far as it carries; the other leg bends for the rest.
            float a = _feet[0].Carries + 0.001f, b = _feet[1].Carries + 0.001f;
            var least = up[0] < up[1] ? 0 : 1;
            var share = Mathf.Clamp01((least == 0 ? a : b) / Mathf.Max(a, b));
            var wanted = Mathf.Lerp(up[1 - least], up[least], share);
            // Mid step the thickness of the shoe is all there is to follow.
            _hips = changed ? wanted : Mathf.Lerp(_hips, wanted, 1f - Mathf.Exp(-12f * dt));
            var body = _hips;
            for (var i = 0; i < 2; i++) body = Mathf.Min(body, _hips - Short(_feet[i], up[i], _hips) * Mathf.Max(_feet[i].Carries, 0.2f));
            hips.position += Vector3.up * body;
            lifted = body;
            for (var i = 0; i < 2; i++) Reach(_feet[i], up[i] - body);
            return true;
        }

        private static bool Under(Vector3 p, float plane, out Vector3 point, out Vector3 normal)
        {
            (point, normal) = (p, Vector3.up);
            if (!Physics.Raycast(new Vector3(p.x, Mathf.Max(plane, p.y) + 0.45f, p.z), Vector3.down, out var hit, 1.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.normal.y < 0.65f) return false;
            (point, normal) = (hit.point, hit.normal);
            return true;
        }

        private static float Height(Foot foot, Vector3 p) => Vector3.Dot(p - foot.Ground, foot.Normal);

        private static (float height, Vector3 point) Ahead(Foot foot)
        {
            var (ball, toes) = (Lowest(foot, foot.Ankle, foot.Sole.Ball), Lowest(foot, foot.Toes, foot.Sole.Front));
            return ball.height < toes.height ? ball : toes;
        }

        private static (float height, Vector3 point) Lowest(Foot foot, Transform bone, Vector3[] points)
        {
            var best = (height: float.PositiveInfinity, point: bone.position);
            var (turn, at) = (bone.rotation, bone.position);
            foreach (var p in points)
            {
                var world = at + turn * p;
                var h = Height(foot, world);
                if (h < best.height) best = (h, world);
            }

            return best;
        }

        /// <summary>How much of the leg is missing for the foot to get there.</summary>
        private static float Short(Foot foot, float up, float body)
        {
            var hip = foot.Thigh.position + Vector3.up * body;
            var target = foot.Ankle.position + Vector3.up * up;
            var full = ((foot.Knee.position - foot.Thigh.position).magnitude + (foot.Ankle.position - foot.Knee.position).magnitude) * 0.9985f;
            var flat = Vector3.ProjectOnPlane(target - hip, Vector3.up).sqrMagnitude;
            return Mathf.Clamp(hip.y - target.y - Mathf.Sqrt(Mathf.Max(0f, full * full - flat)), 0f, 0.05f);
        }

        /// <summary>The ankle goes up or down by this much; the knee stays in its plane and the foot keeps its angle.</summary>
        private static void Reach(Foot foot, float by)
        {
            if (Mathf.Abs(by) < 0.0002f) return;
            var facing = foot.Ankle.rotation;
            Vector3 a = foot.Thigh.position, b = foot.Knee.position, c = foot.Ankle.position;
            var target = c + Vector3.up * by;
            float upper = (b - a).magnitude, lower = (c - b).magnitude;
            var line = (target - a).normalized;
            var span = Mathf.Clamp((target - a).magnitude, Mathf.Abs(upper - lower) + 0.01f, (upper + lower) * 0.9992f);
            // A knee almost straight bends the way the foot points.
            var pole = Vector3.ProjectOnPlane(b - a, c - a);
            var ahead = Vector3.ProjectOnPlane(foot.Toes.position - c, line).normalized;
            pole = Vector3.ProjectOnPlane(Vector3.Lerp(ahead, pole.normalized, Mathf.InverseLerp(0.002f, 0.02f, pole.magnitude)), line).normalized;
            var along = (upper * upper - lower * lower + span * span) / (2f * span);
            var mid = a + line * along + pole * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            foot.Thigh.rotation = Quaternion.FromToRotation(b - a, mid - a) * foot.Thigh.rotation;
            foot.Knee.rotation = Quaternion.FromToRotation(foot.Ankle.position - foot.Knee.position, a + line * span - mid) * foot.Knee.rotation;
            foot.Ankle.rotation = facing;
        }

        /// <summary>Reads the shoe worn now. True on the frame it changed.</summary>
        private bool Dress()
        {
            if (_dressing == _kaya.Dressing) return false;
            _dressing = _kaya.Dressing;
            var worn = _kaya.OnFeet ?? "corpo";
            if (worn == _worn) return false;
            _worn = worn;
            var skin = _kaya.Renderer(worn);
            var shapes = skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable ? null : Measure(skin);
            for (var i = 0; i < 2; i++) _feet[i].Sole = shapes?[i];
            return true;
        }

        private Shape[] Measure(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            var key = _kaya.Hero.Id + "/" + mesh.name + "/" + mesh.vertexCount;
            if (Read.TryGetValue(key, out var known)) return known;
            var bones = skin.bones;
            var binds = mesh.bindposes;
            var weights = mesh.boneWeights;
            var vertices = mesh.vertices;
            var shapes = new Shape[2];
            for (var i = 0; i < 2; i++)
            {
                var foot = _feet[i];
                var heel = new List<Vector3>();
                var front = new List<Vector3>();
                int ankle = Array.IndexOf(bones, foot.Ankle), toes = Array.IndexOf(bones, foot.Toes);
                if (ankle < 0) return Read[key] = null;
                var kind = new int[bones.Length];
                for (var b = 0; b < bones.Length; b++)
                    kind[b] = bones[b] == null ? 0 : bones[b].IsChildOf(foot.Toes) ? 2 : bones[b].IsChildOf(foot.Ankle) ? 1 : 0;
                for (var v = 0; v < vertices.Length; v++)
                {
                    var k = kind[weights[v].boneIndex0];
                    if (k == 1 || k == 2 && toes < 0) heel.Add(binds[ankle].MultiplyPoint3x4(vertices[v]) * foot.Ankle.lossyScale.x);
                    else if (k == 2) front.Add(binds[toes].MultiplyPoint3x4(vertices[v]) * foot.Toes.lossyScale.x);
                }

                if (heel.Count == 0) return Read[key] = null;
                // The heel is what lies behind the first third of the way from the ankle to the toes.
                var along = foot.AnkleRest * Vector3.forward;
                var third = Vector3.Dot(Quaternion.Inverse(foot.Ankle.rotation) * (foot.Toes.position - foot.Ankle.position), along) * 0.33f;
                var ball = heel.FindAll(p => Vector3.Dot(p, along) > third);
                heel.RemoveAll(p => Vector3.Dot(p, along) > third);
                if (heel.Count == 0) return Read[key] = null;
                shapes[i] = new Shape { Heel = Under(heel, foot.AnkleRest), Ball = ball.Count > 0 ? Under(ball, foot.AnkleRest) : new Vector3[0], Front = front.Count > 0 ? Under(front, foot.ToesRest) : new Vector3[0] };
            }

            return Read[key] = shapes;
        }

        /// <summary>The points that come out lowest over every way a foot meets the ground, heel first to toes last and from edge to edge.</summary>
        private static Vector3[] Under(List<Vector3> points, Quaternion rest)
        {
            var kept = new HashSet<int>();
            for (var pitch = -48; pitch <= 90; pitch += 6)
                for (var roll = -24; roll <= 24; roll += 8)
                {
                    var down = rest * (Quaternion.Inverse(Quaternion.Euler(pitch, 0f, roll)) * Vector3.down);
                    var (best, most) = (0, float.NegativeInfinity);
                    for (var i = 0; i < points.Count; i++)
                    {
                        var d = Vector3.Dot(points[i], down);
                        if (d > most) (best, most) = (i, d);
                    }

                    kept.Add(best);
                }

            var result = new Vector3[kept.Count];
            var n = 0;
            foreach (var i in kept) result[n++] = points[i];
            return result;
        }
    }
}
