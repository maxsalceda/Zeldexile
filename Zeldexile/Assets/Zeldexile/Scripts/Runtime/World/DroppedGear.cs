using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World
{
    /// <summary>Equipment at rest. All pieces move together about the fist.
    /// Local Z runs towards the point or upper limb, Y is the display face.</summary>
    internal static class DroppedGear
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[12];
        private static readonly Dictionary<Mesh, Vector3[]> Supports = new Dictionary<Mesh, Vector3[]>();

        internal static Transform Build(Transform parent, WeaponInstance weapon)
        {
            var root = new GameObject("Empunhadura — " + weapon.Name).transform;
            root.SetParent(parent, false);
            MeshFilter body;
            switch (weapon.Class)
            {
                case WeaponClass.Bow:
                    // Leave the cord above ground. This is the hero's shared
                    // braced mesh, never the mutable copy flexed by the wrists.
                    body = TravelGear.Piece(weapon.Name, root, Vector3.zero,
                        Quaternion.LookRotation(Vector3.left, Vector3.forward));
                    body.sharedMesh = HeroBow.RestMesh();
                    break;
                case WeaponClass.Shield:
                    body = Shield(root, weapon.Definition);
                    break;
                default:
                    body = TravelGear.Piece(weapon.Name, root, Vector3.zero, Quaternion.identity);
                    body.sharedMesh = TravelGear.For(weapon.Definition).hand;
                    break;
            }
            Settle(root, Footprint(body), weapon.Class);
            return root;
        }

        // GroundDrop moves the pickup itself until impact. Re-evaluate the
        // final contact from that origin, never from the old visual offset.
        internal static void Land(Transform grip, WeaponClass kind)
        {
            if (grip == null || grip.parent == null || grip.childCount == 0) return;
            if (!grip.GetChild(0).TryGetComponent<MeshFilter>(out var body) || body.sharedMesh == null) return;
            Settle(grip, Footprint(body), kind);
        }

        // Keep the lowest point in each patch of the mesh. This costs only
        // once per model and includes crossguards, curved limbs and hand loops.
        private static Vector3[] Footprint(MeshFilter body)
        {
            var mesh = body.sharedMesh;
            if (Supports.TryGetValue(mesh, out var points)) return points;
            var cells = new Dictionary<Vector2Int, Vector3>();
            var rotation = body.transform.localRotation;
            var offset = body.transform.localPosition;
            foreach (var vertex in mesh.vertices)
            {
                var p = rotation * vertex + offset;
                var cell = new Vector2Int(Mathf.RoundToInt(p.x * 9f), Mathf.RoundToInt(p.z * 9f));
                if (!cells.TryGetValue(cell, out var low) || p.y < low.y) cells[cell] = p;
            }
            points = new Vector3[cells.Count];
            cells.Values.CopyTo(points, 0);
            Supports[mesh] = points;
            return points;
        }

        // A trigger, the disappearing enemy or another actor must not be
        // mistaken for the ground. Pick the highest supporting surface.
        private static bool Floor(Vector3 point, out RaycastHit ground)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * GroundDrop.Threshold, Vector3.down,
                Hits, 2f * GroundDrop.Threshold, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            ground = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.normal.y < 0.52f || hit.collider is CharacterController) continue;
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic) continue;
                if (found && ground.distance <= hit.distance) continue;
                ground = hit;
                found = true;
            }
            return found;
        }

        private static void Settle(Transform grip, Vector3[] supports, WeaponClass kind)
        {
            var p = grip.parent.position;
            // A repeatable diagonal on the approach, including on respawn.
            float roll = RegionMath.Hash01(173, Mathf.RoundToInt(p.x * 10f), Mathf.RoundToInt(p.z * 10f), (int)kind);
            float yaw = Mathf.Lerp(49f, 128f, roll) + (kind == WeaponClass.Bow ? 180f : 0f);
            float tail = 0f, tip = 0f, depth = 0f;
            foreach (var q in supports)
            {
                tail = Mathf.Min(tail, q.z);
                tip = Mathf.Max(tip, q.z);
                depth = Mathf.Max(depth, -q.y);
            }

            // A release in midair must travel with the falling pickup.
            // In shallow water avoid snapping a floating item to the bed.
            bool landed = Floor(p, out var ground);
            var water = WaterVolume.At(p) ?? WaterVolume.At(p - Vector3.up * GroundDrop.Threshold);
            if (!landed || water != null && ground.point.y < water.SurfaceY - 0.025f)
            {
                if (water != null && Mathf.Abs(p.y - water.SurfaceY + 0.025f) <= GroundDrop.Threshold)
                    p.y = water.SurfaceY - 0.025f;
                grip.SetPositionAndRotation(p + Vector3.up * (depth + 0.006f), Quaternion.Euler(0f, yaw, 0f));
                return;
            }
            p = ground.point;
            var normal = ground.normal;

            // A long shaft can span more than one terrain triangle. Follow
            // the chord between the ends, then lift only by the deepest contact.
            // When a step or wall blocks that direction try the other diagonals.
            float best = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                var heading = Quaternion.Euler(0f, yaw + i * 90f, 0f) * Vector3.forward;
                var axis = Vector3.ProjectOnPlane(heading, normal).normalized;
                if (Floor(p + axis * tail, out var rear) && Floor(p + axis * tip, out var front))
                {
                    var chord = front.point - rear.point;
                    if (Vector3.Dot(chord.normalized, axis) > 0.96f) axis = chord.normalized;
                }
                var rotation = Quaternion.LookRotation(axis, normal);
                float lift = 0f;
                int missed = 0;
                foreach (var q in supports)
                {
                    var point = p + rotation * q;
                    if (Floor(point, out var hit)) lift = Mathf.Max(lift, hit.point.y - point.y);
                    else
                    {
                        missed++;
                        lift = Mathf.Max(lift, -q.y);
                    }
                }

                // Some mesh edges, particularly the spear shaft, are longer
                // than a grid cell. Check their span as well as the vertices.
                for (float z = tail + 0.12f; z < tip; z += 0.12f)
                {
                    var point = p + axis * z;
                    if (Floor(point, out var hit)) lift = Mathf.Max(lift, hit.point.y - point.y + 0.014f);
                }

                float cost = lift + missed * 0.02f;
                if (cost >= best) continue;
                best = cost;
                grip.SetPositionAndRotation(p + Vector3.up * (lift + 0.006f), rotation);
                if (cost < 0.045f) break;
            }
        }

        // The hero's exported shield is split over many non-readable body
        // parts. This free-standing copy shares its compass shader, dimensions
        // and stitched boss, with proper grips visible as the shield turns.
        private static Mesh _disc, _frame;
        private static readonly Dictionary<int, Material> Enamels = new Dictionary<int, Material>();
        private const float GripX = -0.078f;
        private const float GripZ = -0.065f;

        private static MeshFilter Shield(Transform root, WeaponDefinition weapon)
        {
            if (_frame == null || _disc == null) ForgeShield();
            var turn = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            var center = -(turn * new Vector3(GripX, 0f, GripZ));
            var frame = TravelGear.Piece("Aro, rebites e pegada", root, center, turn);
            frame.sharedMesh = _frame;
            var face = TravelGear.Piece(weapon.Name, root, center, turn);
            face.sharedMesh = _disc;
            face.GetComponent<MeshRenderer>().sharedMaterial = Enamel(weapon.Tier);
            TravelGear.Piece("Medalhão solar", root, center, turn).sharedMesh = TravelGear.Boss();
            return frame;
        }

        private static Material Enamel(int tier)
        {
            if (Enamels.TryGetValue(tier, out var paint) && paint != null) return paint;
            paint = new Material(Shader.Find("Zeldexile/ToonOutlineTextured")) { name = "Escudo solar" };
            paint.EnableKeyword("ZX_ENAMEL");
            paint.SetFloat("_OutlineWidth", 0f);
            paint.SetVector("_DiscCenter", Vector3.zero);
            paint.SetVector("_DiscU", Vector3.right / 0.269f);
            paint.SetVector("_DiscV", Vector3.up / 0.269f);
            paint.SetFloat("_ShieldTier", tier);
            return Enamels[tier] = paint;
        }

        private static void ForgeShield()
        {
            var brass = (Color)new Color32(238, 165, 71, 250);
            var edge = (Color)new Color32(255, 214, 122, 255);
            var iron = (Color)new Color32(70, 87, 105, 224);
            var dark = (Color)new Color32(39, 39, 53, 145);
            var hide = (Color)new Color32(123, 61, 37, 19);
            var wood = (Color)new Color32(157, 86, 46, 17);
            var z = Vector3.forward;

            var blank = new TurnedParts();
            blank.Turn(Vector3.zero, z, 40, (0.010f, 0.269f, wood), (0.026f, 0.218f, wood),
                (0.035f, 0.152f, wood), (0.043f, 0.072f, wood), (0.044f, 0f, wood));
            _disc = blank.Build("Tábuas esmaltadas");

            var frame = new TurnedParts();
            frame.Turn(Vector3.zero, z, 40,
                (-0.010f, 0f, hide), (-0.010f, 0.251f, wood), (-0.013f, 0.254f, dark),
                (-0.013f, 0.272f, iron), (-0.003f, 0.283f, iron), (0.018f, 0.283f, iron),
                (0.029f, 0.277f, edge), (0.032f, 0.273f, brass), (0.034f, 0.259f, iron),
                (0.032f, 0.251f, iron), (0.021f, 0.248f, dark), (0.012f, 0.248f, dark));
            frame.Turn(Vector3.zero, z, 32, (0.036f, 0.078f, dark), (0.042f, 0.078f, iron),
                (0.054f, 0.061f, iron), (0.056f, 0f, dark));
            for (int i = 0; i < 12; i++)
            {
                float a = 2f * Mathf.PI * i / 12f;
                var rivet = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.239f;
                frame.Turn(rivet, z, 8, (0.016f, 0.013f, dark), (0.024f, 0.014f, brass),
                    (0.032f, 0.011f, edge), (0.037f, 0.003f, brass), (0.037f, 0f, brass));
            }

            // A raised, bound handgrip and a shallower forearm strap. In the
            // model frame the hand closes around (GripX, 0, GripZ).
            var grip = new Vector3(GripX, 0f, GripZ);
            frame.Turn(grip, Vector3.up, 10, (-0.081f, 0f, dark), (-0.081f, 0.017f, brass),
                (-0.064f, 0.017f, brass), (-0.058f, 0.014f, hide), (0.058f, 0.014f, hide),
                (0.064f, 0.017f, brass), (0.081f, 0.017f, brass), (0.081f, 0f, dark));
            for (int side = -1; side <= 1; side += 2)
            {
                var basePoint = new Vector3(GripX, side * 0.072f, 0f);
                frame.Turn(basePoint, z, 8, (GripZ, 0.013f, dark), (-0.023f, 0.014f, iron),
                    (-0.018f, 0.026f, brass), (-0.008f, 0.026f, dark));
            }
            var strap = new Vector3(0.085f, 0f, -0.060f);
            frame.Turn(strap, Vector3.up, 10,
                (-0.121f, 0f, hide), (-0.119f, 0.016f, brass), (-0.10f, 0.016f, hide),
                (0.10f, 0.016f, hide), (0.119f, 0.016f, brass), (0.121f, 0f, hide));
            for (int side = -1; side <= 1; side += 2)
                frame.Turn(strap + Vector3.up * (side * 0.107f), z, 8, (0f, 0.015f, hide),
                    (0.040f, 0.017f, hide), (0.045f, 0.026f, brass), (0.055f, 0.026f, hide));
            _frame = frame.Build("Ferragens do escudo");
        }

        // Join concentric rings into one cached mesh, including the back,
        // so the rivets and leather fittings do not require individual renderers.
        private sealed class TurnedParts
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Color32> _colors = new List<Color32>();
            private readonly List<int> _indices = new List<int>();

            internal void Turn(Vector3 origin, Vector3 axis, int sides, params (float z, float radius, Color tint)[] profile)
            {
                var rotation = Quaternion.FromToRotation(Vector3.forward, axis);
                for (int j = 0; j < profile.Length; j++)
                {
                    var (z, r, tint) = profile[j];
                    int start = _vertices.Count;
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        _vertices.Add(origin + rotation * new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), z));
                        _colors.Add(tint);
                        if (j == 0) continue;
                        int k = start + i;
                        int next = start + (i + 1) % sides;
                        if (profile[j - 1].radius > 0f)
                        {
                            _indices.Add(k - sides);
                            _indices.Add(next - sides);
                            _indices.Add(k);
                        }
                        if (r > 0f)
                        {
                            _indices.Add(k);
                            _indices.Add(next - sides);
                            _indices.Add(next);
                        }
                    }
                }
            }

            internal Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
