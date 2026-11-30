using System.Globalization;
using System.Text.Json.Nodes;

namespace ServiceLedger;

internal static class Refresh
{
    internal static void Run(CatalogFiles files, HttpClient http)
    {
        http.DefaultRequestHeaders.UserAgent.ParseAdd("aws-service-ledger");
        Run(files, uri => http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult());
    }

    internal static void Run(CatalogFiles files, Func<Uri, HttpResponseMessage> get)
    {
        var sourceLock = files.Parse<SourceLock>(CatalogFiles.LockPath, "sources-lock.schema.json");
        foreach (var (source, pin) in sourceLock.Sources.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (pin.CapturedAt is null)
            {
                throw new InvalidDataException($"{CatalogFiles.LockPath} has no capturedAt for '{source}'.");
            }
        }

        var pins = sourceLock.Sources;
        var floci = pins["floci"];
        var matrix = pins["floci-matrix"];
        if (floci.Ref != matrix.Ref || floci.Integrity != matrix.Integrity)
        {
            throw new InvalidDataException("floci and floci-matrix must pin the same Git tag and commit.");
        }

        const string legacySource = "localstack-legacy";
        var legacyPin = pins[legacySource];
        var legacy = files.LoadSnapshot<VendorEntry>(legacySource, legacyPin);
        var legacyVendor = legacy.Vendor!;
        if (legacy.CapturedAt != legacyPin.CapturedAt || legacyVendor.CapturedAt != legacy.CapturedAt
            || legacyVendor.MembershipSource || legacyVendor.SourceKind != "health-snapshot"
            || legacyVendor.Version != legacyPin.Ref || legacyVendor.ImageReference != legacyPin.ImageReference
            || legacy.Entries.Length == 0
            || legacy.Entries.Select(entry => entry.Key).Distinct(StringComparer.Ordinal).Count() != legacy.Entries.Length)
        {
            throw new InvalidDataException($"{CatalogFiles.SnapshotPath(legacySource)} has inconsistent frozen health data.");
        }

        VerifyTag(get, "aws-sdk-net", "aws/aws-sdk-net", pins["aws-sdk-net"]);
        VerifyTag(get, "botocore", "boto/botocore", pins["botocore"]);
        VerifyTag(get, "floci", "floci-io/floci", pins["floci"]);
        var staged = new Dictionary<string, string>(StringComparer.Ordinal);
        const string coverageSource = "localstack-current";
        const string coverageUrl = "https://docs.localstack.cloud/api-coverage/v1/index.json";
        using var coverage = Read(get, coverageUrl, coverageSource);
        var coverageBytes = coverage.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
        Stage(files, pins, staged, EmulatorSourceReaders.Coverage(coverageBytes, pins[coverageSource], coverageUrl));
        ReadArchive("aws-sdk-net", "aws/aws-sdk-net", AwsSourceReaders.Sdk);
        ReadArchive("botocore", "boto/botocore", AwsSourceReaders.Botocore);
        var raw = $"https://raw.githubusercontent.com/floci-io/floci/{floci.Integrity}/";
        const string javaRoot = "src/main/java/io/floci/aws/";
        var registryUrl = raw + javaRoot + "core/common/ResolvedServiceCatalog.java";
        using var registryResponse = Read(get, registryUrl, "floci");
        using var matrixResponse = Read(get, raw + "docs/services/index.md", "floci-matrix");
        var java = registryResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        using var swfResponse = java.Contains("SwfConstants.", StringComparison.Ordinal)
            ? Read(get, raw + javaRoot + "services/swf/model/SwfConstants.java", "floci SWF constants") : null;
        var swfConstants = swfResponse?.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        Stage(files, pins, staged, EmulatorSourceReaders.Floci(java, swfConstants, floci, registryUrl));
        Stage(files, pins, staged, new Snapshot<JsonObject>("floci-matrix", matrix.Ref, matrix.Integrity, matrix.CapturedAt!,
            null, EmulatorSourceReaders.FlociMatrix(matrixResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult()), null));
        var lockContents = CatalogFiles.Serialize(sourceLock);
        files.Parse<SourceLock>(System.Text.Encoding.UTF8.GetBytes(lockContents), CatalogFiles.LockPath, "sources-lock.schema.json");
        foreach (var (path, contents) in staged)
        {
            files.Write(path, contents);
        }

        files.Write(CatalogFiles.LockPath, lockContents);

        void ReadArchive<T>(string source, string repository, Func<Stream, T[]> parse)
        {
            var pin = pins[source];
            using var response = Read(get, $"https://codeload.github.com/{repository}/tar.gz/{pin.Integrity}", source);
            using var body = response.Content.ReadAsStream();
            var snapshot = new Snapshot<T>(source, pin.Ref, pin.Integrity, pin.CapturedAt!, null, parse(body), null);
            Stage(files, pins, staged, snapshot);
        }
    }

    private static void Stage<T>(CatalogFiles files, Dictionary<string, SourcePin> pins,
        Dictionary<string, string> staged, Snapshot<T> snapshot)
    {
        var path = CatalogFiles.SnapshotPath(snapshot.Source);
        var contents = CatalogFiles.Serialize(snapshot);
        var bytes = System.Text.Encoding.UTF8.GetBytes(contents);
        files.Parse<Snapshot<T>>(bytes, path, "snapshot.schema.json");
        staged.Add(path, contents);
        pins[snapshot.Source] = pins[snapshot.Source] with { SnapshotSha256 = CatalogFiles.Sha256(bytes) };
    }

    private static void VerifyTag(Func<Uri, HttpResponseMessage> get, string source, string repository, SourcePin pin)
    {
        var root = $"https://api.github.com/repos/{repository}/git/";
        var url = $"ref/tags/{Uri.EscapeDataString(pin.Ref)}";
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (visited.Add(url))
        {
            using var response = Read(get, root + url, $"{source} tag");
            using var body = response.Content.ReadAsStream();
            JsonObject? target;
            try
            {
                target = JsonNode.Parse(body)?["object"]?.AsObject();
            }
            catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidOperationException)
            {
                throw new InvalidDataException($"{source} tag response is not valid GitHub tag JSON.");
            }

            if (target?["sha"] is JsonValue shaValue && shaValue.TryGetValue<string>(out var sha)
                && sha.Length == 40 && sha.All(Uri.IsHexDigit))
            {
                switch (target["type"]?.ToString())
                {
                    case "commit" when sha == pin.Integrity:
                        return;
                    case "tag":
                        url = $"tags/{sha}";
                        continue;
                }
            }

            break;
        }

        throw new InvalidDataException($"{source} tag '{pin.Ref}' does not resolve to its locked commit.");
    }

    private static HttpResponseMessage Read(Func<Uri, HttpResponseMessage> get, string url, string source)
    {
        HttpResponseMessage response;
        try
        {
            response = get(new Uri(url));
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            throw new InvalidDataException($"{source} public read failed.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
            response.Dispose();
            throw new InvalidDataException($"{source} read returned HTTP {status}; redirects and authentication are not allowed.");
        }

        return response;
    }
}
