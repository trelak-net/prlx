// SPDX-License-Identifier: MIT
using Prlx.Simulation;
using Rotation = Prlx.Simulation.Rotation;

namespace Prlx.Game;

internal sealed class ResearchDesk(FlightSession flight, ScienceRequest draft)
{
    internal int Tab, Row, Order = flight.ScienceOrders, Sequence, Left, Right;
    internal bool Candidate, Blink, Assisted;
    internal bool ShowB => Blink && Godot.Time.GetTicksMsec() % 1200 >= 600 && B != null;
    internal SciencePlan Preview = flight.PreviewScience(draft);
    internal ScienceRequest Request => Preview.Request;
    internal readonly ScienceReport[] Images = flight.ScienceReports.Where(r => r.Plate != null).ToArray();
    internal SciencePlan? Selected => Order > 0 ? flight.ScienceOrder(Order) : null;
    internal IEnumerable<ScienceReport> History => flight.ScienceReports.Where(r => r.Order == Order);
    internal SciencePlate? A => Images.Length == 0 ? null : Images[Left].Plate;
    internal SciencePlate? B => Images.Length < 2 ? null : Images[Right].Plate;
    internal FieldComparison? Fit => A == null || B == null || Left == Right ? null : ScienceOptics.Compare(A, B, Candidate);

    internal void Pair()
    {
        Right = Math.Max(0, Images.Length - 1);
        Left = Math.Max(0, Right - 1);
        if (Images.Length < 2) return;
        int other = Array.FindLastIndex(Images, Right - 1, r => r.Plate!.Target == B!.Target && r.Plate.Site != B.Site);
        if (other >= 0) Left = other;
    }
}

public partial class SessionScene
{
    internal ResearchDesk Desk => Top.Research!;
    internal bool ScopeCentered => Top.Manual == null;
    internal int ScopeEv => Top.Ev;
    internal bool ScopeLive => Top.Tracking;
    internal Rotation ScopePose => Top.Manual ?? Frames.Look(Flight.Bearing(Article), TransferPlan.Pole);
    internal bool TargetInField => ScienceOptics.InField(ScopePose, Flight.Bearing(Article), ScopeField);
    private long? _waitUntil;

    private void PanScope(string id)
    {
        Vec3 turn = id switch
        {
            "scope.left" => Vec3.Up,
            "scope.right" => -Vec3.Up,
            "scope.up" => Vec3.Right,
            _ => -Vec3.Right
        };
        Top.Manual = (ScopePose * Prlx.Simulation.Rotation.FromRadians(turn * (ScopeField * Frames.Degrees / 12))).Unit();
        Notice = null;
    }

    private void TrackNext()
    {
        var visible = View.ScopeTargets.Select(x => x.Id).ToArray();
        if (visible.Length == 0) { Notice = "SCI_EMPTY"; return; }
        int index = (Array.IndexOf(visible, Article) + 1) % visible.Length;
        TrackTarget(visible[index]);
    }

    internal void TrackTarget(string target)
    {
        int index = Array.FindIndex(Articles, id => (BodyCatalog.Find(id)?.Instrument ?? id) == target);
        if (index < 0)
        {
            index = Articles.Length;
            Top.Targets = [.. Articles, target];
        }
        SelectArticle(index);
    }

    private void OpenScience()
    {
        var draft = new ScienceRequest(ScienceRequest.Atlas, Article, Field: ScopeField, Ev: ScopeEv);
        var desk = new ResearchDesk(Flight, draft);
        desk.Pair();
        Open(Screen.Science);
        Top.Research = desk;
    }

    internal void ScienceRow(int row, int delta = 0)
    {
        var d = Desk;
        d.Row = row;
        Notice = null;
        if (delta == 0) return;
        int Cycle(int current, int count) => ((current + delta) % count + count) % count;
        if (d.Tab == 2)
        {
            d.Assisted = false;
            if (row == 2) d.Candidate = !d.Candidate;
            if (d.Images.Length == 0) return;
            if (row == 0) d.Left = Cycle(d.Left, d.Images.Length);
            if (row == 1) d.Right = Cycle(d.Right, d.Images.Length);
            return;
        }
        if (d.Tab == 1)
        {
            if (d.Selected != null) d.Sequence = Cycle(d.Sequence, d.Selected.Request.Count);
            return;
        }
        var sites = Flight.ObservingSites.ToList();
        var request = d.Request;
        double[] delays = [0, 1, 10, 60, 300, 900, 1800, 3600, 21600, 86400];
        double delay = delays[Cycle(Math.Max(0, Array.IndexOf(delays, (request.Start ?? Flight.Seconds) - Flight.Seconds)), delays.Length)];
        request = row switch
        {
            0 => request with { Site = sites[Cycle(sites.IndexOf(request.Site), sites.Count)] },
            1 => request with { Mode = (SurveyMode)Cycle((int)request.Mode, Enum.GetValues<SurveyMode>().Length) },
            2 => request with { Start = delay == 0 ? null : Flight.Seconds + delay },
            3 => request with { Ev = Cycle(request.Ev + 3, 7) - 3 },
            _ => request with { Joint = !request.Joint }
        };
        d.Preview = Flight.PreviewScience(request);
    }

    private void FindScienceWindow()
    {
        var desk = Desk;
        var forecast = Flight.PreviewScience(desk.Request with { Start = null });
        if (!forecast.CanSend && forecast.Status != ScienceResult.Conflict) { Notice = "SCI_EMPTY"; return; }
        double t = Math.Max(forecast.Start, desk.Request.Start ?? 0);
        for (int n = 0; n < 180; n++)
        {
            t += 60;
            var plan = Flight.PreviewScience(desk.Request with { Start = t });
            if (plan.Status == ScienceResult.Coverage) break;
            if (plan.Status == ScienceResult.Sent) { desk.Preview = plan; return; }
        }
        Notice = "SCI_NO_WINDOW";
    }

    private void ScienceWait()
    {
        if (Flight.Review || Flight.NextScienceReturn(Desk.Order) is not double until || until <= Flight.Seconds)
        { Notice = "SCI_NO_WAIT"; return; }
        while (_layers.Count > 1) Back();
        _waitUntil = (long)Math.Ceiling(until * Flight.Rate);
        _scale = Array.IndexOf(Scales, Math.Min(SpeedLimit, 10000));
        if (_scale < 0) _scale = 0;
        Paused = false;
    }

    private void ScienceAction(string id)
    {
        var desk = Desk;
        Notice = null;
        int delta = id is "science.left" or "science.up" or "science.earlier" ? -1 : 1;
        switch (id)
        {
            case "science.plan" or "science.history" or "science.compare" or "science.next":
                desk.Tab = id switch { "science.plan" => 0, "science.history" => 1, "science.compare" => 2, _ => (desk.Tab + 1) % 3 };
                desk.Row = 0;
                if (desk.Tab == 0) desk.Preview = Flight.PreviewScience(desk.Request);
                break;
            case "science.up" or "science.down":
                if (desk.Tab == 1)
                {
                    if (Flight.ScienceOrders == 0) break;
                    desk.Order = (desk.Order - 1 + delta + Flight.ScienceOrders) % Flight.ScienceOrders + 1;
                    desk.Sequence = 0;
                }
                else
                {
                    int count = desk.Tab == 0 ? 5 : 3;
                    desk.Row = (desk.Row + delta + count) % count;
                }
                break;
            case "science.left" or "science.right": ScienceRow(desk.Row, delta); break;
            case "science.earlier" or "science.later" when desk.Tab == 1: ScienceRow(0, 10 * delta); break;
            case "science.window" when desk.Tab == 0: FindScienceWindow(); break;
            case "science.send" when desk.Tab == 0:
                int order = Flight.SendScience(desk.Request);
                if (order > 0) { desk.Order = order; desk.Sequence = 0; desk.Tab = 1; }
                else Notice = "SCI_REJECT";
                break;
            case "science.cancel" when desk.Tab == 1:
                if (!Flight.CancelScience(desk.Order)) Notice = "SCI_REJECT";
                break;
            case "science.send" when desk.Tab == 1:
                if (!Flight.RetrieveScience(desk.Order, desk.Sequence)) Notice = "SCI_REJECT";
                break;
            case "science.wait" when desk.Tab == 1: ScienceWait(); break;
            case "science.alert" when desk.Tab == 1:
                if (desk.History.LastOrDefault(r => r.Result == ScienceResult.Alert) is { } alert) desk.Sequence = alert.Sequence;
                else Notice = "SCI_EMPTY";
                break;
            case "science.retry":
                if (desk.Tab == 1 && desk.Selected is { } plan)
                    desk.Preview = Flight.PreviewScience(plan.Request with { Start = null });
                else if (desk.Tab == 2 && desk.A is { } a)
                    desk.Preview = Flight.PreviewScience(new(ScienceRequest.Atlas, a.Target, Field: a.Field, Ev: a.Ev));
                desk.Tab = desk.Row = 0;
                break;
            case "science.blink" when desk.Tab == 2: desk.Blink = !desk.Blink; break;
            case "science.send" or "science.match" when desk.Tab == 2:
                desk.Assisted = true;
                desk.Candidate = desk.A?.Candidate != null && desk.B?.Candidate != null;
                desk.Row = 2;
                break;
        }
    }
}
