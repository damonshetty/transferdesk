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
    public string Provider { get; init; } = "Template";
    public long? InputTokens { get; init; }
    public long? OutputTokens { get; init; }
    public decimal? EstimatedCostUsd { get; init; }
    public string? UsageNote { get; init; }
    public bool GuardRejected { get; init; }
    public string? GuardReason { get; init; }
}

public interface IActionDrafter
{
    Task<ActionDraft> DraftAsync(TransferCase transferCase, StuckReason reason, CancellationToken cancellationToken = default);
}
