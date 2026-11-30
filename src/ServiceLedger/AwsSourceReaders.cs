using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ServiceLedger;

internal static class AwsSourceReaders
{
    internal static Client[] Sdk(Stream archive)
    {
        var clients = new Dictionary<string, string>(StringComparer.Ordinal);
        var shapes = new Dictionary<string, List<(string Slug, string Shape)>>(StringComparer.Ordinal);
        foreach (var (path, data) in ArchiveFiles(archive))
        {
            var config = Regex.Match(path, @"^sdk/src/Services/([^/]+)/Generated/Amazon[^/]+Config\.cs$");
            if (config.Success)
            {
                using var reader = new StreamReader(data, leaveOpen: true);
                var ids = Regex.Matches(reader.ReadToEnd(), @"(?:\bServiceId\s*=>|\bbase\.ServiceId\s*=)\s*""([^""]+)""")
                    .Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();
                if (ids.Length != 1)
                {
                    throw new InvalidDataException($"aws-sdk-net has a missing or ambiguous service ID in '{path}'.");
                }

                if (!clients.TryAdd(ids[0], $"AWSSDK.{config.Groups[1].Value}"))
                {
                    throw new InvalidDataException($"aws-sdk-net has duplicate service ID '{ids[0]}' in '{path}'.");
                }
            }
            else if (Regex.Match(path, @"^generator/ServiceModels/([^/]+)/smithy\.json$") is { Success: true } model)
            {
                var entries = JsonNode.Parse(data)?["shapes"]?.AsObject()
                    ?? throw new InvalidDataException($"aws-sdk-net has no Smithy shapes in '{path}'.");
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
            throw new InvalidDataException("aws-sdk-net archive contains no client configs.");
        }

        return clients.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(client =>
        {
            if (!shapes.TryGetValue(client.Key, out var matches) || matches.Count != 1)
            {
                throw new InvalidDataException($"aws-sdk-net has no unique Smithy shape for '{client.Key}'.");
            }

            var (slug, shape) = matches[0];
            return new Client(client.Key, client.Value, slug, shape);
        }).ToArray();
    }

    internal static Botocore[] Botocore(Stream archive)
    {
        var models = new SortedDictionary<string, (string Date, Botocore Entry)>(StringComparer.Ordinal);
        foreach (var (path, data) in ArchiveFiles(archive))
        {
            var model = Regex.Match(path, @"^botocore/data/([^/]+)/([^/]+)/service-2\.json$");
            if (!model.Success)
            {
                continue;
            }

            var directory = model.Groups[1].Value;
            var date = model.Groups[2].Value;
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw new InvalidDataException($"botocore has an invalid API date in '{path}'.");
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
                throw new InvalidDataException($"botocore has incomplete or duplicate service metadata in '{path}'.");
            }

            models[directory] = (date, new Botocore(directory, id, prefix));
        }

        return models.Count > 0 ? models.Values.Select(model => model.Entry).ToArray()
            : throw new InvalidDataException("botocore archive contains no service models.");
    }

    private static IEnumerable<(string Path, Stream Data)> ArchiveFiles(Stream archive)
    {
        using var gzip = new GZipStream(archive, CompressionMode.Decompress);
        using var reader = new TarReader(gzip);
        while (reader.GetNextEntry() is { } entry)
        {
            var separator = entry.Name.IndexOf('/');
            if (separator >= 0 && entry.DataStream is { } data
                && entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile)
            {
                yield return (entry.Name[(separator + 1)..], data);
            }
        }
    }
}
