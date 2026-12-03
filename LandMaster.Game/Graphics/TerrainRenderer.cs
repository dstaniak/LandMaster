using System;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Graphics;

/// <summary>Uploads one texel per voxel and draws its height through a shader.</summary>
internal sealed class TerrainRenderer : IDisposable
{
    private readonly Texture2D _heightTexture;
    private readonly Effect _effect;

    public TerrainMap Terrain { get; }

    public TerrainRenderer(GraphicsDevice graphicsDevice, TerrainMap terrain, Effect effect)
    {
        Terrain = terrain;
        _effect = effect;
        Color[] pixels = CreateHeightPixels(terrain);
        _heightTexture = new Texture2D(graphicsDevice, terrain.Width, terrain.Height);
        try
        {
            _heightTexture.SetData(pixels);
        }
        catch
        {
            // A failed constructor cannot hand texture ownership to the scene.
            _heightTexture.Dispose();
            throw;
        }
    }

    public void Draw(SpriteBatch spriteBatch, Rectangle outputBounds)
    {
        spriteBatch.Begin(
            blendState: BlendState.Opaque,
            samplerState: SamplerState.PointClamp,
            effect: _effect);
        spriteBatch.Draw(_heightTexture, outputBounds, Color.White);
        spriteBatch.End();
    }

    public void Dispose()
    {
        // The scene's ContentManager owns the effect; this class owns the texture.
        _heightTexture.Dispose();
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
