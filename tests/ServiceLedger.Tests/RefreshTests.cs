using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace ServiceLedger.Tests;

public sealed class RefreshTests
{
    [Fact]
    public void RefreshRequiresCapturedDatesBeforeFetching()
    {
        using var fixture = new Fixture();

        Assert.Equal((1, "sources/sources.lock.json has no capturedAt for 'aws-sdk-net'."), fixture.Run("refresh"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RefreshValidatesAndPreservesFrozenLegacyBytes(bool tampered)
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        const string legacy = "snapshots/localstack-legacy.json";
        var original = fixture.ReadText(legacy) + (tampered ? "\n" : "");
        fixture.WriteText(legacy, original);
        var paths = Directory.GetFiles(Path.Combine(fixture.Root, "snapshots"), "*.json")
            .Append(Path.Combine(fixture.Root, "sources/sources.lock.json")).ToArray();
        var result = Run(fixture, Source);

        Assert.Equal(tampered
            ? (1, "snapshots/localstack-legacy.json SHA-256 does not match sources/sources.lock.json.") : (0, ""), result);
        Assert.Equal(original, fixture.ReadText(legacy));
        if (!tampered)
        {
            var first = paths.Select(fixture.ReadText).ToArray();
            Assert.Equal((0, ""), Run(fixture, Source));
            Assert.Equal(first, paths.Select(fixture.ReadText));
        }
    }

    [Theory]
    [InlineData("commit", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "aws-sdk-net tag '0.0.0-fixture' does not resolve to its locked commit.")]
    [InlineData("tag", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "aws-sdk-net tag '0.0.0-fixture' does not resolve to its locked commit.")]
    [InlineData("redirect", "", "aws-sdk-net tag read returned HTTP 302; redirects and authentication are not allowed.")]
    [InlineData("auth", "", "aws-sdk-net tag read returned HTTP 401; redirects and authentication are not allowed.")]
    [InlineData("html", "", "aws-sdk-net tag response is not valid GitHub tag JSON.")]
    public void RefreshRejectsAnUnusableTagWithoutChangingTheLock(string kind, string sha, string error)
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        const string path = "sources/sources.lock.json";
        var before = fixture.ReadBytes(path);

        var result = Run(fixture, uri =>
        {
            Assert.Equal("api.github.com", uri.Host);
            return kind switch
            {
                "redirect" => new HttpResponseMessage(HttpStatusCode.Found),
                "auth" => new HttpResponseMessage(HttpStatusCode.Unauthorized),
                "html" => Response("<html>Sign in</html>"),
                "tag" when uri.AbsolutePath.Contains("/git/ref/", StringComparison.Ordinal) =>
                    Response("""{"object":{"type":"tag","sha":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"}}"""),
                _ => Response($$$"""{"object":{"type":"commit","sha":"{{{sha}}}"}}"""),
            };
        });

        Assert.Equal((1, error), result);
        Assert.Equal(before, fixture.ReadBytes(path));
    }

    private const string Coverage = """
        {"sourceRevision":"revision","generatedAt":"2000-01-01T00:00:00Z","services":[
          {"service":"zeta","licensing":{"minimumPlans":["Ultimate","Base"]}},{"service":"alpha"}]}
        """;

    [Theory]
    [InlineData("integrity", "localstack-current coverage bytes do not match locked SHA-256.")]
    [InlineData("sourceRevision", "localstack-current coverage sourceRevision does not match the lock.")]
    [InlineData("generatedAt", "localstack-current coverage generatedAt does not match the lock.")]
    public void RefreshRejectsCoverageThatDisagreesWithTheLock(string field, string error)
    {
        using var fixture = new Fixture();
        const string path = "sources/sources.lock.json";
        SetDates(fixture, pin => pin[field] = field == "generatedAt"
            ? "2001-01-01T00:00:00Z" : field == "integrity" ? $"sha256:{new string('a', 64)}" : "wrong");
        var before = fixture.ReadBytes(path);

        Assert.Equal((1, error), Run(fixture, uri => uri.Host == "api.github.com" ? Tag(uri) : Response(Coverage)));
        Assert.Equal(before, fixture.ReadBytes(path));
    }

    [Fact]
    public void CoverageKeepsPlanOrderAndAbsence()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        Assert.Equal((0, ""), Run(fixture, Source));

        var entries = fixture.ReadJson("snapshots/localstack-current.json")["entries"]!.AsArray();
        Assert.Equal(["alpha", "zeta"], entries.Select(entry => entry!["key"]!.GetValue<string>()));
        Assert.Null(entries[0]!["minimumPlans"]);
        Assert.Equal(["Ultimate", "Base"], entries[1]!["minimumPlans"]!.AsArray().Select(plan => plan!.GetValue<string>()));
    }

    [Fact]
    public void S3UsesBaseServiceIdAndMatchingSmithyShape()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        Assert.Equal((0, ""), Run(fixture, Source));

        var s3 = Assert.Single(fixture.ReadJson("snapshots/aws-sdk-net.json")["entries"]!.AsArray())!;
        Assert.Equal(("S3", "AWSSDK.S3", "object-store", "ObjectStore"),
            (s3["serviceId"]!.GetValue<string>(), s3["sdkPackage"]!.GetValue<string>(),
                s3["smithySlug"]!.GetValue<string>(), s3["smithyServiceShape"]!.GetValue<string>()));
    }

    [Fact]
    public void BotocoreKeepsNewestModelPerDirectory()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        Assert.Equal((0, ""), Run(fixture, Source));

        var entries = fixture.ReadJson("snapshots/botocore.json")["entries"]!.AsArray();
        Assert.Equal([("s3", "S3", "new-endpoint"), ("s3-control", "S3", "same-id")],
            entries.Select(entry => (entry!["directory"]!.GetValue<string>(),
                entry["serviceId"]!.GetValue<string>(), entry["endpointPrefix"]!.GetValue<string>())));
    }

    [Fact]
    public void FlociKeepsNonStatusDescriptorAndJsonOnlyTargets()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        Assert.Equal((0, ""), Run(fixture, Source));

        var sts = Assert.Single(fixture.ReadJson("snapshots/floci.json")["entries"]!.AsArray())!;
        Assert.Equal(("sts", "iam", false), (sts["key"]!.GetValue<string>(),
            sts["configKey"]!.GetValue<string>(), sts["includeInStatus"]!.GetValue<bool>()));
        Assert.Equal(["Extra", "Main"], sts["targetPrefixes"]!.AsArray().Select(value => value!.GetValue<string>()));
        Assert.Equal(["STS"], sts["cborSdkServiceIds"]!.AsArray().Select(value => value!.GetValue<string>()));
    }

    [Fact]
    public void FlociResolvesSwfTargetsFromTheSameCommit()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        Assert.Equal((0, ""), Run(fixture, uri => uri.AbsolutePath.EndsWith("/ResolvedServiceCatalog.java", StringComparison.Ordinal)
            ? Response(Registry.Replace("\"Main.\"", "SwfConstants.TARGET_PREFIX", StringComparison.Ordinal)) : Source(uri)));

        var row = Assert.Single(fixture.ReadJson("snapshots/floci.json")["entries"]!.AsArray())!;
        Assert.Equal(["Extra", "PinnedTarget"], row["targetPrefixes"]!.AsArray().Select(value => value!.GetValue<string>()));
    }

    [Fact]
    public void FlociMatrixKeepsDistinctFacetsOfSharedPage()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        Assert.Equal((0, ""), Run(fixture, Source));

        var entries = fixture.ReadJson("snapshots/floci-matrix.json")["entries"]!.AsArray();
        Assert.Equal([("api.md#v2", "API v2"), ("api.md|API", "API"),
                ("iot.md|IoT Core", "IoT Core"), ("iot.md|IoT Data", "IoT Data")],
            entries.Select(entry => (entry!["key"]!.GetValue<string>(), entry["displayName"]!.GetValue<string>())));
        Assert.Equal(["v2"], entries[1]!["facets"]!.AsArray().Select(value => value!.GetValue<string>()));
    }

    [Theory]
    [InlineData("| [Other API](api.md#v2) | / | JSON | 2 |", "api.md#v2")]
    [InlineData("| [IoT Core](iot.md) | / | JSON | 2 |", "iot.md|IoT Core")]
    public void RefreshRejectsDuplicateFlociMatrixKeysWithoutPublishing(string row, string key)
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        var before = fixture.ReadBytes("snapshots/localstack-current.json");

        Assert.Equal((1, $"floci-matrix has duplicate key '{key}'."), Run(fixture, uri =>
            uri.AbsolutePath.EndsWith("/index.md", StringComparison.Ordinal) ? Response(Matrix + "\n" + row) : Source(uri)));
        Assert.Equal(before, fixture.ReadBytes("snapshots/localstack-current.json"));
    }

    private const string Matrix = """
        ## Service Matrix
        | Service | Endpoint | Protocol | Supported operations |
        |---|---|---|---|
        | [IoT Data](iot.md) | / | JSON | 3 |
        | [API v2](api.md#v2) | / | JSON | 5 |
        | [IoT Core](iot.md) | / | JSON | 4 |
        | [API](api.md) | / | JSON | 3 |
        """;

    private const string Registry = """
        this.catalog = new ServiceCatalog(List.of(
            descriptor("sts", "iam", config.services().iam().enabled(), false,
                null, null, 5000L, null, ServiceProtocol.JSON, protocols(ServiceProtocol.JSON),
                Set.of("Main."), Set.of("sts"), Set.of("STS"), Set.of(), "Extra.")
        ));
        """;

    [Theory]
    [InlineData("ref", "0.0.1-fixture")]
    [InlineData("integrity", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void RefreshRejectsMismatchedFlociPinsBeforeFetching(string field, string value)
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        const string path = "sources/sources.lock.json";
        var sourceLock = fixture.ReadJson(path);
        sourceLock["sources"]!["floci-matrix"]![field] = value;
        fixture.WriteJson(path, sourceLock);

        Assert.Equal((1, "floci and floci-matrix must pin the same Git tag and commit."),
            Run(fixture, _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
    }

    [Theory]
    [InlineData("/aws/", "sdk/src/Services/Other/Generated/AmazonOtherConfig.cs", """base.ServiceId = "S3";""",
        "aws-sdk-net has duplicate service ID 'S3' in 'sdk/src/Services/Other/Generated/AmazonOtherConfig.cs'.")]
    [InlineData("/boto/", "botocore/data/s3/2001-01-01/service-2.json", """{"metadata":{"serviceId":42}}""",
        "botocore has incomplete or duplicate service metadata in 'botocore/data/s3/2001-01-01/service-2.json'.")]
    public void RefreshRejectsInvalidSourceRecordsWithoutPublishing(string owner, string path, string body, string error)
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        const string coverage = "snapshots/localstack-current.json";
        var before = fixture.ReadBytes(coverage);
        Assert.Equal((1, error), Run(fixture, uri =>
            uri.Host == "codeload.github.com" && uri.AbsolutePath.StartsWith(owner, StringComparison.Ordinal)
                ? Archive(("sdk/src/Services/S3/Generated/AmazonS3Config.cs", """base.ServiceId = "S3";"""), (path, body))
                : Source(uri)));
        Assert.Equal(before, fixture.ReadBytes(coverage));
    }

    private static HttpResponseMessage Source(Uri uri) => uri.Host switch
    {
        "api.github.com" when uri.AbsolutePath.Contains("/boto/", StringComparison.Ordinal) &&
            uri.AbsolutePath.Contains("/git/ref/", StringComparison.Ordinal) =>
            Response("""{"object":{"type":"tag","sha":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}}"""),
        "api.github.com" => Tag(uri),
        "docs.localstack.cloud" => Response(Coverage),
        "codeload.github.com" when uri.AbsolutePath.StartsWith("/aws/", StringComparison.Ordinal) =>
            Archive(
                ("sdk/src/Services/S3/Generated/AmazonS3Config.cs", """base.ServiceId = "S3";"""),
                ("generator/ServiceModels/object-store/smithy.json",
                    """{"shapes":{"test#ObjectStore":{"type":"service","traits":{"aws.api#service":{"sdkId":"S3"}}}}}""")),
        "codeload.github.com" => Archive(
            ("botocore/data/s3/2000-01-01/service-2.json", """{"metadata":{"serviceId":"S3 old","endpointPrefix":"old"}}"""),
            ("botocore/data/s3/2001-01-01/service-2.json", """{"metadata":{"serviceId":"S3","endpointPrefix":"new-endpoint"}}"""),
            ("botocore/data/s3-control/2000-01-01/service-2.json", """{"metadata":{"serviceId":"S3","endpointPrefix":"same-id"}}""")),
        "raw.githubusercontent.com" when uri.AbsolutePath.EndsWith("/SwfConstants.java", StringComparison.Ordinal) =>
            Response("""public static final String TARGET_PREFIX = "PinnedTarget.";"""),
        "raw.githubusercontent.com" when uri.AbsolutePath.EndsWith("/ResolvedServiceCatalog.java", StringComparison.Ordinal) =>
            Response(Registry),
        "raw.githubusercontent.com" => Response(Matrix),
        _ => throw new InvalidOperationException($"Unexpected test URI: {uri}"),
    };

    private static HttpResponseMessage Archive(params (string Path, string Body)[] files)
    {
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
        using (var tar = new TarWriter(gzip))
        {
            foreach (var (path, body) in files)
            {
                using var data = new MemoryStream(Encoding.UTF8.GetBytes(body));
                tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, $"archive/{path}") { DataStream = data });
            }
        }

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(buffer.ToArray()) };
    }

    private static void SetDates(Fixture fixture, Action<JsonNode>? changeCoverage = null)
    {
        const string path = "sources/sources.lock.json";
        var sourceLock = fixture.ReadJson(path);
        foreach (var source in sourceLock["sources"]!.AsObject())
        {
            source.Value!["capturedAt"] = "2000-01-01";
        }

        var coverage = sourceLock["sources"]!["localstack-current"]!;
        coverage["integrity"] = $"sha256:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Coverage)))}";
        coverage["sourceRevision"] = "revision";
        changeCoverage?.Invoke(coverage);
        fixture.WriteJson(path, sourceLock);
    }

    private static HttpResponseMessage Tag(Uri uri)
    {
        var digit = uri.AbsolutePath.Split('/')[3] switch
        {
            "aws-sdk-net" => '1',
            "botocore" => '2',
            "floci" => '5',
            _ => throw new InvalidOperationException($"Unexpected tag URI: {uri}"),
        };
        return Response($$$"""{"object":{"type":"commit","sha":"{{{new string(digit, 40)}}}"}}""");
    }

    private static (int, string) Run(Fixture fixture, Func<Uri, HttpResponseMessage> get)
    {
        using var error = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        var code = Program.Run(fixture.Root, ["refresh"], TextWriter.Null, error, get);
        return (code, error.ToString().TrimEnd());
    }

    private static HttpResponseMessage Response(string text) =>
        new(HttpStatusCode.OK) { Content = new StringContent(text) };
}
