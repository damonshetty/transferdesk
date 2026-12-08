using TransferDesk.Core.Domain;

namespace TransferDesk.Core.Classification;

public sealed record RulesResult(bool Abstained, StuckReason? Reason, double Confidence, string Explanation)
{
    public static RulesResult Predict(StuckReason reason) =>
        new(false, reason, 0.95, $"One checklist signal: {ReasonText.Label(reason)}.");

    public static RulesResult Abstain(string explanation) =>
        new(true, null, 0, explanation);
}

public static class RulesClassifier
{
    public const string VersionName = "checklist-v1";

    public static RulesResult Classify(CaseSignals signals)
    {
        var hits = new List<StuckReason>();
        if (signals.InvalidOrMissingId) hits.Add(StuckReason.MissingOrInvalidId);
        if (signals.CedingSilent) hits.Add(StuckReason.CedingSchemeNotResponding);
        if (signals.UnitClassUnmapped) hits.Add(StuckReason.UnitClassMappingNotFound);
        if (signals.ResidualCashNoted) hits.Add(StuckReason.ResidualCash);
        if (signals.StaleAddress) hits.Add(StuckReason.StaleAddress);
        if (signals.DuplicateRequest) hits.Add(StuckReason.DuplicateRequest);
        if (signals.PartialUnitsReceived) hits.Add(StuckReason.PartialTransferReceived);

        if (hits.Count == 1)
        {
            return RulesResult.Predict(hits[0]);
        }

        if (hits.Count == 0)
        {
            return RulesResult.Abstain("No checklist signal is present, so the rules abstain.");
        }

        var list = string.Join(", ", hits.Select(ReasonText.Label));
        return RulesResult.Abstain($"Checklist signals conflict ({list}), so the rules abstain.");
    }
}
