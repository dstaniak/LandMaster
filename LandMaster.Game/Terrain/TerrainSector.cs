using System;
using Microsoft.Xna.Framework;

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
    public const int FlowDirectionCount = 8;

    private const int SampleRowSize = Size + 1;
    private static readonly Point[] FlowDirections =
    [
        new(-1, -1), new(0, -1), new(1, -1),
        new(-1, 0),              new(1, 0),
        new(-1, 1),  new(0, 1),  new(1, 1)
    ];

    private readonly float[,] _height = new float[SampleRowSize, SampleRowSize];
    private readonly Moisture[,] _moisture = new Moisture[SampleRowSize, SampleRowSize];
    private readonly SubsoilKind[,] _subsoil = new SubsoilKind[SampleRowSize, SampleRowSize];
    private readonly FloraKind[,] _flora = new FloraKind[SampleRowSize, SampleRowSize];
    private readonly byte[] _downhillMasks = new byte[Size * Size];

    public TerrainSector(int sectorX, int sectorY, TerrainGenerator generator)
    {
        ArgumentNullException.ThrowIfNull(generator);

        int originX = checked(sectorX * Size);
        int originY = checked(sectorY * Size);

        // Sampling the same global coordinates on both sides of a boundary
        // makes neighboring meshes meet even when loaded at different times.
        generator.GenerateTiles(originX, originY, StoreTile);
        BuildDownhillMasks(generator, originX, originY);
    }

    /// <summary>Bit order and transfer priority both run from NW to SE.</summary>
    public static Point GetFlowDirection(int index) => FlowDirections[index];

    public byte GetDownhillMask(int localX, int localY)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)localX, (uint)Size);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)localY, (uint)Size);
        return _downhillMasks[localY * Size + localX];
    }

    public float GetHeight(int localX, int localY)
    {
        AssertPosition(localX, localY);
        return _height[localX, localY];
    }

    /// <summary>Returns the generated tile. Live moisture is held by the simulation.</summary>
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

    private void BuildDownhillMasks(TerrainGenerator generator, int originX, int originY)
    {
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                byte mask = 0;
                for (int index = 0; index < FlowDirectionCount; index++)
                {
                    Point direction = GetFlowDirection(index);
                    int nx = x + direction.X;
                    int ny = y + direction.Y;
                    float neighborHeight = GetFlowHeight(nx, ny, generator, originX, originY);
                    if (neighborHeight < _height[x, y])
                    {
                        mask |= (byte)(1 << index);
                    }
                }

                _downhillMasks[y * Size + x] = mask;
            }
        }
    }

    private float GetFlowHeight(int x, int y, TerrainGenerator generator, int originX, int originY)
    {
        // The mesh already includes the east and south rim. Sample the other
        // two edges from world coordinates without loading a neighboring sector.
        if (x >= 0 && y >= 0)
        {
            return _height[x, y];
        }

        if ((x < 0 && originX == int.MinValue) || (y < 0 && originY == int.MinValue))
        {
            return float.PositiveInfinity;
        }

        return generator.GetHeight(originX + x, originY + y);
    }

    private void AssertPosition(int localX, int localY)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(localX);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(localX, Size);
        ArgumentOutOfRangeException.ThrowIfNegative(localY);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(localY, Size);
    }
}
