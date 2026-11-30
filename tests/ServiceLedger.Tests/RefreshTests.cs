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

    [Fact]
    public void RefreshRejectsLegacyTagMismatchBeforeAnyRequestOrWrite()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        const string image = "fixture.invalid/localstack-legacy:4.13.0";
        fixture.ChangeSnapshot("localstack-legacy", snapshot => snapshot["vendor"]!["imageReference"] = image);
        var path = CatalogFiles.LockPath;
        var sourceLock = fixture.ReadJson(path);
        sourceLock["sources"]!["localstack-legacy"]!["imageReference"] = image;
        fixture.WriteJson(path, sourceLock);
        var before = OutputPaths(fixture).Select(fixture.ReadBytes).ToArray();
        var requests = 0;
        var result = Run(fixture, uri =>
        {
            requests++;
            return Source(uri);
        });

        Assert.Equal((1, "sources/sources.lock.json image tag does not match the ref for 'localstack-legacy'."), result);
        Assert.Equal(0, requests);
        Assert.Equal(before, OutputPaths(fixture).Select(fixture.ReadBytes));
    }

    private static string[] OutputPaths(Fixture fixture) =>
        Directory.GetFiles(Path.Combine(fixture.Root, "snapshots"), "*.json")
            .Order(StringComparer.Ordinal).Append(CatalogFiles.LockPath).ToArray();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RefreshValidatesAndPreservesFrozenLegacyBytes(bool tampered)
    {
        using var fixture = new Fixture();
        var files = new CatalogFiles(fixture.Root);
        Assert.Equal(files.Read(CatalogFiles.LockPath), Encoding.UTF8.GetBytes(
            CatalogFiles.Serialize(files.Parse<SourceLock>(CatalogFiles.LockPath, "sources-lock.schema.json"))));
        SetDates(fixture);
        const string legacy = "snapshots/localstack-legacy.json";
        var original = fixture.ReadBytes(legacy);
        if (tampered)
        {
            original = [.. original, (byte)'\n'];
            File.WriteAllBytes(Path.Combine(fixture.Root, legacy), original);
        }
        var result = Run(fixture, Source);

        Assert.Equal(tampered
            ? (1, "snapshots/localstack-legacy.json SHA-256 does not match sources/sources.lock.json.") : (0, ""), result);
        Assert.Equal(original, fixture.ReadBytes(legacy));
        if (!tampered)
        {
            var first = OutputPaths(fixture).Select(fixture.ReadBytes).ToArray();
            Assert.All(first, bytes => Assert.Equal(((byte)'{', false, (byte)'\n'), (bytes[0], bytes.Contains((byte)'\r'), bytes[^1])));
            Assert.Equal((0, ""), Run(fixture, Source));
            Assert.Equal(first, OutputPaths(fixture).Select(fixture.ReadBytes));
        }
    }

    [Fact]
    public void RefreshWritesFullyPopulatedPinsInSchemaOrder()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        Assert.Equal((0, ""), Run(fixture, Source));
        var pin = fixture.ReadJson(CatalogFiles.LockPath)["sources"]!["localstack-current"]!.AsObject();

        Assert.Equal(["ref", "integrity", "imageReference", "generatedAt", "sourceRevision", "capturedAt", "snapshotSha256"],
            pin.Select(property => property.Key));
    }

    [Fact]
    public void RefreshSanitizesDuplicateTagProperties()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        const string marker = "DO-NOT-ECHO";
        const string json = """{"object":{"DO-NOT-ECHO":0,"DO-NOT-ECHO":1,"sha":"1111111111111111111111111111111111111111","type":"commit"}}""";
        static HttpResponseMessage Get(Uri _) => Response(json);

        const string error = "aws-sdk-net tag response 1 is not valid GitHub tag JSON.";
        var result = Run(fixture, Get);
        Assert.Equal((1, error), result);
        Assert.DoesNotContain(marker, result.Item2, StringComparison.Ordinal);
        var exception = Assert.Throws<InvalidDataException>(() => Refresh.Run(new CatalogFiles(fixture.Root), Get));
        Assert.Equal(error, exception.Message);
        Assert.DoesNotContain(marker, exception.Message, StringComparison.Ordinal);
        Assert.Contains(marker, Assert.IsType<ArgumentException>(exception.InnerException).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RefreshRetainsTheArchiveParseCauseWithoutPrintingIt()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        const string marker = "DO-NOT-ECHO";
        static HttpResponseMessage Get(Uri uri) => uri.Host == "codeload.github.com"
            ? Archive(("generator/ServiceModels/sample/smithy.json", """{"DO-NOT-ECHO":0,"DO-NOT-ECHO":1}""")) : Source(uri);

        var result = Run(fixture, Get);
        Assert.Equal((1, "aws-sdk-net response could not be read or parsed."), result);
        Assert.DoesNotContain(marker, result.Item2, StringComparison.Ordinal);
        var exception = Assert.Throws<InvalidDataException>(() => Refresh.Run(new CatalogFiles(fixture.Root), Get));
        Assert.Contains(marker, Assert.IsType<ArgumentException>(exception.InnerException).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("commit", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "aws-sdk-net tag does not resolve to its locked commit.")]
    [InlineData("tag", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "aws-sdk-net tag does not resolve to its locked commit.")]
    [InlineData("redirect", "", "aws-sdk-net tag read returned HTTP 302; redirects and authentication are not allowed.")]
    [InlineData("auth", "", "aws-sdk-net tag read returned HTTP 401; redirects and authentication are not allowed.")]
    [InlineData("html", "", "aws-sdk-net tag response 1 is not valid GitHub tag JSON.")]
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

    [Theory]
    [InlineData("|---|---|---|---|", "")]
    [InlineData("---|---|---|---", "")]
    [InlineData(":--- | ---: | :---: | ---", "")]
    [InlineData("|---|---|---|---|", "\n\n### Other table\n| Name | Data |\n|---|---|\n| Other | Data |")]
    public void FlociMatrixKeepsDistinctFacetsOfSharedPage(string separator, string suffix)
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        var body = MatrixColumns + "\n" + separator + "\n" + MatrixFirstRow + "\n" + MatrixRows + suffix;
        Assert.Equal((0, ""), Run(fixture, uri =>
            uri.AbsolutePath.EndsWith("/index.md", StringComparison.Ordinal) ? Response(body) : Source(uri)));

        var entries = fixture.ReadJson("snapshots/floci-matrix.json")["entries"]!.AsArray();
        Assert.Equal([("api.md#v2", "API v2"), ("api.md|API", "API"),
                ("iot.md|IoT Core", "IoT Core"), ("iot.md|IoT Data", "IoT Data")],
            entries.Select(entry => (entry!["key"]!.GetValue<string>(), entry["displayName"]!.GetValue<string>())));
        Assert.Equal(["v2"], entries[1]!["facets"]!.AsArray().Select(value => value!.GetValue<string>()));
    }

    [Theory]
    [InlineData("/index.md", Matrix + "\n| [Other API](api.md#v2) | / | JSON | 2 |", "floci-matrix row 5 has a duplicate key.")]
    [InlineData("/index.md", Matrix + "\n| [IoT Core](iot.md) | / | JSON | 2 |", "floci-matrix row 5 has a duplicate key.")]
    [InlineData("/index.md", Matrix + "\n| DO-NOT-ECHO | / | JSON | 2 |", "floci-matrix row 5 is not a linked service row.")]
    [InlineData("/index.md", MatrixHeader, "floci-matrix has no service rows.")]
    [InlineData("/index.md", MatrixColumns + "\n" + MatrixRows, "floci-matrix has no valid table separator.")]
    [InlineData("/index.md", MatrixColumns + "\n|---|--|---|---|\n" + MatrixRows, "floci-matrix has no valid table separator.")]
    [InlineData("/index.md", MatrixColumns + "\n|---|---|---|\n" + MatrixRows, "floci-matrix has no valid table separator.")]
    [InlineData("/index.md", MatrixHeader + "\n" + MatrixFirstRow + "\n\n" + MatrixRows, "floci-matrix has a table row after the table ended.")]
    [InlineData("/ResolvedServiceCatalog.java", "new ServiceCatalog(List.of());", "floci registry has no descriptors.")]
    [InlineData("/ResolvedServiceCatalog.java", """new ServiceCatalog(List.of(descriptor("sts")));""",
        "floci registry descriptor 1 has malformed arguments.")]
    public void RefreshRejectsInvalidFlociDataWithoutPublishing(string path, string body, string error)
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        var before = OutputPaths(fixture).Select(fixture.ReadBytes).ToArray();

        Assert.Equal((1, error), Run(fixture, uri =>
            uri.AbsolutePath.EndsWith(path, StringComparison.Ordinal) ? Response(body) : Source(uri)));
        Assert.Equal(before, OutputPaths(fixture).Select(fixture.ReadBytes));
    }

    private const string MatrixColumns = """
        ## Service Matrix
        | Service | Endpoint | Protocol | Supported operations |
        """;

    private const string MatrixHeader = MatrixColumns + "\n|---|---|---|---|";
    private const string MatrixFirstRow = "| [IoT Data](iot.md) | / | JSON | 3 |";
    private const string Matrix = MatrixHeader + "\n" + MatrixFirstRow + "\n" + MatrixRows;
    private const string MatrixRows = """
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
        "aws-sdk-net archive entry 2 has a duplicate service ID.")]
    [InlineData("/boto/", "botocore/data/s3/2001-01-01/service-2.json", """{"metadata":{"serviceId":42}}""",
        "botocore archive entry 2 has incomplete or duplicate service metadata.")]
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

    [Fact]
    public void RefreshDoesNotEchoRejectedUpstreamFields()
    {
        using var fixture = new Fixture();
        SetDates(fixture);
        const string marker = "DO-NOT-ECHO";
        const string body = """base.ServiceId = "DO-NOT-ECHO";""";
        HttpResponseMessage Get(Uri uri) => uri.Host == "codeload.github.com" && uri.AbsolutePath.StartsWith("/aws/", StringComparison.Ordinal)
            ? Archive(("sdk/src/Services/A/Generated/AmazonAConfig.cs", body),
                ("sdk/src/Services/B/Generated/AmazonBConfig.cs", body)) : Source(uri);
        var exception = Assert.Throws<InvalidDataException>(() => Refresh.Run(new CatalogFiles(fixture.Root), Get));
        Assert.DoesNotContain(marker, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(marker, Run(fixture, Get).Item2, StringComparison.Ordinal);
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
