using System.Buffers;
using System.Text.Json;

namespace ServiceLedger;

internal static class Drift
{
    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdef");

    internal static void Report(CatalogFiles files, string previousDirectory, Ledger previous,
        SourceLock currentLock, Ledger current, TextWriter output)
    {
        var path = Path.Combine(previousDirectory, CatalogFiles.LockPath);
        var bytes = files.Read(path);
        if (CatalogFiles.Sha256(bytes) != previous.SourcesLockSha256)
        {
            throw new InvalidDataException("Previous source lock does not match the previous ledger.");
        }

        // The hash check authenticates the previous lock; read its shape without the current closed source set.
        var baseline = ReadPreviousLock(bytes);
        output.WriteLine($"Ledger: {baseline.LedgerRelease} -> {currentLock.LedgerRelease}");
        foreach (var name in currentLock.Sources.Keys.Union(baseline.Sources.Keys, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal))
        {
            var hasOld = baseline.Sources.TryGetValue(name, out var oldPin);
            var hasNew = currentLock.Sources.TryGetValue(name, out var pin);
            if (!hasNew)
            {
                output.WriteLine($"Source: {name}: {oldPin!.Ref} -> (removed)");
            }
            else if (!hasOld || oldPin != pin)
            {
                output.WriteLine($"Source: {name}: {oldPin?.Ref ?? "(new)"} -> {pin!.Ref}; snapshot {pin.SnapshotSha256}");
            }
        }

        // The caller has already verified append-only identity and the regenerated artifacts.
        var before = previous.Services.ToDictionary(row => row.ServiceId, StringComparer.Ordinal);
        foreach (var row in current.Services)
        {
            if (!before.TryGetValue(row.ServiceId, out var old))
            {
                output.WriteLine($"Added: {row.ServiceId}");
                continue;
            }

            if (old.Lifecycle.State != row.Lifecycle.State)
            {
                output.WriteLine($"Lifecycle: {row.ServiceId}: {old.Lifecycle.State} -> {row.Lifecycle.State}");
            }
            if (old.CliName != row.CliName)
            {
                output.WriteLine($"CLI: {row.ServiceId}: {old.CliName} -> {row.CliName}");
            }
            if (CatalogFiles.Serialize(old.Listings) != CatalogFiles.Serialize(row.Listings))
            {
                output.WriteLine($"Listings: {row.ServiceId}");
            }
        }
    }

    private static SourceLock ReadPreviousLock(byte[] bytes)
    {
        const string invalid = "Expected a previous source lock with a ledgerRelease string and source pins containing ref and snapshotSha256.";
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch (JsonException)
        {
            throw new InvalidDataException(invalid);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !TryReadRequiredString(root, "ledgerRelease", out var release)
                || !root.TryGetProperty("sources", out var sourcesElement)
                || sourcesElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException(invalid);
            }

            var sources = new Dictionary<string, SourcePin>(StringComparer.Ordinal);
            foreach (var entry in sourcesElement.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(entry.Name)
                    || entry.Value.ValueKind != JsonValueKind.Object
                    || !TryReadRequiredString(entry.Value, "ref", out var reference)
                    || !TryReadRequiredString(entry.Value, "snapshotSha256", out var snapshotSha256)
                    || snapshotSha256.Length != 64
                    || snapshotSha256.AsSpan().ContainsAnyExcept(HexDigits))
                {
                    throw new InvalidDataException(invalid);
                }

                sources.Add(entry.Name, new SourcePin(
                    reference,
                    ReadOptionalString(entry.Value, "integrity", invalid),
                    ReadOptionalString(entry.Value, "imageReference", invalid),
                    ReadOptionalString(entry.Value, "generatedAt", invalid),
                    ReadOptionalString(entry.Value, "sourceRevision", invalid),
                    ReadOptionalString(entry.Value, "capturedAt", invalid),
                    snapshotSha256));
            }

            return new SourceLock(release, sources);
        }
    }

    private static bool TryReadRequiredString(JsonElement element, string name, out string value)
    {
        if (element.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.String
            && property.GetString() is { } text
            && !string.IsNullOrWhiteSpace(text))
        {
            value = text;
            return true;
        }

        value = "";
        return false;
    }

    private static string? ReadOptionalString(JsonElement element, string name, string invalid)
    {
        if (!element.TryGetProperty(name, out var property))
        {
            return null;
        }

        return property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : throw new InvalidDataException(invalid);
    }
}
