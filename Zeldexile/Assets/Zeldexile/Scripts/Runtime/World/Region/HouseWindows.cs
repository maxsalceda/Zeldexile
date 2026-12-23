using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The windows of one house: every sash in one mesh and every pane in another, so a house full of windows costs two
    /// draws. Turning a leaf moves only its own vertices, and only while it swings.
    /// </summary>
    internal sealed class HouseWindows : MonoBehaviour
    {
        private sealed class Moving
        {
            public Mesh Mesh;
            public Vector3[] Rest, RestNormals, Points, Normals;

            public void Turn(int from, int to, Vector3 hinge, Quaternion turn)
            {
                for (var i = from; i < to; i++)
                {
                    Points[i] = hinge + turn * (Rest[i] - hinge);
                    Normals[i] = turn * RestNormals[i];
                }
            }

            public void Send()
            {
                Mesh.SetVertices(Points);
                Mesh.SetNormals(Normals);
            }
        }

        internal readonly List<HouseWindow> All = new List<HouseWindow>();
        private Moving _sashes, _panes;
        private bool _dirty;

        internal static HouseWindows Build(Transform house, HouseCraft craft, Material wood, Material glass, List<Renderer> near)
        {
            if (craft.Casements.Count == 0) return null;
            var go = new GameObject("Janelas");
            go.transform.SetParent(house, false);
            var windows = go.AddComponent<HouseWindows>();
            windows._sashes = windows.Show("Folhas das janelas", craft.Sashes, wood, true, near);
            windows._panes = windows.Show("Vidros", craft.Panes, glass, false, near);
            foreach (var casement in craft.Casements)
            {
                var gap = new GameObject("Vão da janela");
                gap.transform.SetParent(go.transform, false);
                gap.transform.localPosition = casement.Middle;
                gap.transform.localRotation = Quaternion.LookRotation(casement.Out, Vector3.up);
                gap.AddComponent<BoxCollider>().size = casement.Size;
                gap.AddComponent<ClosedToHands>();
                var window = gap.AddComponent<HouseWindow>();
                window.Setup(windows, casement);
                // Within reach of whoever stands on a floor beside it, from either side of the wall.
                var sill = casement.Middle.y - casement.Size.y * 0.5f;
                var upstairs = craft.AlongWidth && casement.Middle.x > craft.LoftEdge - 0.2f && sill > craft.Loft && sill < craft.Loft + 1.75f;
                if (!casement.Stuck && (sill < HouseCraft.Floor + 1.75f || upstairs))
                {
                    var hand = new GameObject("Trinco da janela");
                    hand.transform.SetParent(go.transform, false);
                    hand.transform.localPosition = new Vector3(casement.Middle.x, (upstairs ? craft.Loft : HouseCraft.Floor) + 0.85f, casement.Middle.z);
                    window.Latch = hand.AddComponent<WindowLatch>();
                    window.Latch.Window = window;
                }
                windows.All.Add(window);
            }
            return windows;
        }

        private Moving Show(string label, StylizedTree.Builder source, Material material, bool shadow, List<Renderer> near)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var mesh = RegionAssets.Own(gameObject, StylizedTree.Finish(source, label));
            mesh.MarkDynamic();
            // Room for the leaves that swing into the house.
            var bounds = mesh.bounds;
            bounds.Expand(1.4f);
            mesh.bounds = bounds;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!shadow) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            near.Add(renderer);
            var moving = new Moving { Mesh = mesh, Rest = source.Vertices.ToArray(), RestNormals = source.Normals.ToArray(), Points = source.Vertices.ToArray(), Normals = source.Normals.ToArray() };
            return moving;
        }

        internal void Turn(HouseCraft.Casement casement, float open)
        {
            foreach (var leaf in casement.Leaves)
            {
                var turn = Quaternion.Euler(0f, leaf.Turn * open, 0f);
                _sashes.Turn(leaf.First, leaf.End, leaf.Hinge, turn);
                _panes.Turn(leaf.Pane, leaf.PaneEnd, leaf.Hinge, turn);
            }
            _dirty = true;
        }

        private void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            _sashes.Send();
            _panes.Send();
        }
    }

    /// <summary>One window: opens and closes, and lets the arrows through while it is open.</summary>
    internal sealed class HouseWindow : MonoBehaviour
    {
        internal WindowLatch Latch;
        internal bool Open { get; private set; }
        /// <summary>0 closed, 1 wide open.</summary>
        internal float Swing { get; private set; }

        private HouseWindows _all;
        private HouseCraft.Casement _casement;

        internal void Setup(HouseWindows all, HouseCraft.Casement casement)
        {
            _all = all;
            _casement = casement;
            enabled = false;
        }

        internal void Push(bool open)
        {
            if (Open == open) return;
            Open = open;
            enabled = true;
        }

        /// <summary>For the captures and tests: sets the leaves without waiting.</summary>
        internal void Set(bool open)
        {
            Open = open;
            Swing = open ? 1f : 0f;
            _all.Turn(_casement, Swing);
            enabled = false;
        }

        private void Update()
        {
            var goal = Open ? 1f : 0f;
            // Quick at first, slower as it comes to rest.
            Swing = Mathf.MoveTowards(Swing, goal, Time.deltaTime * Mathf.Lerp(0.45f, 2.3f, Mathf.Clamp01(Mathf.Abs(goal - Swing) / 0.45f)));
            _all.Turn(_casement, Swing);
            if (Mathf.Approximately(Swing, goal)) enabled = false;
        }

        /// <summary>Whether this collider is only the empty air of an open window.</summary>
        internal static bool IsAir(Collider body) => body.TryGetComponent<HouseWindow>(out var window) && window.Swing > 0.5f;
    }

    /// <summary>The hand on the latch: the use key opens and closes the window.</summary>
    internal sealed class WindowLatch : Interactable
    {
        internal HouseWindow Window;

        private void Awake() => Range = 1.45f;

        public override string Prompt => Window.Open ? "Fechar a janela" : "Abrir a janela";

        public override void Interact(PlayerCharacter player) => Window.Push(!Window.Open);
    }
}
