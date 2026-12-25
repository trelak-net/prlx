// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal sealed class CabinAudio
{
    private readonly Dictionary<string, AudioStreamPlayer> _players = [];
    private readonly Dictionary<string, float> _levels = [];
    public static readonly string[] Channels = ["MASTER", "FANS", "ENGINES", "ALERTS"];
    private readonly ConfigFile _preferences;
    private FlightSession? _active;
    private bool _danger;
    private double _repeat;
    private double _notice;
    public string? Alert { get; private set; }

    public CabinAudio(Node owner, ConfigFile preferences)
    {
        _preferences = preferences;
        foreach (string name in new[] { "fan", "drive", "brake", "pack", "rcs", "lander", "event", "review", "caution", "impact" })
        {
            using var stream = typeof(CabinAudio).Assembly.GetManifestResourceStream(name + ".ogg")!;
            byte[] data = new byte[stream.Length];
            stream.ReadExactly(data);
            using var audio = AudioStreamOggVorbis.LoadFromBuffer(data);
            audio.Loop = name is "fan" or "drive" or "brake" or "pack" or "rcs" or "lander";
            var player = new AudioStreamPlayer { Stream = audio, VolumeDb = -80 };
            owner.AddChild(player);
            _players.Add(name, player);
            _levels[name] = 0;
            if (audio.Loop) player.Play();
        }
    }

    public void Stop()
    {
        foreach (var player in _players.Values)
        {
            player.Stop();
            player.Stream = null;
        }
    }

    public int Level(string channel) => Math.Clamp(_preferences.GetValue("audio", channel, 80).AsInt32(), 0, 100);
    public void Change(string channel, int delta) => _preferences.SetValue("audio", channel, (Level(channel) + delta + 110) % 110);
    private float Gain(string channel) => Level("MASTER") * Level(channel) * .0001f;
    private void Mix(string name, float target, double dt)
    {
        float gain = Mathf.Lerp(_levels[name], target, 1 - (float)Math.Exp(-dt * 12));
        _levels[name] = gain;
        _players[name].VolumeDb = Mathf.LinearToDb(Math.Max(.00001f, gain));
    }

    private void Notify(string sound, string message)
    {
        _notice = 3;
        Alert = message;
        _players[sound].Play();
    }

    public void Event(FlightSession f, StationLeg before, long remaining)
    {
        if (f.Failed) Notify("impact", "RETRY");
        else if (f.Review || f.Leg != before && f.Leg is StationLeg.Hold or StationLeg.Docked or StationLeg.Landed)
            Notify("review", f.Review ? "REVIEW" : f.Leg.ToString().ToUpperInvariant());
        else if (before != f.Leg && remaining == 0 || remaining > 10 * f.Rate && (before != f.Leg || f.UntilEvent <= 10 * f.Rate))
            Notify("event", before != f.Leg ? f.Leg.ToString().ToUpperInvariant() : "UPCOMING");
    }

    public void Update(FlightSession f, bool playing, bool running, double dt)
    {
        if (_active != f)
        {
            _active = f;
            Alert = null;
            _danger = false;
            foreach (string cue in new[] { "event", "review", "impact", "caution" }) _players[cue].Stop();
        }
        foreach (string cue in new[] { "event", "review", "impact", "caution" })
            _players[cue].VolumeDb = Mathf.LinearToDb(Math.Max(.00001f, Gain("ALERTS")));
        _notice -= dt;
        if (_notice <= 0) Alert = null;
        if (running) _repeat -= dt;
        bool risk = f.ApproachAlarm != ContactResult.Captured;
        if (running && risk && (!_danger || _repeat <= 0))
        {
            Notify("caution", "CAUTION");
            _repeat = 5;
        }
        _danger = risk;
        bool suit = f.Control != Activity.Cabin;
        float gain = running ? Gain("ENGINES") * (_danger ? .5f : 1) : 0;
        var cmd = f.LastCommand;
        Vec3 force = f.Powered ? cmd.Force / (f.Craft.Mass * FlightSession.DriveAcceleration) : cmd.Force / f.Craft.ForceLimit;
        float LevelFor(double fraction) => gain * Mathf.Min(1, Mathf.Sqrt((float)Math.Max(0, fraction)));
        bool land = f.OnSite && f.Powered;
        Mix("fan", playing ? Gain("FANS") * (suit ? .38f : 1) : 0, dt);
        Mix("drive", land ? 0 : LevelFor(-force.Z), dt);
        Mix("brake", land ? 0 : LevelFor(force.Z), dt);
        Mix("rcs", land ? 0 : LevelFor(Math.Abs(force.X) + Math.Abs(force.Y) + (cmd.Torque / f.Craft.TorqueLimit).Length), dt);
        Mix("lander", land ? LevelFor(force.Length * 3) : 0, dt);
        Mix("pack", suit ? LevelFor((f.PackCommand.Force / Spacewalk.Pack.ForceLimit).Length) : 0, dt);
    }
}
