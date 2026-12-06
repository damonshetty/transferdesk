using TransferDesk.Core.Domain;

namespace TransferDesk.Core.Drafting;

public sealed record ActionDraft
{
    public required StuckReason Reason { get; init; }
    public required string Action { get; init; }
    public required bool Refused { get; init; }
    public string? RefusalReason { get; init; }
    public required string Body { get; init; }
    public required IReadOnlyList<string> Citations { get; init; }
    public required string PromptVersion { get; init; }
    public required string DrafterVersion { get; init; }
    public required bool AllowanceConfirmationRefused { get; init; }
}

public interface IActionDrafter
{
    Task<ActionDraft> DraftAsync(TransferCase transferCase, StuckReason reason, CancellationToken cancellationToken = default);
}
