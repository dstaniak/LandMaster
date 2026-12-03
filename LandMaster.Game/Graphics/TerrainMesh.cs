using System;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Graphics;

/// <summary>
/// Owns static sector meshes for a continuous heightfield. X/Z use voxel units;
/// normalized heights become world Y values, rather than individual cube faces.
/// </summary>
internal sealed class TerrainMesh : IDisposable
{
    public const float HeightScale = 160f;

    private const int VertexRowSize = TerrainSector.Size + 1;
    private const int VertexCount = VertexRowSize * VertexRowSize;
    private const int PrimitiveCount = TerrainSector.Size * TerrainSector.Size * 2;

    private readonly GraphicsDevice _graphicsDevice;
    private readonly IndexBuffer _indexBuffer;
    private readonly VertexBuffer[] _vertexBuffers;
    private bool _disposed;

    public TerrainMesh(GraphicsDevice graphicsDevice, TerrainMap terrain)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(terrain);

        _graphicsDevice = graphicsDevice;
        int sectorColumns = (terrain.Width - 1) / TerrainSector.Size + 1;
        int sectorRows = (terrain.Height - 1) / TerrainSector.Size + 1;
        _vertexBuffers = new VertexBuffer[checked(sectorColumns * sectorRows)];
        _indexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.SixteenBits,
            PrimitiveCount * 3, BufferUsage.WriteOnly);

        try
        {
            _indexBuffer.SetData(CreateIndices());
            for (int sectorY = 0; sectorY < sectorRows; sectorY++)
            {
                for (int sectorX = 0; sectorX < sectorColumns; sectorX++)
                {
                    VertexPositionTexture[] vertices = CreateVertices(terrain, sectorX, sectorY);
                    var buffer = new VertexBuffer(graphicsDevice, VertexPositionTexture.VertexDeclaration,
                        VertexCount, BufferUsage.WriteOnly);

                    // Retain ownership before uploading so a failed upload is cleaned up.
                    _vertexBuffers[sectorY * sectorColumns + sectorX] = buffer;
                    buffer.SetData(vertices);
                }
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Draw()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _graphicsDevice.Indices = _indexBuffer;
        foreach (VertexBuffer buffer in _vertexBuffers)
        {
            _graphicsDevice.SetVertexBuffer(buffer);
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, PrimitiveCount);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        foreach (VertexBuffer? buffer in _vertexBuffers)
        {
            buffer?.Dispose();
        }

        _indexBuffer.Dispose();
        _disposed = true;
    }

    public static VertexPositionTexture[] CreateVertices(TerrainMap terrain, int sectorX, int sectorY)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentOutOfRangeException.ThrowIfNegative(sectorX);
        ArgumentOutOfRangeException.ThrowIfNegative(sectorY);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sectorX, (terrain.Width - 1) / TerrainSector.Size);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sectorY, (terrain.Height - 1) / TerrainSector.Size);

        int originX = checked(sectorX * TerrainSector.Size);
        int originZ = checked(sectorY * TerrainSector.Size);
        var vertices = new VertexPositionTexture[VertexCount];
        for (int localZ = 0; localZ < VertexRowSize; localZ++)
        {
            for (int localX = 0; localX < VertexRowSize; localX++)
            {
                // Collapse unused edge cells onto the boundary; never extend the map.
                int worldX = (int)Math.Min((long)originX + localX, terrain.Width);
                int worldZ = (int)Math.Min((long)originZ + localZ, terrain.Height);
                float height = terrain.GetHeight(
                    Math.Min(worldX, terrain.Width - 1), Math.Min(worldZ, terrain.Height - 1));

                vertices[localZ * VertexRowSize + localX] = new VertexPositionTexture(
                    new Vector3(worldX, height * HeightScale, worldZ),
                    new Vector2(worldX / (float)terrain.Width, worldZ / (float)terrain.Height));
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
}
