// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal static partial class Models
{
    internal static Node3D ScienceRack(Node parent)
    {
        var root = Add(parent);
        Box(root, new(0, -.2f, 0), new(.78f, .08f, 1.64f), Dark);
        for (int i = -1; i <= 1; i += 2)
        {
            Box(root, new(.29f, -.51f, i * .7f), new(.08f, .58f, .08f), Steel);
            Box(root, new(0, -.12f, i * .79f), new(.78f, .08f, .06f), Copper);
            Box(root, new(-.36f, -.14f, i * .48f), new(.04f, .04f, .2f), Ice);
        }
        return root;
    }

    internal sealed class DeviceModel
    {
        public readonly Node3D Model;
        private readonly Node3D _open, _folded, _legs, _mount, _lamp;
        private readonly Node3D _beam, _base;
        public DeviceModel(Node parent, FieldDevice d)
        {
            Model = Add(parent);
            _folded = Add(Model);
            _open = Add(Model);
            _legs = Add(_open);
            _mount = Add(_open);
            _lamp = Add(_open);
            var size = SurveyView.Render(d.Spec.Folded);
            Box(_folded, default, size, Steel);
            Box(_folded, default, new(size.X + .004f, .046f, size.Z + .004f), Copper);
            Box(_folded, new(0, .05f, size.Z / 2), new(.19f, .06f, .025f), Carbon);
            Box(_open, default, new(.42f, .25f, .3f), Hull);
            Box(_open, new(0, -.12f, 0), new(.43f, .06f, .32f), Copper);
            bool camera = d.Id == "camera-01";
            float r = camera ? .10f : .28f;
            float depth = camera ? .22f : .83f;
            Tube(_open, new(0, .115f, -.1f), r, depth, Steel);
            Tube(_open, new(0, .115f, -.105f - depth / 2), r * .88f, .01f, Glass);
            Ring(_open, new(0, .115f, -.112f - depth / 2), r * .89f, r * .08f, Copper);
            for (int side = -1; side <= 1; side += 2)
            {
                float width = camera ? .2f : .58f;
                Box(_open, new(side * (.21f + width / 2), -.06f, 0), new(width, .05f, .3f), Dark);
                for (int i = 1; i < 5; i++)
                    Box(_open, new(side * (.21f + width * i / 5), -.032f, 0), new(.006f, .006f, .29f), Steel);
                Box(_legs, new(side * .22f, -.31f, 0), new(.04f, .4f, .04f), Steel, side * .36f);
                Box(_legs, new(side * .29f, -.49f, 0), new(.09f, .02f, .28f), Copper);
            }
            _beam = Add(_mount);
            _base = Add(_mount);
            Box(_beam, default, new(.12f, .12f, 1), Steel);
            Box(_base, default, new(.14f, .14f, 1), Dark);
            Ball(_lamp, new(0, .06f, .18f), new(.07f, .07f, .07f), Ice);
        }

        private static void Strut(Node3D node, Vec3 start, Vec3 end)
        {
            var axis = end - start;
            var pose = Frames.Look(axis, Math.Abs(axis.Unit().Y) > .95 ? Vec3.Right : Vec3.Up);
            var basis = SurveyView.Axes(pose);
            basis.Z *= (float)axis.Length;
            node.Transform = new(basis, SurveyView.Render((start + end) / 2));
        }

        public void Place(SurveyView view, Body body, FieldDevice device, FlightSession f)
        {
            Model.Visible = true;
            view.Place(Model, body.Position, body.Attitude);
            _folded.Visible = device.Site == DeviceSite.Rack;
            _open.Visible = !_folded.Visible;
            _legs.Visible = device.Site == DeviceSite.Surface;
            _mount.Visible = device.Site == DeviceSite.Station;
            if (_mount.Visible)
            {
                var socket = f.Socket(new(device.HostId, device.Port));
                var intoLocal = device.Anchor.Attitude.Inverse;
                var end = intoLocal.Apply(socket.Offset - socket.Normal * 2 - device.Anchor.Position);
                var bend = intoLocal.Apply(-socket.Normal * 6);
                Strut(_beam, default, bend);
                Strut(_base, bend, end);
            }
            _lamp.Visible = device.Commissioned;
        }
    }
}

internal sealed partial class SessionView
{
    private Node3D? _rack;
    private readonly Dictionary<string, Models.DeviceModel> _instruments = [];

    private void HideInstruments()
    {
        if (_rack != null) _rack.Visible = false;
        foreach (var model in _instruments.Values) model.Model.Visible = false;
    }

    private void ShowEquipment(FlightSession f, int camera)
    {
        if (f.Profile == null || f.FarSide || camera == 6) return;
        if (f.Control != Activity.Cabin)
        {
            _rack ??= Models.ScienceRack(_view.Root);
            _rack.Visible = true;
            if (f.Landed)
                _view.Place(_rack, f.SurfaceOrigin + f.SurfaceFrame.Apply(f.HatchPoint + new Vec3(1.2, .8, 1.25)), f.SurfaceFrame);
            else
                _view.Place(_rack, f.Ship.Position + f.Ship.Attitude.Apply(f.RackOffset(f.Devices[0]) + Vec3.Back * .5), f.Ship.Attitude);
        }
        foreach (var d in f.Devices)
        {
            if (d.Site == DeviceSite.Rack && f.Control == Activity.Cabin) continue;
            var body = f.DeviceAt(d.Id, f.Seconds);
            if (f.Carrying && f.Equipment == d)
            {
                var axes = f.Landed ? f.SurfaceFrame : f.Ship.Attitude;
                var origin = f.Landed ? f.SurfaceOrigin : f.Ship.Position;
                var point = origin + axes.Apply(f.Pilot.Position + (f.Landed ? Vec3.Up * .95 : default));
                var pose = axes * f.Pilot.Attitude;
                body = new(point + pose.Apply(new(0, -.12, -.54)), default, pose, default);
            }
            else if (f.Landed && d.Site == DeviceSite.Rack)
            {
                var tray = f.HatchPoint + new Vec3(1.2, .8, d.Id == "camera-01" ? 1.65 : .85);
                body = new(f.SurfaceOrigin + f.SurfaceFrame.Apply(tray), default, f.SurfaceFrame, default);
            }
            if ((body.Position - _view.Eye).Length > 600) continue;
            if (!_instruments.TryGetValue(d.Id, out var model))
                _instruments[d.Id] = model = new(_view.Root, d);
            model.Place(_view, body, d, f);
        }
    }

    internal void ShowAscent(FlightSession flight, AscentFrame frame)
    {
        HideInstruments();
        _inspectionLight.Visible = _ship.Visible = _gate.Visible = _suit.Body.Visible = false;
        foreach (var model in _ports.Values) model.Visible = false;
        double time = frame.Tick / (double)flight.Rate;
        var camera = frame.Camera;
        _view.Aim(camera.Position, camera.Attitude, 70);
        _fleet.Ascent(flight, frame, time);
        if (_ground == null || _ground.Mars != (frame.Site == World.Mars))
        {
            _ground?.Dispose();
            _ground = new(_view.Root, frame.Site == World.Mars);
        }
        var site = World.Host(frame.Site);
        var origin = World.Center(site, time).Position + frame.Surface.Apply(Vec3.Up * site.Radius);
        _ground.Place(_view, origin, frame.Surface, time);
        Illuminate(_view, time, false, null);
    }
}
