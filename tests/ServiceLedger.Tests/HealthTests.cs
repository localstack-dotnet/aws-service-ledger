using System.Text.Json;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class HealthTests
{
    [Fact]
    public void FlociRequiresExactlyTheStatusVisibleKeysRegardlessOfState()
    {
        using var fixture = new Fixture("Bootstrap-1.0.0");
        var entries = fixture.ReadJson("snapshots/floci.json")["entries"]!.AsArray();
        var visible = entries.Where(row => row!["includeInStatus"]!.GetValue<bool>())
            .Select(row => row!["key"]!.GetValue<string>()).ToDictionary(key => key, _ => "disabled");
        var hidden = entries.First(row => !row!["includeInStatus"]!.GetValue<bool>())!["key"]!.GetValue<string>();
        fixture.WriteText("health.json", JsonSerializer.Serialize(new { services = visible }));
        Assert.Equal((0, ""), fixture.Run("health-check", "floci", "health.json"));

        visible.Remove(visible.Keys.First());
        visible.Add(hidden, "available");
        fixture.WriteText("health.json", JsonSerializer.Serialize(new { services = visible }));
        Assert.Equal((1, "floci health drift: 1 unexpected, 1 missing."),
            fixture.Run("health-check", "floci", "health.json"));
    }

    [Theory]
    [InlineData("""{"services":{"alpha-store":"running","pinpoint":"available"}}""", 0)]
    [InlineData("""{"services":{"other":"available"}}""", 1)]
    [InlineData("""{"services":{"alpha-store":"running","alpha-store":"available"}}""", 1)]
    [InlineData("""{"services":{}}""", 1)]
    [InlineData("""{"services":[]}""", 1)]
    [InlineData("""{"services":{"alpha-store":null}}""", 1)]
    public void CurrentHealthMustBeANonemptyCoverageSubsetWithTheKnownException(string response, int expected)
    {
        using var fixture = new Fixture();
        fixture.WriteText("health.json", response);
        Assert.Equal(expected, fixture.Run("health-check", "localstack-current", "health.json").ExitCode);
    }
}
