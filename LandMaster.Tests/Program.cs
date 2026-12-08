using System;
using System.Linq;
using LandMaster.Terrain;
using LandMaster.Tests;

// GPU-free by default; --gpu adds checks against the compiled simulation effect.
var tests = new (string Name, Action Run)[]
{
    ("A seed reproduces the same terrain data", ReproducibleTerrain),
    ("Different seeds change the terrain", DifferentSeeds),
    ("Heights stay normalized and vary along both axes", HeightRangeAndVariation),
    ("Each subsoil has dry ground and puddles with every moisture level", SubsoilAndMoisture),
    ("Downhill masks use strict unquantized heights across sector boundaries", DownhillMasks),
    ("Sectors preserve global coordinates at every edge", SectorCoordinates),
    ("World samples resolve across positive and negative sector edges", WorldCoordinates),
    ("Sector indices outside the shared border are rejected", InvalidCoordinates)
}.Concat(TerrainViewTests.Cases).Concat(CameraControlTests.Cases)
    .Concat(TerrainStreamingTests.Cases).ToArray();

int failures = 0;
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception exception)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {test.Name}: {exception.Message}");
    }
}

Console.WriteLine($"{tests.Length - failures}/{tests.Length} passed.");
if (args.Contains("--gpu", StringComparer.Ordinal))
{
    failures += MoistureSimulationTests.RunCases();
}

return failures == 0 ? 0 : 1;

static void ReproducibleTerrain()
{
    var first = new TerrainGenerator(20261203);
    var second = new TerrainGenerator(20261203);
    for (int y = -257; y <= 769; y += 31)
    {
        for (int x = -129; x <= 1281; x += 37)
        {
            Equal(first.GetHeight(x, y), second.GetHeight(x, y), x, y);
        }
    }
    foreach (var position in new[] { (X: 0, Y: 0), (X: -2, Y: -3), (X: 1, Y: 2) })
    {
        var firstSector = new TerrainSector(position.X, position.Y, first);
        var secondSector = new TerrainSector(position.X, position.Y, second);
        for (int y = 0; y <= TerrainSector.Size; y++)
        {
            for (int x = 0; x <= TerrainSector.Size; x++)
            {
                Check(firstSector.GetTile(x, y).Equals(secondSector.GetTile(x, y)),
                    $"The same seed changed tile data in sector {position} at ({x}, {y}).");
            }
        }
    }
}

static void DifferentSeeds()
{
    var first = new TerrainGenerator(17);
    var second = new TerrainGenerator(42);
    double difference = 0;
    for (int y = 0; y < 720; y += 29)
    {
        for (int x = 0; x < 1280; x += 31)
        {
            difference += Math.Abs(first.GetHeight(x, y) - second.GetHeight(x, y));
        }
    }

    int subsoilDifferences = 0;
    int moistureDifferences = 0;
    for (int sectorX = 0; sectorX < 3; sectorX++)
    {
        var firstSector = new TerrainSector(sectorX, 0, first);
        var secondSector = new TerrainSector(sectorX, 0, second);
        for (int y = 0; y < TerrainSector.Size; y++)
        {
            for (int x = 0; x < TerrainSector.Size; x++)
            {
                TerrainSector.TerrainTile firstTile = firstSector.GetTile(x, y);
                TerrainSector.TerrainTile secondTile = secondSector.GetTile(x, y);
                if (firstTile.SubsoilKind != secondTile.SubsoilKind)
                {
                    subsoilDifferences++;
                }

                if (firstTile.Moisture != secondTile.Moisture)
                {
                    moistureDifferences++;
                }
            }
        }
    }

    Check(difference > 1, "Changing the seed must visibly change the height field.");
    Check(subsoilDifferences > 0, "Changing the seed must change the subsoil zones.");
    Check(moistureDifferences > 0, "Changing the seed must change the puddles.");
}

static void HeightRangeAndVariation()
{
    foreach (int seed in new[] { 0, 17, 20261203 })
    {
        var generator = new TerrainGenerator(seed);
        for (int y = -256; y <= 768; y += 7)
        {
            for (int x = -256; x <= 1280; x += 11)
            {
                float height = generator.GetHeight(x, y);
                Check(float.IsFinite(height) && height >= 0 && height <= 1,
                    $"Height {height} is outside [0, 1] at ({x}, {y}), seed {seed}.");
            }
        }

        float minimumX = 1;
        float maximumX = 0;
        float minimumY = 1;
        float maximumY = 0;
        for (int coordinate = -512; coordinate <= 1024; coordinate += 3)
        {
            float alongX = generator.GetHeight(coordinate, 173);
            float alongY = generator.GetHeight(341, coordinate);
            minimumX = Math.Min(minimumX, alongX);
            maximumX = Math.Max(maximumX, alongX);
            minimumY = Math.Min(minimumY, alongY);
            maximumY = Math.Max(maximumY, alongY);
        }

        Check(maximumX - minimumX > 0.1f, $"Insufficient X variation for seed {seed}.");
        Check(maximumY - minimumY > 0.1f, $"Insufficient Y variation for seed {seed}.");
    }
}

static void SubsoilAndMoisture()
{
    foreach (int seed in new[] { 0, 17, 20261203 })
    {
        var generator = new TerrainGenerator(seed);
        foreach (int region in new[] { -3, 0 })
        {
            var counts = new int[3, (int)TerrainSector.Moisture.Size];
            var lowestWetHeight = new[] { 1f, 1f, 1f };
            var highestWetHeight = new float[3];
            for (int sectorY = region; sectorY < region + 3; sectorY++)
            {
                for (int sectorX = region; sectorX < region + 3; sectorX++)
                {
                    var sector = new TerrainSector(sectorX, sectorY, generator);
                    for (int y = 0; y < TerrainSector.Size; y++)
                    {
                        for (int x = 0; x < TerrainSector.Size; x++)
                        {
                            TerrainSector.TerrainTile tile = sector.GetTile(x, y);
                            int subsoil = (int)tile.SubsoilKind;
                            int moisture = (int)tile.Moisture;
                            Check(subsoil >= 0 && subsoil < 3, $"Unknown subsoil, seed {seed}.");
                            Check(moisture >= 0 && moisture < (int)TerrainSector.Moisture.Size,
                                $"Unknown moisture level, seed {seed}.");
                            Check(tile.FloraKind == TerrainSector.FloraKind.None,
                                "Flora must remain absent in the terrain preview.");
                            counts[subsoil, moisture]++;
                            if (tile.Moisture == TerrainSector.Moisture.Full)
                            {
                                lowestWetHeight[subsoil] = Math.Min(lowestWetHeight[subsoil], tile.Height);
                                highestWetHeight[subsoil] = Math.Max(highestWetHeight[subsoil], tile.Height);
                            }
                        }
                    }
                }
            }

            for (int subsoil = 0; subsoil < 3; subsoil++)
            {
                int total = 0;
                for (int moisture = 0; moisture < (int)TerrainSector.Moisture.Size; moisture++)
                {
                    Check(counts[subsoil, moisture] > 0,
                        $"Subsoil {subsoil} is missing moisture level {moisture}, seed {seed}.");
                    total += counts[subsoil, moisture];
                }

                Check(total >= 192 * 192 / 4 && total <= 192 * 192 / 2,
                    $"Subsoil {subsoil} should occupy roughly a third of the preview region.");
                Check(highestWetHeight[subsoil] - lowestWetHeight[subsoil] > 0.05f,
                    $"Subsoil {subsoil} needs puddle centers at different heights, seed {seed}.");
            }
        }
    }
}

static void DownhillMasks()
{
    var generator = new TerrainGenerator(42);
    var directions = new (int X, int Y)[]
    {
        (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1)
    };
    bool foundSubpixelSlope = false;
    foreach (var position in new[] { (X: -3, Y: -3), (X: 0, Y: 0), (X: 2, Y: -1) })
    {
        var sector = new TerrainSector(position.X, position.Y, generator);
        for (int y = 0; y < TerrainSector.Size; y++)
        {
            for (int x = 0; x < TerrainSector.Size; x++)
            {
                int worldX = position.X * TerrainSector.Size + x;
                int worldY = position.Y * TerrainSector.Size + y;
                float height = generator.GetHeight(worldX, worldY);
                byte expected = 0;
                for (int direction = 0; direction < directions.Length; direction++)
                {
                    var offset = directions[direction];
                    float neighbor = generator.GetHeight(worldX + offset.X, worldY + offset.Y);
                    if (neighbor < height)
                    {
                        expected |= (byte)(1 << direction);
                        foundSubpixelSlope |= MathF.Round(neighbor * 255f) == MathF.Round(height * 255f);
                    }
                }

                Check(sector.GetDownhillMask(x, y) == expected,
                    $"Downhill directions differ from float heights at ({worldX}, {worldY}).");
            }
        }
    }

    Check(foundSubpixelSlope, "The fixture must cover slopes lost by height texture quantization.");
}

static void SectorCoordinates()
{
    var generator = new TerrainGenerator(1234);
    var positions = new (int X, int Y)[] { (0, 0), (1, 0), (0, 1), (3, 2), (-1, -1), (-3, 2) };
    foreach (var position in positions)
    {
        var sector = new TerrainSector(position.X, position.Y, generator);
        for (int y = 0; y <= TerrainSector.Size; y++)
        {
            for (int x = 0; x <= TerrainSector.Size; x++)
            {
                int worldX = position.X * TerrainSector.Size + x;
                int worldY = position.Y * TerrainSector.Size + y;
                Equal(generator.GetHeight(worldX, worldY), sector.GetHeight(x, y), worldX, worldY);
                Equal(generator.GetHeight(worldX, worldY), sector.GetTile(x, y).Height, worldX, worldY);
            }
        }
    }
}

static void WorldCoordinates()
{
    const int seed = 2468;
    var generator = new TerrainGenerator(seed);
    var map = new TerrainMap(seed);
    int[] coordinates = { -193, -129, -128, -65, -64, -63, -1, 0, 1, 63, 64, 65, 191, 192, 257 };
    foreach (int y in coordinates)
    {
        foreach (int x in coordinates)
        {
            Equal(generator.GetHeight(x, y), map.GetHeight(x, y), x, y);
        }
    }
}

static void InvalidCoordinates()
{
    var sector = new TerrainSector(0, 0, new TerrainGenerator(0));
    Reject(() => sector.GetHeight(-1, 0));
    Reject(() => sector.GetHeight(0, -1));
    Reject(() => sector.GetHeight(TerrainSector.Size + 1, 0));
    Reject(() => sector.GetHeight(0, TerrainSector.Size + 1));
    Reject(() => sector.GetTile(-1, 0));
    Reject(() => sector.GetTile(0, -1));
    Reject(() => sector.GetTile(TerrainSector.Size + 1, 0));
    Reject(() => sector.GetTile(0, TerrainSector.Size + 1));
    Reject(() => sector.GetDownhillMask(-1, 0));
    Reject(() => sector.GetDownhillMask(0, -1));
    Reject(() => sector.GetDownhillMask(TerrainSector.Size, 0));
    Reject(() => sector.GetDownhillMask(0, TerrainSector.Size));
}

static void Equal(float expected, float actual, int x, int y)
{
    Check(float.IsFinite(actual) && actual == expected,
        $"Expected height {expected}, got {actual} at ({x}, {y}).");
}

static void Check(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static void Reject(Action action)
{
    try
    {
        action();
    }
    catch (ArgumentOutOfRangeException)
    {
        return;
    }

    throw new InvalidOperationException("Expected ArgumentOutOfRangeException.");
}
