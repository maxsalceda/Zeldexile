using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>One small bone under the skin (Tools/Anahi/a58_ossos.py) and where each gesture of the body takes it.</summary>
    [Serializable]
    internal sealed class MuscleData
    {
        public string osso;
        /// <summary>"E" and "D": the limbs it listens to are of that side; empty in the middle of the body.</summary>
        public string lado;
        public MuscleMove[] move;
    }

    [Serializable]
    internal sealed class MuscleMove
    {
        /// <summary>The name of a <see cref="BodySign"/>.</summary>
        public string sinal;
        /// <summary>Metres at a full sign, in the axes of the file (x to her right, y up, z ahead).</summary>
        public Vector3 v;
    }

    /// <summary>What the muscles listen to, each from 0 (the bind pose) to 1. The names are the ones the file is written with.</summary>
    internal enum BodySign
    {
        cotovelo, braco_alto, braco_frente, braco_tras, mao_fecha, quadril_flete, quadril_estende, quadril_abre, joelho, pe_ponta, pe_dobra,
        dobra, respira, engole, vira_contra
    }

    /// <summary>
    /// The flesh of a modelled body: small bones that swell, stretch and sink with the pose (a biceps over a folded elbow, a calf over
    /// a foot on its point, the chest with the breath). Each hangs from the bone the skin there already followed, never turns, and at the bind pose stands
    /// exactly where the skin was made, so a body at rest is the one that was modelled. <see cref="KayaRig.Solve"/> calls it last,
    /// for any pose, whoever made it: clips and code need not know these bones exist.
    /// </summary>
    internal sealed class BodyMuscles
    {
        private const int Signs = (int)BodySign.vira_contra + 1;

        private struct Muscle
        {
            public Transform Bone;
            public Vector3 Rest;
            /// <summary>The first of its moves in <see cref="_signs"/> and <see cref="_moves"/>, and the first of the next muscle.</summary>
            public int From, To;
            public float[] Hears;
        }

        /// <summary>The joints of one side and how they stood at the bind pose.</summary>
        private sealed class Side
        {
            public float Out;
            public Transform Arm, ForeArm, Hand, Finger, UpLeg, Leg, Foot, Toe;
            public Quaternion FingerRest;
            public Vector3 ArmRest, ThighRest;
            public float Elevation, Elbow, Thigh, Knee, Ankle;
            public readonly float[] Now = new float[Signs];
        }

        /// <summary>"-zxsemmusculos" with any launch: the body with its muscles at rest, to compare.</summary>
        internal static bool Slack = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsemmusculos") >= 0;

        private readonly Muscle[] _muscles;
        private readonly int[] _signs;
        private readonly float[] _middle = new float[Signs];
        private readonly Vector3[] _moves;
        private readonly Side _left, _rightSide;
        private readonly Transform _hips, _chest, _neck, _head;
        private readonly Quaternion _hipsSeat, _chestSeat, _headSeat;
        private readonly float _bend;

        internal int Count => _muscles.Length;
        internal Transform Bone(int i) => _muscles[i].Bone;

        /// <summary>How far a muscle stands from its rest now, in metres.</summary>
        internal float Moved(int i) => _muscles[i].Bone.parent.TransformVector(_muscles[i].Bone.localPosition - _muscles[i].Rest).magnitude;

        /// <summary>The lungs, 0 empty to 1 full, and a swallow on its way, 0 to 1 (<see cref="HeroExpression"/>).</summary>
        internal float Breath, Swallow;

        /// <summary>Reads the muscles at the bind pose, with the visual at the origin facing +Z. Null for a body that has none.</summary>
        internal static BodyMuscles Bind(string hero, IReadOnlyDictionary<string, Transform> bones, MuscleData[] data, float scale = 1f)
        {
            if (data == null || data.Length == 0) return null;
            foreach (var name in new[] { "Hips", "Spine2", "Neck", "Head" })
                if (!bones.ContainsKey(name)) return null;
            Side left = Read(bones, "Left"), right = Read(bones, "Right");
            return left == null || right == null ? null : new BodyMuscles(hero, bones, data, left, right, scale);
        }

        private BodyMuscles(string hero, IReadOnlyDictionary<string, Transform> bones, MuscleData[] data, Side left, Side right, float scale)
        {
            _left = left;
            _rightSide = right;
            (_hips, _chest, _neck, _head) = (bones["Hips"], bones["Spine2"], bones["Neck"], bones["Head"]);
            (_hipsSeat, _chestSeat) = (Quaternion.Inverse(_hips.rotation), Quaternion.Inverse(_chest.rotation));
            _headSeat = Quaternion.Inverse(_head.rotation);
            _bend = Bend();
            foreach (var side in new[] { left, right })
            {
                side.ArmRest = (side.ForeArm.position - side.Arm.position).normalized;
                side.Elevation = Mathf.Asin(Mathf.Clamp(side.ArmRest.y, -1f, 1f)) * Mathf.Rad2Deg;
                side.ThighRest = (side.Leg.position - side.UpLeg.position).normalized;
                side.Thigh = Mathf.Atan2(side.ThighRest.z, -side.ThighRest.y) * Mathf.Rad2Deg;
                side.Elbow = Angle(side.Arm, side.ForeArm, side.Hand);
                side.Knee = Angle(side.UpLeg, side.Leg, side.Foot);
                side.Ankle = Angle(side.Leg, side.Foot, side.Toe);
            }

            var muscles = new List<Muscle>(data.Length);
            var signs = new List<int>();
            var moves = new List<Vector3>();
            foreach (var m in data)
            {
                if (!bones.TryGetValue(m.osso, out var bone))
                {
                    Debug.LogError(hero + ": o esqueleto veio sem o músculo " + m.osso + ".");
                    continue;
                }

                var from = signs.Count;
                foreach (var move in m.move ?? Array.Empty<MuscleMove>())
                {
                    if (!Enum.TryParse(move.sinal, out BodySign sign))
                    {
                        Debug.LogError(hero + ": o músculo " + m.osso + " ouve um sinal que não existe, " + move.sinal + ".");
                        continue;
                    }

                    signs.Add((int)sign);
                    moves.Add(bone.parent.InverseTransformVector(move.v * scale));
                }

                muscles.Add(new Muscle { Bone = bone, Rest = bone.localPosition, From = from, To = signs.Count, Hears = m.lado == "D" ? right.Now : m.lado == "E" ? left.Now : _middle });
            }

            _muscles = muscles.ToArray();
            _signs = signs.ToArray();
            _moves = moves.ToArray();
        }

        private static Side Read(IReadOnlyDictionary<string, Transform> bones, string side)
        {
            Transform Find(string name) => bones.TryGetValue(side + name, out var t) ? t : null;
            var s = new Side
            {
                Out = side == "Left" ? -1f : 1f, Arm = Find("Arm"), ForeArm = Find("ForeArm"), Hand = Find("Hand"), Finger = Find("HandMiddle1"),
                UpLeg = Find("UpLeg"), Leg = Find("Leg"), Foot = Find("Foot"), Toe = Find("ToeBase")
            };
            if (s.Arm == null || s.ForeArm == null || s.Hand == null || s.Finger == null || s.UpLeg == null || s.Leg == null || s.Foot == null || s.Toe == null) return null;
            s.FingerRest = Quaternion.Inverse(s.Finger.localRotation);
            return s;
        }

        // Degrees between the two halves of a limb: 0 when straight.
        private static float Angle(Transform a, Transform b, Transform c) => Vector3.Angle(b.position - a.position, c.position - b.position);

        // How far the trunk leans over the hips, in degrees, ahead.
        private float Bend()
        {
            var spine = HipsAxes() * (_neck.position - _hips.position);
            return Mathf.Atan2(spine.z, spine.y) * Mathf.Rad2Deg;
        }

        // From the world to the axes of the file as the hips (or the chest) carry them now.
        private Quaternion HipsAxes() => Quaternion.Inverse(_hips.rotation * _hipsSeat);
        private Quaternion ChestAxes() => Quaternion.Inverse(_chest.rotation * _chestSeat);

        /// <summary>From 0 at rest to 1 at the end, with no corner at either: a muscle neither starts nor stops with a knock.</summary>
        private static float Ease(float value)
        {
            value = Mathf.Clamp01(value);
            return value * value * (3f - 2f * value);
        }

        internal float Of(BodySign sign, bool right) => (right ? _rightSide : _left).Now[(int)sign];

        internal void Solve()
        {
            var hips = HipsAxes();
            var chest = ChestAxes();
            Hear(_left, hips, chest);
            Hear(_rightSide, hips, chest);

            // What belongs to the whole body, not to a limb.
            Middle(BodySign.dobra, Ease((Bend() - _bend) / 45f));
            Middle(BodySign.respira, Mathf.Clamp01(Breath));
            Middle(BodySign.engole, Mathf.Clamp01(Swallow));
            var face = chest * (_head.rotation * (_headSeat * Vector3.forward));
            var yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            // A neck turned to her right draws the cord of the left, and the other way round.
            _left.Now[(int)BodySign.vira_contra] = Ease(yaw / 60f);
            _rightSide.Now[(int)BodySign.vira_contra] = Ease(-yaw / 60f);
            // The middle of the body follows whichever limb asks more.
            for (var i = 0; i < Signs; i++) _middle[i] = Mathf.Max(_left.Now[i], _rightSide.Now[i]);
            for (var i = 0; i < _muscles.Length; i++)
            {
                ref var m = ref _muscles[i];
                var at = m.Rest;
                for (var k = m.From; k < m.To && !Slack; k++) at += _moves[k] * m.Hears[_signs[k]];
                m.Bone.localPosition = at;
            }
        }

        private void Middle(BodySign sign, float value) => _left.Now[(int)sign] = _rightSide.Now[(int)sign] = value;

        private static void Hear(Side s, Quaternion hips, Quaternion chest)
        {
            var now = s.Now;
            var arm = chest * (s.ForeArm.position - s.Arm.position).normalized;
            now[(int)BodySign.cotovelo] = Ease((Angle(s.Arm, s.ForeArm, s.Hand) - s.Elbow) / 115f);
            now[(int)BodySign.braco_alto] = Ease((Mathf.Asin(Mathf.Clamp(arm.y, -1f, 1f)) * Mathf.Rad2Deg - s.Elevation) / (80f - s.Elevation));
            now[(int)BodySign.braco_frente] = Ease((arm.z - s.ArmRest.z) / 0.9f);
            now[(int)BodySign.braco_tras] = Ease((s.ArmRest.z - arm.z) / 0.6f);
            now[(int)BodySign.mao_fecha] = Ease(Quaternion.Angle(Quaternion.identity, s.FingerRest * s.Finger.localRotation) / 70f);

            var thigh = hips * (s.Leg.position - s.UpLeg.position).normalized;
            // Past the horizontal the angle goes on growing up to the chest, and does not turn round behind her.
            var swing = Mathf.DeltaAngle(s.Thigh, Mathf.Atan2(thigh.z, -thigh.y) * Mathf.Rad2Deg);
            // A thigh straight out to the side has no ahead nor behind.
            var sure = Mathf.Clamp01((thigh.y * thigh.y + thigh.z * thigh.z) / 0.25f);
            now[(int)BodySign.quadril_flete] = Ease(swing / 105f) * sure;
            now[(int)BodySign.quadril_estende] = Ease(-swing / 30f) * sure;
            now[(int)BodySign.quadril_abre] = Ease((thigh.x - s.ThighRest.x) * s.Out / 0.7f);
            now[(int)BodySign.joelho] = Ease((Angle(s.UpLeg, s.Leg, s.Foot) - s.Knee) / 125f);
            var ankle = Angle(s.Leg, s.Foot, s.Toe) - s.Ankle;
            now[(int)BodySign.pe_ponta] = Ease(-ankle / 40f);
            now[(int)BodySign.pe_dobra] = Ease(ankle / 25f);
        }
    }
}
