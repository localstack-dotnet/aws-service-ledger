using System.Text.Json.Nodes;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class CatalogTests
{
    [Fact]
    public void GenerateWritesAllThreeArtifacts()
    {
        using var fixture = new Fixture();
        var output = Path.Combine(fixture.Root, "output");

        var result = fixture.Run("generate", output);

        Assert.Equal((0, ""), result);
        Assert.Equal(
            ["generated/service-catalog.json", "generated/service-catalog.md", "ledger.json"],
            Directory.Exists(output)
                ? Directory.GetFiles(output, "*", SearchOption.AllDirectories)
                    .Select(path => Path.GetRelativePath(output, path).Replace('\\', '/'))
                    .Order(StringComparer.Ordinal)
                : []);
    }
    [Fact]
    public void GenerateKeepsLegacyListingForAServiceAdmittedByACurrentVendor()
    {
        using var fixture = new Fixture();
        fixture.Delete("ledger.json");

        Assert.Equal((0, ""), fixture.Run("generate"));

        var rows = fixture.ReadJson("ledger.json")["services"]!.AsArray();
        var alpha = Assert.Single(rows, row => row!["serviceId"]!.GetValue<string>() == "Alpha Store");
        var listings = alpha!["listings"]!.AsObject();
        Assert.Equal(["floci", "localstack-current", "localstack-legacy"], listings.Select(property => property.Key));
        Assert.Equal(["beta-all"], listings["floci"]!["keys"]!.AsArray().Select(key => key!.GetValue<string>()));
        Assert.Equal(["alpha-store"], listings["localstack-current"]!["keys"]!.AsArray().Select(key => key!.GetValue<string>()));
        Assert.Equal(["alpha-store"], listings["localstack-legacy"]!["keys"]!.AsArray().Select(key => key!.GetValue<string>()));
    }

    [Fact]
    public void GenerateAdmitsOnlyEligibleRowsInServiceIdOrderAndAppliesDecisions()
    {
        using var fixture = new Fixture();
        fixture.Delete("ledger.json");
        fixture.ChangeSnapshot("floci", snapshot => snapshot["entries"]![3]!["key"] = "zz-fixture");

        Assert.Equal((0, ""), fixture.Run("generate"));

        var rows = fixture.ReadJson("ledger.json")["services"]!.AsArray();
        Assert.Equal(
            [("Alpha Store", "AlphaStore", 0, "alpha-store"), ("beta ALL", "BetaAll", 1, "beta-fixture"),
                ("Zulu Service", "FixtureZulu", 2, "zulu-service")],
            rows.Select(row => (
                row!["serviceId"]!.GetValue<string>(),
                row["enum"]!["name"]!.GetValue<string>(),
                row["enum"]!["ordinal"]!.GetValue<int>(),
                row["cliName"]!.GetValue<string>())));
        Assert.Equal("beta-all", rows[1]!["botocoreName"]!.GetValue<string>());
        Assert.Equal("1.0.0-fixture", rows[1]!["addedIn"]!.GetValue<string>());
        Assert.Equal(["cliName/beta ALL", "vendorKeys/floci/shared-fixture"],
            rows[1]!["aliases"]!.AsArray().Select(alias => alias!.GetValue<string>()));
        Assert.Equal(["enumName/Zulu Service", "vendorKeys/floci/shared-fixture"],
            rows[2]!["aliases"]!.AsArray().Select(alias => alias!.GetValue<string>()));
        foreach (var row in new[] { rows[1], rows[2] })
        {
            var listing = row!["listings"]!["floci"]!;
            Assert.Equal(["shared-fixture"], listing["keys"]!.AsArray().Select(key => key!.GetValue<string>()));
            Assert.Equal("alias", listing["via"]!.GetValue<string>());
            Assert.Equal("vendorKeys/floci/shared-fixture", listing["aliasId"]!.GetValue<string>());
        }

        var floci = rows[0]!["listings"]!["floci"]!;
        Assert.Equal(["zz-fixture"], floci["keys"]!.AsArray().Select(key => key!.GetValue<string>()));
        Assert.Equal("fixture-config", floci["configKey"]!.GetValue<string>());
        Assert.Equal("rule", floci["via"]!.GetValue<string>());
        var localStack = rows[0]!["listings"]!["localstack-current"]!;
        Assert.Equal(["fixture-plan"], localStack["minimumPlans"]!.AsArray().Select(plan => plan!.GetValue<string>()));
    }

    [Fact]
    public void GenerateRecordsRemovalAndKeepsReleasedIdentitiesAcrossRefreshes()
    {
        using var fixture = new Fixture();
        var ledger = fixture.ReadJson("ledger.json");
        ledger["services"] = JsonNode.Parse("""
            [
              {
                "serviceId": "Retired Fixture",
                "enum": { "name": "HistoricalSpelling", "ordinal": 7 },
                "cliName": "retired-fixture",
                "botocoreName": "retired-fixture",
                "sdkPackage": "AWSSDK.Retired",
                "lifecycle": { "state": "active" },
                "listings": { "floci": { "keys": ["previous-fixture"], "via": "rule" } },
                "addedIn": "1.0.0"
              }
            ]
            """);
        fixture.WriteJson("ledger.json", ledger);

        Assert.Equal((0, ""), fixture.Run("generate"));

        var generated = fixture.ReadJson("ledger.json")["services"]!.AsArray();
        Assert.Equal([("Retired Fixture", 7), ("Alpha Store", 8), ("beta ALL", 9), ("Zulu Service", 10)],
            generated.Select(row => (
                row!["serviceId"]!.GetValue<string>(), row["enum"]!["ordinal"]!.GetValue<int>())));
        var retained = generated[0]!;
        Assert.Equal("HistoricalSpelling", retained["enum"]!["name"]!.GetValue<string>());
        Assert.Equal("retired-fixture", retained["cliName"]!.GetValue<string>());
        Assert.Equal("AWSSDK.Retired", retained["sdkPackage"]!.GetValue<string>());
        Assert.Equal("1.0.0", retained["addedIn"]!.GetValue<string>());
        Assert.Null(retained["listings"]!["floci"]);
        var lifecycle = retained["lifecycle"]!;
        Assert.Equal("removedFromAwsSdk", lifecycle["state"]!.GetValue<string>());
        Assert.Equal("0.0.0-fixture", lifecycle["removedAt"]!["awsSdkNetTag"]!.GetValue<string>());
        Assert.Equal("0.9.0", lifecycle["removedAt"]!["lastPackageVersion"]!.GetValue<string>());
        Assert.Contains("## Removed from the AWS SDK\n\n", fixture.ReadText("generated/service-catalog.md"), StringComparison.Ordinal);
        fixture.ChangeSnapshot("aws-sdk-net", sdk => sdk.AsObject().Remove("removed"));
        Assert.Equal((0, ""), fixture.Run("generate"));
        var refreshed = fixture.ReadJson("ledger.json")["services"]![0]!["lifecycle"]!;
        Assert.Equal(("removedFromAwsSdk", "0.0.0-fixture", "0.9.0"), (
            refreshed["state"]!.GetValue<string>(),
            refreshed["removedAt"]!["awsSdkNetTag"]!.GetValue<string>(),
            refreshed["removedAt"]!["lastPackageVersion"]!.GetValue<string>()));
    }

    [Fact]
    public void GenerateKeepsAnActiveRowAfterAllItsListingsDisappear()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("floci", snapshot => snapshot["entries"]!.AsArray().RemoveAt(3));
        fixture.ChangeSnapshot("localstack-current", snapshot => snapshot["entries"]!.AsArray().RemoveAt(0));
        fixture.ChangeSnapshot("localstack-legacy", snapshot => snapshot["entries"]!.AsArray().RemoveAt(1));

        Assert.Equal((0, ""), fixture.Run("generate"));

        var rows = fixture.ReadJson("ledger.json")["services"]!.AsArray();
        Assert.Equal(["Alpha Store", "beta ALL", "Zulu Service"], rows.Select(row => row!["serviceId"]!.GetValue<string>()));
        var alpha = rows[0]!;
        Assert.Equal("active", alpha["lifecycle"]!["state"]!.GetValue<string>());
        Assert.Equal(0, alpha["enum"]!["ordinal"]!.GetValue<int>());
        Assert.Empty(alpha["listings"]!.AsObject());
    }

    [Fact]
    public void GenerateUsesTargetPrefixBeforeBotocoreAndEndpointFallback()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("floci", snapshot =>
        {
            var entries = snapshot["entries"]!.AsArray();
            entries[3]!.AsObject().Remove("cborSdkServiceIds");
            entries[3]!["targetPrefixes"] = new JsonArray("AlphaTarget");
            entries.Add(JsonNode.Parse("""{"key":"zulu-fixture","configKey":"zulu-fixture","targetPrefixes":["NoShapeMatches"]}"""));
        });

        Assert.Equal((0, ""), fixture.Run("generate"));

        var rows = fixture.ReadJson("ledger.json")["services"]!.AsArray();
        Assert.Equal(["beta-all"], rows[0]!["listings"]!["floci"]!["keys"]!.AsArray()
            .Select(key => key!.GetValue<string>()));
        Assert.Equal(["shared-fixture", "zulu-fixture"], rows[2]!["listings"]!["floci"]!["keys"]!.AsArray()
            .Select(key => key!.GetValue<string>()));
        Assert.Null(rows[2]!["listings"]!["floci"]!["configKey"]);
    }

    [Theory]
    [InlineData(false, "no match")]
    [InlineData(true, "ambiguous (Zulu Service, beta ALL)")]
    public void GenerateNamesTheDecisionForAnUnresolvedVendorKey(bool ambiguous, string diagnostic)
    {
        using var fixture = new Fixture();
        var aliases = fixture.ReadJson("aliases.json");
        aliases["vendorKeys"]!["floci"]!.AsObject().Remove("shared-fixture");
        fixture.WriteJson("aliases.json", aliases);
        if (ambiguous)
        {
            fixture.ChangeSnapshot("floci", snapshot =>
                snapshot["entries"]![0]!["targetPrefixes"] = new JsonArray("BetaTarget", "ZuluService"));
        }

        Assert.Equal((1, $"Vendor key 'floci/shared-fixture' has {diagnostic}. "
            + "Decide vendorKeys/floci/shared-fixture or ignoredVendorKeys/floci/shared-fixture."), fixture.Run("generate"));
    }

    [Fact]
    public void GenerateNamesTheServiceWithAnAmbiguousBotocoreJoin()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("botocore", snapshot => snapshot["entries"]!.AsArray().Add(JsonNode.Parse("""
            {"directory":"alternate-alpha","serviceId":"Alpha Store","endpointPrefix":"alternate-alpha"}
            """)));

        Assert.Equal((1, "Botocore join for 'Alpha Store' has ambiguous (alpha-store, alternate-alpha). "
            + "Decide cliName/Alpha Store."), fixture.Run("generate"));
    }

    [Fact]
    public void GenerateRejectsAnEnumNameCollision()
    {
        using var fixture = new Fixture();
        fixture.Delete("ledger.json");
        var aliases = fixture.ReadJson("aliases.json");
        aliases["enumName"]!["Zulu Service"]!["value"] = "AlphaStore";
        fixture.WriteJson("aliases.json", aliases);

        Assert.Equal((1, "Duplicate enum.name 'AlphaStore'."), fixture.Run("generate"));
    }

    [Fact]
    public void GenerateNamesAllUnusedAliasEntriesInOrder()
    {
        using var fixture = new Fixture();
        var aliases = fixture.ReadJson("aliases.json");
        aliases["cliName"]!["Unused Fixture"] = JsonNode.Parse(
            """{"value":"unused","reason":"Fixture","pr":"S0 fixture"}""");
        aliases["ignoredVendorKeys"]!["floci"]!["unused-key"] = JsonNode.Parse(
            """{"reason":"Fixture","pr":"S0 fixture"}""");
        fixture.WriteJson("aliases.json", aliases);

        Assert.Equal((1, "Unused aliases: cliName/Unused Fixture, ignoredVendorKeys/floci/unused-key."),
            fixture.Run("generate"));
    }

    [Fact]
    public void GenerateUsesLfInEveryEmittedArtifact()
    {
        using var fixture = new Fixture();
        var output = Path.Combine(fixture.Root, "output");

        Assert.Equal((0, ""), fixture.Run("generate", output));

        foreach (var path in new[] { "ledger.json", "generated/service-catalog.json", "generated/service-catalog.md" })
        {
            var bytes = File.ReadAllBytes(Path.Combine(output, path));
            Assert.DoesNotContain((byte)'\r', bytes);
        }
    }

    [Fact]
    public void GenerateIsByteIdenticalAcrossTwoRunsAndMatchesTheGoldenFiles()
    {
        using var fixture = new Fixture();
        var first = Path.Combine(fixture.Root, "first");
        var second = Path.Combine(fixture.Root, "second");

        Assert.Equal((0, ""), fixture.Run("generate", first));
        Assert.Equal((0, ""), fixture.Run("generate", second));

        foreach (var path in new[] { "ledger.json", "generated/service-catalog.json", "generated/service-catalog.md" })
        {
            var bytes = File.ReadAllBytes(Path.Combine(first, path));
            Assert.Equal(fixture.ReadBytes(path), bytes);
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(second, path)));
            Assert.Equal(path.EndsWith(".md", StringComparison.Ordinal) ? (byte)'#' : (byte)'{', bytes[0]);
            Assert.Equal((byte)'\n', bytes[^1]);
        }

        var matrix = fixture.ReadJson("generated/service-catalog.json")["services"]!.AsArray();
        Assert.Equal([("Alpha Store", "AlphaStore"), ("beta ALL", "BetaAll"), ("Zulu Service", "FixtureZulu")],
            matrix.Select(row => (row!["serviceId"]!.GetValue<string>(), row["enumName"]!.GetValue<string>())));
        var markdown = fixture.ReadText("generated/service-catalog.md");
        Assert.Contains("fixture-localstack-current, captured 2000-01-01", markdown, StringComparison.Ordinal);
        Assert.Contains("| Alpha Store | AlphaStore | alpha-store | active | beta-all | alpha-store (minimum plans: fixture-plan) | alpha-store |",
            markdown, StringComparison.Ordinal);
    }

}

internal sealed class Fixture : IDisposable
{
    public static readonly string Repository = Path.GetFullPath("../../../../../", AppContext.BaseDirectory);

    public string Root { get; } = Directory.CreateTempSubdirectory("service-ledger-tests-").FullName;

    public Fixture(string name = "S0")
    {
        var data = Path.Combine(Repository, "tests", "ServiceLedger.Tests", "Fixtures", name);
        foreach (var folder in new[] { "schema", "sources", "snapshots", "generated" })
        {
            Directory.CreateDirectory(Path.Combine(Root, folder));
            var source = folder == "schema" ? Repository : data;
            foreach (var file in Directory.GetFiles(Path.Combine(source, folder)))
            {
                File.Copy(file, Path.Combine(Root, folder, Path.GetFileName(file)));
            }
        }

        foreach (var file in new[] { "aliases.json", "ledger.json" })
        {
            File.Copy(Path.Combine(data, file), Path.Combine(Root, file));
        }
    }

    public (int ExitCode, string Error) Run(params string[] args) => Run(TextWriter.Null, args);

    public (int ExitCode, string Error) Run(TextWriter output, params string[] args)
    {
        using var error = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        var code = Program.Run(Root, args, output, error);
        return (code, error.ToString().TrimEnd());
    }

    public JsonNode ReadJson(string path) => JsonNode.Parse(File.ReadAllText(Path.Combine(Root, path)))!;

    public void WriteJson(string path, JsonNode value) => WriteText(path, value.ToJsonString() + "\n");

    public byte[] ReadBytes(string path) => File.ReadAllBytes(Path.Combine(Root, path));

    public string ReadText(string path) => File.ReadAllText(Path.Combine(Root, path));

    public void WriteText(string path, string value) => File.WriteAllText(Path.Combine(Root, path), value);

    public void Delete(string path) => File.Delete(Path.Combine(Root, path));

    public void ChangeSnapshot(string source, Action<JsonNode> change)
    {
        var path = $"snapshots/{source}.json";
        var snapshot = ReadJson(path);
        change(snapshot);
        WriteJson(path, snapshot);
        const string lockPath = "sources/sources.lock.json";
        var sourceLock = ReadJson(lockPath);
        sourceLock["sources"]![source]!["snapshotSha256"] =
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(ReadBytes(path)));
        WriteJson(lockPath, sourceLock);
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
