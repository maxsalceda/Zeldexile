using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The pieces hidden in the valley (HiddenSites) and the only clue to them: red petals of the coral tree, on the ground or
    /// afloat, a few steps from each. A young coral tree stands by the one under the Ponte da Saída, the only one of the valley.
    /// </summary>
    internal sealed class HiddenOutfit : MonoBehaviour
    {
        internal static HiddenOutfit Current { get; private set; }
        /// <summary>Those still to be found.</summary>
        internal readonly List<HiddenPiece> Pieces = new List<HiddenPiece>();
        /// <summary>Ids already found in this journey.</summary>
        internal readonly List<string> Found = new List<string>();
        internal int Total { get; private set; }
        /// <summary>Petals lying still and petals afloat.</summary>
        internal int Lying { get; private set; }
        internal int Afloat { get; private set; }

        private const float TreeU = 920.3f, TreeV = 255.8f;
        private RegionWorld _world;
        private System.Random _dice;
        private Material _paint;
        private readonly List<Vector3> _at = new List<Vector3>(), _normals = new List<Vector3>();
        private readonly List<Color> _tints = new List<Color>();
        private readonly List<int> _faces = new List<int>();

        internal static void Build(RegionWorld world, Transform root)
        {
            var sites = HiddenSites.Of(world.Data.id);
            if (sites.Count == 0 || world.Player == null) return;
            var all = new GameObject("Traje escondido").AddComponent<HiddenOutfit>();
            all.transform.SetParent(root, false);
            all._world = world;
            all._dice = new System.Random(world.Data.seed + 5077);
            all.Total = sites.Count;
            Current = all;
            world.PlantTree("corticeira_0", TreeU, TreeV, 205f, 1f);
            Physics.SyncTransforms();
            all._paint = RegionAssets.Own(all.gameObject, new Material(Shader.Find("Zeldexile/Camp")) { name = "Pétalas de corticeira" });
            all._paint.SetFloat("_Hearth", 0f);
            foreach (var site in sites) all.Hide(site);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>What was found before the journey was saved is not there any more.</summary>
        internal void Restore(List<string> found)
        {
            if (found == null) return;
            Found.Clear();
            Found.AddRange(found);
            foreach (var piece in Pieces.ToArray())
                if (found.Contains(piece.Site.Id))
                {
                    Pieces.Remove(piece);
                    Destroy(piece.gameObject);
                }
        }

        /// <summary>The carved stone of that name closest to a spot of the region.</summary>
        private Transform Stone(string name, HiddenSite site)
        {
            var spot = _world.WorldAt(site.U, site.V);
            Transform best = null;
            var near = 14f * 14f;
            foreach (var solid in transform.parent.GetComponentsInChildren<MeshCollider>())
            {
                if (solid.name != name) continue;
                var gap = solid.transform.position - spot;
                gap.y = 0f;
                if (gap.sqrMagnitude >= near) continue;
                near = gap.sqrMagnitude;
                best = solid.transform;
            }
            if (best == null) Debug.LogError($"Traje escondido: falta a pedra '{name}' para {site.Id}.");
            return best;
        }

        private static bool Top(Vector3 above, float depth, out RaycastHit hit)
        {
            hit = default;
            var best = float.MaxValue;
            foreach (var one in Physics.RaycastAll(above, Vector3.down, depth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (one.collider is CharacterController || one.collider.attachedRigidbody != null || one.distance >= best) continue;
                best = one.distance;
                hit = one;
            }
            return best < float.MaxValue;
        }

        private void Hide(HiddenSite site)
        {
            var piece = new ArmorPiece(ArmorCatalog.Find(site.Set), site.Slot);
            var go = new GameObject("Escondido: " + site.Id) { layer = 2 };
            go.transform.SetParent(transform, false);
            var here = go.transform;
            switch (site.Id)
            {
                case HiddenSites.OnGuardian:
                {
                    var stone = Stone("guardia", site);
                    if (stone == null) break;
                    // Worn by the statue, over the hood: the middle of its head.
                    here.SetPositionAndRotation(stone.TransformPoint(new Vector3(0f, 2.97f, 0f)), stone.rotation);
                    Wear(here, piece, 1.95f);
                    Strew(stone.position, 0.6f, 5f, 34, true, 9f);
                    Strew(stone.position, 0.3f, 2.2f, 12, false, 5f);
                    break;
                }
                case HiddenSites.OnAltar:
                {
                    var stone = Stone("altar", site);
                    if (stone == null) break;
                    var at = stone.position;
                    if (Top(at + Vector3.up * 3f, 4f, out var hit)) at = hit.point;
                    // Beside the pointer of the sundial, not run through by it.
                    var rest = at + Quaternion.Euler(0f, stone.eulerAngles.y - 37f, 0f) * new Vector3(0.5f, 0f, 0f);
                    if (Top(rest + Vector3.up * 1.5f, 3f, out var bed)) rest = bed.point;
                    here.SetPositionAndRotation(rest, Quaternion.Euler(0f, stone.eulerAngles.y - 37f, 0f));
                    ClothingArt.Lay(here, piece);
                    Strew(at, 0.35f, 0.85f, 12, false, 1f);
                    Strew(at, 1f, 4.2f, 34, false, 2f);
                    break;
                }
                case HiddenSites.InHand:
                {
                    var stone = Stone("mao", site);
                    if (stone == null) break;
                    // Between the palm and the pointer of the astrolabe.
                    var from = stone.TransformPoint(new Vector3(-0.08f, 1.32f, 0.75f));
                    var into = -stone.forward;
                    var at = stone.TransformPoint(new Vector3(-0.08f, 1.32f, 0.2f));
                    var face = stone.forward;
                    if (stone.GetComponent<MeshCollider>().Raycast(new Ray(from, into), out var hit, 2.5f))
                    {
                        at = hit.point;
                        face = hit.normal;
                    }
                    // Lay turns them 37 degrees about their own up: undone, so that the fingers hang.
                    here.SetPositionAndRotation(at + face * 0.01f, Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, face), face) * Quaternion.Euler(0f, -37f, 0f));
                    Hang(here, piece);
                    Strew(stone.position, 0.9f, 5.5f, 40, true, 9f);
                    break;
                }
                case HiddenSites.UnderBridge:
                {
                    var at = _world.WorldAt(site.U, site.V, 0.01f);
                    // The waist up the slope, the hem towards the river.
                    var slope = _world.GroundNormal(site.U, site.V);
                    here.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, slope), slope) * Quaternion.Euler(0f, -20f, 0f));
                    Hang(here, piece);
                    Strew(at, 0.5f, 3.4f, 44, false, 3f);
                    break;
                }
                case HiddenSites.OnRock:
                {
                    var at = _world.WorldAt(site.U + 0.45f, site.V + 0.35f);
                    if (Top(at + Vector3.up * 1.6f, 3f, out var hit)) at = hit.point;
                    here.position = at;
                    ClothingArt.Lay(here, piece);
                    Strew(at, 0.3f, 2.6f, 26, false, 1.6f);
                    // At the foot of the lower wall: this is the side to climb.
                    Strew(_world.WorldAt(580.4f, 712.4f), 0.3f, 3f, 40, false, 3f, 0.24f);
                    break;
                }
            }

            foreach (var part in go.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 2;
            var hidden = go.AddComponent<HiddenPiece>();
            hidden.Setup(this, site, piece);
            Pieces.Add(hidden);
        }

        /// <summary>A headpiece upright on a head of stone of its size, its middle at the parent.</summary>
        private static void Wear(Transform parent, ArmorPiece piece, float size)
        {
            var cloth = new GameObject(piece.Name).transform;
            cloth.SetParent(parent, false);
            if (!Characters.KayaBody.LayOut(cloth, piece)) return;
            // LayOut turned it on its back; the same turn again undoes it.
            cloth.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            cloth.localScale = Vector3.one * size;
            var mesh = cloth.GetChild(0);
            var middle = cloth.GetComponentInChildren<MeshRenderer>().bounds.center;
            // The joint of the head is at the top of the neck: the middle of the skull is a hand above it.
            if (Characters.KayaBody.BoneIn(piece, "Head", out var joint)) middle = mesh.TransformPoint(joint) + (parent.up * 0.095f + parent.forward * 0.015f) * size;
            else Debug.LogError("Traje escondido: o adorno não diz onde fica a cabeça.");
            mesh.position += parent.position - middle;
        }

        /// <summary>The garment against a wall whose normal is the up of the parent, touching it.</summary>
        private static void Hang(Transform parent, ArmorPiece piece)
        {
            // The floor of a garment is found in the axes of the world: it is laid flat first and taken to the wall afterwards.
            var at = parent.position;
            var turn = parent.rotation;
            parent.rotation = Quaternion.identity;
            ClothingArt.Lay(parent, piece);
            parent.SetPositionAndRotation(at, turn);
        }

        // ------------------------------------------------------------------------------------------------ petals

        /// <summary>Petals between two distances of a spot, on whatever is under them; afloat when there is lake over it.</summary>
        private void Strew(Vector3 middle, float inner, float outer, int count, bool floating, float above, float caught = 0f)
        {
            _at.Clear();
            _normals.Clear();
            _tints.Clear();
            _faces.Clear();
            var afloat = new List<FloatingPetals.One>();
            var lake = _world.Water.LakeVolume;
            var kept = 0;
            for (var tries = 0; kept < count && tries < count * 6; tries++)
            {
                var a = Roll(0f, Mathf.PI * 2f);
                // More of them close to it.
                var r = Mathf.Lerp(inner, outer, Mathf.Pow(Roll(0f, 1f), 1.35f));
                var from = middle + new Vector3(Mathf.Sin(a) * r, above, Mathf.Cos(a) * r);
                if (!Top(from, above + 7f, out var hit)) continue;
                var size = Roll(0.042f, 0.062f);
                var tint = Color.Lerp(new Color(0.56f, 0.025f, 0.075f, 0f), new Color(0.93f, 0.17f, 0.15f, 0f), Roll(0f, 1f));
                var spin = Roll(0f, 360f);
                if (floating)
                {
                    if (lake == null || hit.point.y > lake.SurfaceY - 0.08f) continue;
                    afloat.Add(new FloatingPetals.One { Spot = new Vector3(hit.point.x, lake.SurfaceY, hit.point.z), Spin = spin, Size = size, Phase = Roll(0f, 6.28f), Tint = tint });
                }
                else
                {
                    if (hit.normal.y < 0.6f) continue;
                    // In tall turf they hang on the blades: on the ground nobody would see them.
                    Petal(hit.point + hit.normal * 0.012f + Vector3.up * Roll(caught * 0.35f, caught), Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(Roll(-14f, 14f), spin, Roll(-14f, 14f)), size, tint, _at, _normals, _tints, _faces);
                }
                kept++;
            }

            if (floating)
            {
                Afloat += kept;
                Raise("Pétalas na água").gameObject.AddComponent<FloatingPetals>().Setup(afloat, lake);
                return;
            }
            Lying += kept;
            var view = Raise("Pétalas no chão");
            var origin = middle;
            view.transform.position = origin;
            for (var i = 0; i < _at.Count; i++) _at[i] -= origin;
            var mesh = RegionAssets.Own(view.gameObject, new Mesh { name = view.name });
            mesh.SetVertices(_at);
            mesh.SetNormals(_normals);
            mesh.SetColors(_tints);
            mesh.SetTriangles(_faces, 0);
            view.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var lod = view.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.05f, new Renderer[] { view }) });
            lod.RecalculateBounds();
        }

        private float Roll(float lo, float hi) => Mathf.Lerp(lo, hi, (float)_dice.NextDouble());

        private MeshRenderer Raise(string name)
        {
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(transform, false);
            var view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = _paint;
            view.shadowCastingMode = ShadowCastingMode.Off;
            return view;
        }

        /// <summary>The wing petal of a coral tree: long, a boat along its rib, the tip curled up. Both faces are drawn.</summary>
        internal static void Petal(Vector3 at, Quaternion turn, float half, Color tint, List<Vector3> points, List<Vector3> normals, List<Color> tints, List<int> faces)
        {
            const int rows = 5;
            for (var side = 0; side < 2; side++)
            {
                var first = points.Count;
                for (var i = 0; i < rows; i++)
                {
                    var t = i / (rows - 1f);
                    var z = (t * 2f - 1f) * half;
                    var wide = half * 0.62f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.10f, 0.95f, t)), 0.7f);
                    var lift = half * 0.55f * Mathf.Pow(Mathf.Abs(t - 0.4f) * 1.6f, 2f);
                    for (var k = -1; k <= 1; k++)
                    {
                        points.Add(at + turn * new Vector3(k * wide, lift + Mathf.Abs(k) * wide * 0.34f, z));
                        var n = turn * new Vector3(-k * 0.35f, 1f, (0.4f - t) * 0.8f).normalized;
                        // The light comes from above for both: a thin petal glows through.
                        normals.Add(side == 0 ? n : Vector3.Lerp(-n, Vector3.up, 0.6f).normalized);
                        var c = tint * (k == 0 ? 0.80f : 1f + 0.12f * t);
                        c.a = 0f;
                        tints.Add(c);
                    }
                }
                for (var i = 0; i + 1 < rows; i++)
                for (var k = 0; k < 2; k++)
                {
                    int a = first + i * 3 + k, b = a + 1, c = a + 3, d = a + 4;
                    if (side == 0) faces.AddRange(new[] { a, c, b, b, c, d });
                    else faces.AddRange(new[] { a, b, c, b, d, c });
                }
            }
        }
    }

    /// <summary>Petals that ride the small waves of the lake, each around its own spot.</summary>
    internal sealed class FloatingPetals : MonoBehaviour
    {
        internal struct One
        {
            internal Vector3 Spot;
            internal float Spin, Size, Phase;
            internal Color Tint;
        }

        private readonly List<Vector3> _at = new List<Vector3>(), _normals = new List<Vector3>();
        private readonly List<Color> _tints = new List<Color>();
        private readonly List<int> _faces = new List<int>();
        private List<One> _all;
        private WaterVolume _lake;
        private Mesh _mesh;
        private Vector3 _middle;
        private bool _drawn;

        internal void Setup(List<One> all, WaterVolume lake)
        {
            _all = all;
            _lake = lake;
            foreach (var one in all) _middle += one.Spot / all.Count;
            transform.position = _middle;
            _mesh = RegionAssets.Own(gameObject, new Mesh { name = name });
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            Ride();
        }

        private void LateUpdate()
        {
            var eye = Camera.main;
            // A petal is a hand wide: from farther than this there is nothing to see.
            var near = eye != null && (eye.transform.position - _middle).sqrMagnitude < 60f * 60f;
            if (near != _drawn) GetComponent<MeshRenderer>().enabled = _drawn = near;
            if (near) Ride();
        }

        private void Ride()
        {
            _at.Clear();
            _normals.Clear();
            _tints.Clear();
            var whole = _faces.Count == 0;
            var faces = whole ? _faces : Spare;
            Spare.Clear();
            var t = Time.timeSinceLevelLoad;
            foreach (var one in _all)
            {
                var spot = one.Spot + new Vector3(Mathf.Sin(t * 0.21f + one.Phase), 0f, Mathf.Cos(t * 0.17f + one.Phase * 2f)) * 0.16f;
                spot.y = _lake.HeightAt(spot) + 0.018f;
                var turn = Quaternion.Euler(5f * Mathf.Sin(t * 1.1f + one.Phase), one.Spin + 14f * Mathf.Sin(t * 0.13f + one.Phase), 5f * Mathf.Cos(t * 0.9f + one.Phase));
                HiddenOutfit.Petal(spot - _middle, turn, one.Size, one.Tint, _at, _normals, _tints, faces);
            }
            _mesh.SetVertices(_at);
            _mesh.SetNormals(_normals);
            if (!whole) return;
            _mesh.SetColors(_tints);
            _mesh.SetTriangles(_faces, 0);
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(14f, 2f, 14f));
        }

        private static readonly List<int> Spare = new List<int>();
    }

    /// <summary>One hidden piece where it was left. No beam and no sound: whoever finds it saw the petals.</summary>
    internal sealed class HiddenPiece : Interactable
    {
        private HiddenOutfit _all;
        private ArmorPiece _piece;
        private Renderer[] _looks;
        private Transform _cloth;
        private Vector3 _size;
        private float _shown = 1f;
        internal HiddenSite Site { get; private set; }
        internal bool Taken { get; private set; }
        /// <summary>There to be taken now: always, or only by night.</summary>
        internal bool Here => !Taken && _shown > 0.5f;

        public override string Prompt => $"Pegar {_piece.Name}";

        internal void Setup(HiddenOutfit all, HiddenSite site, ArmorPiece piece)
        {
            _all = all;
            Site = site;
            _piece = piece;
            _looks = GetComponentsInChildren<Renderer>();
            Range = site.Reach;
            if (transform.childCount == 0) return;
            _cloth = transform.GetChild(0);
            _size = _cloth.localScale;
            var lod = gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.006f, _looks) });
            lod.RecalculateBounds();
            if (site.ByNight) Dusk(true);
        }

        private void Update()
        {
            if (Site.ByNight && !Taken) Dusk(false);
        }

        private void Dusk(bool atOnce)
        {
            var sky = AtmosphereController.Current;
            // It comes with the last light and goes with the first: grown in a breath, never in a blink.
            var night = sky != null && sky.SunHeight < -0.06f;
            var shown = atOnce ? (night ? 1f : 0f) : Mathf.MoveTowards(_shown, night ? 1f : 0f, Time.deltaTime / 1.6f);
            if (shown == _shown && !atOnce) return;
            _shown = shown;
            Range = Here ? Site.Reach : 0f;
            foreach (var look in _looks) look.enabled = shown > 0.01f;
            _cloth.localScale = _size * Mathf.Max(0.01f, Mathf.SmoothStep(0f, 1f, shown));
        }

        public override void Interact(PlayerCharacter player)
        {
            if (!Here || !player.GiveArmor(_piece, wear: player.HasPlaceFor(_piece))) return;
            Taken = true;
            enabled = false;
            _all.Pieces.Remove(this);
            _all.Found.Add(Site.Id);
            player.AddLog($"{_piece.Set.Name}: {_all.Found.Count} de {_all.Total} peças.");
            PickupFlight.Lift(transform, player, true, false);
        }
    }
}
