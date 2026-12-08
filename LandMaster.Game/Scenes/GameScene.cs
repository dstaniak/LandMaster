using System;
using LandMaster.Graphics;
using LandMaster.Input;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MonoGameLibrary;
using MonoGameLibrary.Scenes;

namespace LandMaster.Scenes;

internal sealed class GameScene : Scene
{
    public const int InitialTerrainWidth = 3 * TerrainSector.Size;
    public const int InitialTerrainHeight = 3 * TerrainSector.Size;

    private TerrainRenderer? _terrainRenderer;
    private CameraController? _cameraController;
    private MacTrackpadInput? _trackpad;

    public override void LoadContent()
    {
        // Only the starting target uses the original 3 by 3 sector area.
        // The map itself creates sectors on demand in every direction.
        var terrain = new TerrainMap(Random.Shared.Next());
        float focusHeight = terrain.GetHeight(InitialTerrainWidth / 2, InitialTerrainHeight / 2) *
            TerrainMesh.HeightScale;
        var camera = new TerrainCamera(InitialTerrainWidth, InitialTerrainHeight,
            TerrainMesh.HeightScale, focusHeight);
        Effect effect = Content.Load<Effect>("Effects/TerrainHeight");
        Effect moistureEffect = Content.Load<Effect>("Effects/MoistureFlow");
        _terrainRenderer = new TerrainRenderer(Core.GraphicsDevice, terrain, effect, camera, moistureEffect);
        try
        {
            _cameraController = new CameraController(_terrainRenderer.Camera);
            _trackpad = new MacTrackpadInput(Core.Instance.Window.Handle);
            Core.Instance.Deactivated += OnDeactivated;
        }
        catch
        {
            _terrainRenderer.Dispose();
            _terrainRenderer = null;
            throw;
        }
    }

    public override void Update(GameTime gameTime)
    {
        if (_cameraController is null || _trackpad is null)
        {
            return;
        }

        bool pointerEnabled = !Core.DebugWantsMouse;
        MacTrackpadFrame gestures = _trackpad.Read(pointerEnabled);
        KeyboardState keyboard = Core.Input.Keyboard.CurrentState;
        Vector2 pan = new(gestures.PanX, gestures.PanY);
        float rotation = gestures.Rotation;
        if (!_trackpad.IsSupported)
        {
            // MouseState is only a fallback. Native macOS scroll has finer
            // deltas and is already included above; reading both would double it.
            MouseState current = Core.Input.Mouse.CurrentState;
            MouseState previous = Core.Input.Mouse.PreviousState;
            var scroll = new Vector2(
                current.HorizontalScrollWheelValue - (float)previous.HorizontalScrollWheelValue,
                current.ScrollWheelValue - (float)previous.ScrollWheelValue) * 0.25f;
            if (keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift))
            {
                rotation = scroll.X * 0.005f;
            }
            else
            {
                pan = new Vector2(-scroll.X, scroll.Y);
            }
        }

        var input = new CameraInput(keyboard, Core.Input.Mouse.CurrentState,
            pan, rotation, gestures.ZoomLog, !Core.DebugWantsKeyboard, pointerEnabled);
        _cameraController.Update(input, (float)gameTime.ElapsedGameTime.TotalSeconds);
        _terrainRenderer?.Update(gameTime.ElapsedGameTime);
    }

    public override void Draw(GameTime gameTime)
    {
        Core.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer,
            new Color(48, 48, 48), 1f, 0);
        _terrainRenderer?.Draw();
    }

    public override void UnloadContent()
    {
        Core.Instance.Deactivated -= OnDeactivated;
        _trackpad?.Dispose();
        _trackpad = null;
        _cameraController = null;
        _terrainRenderer?.Dispose();
        _terrainRenderer = null;
        base.UnloadContent();
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        _cameraController?.Reset();
        _trackpad?.Read(false);
    }
}
