// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using System.Diagnostics;

namespace Prlx.Game;

/// <summary>Repeat the same camera samples. Measure wall time between rendered frames.</summary>
internal sealed class AtlasBenchmark
{
    private const int Frames = 240;
    private readonly double[] _intervals = new double[Frames];
    private ulong _previous;
    private int _pass, _frame;
    private ulong _setupStart, _stageStart;
    private long _allocated;

    public void BeginSetup()
    {
        _stageStart = _setupStart = Time.GetTicksUsec();
        _allocated = GC.GetTotalAllocatedBytes();
    }

    public void MarkSetup(string phase)
    {
        ulong now = Time.GetTicksUsec();
        long allocated = GC.GetTotalAllocatedBytes();
        GD.Print(FormattableString.Invariant(
            $"T1 setup {phase} stage_ms={(now - _stageStart) / 1000.0:F2} elapsed_ms={(now - _setupStart) / 1000.0:F2} managed_allocated_mib={(allocated - _allocated) / 1048576.0:F1}"));
        _stageStart = now;
        _allocated = allocated;
    }

    public bool Next(out double seconds, out bool grazing)
    {
        ulong now = Time.GetTicksUsec();
        if (_previous != 0)
        {
            _intervals[_frame++] = (now - _previous) * 0.001;
            if (_pass == 0 && _frame == 1) MarkSetup("after-first-frame");
            if (_frame == Frames)
            {
                Array.Sort(_intervals);
                double Percentile(double p) => _intervals[(int)Math.Ceiling(p * Frames) - 1];
                using var process = Process.GetCurrentProcess();
                GD.Print(FormattableString.Invariant(
                    $"T1 {(_pass < 2 ? "cold" : "warm")} {(_pass % 2 == 0 ? "high" : "low")} frames={Frames} p50={Percentile(.50):F2} p95={Percentile(.95):F2} p99={Percentile(.99):F2} max={_intervals[^1]:F2} ms peak_rss={process.PeakWorkingSet64 / 1048576} MiB"));
                _frame = 0;
                _pass++;
            }
        }
        else
        {
            MarkSetup("first-frame-start");
            GD.Print($"T1 benchmark {DisplayServer.WindowGetSize()} {RenderingServer.GetVideoAdapterName()}");
        }
        _previous = Time.GetTicksUsec();
        seconds = _frame * (double)AtlasTrack.Duration / (Frames - 1);
        grazing = _pass % 2 != 0;
        return _pass < 4;
    }
}
