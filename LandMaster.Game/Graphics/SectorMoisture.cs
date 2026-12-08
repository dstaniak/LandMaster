using System;
using System.Collections.Generic;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Graphics;

/// <summary>Owns active GPU moisture and retains changed levels in RAM while a sector is inactive.</summary>
internal sealed class SectorMoisture(GraphicsDevice graphicsDevice) : IDisposable
{
    private const int Size = TerrainSector.Size;
    private readonly Dictionary<Point, RenderTarget2D> _textures = [];
    private readonly Dictionary<Point, byte[]> _savedLevels = [];
    private readonly HashSet<Point> _stepped = [];
    private readonly Color[] _pixels = new Color[Size * Size];

    public IReadOnlyDictionary<Point, RenderTarget2D> Textures => _textures;

    public void Activate(Point position, TerrainSector sector)
    {
        _savedLevels.TryGetValue(position, out byte[]? saved);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int index = y * Size + x;
                byte level = saved?[index] ?? (byte)sector.GetTile(x, y).Moisture;
                byte capacity = (byte)((int)TerrainSector.Moisture.Full - level);
                _pixels[index] = new Color(sector.GetDownhillMask(x, y), level, level, capacity);
            }
        }

        var texture = new RenderTarget2D(graphicsDevice, Size, Size, false,
            SurfaceFormat.Color, DepthFormat.None);
        try
        {
            texture.SetData(_pixels);
            _textures.Add(position, texture);
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    public void Step(MoistureSimulation simulation)
    {
        simulation.Step(_textures);
        _stepped.UnionWith(_textures.Keys);
    }

    public void Deactivate(Point position, TerrainSector sector)
    {
        RenderTarget2D texture = _textures[position];
        if (_stepped.Contains(position))
        {
            texture.GetData(_pixels);
            SaveChangedLevels(position, sector);
            _stepped.Remove(position);
        }

        _textures.Remove(position);
        texture.Dispose();
    }

    public void Dispose()
    {
        foreach (RenderTarget2D texture in _textures.Values)
        {
            texture.Dispose();
        }

        _textures.Clear();
        _stepped.Clear();
        _savedLevels.Clear();
    }

    private void SaveChangedLevels(Point position, TerrainSector sector)
    {
        // The procedural seed is sufficient for sectors that still match their
        // initial moisture. Only changed sectors need a snapshot on eviction.
        for (int index = 0; index < _pixels.Length; index++)
        {
            if (_pixels[index].G == (byte)sector.GetTile(index % Size, index / Size).Moisture)
            {
                continue;
            }

            if (!_savedLevels.TryGetValue(position, out byte[]? levels))
            {
                levels = new byte[_pixels.Length];
                _savedLevels.Add(position, levels);
            }

            for (int i = 0; i < levels.Length; i++)
            {
                levels[i] = _pixels[i].G;
            }

            return;
        }

        _savedLevels.Remove(position);
    }
}
