using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>The shapes of a modelled face, by their names in the file (ARKit's). "Left" is her own left; right follows left.</summary>
    internal enum FaceShape
    {
        eyeBlinkLeft, eyeBlinkRight, eyeLookDownLeft, eyeLookDownRight, eyeLookInLeft, eyeLookInRight, eyeLookOutLeft, eyeLookOutRight,
        eyeLookUpLeft, eyeLookUpRight, eyeSquintLeft, eyeSquintRight, eyeWideLeft, eyeWideRight,
        jawForward, jawLeft, jawRight, jawOpen, mouthClose, mouthFunnel, mouthPucker, mouthLeft, mouthRight,
        mouthSmileLeft, mouthSmileRight, mouthFrownLeft, mouthFrownRight, mouthDimpleLeft, mouthDimpleRight, mouthStretchLeft, mouthStretchRight,
        mouthRollLower, mouthRollUpper, mouthShrugLower, mouthShrugUpper, mouthPressLeft, mouthPressRight,
        mouthLowerDownLeft, mouthLowerDownRight, mouthUpperUpLeft, mouthUpperUpRight,
        browDownLeft, browDownRight, browInnerUp, browOuterUpLeft, browOuterUpRight,
        cheekPuff, cheekSquintLeft, cheekSquintRight, noseSneerLeft, noseSneerRight, tongueOut
    }

    /// <summary>One shape of the face as its bones do it (Tools/Anahi/a58_ossos.py). What the bones cannot do stayed in the shape of the mesh.</summary>
    [Serializable]
    internal sealed class FaceMove
    {
        public string forma;
        /// <summary>Which of the bones of the face, by their order in the file.</summary>
        public int[] osso;
        /// <summary>Metres at the full shape, in the axes of the file (x to her right, y up, z ahead).</summary>
        public Vector3[] v;
    }

    /// <summary>What the body tells the face in one frame (HeroExpression).</summary>
    internal struct FaceCue
    {
        public float Dt, Time;
        /// <summary>Seconds since the eyes began to shut.</summary>
        public float BlinkAge;
        public bool Hurt, Aiming, Guarding, Intent, Diving, Acting, Restful, Cosy, Flash;
        public ActionKind Action;
        public float Progress;
        public Locomotion State;
        /// <summary>Metres a second, upward.</summary>
        public float Rise;
        /// <summary>-1 at ease, 1 at the utmost.</summary>
        public float Effort;
        public float Flush, Inhale, Opening, Rain, Prayer;
        /// <summary>Where the eyes stray to with nothing to look at, and how far they run ahead of a turn of the head: -1..1, right and up.</summary>
        public Vector2 Glance, Lead;
        /// <summary>How much of the glance is left to somebody busy or running.</summary>
        public float Stray;
        /// <summary>The place in the world being looked at, when there is one.</summary>
        public Vector3 Point;
        public bool Fixed;
        /// <summary>Somebody is talking to her, with this face.</summary>
        public bool Listening;
        public Mood Heard;
    }

    /// <summary>A face held still for a photograph: weights from 0 to 1 by the names of the shapes, nothing else on it.</summary>
    internal sealed class FaceHold
    {
        public readonly Dictionary<string, float> Shapes = new Dictionary<string, float>();
        /// <summary>Degrees to her right and up; the lids go along.</summary>
        public Vector2 Look;
        public float Flush;

        internal FaceHold With(string shape, float weight)
        {
            Shapes[shape] = weight;
            return this;
        }
    }

    /// <summary>
    /// The second output of <see cref="HeroExpression"/>: a face with real lids, brows, lips and eyeballs (Anahí). The
    /// acting is decided there, for both heroes; here it becomes weights of the ARKit shapes and turns of the two eyes.
    /// The eyes jump from place to place and hold what they look at while the head moves under them; the lids ride on them.
    /// </summary>
    internal sealed class ModelledFace
    {
        internal const int Shapes = (int)FaceShape.tongueOut + 1;
        internal static readonly string[] Names = Enum.GetNames(typeof(FaceShape));

        private static readonly int ActingId = Shader.PropertyToID("_ZxActing"), HeadAtId = Shader.PropertyToID("_ZxHeadAt"),
            RightId = Shader.PropertyToID("_ZxHeadRight"), UpId = Shader.PropertyToID("_ZxHeadUp"), AheadId = Shader.PropertyToID("_ZxHeadAhead"),
            MouthId = Shader.PropertyToID("_ZxMouthDepth"), EyeLId = Shader.PropertyToID("_ZxEyeL"), EyeRId = Shader.PropertyToID("_ZxEyeR"),
            LidsId = Shader.PropertyToID("_ZxLids"), PupilId = Shader.PropertyToID("_ZxPupil");

        private sealed class Eye
        {
            public Transform Bone;
            public Quaternion Rest;
            public float Radius, Out, In, Up, Down;
            /// <summary>Degrees to her right and up.</summary>
            public Vector2 Turn;
            /// <summary>The two edges of the lids over the middle of the eye, in radii from its centre, and what each of <see cref="LidShapes"/> adds.</summary>
            public float Upper = 0.50f, Lower = -0.58f;
            public readonly float[] UpperBy = { -0.86f, -0.10f, 0.14f, 0.14f, -0.26f }, LowerBy = { 0.20f, 0.12f, -0.05f, 0.03f, -0.05f };
        }

        /// <summary>The shapes that move the edges of the lids, left ones.</summary>
        private static readonly FaceShape[] LidShapes =
        {
            FaceShape.eyeBlinkLeft, FaceShape.eyeSquintLeft, FaceShape.eyeWideLeft, FaceShape.eyeLookUpLeft, FaceShape.eyeLookDownLeft
        };

        private readonly SkinnedMeshRenderer _skin, _balls;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly int[] _index = new int[Shapes];
        /// <summary>Two shapes more, "eyeBlinkHalfLeft/Right": they push the lids out half way down, so that a lid rolls over the ball instead of cutting through it.</summary>
        private readonly int[] _arc = { -1, -1 };
        private readonly float[] _goal = new float[Shapes], _now = new float[Shapes], _sent = new float[Shapes];
        private readonly Eye _left, _right;
        private readonly Transform _root, _frame;
        /// <summary>From the upright axes of the head (x to her right, y up, z ahead) to those of the bone that carries the eyes.</summary>
        private readonly Quaternion _upright;
        private readonly Vector3 _middle;
        // Half the width at the eyes, eyes to chin, eyes to the tip of the nose, metres, and where the inside of the mouth begins and ends.
        private float _half = 0.066f, _chin = 0.10f, _nose = 0.040f;
        private Vector2 _mouth = new Vector2(0.004f, -0.045f);

        /// <summary>The names the mesh came without. The face does without them.</summary>
        internal readonly List<string> Missing = new List<string>();
        /// <summary>The edges of both lids were found on the mesh, instead of being taken for granted.</summary>
        internal bool Measured { get; private set; }
        internal bool HasEyes => _left != null && _right != null;

        /// <summary>
        /// Reads the face at the bind pose of the head, wherever the visual stands. Returns null without a bone to hang the eyes on.
        /// </summary>
        internal static ModelledFace Fit(Transform root, SkinnedMeshRenderer skin, SkinnedMeshRenderer balls, IReadOnlyDictionary<string, Transform> bones, EyeData[] eyes,
            string[] faceBones = null, FaceMove[] faceMoves = null)
        {
            if (skin == null || skin.sharedMesh == null || !bones.TryGetValue("Head", out var head)) return null;
            return new ModelledFace(root, skin, balls, head, bones, eyes, faceBones, faceMoves);
        }

        private ModelledFace(Transform root, SkinnedMeshRenderer skin, SkinnedMeshRenderer balls, Transform head, IReadOnlyDictionary<string, Transform> bones, EyeData[] eyes,
            string[] faceBones, FaceMove[] faceMoves)
        {
            _root = root;
            _skin = skin;
            _balls = balls;
            for (var i = 0; i < Shapes; i++)
            {
                _index[i] = skin.sharedMesh.GetBlendShapeIndex(Names[i]);
                if (_index[i] < 0) Missing.Add(Names[i]);
            }

            _arc[0] = skin.sharedMesh.GetBlendShapeIndex("eyeBlinkHalfLeft");
            _arc[1] = skin.sharedMesh.GetBlendShapeIndex("eyeBlinkHalfRight");

            Hang(root, bones, faceBones, faceMoves);
            var turn = Quaternion.Inverse(root.rotation);
            foreach (var name in new[] { "LeftEye", "RightEye" })
            {
                if (!bones.TryGetValue(name, out var bone)) continue;
                var data = eyes != null ? Array.Find(eyes, e => e != null && e.osso == name) : null;
                var eye = new Eye
                {
                    Bone = bone, Rest = bone.localRotation, Radius = data != null && data.raio > 0f ? data.raio : 0.0135f,
                    Out = Limit(data?.fora, 24f), In = Limit(data?.dentro, 24f), Up = Limit(data?.cima, 15f), Down = Limit(data?.baixo, 18f)
                };
                if (name == "LeftEye") _left = eye;
                else _right = eye;
            }

            _frame = _left != null ? _left.Bone.parent : head;
            _upright = Quaternion.Inverse(_frame.rotation) * root.rotation;
            var between = HasEyes ? (_left.Bone.position + _right.Bone.position) * 0.5f : head.position + root.rotation * new Vector3(0f, 0.07f, 0.05f);
            _middle = _frame.InverseTransformPoint(between);
            if (HasEyes && skin.sharedMesh.isReadable) Survey(turn, between, head);
        }

        // ------------------------------------------------------------------------------------------------ bones

        /// <summary>
        /// The bones of the face, each a point of the skin that only slides: lids, brows, cheeks, lips, jaw line, chin, throat, teeth and tongue. They do
        /// most of every shape, and the mesh carries the rest, so a clip or a gesture may also move them on its own.
        /// </summary>
        private Transform[] _points = Array.Empty<Transform>();
        private Vector3[] _pointRest, _pointNow;
        /// <summary>For each shape, and the two of the half shut lids after them: the bones it moves, and how far in the space of the head.</summary>
        private readonly int[][] _pulls = new int[Shapes + 2][];
        private readonly Vector3[][] _pullBy = new Vector3[Shapes + 2][];
        private readonly float[] _arcSent = new float[2];

        internal int FaceBones => _points.Length;

        private void Hang(Transform root, IReadOnlyDictionary<string, Transform> bones, string[] names, FaceMove[] moves)
        {
            if (names == null || names.Length == 0 || moves == null) return;
            var points = new Transform[names.Length];
            for (var i = 0; i < names.Length; i++)
                if (!bones.TryGetValue(names[i], out points[i]))
                {
                    Debug.LogError("Rosto: o esqueleto veio sem o osso " + names[i] + "; as expressões saem pela metade.");
                    return;
                }

            foreach (var move in moves)
            {
                var shape = Array.IndexOf(Names, move.forma);
                if (shape < 0) shape = move.forma == "eyeBlinkHalfLeft" ? Shapes : move.forma == "eyeBlinkHalfRight" ? Shapes + 1 : -1;
                if (shape < 0) continue;
                _pulls[shape] = move.osso;
                _pullBy[shape] = new Vector3[move.v.Length];
                for (var k = 0; k < move.v.Length; k++) _pullBy[shape][k] = points[move.osso[k]].parent.InverseTransformVector(root.TransformVector(move.v[k]));
            }

            _points = points;
            _pointRest = Array.ConvertAll(points, p => p.localPosition);
            _pointNow = new Vector3[points.Length];
        }

        private void Pull()
        {
            Array.Copy(_pointRest, _pointNow, _pointNow.Length);
            for (var s = 0; s < Shapes + 2; s++)
            {
                var w = s < Shapes ? _sent[s] : _arcSent[s - Shapes];
                var on = _pulls[s];
                if (w == 0f || on == null) continue;
                var by = _pullBy[s];
                for (var k = 0; k < on.Length; k++) _pointNow[on[k]] += by[k] * w;
            }

            for (var i = 0; i < _points.Length; i++) _points[i].localPosition = _pointNow[i];
        }

        /// <summary>How far a point of the skin goes with the bones when this shape is full, in the units and axes of the mesh.</summary>
        private Vector3 Carried(int shape, int vertex, BoneWeight[] weights, Transform[] bones, Matrix4x4 fromHead)
        {
            if (_pulls[shape] == null || weights.Length <= vertex) return Vector3.zero;
            var w = weights[vertex];
            var sum = Vector3.zero;
            for (var k = 0; k < _pulls[shape].Length; k++)
            {
                var point = _points[_pulls[shape][k]];
                var share = (bones[w.boneIndex0] == point ? w.weight0 : 0f) + (bones[w.boneIndex1] == point ? w.weight1 : 0f) + (bones[w.boneIndex2] == point ? w.weight2 : 0f) +
                    (bones[w.boneIndex3] == point ? w.weight3 : 0f);
                if (share > 0f) sum += _pullBy[shape][k] * share;
            }

            return fromHead.MultiplyVector(sum);
        }

        private static float Limit(float? degrees, float otherwise) => degrees > 0f ? degrees.Value : otherwise;

        // ------------------------------------------------------------------------------------------------ measures

        /// <summary>
        /// Finds on the mesh what the shaders need to know: how wide the face is, where the chin and the nose are, where the
        /// lids part and how each shape moves them.
        /// </summary>
        private void Survey(Quaternion turn, Vector3 between, Transform head)
        {
            var mesh = _skin.sharedMesh;
            var bones = _skin.bones;
            var binds = mesh.bindposes;
            var at = Array.IndexOf(bones, head);
            var toWorld = at >= 0 && at < binds.Length ? head.localToWorldMatrix * binds[at] : _skin.transform.localToWorldMatrix;
            var points = mesh.vertices;
            _weights = _points.Length > 0 ? mesh.boneWeights : Array.Empty<BoneWeight>();
            _fromHead = toWorld.inverse * head.localToWorldMatrix;
            for (var i = 0; i < points.Length; i++) points[i] = turn * (toWorld.MultiplyPoint3x4(points[i]) - between);

            var materials = _skin.sharedMaterials;
            int flesh = 0;
            for (var s = 1; s < mesh.subMeshCount; s++)
                if (mesh.GetIndexCount(s) > mesh.GetIndexCount(flesh)) flesh = s;
            for (var s = 0; s < mesh.subMeshCount; s++)
            {
                if (s == flesh || s >= materials.Length || materials[s] == null || !materials[s].name.Contains("_boca_")) continue;
                float near = float.NegativeInfinity, far = float.PositiveInfinity;
                foreach (var i in mesh.GetIndices(s))
                {
                    near = Mathf.Max(near, points[i].z);
                    far = Mathf.Min(far, points[i].z);
                }

                if (near - far > 0.005f) _mouth = new Vector2(near, far);
            }

            var left = turn * (_left.Bone.position - between);
            var right = turn * (_right.Bone.position - between);
            float half = 0f, chin = 0f, nose = 0f;
            int upperL = -1, lowerL = -1, upperR = -1, lowerR = -1;
            foreach (var i in mesh.GetIndices(flesh))
            {
                var p = points[i];
                if (Mathf.Abs(p.y) < 0.010f && p.z > -0.045f) half = Mathf.Max(half, Mathf.Abs(p.x));
                if (Mathf.Abs(p.x) < 0.012f && p.z > -0.020f) chin = Mathf.Max(chin, -p.y);
                if (Mathf.Abs(p.x) < 0.020f) nose = Mathf.Max(nose, p.z);
                Edge(p - left, _left.Radius, i, points, ref upperL, ref lowerL);
                Edge(p - right, _right.Radius, i, points, ref upperR, ref lowerR);
            }

            if (half > 0.045f && half < 0.10f) _half = half;
            if (chin > 0.06f && chin < 0.16f) _chin = chin;
            if (nose > 0.012f && nose < 0.08f) _nose = nose;
            var moves = new Vector3[points.Length];
            var found = Lids(_left, left, upperL, lowerL, 0, mesh, points, moves, turn, toWorld);
            Measured = Lids(_right, right, upperR, lowerR, 1, mesh, points, moves, turn, toWorld) && found;
            _weights = null;
        }

        // Only while the face is measured.
        private BoneWeight[] _weights;
        private Matrix4x4 _fromHead;

        // The lowest point over the middle of the eye and the highest one under it, on the front of the ball.
        private static void Edge(Vector3 p, float radius, int i, Vector3[] points, ref int upper, ref int lower)
        {
            if (Mathf.Abs(p.x) > 0.22f * radius || p.z < 0.70f * radius || Mathf.Abs(p.y) > 1.1f * radius) return;
            if (p.y > 0f && (upper < 0 || points[i].y < points[upper].y)) upper = i;
            if (p.y <= 0f && (lower < 0 || points[i].y > points[lower].y)) lower = i;
        }

        private bool Lids(Eye eye, Vector3 centre, int upper, int lower, int side, Mesh mesh, Vector3[] points, Vector3[] moves, Quaternion turn, Matrix4x4 toWorld)
        {
            if (upper < 0 || lower < 0 || points[upper].y - points[lower].y < 0.25f * eye.Radius) return false;
            eye.Upper = (points[upper].y - centre.y) / eye.Radius;
            eye.Lower = (points[lower].y - centre.y) / eye.Radius;
            for (var k = 0; k < LidShapes.Length; k++)
            {
                var shape = _index[(int)LidShapes[k] + side];
                if (shape < 0) continue;
                mesh.GetBlendShapeFrameVertices(shape, mesh.GetBlendShapeFrameCount(shape) - 1, moves, null, null);
                var whole = (int)LidShapes[k] + side;
                eye.UpperBy[k] = (turn * toWorld.MultiplyVector(moves[upper] + Carried(whole, upper, _weights, _skin.bones, _fromHead))).y / eye.Radius;
                eye.LowerBy[k] = (turn * toWorld.MultiplyVector(moves[lower] + Carried(whole, lower, _weights, _skin.bones, _fromHead))).y / eye.Radius;
            }

            return true;
        }

        // ------------------------------------------------------------------------------------------------ poses

        private readonly struct Part
        {
            public readonly FaceShape Shape;
            public readonly float Weight;
            public readonly bool Both;

            public Part(FaceShape shape, float weight, bool both)
            {
                Shape = shape;
                Weight = weight;
                Both = both;
            }
        }

        private static Part Two(FaceShape left, float weight) => new Part(left, weight, true);
        private static Part One(FaceShape shape, float weight) => new Part(shape, weight, false);

        private static readonly Part[] Rest = { Two(FaceShape.mouthSmileLeft, 0.05f) };
        private static readonly Part[] Warm =
        {
            Two(FaceShape.mouthSmileLeft, 0.34f), Two(FaceShape.cheekSquintLeft, 0.18f), Two(FaceShape.eyeSquintLeft, 0.12f), One(FaceShape.browInnerUp, 0.08f),
            Two(FaceShape.browOuterUpLeft, 0.06f)
        };
        private static readonly Part[] Joy =
        {
            Two(FaceShape.mouthSmileLeft, 0.68f), Two(FaceShape.cheekSquintLeft, 0.45f), Two(FaceShape.eyeSquintLeft, 0.30f), Two(FaceShape.mouthDimpleLeft, 0.18f),
            Two(FaceShape.mouthUpperUpLeft, 0.12f), One(FaceShape.browInnerUp, 0.18f), Two(FaceShape.browOuterUpLeft, 0.16f)
        };
        private static readonly Part[] Laugh =
        {
            Two(FaceShape.mouthSmileLeft, 0.82f), Two(FaceShape.cheekSquintLeft, 0.72f), Two(FaceShape.eyeSquintLeft, 0.55f), Two(FaceShape.eyeBlinkLeft, 0.18f),
            One(FaceShape.jawOpen, 0.34f), Two(FaceShape.mouthUpperUpLeft, 0.30f), One(FaceShape.browInnerUp, 0.28f), Two(FaceShape.browOuterUpLeft, 0.20f)
        };
        private static readonly Part[] Sad =
        {
            One(FaceShape.browInnerUp, 0.68f), Two(FaceShape.browDownLeft, 0.12f), Two(FaceShape.mouthFrownLeft, 0.46f), One(FaceShape.mouthShrugLower, 0.24f),
            Two(FaceShape.eyeBlinkLeft, 0.16f), Two(FaceShape.eyeSquintLeft, 0.08f), Two(FaceShape.mouthPressLeft, 0.14f)
        };
        private static readonly Part[] Worry =
        {
            One(FaceShape.browInnerUp, 0.52f), Two(FaceShape.browDownLeft, 0.18f), Two(FaceShape.mouthPressLeft, 0.20f), Two(FaceShape.mouthFrownLeft, 0.20f),
            Two(FaceShape.mouthStretchLeft, 0.10f)
        };
        private static readonly Part[] Fear =
        {
            Two(FaceShape.eyeWideLeft, 0.62f), One(FaceShape.browInnerUp, 0.80f), Two(FaceShape.browOuterUpLeft, 0.26f), Two(FaceShape.mouthStretchLeft, 0.40f),
            One(FaceShape.jawOpen, 0.13f), Two(FaceShape.mouthFrownLeft, 0.18f)
        };
        private static readonly Part[] Surprise =
        {
            Two(FaceShape.eyeWideLeft, 0.55f), One(FaceShape.browInnerUp, 0.58f), Two(FaceShape.browOuterUpLeft, 0.60f), One(FaceShape.jawOpen, 0.20f),
            One(FaceShape.mouthFunnel, 0.14f)
        };
        private static readonly Part[] Think =
        {
            One(FaceShape.browDownLeft, 0.24f), One(FaceShape.browOuterUpRight, 0.48f), One(FaceShape.browInnerUp, 0.10f), One(FaceShape.mouthPucker, 0.14f),
            One(FaceShape.mouthLeft, 0.24f), Two(FaceShape.eyeSquintLeft, 0.15f)
        };
        private static readonly Part[] Stern =
        {
            Two(FaceShape.browDownLeft, 0.78f), Two(FaceShape.eyeSquintLeft, 0.34f), Two(FaceShape.noseSneerLeft, 0.20f), Two(FaceShape.mouthPressLeft, 0.34f),
            Two(FaceShape.mouthFrownLeft, 0.24f), One(FaceShape.jawForward, 0.10f)
        };
        // Teeth set, for the heavy blow and whatever else takes all she has.
        private static readonly Part[] Strain =
        {
            Two(FaceShape.browDownLeft, 0.72f), Two(FaceShape.eyeSquintLeft, 0.42f), Two(FaceShape.noseSneerLeft, 0.38f), Two(FaceShape.cheekSquintLeft, 0.32f),
            Two(FaceShape.mouthStretchLeft, 0.32f), Two(FaceShape.mouthLowerDownLeft, 0.46f), Two(FaceShape.mouthUpperUpLeft, 0.34f)
        };
        private static readonly Part[] Pain =
        {
            Two(FaceShape.browDownLeft, 0.66f), One(FaceShape.browInnerUp, 0.34f), Two(FaceShape.eyeSquintLeft, 0.72f), Two(FaceShape.eyeBlinkLeft, 0.30f),
            Two(FaceShape.cheekSquintLeft, 0.55f), Two(FaceShape.noseSneerLeft, 0.46f), Two(FaceShape.mouthStretchLeft, 0.48f), Two(FaceShape.mouthLowerDownLeft, 0.44f),
            Two(FaceShape.mouthUpperUpLeft, 0.32f), Two(FaceShape.mouthFrownLeft, 0.20f), One(FaceShape.jawOpen, 0.10f)
        };
        private static readonly Part[] Blow =
        {
            Two(FaceShape.browDownLeft, 0.42f), Two(FaceShape.eyeSquintLeft, 0.20f), Two(FaceShape.noseSneerLeft, 0.14f), Two(FaceShape.mouthPressLeft, 0.26f)
        };
        private static readonly Part[] Guard =
        {
            Two(FaceShape.browDownLeft, 0.36f), Two(FaceShape.eyeSquintLeft, 0.18f), Two(FaceShape.mouthPressLeft, 0.14f)
        };
        // The bow: her right eye looks along the arrow, the other narrows.
        private static readonly Part[] Sight =
        {
            One(FaceShape.browDownLeft, 0.42f), One(FaceShape.browDownRight, 0.22f), One(FaceShape.eyeSquintLeft, 0.66f), One(FaceShape.eyeBlinkLeft, 0.30f),
            One(FaceShape.eyeSquintRight, 0.20f), One(FaceShape.cheekSquintLeft, 0.34f), Two(FaceShape.mouthPressLeft, 0.18f)
        };
        private static readonly Part[] Falling =
        {
            Two(FaceShape.eyeWideLeft, 0.55f), One(FaceShape.browInnerUp, 0.46f), Two(FaceShape.browOuterUpLeft, 0.30f), One(FaceShape.jawOpen, 0.10f),
            Two(FaceShape.mouthStretchLeft, 0.18f)
        };
        private static readonly Part[] Breathless =
        {
            One(FaceShape.browInnerUp, 0.20f), Two(FaceShape.noseSneerLeft, 0.05f), Two(FaceShape.mouthLowerDownLeft, 0.10f)
        };
        private static readonly Part[] HeldBreath =
        {
            One(FaceShape.cheekPuff, 0.24f), Two(FaceShape.mouthPressLeft, 0.26f), Two(FaceShape.eyeSquintLeft, 0.14f)
        };
        private static readonly Part[] InRain =
        {
            Two(FaceShape.eyeSquintLeft, 0.42f), Two(FaceShape.browDownLeft, 0.30f), Two(FaceShape.mouthPressLeft, 0.12f)
        };
        private static readonly Part[] Bowed = { One(FaceShape.browInnerUp, 0.14f), Two(FaceShape.mouthPressLeft, 0.08f) };

        private static Part[] PoseOf(Mood mood) => mood switch
        {
            Mood.Warm => Warm, Mood.Joy => Joy, Mood.Laugh => Laugh, Mood.Sad => Sad, Mood.Worry => Worry, Mood.Fear => Fear, Mood.Surprise => Surprise,
            Mood.Think => Think, Mood.Stern => Stern, Mood.Strain => Strain, _ => Rest
        };

        /// <summary>The whole pose of a mood, or of pain (null), to be held for a photograph.</summary>
        internal static FaceHold Portrait(Mood? mood)
        {
            var hold = new FaceHold();
            foreach (var part in mood.HasValue ? PoseOf(mood.Value) : Pain)
            {
                hold.Shapes[Names[(int)part.Shape]] = part.Weight;
                if (part.Both) hold.Shapes[Names[(int)part.Shape + 1]] = part.Weight;
            }

            return hold;
        }

        // Weights lie over one another without ever passing 1.
        private void Lay(Part[] pose, float share)
        {
            if (share <= 0.001f) return;
            foreach (var part in pose)
            {
                Lay(part.Shape, part.Weight * share);
                if (part.Both) Lay(part.Shape + 1, part.Weight * share);
            }
        }

        private void Lay(FaceShape shape, float weight)
        {
            ref var w = ref _goal[(int)shape];
            w += (1f - w) * Mathf.Clamp01(weight);
        }

        // ------------------------------------------------------------------------------------------------ moods

        private Mood _mood;
        private float _moodFor, _moodShare, _pain, _scare, _scared = -9f, _calm, _nextWhim = 5f, _whims;

        /// <summary>A mood that passes.</summary>
        internal void Feel(Mood mood, float seconds, float share)
        {
            _mood = mood;
            _moodFor = seconds;
            _moodShare = Mathf.Clamp01(share);
        }

        // With nothing to do, now and then something crosses her mind. A clock of its own: the game's dice are not touched.
        private void Whims(in FaceCue cue)
        {
            if (!cue.Restful || cue.Listening || _moodFor > 0f)
            {
                if (!cue.Restful) _calm = 0f;
                return;
            }

            _calm += cue.Dt;
            if (_calm < _nextWhim) return;
            _whims += 1f;
            var dice = Mathf.Repeat(_whims * 0.618f + Mathf.Sin(cue.Time) * 0.13f, 1f);
            _calm = 0f;
            _nextWhim = 6f + 7f * Mathf.Repeat(_whims * 0.414f, 1f);
            if (dice < 0.50f) Feel(Mood.Warm, 2.2f + 2f * dice, 0.75f);
            else if (dice < 0.72f) Feel(Mood.Think, 1.8f, 0.55f);
        }

        private static float Smooth(float a, float b, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, value));

        /// <summary>One frame of acting.</summary>
        internal void Act(in FaceCue cue)
        {
            Array.Clear(_goal, 0, Shapes);
            var dt = cue.Dt;
            _pain = Mathf.MoveTowards(_pain, cue.Hurt ? 1f : 0f, dt * (cue.Hurt ? 14f : 1.8f));
            // Lightning strikes twice: the second flash finds her warned.
            if (cue.Flash && cue.Time - _scared > 3.5f) _scared = cue.Time;
            var since = cue.Time - _scared;
            _scare = Smooth(0.05f, 0.16f, since) * Smooth(1.35f, 0.45f, since);
            Whims(cue);
            _moodFor -= dt;

            var busy = Mathf.Max(Mathf.Max(_pain, _scare), cue.Intent || cue.Acting || cue.Aiming ? 1f : 0f);
            var gentle = 1f - Mathf.Max(busy, cue.Prayer);
            Lay(Rest, gentle);
            Drift(cue.Time, gentle);
            // By the fire, or sitting down to rest.
            if (cue.Cosy) Lay(Warm, 0.5f * gentle);
            if (_moodFor > 0f) Lay(PoseOf(_mood), _moodShare * gentle);
            else if (cue.Listening)
            {
                // She answers the other's face with half of it; nobody's anger is thrown back.
                Lay(Warm, 0.35f * gentle);
                var back = cue.Heard switch
                {
                    Mood.Laugh => Mood.Joy, Mood.Fear => Mood.Worry, Mood.Strain => Mood.Worry, Mood.Stern => Mood.Calm, Mood.Think => Mood.Calm, _ => cue.Heard
                };
                if (back != Mood.Calm) Lay(PoseOf(back), 0.55f * gentle);
            }

            var effort = Mathf.Max(0f, cue.Effort) * (1f - 0.7f * _pain);
            Lay(FaceShape.browDownLeft, 0.26f * effort);
            Lay(FaceShape.browDownRight, 0.26f * effort);
            Lay(FaceShape.eyeSquintLeft, 0.14f * effort);
            Lay(FaceShape.eyeSquintRight, 0.14f * effort);
            Lay(InRain, cue.Rain * (1f - _scare));
            Lay(Breathless, cue.Flush);
            Lay(FaceShape.mouthFunnel, 0.10f * cue.Flush * cue.Inhale);
            var jaw = cue.Opening * 0.36f;
            if (cue.Aiming) Lay(Sight, 1f);
            else if (cue.Guarding) Lay(Guard, 1f);
            else if (cue.Intent) Lay(Guard, 0.45f);
            if (cue.Acting) jaw *= Blows(cue);
            if (cue.State == Locomotion.Airborne)
            {
                Lay(Falling, 0.35f * Smooth(1.5f, 4.5f, cue.Rise) + Smooth(3f, 11f, -cue.Rise));
                jaw *= 0.6f;
            }
            else if (cue.State == Locomotion.Gliding) Lay(Warm, 0.7f * gentle);
            if (cue.Diving)
            {
                Lay(HeldBreath, 1f);
                jaw = 0f;
            }

            Lay(Fear, 0.85f * _scare);
            Lay(Pain, _pain);
            Lay(Bowed, cue.Prayer);
            Lay(FaceShape.jawOpen, jaw * (1f - cue.Prayer));
            Settle(_goal);

            // Moods come and go slowly; a blow or a fright does not wait.
            var quick = Mathf.Lerp(0.45f, 1.5f, Mathf.Max(busy, cue.State == Locomotion.Airborne ? 0.7f : 0f));
            for (var i = (int)FaceShape.eyeSquintLeft; i < Shapes; i++)
                _now[i] = Mathf.Lerp(_now[i], _goal[i], 1f - Mathf.Exp(-Pace((FaceShape)i) * quick * dt));

            Aim(cue);
            var shut = Mathf.Max(Blink(cue.BlinkAge, cue.Hurt), Mathf.SmoothStep(0f, 1f, cue.Prayer));
            // What the pose itself closes (a narrowed eye, a wince) follows at the pace of the lids.
            for (var i = 0; i < 2; i++) _close[i] = Mathf.Lerp(_close[i], _goal[i], 1f - Mathf.Exp(-13f * dt));
            Lids(shut);
            Send(cue.Flush);
        }

        private readonly float[] _close = new float[2];

        // The clenched teeth of a blow, and how much of the shout is left to the jaw.
        private float Blows(in FaceCue cue)
        {
            var p = cue.Progress;
            var hold = Smooth(0.02f, 0.16f, p) * Smooth(0.95f, 0.62f, p);
            switch (cue.Action)
            {
                case ActionKind.SlashHeavy:
                    Lay(Strain, hold);
                    return Mathf.Lerp(0.25f, 0.9f, Smooth(0.42f, 0.60f, p));
                case ActionKind.ClimbJump:
                case ActionKind.Vault:
                    Lay(Strain, 0.55f * hold);
                    return 0.6f;
                case ActionKind.SlashLight:
                case ActionKind.Thrust:
                case ActionKind.Punch:
                case ActionKind.Kick:
                case ActionKind.Throw:
                    Lay(Blow, hold);
                    return 0.85f;
                case ActionKind.Parry:
                    Lay(Blow, 0.8f * hold);
                    return 0.6f;
                case ActionKind.Land:
                    Lay(Blow, 0.5f * hold);
                    return 0.5f;
                case ActionKind.Pickup:
                    Lay(FaceShape.browInnerUp, 0.10f * hold);
                    return 0.5f;
                default:
                    return 1f;
            }
        }

        // A face that waits is never quite still, nor the same on both sides.
        private void Drift(float t, float share)
        {
            float Wave(float at, float pace) => Mathf.Max(0f, Mathf.PerlinNoise(at, t * pace) * 2f - 1f);
            Lay(FaceShape.browInnerUp, 0.14f * share * Wave(3.1f, 0.23f));
            Lay(FaceShape.browOuterUpLeft, 0.12f * share * Wave(11.7f, 0.19f));
            Lay(FaceShape.browOuterUpRight, 0.12f * share * Wave(12.4f, 0.19f));
            Lay(FaceShape.mouthPressLeft, 0.12f * share * Wave(23.9f, 0.27f));
            Lay(FaceShape.mouthPressRight, 0.12f * share * Wave(24.3f, 0.27f));
            Lay(FaceShape.mouthSmileLeft, 0.08f * share * Wave(37.2f, 0.17f));
            Lay(FaceShape.eyeSquintLeft, 0.08f * share * Wave(41.5f, 0.21f));
            Lay(FaceShape.eyeSquintRight, 0.08f * share * Wave(41.5f, 0.21f));
        }

        private static float Pace(FaceShape shape) => shape <= FaceShape.eyeWideRight ? 13f : shape == FaceShape.jawOpen ? 20f : shape <= FaceShape.mouthUpperUpRight ? 12f : 10f;

        /// <summary>Muscles that pull against each other share the pull: no shape may undo or double another.</summary>
        internal static void Settle(float[] w)
        {
            for (var side = 0; side < 2; side++)
            {
                Against(w, FaceShape.mouthSmileLeft + side, FaceShape.mouthFrownLeft + side, 0.9f);
                Against(w, FaceShape.eyeSquintLeft + side, FaceShape.eyeWideLeft + side, 0.9f);
                Against(w, FaceShape.browDownLeft + side, FaceShape.browOuterUpLeft + side, 0.8f);
                // Lips that part cannot press.
                w[(int)FaceShape.mouthPressLeft + side] *= 1f - Mathf.Clamp01(2.5f * w[(int)FaceShape.jawOpen] + 1.5f * w[(int)FaceShape.mouthLowerDownLeft + side]);
                w[(int)FaceShape.mouthLowerDownLeft + side] *= 1f - 0.5f * w[(int)FaceShape.jawOpen];
            }

            w[(int)FaceShape.mouthFunnel] *= 1f - 0.7f * Mathf.Max(w[(int)FaceShape.mouthSmileLeft], w[(int)FaceShape.mouthStretchLeft]);
            w[(int)FaceShape.mouthPucker] *= 1f - 0.8f * Mathf.Max(w[(int)FaceShape.mouthSmileLeft], w[(int)FaceShape.mouthStretchLeft]);
            w[(int)FaceShape.mouthClose] = Mathf.Min(w[(int)FaceShape.mouthClose], w[(int)FaceShape.jawOpen]);
            w[(int)FaceShape.cheekPuff] *= 1f - w[(int)FaceShape.jawOpen];
            w[(int)FaceShape.browInnerUp] *= 1f - 0.35f * Mathf.Min(w[(int)FaceShape.browDownLeft], w[(int)FaceShape.browDownRight]);
        }

        private static void Against(float[] w, FaceShape a, FaceShape b, float share)
        {
            var both = Mathf.Min(w[(int)a], w[(int)b]) * share;
            w[(int)a] -= both;
            w[(int)b] -= both;
        }

        // ------------------------------------------------------------------------------------------------ eyes

        private const float Down = 0.070f, Kept = 0.100f, Up = 0.190f;

        /// <summary>Shut in 70 ms, open again in 190.</summary>
        internal static float Blink(float age, bool hurt = false)
        {
            var kept = hurt ? 0.16f : Kept;
            return age < 0f ? 0f : Mathf.SmoothStep(0f, 1f, age / Down) * (1f - Mathf.SmoothStep(0f, 1f, (age - kept) / Up));
        }

        private Vector2 _aim, _miss, _tremor, _glance;
        private float _missAge, _missFor, _near, _nextTremor, _glanced = -9f;
        private int _tremors;
        private bool _aimed, _steady;
        private Vector3 _course;

        /// <summary>The eyes have just made a long jump: a blink goes well with it.</summary>
        internal bool Leapt { get; private set; }

        internal Vector2 TurnOf(bool left) => left ? _left?.Turn ?? Vector2.zero : _right?.Turn ?? Vector2.zero;

        /// <summary>Between the edges of the lids over the middle of an eye now, in radii of the ball.</summary>
        internal float LidGap(bool left)
        {
            var lids = Edges(left ? _left : _right, left ? 0 : 1);
            return lids.x - lids.y;
        }

        private static Vector2 Angles(Vector3 d) =>
            new Vector2(Mathf.Atan2(d.x, d.z), Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z))) * Mathf.Rad2Deg;

        private void Aim(in FaceCue cue)
        {
            Leapt = false;
            if (!HasEyes || cue.Dt <= 0f) return;
            var turn = _frame.rotation * _upright;
            var back = Quaternion.Inverse(turn);
            var from = _frame.TransformPoint(_middle);
            // Where the head points on the body, without the nods of each step: the eyes take those back. In a blow it is ahead.
            var ahead = Quaternion.Inverse(_root.rotation) * (turn * Vector3.forward);
            if (cue.Acting) ahead = Vector3.Lerp(ahead, Vector3.forward, 0.7f).normalized;
            _course = _steady && Vector3.Dot(_course, ahead) > 0.5f ? Vector3.Lerp(_course, ahead, 1f - Mathf.Exp(-2.9f * cue.Dt)).normalized : ahead;
            _steady = true;

            Tremble(cue);
            // Every glance of the drawn face would be nervous on eyes of this size: each place is held for a while.
            if (cue.Time - _glanced > 2.3f && _glance != cue.Glance)
            {
                _glance = cue.Glance;
                _glanced = cue.Time;
            }

            var glance = _glance * cue.Stray;
            Vector2 goal;
            var far = 5f;
            if (cue.Fixed)
            {
                var to = cue.Point - from;
                far = to.magnitude;
                goal = Angles(back * to);
                // What is behind her is not stared at from the corner of the eyes: they only lean that way.
                goal *= Mathf.Lerp(0.15f, 1f, Mathf.InverseLerp(100f, 55f, goal.magnitude));
            }
            else
            {
                var course = Quaternion.LookRotation(_root.rotation * _course, turn * Vector3.up);
                goal = Angles(back * (course * (Quaternion.Euler(-17f * glance.y, 26f * glance.x, 0f) * Vector3.forward))) +
                       new Vector2(18f * cue.Lead.x, 14f * cue.Lead.y);
                // With nothing to hold on to, a head thrown about by a blow takes the eyes along before they reach their corners.
                goal /= 1f + goal.magnitude / 28f;
            }

            goal = Within(goal + _tremor);
            // A place that jumps is reached by a saccade; one that glides, or a head that sways, is simply followed.
            var jump = goal - _aim;
            if (!_aimed) _aimed = true;
            else if (jump.magnitude > 1.2f + 260f * cue.Dt)
            {
                _miss = Current() - goal;
                _missAge = 0f;
                _missFor = 0.021f + 0.0022f * _miss.magnitude;
                Leapt = _miss.magnitude > 17f;
            }

            _aim = goal;
            _missAge += cue.Dt;
            var half = 0.5f * Vector3.Distance(_left.Bone.position, _right.Bone.position);
            _near = Mathf.Lerp(_near, Mathf.Atan2(half, Mathf.Max(0.22f, far)) * Mathf.Rad2Deg, 1f - Mathf.Exp(-9f * cue.Dt));
            Turn(Current(), _near);
        }

        private Vector2 Current()
        {
            var u = _missFor > 0f ? Mathf.Clamp01(_missAge / _missFor) : 1f;
            return _aim + _miss * (1f - u * u * u * (10f - 15f * u + 6f * u * u));
        }

        // The eyes are never quite still on what they hold: a hop of a fraction of a degree, and from eye to eye of who is talking.
        private void Tremble(in FaceCue cue)
        {
            _nextTremor -= cue.Dt;
            if (_nextTremor > 0f) return;
            _tremors++;
            float a = Mathf.Repeat(_tremors * 0.618f, 1f) * 2f - 1f, b = Mathf.Repeat(_tremors * 0.755f, 1f) * 2f - 1f;
            _nextTremor = 0.45f + 0.55f * (a + 1f) + (cue.Listening ? 0.6f : 0f);
            _tremor = cue.Listening ? new Vector2(a > 0f ? 1.3f : -1.3f, b * 1.1f - 0.4f) : new Vector2(a, b * 0.7f) * (cue.Aiming ? 0.15f : 0.5f);
        }

        // Both eyes go together: neither side may pass what the tighter eye can do.
        private Vector2 Within(Vector2 look)
        {
            var wide = look.x > 0f ? Mathf.Min(_right.Out, _left.In) : Mathf.Min(_left.Out, _right.In);
            var high = look.y > 0f ? Mathf.Min(_left.Up, _right.Up) : Mathf.Min(_left.Down, _right.Down);
            var reach = new Vector2(look.x / wide, look.y / high).magnitude;
            return reach > 1f ? look / reach : look;
        }

        private void Turn(Vector2 look, float inward)
        {
            // Her left eye is on the negative side: toward the nose is to the right.
            Turn(_left, new Vector2(Mathf.Clamp(look.x + inward, -_left.Out, _left.In), Mathf.Clamp(look.y, -_left.Down, _left.Up)));
            Turn(_right, new Vector2(Mathf.Clamp(look.x - inward, -_right.In, _right.Out), Mathf.Clamp(look.y, -_right.Down, _right.Up)));
        }

        private void Turn(Eye eye, Vector2 look)
        {
            eye.Turn = look;
            // About an axis across the line of sight: the ball does not roll on it.
            var swing = Quaternion.FromToRotation(Vector3.forward, Quaternion.Euler(-look.y, look.x, 0f) * Vector3.forward);
            eye.Bone.localRotation = _upright * swing * Quaternion.Inverse(_upright) * eye.Rest;
        }

        // The lids over the balls: they follow the look, and shut over whatever else they were doing.
        private void Lids(float shut)
        {
            for (var side = 0; side < 2; side++)
            {
                var eye = side == 0 ? _left : _right;
                var look = eye?.Turn ?? Vector2.zero;
                float down = eye != null ? Mathf.Clamp01(-look.y / eye.Down) : 0f, up = eye != null ? Mathf.Clamp01(look.y / eye.Up) : 0f;
                var outward = eye == null ? 0f : side == 0 ? -look.x : look.x;
                var close = Mathf.Max(shut, Mathf.Clamp01(_close[side] + 0.10f * down));
                var open = 1f - close;
                _now[(int)FaceShape.eyeBlinkLeft + side] = close;
                _now[(int)FaceShape.eyeLookDownLeft + side] = down * open;
                _now[(int)FaceShape.eyeLookUpLeft + side] = up * open;
                _now[(int)FaceShape.eyeLookOutLeft + side] = eye != null ? Mathf.Clamp01(outward / eye.Out) : 0f;
                _now[(int)FaceShape.eyeLookInLeft + side] = eye != null ? Mathf.Clamp01(-outward / eye.In) : 0f;
            }
        }

        // While the lids shut, the shapes that part or narrow them give way: added, they would pass the lower lid.
        private float Shown(int i)
        {
            var w = _now[i];
            if (i < (int)FaceShape.eyeSquintLeft || i > (int)FaceShape.eyeWideRight) return w;
            var shut = _now[i & 1];
            return w * (1f - (i >= (int)FaceShape.eyeWideLeft ? shut : 0.7f * shut));
        }

        // ------------------------------------------------------------------------------------------------ out

        /// <summary>Exactly this face, at once.</summary>
        internal void Hold(FaceHold hold)
        {
            for (var i = 0; i < Shapes; i++) _now[i] = hold.Shapes.TryGetValue(Names[i], out var w) ? Mathf.Clamp01(w) : 0f;
            if (HasEyes)
            {
                Turn(Within(hold.Look), 0f);
                _aimed = false;
                _miss = Vector2.zero;
                for (var side = 0; side < 2; side++)
                {
                    var eye = side == 0 ? _left : _right;
                    var outward = side == 0 ? -eye.Turn.x : eye.Turn.x;
                    Most(FaceShape.eyeLookDownLeft + side, -eye.Turn.y / eye.Down * (1f - _now[side]));
                    Most(FaceShape.eyeLookUpLeft + side, eye.Turn.y / eye.Up * (1f - _now[side]));
                    Most(FaceShape.eyeLookOutLeft + side, outward / eye.Out);
                    Most(FaceShape.eyeLookInLeft + side, -outward / eye.In);
                }
            }

            Send(hold.Flush, true);
        }

        private void Most(FaceShape shape, float weight) => _now[(int)shape] = Mathf.Max(_now[(int)shape], Mathf.Clamp01(weight));

        /// <summary>The weight sent to the mesh, 0 to 1.</summary>
        internal float WeightOf(FaceShape shape) => _sent[(int)shape];

        private Vector2 Edges(Eye eye, int side)
        {
            if (eye == null) return Vector2.zero;
            float upper = eye.Upper, lower = eye.Lower;
            for (var k = 0; k < LidShapes.Length; k++)
            {
                var w = _sent[(int)LidShapes[k] + side];
                upper += w * eye.UpperBy[k];
                lower += w * eye.LowerBy[k];
            }

            return new Vector2(upper, lower);
        }

        private void Send(float flush, bool exact = false)
        {
            var changed = false;
            for (var i = 0; i < Shapes; i++)
            {
                var w = exact ? _now[i] : Shown(i);
                // A shape at zero costs nothing to draw.
                if (w < 0.004f) w = 0f;
                if (w == _sent[i] || w > 0f && w < 1f && Mathf.Abs(w - _sent[i]) < 0.002f) continue;
                _sent[i] = w;
                changed = true;
                if (_index[i] >= 0) _skin.SetBlendShapeWeight(_index[i], 100f * w);
                var eye = i - (int)FaceShape.eyeBlinkLeft;
                if (eye < 0 || eye > 1) continue;
                _arcSent[eye] = 4f * w * (1f - w);
                if (_arc[eye] >= 0) _skin.SetBlendShapeWeight(_arc[eye], 100f * _arcSent[eye]);
            }

            if (changed && _points.Length > 0) Pull();

            var turn = _frame.rotation * _upright;
            var at = _frame.TransformPoint(_middle);
            Vector3 right = turn * Vector3.right, up = turn * Vector3.up, ahead = turn * Vector3.forward;
            _skin.GetPropertyBlock(_block);
            _block.SetVector(ActingId, new Vector4(0f, 0f, 0f, flush));
            Frame(at, right, up, ahead);
            _skin.SetPropertyBlock(_block);
            if (_balls == null || !HasEyes) return;
            _balls.GetPropertyBlock(_block);
            Frame(at, right, up, ahead);
            Vector3 l = _left.Bone.position, r = _right.Bone.position;
            Vector2 lidsL = Edges(_left, 0), lidsR = Edges(_right, 1);
            _block.SetVector(EyeLId, new Vector4(l.x, l.y, l.z, _left.Radius));
            _block.SetVector(EyeRId, new Vector4(r.x, r.y, r.z, _right.Radius));
            _block.SetVector(LidsId, new Vector4(lidsL.x, lidsL.y, lidsR.x, lidsR.y));
            // Fright opens the pupils, whatever the light.
            _block.SetFloat(PupilId, 1f + 0.18f * _scare + 0.10f * _pain);
            _balls.SetPropertyBlock(_block);
        }

        private void Frame(Vector3 at, Vector3 right, Vector3 up, Vector3 ahead)
        {
            _block.SetVector(HeadAtId, new Vector4(at.x, at.y, at.z, 1f));
            _block.SetVector(RightId, new Vector4(right.x, right.y, right.z, _half));
            _block.SetVector(UpId, new Vector4(up.x, up.y, up.z, _chin));
            _block.SetVector(AheadId, new Vector4(ahead.x, ahead.y, ahead.z, _nose));
            _block.SetVector(MouthId, _mouth);
        }
    }
}
