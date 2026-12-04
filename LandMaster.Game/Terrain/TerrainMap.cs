using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;

namespace LandMaster.Terrain;

/// <summary>Generates sectors on demand from one seed and caches the current view.</summary>
internal sealed class TerrainMap
{
    private readonly TerrainGenerator _generator;
    private readonly Dictionary<Point, TerrainSector> _sectors = [];
    private readonly List<Point> _sectorsToRemove = [];

    public int ResidentSectorCount => _sectors.Count;

    public TerrainMap(int seed)
    {
        _generator = new TerrainGenerator(seed);
    }

    public TerrainSector GetSector(int sectorX, int sectorY)
    {
        var position = new Point(sectorX, sectorY);
        if (!_sectors.TryGetValue(position, out TerrainSector? sector))
        {
            sector = new TerrainSector(sectorX, sectorY, _generator);
            _sectors.Add(position, sector);
        }

        return sector;
    }

    public float GetHeight(int x, int y)
    {
        int sectorX = GetSectorCoordinate(x);
        int sectorY = GetSectorCoordinate(y);
        TerrainSector sector = GetSector(sectorX, sectorY);

        return sector.GetHeight(x - sectorX * TerrainSector.Size, y - sectorY * TerrainSector.Size);
    }

    /// <summary>Completes missing sectors in the rectangle before returning to the renderer.</summary>
    public void PrepareSectors(Rectangle sectorBounds)
    {
        AssertSectorBounds(sectorBounds);

        var missing = new List<Point>();
        for (int y = sectorBounds.Top; y < sectorBounds.Bottom; y++)
        {
            for (int x = sectorBounds.Left; x < sectorBounds.Right; x++)
            {
                var position = new Point(x, y);
                if (!_sectors.ContainsKey(position))
                {
                    missing.Add(position);
                }
            }
        }

        if (missing.Count < 4)
        {
            foreach (Point position in missing)
            {
                GetSector(position.X, position.Y);
            }

            return;
        }

        // The generator is immutable. Workers write independent array slots;
        // only this calling thread reads or updates the sector dictionary.
        var generated = new TerrainSector[missing.Count];
        Parallel.For(0, missing.Count, index =>
        {
            Point position = missing[index];
            generated[index] = new TerrainSector(position.X, position.Y, _generator);
        });

        for (int index = 0; index < missing.Count; index++)
        {
            _sectors.Add(missing[index], generated[index]);
        }
    }

    /// <summary>Keeps only sectors inside the rectangle; right and bottom are exclusive.</summary>
    public void RetainSectors(Rectangle sectorBounds)
    {
        AssertSectorBounds(sectorBounds);

        _sectorsToRemove.Clear();
        foreach (Point position in _sectors.Keys)
        {
            if (!sectorBounds.Contains(position))
            {
                _sectorsToRemove.Add(position);
            }
        }

        foreach (Point position in _sectorsToRemove)
        {
            _sectors.Remove(position);
        }
    }

    private static int GetSectorCoordinate(int worldCoordinate)
    {
        int sector = Math.DivRem(worldCoordinate, TerrainSector.Size, out int remainder);
        // Integer division truncates toward zero; sector -1 owns voxels -64 through -1.
        return remainder < 0 ? sector - 1 : sector;
    }

    private static void AssertSectorBounds(Rectangle sectorBounds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sectorBounds.Width);
        ArgumentOutOfRangeException.ThrowIfNegative(sectorBounds.Height);
    }
}
