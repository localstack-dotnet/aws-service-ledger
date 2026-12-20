using System.Globalization;
using System.Security.Cryptography;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class ReleaseTests
{
    private const string Baseline = "sources/bootstrap-ledger.json";

    [Theory]
    [InlineData("v1.1.0")]
    [InlineData("1.0.0")]
    [InlineData("v1.0.0\n")]
    public void StageReleaseRejectsAMismatchedTagBeforeWriting(string tag)
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        Assert.Equal((1, "Release tag must match the stable ledgerRelease in the source lock."),
            fixture.Run("stage-release", tag, Baseline, "bundle"));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "bundle")));
    }

    [Fact]
    public void StageReleaseRefusesAnExistingDestination()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        var existing = fixture.ReadBytes("generated/service-catalog.md");
        Assert.Equal((1, "Release destination already exists."),
            fixture.Run("stage-release", "v1.0.0", Baseline, "generated"));
        Assert.Equal(existing, fixture.ReadBytes("generated/service-catalog.md"));
        Assert.False(File.Exists(Path.Combine(fixture.Root, "generated/SHA256SUMS")));
    }

    [Fact]
    public void StageReleaseRejectsDriftBeforeWriting()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        fixture.WriteText("generated/service-catalog.md", "stale");
        Assert.Equal((1, "Generated output differs: generated/service-catalog.md."),
            fixture.Run("stage-release", "v1.0.0", Baseline, "bundle"));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "bundle")));
    }

    [Fact]
    public void StageReleaseProducesOnlyVerifiedAssetsWithPortableChecksums()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        Assert.Equal((0, ""), fixture.Run("generate"));
        Assert.Equal((0, ""), fixture.Run("stage-release", "v1.0.0", Baseline, "bundle"));

        var directory = Path.Combine(fixture.Root, "bundle");
        string[] names = ["ledger.json", "service-catalog.json", "service-catalog.md"];
        Assert.Equal(["SHA256SUMS", .. names], Directory.EnumerateFileSystemEntries(directory)
            .Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray());
        var lines = new List<string>();
        foreach (var name in names)
        {
            var original = File.ReadAllBytes(Path.Combine(fixture.Root, name == "ledger.json" ? name : $"generated/{name}"));
            Assert.Equal(original, File.ReadAllBytes(Path.Combine(directory, name)));
            lines.Add($"{Convert.ToHexStringLower(SHA256.HashData(original))}  {name}\n");
        }
        Assert.Equal(string.Concat(lines), File.ReadAllText(Path.Combine(directory, "SHA256SUMS")));
    }

    [Fact]
    public void StageReleaseRefusesTheWorkingTreeLedgerAsBaseline()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        Assert.Equal((1, "Baseline ledger cannot be the working-tree ledger."),
            fixture.Run("stage-release", "v1.0.0", "ledger.json", "bundle"));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "bundle")));
    }

    [Fact]
    public void StageReleaseAndVerifyRefuseACopyOfTheCandidateWithTheCurrentLockHash()
    {
        using var fixture = new Fixture();
        SetRelease(fixture, "1.1.0");
        Assert.Equal((0, ""), fixture.Run("generate"));
        fixture.WriteText("candidate-copy.json", fixture.ReadText("ledger.json"));

        Assert.Equal((1, "Baseline ledger cannot match the current source lock."),
            fixture.Run("stage-release", "v1.1.0", "candidate-copy.json", "bundle"));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "bundle")));
        Assert.Equal((1, "Baseline ledger cannot match the current source lock."),
            fixture.Run("verify", "candidate-copy.json"));
    }

    [Fact]
    public void StageReleaseRejectsChangedReleasedIdentityInNonBootstrapMode()
    {
        using var fixture = new Fixture();
        fixture.WriteText("previous.json", fixture.ReadText("ledger.json"));
        SetRelease(fixture, "1.1.0");
        var ledger = fixture.ReadJson("ledger.json");
        ledger["services"]![0]!["enum"]!["ordinal"] = 99;
        fixture.WriteJson("ledger.json", ledger);
        Assert.Equal((0, ""), fixture.Run("generate"));

        Assert.Equal((1, "Changed released enum identity for 'Alpha Store' from AlphaStore=0 to AlphaStore=99."),
            fixture.Run("stage-release", "v1.1.0", "previous.json", "bundle"));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "bundle")));
    }

    [Fact]
    public void StageReleaseRefusesADirectoryAsBaseline()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        Assert.Equal((1, "Baseline ledger path must be a file, not a directory."),
            fixture.Run("stage-release", "v1.0.0", "sources", "bundle"));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "bundle")));
    }

    [Fact]
    public void SelectBaselineReturnsNoneWhenOnlyTheCurrentVersionTagExists()
    {
        using var fixture = new Fixture();
        SetRelease(fixture, "1.1.0");
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal((0, ""), fixture.Run(output, "select-baseline", "v1.1.0"));
        Assert.Equal("none\n", output.ToString());
    }

    [Fact]
    public void SelectBaselineReturnsTheHighestStableTagBelowTheCurrentRelease()
    {
        using var fixture = new Fixture();
        SetRelease(fixture, "1.1.0");
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal((0, ""), fixture.Run(output, "select-baseline", "v1.1.0", "v1.0.0"));
        Assert.Equal("v1.0.0\n", output.ToString());
    }

    [Fact]
    public void SelectBaselineComparesVersionsNumerically()
    {
        using var fixture = new Fixture();
        SetRelease(fixture, "1.11.0");
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal((0, ""), fixture.Run(output, "select-baseline", "v1.9.0", "v1.10.0"));
        Assert.Equal("v1.10.0\n", output.ToString());
    }

    [Fact]
    public void SelectBaselineIgnoresPrereleaseMalformedAndLeadingZeroTags()
    {
        using var fixture = new Fixture();
        SetRelease(fixture, "1.11.0");
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal((0, ""), fixture.Run(output, "select-baseline",
            "v1.10.0-rc.1", "v1.10.0-fixture", "v1.10.0+build.1", "v01.10.0", "v1.09.0",
            "v1.9.00", "1.10.0", "V1.10.0", "v1.10", "v1.10.0.0", "not-a-tag", "v1.10.0\n", "v1.2.0"));
        Assert.Equal("v1.2.0\n", output.ToString());
    }

    [Fact]
    public void SelectBaselineReturnsNoneWithNoTagArguments()
    {
        using var fixture = new Fixture();
        SetRelease(fixture, "1.1.0");
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal((0, ""), fixture.Run(output, "select-baseline"));
        Assert.Equal("none\n", output.ToString());
    }

    [Fact]
    public void SelectBaselineSelectsTheHighestTagBelowAHigherMajorRelease()
    {
        Assert.Equal("v1.10.0", Program.SelectBaseline("2.0.0", ["v1.9.0", "v2.0.0", "v1.10.0", "v2.0.0-rc.1", "v3.0.0"]));
    }

    [Fact]
    public void SelectBaselineRejectsInvalidLocks()
    {
        using var fixture = new Fixture();
        Assert.Equal((1, "Source lock ledgerRelease must be a stable major.minor.patch version."),
            fixture.Run("select-baseline", "v1.0.0"));

        SetRelease(fixture, "2.0.0");
        Assert.Equal((1, "sources/sources.lock.json violates sources-lock.schema.json: /ledgerRelease:pattern."),
            fixture.Run("select-baseline", "v1.0.0"));
    }

    private static void SetRelease(Fixture fixture, string release)
    {
        const string lockPath = "sources/sources.lock.json";
        var sourceLock = fixture.ReadJson(lockPath);
        sourceLock["ledgerRelease"] = release;
        fixture.WriteJson(lockPath, sourceLock);
    }
}
