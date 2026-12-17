using System.Collections.Generic;
using UnityEngine;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    // The loops follow the belt; the bag swings about the line joining their pins.
    // Read the final pose, including bone-for-bone clips and slope compensation.
    [DefaultExecutionOrder(1170)]
    public sealed class HeroSatchel : MonoBehaviour
    {
        private static Mesh _loops, _pouch;
        private Transform _wrist;
        private Vector3 _previous, _velocity;
        private Vector2 _angles, _angularVelocity;

        public static void Attach(CharacterRig rig)
        {
            if (_loops == null) _loops = MakeLoops();
            if (_pouch == null) _pouch = MakePouch();
            var holder = Part("Passadores da bolsa", rig.Hips, _loops);
            holder.localPosition = new Vector3(0.098f, 0.016f, -0.082f);
            holder.localRotation = Quaternion.Euler(0f, 142f, 0f);
            rig.Bag = Part("Bolsa", holder, _pouch);
            var motion = rig.Bag.gameObject.AddComponent<HeroSatchel>();
            motion._wrist = rig.WristR;
            motion._previous = holder.position;
        }

        private static Transform Part(string name, Transform parent, Mesh mesh)
        {
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = Palette.Solid(Color.white);
            return piece.transform;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            var holder = transform.parent;
            var delta = holder.position - _previous;
            _previous = holder.position;
            if (dt <= 0f) return;
            if (delta.sqrMagnitude > 1f || dt > 0.15f)
            {
                _velocity = Vector3.zero;
                _angularVelocity = Vector2.zero;
                return;
            }

            var speed = delta / dt;
            var local = holder.InverseTransformDirection(speed);
            var impulse = holder.InverseTransformDirection(speed - _velocity);
            _velocity = speed;
            // The leather can fold outward but the thigh stops the inward stroke.
            var kick = Mathf.Clamp(impulse.y, -2.5f, 2.5f);
            _angularVelocity += new Vector2(-kick * 26f, -Mathf.Clamp(impulse.x, -2f, 2f) * 13f);
            var clearance = 0f;
            if (_wrist != null)
            {
                var hand = holder.InverseTransformPoint(_wrist.position);
                clearance = 1f - Mathf.InverseLerp(0.075f, 0.19f, (hand - new Vector3(-0.059f, -0.052f, 0.04f)).magnitude);
            }
            var target = new Vector2(-3f + Mathf.Clamp(local.z * 1.5f, -10f, 2f),
                Mathf.Clamp(-local.x * 1.4f + clearance * 11f, -9f, 13f));
            var steps = Mathf.CeilToInt(dt * 90f);
            var h = dt / steps;
            for (var i = 0; i < steps; i++)
            {
                _angularVelocity += ((target - _angles) * 173f - _angularVelocity * 14f) * h;
                _angles += _angularVelocity * h;
                _angles.x = Mathf.Clamp(_angles.x, -18f, 2f);
                _angles.y = Mathf.Clamp(_angles.y, -13f, 13f);
            }
            transform.localRotation = Quaternion.Euler(_angles.x, 0f, _angles.y);
        }

        private static readonly Color Leather = new Color32(136, 69, 39, 255);
        private static readonly Color Saddle = new Color32(174, 97, 52, 255);
        private static readonly Color Edge = new Color32(66, 36, 32, 255);
        private static readonly Color Brass = new Color32(244, 177, 76, 255);
        private static readonly Color Thread = new Color32(231, 172, 111, 255);
        private static readonly Color Enamel = new Color32(29, 175, 172, 255);

        private static Mesh MakeLoops()
        {
            var m = new Leatherwork();
            foreach (var x in new[] { -46f, 46f })
            {
                m.Panel(x, 8, 12, 30, -45, 12, Leather);
                m.Panel(x, 8, 13, 5, 10, 15, Brass);
                m.Panel(x, -6, 8, 15, 6, 21, Edge);
                m.Panel(x, -8, 6, 7, 18, 24, Brass);
            }
            return m.Build("Alças do cinto");
        }

        private static Mesh MakePouch()
        {
            var m = new Leatherwork();
            // Leather gusset, rounded bottom, turned edge and a scalloped flap.
            m.Panel(0, -80, 79, 75, 0, 58, Edge);
            m.Panel(0, -82, 76, 70, 44, 64, Leather);
            m.Panel(0, -111, 70, 34, 61, 66, Saddle);
            var flap = new Vector2[] {
                new(-80, -23), new(-76, -61), new(-64, -73), new(-22, -84),
                new(0, -96), new(22, -84), new(64, -73), new(76, -61),
                new(80, -23), new(73, -8), new(60, -4), new(-60, -4), new(-73, -8)
            };
            m.Raise(flap, 18, 71, Edge);
            m.Raise(flap, 68, 75, Saddle, 0.96f);
            // Narrow turquoise piping and waxed thread follow the two sloping hems.
            foreach (var side in new[] { -1f, 1f })
            {
                m.Panel(side * 46, -29, 11, 23, 69, 77, Leather);
                m.Panel(side * 46, -31, 5, 5, 76, 80, Brass);
                m.Panel(side * 46, -116, 8, 28, 62, 69, Edge);
                m.Panel(side * 46, -116, 5, 28, 68, 71, Leather);
                m.Panel(side * 46, -134, 4, 4, 70, 73, Brass);
                var a = new Vector2(side * 19f, -77f);
                var b = new Vector2(side * 63f, -65f);
                m.Line(a, b, 4f, 75.3f, Enamel);
                for (var i = 0; i < 6; i++)
                    m.Line(Vector2.Lerp(a, b, i / 6f) + Vector2.up * 5f,
                        Vector2.Lerp(a, b, (i + 0.6f) / 6f) + Vector2.up * 5f, 1.5f, 75.6f, Thread);
            }
            m.Panel(0, -82, 15, 31, 64, 77, Edge);
            m.Panel(0, -80, 11, 29, 76, 78, Leather);
            Vector2[] diamond = { new(0, -101), new(21, -75), new(0, -49), new(-21, -75) };
            m.Raise(diamond, 76, 82, Brass);
            m.Raise(diamond, 81, 84, Edge, 0.66f);
            m.Raise(diamond, 83, 88, Enamel, 0.51f);
            return m.Build("Bolsa de viagem");
        }

        // Counterclockwise leather patterns in millimetres. The bevel, recesses and
        // hardware share a single vertex-coloured mesh, including the fine stitching.
        private sealed class Leatherwork
        {
            private readonly List<Vector3> _points = new();
            private readonly List<Color> _colors = new();
            private readonly List<int> _faces = new();

            private int Add(Vector2 p, float z, Color c)
            {
                _points.Add(new Vector3(p.x, p.y, z) * 0.001f);
                _colors.Add(c);
                return _points.Count - 1;
            }

            private void Tri(int a, int b, int c)
            {
                _faces.Add(a);
                _faces.Add(b);
                _faces.Add(c);
            }

            public void Line(Vector2 a, Vector2 b, float width, float z, Color color)
            {
                var side = Vector2.Perpendicular((b - a).normalized) * (width * 0.5f);
                var first = Add(a - side, z, color);
                Add(b - side, z, color);
                Add(b + side, z, color);
                Add(a + side, z, color);
                Tri(first, first + 1, first + 2);
                Tri(first, first + 2, first + 3);
            }

            public void Panel(float x, float y, float w, float h, float back, float front, Color color)
            {
                var r = Mathf.Min(w, h) * 0.29f;
                var shape = new Vector2[12];
                for (var i = 0; i < 12; i++)
                {
                    var angle = (i / 3 * 90f + i % 3 * 45f) * Mathf.Deg2Rad;
                    var cx = i < 3 || i >= 9 ? w - r : r - w;
                    var cy = i < 6 ? h - r : r - h;
                    shape[i] = new Vector2(x + cx + r * Mathf.Cos(angle), y + cy + r * Mathf.Sin(angle));
                }
                Raise(shape, back, front, color);
            }

            public void Raise(Vector2[] shape, float back, float front, Color color, float size = 1f)
            {
                var mid = Vector2.zero;
                foreach (var p in shape) mid += p;
                mid /= shape.Length;
                var start = _points.Count;
                var count = shape.Length;
                foreach (var p in shape) Add(Vector2.Lerp(mid, p, size), back, Color.Lerp(color, Edge, 0.6f));
                foreach (var p in shape) Add(Vector2.Lerp(mid, p, size), Mathf.Lerp(back, front, 0.82f), color);
                foreach (var p in shape) Add(Vector2.Lerp(mid, p, size * 0.91f), front, color);
                var cap = Add(mid, front, color);
                for (var i = 0; i < count; i++)
                {
                    var a = start + i;
                    var b = start + (i + 1) % count;
                    if (i > 0 && i < count - 1) Tri(start, b, a);
                    for (var k = 0; k < 2; k++, a += count, b += count)
                    {
                        Tri(a, b, b + count);
                        Tri(a, b + count, a + count);
                    }
                    Tri(a, b, cap);
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_points);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_faces, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
