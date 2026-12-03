using Microsoft.Xna.Framework;
using MonoGameLibrary;
using MonoGameLibrary.Scenes;

namespace LandMaster.Scenes;

internal sealed class GameScene : Scene
{
    private static readonly Color BackgroundColor = new(48, 48, 48);

    public override void Draw(GameTime gameTime)
    {
        Core.GraphicsDevice.Clear(BackgroundColor);
    }
}
