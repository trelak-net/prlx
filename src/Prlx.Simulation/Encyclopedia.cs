// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Prlx.Simulation;

public sealed record ReferenceEntry(string Id, string Title, string Text, string[] Links, string? CatalogId);

public static class Encyclopedia
{
    private static readonly Dictionary<string, string> Bodies = new()
    {
        ["prlx.sun"] = "primary/sun",
        ["prlx.mars_body"] = "primary/mars",
        ["prlx.deimos"] = "sat/mars-II",
        ["prlx.ceres_body"] = "minor/20000001",
        ["prlx.pluto"] = "primary/pluto"
    };

    private static readonly Dictionary<string, ReferenceEntry[]> Editions = Read();
    public static IReadOnlyList<ReferenceEntry> Entries(string language) => Editions[language];

    private static Dictionary<string, ReferenceEntry[]> Read()
    {
        var assembly = typeof(Encyclopedia).Assembly;
        string ReadText(string name)
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            return reader.ReadToEnd().ReplaceLineEndings("\n");
        }
        var en = ReadText("en.tsv").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t')).ToDictionary(fields => "prlx." + fields[0]);
        var articles = new List<ReferenceEntry>();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("article.", StringComparison.Ordinal)))
        {
            var lines = ReadText(name).TrimEnd().Split('\n');
            using var doc = JsonDocument.Parse(lines[4]);
            var data = doc.RootElement;
            string id = data.GetProperty("id").GetString()!;
            var links = data.GetProperty("links").EnumerateObject().SelectMany(r => r.Value.EnumerateArray())
                .Select(x => x.GetString()!).Distinct().ToArray();
            articles.Add(new(id, lines[1][4..], string.Join("\n", lines[7..^1]), links, Bodies.GetValueOrDefault(id)));
        }
        ReferenceEntry[] Sort(IEnumerable<ReferenceEntry> rows, string lang) =>
            rows.OrderBy(r => r.Title, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo(lang), true)).ToArray();
        return new()
        {
            ["pl"] = Sort(articles, "pl"),
            ["en"] = Sort(articles.Select(r => r with { Title = en[r.Id][1], Text = en[r.Id][2] }), "en")
        };
    }
}
