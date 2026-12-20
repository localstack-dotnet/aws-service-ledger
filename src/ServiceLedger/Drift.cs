namespace ServiceLedger;

internal static class Drift
{
    internal static void Report(CatalogFiles files, string previousDirectory, Ledger previous,
        SourceLock currentLock, Ledger current, TextWriter output)
    {
        var path = Path.Combine(previousDirectory, CatalogFiles.LockPath);
        var bytes = files.Read(path);
        if (CatalogFiles.Sha256(bytes) != previous.SourcesLockSha256)
        {
            throw new InvalidDataException("Previous source lock does not match the previous ledger.");
        }

        var baseline = files.Parse<SourceLock>(bytes, path, CatalogFiles.LockSchema);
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
}
