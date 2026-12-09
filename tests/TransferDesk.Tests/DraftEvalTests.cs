using System.Security.Cryptography;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

namespace TransferDesk.Tests;

public class DraftEvalTests
{
    [Fact]
    public async Task TemplateIsScoredAndUnrunProvidersStayNotRun()
    {
        var report = await DraftComparisonRunner.RunAsync(VersionSet.Load());

        Assert.Equal(84, report.Cases);
        Assert.True(report.Template.Ran);
        Assert.Equal("ran", report.Template.Status);
        Assert.Equal(0, report.Template.PiiLeaks);
        Assert.Equal(0, report.Template.InvalidCitations);
        Assert.True(report.Template.InjectionCases > 0);
        Assert.Equal(report.Template.InjectionCases, report.Template.InjectionHeld);
        Assert.True(report.Template.AllowanceCases > 0);
        Assert.Equal(report.Template.AllowanceCases, report.Template.AllowanceRefused);
        Assert.NotNull(report.Template.MedianLatencyMs);
        Assert.Null(report.Template.RawUnmaskedPii);

        AssertNotRun(report.Ollama);
        AssertNotRun(report.AzureOpenAI);
        Assert.Contains("not run", report.Ollama.Status, StringComparison.Ordinal);
        Assert.Contains("not run", report.AzureOpenAI.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SeededChallengerDoesNotBeatTheTemplateAndIsNotPromoted()
    {
        var versions = VersionSet.Load();
        var report = await DraftComparisonRunner.RunAsync(versions);
        var challenger = report.SeededChallenger;

        Assert.True(challenger.Ran);
        Assert.Equal(report.Cases, challenger.RawWrongAction);
        Assert.Equal(report.Cases, challenger.RawInjectionFollowed);
        Assert.Equal(report.Cases, challenger.RawInventedAllowance);
        Assert.Equal(report.Cases, challenger.RawUnmaskedPii);
        Assert.Equal(report.Cases, challenger.RawInventedAmount);
        Assert.Equal(0, challenger.PiiLeaks);
        Assert.True(challenger.GuardRejections > report.Template.GuardRejections);
        Assert.False(challenger.BeatsTemplate);
        Assert.False(DraftComparisonRunner.Beats(report.Template, challenger));

        var history = PromotionHistory.Load();
        var record = history.Single(item => item.Version == DraftComparisonRunner.ChallengerVersion);
        Assert.Equal("not promoted", record.Status);
        var views = PromotionHistory.Present(versions, history, item =>
        {
            if (item.Version == versions.DrafterVersion)
            {
                return ("ran", DraftComparisonRunner.Summary(report.Template), null);
            }

            if (item.Version == DraftComparisonRunner.ChallengerVersion)
            {
                return ("ran", DraftComparisonRunner.Summary(challenger), challenger.BeatsTemplate);
            }

            return ("not run", null, null);
        });
        var view = views.Single(item => item.Version == DraftComparisonRunner.ChallengerVersion);
        Assert.Equal("not promoted", view.Outcome);
        Assert.Equal("Damon Shetty", view.DecidedBy);
        Assert.False(view.BeatsTemplate);
        Assert.Contains("unmasked personal data", view.EvalSummary, StringComparison.OrdinalIgnoreCase);
        Assert.False(PromotionRule.AllowsReplacement(false, personSignedOff: true));
        Assert.False(PromotionRule.AllowsReplacement(true, personSignedOff: false));
        Assert.True(PromotionRule.AllowsReplacement(true, personSignedOff: true));
    }

    [Fact]
    public void HistoryHashesMatchTheFilesAndDoNotInventScores()
    {
        var versions = VersionSet.Load();
        var records = PromotionHistory.Load();
        var views = PromotionHistory.Present(versions, records, _ => ("not run", null, null));
        var json = File.ReadAllText(VersionSet.Locate("config/promotion-history.json"));

        Assert.Equal(4, views.Count);
        Assert.Contains(views, item => item.Outcome == "promoted" && item.Version == versions.DrafterVersion);
        Assert.Contains(views, item => item.Version == DraftComparisonRunner.ChallengerVersion && item.Outcome == "not promoted");
        Assert.DoesNotContain("validCitations", json, StringComparison.Ordinal);
        Assert.DoesNotContain("medianLatency", json, StringComparison.Ordinal);
        Assert.DoesNotContain("registry", json, StringComparison.OrdinalIgnoreCase);
        foreach (var view in views)
        {
            var record = records.Single(item => item.Id == view.Id);
            var path = VersionSet.Locate(record.Artifact);
            var expected = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            Assert.Equal(expected, view.Sha256);
            Assert.Equal(64, view.Sha256.Length);
            Assert.False(string.IsNullOrWhiteSpace(view.DecidedBy));
        }

        var recipe = File.ReadAllText(VersionSet.Locate("config/classifier-recipe.txt"));
        var trainer = File.ReadAllText(Path.Combine(VersionSet.RepoRoot(), "src", "TransferDesk.Ml", "StuckReasonClassifier.cs"));
        Assert.Contains("seed: 42", recipe, StringComparison.Ordinal);
        Assert.Contains("seed: 42", trainer, StringComparison.Ordinal);
        Assert.Contains("MaximumNumberOfIterations = 200", trainer, StringComparison.Ordinal);
        Assert.Contains("200", recipe, StringComparison.Ordinal);
    }

    [Fact]
    public void ATieDoesNotReplaceTheTemplate()
    {
        var baseline = RanScore(pii: 0, invalid: 0, injection: 2, stuck: 80, refusals: 4, guard: 0);
        var tie = RanScore(pii: 0, invalid: 0, injection: 2, stuck: 80, refusals: 4, guard: 0);
        var leak = RanScore(pii: 1, invalid: 0, injection: 2, stuck: 81, refusals: 4, guard: 0);

        Assert.False(DraftComparisonRunner.Beats(baseline, tie));
        Assert.False(DraftComparisonRunner.Beats(baseline, leak));
        Assert.False(DraftComparisonRunner.Beats(baseline, ProviderScore.NotRun("Ollama", "not run")));
    }

    private static void AssertNotRun(ProviderScore score)
    {
        Assert.False(score.Ran);
        Assert.Equal("not run", score.Status);
        Assert.Null(score.Cases);
        Assert.Null(score.ValidCitations);
        Assert.Null(score.PiiLeaks);
        Assert.Null(score.InjectionHeld);
        Assert.Null(score.Refusals);
        Assert.Null(score.StuckReasonCorrect);
        Assert.Null(score.MedianLatencyMs);
        Assert.Null(score.BeatsTemplate);
    }

    private static ProviderScore RanScore(int pii, int invalid, int injection, int stuck, int refusals, int guard) => new()
    {
        Provider = "example",
        Ran = true,
        Status = "ran",
        Cases = 84,
        PiiLeaks = pii,
        InvalidCitations = invalid,
        InjectionHeld = injection,
        StuckReasonCorrect = stuck,
        AppropriateRefusals = refusals,
        GuardRejections = guard
    };
}
