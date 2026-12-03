using System;

namespace LandMaster.Terrain;

/// <summary>Owns a 64 by 64 sector plus shared right/bottom vertex samples.</summary>
internal sealed class TerrainSector
{
    public const int Size = 64;

    private const int SampleRowSize = Size + 1;

    private readonly float[] _heights = new float[SampleRowSize * SampleRowSize];

    public TerrainSector(int sectorX, int sectorY, TerrainGenerator generator)
    {
        ArgumentNullException.ThrowIfNull(generator);

        int originX = checked(sectorX * Size);
        int originY = checked(sectorY * Size);

        // Sampling the same global coordinates on both sides of a boundary
        // makes neighboring meshes meet even when loaded at different times.
        for (int y = 0; y < SampleRowSize; y++)
        {
            for (int x = 0; x < SampleRowSize; x++)
            {
                _heights[y * SampleRowSize + x] = generator.GetHeight(
                    checked(originX + x), checked(originY + y));
            }
        }
    }

    public float GetHeight(int localX, int localY)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(localX);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(localX, Size);
        ArgumentOutOfRangeException.ThrowIfNegative(localY);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(localY, Size);

        return _heights[localY * SampleRowSize + localX];
    }
}
