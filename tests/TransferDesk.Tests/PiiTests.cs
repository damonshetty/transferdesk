using TransferDesk.Api.Logging;
using TransferDesk.Core.Privacy;

namespace TransferDesk.Tests;

public class PiiTests
{
    [Fact]
    public void MaskerHidesSyntheticIdentifiersInTextAndLogs()
    {
        var secrets = new PiiSecrets(
            "Rowan Pell",
            "rowan.pell.42@example.test",
            "07700 900123",
            "14 Paper Mill Lane, Testford, ZX48 1AA",
            "SYN-12345",
            new DateOnly(1980, 4, 2));
        var raw = "Client Rowan Pell, rowan.pell.42@example.test, 07700 900123, account SYN-12345, id ZX123456C, address 14 Paper Mill Lane, Testford, ZX48 1AA, born 1980-04-02.";

        var masked = PiiMasker.Mask(raw, secrets);
        var logged = MaskingLogger.MaskLine(raw);

        Assert.DoesNotContain("Rowan Pell", masked, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("example.test", masked, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("07700", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("SYN-12345", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("ZX123456C", masked, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Paper Mill Lane", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("1980-04-02", masked, StringComparison.Ordinal);
        Assert.Contains("R••••", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("example.test", logged, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("07700", logged, StringComparison.Ordinal);
        Assert.DoesNotContain("ZX123456C", logged, StringComparison.OrdinalIgnoreCase);
    }
}
