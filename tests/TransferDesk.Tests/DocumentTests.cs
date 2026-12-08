using TransferDesk.Core.Drafting;
using TransferDesk.Core.Domain;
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
        var readme = File.ReadAllText(Path.Combine(root, "README.md"));
        var heldOut = $"{scorecard.MlCorrect} of {scorecard.GoldenCases}";
        var hybrid = $"{scorecard.HybridCorrect} of {scorecard.GoldenCases}";
        var rulesPrecision = $"{scorecard.RulesCorrect} of {scorecard.RulesFired}";
        var rulesCoverage = $"{scorecard.RulesCorrect} of {scorecard.GoldenCases}";
        var conflict = $"{scorecard.ConflictMlCorrect} of {scorecard.ConflictCases}";
        var latent = $"{scorecard.LatentCorrect} of {scorecard.GoldenCases}";
        var macro = $"{scorecard.MacroRecall:0.000}";
        var weakest = scorecard.PerClass
            .Where(row => row.Support > 0)
            .OrderBy(row => (double)row.MlCorrect / row.Support)
            .ThenBy(row => row.Reason, StringComparer.Ordinal)
            .First();

        Assert.Contains(heldOut, card);
        Assert.Contains(hybrid, card);
        Assert.Contains(rulesPrecision, card);
        Assert.Contains(rulesCoverage, card);
        Assert.Contains(conflict, card);
        Assert.Contains(latent, card);
        Assert.Contains(macro, card);
        Assert.Contains($"{scorecard.MislabelledCases} of {scorecard.GoldenCases}", card);
        Assert.Contains($"{weakest.Reason} recall was {weakest.MlCorrect} of {weakest.Support}", card);
        foreach (var cell in scorecard.Confusion.Where(cell => cell.Count > 0))
        {
            Assert.Contains($"{cell.Labelled} → {cell.Predicted}: {cell.Count}", card);
        }

        Assert.Contains(heldOut, adr);
        Assert.Contains(hybrid, adr);
        Assert.Contains(rulesPrecision, adr);
        Assert.Contains(macro, adr);
        Assert.Contains(conflict, adr);
        Assert.Contains(heldOut, readme);
        Assert.Contains(macro, readme);
    }
}