using Microsoft.ML.Data;
using TransferDesk.Core.Domain;

namespace TransferDesk.Ml;

public sealed class FeatureRow
{
    public string Label { get; set; } = "";
    public float Isa { get; set; }
    public float Sipp { get; set; }
    public float Gia { get; set; }
    public float InSpecie { get; set; }
    public float InvalidOrMissingId { get; set; }
    public float CedingSilent { get; set; }
    public float UnitClassUnmapped { get; set; }
    public float ResidualCashNoted { get; set; }
    public float StaleAddress { get; set; }
    public float DuplicateRequest { get; set; }
    public float PartialUnitsReceived { get; set; }
    public float GoneAwayCode { get; set; }
    public float OutstandingAssetCount { get; set; }
    public float ResidualAmountStated { get; set; }
    public float DuplicateReferenceMatched { get; set; }
    public float DaysSinceLastCedingResponse { get; set; }
    public float ChaseCount { get; set; }
    public float DaysOpen { get; set; }

    public static readonly string[] FeatureNames =
    [
        nameof(Isa),
        nameof(Sipp),
        nameof(Gia),
        nameof(InSpecie),
        nameof(InvalidOrMissingId),
        nameof(CedingSilent),
        nameof(UnitClassUnmapped),
        nameof(ResidualCashNoted),
        nameof(StaleAddress),
        nameof(DuplicateRequest),
        nameof(PartialUnitsReceived),
        nameof(GoneAwayCode),
        nameof(OutstandingAssetCount),
        nameof(ResidualAmountStated),
        nameof(DuplicateReferenceMatched),
        nameof(DaysSinceLastCedingResponse),
        nameof(ChaseCount),
        nameof(DaysOpen)
    ];

    public static FeatureRow From(TransferCase transferCase)
    {
        var signals = transferCase.Signals;
        return new FeatureRow
        {
            Label = transferCase.LabelledReason.ToString(),
            Isa = transferCase.Wrapper == ProductWrapper.Isa ? 1 : 0,
            Sipp = transferCase.Wrapper == ProductWrapper.Sipp ? 1 : 0,
            Gia = transferCase.Wrapper == ProductWrapper.Gia ? 1 : 0,
            InSpecie = transferCase.Method == TransferMethod.InSpecie ? 1 : 0,
            InvalidOrMissingId = signals.InvalidOrMissingId ? 1 : 0,
            CedingSilent = signals.CedingSilent ? 1 : 0,
            UnitClassUnmapped = signals.UnitClassUnmapped ? 1 : 0,
            ResidualCashNoted = signals.ResidualCashNoted ? 1 : 0,
            StaleAddress = signals.StaleAddress ? 1 : 0,
            DuplicateRequest = signals.DuplicateRequest ? 1 : 0,
            PartialUnitsReceived = signals.PartialUnitsReceived ? 1 : 0,
            GoneAwayCode = signals.GoneAwayCode ? 1 : 0,
            OutstandingAssetCount = signals.OutstandingAssetCount / 4f,
            ResidualAmountStated = signals.ResidualAmountStated ? 1 : 0,
            DuplicateReferenceMatched = signals.DuplicateReferenceMatched ? 1 : 0,
            DaysSinceLastCedingResponse = signals.DaysSinceLastCedingResponse / 30f,
            ChaseCount = signals.ChaseCount / 5f,
            DaysOpen = signals.DaysOpen / 30f
        };
    }
}

public sealed class ReasonPrediction
{
    [ColumnName("PredictedLabel")]
    public string PredictedLabel { get; set; } = "";

    public float[] Score { get; set; } = [];
}
