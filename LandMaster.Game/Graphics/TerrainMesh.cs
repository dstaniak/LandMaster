using System;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Graphics;

/// <summary>
/// Owns one sector's mesh and voxel colors. X/Z use global voxel coordinates;
/// normalized heights become world Y values, rather than individual cube faces.
/// </summary>
internal sealed class TerrainMesh : IDisposable
{
    public const float HeightScale = 32f;

    private const int VertexRowSize = TerrainSector.Size + 1;
    private const int VertexCount = VertexRowSize * VertexRowSize;
    private const int PrimitiveCount = TerrainSector.Size * TerrainSector.Size * 2;

    private readonly GraphicsDevice _graphicsDevice;
    private readonly VertexBuffer _vertexBuffer;
    private readonly Texture2D _heightTexture;
    private bool _disposed;

    public TerrainMesh(GraphicsDevice graphicsDevice, TerrainSector sector, int sectorX, int sectorY)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(sector);

        _graphicsDevice = graphicsDevice;
        VertexPositionTexture[] vertices = CreateVertices(sector, sectorX, sectorY);
        Color[] pixels = CreateHeightPixels(sector);
        _vertexBuffer = new VertexBuffer(graphicsDevice, VertexPositionTexture.VertexDeclaration,
            VertexCount, BufferUsage.WriteOnly);

        try
        {
            _heightTexture = new Texture2D(graphicsDevice, TerrainSector.Size, TerrainSector.Size);
            _vertexBuffer.SetData(vertices);
            _heightTexture.SetData(pixels);
        }
        catch
        {
            // Until construction succeeds, the renderer cannot own these resources.
            _heightTexture?.Dispose();
            _vertexBuffer.Dispose();
            throw;
        }
    }

    public void Draw(IndexBuffer indices, Effect effect)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _graphicsDevice.Indices = indices;
        _graphicsDevice.SetVertexBuffer(_vertexBuffer);
        effect.Parameters["HeightTexture"].SetValue(_heightTexture);

        foreach (EffectPass pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, PrimitiveCount);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // The renderer owns the shared indices; the scene owns the effect.
        _vertexBuffer.Dispose();
        _heightTexture.Dispose();
        _disposed = true;
    }

    public static VertexPositionTexture[] CreateVertices(TerrainSector sector, int sectorX, int sectorY)
    {
        ArgumentNullException.ThrowIfNull(sector);

        int originX = checked(sectorX * TerrainSector.Size);
        int originZ = checked(sectorY * TerrainSector.Size);
        var vertices = new VertexPositionTexture[VertexCount];
        for (int localZ = 0; localZ < VertexRowSize; localZ++)
        {
            for (int localX = 0; localX < VertexRowSize; localX++)
            {
                int worldX = checked(originX + localX);
                int worldZ = checked(originZ + localZ);
                float height = sector.GetHeight(localX, localZ);
                vertices[localZ * VertexRowSize + localX] = new VertexPositionTexture(
                    new Vector3(worldX, height * HeightScale, worldZ),
                    new Vector2(localX / (float)TerrainSector.Size, localZ / (float)TerrainSector.Size));
            }
        }

        return vertices;
    }

    public static ushort[] CreateIndices()
    {
        var indices = new ushort[PrimitiveCount * 3];
        int index = 0;
        for (int z = 0; z < TerrainSector.Size; z++)
        {
            for (int x = 0; x < TerrainSector.Size; x++)
            {
                int corner = z * VertexRowSize + x;
                indices[index++] = (ushort)corner;
                indices[index++] = (ushort)(corner + VertexRowSize);
                indices[index++] = (ushort)(corner + 1);
                indices[index++] = (ushort)(corner + 1);
                indices[index++] = (ushort)(corner + VertexRowSize);
                indices[index++] = (ushort)(corner + VertexRowSize + 1);
            }
        }

        return indices;
    }

    private static Color[] CreateHeightPixels(TerrainSector sector)
    {
        var pixels = new Color[TerrainSector.Size * TerrainSector.Size];
        for (int y = 0; y < TerrainSector.Size; y++)
        {
            for (int x = 0; x < TerrainSector.Size; x++)
            {
                // Only presentation is quantized; the sector retains its float height.
                byte height = (byte)MathF.Round(sector.GetHeight(x, y) * 255f);
                pixels[y * TerrainSector.Size + x] = new Color(height, height, height, byte.MaxValue);
            }
        }

        return pixels;
    }

    private static Color[] CreateDataPixels(TerrainSector sector)
    {
        var pixels = new Color[TerrainSector.Size * TerrainSector.Size];
        for (int y = 0; y < TerrainSector.Size; ++y)
            for (int x = 0; x < TerrainSector.Size; ++x)
            {
                var tile = sector.GetTile(x, y);
                byte r = (byte)MathF.Round(tile.Height);
                byte g = (byte)tile.Moisture;
                byte b = (byte)tile.SubsoilKind;
                byte a = (byte)tile.FloraKind;
            }
        return pixels;
    }
}
