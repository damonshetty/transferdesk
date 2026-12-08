namespace TransferDesk.Core.Domain;

public sealed record CaseEvent
{
    public required string EvidenceId { get; init; }
    public required DateTime OccurredUtc { get; init; }
    public required string Kind { get; init; }
    public required string Actor { get; init; }
    public required string Summary { get; init; }
    public required string Body { get; init; }
    public bool Trusted { get; init; } = true;
    public StuckReason? Supports { get; init; }
}
