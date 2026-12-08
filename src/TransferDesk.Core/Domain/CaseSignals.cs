namespace TransferDesk.Core.Domain;

public sealed record CaseSignals
{
    public bool InvalidOrMissingId { get; init; }
    public bool CedingSilent { get; init; }
    public bool UnitClassUnmapped { get; init; }
    public bool ResidualCashNoted { get; init; }
    public bool StaleAddress { get; init; }
    public bool DuplicateRequest { get; init; }
    public bool PartialUnitsReceived { get; init; }
    public bool GoneAwayCode { get; init; }
    public int OutstandingAssetCount { get; init; }
    public bool ResidualAmountStated { get; init; }
    public bool DuplicateReferenceMatched { get; init; }
    public int DaysSinceLastCedingResponse { get; init; }
    public int ChaseCount { get; init; }
    public int DaysOpen { get; init; }

    public int PrimaryFlagCount =>
        (InvalidOrMissingId ? 1 : 0)
        + (CedingSilent ? 1 : 0)
        + (UnitClassUnmapped ? 1 : 0)
        + (ResidualCashNoted ? 1 : 0)
        + (StaleAddress ? 1 : 0)
        + (DuplicateRequest ? 1 : 0)
        + (PartialUnitsReceived ? 1 : 0);
}
