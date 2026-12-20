using System.Text.Json;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class HealthTests
{
    private const string Capture = "health.json";
    private const string InvalidCapture = "Expected a nonempty health services object with unique keys and string states.";

    [Fact]
    public void FlociRequiresExactlyTheStatusVisibleKeysRegardlessOfState()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        var entries = fixture.ReadJson("snapshots/floci.json")["entries"]!.AsArray();
        var visible = entries.Where(row => row!["includeInStatus"]!.GetValue<bool>())
            .Select(row => row!["key"]!.GetValue<string>()).ToDictionary(key => key, _ => "disabled");
        var hidden = entries.First(row => !row!["includeInStatus"]!.GetValue<bool>())!["key"]!.GetValue<string>();
        fixture.WriteText(Capture, JsonSerializer.Serialize(new { services = visible }));
        Assert.Equal((0, ""), fixture.Run("health-check", "floci", Capture));

        visible.Remove(visible.Keys.First());
        visible.Add(hidden, "available");
        fixture.WriteText(Capture, JsonSerializer.Serialize(new { services = visible }));
        Assert.Equal((1, "floci health drift: 1 unexpected, 1 missing."),
            fixture.Run("health-check", "floci", Capture));
    }

    [Fact]
    public void FlociRejectsPinpointWhenAbsentFromStatusVisibleKeys()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        var entries = fixture.ReadJson("snapshots/floci.json")["entries"]!.AsArray();
        var visible = entries.Where(row => row!["includeInStatus"]!.GetValue<bool>())
            .Select(row => row!["key"]!.GetValue<string>()).ToDictionary(key => key, _ => "available");
        visible.Add("pinpoint", "available");
        fixture.WriteText(Capture, JsonSerializer.Serialize(new { services = visible }));
        Assert.Equal((1, "floci health drift: 1 unexpected, 0 missing."),
            fixture.Run("health-check", "floci", Capture));
    }

    [Fact]
    public void CurrentHealthAcceptsAProperNonemptyCoverageSubsetWithPinpoint()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        fixture.WriteText(Capture, """{"services":{"account":"running","acm":"available","pinpoint":"available"}}""");
        Assert.Equal((0, ""), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsAnUnexpectedKey()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, """{"services":{"other":"available"}}""");
        Assert.Equal((1, "localstack-current health drift: 1 unexpected, 0 missing."),
            fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsPinpointWithoutACoverageKey()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, """{"services":{"pinpoint":"available"}}""");
        Assert.Equal((1, "localstack-current health capture must contain at least one coverage key."),
            fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsDuplicateKeyWithoutEchoingCapture()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, """{"services":{"alpha-store":"running","alpha-store":"available"}}""");
        Assert.Equal((1, InvalidCapture), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsTruncatedJson()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, """{"services":{"alpha-store":"ru""");
        Assert.Equal((1, InvalidCapture), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsEmptyFile()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, "");
        Assert.Equal((1, InvalidCapture), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsEmptyServicesObject()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, """{"services":{}}""");
        Assert.Equal((1, InvalidCapture), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsNonObjectServices()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, """{"services":[]}""");
        Assert.Equal((1, InvalidCapture), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsNonStringServiceState()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, """{"services":{"alpha-store":null}}""");
        Assert.Equal((1, InvalidCapture), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void HealthCheckRejectsALockThatDoesNotMatchTheLedger()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        fixture.ChangeSnapshot("floci", snapshot =>
            snapshot["entries"]!.AsArray().First(row => !row!["includeInStatus"]!.GetValue<bool>())!["includeInStatus"] = true);
        fixture.WriteText(Capture, """{"services":{"s3":"available"}}""");
        Assert.Equal((1, "Source lock does not match the ledger."),
            fixture.Run("health-check", "floci", Capture));
    }
}
