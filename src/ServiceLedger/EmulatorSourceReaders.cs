using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static ServiceLedger.Generator;

namespace ServiceLedger;

internal static class EmulatorSourceReaders
{
    internal static Snapshot<VendorEntry> Floci(string java, string? swfConstants, SourcePin pin, string url)
    {
        const string registry = "new ServiceCatalog(List.of(";
        var source = Regex.Replace(java, """("(?:\\.|[^"\\])*")|//[^\r\n]*|/\*[\s\S]*?\*/""", match => match.Groups[1].Value);
        var start = source.IndexOf(registry, StringComparison.Ordinal);
        if (start < 0)
        {
            throw new InvalidDataException($"{FlociSource.Id} registry has no descriptor list.");
        }

        var list = JavaArguments(source, start + registry.Length);
        if (list.Count == 0)
        {
            throw new InvalidDataException($"{FlociSource.Id} registry has no descriptors.");
        }

        var entries = new SortedDictionary<string, VendorEntry>(StringComparer.Ordinal);
        foreach (var (index, descriptor) in list.Index())
        {
            if (!descriptor.StartsWith("descriptor(", StringComparison.Ordinal))
            {
                throw new InvalidDataException($"{FlociSource.Id} registry has an unexpected descriptor expression.");
            }

            var args = JavaArguments(descriptor, "descriptor(".Length);
            if (args.Count < 14 || !bool.TryParse(args[3], out var includeInStatus))
            {
                throw new InvalidDataException(FormattableString.Invariant($"{FlociSource.Id} registry descriptor {index + 1} has malformed arguments."));
            }

            var key = JavaString(args[0]);
            var config = JavaString(args[1]);
            var targets = JavaSet(args[10]).Concat(args.Skip(14))
                .Select(target => JavaTarget(target, swfConstants).TrimEnd('.'));
            var entry = new VendorEntry(key, null, config, OrderedOrNull(JavaSet(args[12]).Select(JavaString)), OrderedOrNull(targets), includeInStatus);
            if (!entries.TryAdd(key, entry))
            {
                throw new InvalidDataException(FormattableString.Invariant($"{FlociSource.Id} registry descriptor {index + 1} has a duplicate key."));
            }
        }

        var vendor = new VendorSnapshot(FlociSource.Product!, FlociSource.SourceKind!, pin.Ref, pin.ImageReference, url,
            pin.Ref, pin.Integrity, null, null, pin.CapturedAt!, FlociSource.MembershipSource);
        return new Snapshot<VendorEntry>(FlociSource.Id, pin.Ref, pin.Integrity, pin.CapturedAt!, vendor, entries.Values.ToArray(), null);
    }

    internal static JsonObject[] FlociMatrix(string markdown)
    {
        var heading = markdown.IndexOf("## Service Matrix\n", StringComparison.Ordinal);
        if (heading < 0)
        {
            throw new InvalidDataException($"{FlociMatrixSource.Id} has no Service Matrix heading.");
        }

        var table = markdown[heading..].Split('\n').Skip(1)
            .TakeWhile(line => !line.StartsWith('#'))
            .SkipWhile(line => !line.StartsWith("| Service |", StringComparison.Ordinal)).ToArray();
        if (table.Length < 2 || !Regex.IsMatch(table[1], @"^\s*\|?\s*(?::?-{3,}:?\s*\|\s*){3}:?-{3,}:?\s*\|?\s*$"))
        {
            throw new InvalidDataException($"{FlociMatrixSource.Id} has no valid table separator.");
        }

        var data = table.Skip(2);
        if (data.SkipWhile(line => !string.IsNullOrWhiteSpace(line)).Any(line => line.TrimStart().StartsWith('|')))
        {
            throw new InvalidDataException($"{FlociMatrixSource.Id} has a table row after the table ended.");
        }

        var rows = data
            .TakeWhile(line => !string.IsNullOrWhiteSpace(line))
            .Select((line, index) => (Number: index + 1, Link: Regex.Match(line, @"^\| \[([^\]]+)\]\(([^)#|]+\.md)(?:#([^)]+))?\) \|")))
            .ToArray();
        if (rows.Length == 0)
        {
            throw new InvalidDataException($"{FlociMatrixSource.Id} has no service rows.");
        }

        foreach (var row in rows.Where(row => !row.Link.Success))
        {
            throw new InvalidDataException(FormattableString.Invariant($"{FlociMatrixSource.Id} row {row.Number} is not a linked service row."));
        }

        var entries = new SortedDictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var group in rows.GroupBy(row => row.Link.Groups[2].Value, StringComparer.Ordinal))
        {
            var facets = group.Where(row => row.Link.Groups[3].Success).Select(row => row.Link.Groups[3].Value)
                .Order(StringComparer.Ordinal).ToArray();
            foreach (var row in group)
            {
                var name = row.Link.Groups[1].Value;
                var anchor = row.Link.Groups[3];
                var key = anchor.Success ? $"{group.Key}#{anchor.Value}" : $"{group.Key}|{name}";
                if (!entries.TryAdd(key, new JsonObject
                    {
                        ["key"] = key,
                        ["displayName"] = name,
                        ["facets"] = JsonSerializer.SerializeToNode(anchor.Success ? [] : facets),
                    }))
                {
                    throw new InvalidDataException(FormattableString.Invariant($"{FlociMatrixSource.Id} row {row.Number} has a duplicate key."));
                }
            }
        }

        return entries.Values.ToArray();
    }

    private static List<string> JavaArguments(string source, int start)
    {
        var parts = new List<string>();
        var depth = 0;
        var offset = start;
        foreach (Match token in Regex.Matches(source[offset..], """(?:"(?:\\.|[^"\\])*"|[(),])"""))
        {
            var position = offset + token.Index;
            if (token.Value == "(")
            {
                depth++;
            }
            else if (token.Value == ")" && depth-- == 0)
            {
                var last = source[start..position];
                if (!string.IsNullOrWhiteSpace(last))
                {
                    parts.Add(last.Trim());
                }

                return parts;
            }
            else if (token.Value == "," && depth == 0)
            {
                parts.Add(source[start..position].Trim());
                start = position + 1;
            }
        }

        throw new InvalidDataException($"{FlociSource.Id} registry has unbalanced Java arguments.");
    }

    private static string JavaString(string value) =>
        value.Length > 1 && value[0] == '"' && value[^1] == '"' ? JsonSerializer.Deserialize<string>(value)!
            : throw new InvalidDataException($"{FlociSource.Id} registry expects a string literal.");

    private static string JavaTarget(string value, string? swfConstants)
    {
        const string prefix = "SwfConstants.";
        if (!value.StartsWith(prefix, StringComparison.Ordinal))
        {
            return JavaString(value);
        }

        var name = Regex.Escape(value[prefix.Length..]);
        var declaration = Regex.Match(swfConstants ?? "", $"""public static final String {name}\s*=\s*("[^"]+");""");
        return declaration.Success ? JavaString(declaration.Groups[1].Value)
            : throw new InvalidDataException($"{FlociSource.Id} registry refers to an undeclared SWF target constant.");
    }

    private static List<string> JavaSet(string value) =>
        value.StartsWith("Set.of(", StringComparison.Ordinal) && value.EndsWith(')')
            ? JavaArguments(value, "Set.of(".Length)
            : throw new InvalidDataException($"{FlociSource.Id} registry expects a Set.of expression.");

    private static string[]? OrderedOrNull(IEnumerable<string> values)
    {
        var result = values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        return result.Length == 0 ? null : result;
    }

    internal static Snapshot<VendorEntry> Coverage(byte[] bytes, SourcePin pin, string url)
    {
        var hash = CatalogFiles.Sha256(bytes);
        if ($"sha256:{hash}" != pin.Integrity)
        {
            throw new InvalidDataException($"{LocalStackCurrentSource.Id} coverage bytes do not match locked SHA-256.");
        }

        try
        {
            var index = JsonNode.Parse(bytes) ?? throw new InvalidDataException($"{LocalStackCurrentSource.Id} coverage has no JSON document.");
            if (index["sourceRevision"]?.GetValue<string>() != pin.SourceRevision)
            {
                throw new InvalidDataException($"{LocalStackCurrentSource.Id} coverage sourceRevision does not match the lock.");
            }

            if (index["generatedAt"]?.GetValue<string>() != pin.GeneratedAt)
            {
                throw new InvalidDataException($"{LocalStackCurrentSource.Id} coverage generatedAt does not match the lock.");
            }

            var entries = index["services"]?.AsArray().Select(item => new VendorEntry(
                item?["service"]?.GetValue<string>() ?? throw new InvalidDataException($"{LocalStackCurrentSource.Id} coverage entry has no service key."),
                item?["licensing"]?["minimumPlans"]?.Deserialize<string[]>(), null, null, null))
                ?? throw new InvalidDataException($"{LocalStackCurrentSource.Id} coverage has no services array.");
            var sorted = entries.OrderBy(entry => entry.Key, StringComparer.Ordinal).ToArray();
            if (sorted.Length == 0 || sorted.Select(entry => entry.Key).Distinct(StringComparer.Ordinal).Count() != sorted.Length)
            {
                throw new InvalidDataException($"{LocalStackCurrentSource.Id} coverage contains no keys or duplicate keys.");
            }

            var vendor = new VendorSnapshot(LocalStackCurrentSource.Product!, LocalStackCurrentSource.SourceKind!, pin.Ref,
                pin.ImageReference, url, null, null, hash, pin.GeneratedAt, pin.CapturedAt!, LocalStackCurrentSource.MembershipSource);
            return new Snapshot<VendorEntry>(LocalStackCurrentSource.Id, pin.Ref, pin.Integrity, pin.CapturedAt!, vendor, sorted, null);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new InvalidDataException($"{LocalStackCurrentSource.Id} coverage response is not a valid coverage index.", exception);
        }
    }
}
