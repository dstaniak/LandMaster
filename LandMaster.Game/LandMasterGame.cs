using LandMaster.Scenes;
using MonoGameLibrary;

namespace LandMaster;

public sealed class LandMasterGame : Core
{
    public LandMasterGame() : base("LandMaster", GameScene.TerrainWidth, GameScene.TerrainHeight, false)
    {
    }

    protected override void Initialize()
    {
        base.Initialize();
        ChangeScene(new GameScene());
    }
}
