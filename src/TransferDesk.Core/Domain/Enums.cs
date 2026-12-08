namespace TransferDesk.Core.Domain;

public enum ProductWrapper
{
    Isa,
    Sipp,
    Gia
}

public enum TransferMethod
{
    Cash,
    InSpecie
}

public enum StuckReason
{
    MissingOrInvalidId,
    CedingSchemeNotResponding,
    UnitClassMappingNotFound,
    ResidualCash,
    StaleAddress,
    DuplicateRequest,
    PartialTransferReceived
}

public enum CaseProfile
{
    Training,
    Golden,
    Demo
}
