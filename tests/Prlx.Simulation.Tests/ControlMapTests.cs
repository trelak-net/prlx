// SPDX-License-Identifier: MIT
using Prlx.Game;
using Xunit;

namespace Prlx.Simulation.Tests;

public class ControlMapTests
{
    private static ControlSpec Extra(string? key, string context = "local") => ControlMap.Default with
    {
        Actions = [.. ControlMap.Default.Actions, new("sensors.scan", key == null ? [] : [key], [context], "press")]
    };

    [Fact]
    public void DesktopProfileExpandsWithoutConflicts()
    {
        var m = new ControlMap();
        Assert.Equal(29, m.Spec.Contexts.Length);
        Assert.Equal(134, m.Spec.Actions.Length);
        Assert.Equal(611, m.Count);
        Assert.Equal("scope.track", m.Find("scope", "Tab")?.Id);
        Assert.Equal("science.open", m.Find("info", "KeyR")?.Id);
        Assert.Equal("science.send", m.Find("science", "Enter")?.Id);
        Assert.Equal("ui.help", m.Find("science", "F1")?.Id);
        foreach (var context in new[] { "local", "hold" })
        {
            Assert.Equal("pilot.stop", m.Find(context, "KeyB")?.Id);
            Assert.Equal("pilot.damping", m.Find(context, "Shift+KeyB")?.Id);
        }
        Assert.Equal("nav.preview", m.Find("nav", "KeyB")?.Id);
        Assert.Equal("hangar.affiliation_previous", m.Find("hangar", "KeyQ")?.Id);
        Assert.Equal("hangar.affiliation_next", m.Find("hangar", "KeyE")?.Id);
        Assert.Equal("axis.roll_left", m.Find("local", "KeyQ")?.Id);
        Assert.Equal("axis.roll_right", m.Find("local", "KeyE")?.Id);
        Assert.Null(m.Find("eva", "Shift+KeyB"));
        Assert.Equal("camera.mount", m.Find("coupling", "Alt+Digit4")?.Id);
        Assert.Equal("camera.destination", m.Find("transfer", "Alt+Digit5")?.Id);
        Assert.Equal("camera.atlas", m.Find("docked", "Alt+Digit3")?.Id);
        Assert.Equal("info.library", m.Find("catalog", "F6")?.Id);
        Assert.Equal("info.library", m.Find("info", "F6")?.Id);
        Assert.Equal("ui.menu", m.Find("library", "F10")?.Id);
        Assert.Equal("ui.help", m.Find("library", "F1")?.Id);
        Assert.Equal("nav.pin", m.Find("catalog", "Insert")?.Id);
        Assert.Equal("nav.pin", m.Find("nav", "Insert")?.Id);
        foreach (var context in m.Spec.Contexts)
            Assert.Contains(m.Spec.Actions, a => m.Applies(a.Id, context) && m.Keys(a.Id).Length > 0);
        Assert.Equal("nav.commit", m.Find("preview", m.Normalize("NumpadEnter"))?.Id);
        Assert.Equal("nav.orbit_target", m.Find("scope", "Shift+F4")?.Id);
        Assert.Equal("axis.forward", m.Find("local", "Shift+KeyW")?.Id);
        Assert.Equal("hud.previous", m.Find("hold", "Shift+Tab")?.Id);
        Assert.Equal("clock.pause", m.Find("list", "Shift+Space")?.Id);
        Assert.Equal("dock.proceed", m.Find("hold", "Enter")?.Id);
        Assert.Equal("orbit.apply", m.Find("adjust", "Enter")?.Id);
        Assert.Equal("orbit.continue", m.Find("review", "Enter")?.Id);
        foreach (var context in new[] { "transfer", "vertical" })
        {
            Assert.Equal("pilot.assist", m.Find(context, "KeyP")?.Id);
            Assert.Equal("axis.forward", m.Find(context, "Shift+KeyW")?.Id);
            Assert.Equal("axis.up", m.Find(context, "KeyR")?.Id);
            Assert.Equal("axis.roll_left", m.Find(context, "KeyQ")?.Id);
        }
        Assert.Equal("pilot.assist", m.Find("review", "KeyP")?.Id);
        Assert.Null(m.Find("hold", "KeyP"));
        Assert.Null(m.Find("docked", "KeyB"));
        Assert.Null(m.Find("catalog", "KeyI"));
    }

    [Theory]
    [InlineData("local", "KeyR")]
    [InlineData("eva", "Shift+KeyW")]
    [InlineData("review", "NumpadEnter")]
    [InlineData("nav", "F2")]
    [InlineData("nav", "Shift+F5")]
    [InlineData("nav", "F9")]
    [InlineData("nav", "Alt+F4")]
    [InlineData("catalog", "Ctrl+Alt+KeyL")]
    [InlineData("catalog", "Digit1")]
    [InlineData("catalog", "Space")]
    [InlineData("bad", "KeyM")]
    public void RejectsConflicts(string context, string chord) =>
        Assert.Throws<InvalidDataException>(() => new ControlMap(spec: Extra(chord, context)));

    [Fact]
    public void NewUnboundActionAndCustomBindingsSurviveUpgrade()
    {
        var m = new ControlMap(spec: Extra(null));
        Assert.Empty(m.Keys("sensors.scan"));
        Assert.Equal(611, m.Count);
        m = m.Edit("sensors.scan", ["KeyM"]);
        Assert.Equal("sensors.scan", m.Find("local", "KeyM")?.Id);
        var saved = new ControlMap().Edit("pilot.assist", ["KeyM"]).Edit("flight.relative_speed", []);
        Assert.Throws<InvalidDataException>(() => saved.Edit("pilot.assist", ["KeyW"]));
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            string file = Path.Combine(folder.FullName, "controls.json");
            saved.Profile.Save(file);
            var upgraded = new ControlMap(InputProfile.Read(file), Extra("KeyM"));
            Assert.Single(upgraded.Conflicts);
            Assert.Equal("pilot.assist", upgraded.Find("local", "KeyM")?.Id);
            Assert.Empty(upgraded.Keys("sensors.scan"));
            Assert.Empty(upgraded.Keys("flight.relative_speed"));
            Assert.Equal("sensors.scan", upgraded.Edit("pilot.assist", null).Find("local", "KeyM")?.Id);
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public void HoldRepeatAndPressBelongToTheirOriginalView()
    {
        var m = new ControlMap();
        var owner = new InputOwner();
        bool Press(string key, string context, bool echo = false) => owner.Accept(key, m.Find(context, key), echo, true);
        Assert.True(Press("KeyW", "local"));
        Assert.True(owner.Held("axis.forward"));
        owner.Suspend();
        Assert.False(owner.Held("axis.forward"));
        Assert.False(Press("KeyW", "local", true));
        Assert.False(Press("KeyW", "local"));
        owner.Release("KeyW");
        Assert.True(Press("KeyW", "local"));
        Assert.True(Press("Enter", "info"));
        Assert.False(Press("Enter", "scope", true));
        Assert.False(Press("Enter", "scope"));
        Assert.True(Press("ArrowDown", "catalog"));
        Assert.True(Press("ArrowDown", "catalog", true));
        owner.Suspend();
        Assert.False(Press("ArrowDown", "catalog", true));
        foreach (var side in new[] { "ShiftLeft", "ShiftRight" })
            Assert.True(owner.Accept(side, m.Find("eva", m.Normalize(side)), false, true));
        owner.Release("ShiftLeft");
        Assert.True(owner.Held("axis.precision"));
        owner.Blur();
        Assert.False(owner.Held("axis.precision"));
        Assert.False(Press("KeyW", "local", true));
    }
}
