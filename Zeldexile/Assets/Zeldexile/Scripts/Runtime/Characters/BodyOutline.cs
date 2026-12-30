using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// How thick the hero is now, clothes included: for the pelvis, the three parts of the trunk and both thighs, the distance from the
    /// bone to the outermost drawn point at every height and every side. It is measured on the meshes themselves, so a garment that
    /// did not exist when this was written is as well known as the shirt. Cloth that moves by itself (<see cref="PetalSkirt"/>) is left
    /// out: it gives way to the hand, the hand does not go round it.
    /// </summary>
    internal sealed class BodyOutline
    {
        private const int Rings = 16, Turns = 30;
        /// <summary>Vertices looked at per mesh, about.</summary>
        private const int Enough = 24000;

        private static readonly string[] Names = { "Hips", "Spine", "Spine1", "Spine2", "LeftUpLeg", "RightUpLeg" };

        private sealed class Part
        {
            public Transform Bone;
            /// <summary>From the bone's own axes to: up along the limb, forward where he looks. Metres.</summary>
            public Quaternion Frame;
            public Vector3 Middle;
            public float Low, High;
            public readonly float[] Radius = new float[Rings * Turns];
        }

        /// <summary>What one mesh adds, kept for as long as the game runs: it is read once.</summary>
        private static readonly Dictionary<string, float[][]> Read = new Dictionary<string, float[][]>();
        private static readonly Dictionary<string, (float finger, float sleeve)> Arms = new Dictionary<string, (float, float)>();

        // By name: the body's mesh is a copy of its own for each figure.
        private string Key(Mesh mesh) => _kaya.Hero.Id + "/" + mesh.name + "/" + mesh.vertexCount;

        private readonly KayaRig _kaya;
        private readonly Part[] _parts = new Part[Names.Length];
        private readonly bool _whole;
        private readonly float _bareFinger;
        private int _dressing = -1;

        /// <summary>Half the thickness of a finger in what covers it, over the bare one, and of the forearm in its sleeve. Metres.</summary>
        internal float Glove { get; private set; }
        internal float Sleeve { get; private set; }

        internal BodyOutline(KayaRig kaya)
        {
            _kaya = kaya;
            var body = kaya.Renderer("corpo");
            if (body == null || body.sharedMesh == null || !body.sharedMesh.isReadable) return;
            var binds = body.sharedMesh.bindposes;
            var bones = body.bones;
            Matrix4x4? Bind(string name)
            {
                for (var i = 0; i < bones.Length; i++)
                    if (bones[i] != null && bones[i].name == name) return binds[i];
                return null;
            }

            Vector3? Joint(string name) => kaya.Bones.TryGetValue(name, out var t) ? t.name == name ? Bind(name)?.inverse.MultiplyPoint3x4(Vector3.zero) : null : null;
            var (hips, neck, left, right, kneeL, kneeR) = (Joint("Hips"), Joint("Neck"), Joint("LeftUpLeg"), Joint("RightUpLeg"), Joint("LeftLeg"), Joint("RightLeg"));
            if (hips == null || neck == null || left == null || right == null || kneeL == null || kneeR == null) return;
            var up = (neck.Value - hips.Value).normalized;
            var front = Vector3.Cross(right.Value - left.Value, up).normalized;
            for (var i = 0; i < Names.Length; i++)
            {
                if (Bind(Names[i]) is not { } bind || !kaya.Bones.TryGetValue(Names[i], out var bone)) return;
                var from = Joint(Names[i]).Value;
                var to = i switch { 0 => Joint("Spine") ?? from, 1 => Joint("Spine1") ?? from, 2 => Joint("Spine2") ?? from, 3 => neck.Value, 4 => kneeL.Value, _ => kneeR.Value };
                var leg = i >= 4;
                var along = leg ? (to - from).normalized : up;
                var scale = bone.lossyScale.x;
                var part = _parts[i] = new Part { Bone = bone };
                // The limb's own axes, seen from the bone.
                part.Frame = Quaternion.LookRotation(bind.MultiplyVector(Vector3.ProjectOnPlane(front, along)), bind.MultiplyVector(along));
                var length = (Quaternion.Inverse(part.Frame) * (bind.MultiplyPoint3x4(to) * scale)).y;
                (part.Low, part.High) = leg ? (-0.16f, length) : i == 0 ? (-0.13f, length + 0.01f) : (-0.01f, length + 0.01f);
                Centre(part, body, binds, Names[i], scale);
            }

            _bareFinger = Arm(body).finger;
            _whole = true;
        }

        /// <summary>The bone of a back runs behind its middle: the distances are measured from the middle.</summary>
        private void Centre(Part part, SkinnedMeshRenderer skin, Matrix4x4[] binds, string name, float scale)
        {
            var mesh = skin.sharedMesh;
            var bones = skin.bones;
            var at = System.Array.FindIndex(bones, b => b != null && b.name == name);
            var core = System.Array.ConvertAll(bones, Core);
            var weights = mesh.boneWeights;
            var vertices = mesh.vertices;
            var back = Quaternion.Inverse(part.Frame);
            Vector3 least = Vector3.one * 9f, most = -least;
            for (var v = 0; v < vertices.Length; v += 3)
            {
                if (core[weights[v].boneIndex0] != name) continue;
                var p = back * (binds[at].MultiplyPoint3x4(vertices[v]) * scale);
                if (p.y < part.Low || p.y > part.High) continue;
                least = Vector3.Min(least, p);
                most = Vector3.Max(most, p);
            }

            if (least.x < most.x) part.Middle = new Vector3((least.x + most.x) * 0.5f, 0f, (least.z + most.z) * 0.5f);
        }

        /// <summary>The bone of the trunk, the leg or the arm a bone follows; null for loose cloth and everything else.</summary>
        private static string Core(Transform bone)
        {
            for (var t = bone; t != null; t = t.parent)
            {
                if (PetalSkirt.PrefixOf(t.name) != null) return null;
                if (System.Array.IndexOf(Names, t.name) >= 0) return t.name;
                if (t.name.EndsWith("ForeArm") || t.name.EndsWith("Hand")) return t.name;
                if (t.name.StartsWith("LeftHand") || t.name.StartsWith("RightHand")) return t.name;
                if (t.name.EndsWith("Shoulder") || t.name.EndsWith("Arm") || t.name == "Neck" || t.name == "LeftLeg" || t.name == "RightLeg") return null;
            }

            return null;
        }

        /// <summary>Reads what is worn now. Cheap to call every frame: it acts only when that changed.</summary>
        internal void Dress()
        {
            if (!_whole || _dressing == _kaya.Dressing) return;
            _dressing = _kaya.Dressing;
            foreach (var part in _parts) System.Array.Clear(part.Radius, 0, part.Radius.Length);
            float finger = _bareFinger, sleeve = 0f;
            foreach (var skin in _kaya.Drawn)
            {
                if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable) continue;
                var adds = Measure(skin);
                for (var i = 0; i < _parts.Length; i++)
                    for (var c = 0; c < adds[i].Length; c++) _parts[i].Radius[c] = Mathf.Max(_parts[i].Radius[c], adds[i][c]);
                var (f, s) = Arm(skin);
                (finger, sleeve) = (Mathf.Max(finger, f), Mathf.Max(sleeve, s));
            }

            Glove = Mathf.Clamp(finger - _bareFinger, 0f, 0.012f);
            // A wide cuff of fur gives way: past this it is not the arm that needs the room.
            Sleeve = Mathf.Clamp(sleeve, 0.02f, 0.045f);
        }

        private float[][] Measure(SkinnedMeshRenderer skin)
        {
            var key = Key(skin.sharedMesh);
            if (Read.TryGetValue(key, out var known)) return known;
            var mesh = skin.sharedMesh;
            var bones = skin.bones;
            var binds = mesh.bindposes;
            var adds = new float[_parts.Length][];
            var of = new int[bones.Length];
            var at = new int[_parts.Length];
            for (var i = 0; i < _parts.Length; i++)
            {
                adds[i] = new float[Rings * Turns];
                at[i] = System.Array.IndexOf(bones, _parts[i].Bone);
            }

            for (var b = 0; b < bones.Length; b++) of[b] = System.Array.IndexOf(Names, Core(bones[b]));
            var weights = mesh.boneWeights;
            var vertices = mesh.vertices;
            var step = Mathf.Max(1, vertices.Length / Enough);
            for (var v = 0; v < vertices.Length; v += step)
            {
                var i = of[weights[v].boneIndex0];
                // A mesh that lists only the followers of a bone is measured from the first of them it has.
                if (i < 0 || at[i] < 0) continue;
                var part = _parts[i];
                var p = Quaternion.Inverse(part.Frame) * (binds[at[i]].MultiplyPoint3x4(vertices[v]) * part.Bone.lossyScale.x) - part.Middle;
                if (p.y < part.Low || p.y > part.High) continue;
                var ring = Mathf.Min(Rings - 1, (int)((p.y - part.Low) / (part.High - part.Low) * Rings));
                var turn = Mathf.Min(Turns - 1, (int)((Mathf.Atan2(p.x, p.z) / (2f * Mathf.PI) + 0.5f) * Turns));
                var cell = ring * Turns + turn;
                adds[i][cell] = Mathf.Max(adds[i][cell], Mathf.Sqrt(p.x * p.x + p.z * p.z));
            }

            foreach (var cells in adds) Fill(cells);
            return Read[key] = adds;
        }

        /// <summary>A cell no vertex fell in, between two that have one, is as wide as they are.</summary>
        private static void Fill(float[] cells)
        {
            var had = (float[])cells.Clone();
            for (var r = 0; r < Rings; r++)
                for (var t = 0; t < Turns; t++)
                {
                    if (had[r * Turns + t] > 0f) continue;
                    float a = 0f, b = 0f;
                    for (var d = 1; d <= 3; d++)
                    {
                        if (a <= 0f) a = had[r * Turns + (t + d) % Turns];
                        if (b <= 0f) b = had[r * Turns + (t + Turns - d) % Turns];
                    }

                    if (a <= 0f || b <= 0f) (a, b) = (r > 0 ? had[(r - 1) * Turns + t] : 0f, r < Rings - 1 ? had[(r + 1) * Turns + t] : 0f);
                    if (a > 0f && b > 0f) cells[r * Turns + t] = (a + b) * 0.5f;
                }
        }

        /// <summary>How far a finger and a forearm in this mesh reach from their bones.</summary>
        private (float finger, float sleeve) Arm(SkinnedMeshRenderer skin)
        {
            var key = Key(skin.sharedMesh);
            if (Arms.TryGetValue(key, out var known)) return known;
            var mesh = skin.sharedMesh;
            var bones = skin.bones;
            var binds = mesh.bindposes;
            var weights = mesh.boneWeights;
            var vertices = mesh.vertices;
            float Reach(string name, string next)
            {
                var at = System.Array.FindIndex(bones, b => b != null && b.name == name);
                if (at < 0 || !_kaya.Bones.TryGetValue(next, out var end)) return 0f;
                var way = bones[at].InverseTransformPoint(end.position);
                var length = way.magnitude;
                way /= Mathf.Max(length, 1e-6f);
                var all = new List<float>();
                var core = System.Array.ConvertAll(bones, b => Core(b) == name);
                for (var v = 0; v < vertices.Length; v++)
                {
                    if (!core[weights[v].boneIndex0]) continue;
                    var p = binds[at].MultiplyPoint3x4(vertices[v]);
                    var along = Vector3.Dot(p, way);
                    if (along < length * 0.3f || along > length) continue;
                    all.Add((p - way * along).magnitude * bones[at].lossyScale.x);
                }

                if (all.Count < 6) return 0f;
                all.Sort();
                return all[(int)(all.Count * 0.85f)];
            }

            return Arms[key] = (Mathf.Max(Reach("LeftHandMiddle2", "LeftHandMiddle3"), Reach("RightHandMiddle2", "RightHandMiddle3")),
                Mathf.Max(Reach("LeftForeArm", "LeftHand"), Reach("RightForeArm", "RightHand")));
        }

        /// <summary>The way out of the body, in the world, for a ball of this radius; zero when it is already out.</summary>
        internal Vector3 Out(Vector3 point, float radius)
        {
            if (!_whole) return Vector3.zero;
            var (most, way) = (0f, Vector3.zero);
            foreach (var part in _parts)
            {
                var turn = part.Bone.rotation * part.Frame;
                var p = Quaternion.Inverse(turn) * (point - part.Bone.position) - part.Middle;
                if (p.y < part.Low || p.y > part.High) continue;
                var off = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                var need = At(part, p) + radius - off;
                if (need <= most) continue;
                most = need;
                way = off > 1e-4f ? turn * new Vector3(p.x / off, 0f, p.z / off) : turn * Vector3.forward;
            }

            return way * most;
        }

        private static float At(Part part, Vector3 p)
        {
            var r = Mathf.Clamp((p.y - part.Low) / (part.High - part.Low) * Rings - 0.5f, 0f, Rings - 1f);
            var t = Mathf.Repeat((Mathf.Atan2(p.x, p.z) / (2f * Mathf.PI) + 0.5f) * Turns - 0.5f, Turns);
            int r0 = (int)r, r1 = Mathf.Min(Rings - 1, r0 + 1), t0 = (int)t % Turns, t1 = (t0 + 1) % Turns;
            var a = Mathf.Lerp(part.Radius[r0 * Turns + t0], part.Radius[r0 * Turns + t1], t - (int)t);
            var b = Mathf.Lerp(part.Radius[r1 * Turns + t0], part.Radius[r1 * Turns + t1], t - (int)t);
            return Mathf.Lerp(a, b, r - r0);
        }
    }
}
