using System;
using System.Linq;
using LandMaster.Terrain;
using LandMaster.Tests;

// GPU-free regression checks; a failed check returns a nonzero exit code.
var tests = new (string Name, Action Run)[]
{
    ("A seed reproduces the same height field", ReproducibleTerrain),
    ("Different seeds change the terrain", DifferentSeeds),
    ("Heights stay normalized and vary along both axes", HeightRangeAndVariation),
    ("Sectors preserve global coordinates at every edge", SectorCoordinates),
    ("Partial edge sectors preserve the requested map", PartialMap),
    ("Dimensions and local indices reject invalid values", InvalidCoordinates)
}.Concat(TerrainViewTests.Cases).Concat(CameraControlTests.Cases).ToArray();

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

    Check(difference > 1, "Changing the seed must visibly change the height field.");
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

static void SectorCoordinates()
{
    var generator = new TerrainGenerator(1234);
    var positions = new (int X, int Y)[] { (0, 0), (1, 0), (0, 1), (3, 2) };
    foreach (var position in positions)
    {
        var sector = new TerrainSector(position.X, position.Y, generator);
        for (int y = 0; y < TerrainSector.Size; y++)
        {
            for (int x = 0; x < TerrainSector.Size; x++)
            {
                int worldX = position.X * TerrainSector.Size + x;
                int worldY = position.Y * TerrainSector.Size + y;
                Equal(generator.GetHeight(worldX, worldY), sector.GetHeight(x, y), worldX, worldY);
            }
        }
    }
}

static void PartialMap()
{
    const int seed = 2468;
    int width = TerrainSector.Size + 3;
    int height = TerrainSector.Size * 2 + 5;
    var generator = new TerrainGenerator(seed);
    var map = new TerrainMap(width, height, seed);
    Check(map.Width == width && map.Height == height, "Map dimensions changed.");

    // Compare every cell across both sector axes and the partially used edges.
    for (int y = 0; y < height; y++)
    {
        for (int x = 0; x < width; x++)
        {
            Equal(generator.GetHeight(x, y), map.GetHeight(x, y), x, y);
        }
    }

    var singleVoxel = new TerrainMap(1, 1, seed);
    Equal(generator.GetHeight(0, 0), singleVoxel.GetHeight(0, 0), 0, 0);
}

static void InvalidCoordinates()
{
    Reject(() => new TerrainMap(0, 64, 0));
    Reject(() => new TerrainMap(-1, 64, 0));
    Reject(() => new TerrainMap(64, 0, 0));
    Reject(() => new TerrainMap(64, -1, 0));

    var map = new TerrainMap(65, 67, 0);
    Reject(() => map.GetHeight(-1, 0));
    Reject(() => map.GetHeight(0, -1));
    Reject(() => map.GetHeight(map.Width, 0));
    Reject(() => map.GetHeight(0, map.Height));

    var sector = new TerrainSector(0, 0, new TerrainGenerator(0));
    Reject(() => sector.GetHeight(-1, 0));
    Reject(() => sector.GetHeight(0, -1));
    Reject(() => sector.GetHeight(TerrainSector.Size, 0));
    Reject(() => sector.GetHeight(0, TerrainSector.Size));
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
