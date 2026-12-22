using System.Text.Json.Nodes;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class VerifyTests
{
    [Fact]
    public void GenerateAndVerifyRejectALockedCaptureDateThatDiffersFromTheSnapshot()
    {
        using var fixture = new Fixture();
        const string path = "sources/sources.lock.json";
        var sourceLock = fixture.ReadJson(path);
        sourceLock["sources"]!["localstack-current"]!["capturedAt"] = "2001-01-01";
        fixture.WriteJson(path, sourceLock);

        const string error = "snapshots/localstack-current.json capturedAt does not match sources/sources.lock.json.";
        Assert.Equal((1, error), fixture.Run("generate"));
        Assert.Equal((1, error), fixture.Run("verify"));
    }

    [Theory]
    [InlineData("aws-sdk-net")]
    [InlineData("botocore")]
    [InlineData("floci")]
    [InlineData("floci-matrix")]
    [InlineData("localstack-current")]
    [InlineData("localstack-legacy")]
    public void VerifyRejectsTamperedSnapshotBytes(string source)
    {
        using var fixture = new Fixture();
        var path = $"snapshots/{source}.json";
        fixture.WriteText(path, fixture.ReadText(path) + "\n");

        Assert.Equal((1, $"{path} SHA-256 does not match sources/sources.lock.json."), fixture.Run("verify"));
    }

    [Fact]
    public void VerifyRejectsAnUnlockedSnapshot()
    {
        using var fixture = new Fixture();
        fixture.WriteText("snapshots/unlocked.json", fixture.ReadText("snapshots/floci.json"));

        Assert.Equal((1, "Snapshot missing from sources/sources.lock.json: snapshots/unlocked.json."), fixture.Run("verify"));
    }

    [Fact]
    public void VerifyRejectsMismatchedSnapshotIdentityEvenWhenTheHashMatches()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("floci", snapshot => snapshot["ref"] = "wrong-ref");

        Assert.Equal((1, "snapshots/floci.json identity does not match sources/sources.lock.json."), fixture.Run("verify"));
    }

    [Theory]
    [InlineData("gitCommit", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("gitTag", "different-fixture-ref")]
    [InlineData("version", "different-fixture-ref")]
    public void VerifyRejectsVendorProvenanceThatDisagreesWithThePinnedSource(string field, string value)
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("floci", snapshot => snapshot["vendor"]![field] = value);

        Assert.Equal((1, "snapshots/floci.json has inconsistent vendor provenance."), fixture.Run("verify"));
    }

    [Fact]
    public void VerifyRejectsDuplicateSdkServiceIdsThroughTheInputErrorPath()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("aws-sdk-net", snapshot => snapshot["entries"]!.AsArray().Add(JsonNode.Parse("""
            {"serviceId":"Alpha Store","sdkPackage":"AWSSDK.Duplicate"}
            """)));

        Assert.Equal((1, "snapshots/aws-sdk-net.json contains duplicate serviceId 'Alpha Store'."), fixture.Run("verify"));
    }

    [Fact]
    public void VerifyReportsEveryDifferingOrMissingArtifact()
    {
        using var fixture = new Fixture();
        fixture.Delete("generated/service-catalog.md");
        fixture.WriteText("generated/service-catalog.json", "{}\n");

        Assert.Equal((1, "Generated output differs: generated/service-catalog.md.\n"
            + "Generated output differs: generated/service-catalog.json."), fixture.Run("verify"));
    }

    [Fact]
    public void VerifyAcceptsAdditionalRowsWhenReleasedIdentitiesMatch()
    {
        using var fixture = new Fixture();
        var previous = fixture.ReadJson("ledger.json");
        previous["sourcesLockSha256"] = new string('0', 64);
        var services = previous["services"]!.AsArray();
        services.RemoveAt(2);
        services.RemoveAt(1);
        fixture.WriteJson("previous.json", previous);

        using var output = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal((0, ""), fixture.Run(output, "verify", "previous.json"));
        Assert.Equal("Verified schemas, lock hashes and all 3 generated files.", output.ToString().TrimEnd());
    }

    [Fact]
    public void VerifyRejectsAnIneligibleAdmissionWithConsistentProposedArtifacts()
    {
        using var fixture = new Fixture();
        var ledger = fixture.ReadJson("ledger.json");
        var rows = ledger["services"]!.AsArray();
        var proposal = rows[0]!.DeepClone();
        proposal["serviceId"] = "Legacy Sample";
        proposal["enum"]!["name"] = "LegacySample";
        proposal["enum"]!["ordinal"] = 3;
        rows.Add(proposal);
        fixture.WriteJson("ledger.json", ledger);
        Assert.Equal((0, ""), fixture.Run("generate"));
        Assert.Equal("legacy-sample", fixture.ReadJson("ledger.json")["services"]![3]!["listings"]!["localstack-legacy"]!["keys"]![0]!.GetValue<string>());

        Assert.Equal((1, "Generated output differs: ledger.json.\n"
            + "Generated output differs: generated/service-catalog.md.\n"
            + "Generated output differs: generated/service-catalog.json."), fixture.Run("verify"));
    }

    [Fact]
    public void VerifyRejectsAnOrdinalThatDoesNotFollowTheReleaseBaseline()
    {
        using var fixture = new Fixture();
        var previous = fixture.ReadJson("ledger.json");
        previous["sourcesLockSha256"] = new string('0', 64);
        var earlier = previous["services"]!.AsArray();
        earlier.RemoveAt(2);
        earlier.RemoveAt(1);
        fixture.WriteJson("previous.json", previous);

        var proposal = fixture.ReadJson("ledger.json");
        proposal["services"]![2]!["enum"]!["ordinal"] = 99;
        fixture.WriteJson("ledger.json", proposal);
        Assert.Equal((0, ""), fixture.Run("generate"));
        Assert.Equal(99, fixture.ReadJson("ledger.json")["services"]![2]!["enum"]!["ordinal"]!.GetValue<int>());

        Assert.Equal((1, "Generated output differs: ledger.json.\n"
            + "Generated output differs: generated/service-catalog.json."), fixture.Run("verify", "previous.json"));
    }

    [Fact]
    public void VerifyRejectsChangesToReleasedIdentityInOrdinalOrder()
    {
        using var fixture = new Fixture();
        var earlier = fixture.ReadJson("ledger.json");
        earlier["sourcesLockSha256"] = new string('0', 64);
        var rows = earlier["services"]!.AsArray();
        rows[0]!["serviceId"] = "Earlier Alpha";
        rows[1]!["enum"]!["name"] = "EarlierBeta";
        rows[1]!["enum"]!["ordinal"] = 5;
        fixture.WriteJson("earlier.json", earlier);

        Assert.Equal((1, "Missing released service 'Earlier Alpha'.\n"
            + "Changed released enum identity for 'beta ALL' from EarlierBeta=5 to BetaAll=1."),
            fixture.Run("verify", "earlier.json"));
    }

    [Fact]
    public void VerifyRejectsARewrittenBootstrapImport()
    {
        using var fixture = new Fixture();
        const string import = "sources/bootstrap-ledger.json";
        var ledger = JsonNode.Parse(File.ReadAllText(Path.Combine(Fixture.Repository, import)))!;
        ledger["services"]![0]!["enum"]!["name"] = "Changed";
        fixture.WriteJson(import, ledger);

        Assert.Equal((1, "Bootstrap identity fingerprint does not match the approved Client import."), fixture.Run("verify", import));
    }

    [Fact]
    public void VerifyRejectsDuplicateLedgerKeysNamesAndOrdinals()
    {
        using var fixture = new Fixture();
        var ledger = fixture.ReadJson("ledger.json");
        var rows = ledger["services"]!.AsArray();
        rows.Add(rows[0]!.DeepClone());
        fixture.WriteJson("ledger.json", ledger);

        Assert.Equal((1, "Duplicate serviceId 'Alpha Store'.\nDuplicate enum.name 'AlphaStore'.\nDuplicate enum.ordinal '0'."),
            fixture.Run("verify"));
    }

    [Theory]
    [InlineData("schemaVersion", "2.0", "/schemaVersion:pattern")]
    [InlineData("unexpected", "typo", "/unexpected:false")]
    public void VerifyRejectsInvalidLedgerProperties(string property, string value, string diagnostic)
    {
        using var fixture = new Fixture();
        var ledger = fixture.ReadJson("ledger.json");
        ledger[property] = value;
        fixture.WriteJson("ledger.json", ledger);

        var result = fixture.Run("verify");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal($"ledger.json violates ledger.v1.schema.json: {diagnostic}.", result.Error);
    }

    [Fact]
    public void VerifyRejectsAnAliasWithNoReason()
    {
        using var fixture = new Fixture();
        var aliases = fixture.ReadJson("aliases.json");
        aliases["cliName"]!["beta ALL"]!.AsObject().Remove("reason");
        fixture.WriteJson("aliases.json", aliases);

        Assert.Equal((1, "aliases.json violates aliases.schema.json: /cliName/beta ALL:required."),
            fixture.Run("verify"));
    }

    [Theory]
    [InlineData("localstack/localstack@sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("localstack/localstack:3.8.0@sha512:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("localstack/localstack:3.8")]
    [InlineData("latest")]
    public void GenerateRejectsALegacyRefWithoutAVersionTag(string reference)
    {
        using var fixture = new Fixture();
        SetLegacyVersionAnchor(fixture, reference);

        Assert.Equal((1, "sources/sources.lock.json violates sources-lock.schema.json: /sources/localstack-legacy/ref:pattern."),
            fixture.Run("generate"));
    }

    [Theory]
    [InlineData("4.14.0", "localstack/localstack:4.13.0", 1)]
    [InlineData("registry.example:5000/localstack/localstack:4.14.0-amd64", "localstack/localstack:4.14.0-amd64", 0)]
    [InlineData("4.14.0", null, 0)]
    public void LegacyImageTagMustMatchRef(string reference, string? image, int exitCode)
    {
        using var fixture = new Fixture();
        SetLegacyVersionAnchor(fixture, reference);
        if (image is not null)
        {
            fixture.ChangeSnapshot("localstack-legacy", snapshot => snapshot["vendor"]!["imageReference"] = image);
            const string path = "sources/sources.lock.json";
            var sourceLock = fixture.ReadJson(path);
            sourceLock["sources"]!["localstack-legacy"]!["imageReference"] = image;
            fixture.WriteJson(path, sourceLock);
        }

        var error = exitCode == 1
            ? "sources/sources.lock.json image tag does not match the ref for 'localstack-legacy'."
            : "";
        Assert.Equal((exitCode, error), fixture.Run("generate"));
    }

    [Fact]
    public void VerifyRejectsAnInvalidSnapshotDateEvenWhenTheHashMatches()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("aws-sdk-net", snapshot => snapshot["capturedAt"] = "2026-02-31");

        var result = fixture.Run("verify");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("snapshots/aws-sdk-net.json violates snapshot.schema.json: /capturedAt:format.", result.Error);
    }

    private static void SetLegacyVersionAnchor(Fixture fixture, string reference)
    {
        const string source = "localstack-legacy";
        fixture.ChangeSnapshot(source, snapshot =>
        {
            snapshot["ref"] = reference;
            var vendor = snapshot["vendor"]!.AsObject();
            vendor["version"] = reference;
            vendor.Remove("imageReference");
        });
        const string path = "sources/sources.lock.json";
        var sourceLock = fixture.ReadJson(path);
        var pin = sourceLock["sources"]![source]!.AsObject();
        pin["ref"] = reference;
        pin.Remove("imageReference");
        fixture.WriteJson(path, sourceLock);
    }
}
