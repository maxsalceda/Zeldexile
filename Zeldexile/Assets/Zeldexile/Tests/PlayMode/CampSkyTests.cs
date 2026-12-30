using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>In a camp the camera follows the hero through clear air: no crown hangs where it flies.</summary>
    public sealed class CampSkyTests
    {
        /// <summary>From the lens at the hero's waist to the lens of who looks down on the fight.</summary>
        private const float Lowest = 1f, Highest = 5f;

        /// <summary>The farthest leaf of a tree from its trunk between two heights.</summary>
        private static float Leaves(Vector3[] points, float from, float to)
        {
            var wide = 0f;
            foreach (var p in points)
                if (p.y >= from && p.y <= to) wide = Mathf.Max(wide, new Vector2(p.x, p.z).magnitude);
            return wide;
        }

        [Test]
        public void NoLeafHangsWhereTheCameraFliesInACamp()
        {
            var json = File.ReadAllText(Path.Combine(Application.dataPath, "Zeldexile/Resources/World/Regions/vale_inicial.json"));
            var data = JsonUtility.FromJson<RegionData>(json);
            var terrain = new RegionTerrain(data);
            var layers = ScatterCatalog.Default();
            var models = new Dictionary<string, Vector3[]>();
            Vector3[] Model(string name) => models.TryGetValue(name, out var points) ? points : models[name] = StylizedTree.ForModel(name).vertices;

            // The numbers of the catalogue cover what the models really reach, at any size they grow.
            var wrong = new List<string>();
            foreach (var layer in layers)
            {
                if (!ScatterCatalog.IsTree(layer.Id)) continue;
                for (var v = 0; v < layer.Variants; v++)
                for (var k = 0; k <= 5; k++)
                {
                    var scale = Mathf.Lerp(layer.MinScale, layer.MaxScale, k / 5f);
                    if (layer.LeavesFrom * scale >= Highest) continue;
                    var reach = Leaves(Model($"{layer.Id}_{v}"), Lowest / scale, Highest / scale);
                    // A bare trunk is no curtain.
                    if (reach > 1.7f && layer.LowLeaves < reach) wrong.Add($"{layer.Id}_{v} at {scale:0.00}: {reach:0.00} m, told {layer.LowLeaves}");
                }
            }

            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));

            var camps = new List<(string name, float u, float v, float room)>();
            foreach (var camp in GoblinCampSites.Of(data.id)) camps.Add((camp.Id, camp.U, camp.V, CampSite.Clearing + 5.4f));
            foreach (var site in ValleySites.Of(data.id))
                if (site.Kind == ValleySiteKind.Encampment || site.Kind == ValleySiteKind.TravellersRest || site.Kind == ValleySiteKind.DroverCamp || site.Kind == ValleySiteKind.Corral)
                    camps.Add((site.Kind.ToString(), site.U, site.V, site.Clearing + 5.4f));
            Assert.That(camps.Count, Is.EqualTo(7));

            var before = 0;
            foreach (var kept in new[] { false, true })
            {
                var reserves = Scatterer.ReservesOf(data);
                if (!kept) reserves.RemoveAll(r => r.Sky);
                var all = new Scatterer(terrain, new HeightField(terrain), layers, reserves).Run();
                TestContext.WriteLine($"{all.Count} plants, camps kept clear: {kept}");
                var over = new List<string>();
                foreach (var i in all)
                {
                    var layer = layers[i.Layer];
                    if (!ScatterCatalog.IsTree(layer.Id)) continue;
                    foreach (var (name, u, v, room) in camps)
                    {
                        var away = P2.Distance(new P2(i.U, i.V), new P2(u, v));
                        if (away > room + 16f) continue;
                        var reach = Leaves(Model($"{layer.Id}_{i.Variant}"), Lowest / i.Scale, Highest / i.Scale) * i.Scale;
                        if (reach > 1.7f && away - reach < room) over.Add($"{layer.Id} over {name}, {away:0.0} m from the fire");
                    }
                }

                TestContext.WriteLine(string.Join("\n", over));
                if (kept)
                {
                    Assert.That(over, Is.Empty);
                    // A handful of trees, not a bald patch.
                    Assert.That(before - all.Count, Is.InRange(1, 30));
                }
                else Assert.That(over, Is.Not.Empty, "The test sees nothing even where the trees were in the way.");
                before = all.Count;
            }
        }
    }
}
