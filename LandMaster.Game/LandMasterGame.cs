using LandMaster.Scenes;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary;

namespace LandMaster;

public sealed class LandMasterGame : Core
{
    private const int InitialWindowWidth = 1280;
    private const int InitialWindowHeight = 720;

    public LandMasterGame() : base("LandMaster", InitialWindowWidth, InitialWindowHeight, false)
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
