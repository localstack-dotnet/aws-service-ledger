using System.Text.Json.Nodes;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class BootstrapTests
{
    private const string Baseline = "sources/bootstrap-ledger.json";

    [Theory]
    [InlineData("1.0.0", false)]
    [InlineData("1.1.0", true)]
    public void OnlyBootstrapRestrictsAdmissionToImportedRows(string release, bool expands)
    {
        using var fixture = new Fixture();
        var previous = EnableBootstrap(fixture, release);
        var aliases = fixture.ReadJson("aliases.json");
        aliases["excludedServices"]!.AsObject().Clear();
        fixture.WriteJson("aliases.json", aliases);

        Assert.Equal((0, ""), fixture.Run("generate"));
        var rows = fixture.ReadJson("ledger.json")["services"]!.AsArray();
        (string, int)[] expected = expands
            ? [("Alpha Store", 0), ("beta ALL", 1), ("Zulu Service", 2), ("Excluded Sample", 3)]
            : [("Alpha Store", 0), ("beta ALL", 1), ("Zulu Service", 2)];
        Assert.Equal(expected, rows.Select(row =>
            (row!["serviceId"]!.GetValue<string>(), row["enum"]!["ordinal"]!.GetValue<int>())));
        Assert.Equal((0, ""), fixture.Run("verify", previous));
    }

    [Fact]
    public void BootstrapRequiresAnExplicitVerificationBaseline()
    {
        using var fixture = new Fixture();
        EnableBootstrap(fixture, "1.0.0");
        Assert.Equal((1, "The 1.0.0 bootstrap requires an explicit ledger baseline for verify."), fixture.Run("verify"));
    }

    [Theory]
    [InlineData("working", "Missing released service 'Alpha Store'.\n"
        + "Changed released enum identity for 'beta ALL' from BetaAll=1 to Changed=7.")]
    [InlineData("baseline", "Missing released service 'Alpha Store'.\n"
        + "Changed released enum identity for 'beta ALL' from BetaAll=1 to Changed=7.")]
    public void BootstrapRejectsAnAlteredWorkingLedgerOrSuppliedBaseline(string altered, string error)
    {
        using var fixture = new Fixture();
        var previous = EnableBootstrap(fixture, "1.0.0");
        Assert.Equal((0, ""), fixture.Run("generate"));
        var path = altered == "working" ? "ledger.json" : previous;
        var candidate = fixture.ReadJson(path);
        var rows = candidate["services"]!.AsArray();
        rows.RemoveAt(0);
        rows[0]!["enum"]!["name"] = "Changed";
        rows[0]!["enum"]!["ordinal"] = 7;
        fixture.WriteJson(path, candidate);

        Assert.Equal((1, error), fixture.Run("verify", previous));
    }

    [Fact]
    public void BootstrapRejectsAnExtraRowEvenWithRegeneratedArtifacts()
    {
        using var fixture = new Fixture();
        var previous = EnableBootstrap(fixture, "1.1.0");
        var aliases = fixture.ReadJson("aliases.json");
        aliases["excludedServices"]!.AsObject().Clear();
        fixture.WriteJson("aliases.json", aliases);
        Assert.Equal((0, ""), fixture.Run("generate"));
        SetRelease(fixture, "1.0.0");

        Assert.Equal((1, "Unexpected bootstrap service 'Excluded Sample'."), fixture.Run("verify", previous));
    }

    [Fact]
    public void BootstrapDataPreservesImportedIdentitiesAndDerivesOnlyApprovedCliChanges()
    {
        var files = new CatalogFiles(Fixture.Repository);
        var actual = files.Parse<Ledger>("ledger.json", CatalogFiles.LedgerSchema).Services;
        var imported = files.Parse<Ledger>(Baseline, CatalogFiles.LedgerSchema).Services;

        Assert.Equal(Enumerable.Range(0, 133), actual.Select(row => row.Enum.Ordinal));
        Assert.Equal(imported.Select(row => (row.ServiceId, row.Enum)), actual.Select(row => (row.ServiceId, row.Enum)));
        Assert.Equal([("ElasticSearch", "elasticsearch", "es"), ("EventBridge", "eventbridge", "events")],
            imported.Zip(actual).Where(pair => pair.First.CliName != pair.Second.CliName)
                .Select(pair => (pair.First.Enum.Name, pair.First.CliName, pair.Second.CliName)));
        Assert.Equal(["ElasticTranscoder", "Es", "IoTAnalytics", "IoTEvents", "IoTEventsData", "Qldb", "QldbSession"],
            actual.Where(row => row.Lifecycle.State == LifecycleState.RemovedFromAwsSdk)
                .Select(row => row.Enum.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void BootstrapDataUsesApprovedListingKeys()
    {
        var files = new CatalogFiles(Fixture.Repository);
        var rows = files.Parse<Ledger>("ledger.json", CatalogFiles.LedgerSchema).Services;
        var aliases = files.Parse<Aliases>(CatalogFiles.AliasesPath, "aliases.schema.json");
        var ids = rows.Select(row => row.ServiceId).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(117, rows.Count(row => row.Listings.ContainsKey("localstack-current")));
        Assert.Equal(36, rows.Count(row => row.Listings.ContainsKey("localstack-legacy")));
        Assert.Equal(101, rows.Count(row => row.Listings.ContainsKey("floci")));
        Assert.Equal(14, rows.Count(row => !row.Listings.ContainsKey("localstack-current") && !row.Listings.ContainsKey("floci")));
        Assert.Equal((3, 3, 22, 1), (aliases.CliName.Count,
            aliases.VendorKeys["localstack-current"].Count + aliases.VendorKeys["localstack-legacy"].Count,
            aliases.VendorKeys["floci"].Count, aliases.IgnoredVendorKeys["floci"].Count));
        foreach (var (vendor, keys) in aliases.VendorKeys)
        {
            foreach (var (key, decision) in keys)
            {
                Assert.Equal(decision.ServiceIds.Where(ids.Contains).Order(StringComparer.Ordinal),
                    rows.Where(row => row.Listings.TryGetValue(vendor, out var listing) && listing.Keys.Contains(key, StringComparer.Ordinal))
                        .Select(row => row.ServiceId).Order(StringComparer.Ordinal));
            }
        }

        var sts = Assert.Single(rows, row => row.ServiceId == "STS").Listings["floci"];
        Assert.Equal(["sts"], sts.Keys);
        Assert.Equal("iam", sts.ConfigKey);
        Assert.Empty(Assert.Single(rows, row => row.ServiceId == "ES").Listings);
    }

    private static string EnableBootstrap(Fixture fixture, string release)
    {
        var ledger = fixture.ReadJson("ledger.json");
        foreach (var row in ledger["services"]!.AsArray())
        {
            row!["addedIn"] = "1.0.0";
        }

        fixture.WriteJson(Baseline, ledger);
        fixture.WriteJson("previous.json", ledger);
        fixture.WriteJson("ledger.json", ledger);
        SetRelease(fixture, release);
        return "previous.json";
    }

    private static void SetRelease(Fixture fixture, string release)
    {
        const string lockPath = "sources/sources.lock.json";
        var sourceLock = fixture.ReadJson(lockPath);
        sourceLock["ledgerRelease"] = release;
        fixture.WriteJson(lockPath, sourceLock);
    }
}
