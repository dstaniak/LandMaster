using System;
using Microsoft.Xna.Framework;

namespace LandMaster.Graphics;

/// <summary>Views a heightfield at a fixed pixel scale and 45-degree elevation and azimuth.</summary>
internal sealed class TerrainCamera
{
    // One world unit spans ten pixels in the camera plane. A flat voxel's
    // oblique footprint is approximately 14 by 10 pixels at these angles.
    public const float PixelsPerVoxel = 10f;

    private readonly float _farPlane;

    public Matrix View { get; }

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
        var target = new Vector3(terrainWidth * 0.5f, focusHeight, terrainHeight * 0.5f);
        float distance = size.Length();
        // Horizontal X/Z components are equal; elevation is exactly 45 degrees.
        var direction = new Vector3(0.5f, MathF.Sqrt(0.5f), 0.5f);
        View = Matrix.CreateLookAt(target + direction * distance, target, Vector3.Up);
        _farPlane = distance * 2f;
    }

    public Matrix GetViewProjection(int viewportWidth, int viewportHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportHeight);

        // Resizing reveals more or less terrain; it never rescales the voxels.
        Matrix projection = Matrix.CreateOrthographic(
            viewportWidth / PixelsPerVoxel, viewportHeight / PixelsPerVoxel, 0.1f, _farPlane);
        return View * projection;
    }
}
