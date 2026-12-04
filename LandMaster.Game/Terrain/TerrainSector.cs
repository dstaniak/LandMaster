using System;

namespace LandMaster.Terrain;

/// <summary>Owns a 64 by 64 sector plus shared right/bottom vertex samples.</summary>
internal sealed class TerrainSector
{
    public enum SubsoilKind
    {
        Sand,
        Clay,
        Soil
    }

    public enum FloraKind
    {
        None,
        Moss,
        Grass,
        Mushroom,
        Pine,
        Birch,
        Oak
    }

    public readonly struct TerrainTile(float height, float moisture, SubsoilKind subsoilKind, FloraKind floraKind)
    {
        float Height { get; } = height;
        float Moisture { get; } = moisture;
        SubsoilKind SubsoilKind { get; } = subsoilKind;
        FloraKind FloraKind { get; } = floraKind;
    }

    public const int Size = 64;

    private const int SampleRowSize = Size + 1;

    private readonly float[,] _height = new float[SampleRowSize, SampleRowSize];
    private readonly float[,] _moisture = new float[SampleRowSize, SampleRowSize];
    private readonly SubsoilKind[,] _subsoil = new SubsoilKind[SampleRowSize, SampleRowSize];
    private readonly FloraKind[,] _flora = new FloraKind[SampleRowSize, SampleRowSize];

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
                _height[x, y] = generator.GetHeight(
                    checked(originX + x), checked(originY + y));
            }
        }
    }

    public float GetHeight(int localX, int localY)
    {
        AssertPosition(localX, localY);
        return _height[localX, localY];
    }

    public TerrainTile GetTile(int localX, int localY)
    {
        AssertPosition(localX, localY);
        return new
        (
            _height[localX, localY], 
            _moisture[localX, localY], 
            _subsoil[localX, localY], 
            _flora[localX, localY]
        );
    }

    private void AssertPosition(int localX, int localY)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(localX);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(localX, Size);
        ArgumentOutOfRangeException.ThrowIfNegative(localY);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(localY, Size);
    }
}
