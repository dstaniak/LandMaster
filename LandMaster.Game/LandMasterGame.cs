using LandMaster.Scenes;
using MonoGameLibrary;

namespace LandMaster;

public sealed class LandMasterGame : Core
{
    public LandMasterGame() : base("LandMaster", 1280, 720, false)
    {
    }

    protected override void Initialize()
    {
        base.Initialize();
        ChangeScene(new GameScene());
    }
}
