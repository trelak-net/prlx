// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private void RestoreScience(ScienceState? saved)
    {
        if (saved == null) return;
        static InvalidDataException Invalid() => new("Invalid observatory archive.");
        if (saved.Version != 1 || saved.Orders.Length > MaxOrders || saved.Reports.Length > 5000 ||
            saved.Tasks.Length > 2000 || saved.Downlinks.Length > 2000) throw Invalid();
        bool HasOrder(int id) => id > 0 && id <= saved.Orders.Length;
        bool Address(int id, int index) => HasOrder(id) && index >= 0 && index < saved.Orders[id - 1].Plan.Request.Count;
        static bool Unit(Vec3 v) => Math.Abs(v.Length - 1) < 1e-8;
        static bool Metadata(string s) => s.Length <= 180 * 96 && s.All(c => c is '-' or '.' or '*');
        bool Plate(SciencePlate p, int id) => p.Order == id && p.Start >= 0 && p.Start <= p.End && p.End <= World.Duration &&
            p.Epoch <= Seconds + 1e-7 && (p.Emission == null || p.Emission >= 0 && p.Emission <= p.Epoch) &&
            p.Ev is >= -3 and <= 3 && p.Field is >= .01 and <= 95 && p.Sigma is > 0 and < 1000 &&
            Frames.Valid(p.Observer) && Math.Abs(p.Pose.Norm - 1) < 1e-8 && Unit(p.Direction) &&
            (p.Candidate == null || Unit(p.Candidate.Value)) && ScienceOptics.Supports(p.Target) &&
            (id == 0 ? p.Local && p.Sequence is >= 1 and <= 500 :
            Address(id, p.Sequence) && saved.Orders[id - 1].Plan.Request is var req && p.Target == req.Target &&
            (p.Local || p.Site == req.Site));

        int n = 0;
        foreach (var o in saved.Orders)
        {
            n++;
            if (o == null || !Valid(o.Plan.Request) || o.Plan.Sent < 0 || o.Plan.Sent > Seconds ||
                o.Plan.Command < o.Plan.Sent || o.Plan.Command > World.Duration || !double.IsFinite(o.Plan.Sender.Length) ||
                o.Plan.Start < o.Plan.Sent || o.Plan.LastEnd > World.Duration - ScienceRequest.Processing ||
                !o.Plan.CanSend || o.Plan.LastReturn > World.Duration || o.Plan.Expected < o.Plan.End ||
                !Metadata(o.Metadata) || o.Metadata.Length > o.Plan.Request.Count ||
                o.Stop is < 0 || o.Stop > o.Plan.Request.Count || o.Trigger is < 0 || o.Trigger >= o.Metadata.Length ||
                o.Buffer.Length > 102 || o.Protected.Length > MaxFetches + 3 ||
                o.Buffer.Concat(o.Protected).Any(p => p == null || !Plate(p, n) || p.Local)) throw Invalid();
        }
        if (saved.Orders.Count(o => o.Reserved) + _log.Length > 512) throw Invalid();

        double last = Seconds;
        foreach (var t in saved.Tasks)
        {
            if (t == null || !Address(t.Id, t.Sequence) || !Enum.IsDefined(t.Action) || t.When < last ||
                t.When > World.Duration || t.Sender is { } pos && !double.IsFinite(pos.Length)) throw Invalid();
            last = t.When;
        }
        foreach (var t in saved.Downlinks)
            if (t == null || !Address(t.Id, t.Sequence) || !Enum.IsDefined(t.Result) || t.Sent is < 0 or > World.Duration ||
                !double.IsFinite(t.Origin.Length) || !Metadata(t.Metadata) ||
                t.Plate != null && !Plate(t.Plate, t.Id)) throw Invalid();
        foreach (var r in saved.Reports)
            if (r == null || !(r.Order == 0 && r.Plate is { Local: true } || Address(r.Order, r.Sequence)) ||
                !Enum.IsDefined(r.Result) || r.Tick < 0 || r.Tick > Tick || r.Sent < 0 || r.Received < r.Sent ||
                Math.Abs(r.Received * Rate - r.Tick) > 1.00001 || !Metadata(r.Metadata) ||
                r.Plate != null && (!Plate(r.Plate, r.Order) || r.Plate.End > r.Sent + 1e-7)) throw Invalid();
        for (int id = 1; id <= saved.Orders.Length; id++)
        {
            if (saved.Reports.Count(r => r.Order == id && r.Result == ScienceResult.Sent) != 1 ||
                saved.Reports.Count(r => r.Order == id && r.Result == ScienceResult.FetchSent) > MaxFetches ||
                saved.Reports.Count(r => r.Order == id && r.Result == ScienceResult.CancelSent) > 1)
                throw Invalid();
        }
        _science = saved;
    }
}
