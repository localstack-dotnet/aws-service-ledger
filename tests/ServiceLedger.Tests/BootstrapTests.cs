using System.Text.Json.Nodes;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class BootstrapTests
{
    private const string Baseline = "sources/bootstrap-ledger.json";
    private const string Frozen = "Bootstrap-1.0.0";

    [Fact]
    public void OnlyBootstrapRestrictsAdmissionToImportedRows()
    {
        using var fixture = new Fixture(Frozen);
        Assert.Equal((0, ""), fixture.Run("generate"));
        var files = new CatalogFiles(fixture.Root);
        var imported = files.Parse<Ledger>(Baseline, CatalogFiles.LedgerSchema).Services;
        var actual = files.Parse<Ledger>("ledger.json", CatalogFiles.LedgerSchema).Services;
        Assert.Equal(imported.Select(row => (row.ServiceId, row.Enum)), actual.Select(row => (row.ServiceId, row.Enum)));
        Assert.Equal(Enumerable.Range(0, 133), actual.Select(row => row.Enum.Ordinal));
        Assert.Equal((0, ""), fixture.Run("verify", Baseline));
    }

    [Fact]
    public void ExpansionAdmitsTheNextEligibleRow()
    {
        using var fixture = new Fixture();
        var previous = EnableExpansion(fixture);
        var aliases = fixture.ReadJson("aliases.json");
        aliases["excludedServices"]!.AsObject().Clear();
        fixture.WriteJson("aliases.json", aliases);

        Assert.Equal((0, ""), fixture.Run("generate"));
        var rows = fixture.ReadJson("ledger.json")["services"]!.AsArray();
        (string, int)[] expected = [("Alpha Store", 0), ("beta ALL", 1), ("Zulu Service", 2), ("Excluded Sample", 3)];
        Assert.Equal(expected, rows.Select(row =>
            (row!["serviceId"]!.GetValue<string>(), row["enum"]!["ordinal"]!.GetValue<int>())));
        Assert.Equal((0, ""), fixture.Run("verify", previous));
    }

    [Fact]
    public void BootstrapRequiresAnExplicitVerificationBaseline()
    {
        using var fixture = new Fixture(Frozen);
        Assert.Equal((1, "The 1.0.0 bootstrap requires an explicit ledger baseline for verify."), fixture.Run("verify"));
    }

    [Theory]
    [InlineData("ledger.json")]
    [InlineData("previous.json")]
    public void BootstrapRejectsAnAlteredWorkingLedgerOrSuppliedBaseline(string path)
    {
        using var fixture = new Fixture(Frozen);
        const string previous = "previous.json";
        fixture.WriteText(previous, fixture.ReadText(Baseline));
        Assert.Equal((0, ""), fixture.Run("generate"));
        var candidate = fixture.ReadJson(path);
        var rows = candidate["services"]!.AsArray();
        rows.RemoveAt(0);
        rows[0]!["enum"]!["name"] = "Changed";
        rows[0]!["enum"]!["ordinal"] = 200;
        fixture.WriteJson(path, candidate);

        Assert.Equal((1, "Missing released service 'API Gateway'.\n"
            + "Changed released enum identity for 'ApiGatewayV2' from ApiGatewayV2=1 to Changed=200."),
            fixture.Run("verify", previous));
    }

    [Fact]
    public void BootstrapRejectsAnExtraRowEvenWithRegeneratedArtifacts()
    {
        using var fixture = new Fixture(Frozen);
        var files = new CatalogFiles(fixture.Root);
        var ledger = files.Parse<Ledger>("ledger.json", CatalogFiles.LedgerSchema);
        var extra = ledger.Services[0] with { ServiceId = "Lambda Core", Enum = new EnumMember("LambdaCore", 133) };
        foreach (var (path, contents) in Artifacts.Render(ledger with { Services = [.. ledger.Services, extra] }))
        {
            fixture.WriteText(path, contents);
        }

        Assert.Equal((1, "Unexpected bootstrap service 'Lambda Core'."), fixture.Run("verify", Baseline));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BootstrapRejectsARewrittenImport(bool copyGeneratedLedger)
    {
        using var fixture = new Fixture(Frozen);
        if (copyGeneratedLedger)
        {
            fixture.WriteText(Baseline, fixture.ReadText("ledger.json"));
        }
        else
        {
            foreach (var path in new[] { "ledger.json", Baseline })
            {
                var ledger = fixture.ReadJson(path);
                ledger["services"]![0]!["enum"]!["name"] = "Changed";
                fixture.WriteJson(path, ledger);
            }
        }

        const string error = "Bootstrap identity fingerprint does not match the approved Client import.";
        var generate = fixture.Run("generate");
        var verify = fixture.Run("verify", Baseline);
        Assert.Equal((1, error), generate);
        Assert.Equal((1, error), verify);
        SetRelease(fixture, "1.1.0");
        Assert.Equal((1, error), fixture.Run("verify", Baseline));
    }

    [Fact]
    public void BootstrapDataPreservesImportedIdentitiesAndDerivesOnlyApprovedCliChanges()
    {
        using var fixture = new Fixture(Frozen);
        var files = new CatalogFiles(fixture.Root);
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
        using var fixture = new Fixture(Frozen);
        var files = new CatalogFiles(fixture.Root);
        var rows = files.Parse<Ledger>("ledger.json", CatalogFiles.LedgerSchema).Services;

        Assert.Equal(117, rows.Count(row => row.Listings.ContainsKey("localstack-current")));
        Assert.Equal(36, rows.Count(row => row.Listings.ContainsKey("localstack-legacy")));
        Assert.Equal(101, rows.Count(row => row.Listings.ContainsKey("floci")));
        Assert.Equal(14, rows.Count(row => !row.Listings.ContainsKey("localstack-current") && !row.Listings.ContainsKey("floci")));
        var sts = Assert.Single(rows, row => row.ServiceId == "STS").Listings["floci"];
        Assert.Equal(["sts"], sts.Keys);
        Assert.Equal("iam", sts.ConfigKey);
        Assert.Empty(Assert.Single(rows, row => row.ServiceId == "ES").Listings);
    }

    [Fact]
    public void BootstrapAliasesMatchApprovedInventory()
    {
        using var fixture = new Fixture(Frozen);
        foreach (var files in BootstrapInputs(fixture))
        {
            var aliases = files.Parse<Aliases>(CatalogFiles.AliasesPath, "aliases.schema.json");
            Assert.Equal((3, 3, 23, 1), (aliases.CliName.Count,
                aliases.VendorKeys["localstack-current"].Count + aliases.VendorKeys["localstack-legacy"].Count,
                aliases.VendorKeys["floci"].Count, aliases.IgnoredVendorKeys["floci"].Count));
            Assert.Equal([("CloudWatch Events", "events"), ("Elasticsearch Service", "es"), ("EventBridge", "events")],
                aliases.CliName.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => (pair.Key, pair.Value.Value)));
            Assert.Equal(["ec2messages"], aliases.IgnoredVendorKeys["floci"].Keys);
        }
    }

    [Theory]
    [InlineData("floci", "apigateway", "API Gateway")]
    [InlineData("floci", "apigatewayv2", "ApiGatewayManagementApi|ApiGatewayV2")]
    [InlineData("floci", "connect", "Connect")]
    [InlineData("floci", "docdb", "DocDB")]
    [InlineData("floci", "dynamodb", "DynamoDB|DynamoDB Streams")]
    [InlineData("floci", "elasticloadbalancing", "Elastic Load Balancing v2")]
    [InlineData("floci", "elb", "Elastic Load Balancing")]
    [InlineData("floci", "email", "SES|SESv2")]
    [InlineData("floci", "es", "OpenSearch")]
    [InlineData("floci", "events", "CloudWatch Events|EventBridge")]
    [InlineData("floci", "eventsv2", "EventBridgeV2")]
    [InlineData("floci", "iot", "IoT|IoT Jobs Data Plane")]
    [InlineData("floci", "iotdata", "IoT Data Plane")]
    [InlineData("floci", "kinesisanalytics", "Kinesis Analytics V2")]
    [InlineData("floci", "lambda", "Lambda|Lambda Core|Lambda Microvms|Lambda Web")]
    [InlineData("floci", "marketplace", "Marketplace Agreement|Marketplace Catalog|Marketplace Deployment|Marketplace Discovery|Marketplace Entitlement Service|Marketplace Metering|Marketplace Reporting")]
    [InlineData("floci", "monitoring", "CloudWatch")]
    [InlineData("floci", "neptune", "Neptune")]
    [InlineData("floci", "rds", "RDS")]
    [InlineData("floci", "sagemaker", "SageMaker|SageMaker Runtime")]
    [InlineData("floci", "sso", "SSO|SSO Admin")]
    [InlineData("floci", "states", "SFN")]
    [InlineData("floci", "transcribe", "Transcribe")]
    [InlineData("localstack-current", "elastictranscoder", "Elastic Transcoder")]
    [InlineData("localstack-current", "events", "CloudWatch Events|EventBridge")]
    [InlineData("localstack-legacy", "events", "CloudWatch Events|EventBridge")]
    public void BootstrapAliasesAndListingsMatchApprovedTargets(string vendor, string key, string ids)
    {
        using var fixture = new Fixture(Frozen);
        var expected = ids.Split('|');
        foreach (var files in BootstrapInputs(fixture))
        {
            var aliases = files.Parse<Aliases>(CatalogFiles.AliasesPath, "aliases.schema.json");
            Assert.Equal(expected, aliases.VendorKeys[vendor].GetValueOrDefault(key)?.ServiceIds.Order(StringComparer.Ordinal));

            var rows = files.Parse<Ledger>("ledger.json", CatalogFiles.LedgerSchema).Services;
            var known = rows.Select(row => row.ServiceId).ToHashSet(StringComparer.Ordinal);
            Assert.Equal(expected.Where(known.Contains),
                rows.Where(row => row.Listings.TryGetValue(vendor, out var listing) && listing.Keys.Contains(key, StringComparer.Ordinal))
                    .Select(row => row.ServiceId).Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void BootstrapInputsIncludesTheLiveRepository()
    {
        using var fixture = new Fixture(Frozen);
        Assert.Equal(2, BootstrapInputs(fixture).Count());
    }

    private static IEnumerable<CatalogFiles> BootstrapInputs(Fixture fixture)
    {
        var frozen = new CatalogFiles(fixture.Root);
        yield return frozen;
        var live = new CatalogFiles(Fixture.Repository);
        if (PinsMatch(live, frozen))
        {
            yield return live;
        }
    }

    private static bool PinsMatch(CatalogFiles live, CatalogFiles frozen)
    {
        var livePins = live.Parse<SourceLock>(CatalogFiles.LockPath, CatalogFiles.LockSchema).Sources;
        var frozenPins = frozen.Parse<SourceLock>(CatalogFiles.LockPath, CatalogFiles.LockSchema).Sources;
        return livePins.Count == frozenPins.Count
            && livePins.All(pair => frozenPins.TryGetValue(pair.Key, out var pin) && pin == pair.Value);
    }

    [Fact]
    public void LiveLedgerPreservesBootstrapIdentitiesAndOnlyAppends()
    {
        using var fixture = new Fixture(Frozen);
        var baseline = new CatalogFiles(fixture.Root).Parse<Ledger>(Baseline, CatalogFiles.LedgerSchema);
        var live = new CatalogFiles(Fixture.Repository).Parse<Ledger>("ledger.json", CatalogFiles.LedgerSchema);
        var identities = live.Services.OrderBy(row => row.Enum.Ordinal).Select(row => (row.ServiceId, row.Enum)).ToArray();
        Assert.Equal(baseline.Services.Select(row => (row.ServiceId, row.Enum)), identities.Take(baseline.Services.Length));
        Assert.Equal(identities.Length, identities.Select(row => row.Enum.Ordinal).Distinct().Count());
    }

    private static string EnableExpansion(Fixture fixture)
    {
        var ledger = fixture.ReadJson("ledger.json");
        foreach (var row in ledger["services"]!.AsArray())
        {
            row!["addedIn"] = "1.0.0";
        }

        fixture.WriteJson(Baseline, ledger);
        fixture.WriteJson("previous.json", ledger);
        fixture.WriteJson("ledger.json", ledger);
        SetRelease(fixture, "1.1.0");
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
