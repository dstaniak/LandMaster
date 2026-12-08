using System;
using System.Collections.Generic;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Graphics;

/// <summary>
/// Advances resident moisture textures by one synchronous GPU tick.
/// Owns page snapshots and a shared scratch target; the caller owns the effect and sector textures.
/// </summary>
internal sealed class MoistureSimulation : IDisposable
{
    // Eight direction passes can depend on cells up to eight steps away.
    private const int ApronSize = TerrainSector.FlowDirectionCount;
    private const int PageSectorCount = 8;

    private readonly GraphicsDevice _graphicsDevice;
    private readonly Effect _effect;
    private readonly EffectTechnique _flowTechnique;
    private readonly EffectTechnique _resetTechnique;
    private readonly EffectParameter _directionParameter;
    private readonly EffectParameter _directionBitParameter;
    private readonly EffectParameter _texelSizeParameter;
    private readonly EffectParameter _stateExtentParameter;
    private readonly SpriteBatch _spriteBatch;
    private readonly Dictionary<Point, Rectangle> _pageBounds = [];
    private readonly Dictionary<Point, RenderTarget2D> _snapshots = [];
    private readonly List<Point> _obsoletePages = [];
    private RenderTarget2D? _scratch;
    private bool _disposed;

    public MoistureSimulation(GraphicsDevice graphicsDevice, Effect effect)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(effect);

        _graphicsDevice = graphicsDevice;
        _effect = effect;
        _flowTechnique = effect.Techniques["Flow"];
        _resetTechnique = effect.Techniques["Reset"];
        _directionParameter = effect.Parameters["Direction"];
        _directionBitParameter = effect.Parameters["DirectionBit"];
        _texelSizeParameter = effect.Parameters["TexelSize"];
        _stateExtentParameter = effect.Parameters["StateExtent"];
        _spriteBatch = new SpriteBatch(graphicsDevice);
    }

    /// <summary>
    /// Updates 64x64 RGBA8 states: downhill mask, moisture, outgoing budget,
    /// receiving capacity. Call before drawing the scene, outside a sprite batch.
    /// Missing sectors are closed boundaries. CPU terrain data is not modified.
    /// </summary>
    public void Step(IReadOnlyDictionary<Point, RenderTarget2D> sectors)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(sectors);
        FindPageBounds(sectors);
        SynchronizeSnapshots();
        if (sectors.Count == 0)
        {
            return;
        }

        RenderTargetBinding[] previousTargets = _graphicsDevice.GetRenderTargets();
        Viewport previousViewport = _graphicsDevice.Viewport;
        Rectangle previousScissor = _graphicsDevice.ScissorRectangle;
        BlendState previousBlend = _graphicsDevice.BlendState;
        DepthStencilState previousDepth = _graphicsDevice.DepthStencilState;
        RasterizerState previousRasterizer = _graphicsDevice.RasterizerState;
        SamplerState previousSampler = _graphicsDevice.SamplerStates[0];
        Texture previousTexture = _graphicsDevice.Textures[0];
        try
        {
            // Capture every page, including its apron, before publishing any result.
            // Later pages must still see the same tick-start state at shared edges.
            foreach ((Point page, Rectangle bounds) in _pageBounds)
            {
                ComposePage(_snapshots[page], bounds, sectors);
            }

            foreach ((Point page, Rectangle bounds) in _pageBounds)
            {
                RenderTarget2D solved = AdvanceDirections(_snapshots[page]);
                PublishPage(solved, bounds, sectors);
            }
        }
        finally
        {
            _graphicsDevice.Textures[0] = null;
            _graphicsDevice.SetRenderTargets(previousTargets);
            _graphicsDevice.Viewport = previousViewport;
            _graphicsDevice.ScissorRectangle = previousScissor;
            _graphicsDevice.BlendState = previousBlend;
            _graphicsDevice.DepthStencilState = previousDepth;
            _graphicsDevice.RasterizerState = previousRasterizer;
            _graphicsDevice.SamplerStates[0] = previousSampler;
            _graphicsDevice.Textures[0] = previousTexture;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        foreach (RenderTarget2D snapshot in _snapshots.Values)
        {
            snapshot.Dispose();
        }

        _snapshots.Clear();
        _scratch?.Dispose();
        _spriteBatch.Dispose();
        _disposed = true;
    }

    private void FindPageBounds(IReadOnlyDictionary<Point, RenderTarget2D> sectors)
    {
        _pageBounds.Clear();
        int minimumX = int.MaxValue;
        int minimumY = int.MaxValue;
        foreach ((Point position, RenderTarget2D state) in sectors)
        {
            if (state.Width != TerrainSector.Size || state.Height != TerrainSector.Size ||
                state.Format != SurfaceFormat.Color || state.MultiSampleCount != 0 || state.LevelCount != 1)
            {
                throw new ArgumentException("Moisture states must be 64x64 RGBA8 without mipmaps or multisampling.",
                    nameof(sectors));
            }

            minimumX = Math.Min(minimumX, position.X);
            minimumY = Math.Min(minimumY, position.Y);
        }

        // Anchor at the current view minimum so a small view fits into one page,
        // even across zero. Long differences also support widely separated sectors.
        foreach (Point position in sectors.Keys)
        {
            var page = new Point(
                (int)(((long)position.X - minimumX) / PageSectorCount),
                (int)(((long)position.Y - minimumY) / PageSectorCount));
            var bounds = new Rectangle(position.X, position.Y, 1, 1);
            if (_pageBounds.TryGetValue(page, out Rectangle previous))
            {
                bounds = Rectangle.Union(previous, bounds);
            }

            _pageBounds[page] = bounds;
        }
    }

    private void SynchronizeSnapshots()
    {
        _obsoletePages.Clear();
        foreach (Point page in _snapshots.Keys)
        {
            if (!_pageBounds.ContainsKey(page))
            {
                _obsoletePages.Add(page);
            }
        }

        foreach (Point page in _obsoletePages)
        {
            _snapshots[page].Dispose();
            _snapshots.Remove(page);
        }

        int scratchWidth = _scratch?.Width ?? 0;
        int scratchHeight = _scratch?.Height ?? 0;
        foreach ((Point page, Rectangle bounds) in _pageBounds)
        {
            int width = bounds.Width * TerrainSector.Size + 2 * ApronSize;
            int height = bounds.Height * TerrainSector.Size + 2 * ApronSize;
            if (!_snapshots.TryGetValue(page, out RenderTarget2D? snapshot) ||
                snapshot.Width != width || snapshot.Height != height)
            {
                RenderTarget2D replacement = CreateTarget(width, height);
                snapshot?.Dispose();
                _snapshots[page] = replacement;
            }

            scratchWidth = Math.Max(scratchWidth, width);
            scratchHeight = Math.Max(scratchHeight, height);
        }

        // Only this shared target keeps its high-water size, capped at 528x528.
        if (_pageBounds.Count > 0 &&
            (_scratch == null || _scratch.Width != scratchWidth || _scratch.Height != scratchHeight))
        {
            RenderTarget2D replacement = CreateTarget(scratchWidth, scratchHeight);
            _scratch?.Dispose();
            _scratch = replacement;
        }
    }

    private void ComposePage(RenderTarget2D snapshot, Rectangle bounds,
        IReadOnlyDictionary<Point, RenderTarget2D> sectors)
    {
        SetTarget(snapshot);
        // Holes and unloaded neighbors have zero budget and receiving capacity.
        _graphicsDevice.Clear(Color.Transparent);
        BeginSprites();
        for (int dy = -1; dy <= bounds.Height; dy++)
        {
            for (int dx = -1; dx <= bounds.Width; dx++)
            {
                var position = new Point(bounds.X + dx, bounds.Y + dy);
                if (!sectors.TryGetValue(position, out RenderTarget2D? state))
                {
                    continue;
                }

                int width = dx >= 0 && dx < bounds.Width ? TerrainSector.Size : ApronSize;
                int height = dy >= 0 && dy < bounds.Height ? TerrainSector.Size : ApronSize;
                int sourceX = dx < 0 ? TerrainSector.Size - ApronSize : 0;
                int sourceY = dy < 0 ? TerrainSector.Size - ApronSize : 0;
                int targetX = dx < 0 ? 0 : ApronSize + dx * TerrainSector.Size;
                int targetY = dy < 0 ? 0 : ApronSize + dy * TerrainSector.Size;
                var source = new Rectangle(sourceX, sourceY, width, height);
                var target = new Rectangle(targetX, targetY, width, height);
                _spriteBatch.Draw(state, target, source, Color.White);
            }
        }
        _spriteBatch.End();
    }

    private RenderTarget2D AdvanceDirections(RenderTarget2D snapshot)
    {
        RenderTarget2D source = snapshot;
        RenderTarget2D target = _scratch!;
        var area = new Rectangle(0, 0, snapshot.Width, snapshot.Height);
        _effect.CurrentTechnique = _flowTechnique;
        for (int index = 0; index < TerrainSector.FlowDirectionCount; index++)
        {
            Point direction = TerrainSector.GetFlowDirection(index);
            _directionParameter.SetValue(new Vector2(direction.X, direction.Y));
            _directionBitParameter.SetValue((float)(1 << index));
            _texelSizeParameter.SetValue(new Vector2(1f / source.Width, 1f / source.Height));
            // The reusable scratch can be larger than this page. Its unused pixels
            // must neither be sampled as water nor alter the one-voxel step size.
            _stateExtentParameter.SetValue(new Vector2(
                area.Width / (float)source.Width, area.Height / (float)source.Height));
            SetTarget(target);
            DrawTexture(source, area, area, _effect);
            (source, target) = (target, source);
        }

        return source;
    }

    private void PublishPage(RenderTarget2D source, Rectangle bounds,
        IReadOnlyDictionary<Point, RenderTarget2D> sectors)
    {
        _effect.CurrentTechnique = _resetTechnique;
        _stateExtentParameter.SetValue(Vector2.One);
        var target = new Rectangle(0, 0, TerrainSector.Size, TerrainSector.Size);
        for (int dy = 0; dy < bounds.Height; dy++)
        {
            for (int dx = 0; dx < bounds.Width; dx++)
            {
                var position = new Point(bounds.X + dx, bounds.Y + dy);
                if (!sectors.TryGetValue(position, out RenderTarget2D? state))
                {
                    continue;
                }

                SetTarget(state);
                var interior = new Rectangle(ApronSize + dx * TerrainSector.Size,
                    ApronSize + dy * TerrainSector.Size, TerrainSector.Size, TerrainSector.Size);
                DrawTexture(source, target, interior, _effect);
            }
        }
    }

    private void DrawTexture(Texture2D source, Rectangle target, Rectangle? sourceRectangle = null,
        Effect? effect = null)
    {
        BeginSprites(effect);
        _spriteBatch.Draw(source, target, sourceRectangle, Color.White);
        _spriteBatch.End();
    }

    private void BeginSprites(Effect? effect = null)
    {
        // Alpha is data. Opaque copying and point sampling preserve all four bytes.
        // The pixel-only effect keeps SpriteBatch's DesktopGL render-target projection.
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
    }

    private void SetTarget(RenderTarget2D target)
    {
        _graphicsDevice.Textures[0] = null;
        _graphicsDevice.SetRenderTarget(target);
    }

    private RenderTarget2D CreateTarget(int width, int height)
    {
        return new RenderTarget2D(_graphicsDevice, width, height, false, SurfaceFormat.Color,
            DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
    }
}
