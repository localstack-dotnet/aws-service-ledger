using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static ServiceLedger.Generator;

namespace ServiceLedger;

internal static class AwsSourceReaders
{
    internal static Client[] Sdk(Stream archive)
    {
        var clients = new Dictionary<string, string>(StringComparer.Ordinal);
        var shapes = new Dictionary<string, List<(string Slug, string Shape)>>(StringComparer.Ordinal);
        var source = AwsSdkNetSource;
        foreach (var (index, (path, data)) in ArchiveFiles(archive, source.Id).Index())
        {
            var config = Regex.Match(path, source.EntryPath!);
            if (config.Success)
            {
                using var reader = new StreamReader(data, leaveOpen: true);
                var ids = Regex.Matches(reader.ReadToEnd(), @"(?:\bServiceId\s*=>|\bbase\.ServiceId\s*=)\s*""([^""]+)""")
                    .Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();
                if (ids.Length != 1)
                {
                    throw new InvalidDataException(FormattableString.Invariant($"{source.Id} archive entry {index + 1} has a missing or ambiguous service ID."));
                }

                if (!clients.TryAdd(ids[0], $"AWSSDK.{config.Groups[1].Value}"))
                {
                    throw new InvalidDataException(FormattableString.Invariant($"{source.Id} archive entry {index + 1} has a duplicate service ID."));
                }
            }
            else if (Regex.Match(path, source.AuxiliaryPath!) is { Success: true } model)
            {
                var entries = JsonNode.Parse(data)?["shapes"]?.AsObject()
                    ?? throw new InvalidDataException(FormattableString.Invariant($"{source.Id} archive entry {index + 1} has no Smithy shapes."));
                foreach (var (key, shape) in entries)
                {
                    if (shape?["type"]?.GetValue<string>() == "service"
                        && shape["traits"]?["aws.api#service"]?["sdkId"]?.GetValue<string>() is { } id)
                    {
                        if (!shapes.TryGetValue(id, out var matches))
                        {
                            matches = [];
                            shapes.Add(id, matches);
                        }

                        matches.Add((model.Groups[1].Value, key[(key.LastIndexOf('#') + 1)..]));
                    }
                }
            }
        }

        if (clients.Count == 0)
        {
            throw new InvalidDataException($"{source.Id} archive contains no client configs.");
        }

        return clients.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select((client, index) =>
        {
            if (!shapes.TryGetValue(client.Key, out var matches) || matches.Count != 1)
            {
                throw new InvalidDataException(FormattableString.Invariant($"{source.Id} client record {index + 1} has no unique Smithy shape."));
            }

            var (slug, shape) = matches[0];
            return new Client(client.Key, client.Value, slug, shape);
        }).ToArray();
    }

    internal static Botocore[] Botocore(Stream archive)
    {
        var models = new SortedDictionary<string, (string Date, Botocore Entry)>(StringComparer.Ordinal);
        var source = BotocoreSource;
        foreach (var (index, (path, data)) in ArchiveFiles(archive, source.Id).Index())
        {
            var model = Regex.Match(path, source.EntryPath!);
            if (!model.Success)
            {
                continue;
            }

            var directory = model.Groups[1].Value;
            var date = model.Groups[2].Value;
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw new InvalidDataException(FormattableString.Invariant($"{source.Id} archive entry {index + 1} has an invalid API date."));
            }

            if (models.TryGetValue(directory, out var previous) && string.CompareOrdinal(date, previous.Date) < 0)
            {
                continue;
            }

            if (JsonNode.Parse(data) is not JsonObject raw || raw["metadata"] is not JsonObject metadata
                || metadata["serviceId"] is not JsonValue serviceId || !serviceId.TryGetValue<string>(out var id)
                || metadata["endpointPrefix"] is not JsonValue endpoint || !endpoint.TryGetValue<string>(out var prefix)
                || date == previous.Date)
            {
                throw new InvalidDataException(FormattableString.Invariant($"{source.Id} archive entry {index + 1} has incomplete or duplicate service metadata."));
            }

            models[directory] = (date, new Botocore(directory, id, prefix));
        }

        return models.Count > 0 ? models.Values.Select(model => model.Entry).ToArray()
            : throw new InvalidDataException($"{source.Id} archive contains no service models.");
    }

    private static IEnumerable<(string Path, Stream Data)> ArchiveFiles(Stream archive, string source)
    {
        using var gzip = new GZipStream(archive, CompressionMode.Decompress);
        using var reader = new TarReader(gzip);
        while (NextEntry() is { } entry)
        {
            var separator = entry.Name.IndexOf('/');
            if (separator >= 0 && entry.DataStream is { } data
                && entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile)
            {
                yield return (entry.Name[(separator + 1)..], data);
            }
        }

        TarEntry? NextEntry()
        {
            try
            {
                return reader.GetNextEntry();
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException)
            {
                throw new InvalidDataException($"{source} archive has a malformed tar entry.", exception);
            }
        }
    }
}
