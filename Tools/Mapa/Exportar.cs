using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Zeldexile.Domain.Regions;

/// <summary>
/// "Mapa.exe region.json folder margin step": writes what the painter needs from a region. One float32 grid per
/// field (rows from north to south), the trees and rocks as the game scatters them, and the grid's size.
/// </summary>
internal static class Exportar
{
    private static readonly (string name, Func<TerrainSample, float> of)[] Fields =
    {
        ("altura", s => s.H), ("lago", s => s.LakeDistance), ("riacho", s => s.StreamDistance), ("queda", s => s.Falls),
        ("praia", s => s.Beach), ("trilha", s => s.PathDistance), ("tipo_trilha", s => (float)s.PathKind),
        ("bosque", s => Math.Max(s.Forest, s.SparseForest * 0.6f) * (1f - s.Clearing)),
        ("pomar", s => Math.Max(s.OrangeOrchard, s.PearOrchard)), ("flores", s => s.Flowers), ("rocha", s => s.Rock),
        ("penhasco", s => s.Cliff), ("variacao", s => s.Variation)
    };

    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var data = JsonSerializer.Deserialize<RegionData>(File.ReadAllText(args[0]), new JsonSerializerOptions { IncludeFields = true });
        var folder = args[1];
        var margin = float.Parse(args[2]);
        var step = float.Parse(args[3]);
        Directory.CreateDirectory(folder);

        var terrain = new RegionTerrain(data);
        var across = (int)Math.Round((data.sizeU + 2 * margin) / step);
        var down = (int)Math.Round((data.sizeV + 2 * margin) / step);
        var samples = new TerrainSample[across * down];
        Parallel.For(0, down, j =>
        {
            for (var i = 0; i < across; i++)
                samples[j * across + i] = terrain.Sample((i + 0.5f) * step - margin, data.sizeV + margin - (j + 0.5f) * step);
        });
        Parallel.ForEach(Fields, field =>
        {
            var bytes = new byte[samples.Length * 4];
            for (var k = 0; k < samples.Length; k++) BitConverter.TryWriteBytes(bytes.AsSpan(k * 4), field.of(samples[k]));
            File.WriteAllBytes(Path.Combine(folder, field.name + ".f32"), bytes);
        });

        // The corners of the game's own ground mesh, south to north, for Tools/Caverna.
        var field = new HeightField(terrain);
        var corners = new byte[field.Samples.Length * 4];
        for (var k = 0; k < field.Samples.Length; k++) BitConverter.TryWriteBytes(corners.AsSpan(k * 4), field.Samples[k].H);
        File.WriteAllBytes(Path.Combine(folder, "malha.f32"), corners);

        var layers = ScatterCatalog.Default();
        using (var plants = new StreamWriter(Path.Combine(folder, "plantas.csv")))
        {
            plants.WriteLine("camada,variante,u,v,escala");
            foreach (var p in new Scatterer(terrain, field, layers, Scatterer.ReservesOf(data)).Run())
            {
                var layer = layers[p.Layer].Id;
                if (layer == ScatterCatalog.BroadTree || layer == ScatterCatalog.Cypress || layer == ScatterCatalog.OrangeTree ||
                    layer == ScatterCatalog.PearTree || layer == ScatterCatalog.Boulder || layer == ScatterCatalog.Bush)
                    plants.WriteLine($"{layer},{p.Variant},{p.U:0.##},{p.V:0.##},{p.Scale:0.###}");
            }
        }

        File.WriteAllText(Path.Combine(folder, "grade.csv"), $"{across},{down},{margin},{step}\n");
        Console.WriteLine($"{data.id}: {across} x {down}");
    }
}
