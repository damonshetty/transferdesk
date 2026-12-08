using TransferDesk.Core.Classification;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Privacy;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

namespace TransferDesk.Api;

public sealed class DeskAssembler
{
    private readonly StuckReasonClassifier _classifier;
    private readonly IActionDrafter _drafter;
    private readonly VersionSet _versions;

    public DeskAssembler(StuckReasonClassifier classifier, IActionDrafter drafter, VersionSet versions)
    {
        _classifier = classifier;
        _drafter = drafter;
        _versions = versions;
    }

    public async Task<StoredCase> BuildAsync(TransferCase raw, CancellationToken cancellationToken)
    {
        var rules = RulesClassifier.Classify(raw.Signals);
        var ml = _classifier.Predict(raw);
        var classification = HybridPolicy.Decide(rules, ml, _versions.ModelVersion, _versions.RulesVersion);
        var draft = await _drafter.DraftAsync(raw, classification.ChosenReason, cancellationToken);
        var secrets = PiiSecrets.From(raw);
        return new StoredCase
        {
            Case = PiiMasker.MaskCase(raw),
            Classification = classification,
            Draft = draft with { Body = PiiMasker.Mask(draft.Body, secrets) },
            Status = "Open"
        };
    }
}
