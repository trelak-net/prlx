// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Repeatable camera path over the Atlas crop. Distances are in metres.</summary>
public readonly record struct AtlasTrack(double East, double South, double Clearance, double PitchDegrees, double YawDegrees = 0)
{
    public const int Duration = 40;
    public double MapDistance => Math.Max(Math.Abs(East), Math.Abs(South));
    private static readonly double[] Levels = [5000000, 100000, 10000, 1000, 20];
    private static readonly double[] Angles = [90, 85, 55, 28, 12];

    public static AtlasTrack At(double seconds)
    {
        double progress = Math.Clamp(seconds, 0, 32) / 8;
        int i = Math.Min((int)progress, 3);
        double f = progress - i;
        f *= f * (3 - 2 * f);
        double clearance = Levels[i] * Math.Pow(Levels[i + 1] / Levels[i], f);
        double pitch = Angles[i] + (Angles[i + 1] - Angles[i]) * f;
        return new(0, Math.Clamp((36 - seconds) * 36, -144, 144), clearance, pitch);
    }

    /// <summary>Cross the entire NAC crop from the southwest to the northeast.</summary>
    public static AtlasTrack Ridge(double seconds)
    {
        double south = 2100 - 4200 * Math.Clamp(seconds, 0, Duration) / Duration;
        const double frequency = Math.PI / 1024;
        var (sin, cos) = Math.SinCos(frequency * south);
        double east = -0.37 * south + 96 * sin;
        // The camera looks along -Z. Positive yaw turns it towards the west.
        double yaw = Math.Atan(-0.37 + 96 * frequency * cos) * AtlasSurface.Degrees;
        double clearance = double.Hypot(20, 0.22 * south);
        return new(east, south, clearance, 14, yaw);
    }
}
