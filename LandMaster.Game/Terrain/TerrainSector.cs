using System;

namespace LandMaster.Terrain;

/// <summary>Owns a 64 by 64 sector plus shared right/bottom vertex samples.</summary>
internal sealed class TerrainSector
{
    public enum SubsoilKind 
    {
        Sand,
        Clay,
        Soil,

        Size = 8
    }

    public enum FloraKind 
    {
        None,
        Moss,
        Grass,
        Mushroom,
        Pine,
        Birch,
        Oak,

        Size = 256
    }

    public enum Moisture
    {
        Dry, // 0% - desert
        Poor, // 14%
        Light, // 28%
        Medium, // 42%
        Good, // 56%
        High, // 70%
        Intense, // 84%
        Full, // 100% - fully water tile or snow covered 

        Size = 8
    }

    public readonly struct TerrainTile
    (
        float height = 0.0f, 
        Moisture moisture = Moisture.Dry, 
        SubsoilKind subsoilKind = SubsoilKind.Sand, 
        FloraKind floraKind = FloraKind.None
    )
    {
        public float Height { get; } = height;
        public Moisture Moisture { get; } = moisture;
        public SubsoilKind SubsoilKind { get; } = subsoilKind;
        public FloraKind FloraKind { get; } = floraKind;
    }

    public const int Size = 64;

    private const int SampleRowSize = Size + 1;

    private readonly float[,] _height = new float[SampleRowSize, SampleRowSize];
    private readonly Moisture[,] _moisture = new Moisture[SampleRowSize, SampleRowSize];
    private readonly SubsoilKind[,] _subsoil = new SubsoilKind[SampleRowSize, SampleRowSize];
    private readonly FloraKind[,] _flora = new FloraKind[SampleRowSize, SampleRowSize];

    public TerrainSector(int sectorX, int sectorY, TerrainGenerator generator)
    {
        ArgumentNullException.ThrowIfNull(generator);

        int originX = checked(sectorX * Size);
        int originY = checked(sectorY * Size);

        // Sampling the same global coordinates on both sides of a boundary
        // makes neighboring meshes meet even when loaded at different times.
        generator.GenerateTiles(originX, originY, StoreTile);
    }

    public float GetHeight(int localX, int localY)
    {
        AssertPosition(localX, localY);
        return _height[localX, localY];
    }

    public TerrainTile GetTile(int localX, int localY)
    {
        AssertPosition(localX, localY);
        return new TerrainTile(
            _height[localX, localY],
            _moisture[localX, localY],
            _subsoil[localX, localY],
            _flora[localX, localY]);
    }

    private void StoreTile(int x, int y, TerrainTile tile)
    {
        _height[x, y] = tile.Height;
        _moisture[x, y] = tile.Moisture;
        _subsoil[x, y] = tile.SubsoilKind;
        _flora[x, y] = tile.FloraKind;
    }

    private void AssertPosition(int localX, int localY)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(localX);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(localX, Size);
        ArgumentOutOfRangeException.ThrowIfNegative(localY);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(localY, Size);
    }
}
