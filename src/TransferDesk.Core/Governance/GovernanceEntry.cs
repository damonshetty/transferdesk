namespace TransferDesk.Core.Governance;

public sealed record GovernanceEntry
{
    public long Id { get; init; }
    public required DateTime OccurredUtc { get; init; }
    public required string CaseId { get; init; }
    public required string ModelVersion { get; init; }
    public required string PromptVersion { get; init; }
    public required string RulesVersion { get; init; }
    public required string DrafterVersion { get; init; }
    public required string EvidenceIds { get; init; }
    public required string Decision { get; init; }
    public required string Reviewer { get; init; }
    public required string Action { get; init; }
    public required string DraftText { get; init; }
    public string? Note { get; init; }
}
