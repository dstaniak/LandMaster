using System;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Graphics;

/// <summary>Draws a static heightfield and its voxel colors through an orthographic camera.</summary>
internal sealed class TerrainRenderer : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly Texture2D _heightTexture;
    private readonly Effect _effect;
    private readonly TerrainMesh _mesh;
    private readonly RasterizerState _rasterizer;
    private Point _viewportSize;
    private uint _cameraRevision;

    public TerrainMap Terrain { get; }
    public TerrainCamera Camera { get; }

    public TerrainRenderer(GraphicsDevice graphicsDevice, TerrainMap terrain, Effect effect)
    {
        Terrain = terrain;
        _graphicsDevice = graphicsDevice;
        _effect = effect;
        // Aim at the surface so the fixed-scale view starts on terrain for every seed.
        float focusHeight = terrain.GetHeight(terrain.Width / 2, terrain.Height / 2) * TerrainMesh.HeightScale;
        Camera = new TerrainCamera(terrain.Width, terrain.Height, TerrainMesh.HeightScale, focusHeight);
        Color[] pixels = CreateHeightPixels(terrain);
        _heightTexture = new Texture2D(graphicsDevice, terrain.Width, terrain.Height);
        try
        {
            _heightTexture.SetData(pixels);
            _mesh = new TerrainMesh(graphicsDevice, terrain);
        }
        catch
        {
            // A failed constructor cannot hand texture ownership to the scene.
            _heightTexture.Dispose();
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
        Point viewportSize = _graphicsDevice.Viewport.Bounds.Size;
        if (_viewportSize != viewportSize || _cameraRevision != Camera.Revision)
        {
            _effect.Parameters["ViewProjection"].SetValue(
                Camera.GetViewProjection(viewportSize.X, viewportSize.Y));
            _viewportSize = viewportSize;
            _cameraRevision = Camera.Revision;
        }

        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _graphicsDevice.RasterizerState = _rasterizer;
        _effect.Parameters["HeightTexture"].SetValue(_heightTexture);

        foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
            _mesh.Draw();
        }
    }

    public void Dispose()
    {
        // The scene owns the effect; the renderer owns the mesh, texture and rasterizer.
        _mesh.Dispose();
        _heightTexture.Dispose();
        _rasterizer.Dispose();
    }

    private static Color[] CreateHeightPixels(TerrainMap terrain)
    {
        var pixels = new Color[checked(terrain.Width * terrain.Height)];
        for (int y = 0; y < terrain.Height; y++)
        {
            for (int x = 0; x < terrain.Width; x++)
            {
                // Only presentation is quantized; the sector retains its float height.
                byte height = (byte)MathF.Round(terrain.GetHeight(x, y) * 255f);
                pixels[y * terrain.Width + x] = new Color(height, height, height, byte.MaxValue);
            }
        }

        return pixels;
    }
}
