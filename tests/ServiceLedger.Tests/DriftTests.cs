using System.Globalization;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class DriftTests
{
    [Fact]
    public void DriftReportsOnlyChangesRelativeToTheSuppliedBaseline()
    {
        using var fixture = new Fixture();
        using var previous = new Fixture();
        var baseline = previous.ReadJson("ledger.json");
        var services = baseline["services"]!.AsArray();
        services.RemoveAt(2);
        services[0]!["listings"]!.AsObject().Remove("floci");
        services[1]!["cliName"] = "old-name";
        previous.WriteJson("ledger.json", baseline);

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Equal((0, ""), fixture.Run(output, "drift", previous.Root));
        Assert.Contains("Added: Zulu Service", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Listings: Alpha Store", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("CLI: beta ALL: old-name -> beta-fixture", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Source:", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void DriftRejectsAPreviousLockThatDoesNotBelongToThePreviousLedger()
    {
        using var fixture = new Fixture();
        using var previous = new Fixture();
        const string path = "sources/sources.lock.json";
        previous.WriteText(path, previous.ReadText(path) + "\n");
        Assert.Equal((1, "Previous source lock does not match the previous ledger."),
            fixture.Run("drift", previous.Root));
    }
}
