namespace TransferDesk.Core.Domain;

public sealed record RunbookParagraph(string Id, StuckReason? Reason, string Text);

/// <summary>
/// High-level teaching notes for a fictional transfer desk.
/// They are not a provider procedure and they are not a statement of UK transfer rules.
/// </summary>
public static class Runbook
{
    public static readonly RunbookParagraph TeachingNote = new(
        "RB-NOTE-01",
        null,
        "Teaching note only. This is not a provider procedure, not tax advice, and not a statement of any firm's transfer rules.");

    private static readonly RunbookParagraph[] All =
    [
        new("RB-ID-01", StuckReason.MissingOrInvalidId,
            "Do not invent or complete an identifier. Ask the ceding scheme or the client for the missing or corrected reference, and wait until the reference on the instruction matches the case."),
        new("RB-ID-02", StuckReason.MissingOrInvalidId,
            "Record the request on the case. Do not progress the transfer while the identifier is still missing or marked invalid."),
        new("RB-SILENT-01", StuckReason.CedingSchemeNotResponding,
            "Chase the ceding scheme. Cite the date of the last chase and what was asked. Do not invent a response."),
        new("RB-SILENT-02", StuckReason.CedingSchemeNotResponding,
            "If the teaching SLA is breached and there is still no response, record an escalation for a person to make. Do not close the case as received."),
        new("RB-UNIT-01", StuckReason.UnitClassMappingNotFound,
            "Ask the ceding scheme for the unit or share class identifier exactly as they hold it. Do not guess a class or pick a near match."),
        new("RB-UNIT-02", StuckReason.UnitClassMappingNotFound,
            "Leave the line unmapped until a class identifier is on the case. Do not re-register the holding against a different class."),
        new("RB-CASH-01", StuckReason.ResidualCash,
            "Confirm the residual cash amount from the case file and ask the ceding scheme to pay that amount. Do not estimate a figure that is not written on the case."),
        new("RB-CASH-02", StuckReason.ResidualCash,
            "Do not treat residual cash as a reason to reverse assets that have already been re-registered."),
        new("RB-ADDR-01", StuckReason.StaleAddress,
            "Stop sending paper to the address on file when post has been returned or a gone-away flag is set. Ask for a current correspondence address."),
        new("RB-ADDR-02", StuckReason.StaleAddress,
            "Do not overwrite the address with a guess from a signature or an email footer."),
        new("RB-DUP-01", StuckReason.DuplicateRequest,
            "Do not open a second chase. Link this request to the existing one and close this case as a duplicate."),
        new("RB-DUP-02", StuckReason.DuplicateRequest,
            "Quote the existing request reference from the case file. Do not invent a reference."),
        new("RB-PART-01", StuckReason.PartialTransferReceived,
            "List the assets the case file says have arrived and the assets it says are still outstanding. Chase only the outstanding portion."),
        new("RB-PART-02", StuckReason.PartialTransferReceived,
            "Do not mark the transfer complete while the case file still lists an outstanding line.")
    ];

    public static IReadOnlyList<RunbookParagraph> For(StuckReason reason)
    {
        var specific = All.Where(p => p.Reason == reason).ToList();
        specific.Add(TeachingNote);
        return specific;
    }

    public static RunbookParagraph? Find(string id) =>
        All.Concat([TeachingNote]).FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
}
