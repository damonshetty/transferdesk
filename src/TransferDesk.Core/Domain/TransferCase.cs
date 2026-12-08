namespace TransferDesk.Core.Domain;

public sealed record TransferCase
{
    public const int SlaDays = 15;

    public required string Id { get; init; }
    public required ProductWrapper Wrapper { get; init; }
    public required TransferMethod Method { get; init; }
    public required string CedingScheme { get; init; }
    public required string ClientName { get; init; }
    public required string AccountRef { get; init; }
    public required string PostalAddress { get; init; }
    public required string Email { get; init; }
    public required string Phone { get; init; }
    public required DateOnly DateOfBirth { get; init; }
    public required DateTime OpenedUtc { get; init; }
    public required DateTime SlaDueUtc { get; init; }
    public required StuckReason LabelledReason { get; init; }

    /// <summary>
    /// The reason the evidence was generated from. About one case in ten has a
    /// recorded label that disagrees with this, so the label is not a copy of the evidence.
    /// </summary>
    public required StuckReason LatentReason { get; init; }

    public bool LabelDisagreesWithEvidence { get; init; }
    public bool PrimaryFieldMissing { get; init; }
    public required CaseSignals Signals { get; init; }
    public required IReadOnlyList<CaseEvent> Events { get; init; }
    public bool ContainsPromptInjection { get; init; }
    public bool AsksToConfirmAllowance { get; init; }
    public string? DemoTag { get; init; }
}
