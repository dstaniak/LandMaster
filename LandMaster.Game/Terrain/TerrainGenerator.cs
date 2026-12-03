using System;

namespace LandMaster.Terrain;

/// <summary>Samples normalized heights from global coordinates in voxel units.</summary>
internal sealed class TerrainGenerator
{
    private const int OctaveCount = 6;
    private const double InitialWavelength = TerrainSector.Size * 2.0;

    private readonly Octave[] _octaves = new Octave[OctaveCount];
    private readonly double _amplitudeSum;

    public TerrainGenerator(int seed)
    {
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
