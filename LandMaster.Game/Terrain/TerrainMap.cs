using System;

namespace LandMaster.Terrain;

/// <summary>A finite demo view backed by complete sectors, including its edges.</summary>
internal sealed class TerrainMap
{
    private readonly int _sectorColumns;
    private readonly TerrainSector[] _sectors;

    public int Width { get; }
    public int Height { get; }

    public TerrainMap(int width, int height, int seed)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Width = width;
        Height = height;
        _sectorColumns = (width - 1) / TerrainSector.Size + 1;
        int sectorRows = (height - 1) / TerrainSector.Size + 1;
        _sectors = new TerrainSector[checked(_sectorColumns * sectorRows)];

        var generator = new TerrainGenerator(seed);
        for (int sectorY = 0; sectorY < sectorRows; sectorY++)
        {
            for (int sectorX = 0; sectorX < _sectorColumns; sectorX++)
            {
                _sectors[sectorY * _sectorColumns + sectorX] =
                    new TerrainSector(sectorX, sectorY, generator);
            }
        }
    }

    public float GetHeight(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);

        int sectorX = x / TerrainSector.Size;
        int sectorY = y / TerrainSector.Size;
        TerrainSector sector = _sectors[sectorY * _sectorColumns + sectorX];

        return sector.GetHeight(x % TerrainSector.Size, y % TerrainSector.Size);
    }
}
