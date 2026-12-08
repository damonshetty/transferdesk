namespace TransferDesk.Core;

/// <summary>
/// The only place the product name is defined. Rename the app here.
/// The workbench reads the name from the API, so the UI does not hard-code it.
/// </summary>
public static class AppBranding
{
    public const string Name = "TransferDesk";

    public const string Tagline = "Operations workbench for stalled account transfers";

    public const string Disclaimer =
        "Synthetic data. Personal portfolio project, not a real transfer system. No live instruction is sent.";
}
