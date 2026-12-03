using System;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;

namespace LandMaster.Graphics;

/// <summary>Orbits a ground target at 45-degree elevation with orthographic zoom.</summary>
internal sealed class TerrainCamera
{
    // One world unit spans ten pixels in the camera plane. A flat voxel's
    // oblique footprint is approximately 14 by 10 pixels at these angles.
    public const float PixelsPerVoxel = 10f;

    private static readonly float ElevationSine = MathF.Sqrt(0.5f);
    private readonly float _maximumHeight;
    private readonly float _initialDistance;
    private float _distance;

    public Matrix View { get; private set; }
    public Vector3 Target { get; private set; }
    public float Azimuth { get; private set; } = MathF.PI / 4f;
    public float Zoom { get; private set; } = 1f;
    public uint Revision { get; private set; }

    public TerrainCamera(int terrainWidth, int terrainHeight, float maximumHeight, float focusHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(terrainWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(terrainHeight);
        if (!float.IsFinite(maximumHeight) || maximumHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumHeight));
        }

        if (!float.IsFinite(focusHeight) || focusHeight < 0f || focusHeight > maximumHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(focusHeight));
        }

        var size = new Vector3(terrainWidth, maximumHeight, terrainHeight);
        _maximumHeight = maximumHeight;
        Target = new Vector3(terrainWidth * 0.5f, focusHeight, terrainHeight * 0.5f);
        // Dimensions describe the initial area, not a limit on camera travel.
        _initialDistance = size.Length() + 1f;
        _distance = _initialDistance;
        UpdateView();
    }

    /// <summary>Moves the terrain image by screen pixels, without map-edge constraints.</summary>
    public void Pan(Vector2 pixels)
    {
        if (!float.IsFinite(pixels.X) || !float.IsFinite(pixels.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(pixels));
        }

        float scale = PixelsPerVoxel * Zoom;
        var right = new Vector3(MathF.Sin(Azimuth), 0f, -MathF.Cos(Azimuth));
        var forward = new Vector3(-MathF.Cos(Azimuth), 0f, -MathF.Sin(Azimuth));
        Vector3 target = Target - right * (pixels.X / scale) +
            forward * (pixels.Y / (scale * ElevationSine));
        if (target == Target)
        {
            return;
        }

        Target = target;
        UpdateView();
    }

    public void Rotate(float radians)
    {
        if (!float.IsFinite(radians))
        {
            throw new ArgumentOutOfRangeException(nameof(radians));
        }

        float azimuth = MathHelper.WrapAngle(Azimuth + radians);
        if (azimuth == Azimuth)
        {
            return;
        }

        Azimuth = azimuth;
        UpdateView();
    }

    /// <summary>Adds logarithmic zoom; opposite inputs undo each other away from the limits.</summary>
    public void ZoomBy(float logarithmicChange)
    {
        if (!float.IsFinite(logarithmicChange))
        {
            throw new ArgumentOutOfRangeException(nameof(logarithmicChange));
        }

        float zoom = Math.Clamp(Zoom * MathF.Exp(logarithmicChange), 0.25f, 4f);
        if (zoom == Zoom)
        {
            return;
        }

        Zoom = zoom;
        Revision++;
    }

    public Matrix GetViewProjection(int viewportWidth, int viewportHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportHeight);

        // Resizing reveals more or less terrain; it never rescales the voxels.
        float scale = PixelsPerVoxel * Zoom;
        float halfHeight = viewportHeight / (2f * scale);
        float heightFromTarget = MathF.Max(Target.Y, _maximumHeight - Target.Y);
        // At 45 degrees the depth offset of a visible surface point is
        // sqrt(2) * (height - targetHeight) - screenY in world units.
        float distance = MathF.Max(_initialDistance,
            halfHeight + MathF.Sqrt(2f) * heightFromTarget + 1f);
        if (_distance != distance)
        {
            _distance = distance;
            UpdateView();
        }

        Matrix projection = Matrix.CreateOrthographic(
            viewportWidth / scale, viewportHeight / scale, 0.1f, _distance * 2f);
        return View * projection;
    }

    /// <summary>Sector rectangle covering every possible visible height, plus a preload margin.</summary>
    public Rectangle GetVisibleSectorBounds(int viewportWidth, int viewportHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportHeight);

        float scale = PixelsPerVoxel * Zoom;
        float halfWidth = viewportWidth / (2f * scale);
        float halfHeight = viewportHeight / (2f * scale);
        var right = new Vector2(MathF.Sin(Azimuth), -MathF.Cos(Azimuth));
        var forward = new Vector2(-MathF.Cos(Azimuth), -MathF.Sin(Azimuth));
        var center = new Vector2(Target.X, Target.Z);
        var minimum = new Vector2(float.MaxValue);
        var maximum = new Vector2(float.MinValue);

        // Both extreme height planes bound the projection of the entire
        // heightfield, including slopes that hide the ground behind them.
        for (int height = 0; height <= 1; height++)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                for (int x = -1; x <= 1; x += 2)
                {
                    float forwardDistance = y * halfHeight / ElevationSine -
                        (height * _maximumHeight - Target.Y);
                    Vector2 corner = center + right * (x * halfWidth) + forward * forwardDistance;
                    minimum = Vector2.Min(minimum, corner);
                    maximum = Vector2.Max(maximum, corner);
                }
            }
        }

        // Floor, rather than integer truncation, also covers negative sectors.
        int left = checked((int)MathF.Floor(minimum.X / TerrainSector.Size) - 1);
        int top = checked((int)MathF.Floor(minimum.Y / TerrainSector.Size) - 1);
        int rightEdge = checked((int)MathF.Floor(maximum.X / TerrainSector.Size) + 2);
        int bottom = checked((int)MathF.Floor(maximum.Y / TerrainSector.Size) + 2);
        return new Rectangle(left, top, checked(rightEdge - left), checked(bottom - top));
    }

    private void UpdateView()
    {
        var direction = new Vector3(
            MathF.Cos(Azimuth) * ElevationSine, ElevationSine, MathF.Sin(Azimuth) * ElevationSine);
        View = Matrix.CreateLookAt(Target + direction * _distance, Target, Vector3.Up);
        Revision++;
    }
}
