using System;
using LandMaster.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace LandMaster.Input;

/// <summary>Applies camera input without consuming left clicks or rebuilding terrain.</summary>
internal sealed class CameraController(TerrainCamera camera)
{
    private const float PanSpeed = 500f;
    private const float RotationSpeed = MathF.PI * 0.5f;
    private const float DragRotationSensitivity = 0.005f;
    private const float ZoomSpeed = 1.2f;

    private MouseState _previousMouse;
    private bool _hasPreviousMouse;
    private bool _pointerWasEnabled;

    public void Update(CameraInput input, float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        }

        // A paused or stalled frame must not cause a large keyboard jump.
        float seconds = MathF.Min(elapsedSeconds, 0.1f);
        if (input.KeyboardEnabled)
        {
            ApplyKeyboard(input.Keyboard, seconds);
        }

        if (input.PointerEnabled)
        {
            camera.Rotate(input.Rotation);
            camera.ZoomBy(input.ZoomLog);
            camera.Pan(input.Pan);
            if (_hasPreviousMouse && _pointerWasEnabled)
            {
                ApplyDrag(input.Mouse);
            }
        }

        _previousMouse = input.Mouse;
        _hasPreviousMouse = true;
        _pointerWasEnabled = input.PointerEnabled;
    }

    /// <summary>Discards drag continuity after focus loss or a scene change.</summary>
    public void Reset()
    {
        _hasPreviousMouse = false;
        _pointerWasEnabled = false;
    }

    private void ApplyKeyboard(KeyboardState keyboard, float seconds)
    {
        camera.Rotate((Key(keyboard, Keys.E) - Key(keyboard, Keys.Q)) * RotationSpeed * seconds);
        camera.ZoomBy((Key(keyboard, Keys.Z) - Key(keyboard, Keys.X)) * ZoomSpeed * seconds);

        var pan = new Vector2(
            Key(keyboard, Keys.A) - Key(keyboard, Keys.D),
            Key(keyboard, Keys.W) - Key(keyboard, Keys.S));
        if (pan.LengthSquared() > 1f)
        {
            pan.Normalize();
        }

        camera.Pan(pan * PanSpeed * seconds);
    }

    private void ApplyDrag(MouseState mouse)
    {
        var delta = new Vector2(mouse.X - (float)_previousMouse.X, mouse.Y - (float)_previousMouse.Y);
        if (mouse.MiddleButton == ButtonState.Pressed && _previousMouse.MiddleButton == ButtonState.Pressed)
        {
            camera.Rotate(delta.X * DragRotationSensitivity);
        }
        else if (mouse.RightButton == ButtonState.Pressed && _previousMouse.RightButton == ButtonState.Pressed)
        {
            camera.Pan(delta);
        }
    }

    private static int Key(KeyboardState keyboard, Keys key) => keyboard.IsKeyDown(key) ? 1 : 0;
}
