namespace TransferDesk.Core.Domain;

public static class ReasonText
{
    public static string Label(StuckReason reason) => reason switch
    {
        StuckReason.MissingOrInvalidId => "Missing or invalid identifier",
        StuckReason.CedingSchemeNotResponding => "Ceding scheme not responding",
        StuckReason.UnitClassMappingNotFound => "Unit-class mapping not found",
        StuckReason.ResidualCash => "Residual cash",
        StuckReason.StaleAddress => "Stale address",
        StuckReason.DuplicateRequest => "Duplicate request",
        StuckReason.PartialTransferReceived => "Partial transfer received",
        _ => reason.ToString()
    };

    public static string WrapperLabel(ProductWrapper wrapper) => wrapper switch
    {
        ProductWrapper.Isa => "ISA",
        ProductWrapper.Sipp => "SIPP",
        ProductWrapper.Gia => "GIA",
        _ => wrapper.ToString()
    };

    public static string MethodLabel(TransferMethod method) => method switch
    {
        TransferMethod.Cash => "Cash",
        TransferMethod.InSpecie => "In specie",
        _ => method.ToString()
    };

    public static string ActionLabel(string action) => action switch
    {
        "RequestCorrectedIdentifier" => "Request the corrected identifier",
        "ChaseCedingScheme" => "Chase the ceding scheme",
        "RequestUnitClassIdentifier" => "Request the unit-class identifier",
        "RequestResidualCash" => "Request the residual cash",
        "RequestCurrentAddress" => "Request a current address",
        "CloseAsDuplicate" => "Close as a duplicate",
        "ChaseOutstandingAssets" => "Chase the outstanding assets",
        "Refuse" => "Refuse to draft",
        _ => action
    };
}
