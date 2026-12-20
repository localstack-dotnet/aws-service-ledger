using System.Text.Json;

namespace ServiceLedger;

internal static class HealthCheck
{
    internal static void Compare(CatalogFiles files, string source, byte[] response)
    {
        var pins = files.Parse<SourceLock>(CatalogFiles.LockPath, CatalogFiles.LockSchema);
        var snapshot = files.LoadSnapshot<VendorEntry>(source, pins.Sources[source]);
        var actual = ReadKeys(response);
        var exact = source == Generator.FlociSource.Id;
        var expected = snapshot.Entries.Where(entry => !exact || entry.IncludeInStatus == true)
            .Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);
        if (!exact)
        {
            // Listed in current LocalStack health but absent from the coverage index.
            expected.Add("pinpoint");
        }

        int unexpected = actual.Count(key => !expected.Contains(key));
        int missing = exact ? expected.Count(key => !actual.Contains(key)) : 0;
        if (unexpected != 0 || missing != 0)
        {
            throw new InvalidDataException(FormattableString.Invariant(
                $"{source} health drift: {unexpected} unexpected, {missing} missing."));
        }
    }

    private static HashSet<string> ReadKeys(byte[] response)
    {
        const string invalid = "Expected a nonempty health services object with unique keys and string states.";
        using var document = JsonDocument.Parse(response, new JsonDocumentOptions { AllowDuplicateProperties = false });
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("services", out var services)
            || services.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(invalid);
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in services.EnumerateObject())
        {
            if (string.IsNullOrWhiteSpace(property.Name) || property.Value.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException(invalid);
            }
            keys.Add(property.Name);
        }
        return keys.Count > 0 ? keys : throw new InvalidDataException(invalid);
    }
}
