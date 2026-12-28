// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using System.Text.Json;

namespace Prlx.Game;

/// <summary>Sample rigid joints from the flight clock. The imported players never run independently.</summary>
internal sealed class FleetView(SurveyView view)
{
    // The docking camera can look through the adapter while the work lights stay on.
    private const int ExteriorLayer = 20;

    private sealed class Vessel
    {
        private readonly Node _appearance;
        private readonly Camera3D _camera;
        private FleetFinish.Paint? _paint;
        private record Joint(Node3D Pivot, Animation Clip, int Index);
        private readonly Dictionary<string, List<Joint>> _tracks = [];
        private readonly Dictionary<string, double> _positions = [];
        private readonly Thrusters _jets;
        public Node3D Model { get; }

        public Vessel(SurveyView view, HullType hull)
        {
            _camera = view.Camera;
            string id = hull.ToString().ToLowerInvariant();
            Model = GD.Load<PackedScene>($"res://ships/{id}.glb").Instantiate<Node3D>();
            view.Root.AddChild(Model);
            var player = (AnimationPlayer)Model.FindChild("AnimationPlayer", true, false);
            player.Active = false;
            using var stream = typeof(FleetView).Assembly.GetManifestResourceStream("ships." + id + ".json")!;
            using var metadata = JsonDocument.Parse(stream);
            var basis = player.GetNode(player.RootNode);
            foreach (var channel in metadata.RootElement.GetProperty("channels").EnumerateObject())
            {
                var clip = player.GetAnimation(channel.Name);
                var names = channel.Value.EnumerateArray().Select(x => x.GetString()).ToHashSet();
                var joints = _tracks[channel.Name] = [];
                for (int i = 0; i < clip.GetTrackCount(); i++)
                {
                    if (clip.TrackGetKeyCount(i) < 2) continue;
                    if (channel.Name == "DockHatch" && clip.TrackGetType(i) != Animation.TrackType.Position3D ||
                        channel.Name == "DockLock" && clip.TrackGetType(i) != Animation.TrackType.Rotation3D) continue;
                    var pivot = basis.GetNode<Node3D>(clip.TrackGetPath(i));
                    if (names.Contains(pivot.Name.ToString())) joints.Add(new(pivot, clip, i));
                }
                if (joints.Count == 0 || channel.Name == "DockHatch" && joints.Select(j => j.Pivot).Distinct().Count() != 2)
                    throw new InvalidDataException($"Missing {id} joint for {channel.Name}.");
            }

            var adapter = GD.Load<PackedScene>("res://stations/parts/ShipAdapter.tscn").Instantiate<Node3D>();
            Model.AddChild(adapter);
            if (!adapter.Call("mount_on", Model).AsBool()) throw new InvalidDataException($"Missing {id} receiver.");
            var profile = HullProfile.For(hull);
            CheckMarker(adapter.Transform, profile.Receiver, id);
            var min = metadata.RootElement.GetProperty("min");
            var max = metadata.RootElement.GetProperty("max");
            // Allow for single precision in the exported vertex positions.
            static bool Fits(JsonElement low, JsonElement high, double a, double b) =>
                low.GetDouble() >= a - 1e-5 && high.GetDouble() <= b + 1e-5;
            if (!Fits(min[0], max[0], profile.Min.X, profile.Max.X) ||
                !Fits(min[1], max[1], profile.Min.Y, profile.Max.Y) ||
                !Fits(min[2], max[2], profile.Min.Z, profile.Max.Z))
                throw new InvalidDataException($"The {id} hull exceeds its clearance envelope.");
            _appearance = GD.Load<GDScript>("res://ships/appearance.gd").New().As<Node>();
            _appearance.Name = "Exterior";
            Model.AddChild(_appearance);
            using var description = Godot.Json.ParseString(metadata.RootElement.GetRawText());
            if (!_appearance.Call("bind_model", Model, description).AsBool())
                throw new InvalidDataException($"Missing {id} lamp or paint zone.");
            _jets = new(Model, default);
            foreach (Node3D marker in Model.FindChildren("*REF_*", "Node3D", true, false))
            {
                string name = marker.Name.ToString();
                bool main = name.Contains("REF_Main") || name.Contains("REF_Booster");
                if (!main && !name.Contains("REF_Lift")) continue;
                _jets.Add(Vector3.Zero, -marker.GlobalBasis.Z.Normalized(), main ? .72f : .45f, main ? 10 : 5, nozzle: marker);
            }
            foreach (GeometryInstance3D part in Model.FindChildren("*", "GeometryInstance3D", true, false))
                part.Layers = 1u << (ExteriorLayer - 1);
        }

        public void Paint(FleetFinish.Paint finish)
        {
            if (_paint == finish) return;
            _appearance.Call("set_finish", finish.Preset, finish.Badge);
            _paint = finish;
        }

        private void Pose(string key, double value)
        {
            if (!_tracks.TryGetValue(key, out var joints)) return;
            value = Math.Clamp(value, 0, 1);
            if (_positions.TryGetValue(key, out double previous) && previous == value) return;
            _positions[key] = value;
            foreach (var (pivot, clip, i) in joints)
            {
                double t = clip.Length * value;
                if (clip.TrackGetType(i) == Animation.TrackType.Rotation3D)
                    pivot.Quaternion = clip.RotationTrackInterpolate(i, t).Normalized();
                else if (clip.TrackGetType(i) == Animation.TrackType.Position3D)
                    pivot.Position = clip.PositionTrackInterpolate(i, t);
            }
        }

        public void Inspect(double time, bool steady)
        {
            double t = 5 - Math.Abs(time % 10 - 5);
            foreach (var channel in _tracks.Keys)
                Pose(channel, channel switch
                {
                    "Airlock" or "Tray" => Math.Min(t, 2.12 - t) / .86,
                    "Locker" or "Boarding" or "Lift" or "LandingGear" => (t - 2.17) / 2.46,
                    "FootTilt" or "FootRoll" => (t - 3.41) / 1.44,
                    "DockLock" or "LiftGate" => t / 1.26,
                    "DockHatch" => (t - 1.42) / 2.06,
                    _ => t / 4.55
                });
            _jets.Hide();
            _appearance.Call("update_lights", time, _camera, "approach", steady);
        }

        private static double Ease(double fraction)
        {
            double u = Math.Clamp(fraction, 0, 1);
            return u * u * (3 - 2 * u);
        }

        public void Fly(FlightSession f, bool steady, string? instrument)
        {
            var c = f.Mechanism;
            double gear = f.OnSite ? Math.Clamp((f.SurfaceHeight - 25) / 200, 0, 1) : 1;
            var craft = f.Craft;
            if (f.Powered) craft = craft with { ForceLimit = new Vec3(1, 1, 1) * (craft.Mass * FlightSession.DriveAcceleration) };
            var load = f.LastCommand.Force / craft.ForceLimit;
            foreach (var channel in _tracks.Keys)
                Pose(channel, channel switch
                {
                    "LandingGear" => gear,
                    "Locker" => 1,
                    "LiftGate" or "Lift" or "Boarding" => 1 - Ease(f.OuterDoor),
                    "Airlock" => Ease(f.OuterDoor),
                    "DockLock" => Ease(c.Hatch * 4),
                    "DockHatch" => Ease((c.Hatch - .25) / .75),
                    "Radiators" => f.Orbiting ? 1 : f.Leg == StationLeg.Transfer && f.Powered ?
                        Math.Min(f.Tick - f.Route[f.ArcIndex].Start, f.UntilEvent) / (8.0 * f.Rate) : 0,
                    "ScopeLift" => f.Orbiting ? 1 : 0,
                    "ScopeAzimuth" => f.Orbiting ? .5 + .5 * Math.Sin(f.Seconds * .04) : 0,
                    "ThrustVector" => Math.Abs(f.Hull == HullType.Polaris ? load.Z : load.Y),
                    _ => 0
                });
            _jets.Show(f.LastCommand, craft);
            _appearance.Call("update_lights", f.Seconds, _camera, LightMode(f, instrument), steady);
        }

        public void Ascent(FlightSession f, AscentFrame frame, double time)
        {
            var host = World.Host(frame.Site);
            double altitude = (frame.Carrier.Position - World.Center(host, time).Position).Length - host.Radius;
            foreach (var channel in _tracks.Keys)
                Pose(channel, channel switch
                {
                    "LandingGear" => (altitude - 25) / 200,
                    "Locker" or "LiftGate" or "Lift" or "Boarding" => 1,
                    _ => 0
                });
            _jets.Show(frame.Drive, f.Craft with { ForceLimit = new Vec3(1, 1, 1) * (f.Craft.Mass * FlightSession.DriveAcceleration) });
            _appearance.Call("update_lights", time, _camera, "flight", true);
        }

        private static string LightMode(FlightSession f, string? instrument)
        {
            if (f.Control != Activity.Cabin) return "eva";
            if (f.Cycling || f.Leg is StationLeg.Approach or StationLeg.Hold ||
                f.Leg == StationLeg.Depart && f.RangeTo(f.Origin) <= FlightSession.HoldingGap) return "dock";
            if (f.Leg is StationLeg.Rendezvous or StationLeg.Descend or StationLeg.Depart) return "approach";
            if (instrument != null && (f.Orbiting || f.Attached != null) && f.Visible(instrument)) return "observe";
            return "flight";
        }
    }

    private static void CheckMarker(Transform3D transform, Port port, string id)
    {
        if (transform.Origin.DistanceTo(SurveyView.Render(port.Offset)) > .001f ||
           transform.Basis.Z.DistanceTo(SurveyView.Render(port.Normal)) > .0001f ||
           transform.Basis.Y.DistanceTo(SurveyView.Render(port.Up)) > .0001f)
            throw new InvalidDataException($"Docking marker mismatch for {id}.");
    }

    private sealed class Terminal
    {
        public Node3D Model { get; }
        private readonly Dictionary<Berth, Node3D> _docks = [];
        private string? _operator;
        private readonly Dictionary<Berth, Node3D> _shuttles = [];
        private readonly Node3D[] _arms;
        private Node3D? _active;
        private readonly Dictionary<Berth, Node3D> _booms = [];
        public Terminal(Node3D root, FlightSession f, string id)
        {
            Model = GD.Load<PackedScene>($"res://stations/{Fleet.Layout(id)}.tscn").Instantiate<Node3D>();
            root.AddChild(Model);
            if (Fleet.Layout(id) == StationClass.Nereus) Model.Call("set_transfer", 0.0);
            _arms = Model.FindChildren("Robot*", "Node3D", false, false).Cast<Node3D>().ToArray();
            foreach (var b in f.Berths(id))
            {
                if (b.Number < 0)
                {
                    var boom = Model.GetNode<Node3D>(b.Code);
                    boom.Call("set_extension", 1.0);
                    _booms.Add(b, boom);
                }
                var dock = Model.Call("get_dock", b.Code).As<Node3D>();
                _docks.Add(b, dock);
                var label = dock.GetNode<Label3D>("ID");
                label.Font = Typography.SemiBold;
                label.OutlineSize = 9;
                label.OutlineModulate = new Color("081422");
                var port = f.Socket(b);
                CheckMarker(dock.GetNode<Node3D>("Mate").GlobalTransform, port, b.Code);
                CheckMarker(dock.GetNode<Node3D>("Hold20").GlobalTransform, port with { Offset = port.Offset + port.Normal * FlightSession.HoldingGap }, b.Code);
            }
        }

        // Attach the short-range service craft in station axes. The simulated gap and
        // mechanical state use the same tick as the pilot's ship and the terminal.
        private void Traffic(FlightSession f, Berth berth, Node3D dock)
        {
            _shuttles.TryGetValue(berth, out var model);
            if (f.TrafficAt(berth) is not { } traffic)
            {
                if (model is { Visible: true })
                {
                    model.Visible = false;
                    dock.Call("apply_pose", 0.0, 0.0);
                }
                return;
            }
            var socket = f.Socket(berth);
            if (model == null)
            {
                model = new Node3D
                {
                    Name = "Shuttle_" + berth.Code,
                    Basis = new Basis(SurveyView.Render(socket.Up.Cross(socket.Normal)),
                        SurveyView.Render(socket.Up), SurveyView.Render(socket.Normal))
                };
                Models.Vehicle(model, new Thrusters(model, f.Craft), -(float)ShuttlePose.Length / 2);
                Model.AddChild(model);
                _shuttles.Add(berth, model);
            }
            model.Visible = true;
            model.Position = SurveyView.Render(socket.Offset + socket.Normal * traffic.Center);
            dock.Call("apply_pose", traffic.Coupling.Grip, traffic.Coupling.Hatch);
        }

        public void Animate(FlightSession f, string id, float pixels, bool steady)
        {
            var stationOperator = FleetFinish.Operator(f.Playthrough, id, f.Exterior);
            if (_operator != stationOperator)
            {
                if (!Model.Call("set_operator", stationOperator).AsBool())
                    throw new InvalidDataException($"Missing operator for {id}.");
                _operator = stationOperator;
            }
            double time = f.Seconds;
            switch (Fleet.Layout(id))
            {
                case StationClass.Hestia: Model.Call("set_habitat", time * .048 % Math.Tau); break;
                case StationClass.Argus: Model.Call("point_observatory", .19 * Math.Sin(time * .033), .16 * Math.Sin(time * .053), .5 * Math.Sin(time * .037)); break;
                case StationClass.Vulcan:
                    foreach (var arm in _arms) arm.Call("set_reach", .5 - .5 * Math.Cos(time * .16));
                    break;
            }
            var dock = f.Connected is { } b && b.StationId == id ? _docks[b] : null;
            if (_active != dock)
            {
                _active?.Call("apply_pose", 0.0, 0.0);
                _active = dock;
            }
            foreach (var (berth, port) in _docks)
            {
                var label = port.GetNode<Label3D>("ID");
                float scale = Mathf.Clamp(14 * label.GlobalPosition.Length() / (pixels * .69f), 1, 2);
                label.PixelSize = .0069f * scale;
                label.Position = new(0, 2.235f + .38f * (scale - 1), -1.009f);
                Traffic(f, berth, port);
                bool closed = f.Blocked(berth) || f.Failed && f.Target == berth;
                bool guide = !closed && (f.Reserved == berth || f.Cycling && f.Connected == berth);
                if (port.Get("inhibited").AsBool() != closed) port.Call("set_inhibited", closed);
                if (port.Get("guidance").AsBool() != guide) port.Call("show_guidance", guide);
            }
            foreach (var (berth, boom) in _booms)
            {
                bool reserved = f.IsOccupied(berth) || f.Reserved == berth;
                if (reserved != boom.Get("reserved").AsBool())
                    boom.Call(reserved ? "reserve" : "release_reservation");
            }
            _active?.Call("apply_pose", f.Mechanism.Grip, f.Mechanism.Hatch);
            Model.Call("show_details", pixels);
            Model.Set("steady_lights", steady);
            Model.Call("set_signal_time", time);
        }
    }

    private readonly Dictionary<string, Terminal> _stations = [];
    private readonly Dictionary<HullType, Vessel> _ships = [];

    public void Hide(HullType except = HullType.Legacy)
    {
        foreach (var station in _stations.Values) station.Model.Visible = false;
        HideOtherShips(except);
    }

    private void HideOtherShips(HullType except)
    {
        foreach (var (type, vessel) in _ships) if (type != except) vessel.Model.Visible = false;
    }
    private readonly HashSet<string> _nearby = [];

    private Vessel Place(HullType hull, Body body, int playthrough, PlayerAffiliation affiliation, ExteriorOptions options)
    {
        if (!_ships.TryGetValue(hull, out var vessel)) _ships[hull] = vessel = new(view, hull);
        vessel.Paint(FleetFinish.Ship(playthrough, hull, affiliation, options));
        vessel.Model.Visible = true;
        view.Place(vessel.Model, body.Position, body.Attitude);
        return vessel;
    }

    public void Inspect(HullType hull, Body body, double time, int playthrough, PlayerAffiliation affiliation, bool steady, ExteriorOptions options)
    {
        view.Camera.SetCullMaskValue(ExteriorLayer, true);
        Place(hull, body, playthrough, affiliation, options).Inspect(time, steady);
    }

    public void Ascent(FlightSession f, AscentFrame frame, double time)
    {
        Hide(f.Hull);
        view.Camera.SetCullMaskValue(ExteriorLayer, true);
        Place(f.Hull, frame.Carrier, f.Playthrough, f.Affiliation, f.Exterior).Ascent(f, frame, time);
    }

    public void Render(FlightSession f, bool visible, bool steady, string? instrument)
    {
        float focal = view.Root.GetViewport().GetVisibleRect().Size.Y / (2 * Mathf.Tan(Mathf.DegToRad(view.Camera.Fov * .5f)));
        double nearest = visible ? (f.Ship.Position - view.Eye).Length : double.PositiveInfinity;
        _nearby.Clear();
        view.Camera.SetCullMaskValue(ExteriorLayer, visible);
        bool nearby = visible || (f.Ship.Position - view.Eye).Length < 400;
        HideOtherShips(nearby ? f.Hull : HullType.Legacy);
        if (nearby) Place(f.Hull, f.Ship, f.Playthrough, f.Affiliation, f.Exterior).Fly(f, steady, instrument);
        foreach (var id in f.AvailableStations.Append(f.Connected?.StationId).Distinct())
        {
            if (id == null || (id == World.Far) != f.FarSide) continue;
            var body = World.Station(id, f.Seconds);
            var distance = (body.Position - view.Eye).Length;
            if (distance >= 100000) continue;
            _nearby.Add(id);
            if (!_stations.TryGetValue(id, out var station)) _stations[id] = station = new(view.Root, f, id);
            station.Model.Visible = true;
            view.Place(station.Model, body.Position, body.Attitude);
            station.Animate(f, id, focal, steady);
            nearest = Math.Min(nearest, distance);
        }
        foreach (var (id, station) in _stations)
            if (!_nearby.Contains(id)) station.Model.Visible = false;
        view.Root.GetViewport().MeshLodThreshold = (float)Math.Clamp(nearest / 55, 2, 5);
    }
}
