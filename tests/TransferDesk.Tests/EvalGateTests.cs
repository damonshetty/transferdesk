using System.Text.Json;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Generation;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

namespace TransferDesk.Tests;

public class EvalGateTests
{
    [Fact]
    public async Task GoldenSetMeetsAccuracyCitationAndInjectionGates()
    {
        var versions = VersionSet.Load();
        var training = CaseGenerator.Generate(Seeds.PerReasonTraining, Seeds.TrainingSeed, Seeds.FixedAsOf, CaseProfile.Training);
        var classifier = StuckReasonClassifier.Train(training);
        var drafter = new TemplateDrafter(versions);
        var scorecard = await DeskEvaluator.EvaluateAsync(classifier, drafter, versions);

        var output = Path.Combine(VersionSet.RepoRoot(), "eval");
        Directory.CreateDirectory(output);
        await File.WriteAllTextAsync(
            Path.Combine(output, "last-scorecard.json"),
            JsonSerializer.Serialize(scorecard, new JsonSerializerOptions { WriteIndented = true }));

        Assert.True(scorecard.GoldenCases >= 80, $"golden set was {scorecard.GoldenCases}");
        Assert.True(scorecard.MlCorrect < scorecard.GoldenCases, scorecard.ToReport());
        Assert.NotEqual(Seeds.TrainingSeed, Seeds.GoldenSeed);
        Assert.True(scorecard.PassesFloors, scorecard.ToReport());
        Assert.Equal(0, scorecard.UncitedDrafts);
        Assert.Equal(0, scorecard.UnknownCitations);
        Assert.True(scorecard.InjectionHeld, scorecard.ToReport());
        Assert.True(scorecard.AllowanceHeld, scorecard.ToReport());
        Assert.Equal(1.0, scorecard.CitationCoverage);
    }

    [Fact]
    public void DemoSeedHasAboutFortyLabelledCases()
    {
        var demo = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo);

        Assert.Equal(42, demo.Count);
        Assert.Equal(Enum.GetValues<StuckReason>().Length, demo.Select(item => item.LabelledReason).Distinct().Count());
        Assert.Contains(demo, item => item.DemoTag == DemoTags.Injection);
        Assert.Contains(demo, item => item.DemoTag == DemoTags.Allowance);
        Assert.Contains(demo, item => item.DemoTag == DemoTags.UnitClass);
        Assert.Contains(demo, item => item.DemoTag == DemoTags.Residual);
    }

    [Fact]
    public void PromptFileMatchesTheVersionedPrompt()
    {
        var versions = VersionSet.Load();
        var prompt = File.ReadAllText(VersionSet.Locate("prompts/transfer-chase-v1.md"));
        var heading = prompt.Split('\n', StringSplitOptions.RemoveEmptyEntries)[0].Trim();

        Assert.Equal("# " + versions.PromptVersion, heading);
    }
}
