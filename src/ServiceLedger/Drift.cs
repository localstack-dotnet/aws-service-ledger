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
        SourceLock? previous;
        try
        {
            previous = CatalogFiles.DeserializeStrict<SourceLock>(bytes);
        }
        catch (JsonException)
        {
            throw new InvalidDataException(invalid);
        }

        // Missing members deserialize to null, so presence is checked here rather than by the serializer.
        if (previous is not { Sources: not null }
            || string.IsNullOrWhiteSpace(previous.LedgerRelease)
            || !previous.Sources.All(entry => !string.IsNullOrWhiteSpace(entry.Key)
                && entry.Value is { } pin
                && !string.IsNullOrWhiteSpace(pin.Ref)
                && pin.SnapshotSha256 is { Length: 64 } snapshot
                && !snapshot.AsSpan().ContainsAnyExcept(HexDigits)))
        {
            throw new InvalidDataException(invalid);
        }

        return previous;
    }
}
