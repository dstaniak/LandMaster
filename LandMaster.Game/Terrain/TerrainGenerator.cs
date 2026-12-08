using System;
using System.Collections.Generic;

namespace LandMaster.Terrain;

/// <summary>Samples repeatable terrain data from global coordinates in voxel units.</summary>
internal sealed class TerrainGenerator
{
    private const int OctaveCount = 6;
    private const int SubsoilCount = 3;
    private const int RegionSize = TerrainSector.Size * SubsoilCount;
    private const int PuddlesPerZone = 2;
    private const int PuddleMargin = 21;
    private const int PuddleCandidateCount = 32;
    private const double InitialWavelength = TerrainSector.Size * 2.0;

    private readonly Octave[] _octaves = new Octave[OctaveCount];
    private readonly double _amplitudeSum;
    private readonly int _seed;
    private readonly TerrainSector.SubsoilKind[] _subsoilKinds =
    [
        TerrainSector.SubsoilKind.Sand,
        TerrainSector.SubsoilKind.Clay,
        TerrainSector.SubsoilKind.Soil
    ];

    public TerrainGenerator(int seed)
    {
        _seed = seed;
        var random = new Random(seed);
        double amplitude = 1.0;
        double wavelength = InitialWavelength;

        for (int index = 0; index < _octaves.Length; index++)
        {
            double angle = random.NextDouble() * Math.Tau;
            double wavelengthX = wavelength * (0.85 + random.NextDouble() * 0.3);
            double wavelengthY = wavelength * (0.85 + random.NextDouble() * 0.3);

            _octaves[index] = new Octave(
                Math.Cos(angle), Math.Sin(angle),
                Math.Tau / wavelengthX, Math.Tau / wavelengthY,
                random.NextDouble() * Math.Tau, random.NextDouble() * Math.Tau,
                amplitude);

            _amplitudeSum += amplitude;
            amplitude *= 0.5;
            wavelength *= 0.5;
        }

        // Surface variation must not consume any of the height generator's draws.
        random.Shuffle(_subsoilKinds);
    }

    /// <summary>
    /// Synchronously supplies a sector's tiles, including shared right/bottom samples.
    /// The callback receives sector-local coordinates and is not retained.
    /// </summary>
    public void GenerateTiles(int originX, int originY, Action<int, int, TerrainSector.TerrainTile> storeTile)
    {
        ArgumentNullException.ThrowIfNull(storeTile);

        int rowSize = TerrainSector.Size + 1;
        var regionPuddles = new Dictionary<(int X, int Y), Puddle[]>();

        for (int y = 0; y < rowSize; y++)
        {
            for (int x = 0; x < rowSize; x++)
            {
                int worldX = checked(originX + x);
                int worldY = checked(originY + y);
                int regionX = GetRegionCoordinate(worldX);
                int regionY = GetRegionCoordinate(worldY);
                int localX = (int)(worldX - (long)regionX * RegionSize);
                int localY = (int)(worldY - (long)regionY * RegionSize);
                int zone = localX / TerrainSector.Size;

                if (!regionPuddles.TryGetValue((regionX, regionY), out Puddle[]? puddles))
                {
                    puddles = CreatePuddles(regionX, regionY);
                    regionPuddles.Add((regionX, regionY), puddles);
                }

                TerrainSector.Moisture first = puddles[zone * PuddlesPerZone].Sample(localX, localY);
                TerrainSector.Moisture second = puddles[zone * PuddlesPerZone + 1].Sample(localX, localY);
                var moisture = (TerrainSector.Moisture)Math.Max((int)first, (int)second);
                storeTile(x, y, new TerrainSector.TerrainTile(
                    GetHeight(worldX, worldY), moisture, _subsoilKinds[zone]));
            }
        }
    }

    public float GetHeight(int worldX, int worldY)
    {
        double height = 0.0;
        foreach (Octave octave in _octaves)
        {
            height += octave.Sample(worldX, worldY);
        }

        // All sectors share this range; local normalization would create seams.
        return (float)Math.Clamp(0.5 + height / (2.0 * _amplitudeSum), 0.0, 1.0);
    }

    private Puddle[] CreatePuddles(int regionX, int regionY)
    {
        // Unlike HashCode.Combine, this hash is stable between process runs.
        int seed = unchecked(_seed ^ regionX * 73856093 ^ regionY * 19349663);
        var random = new Random(seed);
        var puddles = new Puddle[SubsoilCount * PuddlesPerZone];
        long originX = (long)regionX * RegionSize;
        long originY = (long)regionY * RegionSize;

        for (int zone = 0; zone < SubsoilCount; zone++)
        {
            var candidates = new (int X, int Y, float Height)[PuddleCandidateCount];
            int lowest = 0;
            for (int index = 0; index < candidates.Length; index++)
            {
                int x = zone * TerrainSector.Size + random.Next(PuddleMargin, TerrainSector.Size - PuddleMargin);
                // Stratified Y positions guarantee widely separated candidates.
                int y = PuddleMargin + index * (RegionSize - 2 * PuddleMargin) / candidates.Length;
                y += random.Next(4);
                int worldX = (int)Math.Clamp(originX + x, int.MinValue, int.MaxValue);
                int worldY = (int)Math.Clamp(originY + y, int.MinValue, int.MaxValue);
                candidates[index] = (x, y, GetHeight(worldX, worldY));
                if (candidates[index].Height < candidates[lowest].Height)
                {
                    lowest = index;
                }
            }

            (int lowX, int lowY, _) = candidates[lowest];
            int highest = -1;
            for (int index = 0; index < candidates.Length; index++)
            {
                (int x, int y, float height) = candidates[index];
                int distanceSquared = (x - lowX) * (x - lowX) + (y - lowY) * (y - lowY);
                bool separated = distanceSquared > 4 * PuddleMargin * PuddleMargin;
                if (separated && (highest < 0 || height > candidates[highest].Height))
                {
                    highest = index;
                }
            }

            (int highX, int highY, _) = candidates[highest];
            puddles[zone * PuddlesPerZone] = new Puddle(lowX, lowY, random.Next(12, PuddleMargin));
            puddles[zone * PuddlesPerZone + 1] = new Puddle(highX, highY, random.Next(12, PuddleMargin));
        }

        return puddles;
    }

    private static int GetRegionCoordinate(int worldCoordinate)
    {
        int region = Math.DivRem(worldCoordinate, RegionSize, out int remainder);
        return remainder < 0 ? region - 1 : region;
    }

    /// <summary>A circular moisture gradient in region-local voxel coordinates.</summary>
    private readonly record struct Puddle(int CenterX, int CenterY, float Radius)
    {
        public TerrainSector.Moisture Sample(int x, int y)
        {
            float dx = x - CenterX;
            float dy = y - CenterY;
            float distanceSquared = dx * dx + dy * dy;
            if (distanceSquared >= Radius * Radius)
            {
                return TerrainSector.Moisture.Dry;
            }

            float moisture = 1f - MathF.Sqrt(distanceSquared) / Radius;
            return (TerrainSector.Moisture)MathF.Round(moisture * (int)TerrainSector.Moisture.Full);
        }
    }

    private readonly record struct Octave(
        double AxisX, double AxisY,
        double FrequencyX, double FrequencyY,
        double PhaseX, double PhaseY,
        double Amplitude)
    {
        public double Sample(int worldX, int worldY)
        {
            double rotatedX = worldX * AxisX + worldY * AxisY;
            double rotatedY = worldY * AxisX - worldX * AxisY;

            // Crossing two waves creates hills and basins instead of stripes.
            return Amplitude *
                Math.Sin(rotatedX * FrequencyX + PhaseX) *
                Math.Sin(rotatedY * FrequencyY + PhaseY);
        }
    }
}
