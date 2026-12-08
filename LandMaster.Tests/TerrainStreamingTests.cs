using System;
using LandMaster.Graphics;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Tests;

internal static class TerrainStreamingTests
{
    public static (string Name, Action Run)[] Cases { get; } = new (string Name, Action Run)[]
    {
        ("Sectors load lazily and survive reuse within the retained area", SectorCache),
        ("Preparing small and large regions reuses sectors and preserves global tile data", PrepareSectors),
        ("Evicted sectors regenerate identical tile data and shared borders", SectorRegeneration),
        ("Long exploration keeps the resident sector count bounded", BoundedResidency),
        ("Streamed bounds and depth cover visible terrain after every camera change", VisibleCoverage)
    };

    private static void SectorCache()
    {
        var map = new TerrainMap(17);
        Check(map.ResidentSectorCount == 0, "An unexplored map must not allocate sectors.");
        TerrainSector west = map.GetSector(-1, 0);
        TerrainSector east = map.GetSector(0, 0);
        map.GetSector(1, 0);
        map.GetSector(0, 1);
        Check(map.ResidentSectorCount == 4, "Each requested coordinate needs one cached sector.");
        Check(ReferenceEquals(west, map.GetSector(-1, 0)), "Repeated reads must reuse a sector.");

        map.RetainSectors(new Rectangle(-1, 0, 2, 1));

        Check(map.ResidentSectorCount == 2, "Right and bottom retention edges must be exclusive.");
        Check(ReferenceEquals(west, map.GetSector(-1, 0)) && ReferenceEquals(east, map.GetSector(0, 0)),
            "Trimming distant sectors must preserve the instances still in view.");
    }

    private static void SectorRegeneration()
    {
        var map = new TerrainMap(42);
        TerrainSector original = map.GetSector(-2, -3);
        map.RetainSectors(new Rectangle(10, 10, 1, 1));
        Check(map.ResidentSectorCount == 0, "The old sector should have been evicted.");
        TerrainSector restored = map.GetSector(-2, -3);
        Check(!ReferenceEquals(original, restored), "The test must exercise regeneration, not cache reuse.");

        TerrainSector east = map.GetSector(-1, -3);
        TerrainSector south = map.GetSector(-2, -2);
        for (int y = 0; y <= TerrainSector.Size; y++)
        {
            for (int x = 0; x <= TerrainSector.Size; x++)
            {
                Check(original.GetTile(x, y).Equals(restored.GetTile(x, y)),
                    $"Regeneration changed tile data at local ({x}, {y}).");
            }

            Check(restored.GetTile(TerrainSector.Size, y).Equals(east.GetTile(0, y)),
                "A regenerated east border must match the neighboring sector.");
            Check(restored.GetTile(y, TerrainSector.Size).Equals(south.GetTile(y, 0)),
                "A regenerated south border must match the neighboring sector.");
        }
    }

    private static void PrepareSectors()
    {
        const int seed = 9281;
        var generator = new TerrainGenerator(seed);
        foreach (Rectangle bounds in new[] { new Rectangle(-1, -1, 2, 1), new Rectangle(-2, -3, 3, 3) })
        {
            var map = new TerrainMap(seed);
            TerrainSector existing = map.GetSector(bounds.Left, bounds.Top);
            map.PrepareSectors(bounds);
            int expectedCount = bounds.Width * bounds.Height;
            Check(map.ResidentSectorCount == expectedCount,
                "Preparation must complete the requested region without allocating outside it.");

            for (int sectorY = bounds.Top; sectorY < bounds.Bottom; sectorY++)
            {
                for (int sectorX = bounds.Left; sectorX < bounds.Right; sectorX++)
                {
                    TerrainSector sector = map.GetSector(sectorX, sectorY);
                    var expectedSector = new TerrainSector(sectorX, sectorY, generator);
                    for (int y = 0; y <= TerrainSector.Size; y++)
                    {
                        for (int x = 0; x <= TerrainSector.Size; x++)
                        {
                            int worldX = sectorX * TerrainSector.Size + x;
                            int worldY = sectorY * TerrainSector.Size + y;
                            Check(sector.GetHeight(x, y) == generator.GetHeight(worldX, worldY),
                                $"Preparing a region changed global height at ({worldX}, {worldY}).");
                            Check(sector.GetTile(x, y).Equals(expectedSector.GetTile(x, y)),
                                $"Preparing a region changed global tile data at ({worldX}, {worldY}).");
                        }
                    }
                }
            }

            Check(map.ResidentSectorCount == expectedCount,
                "Reading a prepared region must not have to generate any missing sectors.");
            map.PrepareSectors(bounds);
            Check(map.ResidentSectorCount == expectedCount &&
                  ReferenceEquals(existing, map.GetSector(bounds.Left, bounds.Top)),
                "Repeated preparation must preserve existing sectors.");
        }
    }

    private static void BoundedResidency()
    {
        var map = new TerrainMap(1234);
        for (int step = -12; step <= 12; step++)
        {
            var bounds = new Rectangle(step * 2, -step * 3, 5, 4);
            map.RetainSectors(bounds);
            for (int y = bounds.Top; y < bounds.Bottom; y++)
            {
                for (int x = bounds.Left; x < bounds.Right; x++)
                {
                    map.GetSector(x, y);
                }
            }

            Check(map.ResidentSectorCount == bounds.Width * bounds.Height,
                "Resident terrain must depend on the current area, not the distance traveled.");
        }
    }

    private static void VisibleCoverage()
    {
        var dimensions = new[] { new Point(1280, 720), new Point(4096, 480), new Point(480, 4096) };
        foreach (float rotation in new[] { 0f, 0.8f, -1.7f, MathF.PI })
        {
            foreach (float zoom in new[] { 0.25f, 1f, 4f })
            {
                foreach (Vector2 pan in new[] { Vector2.Zero, new Vector2(22000, 17000), new Vector2(-19000, -23000) })
                {
                    var camera = new TerrainCamera(192, 192, TerrainMesh.HeightScale, 7f);
                    camera.Rotate(rotation);
                    camera.Pan(pan);
                    camera.ZoomBy(MathF.Log(zoom));
                    foreach (Point size in dimensions)
                    {
                        CheckVisiblePlanes(camera, new Viewport(0, 0, size.X, size.Y));
                    }
                }
            }
        }
    }

    private static void CheckVisiblePlanes(TerrainCamera camera, Viewport viewport)
    {
        Matrix viewProjection = camera.GetViewProjection(viewport.Width, viewport.Height);
        Rectangle bounds = camera.GetVisibleSectorBounds(viewport.Width, viewport.Height);
        foreach (float height in new[] { 0f, TerrainMesh.HeightScale })
        {
            for (int y = 0; y <= 2; y++)
            {
                for (int x = 0; x <= 2; x++)
                {
                    // Intersect actual projected rays with both height limits.
                    // This checks the footprint without repeating its formula.
                    var screen = new Vector3(x * viewport.Width * 0.5f, y * viewport.Height * 0.5f, 0);
                    Vector3 near = viewport.Unproject(screen, viewProjection, Matrix.Identity, Matrix.Identity);
                    screen.Z = 1;
                    Vector3 far = viewport.Unproject(screen, viewProjection, Matrix.Identity, Matrix.Identity);
                    float fraction = (height - near.Y) / (far.Y - near.Y);
                    Check(float.IsFinite(fraction) && fraction >= 0 && fraction <= 1,
                        $"Visible terrain is depth-clipped at height {height}, target {camera.Target}.");
                    Vector3 world = Vector3.Lerp(near, far, fraction);
                    var sector = new Point((int)MathF.Floor(world.X / TerrainSector.Size),
                        (int)MathF.Floor(world.Z / TerrainSector.Size));
                    Check(bounds.Contains(sector), $"Visible sector {sector} is outside streamed bounds {bounds}.");
                    Check(sector.X > bounds.Left && sector.X < bounds.Right - 1 &&
                          sector.Y > bounds.Top && sector.Y < bounds.Bottom - 1,
                        "A sector of preload margin must surround every visible point.");
                }
            }
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
