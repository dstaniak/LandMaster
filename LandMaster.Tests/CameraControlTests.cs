using System;
using LandMaster.Graphics;
using LandMaster.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace LandMaster.Tests;

internal static class CameraControlTests
{
    private static readonly Viewport TestViewport = new(0, 0, 1280, 720);

    public static (string Name, Action Run)[] Cases { get; } = new (string Name, Action Run)[]
    {
        ("Panning follows screen pixels after rotation and zoom", ScreenSpacePan),
        ("Rotation and bounded zoom preserve the orbit target", OrbitAndZoom),
        ("Panning travels beyond every edge of the initial terrain", UnlimitedPan),
        ("Keyboard movement follows the view at a consistent speed", KeyboardMovement),
        ("Keyboard rotation and zoom have opposing controls", KeyboardRotationAndZoom),
        ("Mouse drags pan and rotate without using the left button", MouseDrags),
        ("Focus and UI capture cannot replay stale drags", FocusAndCapture),
        ("Gesture deltas control the camera independently of frame time", GestureDeltas)
    };

    private static void ScreenSpacePan()
    {
        foreach (float rotation in new[] { 0f, 0.9f, -2.2f })
        {
            foreach (float zoom in new[] { 0.5f, 1f, 3f })
            {
                TerrainCamera camera = CreateCamera();
                camera.Rotate(rotation);
                camera.ZoomBy(MathF.Log(zoom));
                Vector3 anchor = camera.Target;
                Vector3 before = Project(camera, anchor);
                Vector2 drag = new(21, -17);

                camera.Pan(drag);

                Vector3 after = Project(camera, anchor);
                Near(drag.X, after.X - before.X, "Horizontal content displacement");
                Near(drag.Y, after.Y - before.Y, "Vertical content displacement");
                Near(anchor.Y, camera.Target.Y, "Panning must preserve the focus plane");
            }
        }
    }

    private static void OrbitAndZoom()
    {
        TerrainCamera camera = CreateCamera();
        camera.Pan(new Vector2(70, 30));
        Vector3 target = camera.Target;
        camera.Rotate(1.7f);
        camera.ZoomBy(MathF.Log(2f));

        Equal(target, camera.Target, "Rotation and zoom must preserve the orbit target");
        Near(2f, camera.Zoom, "Multiplicative zoom");
        AssertTargetCentered(camera);
        Vector3 eye = Matrix.Invert(camera.View).Translation;
        Vector3 direction = Vector3.Normalize(eye - target);
        Near(MathF.PI / 4f, MathF.Atan2(direction.Y,
            new Vector2(direction.X, direction.Z).Length()), "Orbit elevation");

        camera.ZoomBy(100f);
        Near(4f, camera.Zoom, "Maximum zoom");
        camera.ZoomBy(-100f);
        Near(0.25f, camera.Zoom, "Minimum zoom");
        AssertTargetCentered(camera);

        var viewport = new Viewport(0, 0, 720, 1280);
        Matrix projection = camera.GetViewProjection(viewport.Width, viewport.Height);
        Vector3 screen = viewport.Project(target, projection, Matrix.Identity, Matrix.Identity);
        Near(viewport.Width * 0.5f, screen.X, "Resized horizontal target");
        Near(viewport.Height * 0.5f, screen.Y, "Resized vertical target");
        Vector3 right = Vector3.Normalize(Matrix.Invert(camera.View).Right);
        Vector3 offset = viewport.Project(target + right, projection, Matrix.Identity, Matrix.Identity);
        Near(2.5f, offset.X - screen.X, "Resized scale at minimum zoom");
    }

    private static void UnlimitedPan()
    {
        var displacements = new[]
        {
            new Vector2(10000, 10000), new Vector2(-10000, 10000),
            new Vector2(-10000, -10000), new Vector2(10000, -10000)
        };

        foreach (float rotation in new[] { 0f, 0.7f, 2.4f, -1.6f })
        {
            foreach (Vector2 displacement in displacements)
            {
                TerrainCamera camera = CreateCamera();
                camera.Rotate(rotation);
                Vector3 originalTarget = camera.Target;
                camera.Pan(displacement);
                Vector3 target = camera.Target;
                Check(target.X < 0 || target.X > 192 || target.Z < 0 || target.Z > 192,
                    $"Camera target remained inside the initial terrain: {target}.");
                Near(originalTarget.Y, target.Y, "Long-distance panning preserves the focus plane");

                // Returning by the opposite displacement must not lose travel
                // to a clamp at any of the former map edges.
                camera.Pan(-displacement);
                Equal(originalTarget, camera.Target, "Opposite pans restore the target");
                AssertTargetCentered(camera);
            }
        }
    }

    private static void KeyboardMovement()
    {
        foreach (float rotation in new[] { 0f, 1.2f })
        {
            foreach (Keys key in new[] { Keys.W, Keys.A, Keys.S, Keys.D })
            {
                TerrainCamera camera = CreateCamera();
                camera.Rotate(rotation);
                Vector3 anchor = camera.Target;
                Vector3 before = Project(camera, anchor);
                var controller = new CameraController(camera);
                controller.Update(Input(keys: new KeyboardState(key)), 1f / 60f);
                Vector3 movement = Project(camera, anchor) - before;

                if (key == Keys.W || key == Keys.S)
                {
                    Near(0, movement.X, "Forward/backward motion must follow the screen");
                    Check(key == Keys.W ? movement.Y > 0 : movement.Y < 0, "Incorrect W/S direction.");
                }
                else
                {
                    Near(0, movement.Y, "Sideways motion must follow the screen");
                    Check(key == Keys.A ? movement.X > 0 : movement.X < 0, "Incorrect A/D direction.");
                }
            }
        }

        float straight = KeyboardTravel(new KeyboardState(Keys.W), 12, 1f / 60f);
        float diagonal = KeyboardTravel(new KeyboardState(Keys.W, Keys.D), 12, 1f / 60f);
        float slowerFrames = KeyboardTravel(new KeyboardState(Keys.W), 6, 1f / 30f);
        Near(straight, diagonal, "Diagonal movement must not be faster");
        Near(straight, slowerFrames, "Keyboard movement must depend on elapsed time");
    }

    private static void KeyboardRotationAndZoom()
    {
        TerrainCamera positive = CreateCamera();
        TerrainCamera negative = CreateCamera();
        float initialAngle = positive.Azimuth;
        new CameraController(positive).Update(Input(keys: new KeyboardState(Keys.E, Keys.Z)), 1f / 30f);
        new CameraController(negative).Update(Input(keys: new KeyboardState(Keys.Q, Keys.X)), 1f / 30f);
        float positiveTurn = MathHelper.WrapAngle(positive.Azimuth - initialAngle);
        float negativeTurn = MathHelper.WrapAngle(negative.Azimuth - initialAngle);
        Check(positiveTurn > 0 && negativeTurn < 0, "Q/E must rotate in opposite directions.");
        Near(-negativeTurn, positiveTurn, "Opposing rotation speed");
        Check(positive.Zoom > 1 && negative.Zoom < 1, "Z must zoom in and X must zoom out.");
        Near(1, positive.Zoom * negative.Zoom, "Opposing zoom must have reciprocal scale");

        TerrainCamera cancelled = CreateCamera();
        CameraState before = State(cancelled);
        new CameraController(cancelled).Update(Input(keys: new KeyboardState(
            Keys.W, Keys.A, Keys.S, Keys.D, Keys.Q, Keys.E, Keys.Z, Keys.X)), 1f / 30f);
        Unchanged(before, cancelled, "Opposite keys held together");
    }

    private static void MouseDrags()
    {
        TerrainCamera camera = CreateCamera();
        var controller = new CameraController(camera);
        CameraState original = State(camera);
        controller.Update(Input(mouse: Mouse(10, 10)), 1f / 60f);
        controller.Update(Input(mouse: Mouse(110, 150, right: true)), 1f / 60f);
        Unchanged(original, camera, "Pressing the right button must not jump the view");

        Vector3 anchor = camera.Target;
        Vector3 before = Project(camera, anchor);
        controller.Update(Input(mouse: Mouse(132, 141, right: true)), 1f / 60f);
        Vector3 after = Project(camera, anchor);
        Near(22, after.X - before.X, "Right drag horizontal displacement");
        Near(-9, after.Y - before.Y, "Right drag vertical displacement");

        CameraState panned = State(camera);
        controller.Update(Input(mouse: Mouse(232, 241, middle: true)), 1f / 60f);
        Unchanged(panned, camera, "Pressing the middle button must not jump the view");
        controller.Update(Input(mouse: Mouse(252, 251, middle: true)), 1f / 60f);
        Check(camera.Azimuth != panned.Azimuth, "Middle drag must rotate the camera.");
        Equal(panned.Target, camera.Target, "Middle drag must preserve the orbit target");
        Near(panned.Zoom, camera.Zoom, "Middle drag must not zoom");

        CameraState rotated = State(camera);
        controller.Update(Input(mouse: Mouse(300, 300, left: true)), 1f / 60f);
        controller.Update(Input(mouse: Mouse(400, 420, left: true)), 1f / 60f);
        controller.Update(Input(mouse: Mouse(480, 450)), 1f / 60f);
        Unchanged(rotated, camera, "Left clicks, left drags and unpressed motion belong to gameplay");
    }

    private static void FocusAndCapture()
    {
        TerrainCamera camera = CreateCamera();
        var controller = new CameraController(camera);
        controller.Update(Input(mouse: Mouse(10, 10, right: true)), 1f / 60f);
        controller.Update(Input(mouse: Mouse(20, 20, right: true)), 1f / 60f);
        CameraState before = State(camera);

        controller.Reset();
        controller.Update(Input(mouse: Mouse(900, 600, right: true)), 1f / 60f);
        Unchanged(before, camera, "Focus reset must discard the previous drag position");

        CameraInput captured = Input(keys: new KeyboardState(Keys.W, Keys.E, Keys.Z),
            mouse: Mouse(1000, 650, right: true), pan: new Vector2(50, 60), rotation: 1, zoomLog: 1,
            keyboardEnabled: false, pointerEnabled: false);
        controller.Update(captured, 1f / 60f);
        Unchanged(before, camera, "UI capture must suppress keyboard, pointer and gesture input");
        controller.Update(Input(mouse: Mouse(1200, 700, right: true)), 1f / 60f);
        Unchanged(before, camera, "Releasing pointer capture must not replay a drag delta");

        Vector3 anchor = camera.Target;
        Vector3 start = Project(camera, anchor);
        controller.Update(Input(mouse: Mouse(1213, 695, right: true)), 1f / 60f);
        Vector3 end = Project(camera, anchor);
        Near(13, end.X - start.X, "Fresh drag after capture");
        Near(-5, end.Y - start.Y, "Fresh vertical drag after capture");
    }

    private static void GestureDeltas()
    {
        TerrainCamera camera = CreateCamera();
        var controller = new CameraController(camera);
        controller.Update(Input(), 1f / 60f);
        Vector3 anchor = camera.Target;
        Vector3 before = Project(camera, anchor);
        controller.Update(Input(pan: new Vector2(-23, 16)), 1f / 60f);
        Vector3 after = Project(camera, anchor);
        Near(-23, after.X - before.X, "Touchpad horizontal pan");
        Near(16, after.Y - before.Y, "Touchpad vertical pan");

        Vector3 target = camera.Target;
        float angle = camera.Azimuth;
        controller.Update(Input(rotation: 0.2f, zoomLog: MathF.Log(1.5f)), 1f / 60f);
        Near(0.2f, MathHelper.WrapAngle(camera.Azimuth - angle), "Touchpad rotation");
        Near(1.5f, camera.Zoom, "Pinch zoom scale");
        Equal(target, camera.Target, "Rotation and pinch gestures preserve their center");

        TerrainCamera first = CreateCamera();
        TerrainCamera second = CreateCamera();
        CameraInput gesture = Input(pan: new Vector2(11, -7), rotation: 0.1f, zoomLog: 0.3f);
        new CameraController(first).Update(gesture, 1f / 60f);
        new CameraController(second).Update(gesture, 1f / 30f);
        Unchanged(State(first), second, "Gesture deltas must not be multiplied by frame time");
    }

    private static TerrainCamera CreateCamera()
    {
        return new TerrainCamera(192, 192, TerrainMesh.HeightScale, TerrainMesh.HeightScale * 0.3f);
    }

    private static CameraInput Input(KeyboardState keys = default, MouseState mouse = default,
        Vector2 pan = default, float rotation = 0, float zoomLog = 0,
        bool keyboardEnabled = true, bool pointerEnabled = true)
    {
        return new CameraInput(keys, mouse, pan, rotation, zoomLog, keyboardEnabled, pointerEnabled);
    }

    private static MouseState Mouse(int x, int y, bool left = false, bool middle = false, bool right = false)
    {
        return new MouseState(x, y, 0,
            left ? ButtonState.Pressed : ButtonState.Released,
            middle ? ButtonState.Pressed : ButtonState.Released,
            right ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released, ButtonState.Released);
    }

    private static float KeyboardTravel(KeyboardState keys, int frames, float elapsedSeconds)
    {
        TerrainCamera camera = CreateCamera();
        var controller = new CameraController(camera);
        Vector3 anchor = camera.Target;
        Vector3 before = Project(camera, anchor);
        for (int frame = 0; frame < frames; frame++)
        {
            controller.Update(Input(keys: keys), elapsedSeconds);
        }

        Vector3 after = Project(camera, anchor);
        return new Vector2(after.X - before.X, after.Y - before.Y).Length();
    }

    private static Vector3 Project(TerrainCamera camera, Vector3 point)
    {
        return TestViewport.Project(point, camera.GetViewProjection(TestViewport.Width, TestViewport.Height),
            Matrix.Identity, Matrix.Identity);
    }

    private static void AssertTargetCentered(TerrainCamera camera)
    {
        Vector3 screen = Project(camera, camera.Target);
        Near(TestViewport.Width * 0.5f, screen.X, "Horizontal orbit center");
        Near(TestViewport.Height * 0.5f, screen.Y, "Vertical orbit center");
    }

    private static CameraState State(TerrainCamera camera) => new(camera.Target, camera.Azimuth, camera.Zoom);

    private static void Unchanged(CameraState expected, TerrainCamera actual, string context)
    {
        Equal(expected.Target, actual.Target, context);
        Near(expected.Azimuth, actual.Azimuth, context);
        Near(expected.Zoom, actual.Zoom, context);
    }

    private static void Equal(Vector3 expected, Vector3 actual, string context)
    {
        Near(expected.X, actual.X, context);
        Near(expected.Y, actual.Y, context);
        Near(expected.Z, actual.Z, context);
    }

    private static void Near(float expected, float actual, string context)
    {
        Check(float.IsFinite(actual) && MathF.Abs(expected - actual) < 0.002f,
            $"{context}: expected {expected}, got {actual}.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private readonly record struct CameraState(Vector3 Target, float Azimuth, float Zoom);
}
