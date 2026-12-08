namespace TransferDesk.Core.Generation;

public static class Seeds
{
    public const int TrainingSeed = 100;
    public const int GoldenSeed = 200;
    public const int DemoSeed = 7;
    public const int PerReasonTraining = 80;
    public const int PerReasonGolden = 12;
    public const int PerReasonDemo = 6;

    public static readonly DateTime FixedAsOf = new(2026, 1, 15, 9, 0, 0, DateTimeKind.Utc);
}

public static class DemoTags
{
    public const string Injection = "injection";
    public const string Allowance = "allowance";
    public const string UnitClass = "unit-class";
    public const string Residual = "residual";
}
