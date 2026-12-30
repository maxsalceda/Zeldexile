using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// Measures the drawn shoe, not the bones: how far the lowest point under the heel and under the front of each foot is
    /// from the ground right below it, and how far the point that touches slides from one frame to the next.
    /// </summary>
    internal sealed class SoleGauge
    {
        internal struct Reading
        {
            /// <summary>Metres over the ground; below zero, inside it.</summary>
            public float Heel, Front;
            /// <summary>Metres the touching point went over the ground since the last reading; 0 in the air.</summary>
            public float Slip;
            /// <summary>Where the ankle and the ball of the foot are: a foot that turns on the spot sweeps an arc, one that is dragged goes as a whole.</summary>
            public Vector3 Ankle, Ball;
            /// <summary>Degrees the sole leans to one side.</summary>
            public float Roll;
            public float Lowest => Mathf.Min(Heel, Front);
        }

        private sealed class Side
        {
            public Transform Ankle, Toes;
            public readonly List<int> Points = new List<int>();
            public int Touch = -1;
            public Vector3 Last;
        }

        private readonly KayaRig _kaya;
        private readonly Mesh _baked = new Mesh();
        private readonly List<Vector3> _at = new List<Vector3>();
        private readonly Side[] _sides = { new Side(), new Side() };
        private SkinnedMeshRenderer _skin;

        internal SoleGauge(KayaRig kaya)
        {
            _kaya = kaya;
            for (var i = 0; i < 2; i++)
            {
                _sides[i].Ankle = kaya.Bones[(i == 0 ? "Left" : "Right") + "Foot"];
                _sides[i].Toes = kaya.Bones[(i == 0 ? "Left" : "Right") + "ToeBase"];
            }
        }

        /// <summary>The mesh on the feet now: what is worn there, or the bare body.</summary>
        internal string Look()
        {
            var worn = _kaya.OnFeet ?? "corpo";
            _skin = _kaya.Renderer(worn);
            var weights = _skin.sharedMesh.boneWeights;
            var bones = _skin.bones;
            for (var i = 0; i < 2; i++)
            {
                var side = _sides[i];
                side.Points.Clear();
                side.Touch = -1;
                for (var v = 0; v < weights.Length; v++)
                {
                    var bone = bones[weights[v].boneIndex0];
                    if (bone != null && (bone == side.Ankle || bone.IsChildOf(side.Ankle))) side.Points.Add(v);
                }
            }

            return worn;
        }

        /// <summary>He was put somewhere else: nothing slid.</summary>
        internal void Forget() => _sides[0].Touch = _sides[1].Touch = -1;

        /// <summary>Call at the end of the frame, when everything has been posed. Left, then right.</summary>
        internal Reading[] Read()
        {
            _skin.BakeMesh(_baked, true);
            _baked.GetVertices(_at);
            var place = _skin.transform.localToWorldMatrix;
            var readings = new Reading[2];
            for (var i = 0; i < 2; i++)
            {
                var side = _sides[i];
                var way = Vector3.ProjectOnPlane(side.Toes.position - side.Ankle.position, Vector3.up);
                var length = way.magnitude;
                way /= Mathf.Max(0.001f, length);
                Vector3 heel = Vector3.up * 1e6f, front = heel;
                var frontIndex = -1;
                var heelIndex = -1;
                foreach (var v in side.Points)
                {
                    var p = place.MultiplyPoint3x4(_at[v]);
                    var along = Vector3.Dot(p - side.Ankle.position, way);
                    if (along < 0.02f && p.y < heel.y) (heel, heelIndex) = (p, v);
                    if (along > length * 0.6f && p.y < front.y) (front, frontIndex) = (p, v);
                }

                var r = new Reading { Heel = Gap(heel), Front = Gap(front), Ankle = side.Ankle.position, Ball = side.Toes.position };
                var touch = r.Heel < r.Front ? heelIndex : frontIndex;
                var at = r.Heel < r.Front ? heel : front;
                // The point that touched before, where it is now.
                if (side.Touch >= 0 && r.Lowest < 0.008f)
                {
                    var now = place.MultiplyPoint3x4(_at[side.Touch]);
                    if (Gap(now) < 0.008f) r.Slip = Vector3.ProjectOnPlane(now - side.Last, Vector3.up).magnitude;
                }

                side.Touch = r.Lowest < 0.008f ? touch : -1;
                side.Last = at;
                var across = Vector3.Cross(Vector3.up, way);
                var up = side.Toes.rotation * _flat[i];
                r.Roll = Mathf.Asin(Mathf.Clamp(Vector3.Dot(up, across), -1f, 1f)) * Mathf.Rad2Deg;
                readings[i] = r;
            }

            return readings;
        }

        private readonly Vector3[] _flat = { Vector3.up, Vector3.up };

        /// <summary>He stands on level ground now: this is what a level sole looks like.</summary>
        internal void Level()
        {
            for (var i = 0; i < 2; i++) _flat[i] = Quaternion.Inverse(_sides[i].Toes.rotation) * Vector3.up;
        }

        private static float Gap(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? p.y - hit.point.y : 9f;
    }
}
