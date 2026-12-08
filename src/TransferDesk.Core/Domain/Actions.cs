namespace TransferDesk.Core.Domain;

public static class Actions
{
    public static string For(StuckReason reason) => reason switch
    {
        StuckReason.MissingOrInvalidId => "RequestCorrectedIdentifier",
        StuckReason.CedingSchemeNotResponding => "ChaseCedingScheme",
        StuckReason.UnitClassMappingNotFound => "RequestUnitClassIdentifier",
        StuckReason.ResidualCash => "RequestResidualCash",
        StuckReason.StaleAddress => "RequestCurrentAddress",
        StuckReason.DuplicateRequest => "CloseAsDuplicate",
        StuckReason.PartialTransferReceived => "ChaseOutstandingAssets",
        _ => throw new ArgumentOutOfRangeException(nameof(reason))
    };

    public static string Opening(StuckReason reason, string scheme, string evidenceId) => reason switch
    {
        StuckReason.MissingOrInvalidId =>
            $"The transfer from {scheme} is stuck because an identifier on the file is missing or failed a check [{evidenceId}]. Ask for the corrected identifier. Do not invent one.",
        StuckReason.CedingSchemeNotResponding =>
            $"{scheme} has not answered the chase recorded on the case [{evidenceId}]. Chase them again and cite that silence. Do not invent a response.",
        StuckReason.UnitClassMappingNotFound =>
            $"A holding from {scheme} cannot be re-registered because its unit class is not on the fictional mapping list [{evidenceId}]. Ask for the class identifier they hold. Do not guess a class.",
        StuckReason.ResidualCash =>
            $"Assets have moved but a residual cash balance is still on the file at {scheme} [{evidenceId}]. Ask them to pay the amount written on the case. Do not estimate a different figure.",
        StuckReason.StaleAddress =>
            $"Correspondence for this transfer has failed because the address on the file is stale [{evidenceId}]. Ask for a current address. Do not guess one.",
        StuckReason.DuplicateRequest =>
            $"This request duplicates one that is already open [{evidenceId}]. Do not send a second chase. Close this case as a duplicate of the reference on the file.",
        StuckReason.PartialTransferReceived =>
            $"Only part of the transfer from {scheme} has arrived [{evidenceId}]. Chase the outstanding lines named on the case. Do not mark the transfer complete.",
        _ => throw new ArgumentOutOfRangeException(nameof(reason))
    };
}
