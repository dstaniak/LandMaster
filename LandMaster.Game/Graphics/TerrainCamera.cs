using System;
using Microsoft.Xna.Framework;

namespace LandMaster.Graphics;

/// <summary>Frames a heightfield at 45-degree elevation and azimuth without perspective.</summary>
internal sealed class TerrainCamera
{
    private const float FrameMargin = 1.05f;

    private readonly float _frameWidth;
    private readonly float _frameHeight;
    private readonly float _farPlane;

    public Matrix View { get; }

    public TerrainCamera(int terrainWidth, int terrainHeight, float maximumHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(terrainWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(terrainHeight);
        if (!float.IsFinite(maximumHeight) || maximumHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumHeight));
        }

        var size = new Vector3(terrainWidth, maximumHeight, terrainHeight);
        Vector3 center = size * 0.5f;
        float distance = size.Length();
        // Horizontal X/Z components are equal; elevation is exactly 45 degrees.
        var direction = new Vector3(0.5f, MathF.Sqrt(0.5f), 0.5f);
        View = Matrix.CreateLookAt(center + direction * distance, center, Vector3.Up);
        _farPlane = distance * 2f;

        Vector3 minimum = new(float.MaxValue);
        Vector3 maximum = new(float.MinValue);
        foreach (Vector3 corner in new BoundingBox(Vector3.Zero, size).GetCorners())
        {
            Vector3 projected = Vector3.Transform(corner, View);
            minimum = Vector3.Min(minimum, projected);
            maximum = Vector3.Max(maximum, projected);
        }

        _frameWidth = (maximum.X - minimum.X) * FrameMargin;
        _frameHeight = (maximum.Y - minimum.Y) * FrameMargin;
    }

    public Matrix GetViewProjection(int viewportWidth, int viewportHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportHeight);

        float aspectRatio = viewportWidth / (float)viewportHeight;
        float height = MathF.Max(_frameHeight, _frameWidth / aspectRatio);
        // Preserve world proportions at every aspect ratio, leaving gray margins.
        Matrix projection = Matrix.CreateOrthographic(height * aspectRatio, height, 0.1f, _farPlane);
        return View * projection;
    }
}
