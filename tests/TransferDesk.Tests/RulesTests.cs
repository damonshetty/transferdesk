using TransferDesk.Core.Classification;
using TransferDesk.Core.Domain;

namespace TransferDesk.Tests;

public class RulesTests
{
    [Fact]
    public void SingleChecklistSignalPredictsThatReason()
    {
        var result = RulesClassifier.Classify(new CaseSignals { ResidualCashNoted = true });

        Assert.False(result.Abstained);
        Assert.Equal(StuckReason.ResidualCash, result.Reason);
        Assert.Equal(0.95, result.Confidence);
    }

    [Fact]
    public void ConflictingSignalsAbstain()
    {
        var result = RulesClassifier.Classify(new CaseSignals
        {
            ResidualCashNoted = true,
            PartialUnitsReceived = true
        });

        Assert.True(result.Abstained);
        Assert.Null(result.Reason);
        Assert.Contains("conflict", result.Explanation, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NoSignalAbstains()
    {
        var result = RulesClassifier.Classify(new CaseSignals());
        Assert.True(result.Abstained);
    }
}
