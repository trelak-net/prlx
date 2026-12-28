// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Spherical wavefront in heliocentric J2000 axes. Times are seconds from the world epoch.</summary>
public static class RadioWave
{
    public const double C = 299792458;
    public static Vec3 Solar(Vec3 position, double seconds) => position - World.Sun(seconds).Position;

    public static double? Arrival(double sent, Vec3 origin, Func<double, Vec3> receiver,
        double limit = World.Duration, double? earliest = null)
    {
        bool Reached(double t) => (t - sent) * C >= (receiver(t) - origin).Length;
        double lo = Math.Max(sent, earliest ?? sent);
        if (lo > limit || !Reached(limit)) return null;
        if (Reached(lo)) return lo;
        // The intercept is unique for subluminal motion. Keep the upper bound on the wave.
        double hi = limit;
        for (int i = 0; i < 80; i++)
        {
            double mid = lo + (hi - lo) * .5;
            if (mid == lo || mid == hi) break;
            if (Reached(mid)) hi = mid;
            else lo = mid;
        }
        return hi;
    }
}

public enum SurveyMode { Single, Watch, Burst, Long }

/// <summary>Start is an absolute acquisition time. Null means start after receipt and setup.</summary>
public sealed record ScienceRequest(string Site, string Target, double? Start = null, double Field = 12,
    int Ev = 0, bool Joint = true, SurveyMode Mode = SurveyMode.Single)
{
    public const string Atlas = "atlas-opt-01";
    public const double Setup = 2, Processing = 1;
    public double Exposure => Mode == SurveyMode.Burst ? .2 : Math.Pow(2, Ev);
    public double Cadence => Mode switch { SurveyMode.Long => 900, SurveyMode.Watch => 60, SurveyMode.Burst => .2, _ => 0 };
    public int Count => Mode switch { SurveyMode.Long => 180 * 96, SurveyMode.Watch => 60, SurveyMode.Burst => 200, _ => 1 };
    public double Retention => Mode switch { SurveyMode.Long => 86400, SurveyMode.Burst => 20, _ => 1800 };
}

public enum ScienceResult
{
    Sent, Accepted, Recorded, Late, Blocked, Canceled, TooLate, Offline, Conflict,
    Full, Coverage, Invalid, Complete, Alert, Preserved, Expired, Missing, CancelSent, FetchSent, LocalBlocked
}

public sealed record SciencePlan(ScienceRequest Request, double Sent, Vec3 Sender, double Command,
    double Start, double Deadline, double Expected, double LastReturn, string? Blocker, ScienceResult Status)
{
    public double End => Start + Request.Exposure;
    public double LastEnd => End + (Request.Count - 1) * Request.Cadence;
    public bool CanSend => Status is ScienceResult.Sent or ScienceResult.Late or ScienceResult.Blocked;
}

public sealed record SciencePlate(int Order, int Sequence, string Site, string Target,
    double Start, double End, Body Observer, Rotation Pose, double Field, int Ev,
    Vec3 Direction, double? Emission, double Sigma, Vec3? Candidate, bool Flash)
{
    public double Epoch => (Start + End) * .5;
    public Vec3 SolarObserver => RadioWave.Solar(Observer.Position, Epoch);
    public double ArcsecPerPixel => 3600 * Field / 2048;
    public bool Local => Site == FlightSession.VehicleId;
}

public sealed record FieldComparison(double Baseline, double Angle, double Sigma, double Residual, double? Range,
    bool CatalogMatch, bool Resolved);

/// <summary>Short optical exposures. All bearings use J2000 axes without aberration.</summary>
public static class ScienceOptics
{
    public const double Arcsec = Frames.Degrees / 3600;
    private static readonly Lazy<Dictionary<string, CatalogBody>> Bodies = new(() =>
        BodyCatalog.All.Where(b => b.CanPoint).GroupBy(b => b.Instrument).ToDictionary(g => g.Key, g => g.First()));
    private static readonly Lazy<Vec3> Reference = new(() => Star.Catalog.First(s => s.Hd == 75732).Direction);

    // Independent generated optical calibration source in the field of 55 Cancri.
    private static readonly Lazy<Vec3> Beacon = new(() =>
        (Reference.Value + Vec3.Back * .05).Unit() * (39.4 * World.Au));

    public static bool Supports(string? id) => id is "55CNC" or "S17" || !string.IsNullOrEmpty(id) && Bodies.Value.ContainsKey(id);
    public static double Angle(Vec3 a, Vec3 b) => Math.Atan2(a.Cross(b).Length, a.Dot(b));
    public static double Projected(Vec3 baseline, Vec3 direction) => baseline.Cross(direction.Unit()).Length;

    public static (Vec3 Direction, double? Emission, double Range) Apparent(string id, Vec3 eye, double time)
    {
        if (id is "S17" or "55CNC")
            return (id == "55CNC" ? Reference.Value : Frames.Equatorial(137.22, -11.63), null, double.PositiveInfinity);
        var body = Bodies.Value[id];
        var observer = RadioWave.Solar(eye, time);
        Vec3 At(double t) => RadioWave.Solar(body.Center(t).Position, t) - observer;
        double t = time;
        Vec3 ray = At(t);
        for (int i = 0; i < 10; i++)
        {
            double previous = t;
            t = time - ray.Length / RadioWave.C;
            if (t < 0)
            {
                // Earlier emission is outside the data window. Mark this sample as geometric.
                var geometric = body.Center(time).Position - eye;
                return (geometric.Unit(), null, geometric.Length);
            }
            ray = At(t);
            if (Math.Abs(previous - t) < 1e-8) break;
        }
        return (ray.Unit(), t, ray.Length);
    }

    // Optical occultation by the primary discs at reception, including Phobos and the Sun.
    public static string? Blocker(string target, Vec3 eye, double time)
    {
        var (ray, _, range) = Apparent(target, eye, time);
        string? blocked = null;
        void Test(string id, Vec3 position, double radius)
        {
            if (id == target) return;
            Vec3 delta = position - eye;
            double along = delta.Dot(ray);
            if (along <= 0 || along - radius >= range) return;
            var offset = delta.Cross(ray);
            double chord = radius * radius - offset.Dot(offset);
            if (chord <= 0) return;
            double entry = along - Math.Sqrt(chord);
            if (entry >= range) return;
            blocked = id;
            range = entry;
        }
        foreach (var b in World.Sites)
            if (b.Spk > 0) Test(b.Id, World.Center(b, time).Position, b.Radius);
        Test(World.Phobos, World.PhobosAt(time).Position, MarsSystem.PhobosRadius);
        Test("sun", World.Sun(time).Position, 696000000);
        return blocked;
    }

    public static bool InField(Rotation pose, Vec3 ray, double field)
    {
        var d = pose.Inverse.Apply(ray);
        double h = -d.Z * Math.Tan(field * .5 * Frames.Degrees);
        return Math.Abs(d.Y) <= h && Math.Abs(d.X) <= h * 16 / 9;
    }

    internal static SciencePlate Capture(int id, int sequence, ScienceRequest request, double start,
        Body observer, bool local, Rotation? pointing = null, bool instant = false)
    {
        double end = instant ? start : start + request.Exposure;
        double mid = (start + end) / 2;
        var (ray, emission, _) = Apparent(request.Target, observer.Position, mid);
        Rotation pose = pointing ?? Frames.Look(ray, TransferPlan.Pole);
        Vec3? candidate = null;
        bool flash = false;
        if (request.Target == "55CNC")
        {
            Vec3 delta = Beacon.Value - RadioWave.Solar(observer.Position, mid);
            if (InField(pose, delta, request.Field))
            {
                candidate = delta.Unit();
                // Generated 200 ms pulse every 30 s at the source. Half-open intervals.
                double phase = (start - delta.Length / RadioWave.C) % 30;
                if (phase < 0) phase += 30;
                flash = phase < .2 || phase + end - start > 30;
            }
        }
        double sigma = Math.Max(request.Site == "camera-01" && !local ? 3 : .1,
            .1 * request.Field * 3600 / 2048 / Math.Sqrt(request.Exposure));
        return new(id, sequence, local ? FlightSession.VehicleId : request.Site, request.Target,
            start, end, observer, pose, request.Field, request.Ev, ray, emission, sigma, candidate, flash);
    }

    // Both the point picker and the automatic comparison call the same fit.
    // Residuals use differential catalog motion. The distance assumes a stationary source.
    public static FieldComparison? Compare(SciencePlate a, SciencePlate b, bool candidate = false)
    {
        if (a.Target != b.Target || (candidate && (a.Candidate == null || b.Candidate == null))) return null;
        Vec3 u = candidate ? a.Candidate!.Value : a.Direction;
        Vec3 v = candidate ? b.Candidate!.Value : b.Direction;
        if (!InField(a.Pose, u, a.Field) || !InField(b.Pose, v, b.Field)) return null;
        double angle = Angle(u, v);
        double baseline = Projected(b.SolarObserver - a.SolarObserver, u);
        double sigma = Math.Sqrt(a.Sigma * a.Sigma + b.Sigma * b.Sigma);
        Vec3 expected = Apparent(b.Target, b.Observer.Position, b.Epoch).Direction -
            Apparent(a.Target, a.Observer.Position, a.Epoch).Direction;
        double residual = (v - u - expected).Length / Arcsec;
        bool resolved = angle > 3 * sigma * Arcsec;
        bool match = residual <= 3 * sigma && Angle(u, a.Direction) <= 3 * a.Sigma * Arcsec;
        return new(baseline, angle / Arcsec, sigma, residual,
            resolved && angle < .05 && baseline > 0 ? baseline / angle : null, match, resolved);
    }
}
