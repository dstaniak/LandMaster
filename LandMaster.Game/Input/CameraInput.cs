using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace LandMaster.Input;

/// <summary>
/// One input snapshot. Pan is image displacement in pixels, rotation is radians,
/// and ZoomLog is a logarithmic scale change. UI capture gates each device group.
/// </summary>
internal readonly record struct CameraInput(
    KeyboardState Keyboard, MouseState Mouse, Vector2 Pan, float Rotation, float ZoomLog,
    bool KeyboardEnabled, bool PointerEnabled);
