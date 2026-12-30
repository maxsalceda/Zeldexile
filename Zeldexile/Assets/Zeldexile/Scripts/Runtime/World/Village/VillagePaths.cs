using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Zeldexile.Gameplay;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// Where the villagers can walk: one navigation mesh for each settlement, built on worker threads from the same
    /// colliders the hero walks on, so floors, stairs, lofts and porches need no hand-placed path.
    /// </summary>
    internal sealed class VillagePaths : MonoBehaviour
    {
        /// <summary>Settlements: middle and size on the map (metres).</summary>
        private static readonly (string name, float u, float v, float width, float depth)[] Grounds =
        {
            ("Vila", 357f, 247f, 136f, 144f),
            ("Ponte", 529f, 567f, 52f, 52f),
            ("Passo", 96f, 598f, 46f, 46f),
            ("Barqueiros", 644f, 268f, 52f, 94f),
            ("Fazenda", 800f, 213f, 76f, 150f),
            ("Acampamento", 515.5f, 126f, 51f, 40f)
        };

        internal const float Radius = 0.22f, Tall = 1.6f;

        private sealed class Ground
        {
            internal string Name;
            internal Bounds Box;
            internal NavMeshData Data;
            internal NavMeshDataInstance Placed;
            internal bool Ready;
        }

        private readonly List<Ground> _grounds = new List<Ground>();
        private NavMeshBuildSettings _settings;
        private RegionWorld _world;

        internal int Agent => _settings.agentTypeID;
        internal bool AllReady { get; private set; }
        /// <summary>How long the five settlements took to be ready, for the log and the tests (s).</summary>
        internal float Seconds { get; private set; }

        internal static VillagePaths Build(RegionWorld world, Transform root)
        {
            var go = new GameObject("Caminhos dos moradores");
            go.transform.SetParent(root, false);
            var paths = go.AddComponent<VillagePaths>();
            paths._world = world;
            var s = NavMesh.CreateSettings();
            s.agentRadius = Radius;
            s.agentHeight = Tall;
            s.agentClimb = 0.34f;
            s.agentSlope = 50f;
            // Beds, tables and crates are no ground: an island this small is left out.
            s.minRegionArea = 4f;
            s.overrideVoxelSize = true;
            s.voxelSize = 0.0733f;
            s.buildHeightMesh = true;
            paths._settings = s;
            var eye = world.SpawnPoint;
            foreach (var (name, u, v, width, depth) in Grounds)
            {
                var middle = world.WorldAt(u, v);
                paths._grounds.Add(new Ground { Name = name, Box = new Bounds(middle, new Vector3(width, 60f, depth)) });
            }
            paths._grounds.Sort((a, b) => (a.Box.center - eye).sqrMagnitude.CompareTo((b.Box.center - eye).sqrMagnitude));
            paths.StartCoroutine(paths.Lay());
            return paths;
        }

        private IEnumerator Lay()
        {
            // The colliders of this frame enter the physics scene first.
            yield return null;
            yield return new WaitForFixedUpdate();
            var started = Time.realtimeSinceStartup;
            foreach (var ground in _grounds)
            {
                var sources = Sources(ground.Box);
                ground.Data = new NavMeshData(_settings.agentTypeID) { name = "Caminhos de " + ground.Name };
                ground.Placed = NavMesh.AddNavMeshData(ground.Data);
                yield return NavMeshBuilder.UpdateNavMeshDataAsync(ground.Data, _settings, sources, ground.Box);
                ground.Ready = true;
            }

            AllReady = true;
            Seconds = Time.realtimeSinceStartup - started;
            Debug.Log($"Exzel: caminhos dos moradores prontos em {Seconds:0.0} s.");
        }

        private List<NavMeshBuildSource> Sources(Bounds box)
        {
            // Whatever moves is not ground: doors, people and creatures.
            var skip = new List<NavMeshBuildMarkup>();
            void Skip(Component thing)
            {
                if (thing != null) skip.Add(new NavMeshBuildMarkup { root = thing.transform, ignoreFromBuild = true });
            }
            Skip(_world.Player);
            // The relief of the roads is a hand high: feet find it by themselves, and the way is the same without it.
            var beds = _world.Root.Find("Trilhas/" + Region.PathRibbonBuilder.Beds);
            if (beds != null) Skip(beds);
            foreach (var house in _world.Houses) if (house.Door != null) Skip(house.Door.Leaf);
            foreach (var enemy in Combat.EnemyBrain.Active) if (enemy != null && box.Contains(enemy.transform.position)) Skip(enemy);
            if (CorralHerd.Current != null) foreach (var cow in CorralHerd.Current.Cows) Skip(cow.Body);
            // The dog lies under his awning, too low for people.
            if (CampDog.Current != null) Skip(CampDog.Current.Roof);
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(box, ~(1 << 2), NavMeshCollectGeometry.PhysicsColliders, 0, skip, sources);
            // Barrels and crates are walked around where they were left, wherever they end up.
            foreach (var prop in Region.LooseProp.All)
                if (box.Intersects(prop.Home))
                    sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, transform = Matrix4x4.Translate(prop.Home.center), size = prop.Home.size, area = 1 });
            // Nobody steps on the offering of the crossroads, there or not at this hour.
            var offering = Region.NightOffering.Current;
            if (offering != null && box.Intersects(offering.Home))
                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, transform = Matrix4x4.Translate(offering.Home.center), size = offering.Home.size, area = 1 });
            // Nobody takes the short way through the lake; the boards of the pier stand above it.
            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.ModifierBox,
                transform = Matrix4x4.Translate(new Vector3(box.center.x, _world.Origin.y - 24.95f, box.center.z)),
                size = new Vector3(box.size.x + 2f, 50f, box.size.z + 2f),
                area = 1
            });
            return sources;
        }

        private void OnDestroy()
        {
            foreach (var ground in _grounds) if (ground.Placed.valid) ground.Placed.Remove();
            if (_settings.agentTypeID != 0) NavMesh.RemoveSettings(_settings.agentTypeID);
        }

        /// <summary>For the tests: as in the first moments of a journey, before there are paths.</summary>
        internal bool Blind;

        internal bool ReadyAt(Vector3 p)
        {
            if (Blind) return false;
            foreach (var ground in _grounds) if (ground.Ready && ground.Box.Contains(p)) return true;
            return false;
        }

        internal bool SameGround(Vector3 a, Vector3 b)
        {
            foreach (var ground in _grounds) if (ground.Box.Contains(a) && ground.Box.Contains(b)) return true;
            return false;
        }

        internal NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = _settings.agentTypeID, areaMask = NavMesh.AllAreas };

        /// <summary>The closest place on foot to a point, on the same floor: never the top of the bed or of the table by it.</summary>
        internal bool Nearest(Vector3 p, out Vector3 at, float reach = 1.9f)
        {
            at = p;
            if (Blind) return false;
            if (NavMesh.SamplePosition(p, out var hit, 0.3f, Filter) && Level(hit.position, p)) { at = hit.position; return true; }
            var best = float.MaxValue;
            for (var r = 0.3f; r <= reach; r += 0.3f)
            {
                var n = Mathf.Max(8, Mathf.CeilToInt(r * 14f));
                for (var i = 0; i < n; i++)
                {
                    var a = i * Mathf.PI * 2f / n;
                    if (!NavMesh.SamplePosition(p + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r), out hit, 0.34f, Filter) || !Level(hit.position, p)) continue;
                    var d = (hit.position - p).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    at = hit.position;
                }
                if (best < r * r) return true;
            }
            return best < float.MaxValue;
        }

        private static bool Level(Vector3 a, Vector3 b) => Mathf.Abs(a.y - b.y) < 0.33f;

        private NavMeshPath _path;

        /// <summary>Where the way from one place to another ends, for the messages of the tests.</summary>
        internal Vector3 End(Vector3 from, Vector3 to)
        {
            if (Way(from, to) >= 0f || _path.corners.Length == 0) return to;
            return _path.corners[_path.corners.Length - 1];
        }

        /// <summary>Metres on foot from one place to another, or -1 when there is no whole way.</summary>
        internal float Way(Vector3 from, Vector3 to)
        {
            _path ??= new NavMeshPath();
            if (!Nearest(from, out var a) || !Nearest(to, out var b) || !NavMesh.CalculatePath(a, b, Filter, _path) || _path.status != NavMeshPathStatus.PathComplete) return -1f;
            var sum = 0f;
            var corners = _path.corners;
            for (var i = 1; i < corners.Length; i++) sum += Vector3.Distance(corners[i - 1], corners[i]);
            return sum;
        }
    }
}
