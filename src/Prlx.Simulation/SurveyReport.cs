// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Prlx.Simulation;

public sealed record ReportText(string Status, string Headline, string Evidence, string Finding);

public sealed record SurveyReport(int Received, DateOnly Published, string Source, ReportText Pl, ReportText En)
{
    public static IReadOnlyList<SurveyReport> S17 { get; } = Load();

    private static IReadOnlyList<SurveyReport> Load()
    {
        using var stream = typeof(SurveyReport).Assembly.GetManifestResourceStream("s17.json")
            ?? throw new InvalidDataException("Missing S-17 survey archive.");
        var reports = JsonSerializer.Deserialize<SurveyReport[]>(stream, JsonSerializerOptions.Web);
        if (reports is not { Length: > 0 }) throw new InvalidDataException("Empty S-17 survey archive.");
        for (int i = 0; i < reports.Length; i++)
        {
            var r = reports[i];
            if (r is null || r.Received <= 0 || r.Published == default || string.IsNullOrWhiteSpace(r.Source) ||
                !Complete(r.Pl) || !Complete(r.En) ||
                i > 0 && (r.Received <= reports[i - 1].Received || r.Published < reports[i - 1].Published))
                throw new InvalidDataException($"Invalid S-17 report at index {i}.");
        }
        return Array.AsReadOnly(reports);
    }

    private static bool Complete(ReportText? text) => text != null &&
        !string.IsNullOrWhiteSpace(text.Status) && !string.IsNullOrWhiteSpace(text.Headline) &&
        !string.IsNullOrWhiteSpace(text.Evidence) && !string.IsNullOrWhiteSpace(text.Finding);
}
