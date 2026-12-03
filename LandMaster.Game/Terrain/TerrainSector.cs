using System;

namespace LandMaster.Terrain;

/// <summary>Owns one 64 by 64 sector's normalized voxel heights in row order.</summary>
internal sealed class TerrainSector
{
    public const int Size = 64;

    private readonly float[] _heights = new float[Size * Size];

    public TerrainSector(int sectorX, int sectorY, TerrainGenerator generator)
    {
        ArgumentNullException.ThrowIfNull(generator);

        int originX = checked(sectorX * Size);
        int originY = checked(sectorY * Size);

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                _heights[y * Size + x] = generator.GetHeight(
                    checked(originX + x), checked(originY + y));
            }
        }
    }

    public float GetHeight(int localX, int localY)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(localX);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(localX, Size);
        ArgumentOutOfRangeException.ThrowIfNegative(localY);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(localY, Size);

        return _heights[localY * Size + localX];
    }
}
