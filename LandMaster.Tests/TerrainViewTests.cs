using System;
using LandMaster.Graphics;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Tests;

internal static class TerrainViewTests
{
    private const int VertexRowSize = TerrainSector.Size + 1;

    public static (string Name, Action Run)[] Cases { get; } = new (string Name, Action Run)[]
    {
        ("Camera views the map at 45-degree elevation and azimuth", CameraAngles),
        ("Camera fits all corners without stretching after resize", CameraFraming),
        ("Adjacent sector meshes share positions and texture coordinates", SharedEdges),
        ("Partial sector geometry stays within the finite map", PartialSector),
        ("Sector triangles stay in bounds with consistent winding", TriangleIndices)
    };

    private static void CameraAngles()
    {
        var camera = new TerrainCamera(1280, 720, TerrainMesh.HeightScale);
        Matrix inverseView = Matrix.Invert(camera.View);
        Vector3 center = new(640, TerrainMesh.HeightScale * 0.5f, 360);
        Vector3 direction = Vector3.Normalize(inverseView.Translation - center);
        float elevation = MathF.Atan2(direction.Y,
            new Vector2(direction.X, direction.Z).Length());
        float azimuth = MathF.Atan2(direction.Z, direction.X);
        Near(MathF.PI / 4f, elevation, "Camera elevation");
        Near(MathF.PI / 4f, azimuth, "Camera azimuth");

        Vector3 viewedCenter = Vector3.Transform(center, camera.View);
        Near(0, viewedCenter.X, "Horizontal look target");
        Near(0, viewedCenter.Y, "Vertical look target");
        Check(viewedCenter.Z < 0, "The map must be in front of the camera.");
    }

    private static void CameraFraming()
    {
        var size = new Vector3(1280, TerrainMesh.HeightScale, 720);
        var camera = new TerrainCamera((int)size.X, (int)size.Z, size.Y);
        Matrix inverseView = Matrix.Invert(camera.View);
        Vector3 center = size * 0.5f;
        Vector3 right = Vector3.Normalize(inverseView.Right) * 10f;
        Vector3 up = Vector3.Normalize(inverseView.Up) * 10f;
        var viewports = new[] { new Point(1280, 720), new Point(720, 1280), new Point(1920, 360) };

        foreach (Point dimensions in viewports)
        {
            var viewport = new Viewport(0, 0, dimensions.X, dimensions.Y);
            Matrix viewProjection = camera.GetViewProjection(dimensions.X, dimensions.Y);
            foreach (Vector3 corner in new BoundingBox(Vector3.Zero, size).GetCorners())
            {
                Vector3 screen = Project(corner, viewport, viewProjection);
                Check(screen.X > 0 && screen.X < viewport.Width &&
                      screen.Y > 0 && screen.Y < viewport.Height &&
                      screen.Z > 0 && screen.Z < 1,
                    $"Map corner {corner} is clipped in {dimensions}.");
            }

            Vector3 screenCenter = Project(center, viewport, viewProjection);
            float horizontal = Vector3.Distance(screenCenter, Project(center + right, viewport, viewProjection));
            float vertical = Vector3.Distance(screenCenter, Project(center + up, viewport, viewProjection));
            Near(horizontal, vertical, $"Unequal world-unit scaling in {dimensions}");

            Vector3 raised = Project(center + Vector3.Up * 20f, viewport, viewProjection);
            Check(raised.Y < screenCenter.Y, "Greater terrain height must move upward on screen.");
            Near(screenCenter.X, raised.X, "Raising terrain must not shift it sideways");
        }
    }

    private static void SharedEdges()
    {
        var map = new TerrainMap(130, 131, 17);
        VertexPositionTexture[] origin = TerrainMesh.CreateVertices(map, 0, 0);
        VertexPositionTexture[] east = TerrainMesh.CreateVertices(map, 1, 0);
        VertexPositionTexture[] south = TerrainMesh.CreateVertices(map, 0, 1);
        for (int coordinate = 0; coordinate < VertexRowSize; coordinate++)
        {
            EqualVertex(origin[coordinate * VertexRowSize + TerrainSector.Size],
                east[coordinate * VertexRowSize], "East sector edge");
            EqualVertex(origin[TerrainSector.Size * VertexRowSize + coordinate],
                south[coordinate], "South sector edge");
        }
    }

    private static void PartialSector()
    {
        var map = new TerrainMap(67, 69, 42);
        VertexPositionTexture[] vertices = TerrainMesh.CreateVertices(map, 1, 1);
        Check(vertices.Length == VertexRowSize * VertexRowSize, "Unexpected sector vertex count.");
        bool reachedEast = false;
        bool reachedSouth = false;
        foreach (VertexPositionTexture vertex in vertices)
        {
            Vector3 position = vertex.Position;
            Vector2 uv = vertex.TextureCoordinate;
            Check(float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z),
                "A partial sector contains a nonfinite position.");
            Check(position.X >= TerrainSector.Size && position.X <= map.Width &&
                  position.Z >= TerrainSector.Size && position.Z <= map.Height &&
                  position.Y >= 0 && position.Y <= TerrainMesh.HeightScale,
                $"Partial sector extends beyond the finite map: {position}.");
            Check(float.IsFinite(uv.X) && float.IsFinite(uv.Y) &&
                  uv.X >= 0 && uv.X <= 1 && uv.Y >= 0 && uv.Y <= 1,
                $"Invalid partial sector texture coordinate: {uv}.");
            if (position.X == map.Width)
            {
                reachedEast = true;
                Near(1, uv.X, "East map texture boundary");
            }

            if (position.Z == map.Height)
            {
                reachedSouth = true;
                Near(1, uv.Y, "South map texture boundary");
            }
        }

        Check(reachedEast && reachedSouth, "The partial sector must reach both map boundaries.");
    }

    private static void TriangleIndices()
    {
        var map = new TerrainMap(128, 128, 1234);
        VertexPositionTexture[] vertices = TerrainMesh.CreateVertices(map, 0, 0);
        ushort[] indices = TerrainMesh.CreateIndices();
        var cellTriangles = new int[TerrainSector.Size * TerrainSector.Size];
        Check(indices.Length == cellTriangles.Length * 6, "Each full cell requires two triangles.");
        for (int index = 0; index < indices.Length; index += 3)
        {
            Check(indices[index] < vertices.Length && indices[index + 1] < vertices.Length &&
                  indices[index + 2] < vertices.Length, "Triangle index is outside the vertex array.");
            Vector3 first = vertices[indices[index]].Position;
            Vector3 second = vertices[indices[index + 1]].Position;
            Vector3 third = vertices[indices[index + 2]].Position;
            Vector3 normal = Vector3.Cross(second - first, third - first);
            Near(1, normal.Y, "Triangle must have upward winding and nonzero projected area");

            Vector3 minimum = Vector3.Min(first, Vector3.Min(second, third));
            Vector3 maximum = Vector3.Max(first, Vector3.Max(second, third));
            Check(maximum.X - minimum.X == 1 && maximum.Z - minimum.Z == 1,
                "A triangle crosses a voxel cell boundary.");
            cellTriangles[(int)minimum.Z * TerrainSector.Size + (int)minimum.X]++;
        }

        foreach (int count in cellTriangles)
        {
            Check(count == 2, "Every full voxel cell must contain two triangles.");
        }
    }

    private static Vector3 Project(Vector3 point, Viewport viewport, Matrix viewProjection)
    {
        return viewport.Project(point, viewProjection, Matrix.Identity, Matrix.Identity);
    }

    private static void EqualVertex(VertexPositionTexture expected, VertexPositionTexture actual, string context)
    {
        Check(expected.Position == actual.Position && expected.TextureCoordinate == actual.TextureCoordinate,
            $"{context} has a seam in geometry or texture coordinates.");
    }

    private static void Near(float expected, float actual, string context)
    {
        Check(float.IsFinite(actual) && MathF.Abs(expected - actual) < 0.001f,
            $"{context}: expected {expected}, got {actual}.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
