using LandMaster.Scenes;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary;

namespace LandMaster;

public sealed class LandMasterGame : Core
{
    public LandMasterGame() : base("LandMaster", GameScene.TerrainWidth, GameScene.TerrainHeight, false)
    {
        Graphics.PreferredDepthStencilFormat = DepthFormat.Depth24;
        Graphics.PreferMultiSampling = false;
    }

    protected override void Initialize()
    {
        base.Initialize();
        ChangeScene(new GameScene());
    }
}
