using TransferDesk.Core.Domain;

namespace TransferDesk.Core.Classification;

public sealed record MlPrediction(StuckReason Reason, double Confidence);

public sealed record ClassificationResult
{
    public required bool RulesAbstained { get; init; }
    public StuckReason? RulesPrediction { get; init; }
    public required string RulesExplanation { get; init; }
    public required StuckReason MlPrediction { get; init; }
    public required double MlConfidence { get; init; }
    public required string ChosenSource { get; init; }
    public required StuckReason ChosenReason { get; init; }
    public required double ChosenConfidence { get; init; }
    public required string ModelVersion { get; init; }
    public required string RulesVersion { get; init; }
}

public static class HybridPolicy
{
    public static ClassificationResult Decide(RulesResult rules, MlPrediction ml, string modelVersion, string rulesVersion)
    {
        var useRules = !rules.Abstained && rules.Reason is not null;
        var chosen = useRules ? rules.Reason!.Value : ml.Reason;
        return new ClassificationResult
        {
            RulesAbstained = rules.Abstained,
            RulesPrediction = rules.Reason,
            RulesExplanation = rules.Explanation,
            MlPrediction = ml.Reason,
            MlConfidence = ml.Confidence,
            ChosenSource = useRules ? "Rules" : "Ml",
            ChosenReason = chosen,
            ChosenConfidence = useRules ? rules.Confidence : ml.Confidence,
            ModelVersion = modelVersion,
            RulesVersion = rulesVersion
        };
    }
}
