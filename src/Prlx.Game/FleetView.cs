// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using System.Text.Json;

namespace Prlx.Game;

/// <summary>Sample rigid joints from the flight clock. The imported players never run independently.</summary>
internal sealed class FleetView(SurveyView view)
{
    private sealed class Vessel
    {
        private record Joint(Node3D Pivot, Animation Clip, int Index);
        private readonly Dictionary<string, List<Joint>> _tracks = [];
        private readonly Dictionary<string, double> _positions = [];
        private readonly Thrusters _jets;
        public Node3D Model { get; }

        public Vessel(Node3D root, HullType hull)
        {
            string id = hull.ToString().ToLowerInvariant();
            Model = GD.Load<PackedScene>($"res://ships/{id}.glb").Instantiate<Node3D>();
            root.AddChild(Model);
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
                    var pivot = basis.GetNode<Node3D>(clip.TrackGetPath(i));
                    if (names.Contains(pivot.Name.ToString())) joints.Add(new(pivot, clip, i));
                }
                if (joints.Count == 0) throw new InvalidDataException($"Missing {id} joint for {channel.Name}.");
            }

            var adapter = GD.Load<PackedScene>("res://stations/parts/ShipAdapter.tscn").Instantiate<Node3D>();
            Model.AddChild(adapter);
            if (!adapter.Call("mount_on", Model).AsBool()) throw new InvalidDataException($"Missing {id} receiver.");
            var receiver = HullProfile.For(hull).Receiver;
            CheckMarker(adapter.Transform, receiver, id);
            _jets = new(Model, default);
            foreach (Node3D marker in Model.FindChildren("*REF_*", "Node3D", true, false))
            {
                string name = marker.Name.ToString();
                bool main = name.Contains("REF_Main") || name.Contains("REF_Booster");
                if (!main && !name.Contains("REF_Lift")) continue;
                _jets.Add(Vector3.Zero, -marker.GlobalBasis.Z.Normalized(), main ? .72f : .45f, main ? 10 : 5, nozzle: marker);
            }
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

        public void Inspect(double time)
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
        }

        public void Fly(FlightSession f)
        {
            var c = f.Mechanism;
            bool outside = f.Control != Activity.Cabin;
            double gear = f.OnSite ? Math.Clamp((f.SurfaceHeight - 25) / 200, 0, 1) : 1;
            var craft = f.Craft;
            if (f.Powered) craft = craft with { ForceLimit = new Vec3(1, 1, 1) * (craft.Mass * FlightSession.DriveAcceleration) };
            var load = f.LastCommand.Force / craft.ForceLimit;
            foreach (var channel in _tracks.Keys)
                Pose(channel, channel switch
                {
                    "LandingGear" => gear,
                    "Locker" => 1,
                    "LiftGate" or "Lift" or "Boarding" => outside ? 0 : 1,
                    "Airlock" => outside ? 1 : 0,
                    "DockLock" => c.Grip,
                    "DockHatch" => c.Hatch,
                    "Radiators" => f.Orbiting ? 1 : f.Leg == StationLeg.Transfer && f.Powered ?
                        Math.Min(f.Tick - f.Route[f.ArcIndex].Start, f.UntilEvent) / (8.0 * f.Rate) : 0,
                    "ScopeLift" => f.Orbiting ? 1 : 0,
                    "ScopeAzimuth" => f.Orbiting ? .5 + .5 * Math.Sin(f.Seconds * .04) : 0,
                    "ThrustVector" => Math.Abs(f.Hull == HullType.Polaris ? load.Z : load.Y),
                    _ => 0
                });
            _jets.Show(f.LastCommand, craft);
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
        private readonly Dictionary<string, Node3D> _docks = [];
        private readonly Node3D[] _arms;
        private Node3D? _active;
        private readonly Dictionary<Berth, Node3D> _booms = [];
        public Terminal(Node3D root, FlightSession f, string id)
        {
            Model = GD.Load<PackedScene>($"res://stations/{Fleet.Layout(id)}.tscn").Instantiate<Node3D>();
            root.AddChild(Model);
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
                _docks.Add(b.Code, dock);
                dock.GetNode<Label3D>("ID").Font = Typography.SemiBold;
                var port = f.Socket(b);
                CheckMarker(dock.GetNode<Node3D>("Mate").GlobalTransform, port, b.Code);
                CheckMarker(dock.GetNode<Node3D>("Hold20").GlobalTransform, port with { Offset = port.Offset + port.Normal * FlightSession.HoldingGap }, b.Code);
            }
        }

        public void Animate(FlightSession f, string id, float pixels)
        {
            double time = f.Seconds;
            switch (Fleet.Layout(id))
            {
                case StationClass.Hestia: Model.Call("set_habitat", time * .048 % Math.Tau); break;
                case StationClass.Argus: Model.Call("point_observatory", .19 * Math.Sin(time * .033), .16 * Math.Sin(time * .053), .5 * Math.Sin(time * .037)); break;
                case StationClass.Nereus: Model.Call("set_transfer", .5 - .5 * Math.Cos(time * .12)); break;
                case StationClass.Vulcan:
                    foreach (var arm in _arms) arm.Call("set_reach", .5 - .5 * Math.Cos(time * .16));
                    break;
            }
            var dock = f.Connected is { } b && b.StationId == id ? _docks[b.Code] : null;
            if (_active != dock)
            {
                _active?.Call("apply_pose", 0.0, 0.0);
                _active = dock;
            }
            foreach (var (berth, boom) in _booms)
            {
                bool reserved = f.Connected == berth || f.Reserved == berth;
                if (reserved != boom.Get("reserved").AsBool())
                    boom.Call(reserved ? "reserve" : "release_reservation");
            }
            _active?.Call("apply_pose", f.Mechanism.Grip, f.Mechanism.Hatch);
            Model.Call("show_details", pixels);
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

    private Vessel Place(HullType hull, Body body)
    {
        if (!_ships.TryGetValue(hull, out var vessel)) _ships[hull] = vessel = new(view.Root, hull);
        vessel.Model.Visible = true;
        view.Place(vessel.Model, body.Position, body.Attitude);
        return vessel;
    }

    public void Inspect(HullType hull, Body body, double time) => Place(hull, body).Inspect(time);

    public void Render(FlightSession f, bool visible)
    {
        float focal = view.Root.GetViewport().GetVisibleRect().Size.Y / (2 * Mathf.Tan(Mathf.DegToRad(view.Camera.Fov * .5f)));
        double nearest = visible ? (f.Ship.Position - view.Eye).Length : double.PositiveInfinity;
        _nearby.Clear();
        HideOtherShips(visible ? f.Hull : HullType.Legacy);
        if (visible) Place(f.Hull, f.Ship).Fly(f);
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
            station.Animate(f, id, focal);
            nearest = Math.Min(nearest, distance);
        }
        foreach (var (id, station) in _stations)
            if (!_nearby.Contains(id)) station.Model.Visible = false;
        view.Root.GetViewport().MeshLodThreshold = (float)Math.Clamp(nearest / 55, 2, 5);
    }
}
