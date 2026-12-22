using System.Text.Json.Nodes;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class HealthTests
{
    private const string Capture = "health.json";
    private const string InvalidCapture = "Expected a nonempty health services object with unique keys and string states.";

    [Fact]
    public void FlociRequiresExactlyTheStatusVisibleKeysRegardlessOfState()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("floci", snapshot =>
        {
            foreach (var entry in snapshot["entries"]!.AsArray())
            {
                entry!["includeInStatus"] = entry["key"]!.GetValue<string>() != "beta-all";
            }
        });
        Assert.Equal((0, ""), fixture.Run("generate"));
        fixture.WriteText(Capture, """{"services":{"shared-fixture":"disabled","fixture-ignore":"running","excluded-sample":"error"}}""");
        Assert.Equal((0, ""), fixture.Run("health-check", "floci", Capture));

        fixture.WriteText(Capture, """{"services":{"shared-fixture":"running","pinpoint":"available","beta-all":"available"}}""");
        Assert.Equal((1, "floci health drift: unexpected beta-all, pinpoint; missing excluded-sample, fixture-ignore."),
            fixture.Run("health-check", "floci", Capture));
    }

    [Fact]
    public void CurrentHealthAcceptsAProperNonemptyCoverageSubsetWithPinpoint()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("localstack-current", snapshot =>
            snapshot["entries"]!.AsArray().Add(JsonNode.Parse("""{"key":"beta-all"}""")));
        Assert.Equal((0, ""), fixture.Run("generate"));
        fixture.WriteText(Capture, """{"services":{"alpha-store":"running","pinpoint":"available"}}""");
        Assert.Equal((0, ""), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void CurrentHealthRejectsAnUnexpectedKey()
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, """{"services":{"other":"available"}}""");
        Assert.Equal((1, "localstack-current health drift: unexpected other; missing none."),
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

    [Theory]
    [InlineData("""{"services":{"alpha-store":"running","alpha-store":"available"}}""")]
    [InlineData("""{"services":{"alpha-store":"ru""")]
    [InlineData("""{"services":{}}""")]
    [InlineData("""{"services":[]}""")]
    [InlineData("""{"services":{"alpha-store":null}}""")]
    public void CurrentHealthRejectsAMalformedCaptureWithoutEchoingIt(string capture)
    {
        using var fixture = new Fixture();
        fixture.WriteText(Capture, capture);
        Assert.Equal((1, InvalidCapture), fixture.Run("health-check", "localstack-current", Capture));
    }

    [Fact]
    public void HealthCheckRejectsALockThatDoesNotMatchTheLedger()
    {
        using var fixture = new Fixture();
        fixture.ChangeSnapshot("floci", snapshot => snapshot["entries"]![0]!["includeInStatus"] = true);
        fixture.WriteText(Capture, """{"services":{"shared-fixture":"available"}}""");
        Assert.Equal((1, "Source lock does not match the ledger."),
            fixture.Run("health-check", "floci", Capture));
    }
}
