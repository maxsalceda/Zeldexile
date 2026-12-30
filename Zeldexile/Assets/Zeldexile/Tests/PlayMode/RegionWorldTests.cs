using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The start region running in the engine: it builds, its ground is continuous across sectors and has no holes,
    /// the entrance is safe, bridges carry the player, and a capsule with the player's size and limits can walk every
    /// path end to end. Writes Logs/vale/percursos.txt with the measured lengths and walking times.
    /// </summary>
    public sealed class RegionWorldTests
    {
        private RegionWorld _world;

        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            if (RegionWorld.Current == null)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
                for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            }

            _world = RegionWorld.Current;
            Assert.That(_world, Is.Not.Null, "RegionWorld did not start.");
            yield return null;
        }

        [Test]
        public void RegionBuildsWithItsContent()
        {
            Assert.That(_world.Data.id, Is.EqualTo("vale_inicial"));
            Assert.That(_world.Nature.InstanceCount, Is.GreaterThan(20000));
            Assert.That(_world.Bridges.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(_world.Water.LakeSurface, Is.Not.Null);
            Assert.That(_world.Water.Streams.Count, Is.EqualTo(_world.Terrain.StreamCount));
            Assert.That(_world.PickupCount, Is.GreaterThan(50));
            Assert.That(_world.Player, Is.Not.Null);
            foreach (var (stage, ms) in _world.Timings) TestContext.WriteLine($"{stage}: {ms} ms");
        }

        /// <summary>No modelled stone runs through a house, a cart, a sign, a fence, a tree or a creature.</summary>
        [UnityTest]
        public IEnumerator OutcropsRunThroughNothing()
        {
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();
            var near = new Collider[64];
            var wrong = new List<string>();
            var stones = _world.GetComponentsInChildren<MeshCollider>().Concat(Object.FindObjectsByType<MeshCollider>()).Distinct()
                .Where(c => c.name.Contains("/" + ScatterCatalog.Outcrop + "/")).ToList();
            Assert.That(stones.Count, Is.GreaterThan(900));
            foreach (var stone in stones)
            {
                var box = stone.bounds;
                var n = Physics.OverlapBoxNonAlloc(box.center, box.extents * 0.8f, near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < n; i++)
                {
                    var other = near[i];
                    if (other == stone || other is TerrainCollider || other.name == "Terra da estrada" || other.name.StartsWith("Setor") || other.name.Contains("/rocha") || other.name.Contains("/penedo") || other.name.Contains("/pedra/")) continue;
                    // Rounded and boxed shapes tell for sure; other meshes count by their box below.
                    if (!(other is MeshCollider))
                    {
                        if (Physics.ComputePenetration(other, other.transform.position, other.transform.rotation, stone, stone.transform.position, stone.transform.rotation, out _, out var deep) && deep > 0.02f)
                            wrong.Add($"{stone.name} ({box.center.x - _world.Origin.x:0},{box.center.z - _world.Origin.z:0}) x {other.name} [{other.GetType().Name}] {deep:0.00} m");
                        continue;
                    }

                    // Closest point of a convex shape; other meshes count by their box.
                    var hit = other is MeshCollider m && !m.convex ? m.bounds.ClosestPoint(box.center) : other.ClosestPoint(box.center);
                    if (!stone.bounds.Contains(hit) || other.bounds.size.x > 60f) continue;
                    wrong.Add($"{stone.name} ({box.center.x - _world.Origin.x:0},{box.center.z - _world.Origin.z:0}) x {other.name} [{other.GetType().Name}]");
                }
            }

            foreach (var w in wrong) TestContext.WriteLine(w);
            Assert.That(wrong.Count, Is.LessThanOrEqualTo(0), string.Join("; ", wrong.Take(12)));
        }

        /// <summary>The trees in flower shed petals, and each one falls from the crown to the ground or to what stands in its way.</summary>
        [UnityTest]
        public IEnumerator TreesInFlowerShedPetalsThatLandOnSomething()
        {
            var petals = _world.Petals;
            Assert.That(petals.Trees, Is.GreaterThan(100), "Few trees in flower.");
            var grove = _world.WorldAt(586f, 108f, 1.7f);
            petals.enabled = false;
            petals.Ways = new List<(Vector3 From, Vector3 To)>();
            try
            {
                var spent = petals.Spent;
                var frames = 0;
                for (; frames < 900 && petals.Around(grove); frames++) yield return null;
                Assert.That(petals.Around(grove), Is.False, "The squares around the grove were never ready.");
                TestContext.WriteLine($"{petals.Trees} trees in flower; {petals.Petals} petals in {petals.Squares} squares around the grove; {petals.Ways.Count} ways found in {petals.Spent - spent:0.0} ms over {frames} frames");
                Assert.That(petals.Petals, Is.InRange(40, 800), "Petals around the grove.");
                // The squares that were already standing around the hero kept no record of theirs.
                Assert.That(petals.Ways.Count, Is.InRange(40, petals.Petals), "Ways found around the grove.");
                foreach (var (from, to) in petals.Ways)
                {
                    var ground = Mathf.Max(_world.Origin.y, _world.GroundY(to));
                    Assert.That(to.y, Is.GreaterThan(ground - 0.3f), $"A petal ends under the ground at {to}");
                    Assert.That(from.y - to.y, Is.GreaterThan(0.8f), $"A petal hardly falls from {from}");
                    Assert.That(new Vector2(to.x - from.x, to.z - from.z).magnitude, Is.LessThan(20f), $"A petal is blown too far from {from}");
                    // In the open it reaches the ground: only a roof, a rock or a trunk holds it above.
                    if (to.y > ground + 0.4f) Assert.That(Physics.CheckSphere(to, 0.4f), $"A petal stops in the air at {to}");
                }
            }
            finally
            {
                petals.Ways = null;
                petals.enabled = true;
            }
        }

        /// <summary>In the wood a leaf comes down now and then, and never a rain of them.</summary>
        [UnityTest]
        public IEnumerator TheWoodLosesALeafNowAndThen()
        {
            var petals = _world.Petals;
            var wood = _world.WorldAt(180f, 540f, 1.7f);
            petals.enabled = false;
            petals.Ways = new List<(Vector3 From, Vector3 To)>();
            try
            {
                var frames = 0;
                for (; frames < 1500 && petals.Around(wood); frames++) yield return null;
                var near = petals.Ways.FindAll(w => (w.From - wood).magnitude < 25f).Count;
                TestContext.WriteLine($"{petals.Petals} petals and leaves in {petals.Squares} squares of the wood, {near} within 25 m, {petals.Ways.Count} ways, {frames} frames");
                Assert.That(near, Is.InRange(12, 260), "Leaves around the wood.");
            }
            finally
            {
                petals.Ways = null;
                petals.enabled = true;
            }
        }

        /// <summary>The cave opens only at its mouth and at the well of light in the roof.</summary>
        [Test]
        public void TheHillIsOpenOnlyAtTheCaveMouthAndWell()
        {
            var field = _world.Field;
            Assert.That(field.IsHole(LapaSite.MouthU, LapaSite.MouthV), "The mouth is closed.");
            Assert.That(field.IsHole(LapaSite.WellU, LapaSite.WellV), "The well is closed.");
            var open = 0;
            for (var j = 0; j < field.CountV - 1; j++)
            for (var i = 0; i < field.CountU - 1; i++)
            {
                float u = (i + 0.5f) * field.Cell, v = (j + 0.5f) * field.Cell;
                if (!field.IsHole(u, v)) continue;
                open++;
                var nearest = Mathf.Min(P2.Distance(new P2(u, v), new P2(LapaSite.MouthU, LapaSite.MouthV + 4f)), P2.Distance(new P2(u, v), new P2(LapaSite.WellU, LapaSite.WellV)));
                Assert.That(nearest, Is.LessThan(14f), $"There is a hole in the ground at {u}, {v}");
            }
            Assert.That(open, Is.InRange(8, 60));
        }

        /// <summary>Every house keeps its door, beds and hearth; the ruins and the cave keep what they guard.</summary>
        [Test]
        public void HousesRuinsAndCaveAreFurnished()
        {
            var chests = 0;
            foreach (var site in BuildingSites.Of(_world.Data.id))
            {
                var house = GameObject.Find(site.Name);
                Assert.That(house, Is.Not.Null, site.Name + " was not built.");
                var floor = _world.WorldAt(site.U, site.V, 1.2f);
                Assert.That(Physics.Raycast(floor, Vector3.down, 2f), site.Name + " has no floor.");
                Assert.That(Physics.Raycast(floor, Vector3.up, 20f), site.Name + " has no roof.");
                chests += house.GetComponentsInChildren<TrialChest>(true).Length;
                if (site.Kind != BuildingKind.Barn) Assert.That(house.GetComponentsInChildren<Zeldexile.World.RestSpot>(true).Length, Is.GreaterThan(0), site.Name + " has no bed.");
            }
            Assert.That(chests, Is.GreaterThanOrEqualTo(3), "The houses keep too few chests.");
            var ruins = GameObject.Find(RuinSites.Name);
            Assert.That(ruins, Is.Not.Null);
            Assert.That(ruins.GetComponentsInChildren<TrialChest>(true).Length, Is.EqualTo(2));
            Assert.That(GameObject.Find(LapaSite.Name), Is.Not.Null);
            // Every kind of flask that the hero does not start with waits in some chest.
            var flasks = Object.FindObjectsByType<TrialChest>(FindObjectsInactive.Include).Where(c => c.Item?.Flask != null).Select(c => c.Item.Flask.Definition);
            Assert.That(flasks, Is.EquivalentTo(FlaskCatalog.All.Where(f => f != FlaskCatalog.Life && f != FlaskCatalog.Mana)));
        }

        [UnityTest]
        public IEnumerator MapShowsEveryRegionAndPutsWorldPointsWhereTheyArePainted()
        {
            var map = new UI.WorldMap(_world.Atlas);
            for (var i = 0; i < 600 && !map.Ready; i++) yield return null;
            Assert.That(map.SheetCount, Is.EqualTo(_world.Atlas.Regions.Count), "A region has no painted map: run Tools/Mapa/pintar_mapa.py <id>.");
            Assert.That(map.PlaceCount, Is.GreaterThan(12));
            var spot = new Vector2(_world.SpawnPoint.x, _world.SpawnPoint.z);
            map.Open(_world.SpawnPoint);
            var south = map.ToScreen(spot);
            var north = map.ToScreen(spot + Vector2.up * 100f);
            Assert.That(north.x, Is.EqualTo(south.x).Within(0.01f));
            Assert.That(south.y - north.y, Is.EqualTo(100f * map.Scale).Within(0.1f), "North is up, at the scale of the ground.");

            // The place under the cursor stays under it while zooming.
            var anchor = new Vector2(10f, -8f);
            var before = map.Center + anchor / map.Scale;
            map.Zoom(5f, anchor);
            for (var i = 0; i < 200; i++) map.Tick(_world.SpawnPoint, 0.02f);
            Assert.That(Vector2.Distance(before, map.Center + anchor / map.Scale), Is.LessThan(0.5f));
        }

        [UnityTest]
        public IEnumerator ValleyReloadReleasesGeneratedArtAndKeepsSharedWater()
        {
            var far = GameObject.Find("Cenário distante");
            var ranges = far.GetComponent<MeshRenderer>().sharedMaterial;
            var shade = ranges.GetTexture("_Groves");
            Assert.That(shade != null && shade.width == 1024, Is.True, "Missing shadow atlas for distant trees.");
            var sharedWater = _world.Water.LakeSurface.GetComponent<MeshRenderer>().sharedMaterial;
            var privateArt = new List<Object>
            {
                ranges, shade, far.GetComponent<MeshFilter>().sharedMesh,
                _world.Water.LakeSurface.GetComponent<MeshFilter>().sharedMesh,
                // Static batching can replace the renderer's mesh. Only the
                // original sector mesh on the collider belongs to the region.
                _world.Root.Find("Terreno").GetComponentInChildren<MeshCollider>().sharedMesh,
                _world.Root.Find("Trilhas").GetComponentInChildren<MeshFilter>().sharedMesh,
                GameObject.Find("Astrolábio do Vigia").GetComponent<MeshCollider>().sharedMesh,
                GameObject.Find("Nenúfares").GetComponent<MeshFilter>().sharedMesh
            };
            var labels = privateArt.ConvertAll(asset => asset.name);
            UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
            yield return null;
            yield return null;
            var next = RegionWorld.Current;
            Assert.That(next != null && next != _world, Is.True);
            for (int i = 0; i < privateArt.Count; i++)
                Assert.That(privateArt[i] == null, Is.True, labels[i] + " survived unloading the region.");
            Assert.That(sharedWater != null, Is.True);
            Assert.That(next.Water.LakeSurface.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(sharedWater));
            Assert.That(GameObject.Find("Cenário distante").GetComponent<MeshRenderer>()
                .sharedMaterial.GetTexture("_Groves") != null, Is.True);
        }

        [Test]
        public void TravellerReachesPotAndCanCrossShelter()
        {
            var pot = Zeldexile.World.CookingPot.AtEntrance;
            Assert.That(pot, Is.Not.Null);
            var fire = pot.transform.position;
            var walker = new GameObject("Camp visitor") { layer = 2 };
            var cc = walker.AddComponent<CharacterController>();
            cc.radius = 0.35f;
            cc.stepOffset = 0.4f;
            var heading = new Vector3(1f, 0f, 1f).normalized;
            void Place(Vector3 position, float height)
            {
                cc.enabled = false;
                cc.height = height;
                cc.center = 0.5f * height * Vector3.up;
                var p = position - _world.Origin;
                walker.transform.position = _world.WorldAt(p.x, p.z, 0.15f);
                cc.enabled = true;
                Physics.SyncTransforms();
                cc.Move(Vector3.down * 0.32f);
            }
            try
            {
                foreach (var height in new[] { 1.8f, 1.35f })
                {
                    var from = fire - heading * 3.5f;
                    Place(from, height);
                    for (int i = 0; i < 160; i++)
                        cc.Move(heading * 0.028f + Vector3.down * 0.035f);
                    var distance = Vector3.Dot(fire - walker.transform.position, heading);
                    Assert.That(distance, Is.InRange(0.89f, 1.15f), "Crossed the hearth or failed to reach it.");
                    Assert.That(Zeldexile.World.Interactable.Nearest(walker.transform.position), Is.SameAs(pot));
                    var middle = fire + new Vector3(2.65f, 0f, 3.84f);
                    Place(middle + heading * 2.2f, height);
                    for (int i = 0; i < 164; i++)
                        cc.Move(-heading * 0.027f + Vector3.down * 0.035f);
                    var end = Vector3.Dot(middle - walker.transform.position, heading);
                    Debug.Log($"Camp visitor {height:F2} m, fire stopped approach at {distance:F3} m. Crossed {2.2f + end:F3} m through tent.");
                    Assert.That(end, Is.GreaterThan(1.93f), "Doorway obstructed.");
                    Assert.That(cc.isGrounded, Is.True);
                }
            }
            finally
            {
                walker.SetActive(false);
                Object.Destroy(walker);
            }
        }

        [Test]
        public void UnderstoryUsesInstancedMeshesWithCheaperDistantFronds()
        {
            foreach (var model in new[] { "raiz", "folhas_cobre", "cogumelos_mel", "samambaia_0", "samambaia_1" })
            {
                var kind = _world.Kind(model);
                Assert.That(kind.Near, Is.Not.Null, model);
                Assert.That(kind.Near.bounds.size.sqrMagnitude, Is.GreaterThan(0.001f), model);
                Assert.That(kind.Near.vertexCount, Is.EqualTo(kind.Near.normals.Length), model);
                if (!model.StartsWith("samambaia")) continue;
                Assert.That(kind.Far, Is.Not.Null, model);
                Assert.That(kind.Far.GetIndexCount(0), Is.LessThan(kind.Near.GetIndexCount(0) / 4), model);
                Assert.That(kind.LodDistance, Is.LessThan(kind.DrawDistance), model);
            }
        }

        /// <summary>Every tree steps down in triangles with distance, keeps its size and never loses a vertex stream.</summary>
        [UnityTest]
        public IEnumerator WadingThroughABushRustlesAndStandingStillIsSilent()
        {
            var rustle = _world.Player.GetComponent<FoliageRustle>();
            Assert.That(rustle, Is.Not.Null);
            Assert.That(_world.Nature.FindThicket(_world.Player.transform.position, 0.9f, out var bush), Is.True);
            var body = _world.Player.GetComponent<CharacterController>();
            var home = _world.Player.transform.position;
            body.enabled = false;
            _world.Motor.enabled = false;
            try
            {
                _world.Player.transform.position = bush.Foot + Vector3.right * (bush.Radius + 1f);
                yield return null;
                yield return null;
                Assert.That(rustle.Inside, Is.False);
                var before = rustle.Sounds;
                for (var t = 0f; t < 1.5f; t += Time.deltaTime)
                {
                    _world.Player.transform.position = Vector3.MoveTowards(_world.Player.transform.position, bush.Foot, 3f * Time.deltaTime);
                    yield return null;
                }
                Assert.That(rustle.Inside, Is.True);
                Assert.That(rustle.Sounds, Is.GreaterThan(before));
                before = rustle.Sounds;
                for (var i = 0; i < 20; i++) yield return null;
                Assert.That(rustle.Sounds, Is.EqualTo(before), "Leaves must be quiet while the hero stands still.");

                // Out the other side: the bush was carried along, swings back past its rest and settles.
                float carried = 0f, back = 0f;
                for (var t = 0f; t < 6f; t += Time.deltaTime)
                {
                    _world.Player.transform.position += Vector3.left * (Mathf.Min(3f * Time.deltaTime, 0.2f) * (t < 1.2f ? 1f : 0f));
                    yield return null;
                    carried = Mathf.Max(carried, -rustle.Lean.x);
                    back = Mathf.Max(back, rustle.Lean.x);
                }
                TestContext.WriteLine($"bush carried {carried:F2} m, swung back {back:F2} m");
                Assert.That(carried, Is.InRange(0.15f, 0.8f));
                Assert.That(back, Is.InRange(0.03f, 0.6f));
                Assert.That(rustle.Lean.magnitude, Is.LessThan(0.03f));
            }
            finally
            {
                _world.Player.transform.position = home;
                body.enabled = true;
                _world.Motor.enabled = true;
            }
        }

        [Test]
        public void TreesStepDownWithDistanceAndKeepTheirSize()
        {
            var models = TreeSpecies.Models().ToList();
            Assert.That(models.Count, Is.GreaterThan(45));
            foreach (var model in models)
            {
                var kind = _world.Kind(model);
                var species = TreeSpecies.OfModel(model);
                Assert.That(species, Is.Not.Null, model);
                var reach = _world.ReachOf(model);
                foreach (var level in new[] { kind.Close, kind.Near, kind.Mid, kind.Far, kind.Horizon })
                {
                    Assert.That(reach * 2f, Is.GreaterThanOrEqualTo(level.bounds.max.y), model + " is taller than the box it is culled by");
                    var b = level.bounds;
                    Assert.That(Mathf.Max(Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)), Mathf.Max(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z))),
                        Is.LessThanOrEqualTo(reach), model + " is wider than the box it is culled by");
                }
                Assert.That(reach, Is.InRange(1.5f, 16f), model + " reach");
                Assert.That(reach, Is.LessThan(Mathf.Max(kind.Near.bounds.max.y * 0.5f, kind.Near.bounds.extents.magnitude) * 1.3f), model + " is culled by a box much larger than itself");
                Assert.That(kind.Paint != null, Is.EqualTo(species.Leaves != null), model + " leaves");
                var levels = new[] { kind.Close, kind.Near, kind.Mid, kind.Far, kind.Horizon };
                for (var i = 0; i < levels.Length; i++)
                {
                    Assert.That(levels[i], Is.Not.Null, model + " " + i);
                    Assert.That(levels[i].normals.Length, Is.EqualTo(levels[i].vertexCount), model + " " + i);
                    foreach (var p in levels[i].vertices) Assert.That(float.IsNaN(p.x + p.y + p.z), Is.False, model + " " + i);
                    var ratio = levels[i].bounds.size.y / kind.Near.bounds.size.y;
                    Assert.That(ratio, Is.InRange(0.8f, 1.2f), model + " height " + i);
                    if (i > 0) Assert.That(levels[i].GetIndexCount(0), Is.LessThan(levels[i - 1].GetIndexCount(0) * 0.85f), model + " " + i);
                }
                Assert.That(kind.Far.GetIndexCount(0) / 3, Is.LessThan(500), model);
                Assert.That(kind.Horizon.GetIndexCount(0) / 3, Is.LessThan(60), model);
                Assert.That(kind.CloseDistance, Is.LessThan(kind.MidDistance), model);
                Assert.That(kind.MidDistance, Is.LessThan(kind.LodDistance), model);
                Assert.That(kind.LodDistance, Is.LessThan(kind.HorizonDistance), model);
                Assert.That(kind.Painted && kind.Near.uv3.Length == kind.Near.vertexCount, Is.True, model);
            }
        }

        /// <summary>The ancient tree towers over the valley, is solid like its trunk, and leaves the end of its path free.</summary>
        [Test]
        public void TheAncientTreeTowersOverTheValley()
        {
            var poi = System.Array.Find(_world.Data.pois, p => p.kind == "arvore_ancia");
            var foot = _world.WorldAt(poi.u, poi.v);
            var crown = System.Array.Find(Resources.FindObjectsOfTypeAll<Mesh>(), m => m.name == "Árvore Anciã, copa 0").bounds;
            Assert.That(crown.max.y, Is.InRange(56f, 72f));
            Assert.That(Mathf.Max(crown.size.x, crown.size.z), Is.InRange(68f, 88f));
            Assert.That(crown.min.y, Is.GreaterThan(20f), "the crown hangs over the heads of those who arrive");

            Assert.That(Physics.Raycast(foot + new Vector3(30f, 12f, 0f), Vector3.left, out var hit, 40f), Is.True);
            Assert.That(hit.collider.name, Is.EqualTo("arvore_ancia"));
            Assert.That(30f - hit.distance, Is.InRange(2.5f, 7f));

            var path = System.Array.Find(_world.Data.paths, p => p.id == "acesso_arvore_ancia");
            var end = path.points[path.points.Length - 1];
            Assert.That(Physics.CheckSphere(_world.WorldAt(end.u, end.v, 1.2f), 0.5f), Is.False, "the path ends inside the tree");
        }

        /// <summary>The roots push up a soft bank of earth: low enough to walk over, gone before the path, never a step.</summary>
        [Test]
        public void TheRootsOfTheAncientTreePushUpSoftEarth()
        {
            var poi = System.Array.Find(_world.Data.pois, p => p.kind == "arvore_ancia");
            var bank = System.Array.Find(Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None), c => c.name == "arvore_ancia_solo");
            Assert.That(bank, Is.Not.Null);
            int found = 0, steep = 0;
            float tallest = 0f;
            for (var x = -22f; x <= 22f; x += 0.5f)
            for (var z = -22f; z <= 22f; z += 0.5f)
            {
                var ground = _world.WorldAt(poi.u + x, poi.v + z);
                if (!bank.Raycast(new Ray(ground + Vector3.up * 3f, Vector3.down), out var hit, 3f)) continue;
                found++;
                tallest = Mathf.Max(tallest, hit.point.y - ground.y);
                if (hit.normal.y < 0.7f) steep++;
            }
            Assert.That(found, Is.GreaterThan(300));
            Assert.That(tallest, Is.InRange(0.15f, 0.75f));
            Assert.That(steep, Is.LessThan(found / 20), "the bank is a wall");

            var path = System.Array.Find(_world.Data.paths, p => p.id == "acesso_arvore_ancia");
            var end = path.points[path.points.Length - 1];
            var last = _world.WorldAt(end.u, end.v);
            var over = bank.Raycast(new Ray(last + Vector3.up * 3f, Vector3.down), out var top, 3f) ? top.point.y - last.y : 0f;
            Assert.That(over, Is.LessThan(0.12f), "earth lies across the end of the path");
        }

        /// <summary>Joining the distant cells draws the same props, seen from the entrance, in far fewer calls.</summary>
        [Test]
        public void DistantCellsShareDrawCallsWithoutLosingProps()
        {
            var host = new GameObject("Câmera de contagem");
            var joined = InstancedNature.JoinFar;
            try
            {
                var camera = host.AddComponent<Camera>();
                camera.enabled = false;
                camera.farClipPlane = 3000f;
                var shot = _world.Data.shots[0];
                camera.fieldOfView = shot.fov;
                host.transform.SetPositionAndRotation(_world.WorldAt(shot.u, shot.v, shot.above), Quaternion.Euler(shot.pitch, shot.yaw, 0f));

                InstancedNature.JoinFar = false;
                _world.Nature.Draw(camera, true);
                var loose = (_world.Nature.DrawnInstances, _world.Nature.DrawnBatches);
                InstancedNature.JoinFar = true;
                _world.Nature.Draw(camera, true);
                TestContext.WriteLine($"soltos {loose}, juntos ({_world.Nature.DrawnInstances}, {_world.Nature.DrawnBatches})");
                Assert.That(_world.Nature.DrawnInstances, Is.EqualTo(loose.DrawnInstances));
                Assert.That(_world.Nature.DrawnBatches, Is.LessThan(loose.DrawnBatches * 2 / 3));
            }
            finally
            {
                InstancedNature.JoinFar = joined;
                Object.DestroyImmediate(host);
            }
        }

        /// <summary>Writes the expansion connections (with their built heights) and the land cover shares.</summary>
        [Test]
        public void WritesConnectionsAndCover()
        {
            var dir = Path.Combine(Application.dataPath, "..", "Logs", "vale");
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder("id;nome;borda;u;v;altura_sobre_lago_m;y_mundo;direcao_graus;largura_m;terreno;vegetacao;material;agua;restricoes\n");
            foreach (var c in _world.Data.connections)
            {
                var u = Mathf.Clamp(c.u, 0f, _world.Data.sizeU);
                var v = Mathf.Clamp(c.v, 0f, _world.Data.sizeV);
                var h = _world.Field.Height(u, v);
                var s = _world.Field.Nearest(u, v);
                // A river connection is described by its water surface, not its bed.
                if (s.Water == WaterKind.Stream) h = s.WaterSurface;
                csv.AppendLine(string.Join(";", c.id, c.name, c.edge, u.ToString("0"), v.ToString("0"), h.ToString("0.0"), (h + _world.Data.lakeLevel).ToString("0.0"),
                    c.direction.ToString("0"), c.width.ToString("0.0"), c.terrain, c.vegetation, c.material, c.water, c.restrictions));
                Assert.That(Mathf.Min(Mathf.Min(u, _world.Data.sizeU - u), Mathf.Min(v, _world.Data.sizeV - v)), Is.LessThan(0.5f), c.id + " is not on an edge");
            }

            File.WriteAllText(Path.Combine(dir, "conexoes.csv"), csv.ToString());
            var cover = CoverStats.Measure(_world.Field);
            File.WriteAllText(Path.Combine(dir, "cobertura.csv"),
                $"cobertura;participacao\ncampos e prados;{cover[0]:P1}\nbosques;{cover[1]:P1}\npomares;{cover[2]:P1}\nagua;{cover[3]:P1}\nrochas e encostas;{cover[4]:P1}\n");
            TestContext.WriteLine(csv.ToString());
        }

        [Test]
        public void ValleyIsNeverFreezingOrScorching()
        {
            var climate = _world.Player.GetComponent<Zeldexile.Player.PlayerClimate>();
            foreach (var (u, v) in new[] { (_world.Data.spawn.u, _world.Data.spawn.v), (512f, 890f), (560f, 918f), (760f, 280f) })
            foreach (var hour in new[] { 4f, 9f, 14f, 23f })
            {
                var y = _world.WorldAt(u, v).y;
                var c = Domain.Temperature.At(hour, (y - climate.AltitudeReference) * climate.LapseScale, Domain.WeatherKind.Clear, 0f);
                Assert.That(c, Is.InRange(Domain.Temperature.ColdThreshold, Domain.Temperature.HotThreshold), $"({u},{v}) at {hour}h: {c:0.0} °C");
            }
        }

        [Test]
        public void TerrainSpansTheWholeEnvelope()
        {
            var sectors = _world.Root.Find("Terreno");
            Assert.That(sectors.childCount, Is.EqualTo(25));
            var bounds = new Bounds();
            var first = true;
            foreach (Transform s in sectors)
            {
                var b = s.GetComponent<MeshRenderer>().bounds;
                if (first) bounds = b;
                else bounds.Encapsulate(b);
                first = false;
            }

            Assert.That(bounds.size.x, Is.EqualTo(1000f).Within(0.01f), "East-west extent (m)");
            Assert.That(bounds.size.z, Is.EqualTo(1000f).Within(0.01f), "South-north extent (m)");
            TestContext.WriteLine($"Envelope medido: {bounds.size.x:0.00} m x {bounds.size.z:0.00} m = {bounds.size.x * bounds.size.z / 1e6f:0.000} km²; " +
                                  $"altura {bounds.min.y - _world.Data.lakeLevel:0.0} a {bounds.max.y - _world.Data.lakeLevel:0.0} m sobre o lago");
        }

        [Test]
        public void SectorEdgesMatchExactly()
        {
            var meshes = new Dictionary<string, Mesh>();
            // The collider's mesh: the render one may be merged into a static batch, the ground walked on never is.
            foreach (Transform s in _world.Root.Find("Terreno")) meshes[s.name.Replace("Setor ", "")] = s.GetComponent<MeshCollider>().sharedMesh;
            var mismatches = 0;
            foreach (var pair in meshes)
            {
                SectorCoord.TryParse(pair.Key, out var c);
                var east = new SectorCoord(c.X + 1, c.Z).Id;
                if (meshes.TryGetValue(east, out var other)) mismatches += Compare(pair.Value, other, (c.X + 1) * 200f, true);
                var north = new SectorCoord(c.X, c.Z + 1).Id;
                if (meshes.TryGetValue(north, out other)) mismatches += Compare(pair.Value, other, (c.Z + 1) * 200f, false);
            }

            Assert.That(mismatches, Is.EqualTo(0));
        }

        private static int Compare(Mesh a, Mesh b, float line, bool alongX)
        {
            var ha = EdgeHeights(a, line, alongX);
            var hb = EdgeHeights(b, line, alongX);
            var bad = 0;
            foreach (var pair in ha)
                if (hb.TryGetValue(pair.Key, out var y) && Mathf.Abs(y - pair.Value) > 1e-4f) bad++;
            Assert.That(ha.Count, Is.GreaterThan(50));
            return bad;
        }

        private static Dictionary<int, float> EdgeHeights(Mesh m, float line, bool alongX)
        {
            var result = new Dictionary<int, float>();
            foreach (var v in m.vertices)
            {
                var coord = alongX ? v.x : v.z;
                if (Mathf.Abs(coord - line) > 1e-3f) continue;
                result[Mathf.RoundToInt((alongX ? v.z : v.x) * 10f)] = v.y;
            }

            return result;
        }

        [Test]
        public void GroundHasNoHoles()
        {
            var misses = new List<string>();
            var o = _world.Origin;
            for (var v = 2.5f; v < 1000f; v += 10f)
            for (var u = 2.5f; u < 1000f; u += 10f)
            {
                var hits = Physics.RaycastAll(new Vector3(o.x + u, o.y + 400f, o.z + v), Vector3.down, 800f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var ground = false;
                foreach (var h in hits) ground |= h.collider.name.StartsWith("Setor ");
                // Over the mouth and the well of the cave, its floor is the ground.
                ground |= hits.Length > 0 && _world.Field.IsHole(u, v);
                if (!ground) misses.Add($"({u:0},{v:0})");
            }

            Assert.That(misses, Is.Empty, string.Join(" ", misses));
        }

        /// <summary>The terrain, or the earth of a road over it.</summary>
        private static bool IsGround(Collider c) => c.name.StartsWith("Setor ") || c.name == "Terra da estrada";

        [Test]
        public void EntranceIsSafe()
        {
            var spawn = _world.SpawnPoint;
            Assert.That(Physics.Raycast(spawn + Vector3.up, Vector3.down, out var hit, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(IsGround(hit.collider), Is.True, hit.collider.name);
            var blockers = Physics.OverlapCapsule(spawn + Vector3.up * 0.5f, spawn + Vector3.up * 1.6f, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var c in blockers)
                Assert.That(IsGround(c) || c.GetComponentInParent<CharacterController>() != null, Is.True, "Spawn blocked by " + c.name);
        }

        [Test]
        public void BridgesHaveAContinuousDeck()
        {
            foreach (var b in _world.Bridges)
            {
                for (var t = 0f; t <= 1f; t += 0.02f)
                {
                    var p = Vector3.Lerp(b.A, b.B, t) + Vector3.up * 3f;
                    Assert.That(Physics.Raycast(p, Vector3.down, out var hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, $"{b.Name}: no floor at {t:0.00}");
                    Assert.That(hit.point.y, Is.EqualTo(b.DeckY).Within(0.6f), $"{b.Name}: floor height at {t:0.00} is {hit.point.y - b.DeckY:0.00} m off");
                }
            }
        }

        /// <summary>
        /// Walks every path with a CharacterController the size of the player (slope 50 degrees, step 0.4 m) at
        /// walking speed, steering along the centerline. Fails where it gets stuck or drops more than a step.
        /// </summary>
        [Test]
        public void EveryPathCanBeWalked()
        {
            var playerGo = _world.Player.gameObject;
            playerGo.SetActive(false);
            var report = new StringBuilder();
            var failures = new List<string>();
            try
            {
                for (var i = 0; i < _world.Terrain.PathCount; i++)
                {
                    var data = _world.Terrain.PathDataOf(i);
                    var line = _world.Terrain.PathLineOf(i);
                    var result = Walk(line, out var walked, out var climb, out var problem);
                    if (!result) failures.Add($"{data.id}: {problem}");
                    report.AppendLine($"{data.id};{data.name};{data.kind};{line.Length:0};{walked:0};{climb:0};{walked / 4f / 60f:0.0};{walked / 7f / 60f:0.0};{(result ? "ok" : problem)}");
                }
            }
            finally
            {
                playerGo.SetActive(true);
            }

            var dir = Path.Combine(Application.dataPath, "..", "Logs", "vale");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "percursos.csv"), "trilha;nome;tipo;comprimento_plano_m;percorrido_3d_m;subida_total_m;min_andando;min_correndo;resultado\n" + report);
            TestContext.WriteLine(report.ToString());
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        private bool Walk(Polyline line, out float walked, out float climb, out string problem)
        {
            var o = _world.Origin;
            var go = new GameObject("Caminhante de teste") { layer = 2 };
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.4f;
            var start = line.At(0f, out _);
            go.transform.position = o + new Vector3(start.u, _world.Field.Height(start.u, start.v) + 0.3f, start.v);
            Physics.SyncTransforms();
            walked = 0f;
            climb = 0f;
            problem = null;
            const float dt = 1f / 30f;
            const float speed = 4f;
            var vy = 0f;
            var s = 0f;
            var stuckTime = 0f;
            var last = go.transform.position;
            try
            {
                while (s < line.Length - 1f)
                {
                    var target2 = line.At(Mathf.Min(s + 2.5f, line.Length), out _);
                    var target = o + new Vector3(target2.u, 0f, target2.v);
                    var pos = go.transform.position;
                    var to = new Vector3(target.x - pos.x, 0f, target.z - pos.z);
                    var move = to.sqrMagnitude > 1e-4f ? to.normalized * speed : Vector3.zero;
                    vy = cc.isGrounded ? -2f : vy - 22f * dt;
                    cc.Move((move + Vector3.up * vy) * dt);
                    var now = go.transform.position;
                    var step = now - last;
                    walked += step.magnitude;
                    if (step.y > 0f) climb += step.y;
                    if (step.y < -1.2f && cc.isGrounded)
                    {
                        problem = $"queda de {-step.y:0.0} m perto de ({now.x - o.x:0},{now.z - o.z:0})";
                        return false;
                    }

                    var horizontal = new Vector2(step.x, step.z).magnitude;
                    stuckTime = horizontal < speed * dt * 0.25f ? stuckTime + dt : 0f;
                    if (stuckTime > 2f)
                    {
                        problem = $"preso perto de ({now.x - o.x:0},{now.z - o.z:0})";
                        return false;
                    }

                    last = now;
                    // Progress along the line (ignoring the far end of a loop, which touches its start).
                    line.Nearest(new P2(now.x - o.x, now.z - o.z), out var along);
                    if (along > s && along < s + 15f) s = along;
                    if (walked > line.Length * 3f + 50f)
                    {
                        problem = "não avança pela trilha";
                        return false;
                    }
                }

                return true;
            }
            finally
            {
                Object.Destroy(go);
            }
        }
    }
}
