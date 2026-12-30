using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// A sheet hanging from rings on a rail: a net of threads with weight that nothing stretches, pushed aside by bodies, that
    /// swings and settles. It is worked out in many small steps, so it stays whole even when somebody runs through it.
    /// Its axes are those of the doorway: x along the rail from the middle, y up from the floor, z outwards.
    /// Column 0 hangs at the jamb and the last one in the middle of the doorway.
    /// </summary>
    internal sealed class HungCloth
    {
        internal const int Cols = 12, Rows = 20, Wide = Cols + 1, Count = Wide * (Rows + 1);
        /// <summary>How much more cloth there is than doorway: what the folds are made of.</summary>
        internal const float Fullness = 1.55f;
        /// <summary>Length of one step (s).</summary>
        internal const float Tick = 1f / 300f;
        private const float Gravity = 9.81f, Skin = 0.027f;

        /// <summary>A part of a body: a rod with round ends, thicker or thinner, and where it was a moment ago.</summary>
        internal struct Limb
        {
            internal Vector3 A, B, WasA, WasB;
            internal float Radius;
            /// <summary>How much it sweeps the cloth to the jambs instead of taking it along: 0 leaning on it, more once it goes through.</summary>
            internal float Part;
        }

        internal readonly Vector3[] At = new Vector3[Count];
        internal readonly Vector3[] Speed = new Vector3[Count];
        internal readonly Vector3[] Faces = new Vector3[Count];
        /// <summary>1 where a body touches it, fading once it lets go: the folds lie flat there.</summary>
        internal readonly float[] Pressed = new float[Count];
        private readonly Vector3[] _was = new Vector3[Count];

        /// <summary>-1 for the sheet on the side of -x, 1 for the other.</summary>
        internal readonly float Side;
        internal readonly float Jamb, High, Drop, Edge;
        /// <summary>Distance between two columns when it hangs closed.</summary>
        internal readonly float Step;
        private readonly float _fall;
        /// <summary>How far from the middle the rings want the edge of the sheet to be (m).</summary>
        internal float Open;

        internal HungCloth(float side, float jamb, float high, float drop, float edge)
        {
            for (var j = 0; j <= Rows; j++) Wall[j] = -side * 9f;
            Side = side;
            Jamb = jamb;
            High = high;
            Drop = drop;
            Edge = Open = edge;
            Step = (jamb - edge) / Cols;
            _fall = drop / Rows;
            for (var j = 0; j <= Rows; j++)
            for (var i = 0; i <= Cols; i++)
            {
                At[j * Wide + i] = new Vector3(side * (jamb - Step * i), high - _fall * j, 0f);
                Faces[j * Wide + i] = Vector3.forward;
            }
        }

        /// <summary>The fastest thread (m/s).</summary>
        internal float Pace
        {
            get
            {
                var most = 0f;
                foreach (var v in Speed) most = Mathf.Max(most, v.sqrMagnitude);
                return Mathf.Sqrt(most);
            }
        }

        /// <summary>air: how the wind moves at the doorway (m/s). calm: nobody is near, and longer steps will do.</summary>
        internal void Advance(float dt, Limb[] limbs, int count, Vector3 air, bool calm = false)
        {
            Face();
            var steps = Mathf.Clamp(Mathf.RoundToInt(dt / (calm ? Tick * 2f : Tick)), 1, 12);
            var h = Mathf.Min(dt, 0.045f) / steps;
            for (var k = 0; k < Count; k++) Pressed[k] = Mathf.Max(0f, Pressed[k] - dt * 3.2f);
            for (var s = 0; s < steps; s++) Move(h, limbs, count, (s + 1f) / steps, 1f / steps, air);
        }

        /// <summary>Heavy cloth goes along with whoever pushes it, and is left behind when he is gone (m/s).</summary>
        private const float Fastest = 3.4f;

        // The loops below run some thousands of times a frame: they are written number by number on purpose.
        private void Move(float h, Limb[] limbs, int count, float share, float each, Vector3 air)
        {
            float slow = 1f - 0.60f * h, hold = 1.7f * h, fall = Gravity * h, rub = 1f - 7f * h;
            for (var k = 0; k < Count; k++)
            {
                ref var p = ref At[k];
                ref var v = ref Speed[k];
                _was[k] = p;
                if (k < Wide)
                {
                    // The rings rub on the rail.
                    p.x += v.x * rub * h;
                    continue;
                }
                // The air holds the flat of the cloth more than its edge.
                ref var n = ref Faces[k];
                var into = (n.x * (air.x - v.x) + n.y * (air.y - v.y) + n.z * (air.z - v.z)) * hold;
                p.x += (v.x * slow + n.x * into) * h;
                p.y += (v.y * slow + n.y * into - fall) * h;
                p.z += (v.z * slow + n.z * into) * h;
            }

            Rail(h);
            Hold();
            for (var i = 0; i < count; i++) Meet(ref limbs[i], share, each);
            if (count > 0) Spare();
            Touch();
            var back = 1f / h;
            for (var k = 0; k < Count; k++)
            {
                ref var p = ref At[k];
                ref var w = ref _was[k];
                ref var v = ref Speed[k];
                if (p.y < 0.012f) p.y = 0.012f;
                // Kicked, it swings out and up, but never over the rail: it hangs from it still.
                var top = High - 0.30f * _fall * (k / Wide);
                if (p.y > top) p.y += (top - p.y) * 0.5f;
                if (p.x > 1f) p.x = 1f;
                else if (p.x < -1f) p.x = -1f;
                v.x = (p.x - w.x) * back;
                v.y = (p.y - w.y) * back;
                v.z = (p.z - w.z) * back;
                var fast = v.x * v.x + v.y * v.y + v.z * v.z;
                if (fast <= Fastest * Fastest) continue;
                fast = Fastest / Mathf.Sqrt(fast);
                v.x *= fast;
                v.y *= fast;
                v.z *= fast;
            }
        }

        /// <summary>How fast the rings open (1/s): faster when somebody is waiting to see through.</summary>
        internal float Haste = 8f;

        /// <summary>The rings keep their order along the rail, open at once and close without hurry.</summary>
        private void Rail(float h)
        {
            float opens = 1f - Mathf.Exp(-Haste * h), closes = 1f - Mathf.Exp(-1.9f * h), last = Jamb;
            for (var i = 0; i <= Cols; i++)
            {
                float goal = Jamb - (Jamb - Open) * i / Cols, now = At[i].x * Side;
                now += (goal - now) * (goal > now ? opens : closes);
                now = i == 0 ? Jamb : Mathf.Min(now, last - 0.0112f);
                last = now;
                At[i] = new Vector3(now * Side, High, 0f);
            }
        }

        private void Hold()
        {
            float most = Step * Fullness, most2 = most * most, least = 0.011f;
            for (var j = 1; j <= Rows; j++)
            {
                float reach = _fall * j, reach2 = reach * reach;
                for (var i = 0; i <= Cols; i++)
                {
                    var k = j * Wide + i;
                    ref var p = ref At[k];
                    ref var q = ref At[k - Wide];
                    // Down a thread: it never gives, and folds up without much ado.
                    float x = p.x - q.x, y = p.y - q.y, z = p.z - q.z, far = Mathf.Sqrt(x * x + y * y + z * z);
                    if (far > 1e-5f)
                    {
                        var off = (far - _fall) / far * (far > _fall ? 1f : 0.35f);
                        if (j > 1)
                        {
                            off *= 0.5f;
                            q.x += x * off;
                            q.y += y * off;
                            q.z += z * off;
                        }
                        p.x -= x * off;
                        p.y -= y * off;
                        p.z -= z * off;
                    }
                    // Whatever the threads between them leave over, the ring above holds.
                    ref var ring = ref At[i];
                    x = p.x - ring.x;
                    y = p.y - ring.y;
                    z = p.z - ring.z;
                    far = x * x + y * y + z * z;
                    if (far > reach2)
                    {
                        far = reach / Mathf.Sqrt(far);
                        p.x = ring.x + x * far;
                        p.y = ring.y + y * far;
                        p.z = ring.z + z * far;
                    }
                    if (i == 0) continue;
                    // Across it: the folds open until there is no more cloth, and close until they touch.
                    ref var o = ref At[k - 1];
                    x = p.x - o.x;
                    y = p.y - o.y;
                    z = p.z - o.z;
                    far = x * x + y * y + z * z;
                    if (far > most2 || far < least * least && far > 1e-10f)
                    {
                        far = Mathf.Sqrt(far);
                        far = (far - (far > most ? most : least)) / far * 0.5f;
                        p.x -= x * far;
                        p.y -= y * far;
                        p.z -= z * far;
                        o.x += x * far;
                        o.y += y * far;
                        o.z += z * far;
                        x -= 2f * x * far;
                    }
                    // Pressed in one place it swells around it, and the folds go back to their own width, a little wider at the hem.
                    x = (x - (ring.x - At[i - 1].x) * (1f + 0.07f * j / Rows)) * 0.012f;
                    y *= 0.030f;
                    z *= 0.030f;
                    p.x -= x;
                    p.y -= y;
                    p.z -= z;
                    o.x += x;
                    o.y += y;
                    o.z += z;
                }
            }

            // Heavy cloth does not crease across.
            for (var k = Wide; k < Count - Wide; k++)
            {
                ref var p = ref At[k];
                ref var a = ref At[k - Wide];
                ref var b = ref At[k + Wide];
                float x = ((a.x + b.x) * 0.5f - p.x) * 0.10f, y = ((a.y + b.y) * 0.5f - p.y) * 0.10f, z = ((a.z + b.z) * 0.5f - p.z) * 0.10f;
                p.x += x;
                p.y += y;
                p.z += z;
                b.x -= x * 0.5f;
                b.y -= y * 0.5f;
                b.z -= z * 0.5f;
                if (k < Wide * 2) continue;
                a.x -= x * 0.5f;
                a.y -= y * 0.5f;
                a.z -= z * 0.5f;
            }
        }

        /// <summary>
        /// Whoever pushes it takes cloth from below, never more than there is: from the rail down, every thread that was drawn out
        /// comes back to its own length, and what hangs under it follows.
        /// </summary>
        private void Spare()
        {
            float most = _fall * 1.02f, most2 = most * most;
            for (var k = Wide; k < Count; k++)
            {
                ref var p = ref At[k];
                ref var q = ref At[k - Wide];
                float x = p.x - q.x, y = p.y - q.y, z = p.z - q.z, far = x * x + y * y + z * z;
                if (far <= most2) continue;
                far = most / Mathf.Sqrt(far);
                p.x = q.x + x * far;
                p.y = q.y + y * far;
                p.z = q.z + z * far;
            }
        }

        /// <summary>
        /// How far from the middle the edges go for somebody at a spot of the doorway: he takes the rings along, and whoever comes
        /// running reaches out for them before he is there.
        /// </summary>
        internal static void Room(Vector3 at, float speed, ref float left, ref float right)
        {
            var haste = Mathf.Clamp(speed - 2.5f, 0f, 5.5f);
            if (Mathf.Abs(at.x) > 0.9f || Mathf.Abs(at.z) > 0.24f + 0.17f * haste) return;
            var half = 0.27f + 0.03f * haste;
            left = Mathf.Max(left, half - at.x);
            right = Mathf.Max(right, half + at.x);
        }

        /// <summary>
        /// How much somebody at a distance before the doorway (m, negative past it) turns the cloth aside instead of pushing it along:
        /// little when he walks into it, all once he is through; whoever runs has it out of his way sooner.
        /// </summary>
        internal static float Aside(float before, float speed)
        {
            var haste = Mathf.Clamp(speed - 2.5f, 0f, 5.5f);
            return Mathf.Lerp(0.22f, 1.7f + 0.25f * haste, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.26f + 0.08f * haste, -0.20f + 0.08f * haste, before)));
        }

        /// <summary>Gathered as tight as it goes, the edge is this far from the middle.</summary>
        internal float Widest => Jamb - 0.14f;

        /// <summary>How far each row may swing towards the middle before it meets the other sheet (x).</summary>
        internal readonly float[] Wall = new float[Rows + 1];

        private void Touch()
        {
            for (var j = 1; j <= Rows; j++)
            {
                var wall = Wall[j];
                for (var k = j * Wide; k < (j + 1) * Wide; k++)
                {
                    var over = wall - At[k].x;
                    if (over * Side > 0f) At[k].x += over * 0.4f;
                }
            }
        }

        /// <summary>Two sheets of one doorway lie against each other where they meet; neither goes through the other.</summary>
        internal static void Part(HungCloth left, HungCloth right)
        {
            for (var j = 1; j <= Rows; j++)
            {
                float l = left.At[j * Wide + Cols].x, r = right.At[j * Wide + Cols].x;
                for (var i = 1; i < 4; i++)
                {
                    l = Mathf.Max(l, left.At[j * Wide + Cols - i].x);
                    r = Mathf.Min(r, right.At[j * Wide + Cols - i].x);
                }
                var middle = (l + r) * 0.5f;
                left.Wall[j] = Mathf.Max(middle, r) - 0.008f;
                right.Wall[j] = Mathf.Min(middle, l) + 0.008f;
                if (l <= r) continue;
                left.Wall[j] = middle - 0.008f;
                right.Wall[j] = middle + 0.008f;
            }
        }

        private void Meet(ref Limb limb, float share, float each)
        {
            Vector3 a = Vector3.Lerp(limb.WasA, limb.A, share), b = Vector3.Lerp(limb.WasB, limb.B, share), ab = b - a;
            float reach = limb.Radius + Skin, long2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            float low = Mathf.Min(a.y, b.y) - reach, high = Mathf.Max(a.y, b.y) + reach, near = Mathf.Min(a.z, b.z) - reach, far = Mathf.Max(a.z, b.z) + reach;
            float from = Mathf.Min(a.x, b.x) - reach, to = Mathf.Max(a.x, b.x) + reach;
            for (var k = Wide; k < Count; k++)
            {
                ref var p = ref At[k];
                if (p.z < near || p.z > far || p.y < low || p.y > high || p.x < from || p.x > to) continue;
                float px = p.x - a.x, py = p.y - a.y, pz = p.z - a.z;
                var t = Mathf.Clamp01((px * ab.x + py * ab.y + pz * ab.z) / long2);
                var out1 = new Vector3(px - ab.x * t, py - ab.y * t, pz - ab.z * t);
                var d = out1.magnitude;
                if (d >= reach) continue;
                out1 = d > 1e-4f ? out1 / d : new Vector3(Side, 0f, 0f);
                var way = new Vector3(out1.x + Side * limb.Part, out1.y, out1.z).normalized;
                // A body going through parts the sheets: each slides to its own jamb.
                var push = Mathf.Min((reach - d) / Mathf.Max(0.35f, Vector3.Dot(out1, way)), 0.035f);
                var at = p + way * (push * 0.5f);
                // Where the folds are packed and cannot give way to the side, it goes along in front of him.
                px = at.x - a.x - ab.x * t;
                py = at.y - a.y - ab.y * t;
                pz = at.z - a.z - ab.z * t;
                d = Mathf.Sqrt(px * px + py * py + pz * pz);
                if (d < reach && d > 1e-4f)
                {
                    d = Mathf.Min(reach - d, 0.035f) / d;
                    at.x += px * d;
                    at.y += py * d;
                    at.z += pz * d;
                }
                // It clings a little to what drags it.
                var drag = (Vector3.Lerp(limb.A - limb.WasA, limb.B - limb.WasB, t) * each - (at - _was[k])) * 0.05f;
                p = at + drag - way * Vector3.Dot(drag, way);
                Pressed[k] = 1f;
            }
        }

        /// <summary>Where each spot of it looks to: outwards when it hangs.</summary>
        private void Face()
        {
            for (var j = 0; j <= Rows; j++)
            for (var i = 0; i <= Cols; i++)
            {
                var k = j * Wide + i;
                var across = At[i < Cols ? k + 1 : k] - At[i > 0 ? k - 1 : k];
                var down = At[j < Rows ? k + Wide : k] - At[j > 0 ? k - Wide : k];
                var n = Vector3.Cross(across, down) * Side;
                var size = n.magnitude;
                if (size > 1e-7f) Faces[k] = n / size;
            }
        }
    }
}
