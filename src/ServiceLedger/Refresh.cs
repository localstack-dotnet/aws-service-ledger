using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using static ServiceLedger.Generator;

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
        var sourceLock = files.Parse<SourceLock>(CatalogFiles.LockPath, CatalogFiles.LockSchema);
        foreach (var (source, pin) in sourceLock.Sources.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (pin.CapturedAt is null)
            {
                throw new InvalidDataException($"{CatalogFiles.LockPath} has no capturedAt for '{source}'.");
            }
        }

        var pins = sourceLock.Sources;
        var floci = pins[FlociSource.Id];
        var matrix = pins[FlociMatrixSource.Id];
        if (floci.Ref != matrix.Ref || floci.Integrity != matrix.Integrity)
        {
            throw new InvalidDataException($"{FlociSource.Id} and {FlociMatrixSource.Id} must pin the same Git tag and commit.");
        }

        var legacySource = LocalStackLegacySource.Id;
        var legacyPin = pins[legacySource];
        CheckImageTag(legacySource, legacyPin);
        var legacy = files.LoadSnapshot<VendorEntry>(legacySource, legacyPin);
        var legacyVendor = legacy.Vendor!;
        if (legacyVendor.CapturedAt != legacy.CapturedAt
            || legacyVendor.MembershipSource != LocalStackLegacySource.MembershipSource
            || legacyVendor.SourceKind != LocalStackLegacySource.SourceKind
            || legacyVendor.Version != legacyPin.Ref || legacyVendor.ImageReference != legacyPin.ImageReference
            || legacy.Entries.Length == 0
            || legacy.Entries.Select(entry => entry.Key).Distinct(StringComparer.Ordinal).Count() != legacy.Entries.Length)
        {
            throw new InvalidDataException($"{CatalogFiles.SnapshotPath(legacySource)} has inconsistent frozen health data.");
        }

        foreach (var source in GitTagSources)
        {
            VerifyTag(get, source, pins[source.Id]);
        }

        var staged = new Dictionary<string, string>(StringComparer.Ordinal);
        var coverageSource = LocalStackCurrentSource.Id;
        var coverageUrl = LocalStackCurrentSource.FetchUrl();
        using var coverage = Read(get, coverageUrl, coverageSource);
        var current = ReadContent(coverageSource, () => EmulatorSourceReaders.Coverage(
            coverage.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult(), pins[coverageSource], coverageUrl));
        Stage(files, pins, staged, current);
        ReadArchive(AwsSdkNetSource, AwsSourceReaders.Sdk, entries => RemovedClients(files, get, entries));
        ReadArchive(BotocoreSource, AwsSourceReaders.Botocore);
        var registryUrl = FlociSource.FetchUrl(floci.Integrity);
        using var registryResponse = Read(get, registryUrl, FlociSource.Id);
        using var matrixResponse = Read(get, FlociMatrixSource.FetchUrl(matrix.Integrity), FlociMatrixSource.Id);
        var java = ReadText(FlociSource.Id, registryResponse);
        using var swfResponse = java.Contains("SwfConstants.", StringComparison.Ordinal)
            ? Read(get, FlociSource.FetchUrl(floci.Integrity, FlociSource.AuxiliaryPath), $"{FlociSource.Id} SWF constants") : null;
        var swfConstants = swfResponse is null ? null : ReadText($"{FlociSource.Id} SWF constants", swfResponse);
        Stage(files, pins, staged, ReadContent(FlociSource.Id, () => EmulatorSourceReaders.Floci(java, swfConstants, floci, registryUrl)));
        Stage(files, pins, staged, new Snapshot<JsonObject>(FlociMatrixSource.Id, matrix.Ref, matrix.Integrity, matrix.CapturedAt!,
            null, EmulatorSourceReaders.FlociMatrix(ReadText(FlociMatrixSource.Id, matrixResponse)), null));
        var lockContents = CatalogFiles.Serialize(sourceLock);
        files.Parse<SourceLock>(System.Text.Encoding.UTF8.GetBytes(lockContents), CatalogFiles.LockPath, CatalogFiles.LockSchema);
        foreach (var (path, contents) in staged)
        {
            files.Write(path, contents);
        }

        files.Write(CatalogFiles.LockPath, lockContents);

        void ReadArchive<T>(VendorDefinition source, Func<Stream, T[]> parse,
            Func<T[], Dictionary<string, string>?>? removed = null)
        {
            var pin = pins[source.Id];
            using var response = Read(get, source.FetchUrl(pin.Integrity), source.Id);
            var entries = ReadContent(source.Id, () =>
            {
                using var body = response.Content.ReadAsStream();
                return parse(body);
            });
            var snapshot = new Snapshot<T>(source.Id, pin.Ref, pin.Integrity, pin.CapturedAt!, null, entries, removed?.Invoke(entries));
            Stage(files, pins, staged, snapshot);
        }
    }

    // Verify needs the last version for as long as the release baseline lists the client as active, so entries carry forward.
    private static Dictionary<string, string>? RemovedClients(
        CatalogFiles files, Func<Uri, HttpResponseMessage> get, Client[] entries)
    {
        var previous = files.Parse<Snapshot<Client>>(CatalogFiles.SnapshotPath(AwsSdkNetSource.Id), CatalogFiles.SnapshotSchema);
        var current = entries.Select(client => client.ServiceId).ToHashSet(StringComparer.Ordinal);
        var removed = new SortedDictionary<string, string>(previous.Removed ?? [], StringComparer.Ordinal);
        foreach (var client in previous.Entries.Where(client => !current.Contains(client.ServiceId)))
        {
            removed[client.ServiceId] = LastPackageVersion(get, client.SdkPackage);
        }

        var remaining = removed.Where(pair => !current.Contains(pair.Key)).ToDictionary(StringComparer.Ordinal);
        return remaining.Count == 0 ? null : remaining;
    }

    private static string LastPackageVersion(Func<Uri, HttpResponseMessage> get, string package)
    {
        var source = $"{package} NuGet versions";
        using var response = Read(get, $"https://api.nuget.org/v3-flatcontainer/{package.ToLowerInvariant()}/index.json", source);
        // NuGet lists versions in ascending order.
        return ReadContent(source, () => JsonNode.Parse(ReadText(source, response))?["versions"]?.AsArray()
                .Select(version => version!.GetValue<string>()).LastOrDefault(version => !version.Contains('-', StringComparison.Ordinal)))
            ?? throw new InvalidDataException($"{source} contain no stable version.");
    }

    private static string ReadText(string source, HttpResponseMessage response) =>
        ReadContent(source, () => response.Content.ReadAsStringAsync().GetAwaiter().GetResult());

    private static T ReadContent<T>(string source, Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is IOException or JsonException or InvalidOperationException
            or HttpRequestException or OperationCanceledException or ArgumentException)
        {
            throw new InvalidDataException($"{source} response could not be read or parsed.", exception);
        }
    }

    private static void Stage<T>(CatalogFiles files, Dictionary<string, SourcePin> pins,
        Dictionary<string, string> staged, Snapshot<T> snapshot)
    {
        var path = CatalogFiles.SnapshotPath(snapshot.Source);
        var contents = CatalogFiles.Serialize(snapshot);
        var bytes = System.Text.Encoding.UTF8.GetBytes(contents);
        files.Parse<Snapshot<T>>(bytes, path, CatalogFiles.SnapshotSchema);
        staged.Add(path, contents);
        pins[snapshot.Source] = pins[snapshot.Source] with { SnapshotSha256 = CatalogFiles.Sha256(bytes) };
    }

    private static void VerifyTag(Func<Uri, HttpResponseMessage> get, VendorDefinition source, SourcePin pin)
    {
        var url = source.TagUrl(pin.Ref);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (visited.Add(url))
        {
            using var response = Read(get, url, $"{source.Id} tag");
            try
            {
                using var body = ReadContent($"{source.Id} tag", () => response.Content.ReadAsStream());
                var target = JsonNode.Parse(body)?["object"]?.AsObject();
                if (target?["sha"] is JsonValue shaValue && shaValue.TryGetValue<string>(out var sha)
                    && sha.Length == 40 && sha.All(Uri.IsHexDigit))
                {
                    switch (target["type"]?.GetValue<string>())
                    {
                        case "commit" when sha == pin.Integrity:
                            return;
                        case "tag":
                            url = source.TagObjectUrl(sha);
                            continue;
                    }
                }
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException or IOException or ArgumentException)
            {
                throw new InvalidDataException(FormattableString.Invariant($"{source.Id} tag response {visited.Count} is not valid GitHub tag JSON."), exception);
            }

            break;
        }

        throw new InvalidDataException($"{source.Id} tag does not resolve to its locked commit.");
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
            throw new InvalidDataException($"{source} public read failed.", exception);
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
