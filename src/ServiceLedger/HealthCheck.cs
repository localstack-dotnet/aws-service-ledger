using System.Text.Json;

namespace ServiceLedger;

internal static class HealthCheck
{
    internal static void Compare(CatalogFiles files, string source, byte[] response)
    {
        var lockBytes = files.Read(CatalogFiles.LockPath);
        var ledger = files.Parse<Ledger>(CatalogFiles.LedgerPath, CatalogFiles.LedgerSchema);
        if (CatalogFiles.Sha256(lockBytes) != ledger.SourcesLockSha256)
        {
            throw new InvalidDataException("Source lock does not match the ledger.");
        }

        var pins = files.Parse<SourceLock>(lockBytes, CatalogFiles.LockPath, CatalogFiles.LockSchema);
        var snapshot = files.LoadSnapshot<VendorEntry>(source, pins.Sources[source]);
        var actual = ReadKeys(response);
        var exact = source == Generator.FlociSource.Id;
        var coverage = snapshot.Entries.Where(entry => !exact || entry.IncludeInStatus == true)
            .Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);
        var expected = new HashSet<string>(coverage, StringComparer.Ordinal);
        if (!exact)
        {
            // Listed in current LocalStack health but absent from the coverage index.
            expected.Add("pinpoint");
        }

        var unexpected = actual.Except(expected).Order(StringComparer.Ordinal).ToArray();
        var missing = exact ? expected.Except(actual).Order(StringComparer.Ordinal).ToArray() : [];
        if (unexpected.Length > 0 || missing.Length > 0)
        {
            throw new InvalidDataException($"{source} health drift: unexpected {Names(unexpected)}; missing {Names(missing)}.");
        }
        if (!exact && !actual.Overlaps(coverage))
        {
            throw new InvalidDataException($"{source} health capture must contain at least one coverage key.");
        }
    }

    private static string Names(string[] keys) => keys.Length == 0 ? "none" : string.Join(", ", keys);

    private static HashSet<string> ReadKeys(byte[] response)
    {
        const string invalid = "Expected a nonempty health services object with unique keys and string states.";
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(response, new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch (JsonException)
        {
            throw new InvalidDataException(invalid);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("services", out var services)
                || services.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException(invalid);
            }

            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in services.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(property.Name)
                    || property.Value.ValueKind != JsonValueKind.String
                    || !keys.Add(property.Name))
                {
                    throw new InvalidDataException(invalid);
                }
            }
            return keys.Count > 0 ? keys : throw new InvalidDataException(invalid);
        }
    }
}
