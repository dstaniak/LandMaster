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
        ("Camera preserves voxel pixel scale across map sizes and viewports", CameraScale),
        ("Adjacent sector meshes share geometry across all world quadrants", SharedEdges),
        ("Sector textures map one local texel to every world cell", SectorTextureCoordinates),
        ("Sector data textures preserve every tile channel without premultiplication", SectorDataPixels),
        ("Sector triangles stay in bounds with consistent winding", TriangleIndices)
    };

    private static void CameraAngles()
    {
        float focusHeight = TerrainMesh.HeightScale * 0.3f;
        var camera = new TerrainCamera(192, 192, TerrainMesh.HeightScale, focusHeight);
        Matrix inverseView = Matrix.Invert(camera.View);
        Vector3 center = new(96, focusHeight, 96);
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

    private static void CameraScale()
    {
        var maps = new[] { new Point(192, 192), new Point(67, 69), new Point(1280, 720) };
        var viewports = new[] { new Point(1280, 720), new Point(720, 1280), new Point(1920, 360) };
        foreach (Point map in maps)
        {
            var size = new Vector3(map.X, TerrainMesh.HeightScale, map.Y);
            float focusHeight = size.Y * 0.3f;
            var camera = new TerrainCamera(map.X, map.Y, size.Y, focusHeight);
            Matrix inverseView = Matrix.Invert(camera.View);
            Vector3 center = new(size.X * 0.5f, focusHeight, size.Z * 0.5f);
            Vector3 right = Vector3.Normalize(inverseView.Right);
            Vector3 up = Vector3.Normalize(inverseView.Up);

            foreach (Point dimensions in viewports)
            {
                var viewport = new Viewport(0, 0, dimensions.X, dimensions.Y);
                Matrix viewProjection = camera.GetViewProjection(dimensions.X, dimensions.Y);
                foreach (Vector3 corner in new BoundingBox(Vector3.Zero, size).GetCorners())
                {
                    Vector3 screen = Project(corner, viewport, viewProjection);
                    // Fixed scale may crop X/Y; the depth range must still contain the terrain.
                    Check(screen.Z >= 0 && screen.Z <= 1,
                        $"Map corner {corner} is depth-clipped for map {map} in {dimensions}.");
                }

                Vector3 screenCenter = Project(center, viewport, viewProjection);
                Near(dimensions.X * 0.5f, screenCenter.X, "Horizontal screen center");
                Near(dimensions.Y * 0.5f, screenCenter.Y, "Vertical screen center");
                Vector3 screenRight = Project(center + right, viewport, viewProjection);
                Vector3 screenUp = Project(center + up, viewport, viewProjection);
                Near(10f, screenRight.X - screenCenter.X, $"Horizontal pixel scale for {map} in {dimensions}");
                Near(10f, screenCenter.Y - screenUp.Y, $"Vertical pixel scale for {map} in {dimensions}");
                Near(screenCenter.Y, screenRight.Y, "Camera-right motion must stay horizontal");
                Near(screenCenter.X, screenUp.X, "Camera-up motion must stay vertical");
                CheckVoxelFootprint(center, viewport, viewProjection);

                Vector3 raised = Project(center + Vector3.Up, viewport, viewProjection);
                Check(raised.Y < screenCenter.Y, "Greater terrain height must move upward on screen.");
                Near(screenCenter.X, raised.X, "Raising terrain must not shift it sideways");
            }
        }
    }

    private static void CheckVoxelFootprint(Vector3 origin, Viewport viewport, Matrix viewProjection)
    {
        Vector3[] corners =
        {
            origin, origin + Vector3.UnitX, origin + Vector3.UnitZ,
            origin + Vector3.UnitX + Vector3.UnitZ
        };
        Vector3 minimum = new(float.MaxValue);
        Vector3 maximum = new(float.MinValue);
        foreach (Vector3 corner in corners)
        {
            Vector3 screen = Project(corner, viewport, viewProjection);
            minimum = Vector3.Min(minimum, screen);
            maximum = Vector3.Max(maximum, screen);
        }

        Near(MathF.Sqrt(2f) * 10f, maximum.X - minimum.X, "Flat voxel width in pixels");
        Near(10f, maximum.Y - minimum.Y, "Flat voxel height in pixels");
    }

    private static void SharedEdges()
    {
        var map = new TerrainMap(17);
        foreach (Point position in new[] { new Point(0, 0), new Point(-1, -1), new Point(-5, 3) })
        {
            int x = position.X;
            int y = position.Y;
            VertexPositionTexture[] origin = TerrainMesh.CreateVertices(map.GetSector(x, y), x, y);
            VertexPositionTexture[] east = TerrainMesh.CreateVertices(map.GetSector(x + 1, y), x + 1, y);
            VertexPositionTexture[] south = TerrainMesh.CreateVertices(map.GetSector(x, y + 1), x, y + 1);
            VertexPositionTexture[] diagonal = TerrainMesh.CreateVertices(
                map.GetSector(x + 1, y + 1), x + 1, y + 1);
            for (int coordinate = 0; coordinate < VertexRowSize; coordinate++)
            {
                EqualPosition(origin[coordinate * VertexRowSize + TerrainSector.Size],
                    east[coordinate * VertexRowSize], "East sector edge");
                EqualPosition(origin[TerrainSector.Size * VertexRowSize + coordinate],
                    south[coordinate], "South sector edge");
            }

            EqualPosition(origin[^1], diagonal[0], "Four-sector corner");
            Near(1, origin[^1].TextureCoordinate.X, "Local UV ends at the eastern edge");
            Near(0, diagonal[0].TextureCoordinate.X, "Neighbor local UV starts at zero");
        }
    }

    private static void SectorTextureCoordinates()
    {
        var map = new TerrainMap(42);
        foreach (Point position in new[] { new Point(2, 3), new Point(-2, -3) })
        {
            VertexPositionTexture[] vertices = TerrainMesh.CreateVertices(
                map.GetSector(position.X, position.Y), position.X, position.Y);
            Check(vertices.Length == VertexRowSize * VertexRowSize, "Unexpected sector vertex count.");
            for (int y = 0; y < TerrainSector.Size; y++)
            {
                for (int x = 0; x < TerrainSector.Size; x++)
                {
                    VertexPositionTexture corner = vertices[y * VertexRowSize + x];
                    VertexPositionTexture opposite = vertices[(y + 1) * VertexRowSize + x + 1];
                    Vector2 centerUv = (corner.TextureCoordinate + opposite.TextureCoordinate) * 0.5f;
                    Check((int)(centerUv.X * TerrainSector.Size) == x &&
                          (int)(centerUv.Y * TerrainSector.Size) == y,
                        "Point sampling must select the texel belonging to the cell.");
                    Near(position.X * TerrainSector.Size + x, corner.Position.X, "Global cell X");
                    Near(position.Y * TerrainSector.Size + y, corner.Position.Z, "Global cell Z");
                    Near(1, opposite.Position.X - corner.Position.X, "Full voxel width");
                    Near(1, opposite.Position.Z - corner.Position.Z, "Full voxel length");
                }
            }
        }
    }

    private static void SectorDataPixels()
    {
        var map = new TerrainMap(42);
        foreach (Point position in new[] { new Point(0, 0), new Point(1, 1), new Point(-2, -3) })
        {
            TerrainSector sector = map.GetSector(position.X, position.Y);
            Color[] pixels = TerrainMesh.CreateDataPixels(sector);
            Check(pixels.Length == TerrainSector.Size * TerrainSector.Size,
                "Only visible cells, without shared vertex borders, belong in the texture.");

            for (int y = 0; y < TerrainSector.Size; y++)
            {
                for (int x = 0; x < TerrainSector.Size; x++)
                {
                    TerrainSector.TerrainTile tile = sector.GetTile(x, y);
                    Color pixel = pixels[y * TerrainSector.Size + x];
                    Check(MathF.Abs(pixel.R - tile.Height * 255f) <= 0.5f,
                        "The red channel must retain height to the nearest byte.");
                    Check(pixel.G == (byte)tile.Moisture && pixel.B == (byte)tile.SubsoilKind,
                        "Moisture and subsoil must retain raw enum values in green and blue.");
                    Check(pixel.A == (byte)tile.FloraKind,
                        "Alpha stores flora, not opacity; zero alpha must not erase the other channels.");
                }
            }
        }
    }

    private static void TriangleIndices()
    {
        var map = new TerrainMap(1234);
        VertexPositionTexture[] vertices = TerrainMesh.CreateVertices(map.GetSector(0, 0), 0, 0);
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

    private static void EqualPosition(VertexPositionTexture expected, VertexPositionTexture actual, string context)
    {
        Check(expected.Position == actual.Position, $"{context} has a seam in geometry.");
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
