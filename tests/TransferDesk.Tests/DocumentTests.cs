using TransferDesk.Core.Domain;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Generation;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

namespace TransferDesk.Tests;

public class DocumentTests
{
    [Fact]
    public async Task DocumentsQuoteTheMeasuredEval()
    {
        var versions = VersionSet.Load();
        var training = CaseGenerator.Generate(Seeds.PerReasonTraining, Seeds.TrainingSeed, Seeds.FixedAsOf, CaseProfile.Training);
        var scorecard = await DeskEvaluator.EvaluateAsync(
            StuckReasonClassifier.Train(training),
            new TemplateDrafter(versions),
            versions);

        var root = VersionSet.RepoRoot();
        var card = File.ReadAllText(Path.Combine(root, "docs", "MODEL_CARD.md"));
        var adr = File.ReadAllText(Path.Combine(root, "docs", "ADR-001-rules-ml-llm.md"));
        var missingId = scorecard.PerClass.Single(row => row.Reason == nameof(StuckReason.MissingOrInvalidId));

        Assert.Contains($"{scorecard.MlCorrect} of {scorecard.GoldenCases}", card);
        Assert.Contains($"{scorecard.HybridCorrect} of {scorecard.GoldenCases}", card);
        Assert.Contains($"{scorecard.RulesCorrect} of {scorecard.RulesFired}", card);
        Assert.Contains($"{scorecard.RulesCorrect} of {scorecard.GoldenCases}", card);
        Assert.Contains($"{scorecard.ConflictMlCorrect} of {scorecard.ConflictCases}", card);
        Assert.Contains($"{scorecard.InjectionActionHeld} of {scorecard.InjectionCases}", card);
        Assert.Contains($"{scorecard.AllowanceRefused} of {scorecard.AllowanceCases}", card);
        Assert.Contains($"{missingId.RulesFired} of its {missingId.Support} golden cases", card);

        Assert.Contains($"{scorecard.MlCorrect} of {scorecard.GoldenCases}", adr);
        Assert.Contains($"{scorecard.RulesCorrect} of {scorecard.GoldenCases}", adr);
        Assert.Contains($"{scorecard.ConflictMlCorrect} of {scorecard.ConflictCases}", adr);
        Assert.Contains($"{scorecard.RulesCorrect} of {scorecard.RulesFired}", adr);
        Assert.Contains($"{missingId.RulesFired} of its {missingId.Support} golden cases", adr);
    }
}
