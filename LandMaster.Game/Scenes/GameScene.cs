using System;
using LandMaster.Graphics;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary;
using MonoGameLibrary.Scenes;

namespace LandMaster.Scenes;

internal sealed class GameScene : Scene
{
    public const int TerrainWidth = 3 * TerrainSector.Size;
    public const int TerrainHeight = 3 * TerrainSector.Size;

    private TerrainRenderer? _terrainRenderer;

    public override void LoadContent()
    {
        // Keep the voxel data in the renderer's map for the lifetime of this scene.
        var terrain = new TerrainMap(TerrainWidth, TerrainHeight, Random.Shared.Next());
        Effect effect = Content.Load<Effect>("Effects/TerrainHeight");
        _terrainRenderer = new TerrainRenderer(Core.GraphicsDevice, terrain, effect);
    }

    public override void Draw(GameTime gameTime)
    {
        Core.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer,
            new Color(48, 48, 48), 1f, 0);
        _terrainRenderer?.Draw();
    }

    public override void UnloadContent()
    {
        _terrainRenderer?.Dispose();
        _terrainRenderer = null;
        base.UnloadContent();
    }
}
