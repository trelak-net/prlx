// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed record ReceivedImage(string Instrument, string Target, Vec3 Eye, Rotation Pose,
    long Acquisition, long Receipt);

/// <summary>One outstanding optical request. Only delivered frames are visible to the client.</summary>
public sealed class ImageReceiver
{
    private const double LightSpeed = 299792458;
    private ReceivedImage? _exposure;
    private long _transmit;
    private Vec3 _transmitter;
    public ReceivedImage? Last { get; private set; }
    public bool Pending => _exposure != null;

    private static Vec3 Mount(double seconds)
    {
        var station = EarthStations.At(EarthStations.A, seconds);
        return station.Position + station.Attitude.Apply(-Vec3.Up * 120);
    }

    // The flight origin moves with Earth. Compare signal endpoints in solar J2000.
    private static Vec3 Heliocentric(Vec3 position, double seconds) => position - World.Sun(seconds).Position;

    private static Vec3 Atlas(double seconds) => Heliocentric(Mount(seconds), seconds);

    private static long FirstArrival(long lo, long hi, Func<long, bool> reached)
    {
        while (lo < hi)
        {
            long mid = lo + (hi - lo) / 2;
            if (reached(mid)) hi = mid;
            else lo = mid + 1;
        }
        return lo;
    }

    public bool RequestAtlas(FlightSession flight)
    {
        if (Pending || flight.FarSide || flight.Failed || flight.EndOfData) return false;
        int rate = flight.Rate;
        long end = World.Duration * (long)rate;
        var sender = Heliocentric(flight.Ship.Position, flight.Seconds);
        bool Reached(long t) => (t - flight.Tick) * LightSpeed / rate >=
            (Atlas(t / (double)rate) - sender).Length;
        if (!Reached(end)) return false;
        long command = FirstArrival(flight.Tick, end, Reached);
        // Two seconds to slew, one second to expose, one second to process.
        long acquisition = command + 3 * rate;
        if (acquisition + rate >= end) return false;
        var eye = Mount(acquisition / (double)rate);
        var pose = Frames.Look(-eye, EarthStations.At(EarthStations.A, acquisition / (double)rate).Velocity);
        _exposure = new("Atlas A · OPT-01", "earth", eye, pose, acquisition, 0);
        // The image retains its geocentric exposure pose. The signal leaves one second later.
        _transmit = acquisition + rate;
        _transmitter = Atlas(_transmit / (double)rate);
        return true;
    }

    // Sample the same motion segment on copies only when a fast step spans delivery.
    public void Update(FlightSession flight, FlightSession? before, Command pilot = default)
    {
        if (_exposure is not { } image || flight.Tick < _transmit || flight.FarSide) return;
        bool Reached(FlightSession f) => (f.Tick - _transmit) * LightSpeed / f.Rate >=
            (Heliocentric(f.Ship.Position, f.Seconds) - _transmitter).Length;
        if (!Reached(flight)) return;
        long receipt = flight.Tick;
        if (before != null && !before.FarSide && before.Tick + 1 < flight.Tick)
        {
            receipt = FirstArrival(Math.Max(_transmit, before.Tick + 1), flight.Tick, t =>
            {
                var sample = before.CopyForPlanning();
                sample.Advance(t - sample.Tick, pilot);
                return Reached(sample);
            });
        }
        Last = image with { Receipt = receipt };
        _exposure = null;
    }
}
