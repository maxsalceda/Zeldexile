using System.Collections.Generic;
using UnityEngine;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    /// <summary>Fixed jacket straps, padded back and the catch left behind when the shield is drawn.</summary>
    public static class ShieldHarness
    {
        private static Mesh _mesh, _catch;
        private static readonly Color Welt = new Color32(63, 33, 30, 255);
        private static readonly Color Hide = new Color32(139, 70, 40, 255);
        private static readonly Color Russet = new Color32(178, 98, 53, 255);
        private static readonly Color Brass = new Color32(241, 176, 78, 255);
        private static readonly Color Patina = new Color32(129, 74, 35, 255);
        private static readonly Color Teal = new Color32(22, 141, 142, 255);

        public static Transform Attach(CharacterRig rig, Transform backSocket)
        {
            if (rig == null || backSocket == null) return null;
            // The first rivet defines the socket's roll, not the vertical of the jacket.
            // Recover the latter once in the rest pose, then follow the fixed socket.
            var outward = backSocket.forward;
            if (Vector3.Dot(outward, rig.transform.forward) > 0f) outward = -outward;
            var up = Vector3.ProjectOnPlane(rig.transform.up, outward);
            if (up.sqrMagnitude < 0.001f) return null;
            var go = new GameObject("Suporte dorsal");
            go.transform.SetParent(backSocket, false);
            go.transform.rotation = Quaternion.LookRotation(outward, up);
            if (_mesh == null) _mesh = Build();
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Palette.Solid(Color.white);
            return go.transform;
        }

        internal const string CatchName = "Suporte dorsal";
        /// <summary>How far behind the origin of the catch its foot is, in metres.</summary>
        internal const float CatchFoot = 0.053f;

        /// <summary>
        /// Only the catch: a small padded plate between a strap worn on the body and the shield (Kaya's strap is a
        /// skinned piece of his, so nothing here has to follow the shoulders).
        /// </summary>
        public static Transform Catch(CharacterRig rig, Transform backSocket)
        {
            if (backSocket == null) return null;
            var go = new GameObject(CatchName);
            go.transform.SetParent(backSocket, false);
            if (rig.Clasp.HasValue && rig.Torso != null)
            {
                // Its foot, 53 mm behind the origin of the mesh, on the leather.
                var clasp = rig.Clasp.Value;
                go.transform.SetParent(rig.Torso, false);
                go.transform.localRotation = clasp.rotation;
                go.transform.localPosition = clasp.position + clasp.rotation * new Vector3(0f, 0f, 0.052f);
            }

            if (_catch == null)
            {
                // A padded leaf of leather, a brass plate and the button the shield's back hooks on.
                Color Tone(Color c, float metal) => new Color(c.r, c.g, c.b, metal);
                Color hide = Tone(Russet, 0.1f), welt = Tone(Welt, 0.1f), brass = Tone(Brass, 1f), patina = Tone(Patina, 0.9f);
                var m = new TravelGear.Form();
                m.Loft(36, new TravelGear.Ring(-53, 35, 43, welt), new TravelGear.Ring(-49, 38, 46, welt), new TravelGear.Ring(-44, 38, 46, welt));
                m.Loft(36, TravelGear.Curve(2, new TravelGear.Ring(-45, 40, 48, welt), new TravelGear.Ring(-42.5f, 42, 50, hide),
                    new TravelGear.Ring(-38, 41, 49, hide), new TravelGear.Ring(-34.5f, 34, 41, hide)));
                m.Line = 0f;
                for (var i = 0; i < 28; i++)
                {
                    float a = i * Mathf.PI / 14f, b = a + 0.12f;
                    m.Rod(new Vector3(37 * Mathf.Cos(a), 45 * Mathf.Sin(a), -36), new Vector3(37 * Mathf.Cos(b), 45 * Mathf.Sin(b), -36), 1.1f, 1.1f, Tone(Brass, 0.05f), 4);
                }
                m.Line = 1f;
                m.Loft(32, new TravelGear.Ring(-36, 27, 29, patina), new TravelGear.Ring(-32.5f, 27, 29, brass), new TravelGear.Ring(-31, 25, 27, brass));
                m.Loft(28, TravelGear.Curve(3, new TravelGear.Ring(-32, 15, 15, patina), new TravelGear.Ring(-24, 11, 11, patina), new TravelGear.Ring(-19, 12, 12, brass),
                    new TravelGear.Ring(-15, 19, 19, brass), new TravelGear.Ring(-11, 18, 18, brass), new TravelGear.Ring(-8, 8, 8, brass)));
                _catch = m.Build("Presilha das costas", true);
            }

            go.AddComponent<MeshFilter>().sharedMesh = _catch;
            go.AddComponent<MeshRenderer>().sharedMaterial = TravelGear.Inked;
            return go.transform;
        }

        // Distances in mm. Z = 0 is the rim centre. Keep space behind the planks
        // for the shield's own two forearm grips, offset to either side of the catch.
        private static Mesh Build()
        {
            var m = new Parts();
            for (var side = -1; side <= 1; side += 2)
            {
                // The upper straps turn into the jacket below the shoulder seams.
                var neck = new Vector3(122 * side, 145, -140);
                var shoulder = new Vector3(95 * side, 119, -99);
                var seat = new Vector3(30 * side, 35, -79);
                var waist = new Vector3(86 * side, -127, -94);
                var end = new Vector3(113 * side, -166, -143);
                m.Band(neck, shoulder, 19, 7, Hide);
                m.Band(shoulder, seat, 19, 7, Hide);
                m.Band(new Vector3(28 * side, -41, -76), waist, 16, 6, Hide);
                m.Band(waist, end, 16, 6, Hide);
                var along = (seat - shoulder).normalized;
                var across = Vector3.Cross(along, Vector3.forward).normalized;
                var raised = Vector3.Cross(across, along).normalized * 8f;
                // Raised stitched edges and brass sliders keep a distinct profile at arm's length.
                foreach (var edge in new[] { -14f, 14f })
                {
                    var seam = across * edge + raised * 0.85f;
                    m.Band(shoulder + seam, seat + seam, 1, 1, Russet);
                }
                var buckle = Vector3.Lerp(shoulder, seat, 0.34f);
                m.Band(buckle - along * 10, buckle + along * 10, 22, 9, Brass);
                m.Band(buckle - along * 6, buckle + along * 6, 16, 10, Welt);
                m.Band(buckle - along * 3, buckle + along * 3, 15, 11, Hide);
            }

            // Tapered quilted pad, rolled edge, then a two-step brass bayonet catch.
            m.Disc(0, 0, -121, -80, 61, 83, 12, Welt);
            m.Disc(0, 0, -87, -67, 68, 85, 12, Russet);
            m.Disc(0, 0, -70, -60, 63, 80, 12, Hide);
            foreach (var x in new[] { -35, 35 })
            foreach (var y in new[] { -49, 49 })
                m.Disc(x, y, -65, -55, 6, 6, 8, Brass);
            m.Disc(0, 0, -63, -53, 44, 47, 12, Welt);
            m.Disc(0, 0, -54, -44, 39, 41, 12, Brass);
            m.Disc(0, 0, -48, -27, 26, 26, 10, Patina);
            m.Disc(0, 0, -30, -16, 29, 29, 10, Brass);
            m.Disc(0, 0, -18, -14, 18, 23, 4, Teal);
            return m.Finish();
        }

        private sealed class Parts
        {
            private readonly List<Vector3> _vertices = new();
            private readonly List<Color> _colors = new();
            private readonly List<int> _triangles = new();

            private void Add(Vector3 p, Color c)
            {
                _vertices.Add(p * 0.001f);
                _colors.Add(c);
            }

            private void Triangle(int a, int b, int c)
            {
                _triangles.Add(a);
                _triangles.Add(b);
                _triangles.Add(c);
            }

            // Join consecutive planar sections, using a consistent handedness for
            // the band cross-sections and the elliptical metal fittings.
            private void Join(int n)
            {
                var first = _vertices.Count - n * 2;
                for (var i = 0; i < n; i++)
                {
                    var a = first + i;
                    var b = first + (i + 1) % n;
                    Triangle(a, b, a + n);
                    Triangle(b, b + n, a + n);
                }
            }

            private void Cap(int n, bool reverse)
            {
                var first = _vertices.Count - n;
                for (var i = 1; i < n - 1; i++)
                {
                    if (reverse) Triangle(first, first + i + 1, first + i);
                    else Triangle(first, first + i, first + i + 1);
                }
            }

            public void Band(Vector3 start, Vector3 end, float width, float thickness, Color color)
            {
                var axis = (end - start).normalized;
                var across = Vector3.Cross(Vector3.forward, axis).normalized;
                var normal = Vector3.Cross(axis, across);
                void Section(Vector3 p)
                {
                    var w = width * across;
                    var h = thickness * normal;
                    Add(p - w - h, Welt);
                    Add(p + w - h, Welt);
                    Add(p + w + h * 0.45f, color);
                    Add(p + w * 0.84f + h, color);
                    Add(p - w * 0.84f + h, color);
                    Add(p - w + h * 0.45f, color);
                }
                Section(start);
                Cap(6, true);
                Section(end);
                Join(6);
                Cap(6, false);
            }

            public void Disc(float x, float y, float back, float front, float rx, float ry, int sides, Color color)
            {
                void Ring(float z, float size, Color tint)
                {
                    for (var i = 0; i < sides; i++)
                    {
                        var angle = Mathf.PI * 2f * i / sides;
                        Add(new Vector3(x + rx * size * Mathf.Cos(angle), y + ry * size * Mathf.Sin(angle), z), tint);
                    }
                }
                Ring(back, 0.91f, Color.Lerp(color, Welt, 0.45f));
                Cap(sides, true);
                Ring(Mathf.Lerp(back, front, 0.73f), 1f, color);
                Join(sides);
                Ring(front, 0.87f, color);
                Join(sides);
                Cap(sides, false);
            }

            public Mesh Finish()
            {
                var mesh = new Mesh { name = "Suporte de couro e latão" };
                mesh.SetVertices(_vertices);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
