// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal sealed partial class SurveyMission
{
    private bool _reading;
    private int _profile;

    private bool ReadLog(Key key)
    {
        if (key == Key.L && _flight.Records.Count > 0)
        {
            _reading = !_reading;
            _profile = _flight.Profiles.Count - 1;
            Paused = true;
            return true;
        }
        if (!_reading) return false;
        int n = _flight.Profiles.Count;
        if (n > 0 && key is Key.Up or Key.Down)
            _profile = (_profile + (key == Key.Up ? -1 : 1) + n) % n;
        return true;
    }

    private void DrawLog(FieldPanel h)
    {
        var f = _flight;
        var mint = new Color("80eee2");
        var gold = new Color("ffc779");
        var gray = new Color("a3bdcc");
        h.DrawRect(new(0, 74, 1280, 558), new Color("06121ef7"));
        h.Label(42, 114, h.Tr("JOURNAL").ToUpperInvariant(), mint, 21, 390);
        h.Label(42, 156, h.Tr("LOG_SWEEPS"), gray, 15, 320);
        for (int i = 0; i < f.Records.Count; i++)
        {
            var s = f.Records[i];
            var o = s.Origin;
            string label = i == 0 ? "A" : "B";
            h.Label(42, 191 + i * 70, label + "     T + " + h.N(s.Tick / 120.0, 2) + " s", Colors.White);
            h.Label(42, 214 + i * 70, $"{h.N(o.X / 1000)}   {h.N(o.Y / 1000)}   {h.N(o.Z / 1000)} km", gray);
        }
        if (f.Records.Count == 2)
        {
            var d = f.Records[1].Origin - f.Records[0].Origin;
            h.Label(42, 348, h.Tr("SURVEY_BASE") + "    " + h.Distance(d.Length), mint);
        }
        Traces(h);
        h.DrawLine(new(352, 102), new(352, 604), new Color("2c4354"), 1);
        h.Label(394, 114, h.Tr("LOG_PROFILE"), mint, 18, 535);
        if (_profile < 0)
        {
            h.Label(394, 174, h.Tr("LOG_PENDING"), gray, 16, 750);
            h.Guide("LOG_SWEEPS", "LOG_CLOSE");
            return;
        }
        var first = f.Profiles[0];
        var selected = f.Profiles[_profile];
        string Counts(int count) => count + " / " + f.Profiles.Count;
        h.Label(1120, 114, Counts(_profile + 1), gray, 16, 120);
        void Plot(Inspection sample, float y, Color color)
        {
            var site = f.Site(sample.Site);
            h.Label(394, y, site.Name + "    ·    T + " + h.N(sample.Tick / 120.0, 2) + " s", color, 17, 430);
            h.Label(970, y, sample.Instrument + "   /   " + h.N(sample.FieldDegrees, 0) + "°   /   " +
                h.N(sample.ExposureSeconds * 1000, 0) + " ms", gray, 14, 240);
            for (int i = 0; i < sample.Depth.Length; i++)
            {
                float x = 394 + i * 17;
                float height = (float)sample.Depth[i] * 1.17f;
                h.DrawRect(new(x, y + 22, 12, 88), new Color("19303e"));
                h.DrawRect(new(x, y + 22, 12, height), sample.Depth[i] > 40 ? color : new Color("517085"));
            }
            h.DrawLine(new(390, y + 69), new(1210, y + 69), new Color("b8e3f288"), 1);
        }
        Plot(first, 160, gold);
        Plot(selected, 315, mint);
        var grooves = selected.Depth.Select((d, i) => (d, i)).Where(t => t.d > 40).Select(t => (t.i + 1).ToString("00"));
        h.Label(394, 475, h.Tr("LOG_SLOTS") + "   " + string.Join("   /   ", grooves), mint, 15, 496);
        h.Label(935, 475, h.Tr("LOG_MATCH") + "   " + selected.CommonGrooves(first), gray, 15, 277);
        h.Label(394, 519, h.Tr("LOG_VISITS") + "   " + string.Join("   ›   ", f.Visits.TakeLast(6).Select(v => f.Site(v.Site).Name)), Colors.White, 15, 836);
        h.Label(394, 573, h.Tr(selected.Site == first.Site ? "LOG_REPEAT" : "LOG_EVIDENCE"), gold, 15, 835);
        h.Guide("LOG_NAV", "LOG_CLOSE");
    }

    private void SiteCard(FieldPanel h, int id)
    {
        var s = _flight.Site(id);
        string body = id switch { 0 => "Mars", 75732 => "55 Cnc e", _ => "HD " + id + "  /  I" };
        h.Card(24, 437, 293, body, ("LOG_SOURCE", h.Tr(id is 0 or 75732 ? "LOG_CATALOG" : "LOG_GENERATED")),
            ("LOG_RADIUS", h.Distance(s.Radius)), ("LOG_VISITS", _flight.Visits.Count(v => v.Site == id).ToString()));
    }
}
