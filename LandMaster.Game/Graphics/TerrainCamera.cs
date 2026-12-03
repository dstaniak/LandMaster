using System;
using Microsoft.Xna.Framework;

namespace LandMaster.Graphics;

/// <summary>Orbits a ground target at 45-degree elevation with orthographic zoom.</summary>
internal sealed class TerrainCamera
{
    // One world unit spans ten pixels in the camera plane. A flat voxel's
    // oblique footprint is approximately 14 by 10 pixels at these angles.
    public const float PixelsPerVoxel = 10f;

    private static readonly float ElevationSine = MathF.Sqrt(0.5f);
    private readonly Vector2 _terrainSize;
    private readonly float _distance;
    private readonly float _farPlane;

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
        _terrainSize = new Vector2(terrainWidth, terrainHeight);
        Target = new Vector3(terrainWidth * 0.5f, focusHeight, terrainHeight * 0.5f);
        // The entire map remains inside the depth range at every azimuth,
        // including when the target reaches a map edge.
        _distance = size.Length() + 1f;
        _farPlane = _distance * 2f;
        UpdateView();
    }

    /// <summary>Moves the terrain image by screen pixels, with the target constrained to the map.</summary>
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
        target.X = Math.Clamp(target.X, 0f, _terrainSize.X);
        target.Z = Math.Clamp(target.Z, 0f, _terrainSize.Y);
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
        Matrix projection = Matrix.CreateOrthographic(
            viewportWidth / scale, viewportHeight / scale, 0.1f, _farPlane);
        return View * projection;
    }

    private void UpdateView()
    {
        var direction = new Vector3(
            MathF.Cos(Azimuth) * ElevationSine, ElevationSine, MathF.Sin(Azimuth) * ElevationSine);
        View = Matrix.CreateLookAt(Target + direction * _distance, Target, Vector3.Up);
        Revision++;
    }
}
