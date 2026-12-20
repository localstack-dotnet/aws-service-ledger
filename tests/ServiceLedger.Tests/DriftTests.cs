using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class DriftTests
{
    private const string LockPath = "sources/sources.lock.json";

    [Fact]
    public void DriftReportsOnlyChangesRelativeToTheSuppliedBaseline()
    {
        using var fixture = new Fixture();
        using var previous = new Fixture();
        previous.WriteText(LockPath, previous.ReadText(LockPath) + "\n");
        var baseline = previous.ReadJson("ledger.json");
        baseline["sourcesLockSha256"] = Convert.ToHexStringLower(SHA256.HashData(previous.ReadBytes(LockPath)));
        var services = baseline["services"]!.AsArray();
        services.RemoveAt(2);
        services[0]!["listings"]!.AsObject().Remove("floci");
        services[1]!["cliName"] = "old-name";
        previous.WriteJson("ledger.json", baseline);

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Equal((0, ""), fixture.Run(output, "drift", previous.Root));
        Assert.Equal(string.Join('\n',
            "Ledger: 1.0.0-fixture -> 1.0.0-fixture",
            "Listings: Alpha Store",
            "CLI: beta ALL: old-name -> beta-fixture",
            "Added: Zulu Service",
            "Verified schemas, lock hashes and all 3 generated files.",
            ""), output.ToString());
    }

    [Fact]
    public void DriftRejectsAPreviousLockThatDoesNotBelongToThePreviousLedger()
    {
        using var fixture = new Fixture();
        using var previous = new Fixture();
        var baseline = previous.ReadJson("ledger.json");
        baseline["sourcesLockSha256"] = new string('0', 64);
        previous.WriteJson("ledger.json", baseline);
        previous.WriteText(LockPath, previous.ReadText(LockPath) + "\n");
        Assert.Equal((1, "Previous source lock does not match the previous ledger."),
            fixture.Run("drift", previous.Root));
    }

    [Fact]
    public void DriftRefusesTheWorkingTreeDirectoryAsBaseline()
    {
        using var fixture = new Fixture();
        Assert.Equal((1, "Baseline ledger cannot be the working-tree ledger."),
            fixture.Run("drift", "."));
    }

    [Fact]
    public void DriftReportsLifecycleTransitionsAndChangedSources()
    {
        using var fixture = new Fixture();
        using var previous = new Fixture();
        var previousLock = previous.ReadJson(LockPath);
        previousLock["ledgerRelease"] = "1.0.0";
        previousLock["sources"]!["aws-sdk-net"]!["ref"] = "0.0.0-previous";
        previous.WriteJson(LockPath, previousLock);
        var baseline = previous.ReadJson("ledger.json");
        baseline["sourcesLockSha256"] = Convert.ToHexStringLower(SHA256.HashData(previous.ReadBytes(LockPath)));
        baseline["services"]![0]!["lifecycle"] = JsonNode.Parse(
            """{"state":"removedFromAwsSdk","removedAt":{"awsSdkNetTag":"0.0.0-previous","lastPackageVersion":"0.1.0"}}""");
        previous.WriteJson("ledger.json", baseline);
        var sdkSnapshotSha = fixture.ReadJson(LockPath)["sources"]!["aws-sdk-net"]!["snapshotSha256"]!.GetValue<string>();

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Equal((0, ""), fixture.Run(output, "drift", previous.Root));
        Assert.Equal(string.Join('\n',
            "Ledger: 1.0.0 -> 1.0.0-fixture",
            $"Source: aws-sdk-net: 0.0.0-previous -> 0.0.0-fixture; snapshot {sdkSnapshotSha}",
            "Lifecycle: Alpha Store: RemovedFromAwsSdk -> Active",
            "Verified schemas, lock hashes and all 3 generated files.",
            ""), output.ToString());
    }

    [Fact]
    public void DriftReportsARemovedSourceFromThePreviousLock()
    {
        using var fixture = new Fixture();
        using var previous = new Fixture();
        var previousLock = previous.ReadJson(LockPath);
        previousLock["sources"]!["retired-source"] = JsonNode.Parse(
            $$"""{"ref":"0.1.0-retired","snapshotSha256":"{{new string('0', 64)}}"}""");
        previous.WriteJson(LockPath, previousLock);
        var baseline = previous.ReadJson("ledger.json");
        baseline["sourcesLockSha256"] = Convert.ToHexStringLower(SHA256.HashData(previous.ReadBytes(LockPath)));
        previous.WriteJson("ledger.json", baseline);

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Equal((0, ""), fixture.Run(output, "drift", previous.Root));
        Assert.Equal(string.Join('\n',
            "Ledger: 1.0.0-fixture -> 1.0.0-fixture",
            "Source: retired-source: 0.1.0-retired -> (removed)",
            "Verified schemas, lock hashes and all 3 generated files.",
            ""), output.ToString());
    }

    [Fact]
    public void DriftReportsANewSourceAbsentFromThePreviousLock()
    {
        using var fixture = new Fixture();
        using var previous = new Fixture();
        var previousLock = previous.ReadJson(LockPath);
        previousLock["sources"]!.AsObject().Remove("floci-matrix");
        previous.WriteJson(LockPath, previousLock);
        var baseline = previous.ReadJson("ledger.json");
        baseline["sourcesLockSha256"] = Convert.ToHexStringLower(SHA256.HashData(previous.ReadBytes(LockPath)));
        previous.WriteJson("ledger.json", baseline);
        var currentPin = fixture.ReadJson(LockPath)["sources"]!["floci-matrix"]!;
        var currentRef = currentPin["ref"]!.GetValue<string>();
        var currentSha = currentPin["snapshotSha256"]!.GetValue<string>();

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Equal((0, ""), fixture.Run(output, "drift", previous.Root));
        Assert.Equal(string.Join('\n',
            "Ledger: 1.0.0-fixture -> 1.0.0-fixture",
            $"Source: floci-matrix: (new) -> {currentRef}; snapshot {currentSha}",
            "Verified schemas, lock hashes and all 3 generated files.",
            ""), output.ToString());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"sources":{}}""")]
    [InlineData("""{"ledgerRelease":"1.0.0","sources":{"aws-sdk-net":{"snapshotSha256":"0000000000000000000000000000000000000000000000000000000000000000"}}}""")]
    [InlineData("""{"ledgerRelease":"1.0.0","sources":{"aws-sdk-net":{"ref":"1.0.0","snapshotSha256":"not-a-hash"}}}""")]
    [InlineData("""{"ledgerRelease":"1.0.0","sources":{"aws-sdk-net":{"ref":"1.0.0","integrity":123,"snapshotSha256":"0000000000000000000000000000000000000000000000000000000000000000"}}}""")]
    [InlineData("""{"ledgerRelease":"1.0.0","sources":{"aws-sdk-net":{"ref":"1.0.0","snapshotSha256":"0000000000000000000000000000000000000000000000000000000000000000"},"aws-sdk-net":{"ref":"2.0.0","snapshotSha256":"0000000000000000000000000000000000000000000000000000000000000000"}}}""")]
    public void DriftRejectsAMalformedPreviousLock(string contents)
    {
        using var fixture = new Fixture();
        using var previous = new Fixture();
        previous.WriteText(LockPath, contents);
        var baseline = previous.ReadJson("ledger.json");
        baseline["sourcesLockSha256"] = Convert.ToHexStringLower(SHA256.HashData(previous.ReadBytes(LockPath)));
        previous.WriteJson("ledger.json", baseline);

        Assert.Equal(
            (1, "Expected a previous source lock with a ledgerRelease string and source pins containing ref and snapshotSha256."),
            fixture.Run("drift", previous.Root));
    }
}
