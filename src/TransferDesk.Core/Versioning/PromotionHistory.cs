using System.Security.Cryptography;
using System.Text.Json;

namespace TransferDesk.Core.Versioning;

public sealed class PromotionRecord
{
    public string Id { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Version { get; init; } = "";
    public string Artifact { get; init; } = "";
    public string HashOf { get; init; } = "";
    public string Status { get; init; } = "";
    public string DecidedBy { get; init; } = "";
    public string DecidedOn { get; init; } = "";
    public string Note { get; init; } = "";
}

public sealed record PromotionView
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
    public required string Version { get; init; }
    public required string Sha256 { get; init; }
    public required string HashOf { get; init; }
    public required string RecordedStatus { get; init; }
    public required string Outcome { get; init; }
    public required string DecidedBy { get; init; }
    public required string DecidedOn { get; init; }
    public required string Note { get; init; }
    public required string EvalStatus { get; init; }
    public string? EvalSummary { get; init; }
    public bool? BeatsTemplate { get; init; }
}

public static class PromotionRule
{
    public const string Text =
        "An LLM replaces the template only if it beats the template on the draft scorecard and a person signs off. Beating means it is no worse on citations, personal data, injection, refusals, the stuck reason and guard rejections, and strictly better on at least one of those. Latency is shown and does not by itself replace the template. A provider that was not run is not promoted.";

    public static bool AllowsReplacement(bool beatsTemplate, bool personSignedOff) =>
        beatsTemplate && personSignedOff;
}

public static class PromotionHistory
{
    public static IReadOnlyList<PromotionRecord> Load()
    {
        var path = VersionSet.Locate("config/promotion-history.json");
        var json = File.ReadAllText(path);
        var file = JsonSerializer.Deserialize<HistoryFile>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("config/promotion-history.json was empty.");
        return file.Records ?? [];
    }

    public static string Sha256Of(string relativePath)
    {
        var path = VersionSet.Locate(relativePath);
        var hash = SHA256.HashData(File.ReadAllBytes(path));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static IReadOnlyList<PromotionView> Present(
        VersionSet versions,
        IReadOnlyList<PromotionRecord> records,
        Func<PromotionRecord, (string Status, string? Summary, bool? Beats)>? eval)
    {
        var views = new List<PromotionView>(records.Count);
        foreach (var record in records)
        {
            var (status, summary, beats) = eval?.Invoke(record) ?? ("not run", null, null);
            views.Add(new PromotionView
            {
                Id = record.Id,
                Kind = record.Kind,
                Version = record.Version,
                Sha256 = Sha256Of(record.Artifact),
                HashOf = record.HashOf,
                RecordedStatus = record.Status,
                Outcome = Outcome(record, versions, beats),
                DecidedBy = record.DecidedBy,
                DecidedOn = record.DecidedOn,
                Note = record.Note,
                EvalStatus = status,
                EvalSummary = summary,
                BeatsTemplate = beats
            });
        }

        return views;
    }

    public static string Outcome(PromotionRecord record, VersionSet versions, bool? beatsTemplate)
    {
        var signedOff = string.Equals(record.Status, "promoted", StringComparison.OrdinalIgnoreCase);
        var isChallenger = string.Equals(record.Kind, "drafter", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(record.Version, versions.DrafterVersion, StringComparison.Ordinal);
        if (!isChallenger)
        {
            return signedOff ? "promoted" : "not promoted";
        }

        if (PromotionRule.AllowsReplacement(beatsTemplate == true, signedOff))
        {
            return "promoted";
        }

        return "not promoted";
    }

    private sealed class HistoryFile
    {
        public List<PromotionRecord>? Records { get; init; }
    }
}
