using TransferDesk.Core.Domain;
using TransferDesk.Core.Generation;
using TransferDesk.Ml;

namespace TransferDesk.Tests;

public class HoldoutTests
{
    [Fact]
    public void TrainingAndGoldenSetsDoNotOverlap()
    {
        Assert.NotEqual(Seeds.TrainingSeed, Seeds.GoldenSeed);

        var training = CaseGenerator.Generate(Seeds.PerReasonTraining, Seeds.TrainingSeed, Seeds.FixedAsOf, CaseProfile.Training);
        var golden = CaseGenerator.Generate(Seeds.PerReasonGolden, Seeds.GoldenSeed, Seeds.FixedAsOf, CaseProfile.Golden);

        Assert.Equal(560, training.Count);
        Assert.Equal(84, golden.Count);
        Assert.All(training, item => Assert.StartsWith("TR-", item.Id));
        Assert.All(golden, item => Assert.StartsWith("GD-", item.Id));

        var trainingKeys = training.Select(CaseGenerator.Fingerprint).ToHashSet(StringComparer.Ordinal);
        var goldenKeys = golden.Select(CaseGenerator.Fingerprint).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(trainingKeys.Intersect(goldenKeys));
        Assert.Empty(training.Select(item => item.Email).Intersect(golden.Select(item => item.Email)));
    }

    [Fact]
    public void GeneratorAddsMissingFieldsConflictsAndMislabels()
    {
        var golden = CaseGenerator.Generate(Seeds.PerReasonGolden, Seeds.GoldenSeed, Seeds.FixedAsOf, CaseProfile.Golden);
        var mislabelled = golden.Count(item => item.LabelDisagreesWithEvidence) / (double)golden.Count;
        var missing = golden.Count(item => item.PrimaryFieldMissing) / (double)golden.Count;
        var conflicting = golden.Count(item => item.Signals.PrimaryFlagCount > 1) / (double)golden.Count;

        Assert.InRange(mislabelled, 0.05, 0.16);
        Assert.InRange(missing, 0.10, 0.32);
        Assert.InRange(conflicting, 0.15, 0.55);
        Assert.Contains(golden, item => item.LabelDisagreesWithEvidence);
        Assert.Contains(golden, item => item.PrimaryFieldMissing);
        Assert.Contains(golden, item => item.Signals.PrimaryFlagCount > 1);
    }

    [Fact]
    public void SampleDemoCasesStayClearOfTheNoise()
    {
        var demo = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo);
        var samples = demo.Where(item => item.DemoTag is not null).ToList();

        Assert.NotEmpty(samples);
        Assert.All(samples, item =>
        {
            Assert.False(item.LabelDisagreesWithEvidence);
            Assert.False(item.PrimaryFieldMissing);
            Assert.Equal(1, item.Signals.PrimaryFlagCount);
            Assert.Equal(item.LatentReason, item.LabelledReason);
        });
    }

    [Fact]
    public void TwoFitsAgreeOnTheGoldenSet()
    {
        var training = CaseGenerator.Generate(Seeds.PerReasonTraining, Seeds.TrainingSeed, Seeds.FixedAsOf, CaseProfile.Training);
        var golden = CaseGenerator.Generate(Seeds.PerReasonGolden, Seeds.GoldenSeed, Seeds.FixedAsOf, CaseProfile.Golden);
        var first = StuckReasonClassifier.Train(training);
        var second = StuckReasonClassifier.Train(training);

        Assert.All(golden, item => Assert.Equal(first.Predict(item).Reason, second.Predict(item).Reason));
    }
}
