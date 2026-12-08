using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LandMaster.Graphics;
using LandMaster.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LandMaster.Tests;

/// <summary>Opt-in GPU regressions against the compiled moisture effect.</summary>
internal sealed class MoistureSimulationTests : Game
{
    private const int Size = TerrainSector.Size;
    private readonly GraphicsDeviceManager _graphics;
    private readonly List<RenderTarget2D> _createdTextures = [];
    private int _failures;

    private MoistureSimulationTests()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 128,
            PreferredBackBufferHeight = 128,
            PreferMultiSampling = false,
            SynchronizeWithVerticalRetrace = false
        };
        Content.RootDirectory = FindContentDirectory();
        Window.Title = "LandMaster moisture GPU tests";
    }

    public static int RunCases()
    {
        try
        {
            using var game = new MoistureSimulationTests();
            game.Run();
            return game._failures;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"FAIL GPU test initialization: {exception}");
            return 1;
        }
    }

    protected override void LoadContent()
    {
        Effect effect = Content.Load<Effect>("Effects/MoistureFlow");
        var cases = new (string Name, Action<MoistureSimulation> Run)[]
        {
            ("High sends one unit to each of three lower neighbors and becomes Light", ThreeLowerNeighbors),
            ("Full receivers are skipped without consuming the sender's budget", SkipFullReceivers),
            ("Dry cells stop and scarce moisture follows direction order", DryAndDirectionOrder),
            ("Contending senders cannot overfill a nearly full receiver", ReceiverContention),
            ("Received moisture waits until the next tick before flowing onward", NoCascade),
            ("Outgoing moisture does not reopen receiver capacity in the same tick", FixedReceiverCapacity),
            ("Transfers cross all sector seams, including negative diagonal corners", SectorSeams),
            ("Missing outer neighbors cannot receive or create moisture", ClosedBoundary),
            ("Successive ticks conserve moisture throughout a dense sector grid", DenseConservation),
            ("Eviction freezes changed moisture and reactivation restores it", EvictionSnapshot)
        };

        foreach (var test in cases)
        {
            try
            {
                using var simulation = new MoistureSimulation(GraphicsDevice, effect);
                test.Run(simulation);
                Console.WriteLine($"PASS GPU {test.Name}");
            }
            catch (Exception exception)
            {
                _failures++;
                Console.Error.WriteLine($"FAIL GPU {test.Name}: {exception.Message}");
            }
            finally
            {
                GraphicsDevice.SetRenderTarget(null);
                foreach (RenderTarget2D texture in _createdTextures)
                {
                    texture.Dispose();
                }

                _createdTextures.Clear();
            }
        }

        Console.WriteLine($"{cases.Length - _failures}/{cases.Length} GPU cases passed.");
        Exit();
    }

    private void ThreeLowerNeighbors(MoistureSimulation simulation)
    {
        var sectors = CreateSectors(Point.Zero);
        SetTile(sectors, Point.Zero, 20, 20, 5, 0b00000111);
        var result = StepAndCheck(simulation, sectors);
        Expect(result, Point.Zero, 20, 20, 2);
        Expect(result, Point.Zero, 19, 19, 1);
        Expect(result, Point.Zero, 20, 19, 1);
        Expect(result, Point.Zero, 21, 19, 1);
    }

    private void SkipFullReceivers(MoistureSimulation simulation)
    {
        var sectors = CreateSectors(Point.Zero);
        SetTile(sectors, Point.Zero, 20, 20, 2, 0b00000111);
        SetTile(sectors, Point.Zero, 19, 19, 7, 0);
        var result = StepAndCheck(simulation, sectors);
        Expect(result, Point.Zero, 20, 20, 0);
        Expect(result, Point.Zero, 19, 19, 7);
        Expect(result, Point.Zero, 20, 19, 1);
        Expect(result, Point.Zero, 21, 19, 1);
    }

    private void DryAndDirectionOrder(MoistureSimulation simulation)
    {
        var sectors = CreateSectors(Point.Zero);
        SetTile(sectors, Point.Zero, 10, 10, 0, byte.MaxValue);
        SetTile(sectors, Point.Zero, 20, 20, 2, 0b10010010);
        var result = StepAndCheck(simulation, sectors);
        Expect(result, Point.Zero, 10, 10, 0);
        Expect(result, Point.Zero, 20, 20, 0);
        Expect(result, Point.Zero, 20, 19, 1);
        Expect(result, Point.Zero, 21, 20, 1);
        Expect(result, Point.Zero, 21, 21, 0);
    }

    private void ReceiverContention(MoistureSimulation simulation)
    {
        var sectors = CreateSectors(Point.Zero);
        SetTile(sectors, Point.Zero, 20, 20, 6, 0);
        for (int direction = 0; direction < 8; direction++)
        {
            Point offset = TerrainSector.GetFlowDirection(direction);
            SetTile(sectors, Point.Zero, 20 - offset.X, 20 - offset.Y, 1, (byte)(1 << direction));
        }

        var result = StepAndCheck(simulation, sectors);
        Expect(result, Point.Zero, 20, 20, 7);
        for (int direction = 0; direction < 8; direction++)
        {
            Point offset = TerrainSector.GetFlowDirection(direction);
            Expect(result, Point.Zero, 20 - offset.X, 20 - offset.Y, direction == 0 ? (byte)0 : (byte)1);
        }
    }

    private void NoCascade(MoistureSimulation simulation)
    {
        var sectors = CreateSectors(Point.Zero);
        SetTile(sectors, Point.Zero, 20, 20, 1, 0b00010000);
        SetTile(sectors, Point.Zero, 21, 20, 0, 0b01000000);
        var first = StepAndCheck(simulation, sectors);
        Expect(first, Point.Zero, 20, 20, 0);
        Expect(first, Point.Zero, 21, 20, 1);
        Expect(first, Point.Zero, 21, 21, 0);

        var second = StepAndCheck(simulation, sectors);
        Expect(second, Point.Zero, 21, 20, 0);
        Expect(second, Point.Zero, 21, 21, 1);
    }

    private void FixedReceiverCapacity(MoistureSimulation simulation)
    {
        var sectors = CreateSectors(Point.Zero);
        SetTile(sectors, Point.Zero, 20, 20, 7, 0b00000001);
        SetTile(sectors, Point.Zero, 19, 20, 1, 0b00010000);
        var first = StepAndCheck(simulation, sectors);
        Expect(first, Point.Zero, 19, 19, 1);
        Expect(first, Point.Zero, 20, 20, 6);
        Expect(first, Point.Zero, 19, 20, 1);

        var second = StepAndCheck(simulation, sectors);
        Expect(second, Point.Zero, 19, 19, 2);
        Expect(second, Point.Zero, 20, 20, 6);
        Expect(second, Point.Zero, 19, 20, 0);
    }

    private void SectorSeams(MoistureSimulation simulation)
    {
        foreach (Point source in new[] { Point.Zero, new Point(-1, -1) })
        {
            for (int direction = 0; direction < 8; direction++)
            {
                Point offset = TerrainSector.GetFlowDirection(direction);
                Point destination = source + offset;
                var sectors = CreateSectors(source, destination);
                CheckSeam(simulation, sectors, source, direction);
            }
        }

        // The distant anchor puts -1/0 on an 8-sector block boundary.
        // Diagonal transfers cross the corner shared by four blocks, even
        // when the two intervening orthogonal sectors are absent.
        var anchor = new Point(-8, -8);
        foreach (int direction in new[] { 4, 6, 7, 0 })
        {
            Point source = direction == 0 ? Point.Zero : new Point(-1, -1);
            Point destination = source + TerrainSector.GetFlowDirection(direction);
            Point[][] orders =
            [
                [anchor, source, destination],
                [destination, anchor, source],
                [source, destination, anchor]
            ];
            foreach (Point[] order in orders)
            {
                var sectors = CreateSectors(order);
                SetTile(sectors, anchor, 4, 4, 5, 0);
                CheckSeam(simulation, sectors, source, direction);
                Expect(ReadAll(sectors), anchor, 4, 4, 5);
            }
        }
    }

    private static void CheckSeam(MoistureSimulation simulation,
        IReadOnlyDictionary<Point, RenderTarget2D> sectors, Point source, int direction)
    {
        Point offset = TerrainSector.GetFlowDirection(direction);
        Point destination = source + offset;
        int x = offset.X < 0 ? 0 : offset.X > 0 ? Size - 1 : Size / 2;
        int y = offset.Y < 0 ? 0 : offset.Y > 0 ? Size - 1 : Size / 2;
        int targetX = offset.X < 0 ? Size - 1 : offset.X > 0 ? 0 : x;
        int targetY = offset.Y < 0 ? Size - 1 : offset.Y > 0 ? 0 : y;
        SetTile(sectors, source, x, y, 1, (byte)(1 << direction));
        var result = StepAndCheck(simulation, sectors);
        Expect(result, source, x, y, 0);
        Expect(result, destination, targetX, targetY, 1);
    }

    private void ClosedBoundary(MoistureSimulation simulation)
    {
        var position = new Point(-1, -1);
        var sectors = CreateSectors(position);
        SetTile(sectors, position, 0, 0, 2, 0b00001011);
        SetTile(sectors, position, Size - 1, Size - 1, 3, 0b11010000);
        var result = StepAndCheck(simulation, sectors);
        Expect(result, position, 0, 0, 2);
        Expect(result, position, Size - 1, Size - 1, 3);
        Check(sectors.Count == 1, "A step must not create missing neighbors.");
    }

    private void DenseConservation(MoistureSimulation simulation)
    {
        var sectors = CreateSectors(new Point(-1, -1), new Point(0, -1), new Point(-1, 0), Point.Zero);
        var random = new Random(12345);
        foreach (RenderTarget2D texture in sectors.Values)
        {
            var pixels = new Color[Size * Size];
            for (int index = 0; index < pixels.Length; index++)
            {
                byte level = (byte)random.Next(8);
                pixels[index] = new Color((byte)random.Next(256), level, level, (byte)(7 - level));
            }

            texture.SetData(pixels);
        }

        for (int tick = 0; tick < 3; tick++)
        {
            StepAndCheck(simulation, sectors);
        }
    }

    private void EvictionSnapshot(MoistureSimulation simulation)
    {
        var generator = new TerrainGenerator(42);
        using var moisture = new SectorMoisture(GraphicsDevice);
        var positions = new[] { new Point(0, 0), new Point(0, 1), new Point(0, 2) };
        foreach (Point position in positions)
        {
            moisture.Activate(position, new TerrainSector(position.X, position.Y, generator));
        }

        var original = ReadAll(moisture.Textures);
        moisture.Step(simulation);
        var saved = ReadAll(moisture.Textures);
        bool changed = positions.Any(position => !original[position].SequenceEqual(saved[position]));
        Check(changed, "The eviction fixture must contain moisture that actually moved.");
        Check(Total(original) == Total(saved), "The snapshot step must conserve moisture.");

        for (int visit = 0; visit < 2; visit++)
        {
            foreach (Point position in positions)
            {
                moisture.Deactivate(position, new TerrainSector(position.X, position.Y, generator));
            }

            Check(moisture.Textures.Count == 0, "Inactive sectors must release their GPU textures.");
            moisture.Step(simulation);
            foreach (Point position in positions)
            {
                moisture.Activate(position, new TerrainSector(position.X, position.Y, generator));
            }

            var restored = ReadAll(moisture.Textures);
            foreach (Point position in positions)
            {
                Check(saved[position].SequenceEqual(restored[position]),
                    $"Reactivation changed frozen moisture in sector {position}.");
            }
        }
    }

    private Dictionary<Point, RenderTarget2D> CreateSectors(params Point[] positions)
    {
        var sectors = new Dictionary<Point, RenderTarget2D>();
        var pixels = new Color[Size * Size];
        Array.Fill(pixels, new Color((byte)0, (byte)0, (byte)0, (byte)7));
        foreach (Point position in positions)
        {
            var texture = new RenderTarget2D(GraphicsDevice, Size, Size, false,
                SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _createdTextures.Add(texture);
            texture.SetData(pixels);
            sectors.Add(position, texture);
        }

        return sectors;
    }

    private static void SetTile(IReadOnlyDictionary<Point, RenderTarget2D> sectors,
        Point position, int x, int y, byte level, byte downhillMask)
    {
        RenderTarget2D texture = sectors[position];
        var pixels = new Color[Size * Size];
        texture.GetData(pixels);
        pixels[y * Size + x] = new Color(downhillMask, level, level, (byte)(7 - level));
        texture.SetData(pixels);
    }

    private static Dictionary<Point, Color[]> StepAndCheck(MoistureSimulation simulation,
        IReadOnlyDictionary<Point, RenderTarget2D> sectors)
    {
        var previous = ReadAll(sectors);
        simulation.Step(sectors);
        var next = ReadAll(sectors);
        Check(Total(previous) == Total(next), "A step created or destroyed moisture.");
        foreach (Point position in previous.Keys)
        {
            for (int index = 0; index < previous[position].Length; index++)
            {
                Color pixel = next[position][index];
                Check(pixel.R == previous[position][index].R, "A step changed the static downhill mask.");
                Check(pixel.G <= 7, "Moisture left the range Dry through Full.");
                Check(pixel.B == pixel.G && pixel.A == 7 - pixel.G,
                    "The next tick must start with budgets matching the new moisture level.");
            }
        }

        return next;
    }

    private static Dictionary<Point, Color[]> ReadAll(IReadOnlyDictionary<Point, RenderTarget2D> sectors)
    {
        var result = new Dictionary<Point, Color[]>();
        foreach (var sector in sectors)
        {
            var pixels = new Color[Size * Size];
            sector.Value.GetData(pixels);
            result.Add(sector.Key, pixels);
        }

        return result;
    }

    private static int Total(IReadOnlyDictionary<Point, Color[]> sectors)
    {
        return sectors.Values.Sum(pixels => pixels.Sum(pixel => pixel.G));
    }

    private static void Expect(IReadOnlyDictionary<Point, Color[]> sectors,
        Point position, int x, int y, byte expected)
    {
        byte actual = sectors[position][y * Size + x].G;
        Check(actual == expected,
            $"Sector {position}, tile ({x}, {y}): expected moisture {expected}, got {actual}.");
    }

    private static string FindContentDirectory()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            if (!File.Exists(Path.Combine(directory.FullName, "LandMaster.slnx")))
            {
                continue;
            }

            string desktop = Path.Combine(directory.FullName, "LandMaster.Desktop", "bin");
            string? effect = new[] { "Release", "Debug" }
                .Select(configuration => Path.Combine(desktop, configuration,
                    "net10.0", "Content", "Effects", "MoistureFlow.xnb"))
                .Where(File.Exists)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
            if (effect != null)
            {
                return Directory.GetParent(Path.GetDirectoryName(effect)!)!.FullName;
            }

            break;
        }

        throw new FileNotFoundException(
            "Build LandMaster.slnx first, then run LandMaster.Tests with --gpu to load Effects/MoistureFlow.xnb.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
