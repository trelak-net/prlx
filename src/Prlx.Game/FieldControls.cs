// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    internal string DeviceDraft => Top.Query;
    internal static string WorkLabel(FieldWork work) => "FIELD_" + work.ToString().ToUpperInvariant();
    private IEnumerable<HudAction> EquipmentActions()
    {
        if (Flight.Lock != LockStep.Outside || Flight.Returning || Flight.Profile == null || Flight.FarSide) yield break;
        if (!Flight.Carrying) yield return new("suit.instrument", "KEY_SUIT_INSTRUMENT");
        if (Flight.Equipment is not { } d) yield break;
        yield return new("suit.rename", "KEY_SUIT_RENAME", Operation: d.Id);
        if (!Flight.ReadyForTask) yield break;
        if (Flight.Work == FieldWork.Service) yield return new("suit.service", "KEY_SUIT_SERVICE", Operation: d.Id);
        if (Flight.Work is FieldWork.Service or FieldWork.Commission)
            yield return new("suit.recover", "KEY_SUIT_RECOVER", Flight.Work == FieldWork.Service, d.Id);
    }

    private void DeviceAction(string action)
    {
        if (action == "suit.rename")
        {
            Open(Screen.DeviceName);
            Top.Query = Flight.Equipment!.Name;
            return;
        }
        if (action == "suit.frames")
        {
            Open(Screen.AscentFrames);
            Choice = Flight.AscentFrames.Count - 1;
            return;
        }
        var issue = action == "suit.instrument" ? Flight.SelectNextDevice() :
            Flight.HandleDevice(action == "suit.recover");
        if (issue != DeviceIssue.None) Notice = "FIELD_" + issue.ToString().ToUpperInvariant();
        else if (action != "suit.instrument" && Flight.Work == FieldWork.Service) Notice = "FIELD_CALIBRATED";
    }

    private void ReviewFieldWork(string id)
    {
        if (Page == Screen.DeviceName)
        {
            if (id == "ui.activate")
            {
                if (Flight.RenameDevice(Top.Query)) Back();
                else Notice = "FIELD_INVALID";
            }
            return;
        }
        if (id == "ui.activate") Back();
        else if (id is "ui.next" or "ui.previous")
        {
            int n = Flight.AscentFrames.Count;
            Choice = (Choice + (id == "ui.next" ? 1 : -1) + n) % n;
        }
    }

    private bool EditDeviceName(InputEventKey key)
    {
        if (Page != Screen.DeviceName || key.CtrlPressed || key.MetaPressed || key.AltPressed) return false;
        if (key.PhysicalKeycode == Key.Backspace)
        {
            if (Top.Query.Length > 0) Top.Query = Top.Query[..^1];
        }
        else if (key.Unicode <= char.MaxValue && (char.IsLetterOrDigit((char)key.Unicode) || key.Unicode is ' ' or '-' or '_'))
        {
            if (Top.Query.Length < 24) Top.Query += (char)key.Unicode;
        }
        else return false;
        Notice = null;
        return true;
    }
}

internal partial class SessionPanel
{
    private void FieldPanel()
    {
        if (Scene.Page == Screen.DeviceName)
        {
            Panel(328, 219, 624, 282);
            Text(358, 266, T("KEY_SUIT_RENAME"), 24, Aqua, true);
            Text(358, 322, Scene.DeviceDraft + "▏", 20, White, true, 572);
            Text(358, 364, T(Scene.Notice ?? "FIELD_NAMING"), 16, Scene.Notice == null ? Soft : Fault, false, 572);
            ButtonAt(358, 413, 236, T("BACK"), () => Scene.Dispatch("ui.back"));
            ButtonAt(682, 413, 236, T("FIELD_ACCEPT"), () => Scene.Dispatch("ui.activate"), true);
            return;
        }
        var frames = Flight.AscentFrames;
        var frame = frames[Scene.Choice];
        Panel(64, 586, 1152, 102);
        Text(92, 623, T("KEY_SUIT_FRAMES") + " · " + Flight.Devices[1].Name + " / " + NameOf(frame.Site), 18, Aqua, true, 640);
        string epoch = FlightSession.StoryEpoch.AddSeconds(frame.Tick / (double)Flight.Rate).ToString("yyyy-MM-dd HH:mm:ss");
        Text(92, 661, $"{epoch}    {Scene.Choice + 1} / {frames.Count}    {FormatRange((frame.Carrier.Position - frame.Camera.Position).Length)}", 17, White);
        ButtonAt(741, 616, 97, "↑", () => Scene.Dispatch("ui.previous"));
        ButtonAt(847, 616, 97, "↓", () => Scene.Dispatch("ui.next"));
        ButtonAt(960, 616, 224, T("BACK"), () => Scene.Dispatch("ui.back"));
    }

    private void FieldReadout()
    {
        if (Flight.Lock != LockStep.Outside || Flight.Returning || Flight.Profile == null || Flight.FarSide) return;
        if (!Flight.Carrying)
            LabelAt(534, Bottom, Shortcut("suit.instrument") + "  " + T("KEY_SUIT_INSTRUMENT"), Accent);
        if (Flight.Equipment is not { } device) return;
        string type = T(device.Id == "camera-01" ? "FIELD_CAMERA" : "FIELD_SCOPE");
        string site = device.Site == DeviceSite.Rack ?
            T(Flight.Landed ? "FIELD_GROUND" : Flight.Attached != null ? "FIELD_MOUNT" : "FIELD_RELEASE") :
            device.Site == DeviceSite.Station ? Station(device.HostId) + " / " + new Berth(device.HostId, device.Port).Code :
            NameOf(device.HostId);
        Caption(RightEdge - 335, 114, type + " · " + device.Id, Accent);
        LabelAt(RightEdge - 335, 136, Fit(device.Name + " / " + site, 335), Snow);
        var spec = device.Spec;
        LabelAt(RightEdge - 335, 158, $"{Number(spec.Field)}°   {Number(spec.ResolutionArcsec)}″   {spec.BandMinNm}–{spec.BandMaxNm} nm", Muted);
        LabelAt(RightEdge - 335, 180, T("FIELD_CHECKS") + "  " + (device.Calibrations?.Length ?? 0) +
            "   ·   " + Shortcut("suit.rename") + "  " + T("KEY_SUIT_RENAME"), Muted);
    }
}
