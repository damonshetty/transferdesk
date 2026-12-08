using TransferDesk.Core.Classification;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Drafting;

namespace TransferDesk.Core.Desk;

public sealed class StoredCase
{
    public required TransferCase Case { get; set; }
    public required ClassificationResult Classification { get; set; }
    public required ActionDraft Draft { get; set; }
    public string Status { get; set; } = "Open";
    public string? SubmittedBody { get; set; }
    public string? Reviewer { get; set; }
    public string? DecisionNote { get; set; }
}

public interface IClock
{
    DateTime UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}

public sealed class FixedClock : IClock
{
    public FixedClock(DateTime utcNow) => UtcNow = utcNow;
    public DateTime UtcNow { get; }
}
