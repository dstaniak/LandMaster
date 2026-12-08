using System;
using System.Collections.Generic;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Graphics;

/// <summary>Owns GPU sectors around the current view and releases those left behind.</summary>
internal sealed class TerrainRenderer : IDisposable
{
    private static readonly TimeSpan MoistureInterval = TimeSpan.FromSeconds(1);
    private readonly GraphicsDevice _graphicsDevice;
    private readonly Effect _effect;
    private readonly IndexBuffer _indexBuffer;
    private readonly Dictionary<Point, TerrainMesh> _meshes = new();
    private readonly RasterizerState _rasterizer;
    private readonly SectorMoisture _moisture;
    private readonly MoistureSimulation _simulation;
    private TimeSpan _elapsedMoistureTime;
    private Rectangle _residentBounds;
    private Point _viewportSize;
    private uint _cameraRevision;
    private bool _disposed;

    public TerrainMap Terrain { get; }
    public TerrainCamera Camera { get; }

    public TerrainRenderer(GraphicsDevice graphicsDevice, TerrainMap terrain,
        Effect effect, TerrainCamera camera, Effect moistureEffect)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(effect);
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(moistureEffect);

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
            _rasterizer = new RasterizerState
            {
                CullMode = CullMode.None,
                MultiSampleAntiAlias = false
            };
            _moisture = new SectorMoisture(graphicsDevice);
            _simulation = new MoistureSimulation(graphicsDevice, moistureEffect);
        }
        catch
        {
            _rasterizer?.Dispose();
            _moisture?.Dispose();
            _indexBuffer.Dispose();
            throw;
        }
    }

    public void Update(TimeSpan elapsed)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _elapsedMoistureTime += elapsed;
        if (_elapsedMoistureTime < MoistureInterval)
        {
            return;
        }

        PrepareView();
        while (_elapsedMoistureTime >= MoistureInterval)
        {
            _moisture.Step(_simulation);
            _elapsedMoistureTime -= MoistureInterval;
        }
    }

    public void Draw()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        PrepareView();
        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _graphicsDevice.RasterizerState = _rasterizer;
        foreach ((Point position, TerrainMesh mesh) in _meshes)
        {
            mesh.Draw(_indexBuffer, _effect, _moisture.Textures[position]);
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
        _simulation.Dispose();
        _moisture.Dispose();
        _indexBuffer.Dispose();
        _rasterizer.Dispose();
        _disposed = true;
    }

    private void PrepareView()
    {
        Point viewportSize = _graphicsDevice.Viewport.Bounds.Size;
        if (_viewportSize == viewportSize && _cameraRevision == Camera.Revision)
        {
            return;
        }

        UpdateSectors(Camera.GetVisibleSectorBounds(viewportSize.X, viewportSize.Y));
        _effect.Parameters["ViewProjection"].SetValue(
            Camera.GetViewProjection(viewportSize.X, viewportSize.Y));
        _viewportSize = viewportSize;
        _cameraRevision = Camera.Revision;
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
            _moisture.Deactivate(position, Terrain.GetSector(position.X, position.Y));
            _meshes[position].Dispose();
            _meshes.Remove(position);
        }

        // The procedural seed restores geometry; moisture snapshots restore the
        // changed levels when a previously simulated sector becomes active again.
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
                try
                {
                    _moisture.Activate(position, sector);
                }
                catch
                {
                    mesh.Dispose();
                    throw;
                }

                _meshes.Add(position, mesh);
            }
        }

        // Publish only after all missing sectors have been uploaded successfully.
        _residentBounds = bounds;
    }
}
