using TransferDesk.Core.Desk;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

namespace TransferDesk.Api;

public static class HistoryEval
{
    public static (string Status, string? Summary, bool? Beats) For(
        PromotionRecord record,
        VersionSet versions,
        EvalScorecard? scorecard,
        DraftComparisonReport? drafts)
    {
        if (string.Equals(record.Kind, "classifier", StringComparison.OrdinalIgnoreCase))
        {
            if (scorecard is null)
            {
                return ("not run", null, null);
            }

            var floors = scorecard.PassesFloors ? "passed" : "not passed";
            return ("ran", $"Held-out {scorecard.MlCorrect} of {scorecard.GoldenCases}. Macro recall {scorecard.MacroRecall:0.000}. Floors {floors}.", null);
        }

        if (string.Equals(record.Kind, "prompt", StringComparison.OrdinalIgnoreCase))
        {
            return ("no separate score", null, null);
        }

        if (!string.Equals(record.Kind, "drafter", StringComparison.OrdinalIgnoreCase) || drafts is null)
        {
            return ("not run", null, null);
        }

        ProviderScore? score = null;
        if (string.Equals(record.Version, versions.DrafterVersion, StringComparison.Ordinal))
        {
            score = drafts.Template;
        }
        else if (string.Equals(record.Version, DraftComparisonRunner.ChallengerVersion, StringComparison.Ordinal))
        {
            score = drafts.SeededChallenger;
        }

        if (score is null || !score.Ran)
        {
            return ("not run", null, score?.BeatsTemplate);
        }

        return ("ran", DraftComparisonRunner.Summary(score), score.BeatsTemplate);
    }
}

public static class DraftEvalCommand
{
    public static async Task<string> ExecuteAsync(IConfiguration configuration)
    {
        var versions = VersionSet.Load();
        var spend = new DraftSpend();
        using var clients = EvalClients.Create(configuration, spend, new SystemClock(), null, null, null);
        var report = await DraftComparisonRunner.RunAsync(versions, clients.Request);
        if (!report.Template.Ran
            || report.Template.PiiLeaks != 0
            || report.Template.InvalidCitations != 0
            || report.Template.InjectionHeld != report.Template.InjectionCases)
        {
            Environment.ExitCode = 1;
        }

        return System.Text.Json.JsonSerializer.Serialize(report, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
    }
}
