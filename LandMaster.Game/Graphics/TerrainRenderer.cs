using System;
using System.Collections.Generic;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Graphics;

/// <summary>Owns GPU sectors around the current view and releases those left behind.</summary>
internal sealed class TerrainRenderer : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly Effect _effect;
    private readonly IndexBuffer _indexBuffer;
    private readonly Dictionary<Point, TerrainMesh> _meshes = new();
    private readonly RasterizerState _rasterizer;
    private Rectangle _residentBounds;
    private Point _viewportSize;
    private uint _cameraRevision;
    private bool _disposed;

    public TerrainMap Terrain { get; }
    public TerrainCamera Camera { get; }

    public TerrainRenderer(GraphicsDevice graphicsDevice, TerrainMap terrain,
        Effect effect, TerrainCamera camera)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(effect);
        ArgumentNullException.ThrowIfNull(camera);

        Terrain = terrain;
        Camera = camera;
        _graphicsDevice = graphicsDevice;
        _effect = effect;
        _effect.Parameters["SectorSize"].SetValue((float)TerrainSector.Size);
        ushort[] indices = TerrainMesh.CreateIndices();
        _indexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.SixteenBits,
            indices.Length, BufferUsage.WriteOnly);
        try
        {
            _indexBuffer.SetData(indices);
        }
        catch
        {
            _indexBuffer.Dispose();
            throw;
        }

        _rasterizer = new RasterizerState
        {
            CullMode = CullMode.None,
            MultiSampleAntiAlias = false
        };
    }

    public void Draw()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Point viewportSize = _graphicsDevice.Viewport.Bounds.Size;
        if (_viewportSize != viewportSize || _cameraRevision != Camera.Revision)
        {
            UpdateSectors(Camera.GetVisibleSectorBounds(viewportSize.X, viewportSize.Y));
            _effect.Parameters["ViewProjection"].SetValue(
                Camera.GetViewProjection(viewportSize.X, viewportSize.Y));
            _viewportSize = viewportSize;
            _cameraRevision = Camera.Revision;
        }

        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _graphicsDevice.RasterizerState = _rasterizer;
        foreach (TerrainMesh mesh in _meshes.Values)
        {
            mesh.Draw(_indexBuffer, _effect);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // The scene owns the effect. Each mesh owns its texture and vertices;
        // only the common triangle indices belong directly to the renderer.
        foreach (TerrainMesh mesh in _meshes.Values)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
        _indexBuffer.Dispose();
        _rasterizer.Dispose();
        _disposed = true;
    }

    private void UpdateSectors(Rectangle bounds)
    {
        if (_residentBounds == bounds)
        {
            return;
        }

        var obsolete = new List<Point>();
        foreach (Point position in _meshes.Keys)
        {
            if (!bounds.Contains(position))
            {
                obsolete.Add(position);
            }
        }

        foreach (Point position in obsolete)
        {
            _meshes[position].Dispose();
            _meshes.Remove(position);
        }

        // Procedural sectors can be recreated from the same world seed.
        // Evict both copies so exploration cannot grow CPU or GPU memory forever.
        Terrain.RetainSectors(bounds);
        Terrain.PrepareSectors(bounds);
        for (int sectorY = bounds.Top; sectorY < bounds.Bottom; sectorY++)
        {
            for (int sectorX = bounds.Left; sectorX < bounds.Right; sectorX++)
            {
                var position = new Point(sectorX, sectorY);
                if (_meshes.ContainsKey(position))
                {
                    continue;
                }

                TerrainSector sector = Terrain.GetSector(sectorX, sectorY);
                var mesh = new TerrainMesh(_graphicsDevice, sector, sectorX, sectorY);
                _meshes.Add(position, mesh);
            }
        }

        // Publish only after all missing sectors have been uploaded successfully.
        _residentBounds = bounds;
    }
}
