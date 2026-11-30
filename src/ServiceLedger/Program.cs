using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ServiceLedger;

internal static class Program
{
    private const string BootstrapPath = "sources/bootstrap-ledger.json";
    // Client 6cd31d4: UTF-8, ordinal order, original CLI names.
    private const string BootstrapFingerprint = "ab58950ffcdb80de82ae6cc83a2831876bdce87932ef9c9518de3e1cb99d807a";

    internal static int Main(string[] args) =>
        Run(Directory.GetCurrentDirectory(), args, Console.Out, Console.Error);

    internal static int Run(
        string root, string[] args, TextWriter output, TextWriter error, Func<Uri, HttpResponseMessage>? get = null)
    {
        if (args is not (["refresh"] or [("generate" or "verify")] or [("generate" or "verify"), _]))
        {
            error.WriteLine("Usage: ServiceLedger refresh | generate [output-directory] | verify [previous-ledger]");
            return 2;
        }

        try
        {
            var files = new CatalogFiles(root);
            if (args[0] == "refresh")
            {
                if (get is null)
                {
                    using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
                    Refresh.Run(files, client);
                }
                else
                {
                    Refresh.Run(files, get);
                }
                output.WriteLine("Refreshed the pinned source snapshots.");
                return 0;
            }

            var existing = files.Exists(CatalogFiles.LedgerPath)
                ? files.Parse<Ledger>(CatalogFiles.LedgerPath, CatalogFiles.LedgerSchema)
                : null;
            var verifying = args[0] == "verify";
            var argument = args.Length == 2 ? Path.GetFullPath(args[1], root) : null;
            var previous = verifying && argument is not null
                ? files.Parse<Ledger>(argument, CatalogFiles.LedgerSchema)
                : null;
            var sourceLock = files.Parse<SourceLock>(CatalogFiles.LockPath, "sources-lock.schema.json");
            var bootstrap = sourceLock.LedgerRelease == "1.0.0";
            if (previous is not null)
            {
                LedgerIdentity.Check(previous);
                if (!bootstrap && argument == Path.GetFullPath(BootstrapPath, root))
                {
                    CheckBootstrapFingerprint(previous);
                }
            }

            Ledger? seed = verifying ? previous : existing;
            if (bootstrap)
            {
                if (verifying && previous is null)
                {
                    throw new InvalidDataException("The 1.0.0 bootstrap requires an explicit ledger baseline for verify.");
                }

                var imported = files.Parse<Ledger>(BootstrapPath, CatalogFiles.LedgerSchema);
                LedgerIdentity.Check(imported);
                CheckBootstrapFingerprint(imported);
                if (previous is not null)
                {
                    CheckBootstrap(previous, imported);
                }

                if (existing is not null)
                {
                    CheckBootstrap(existing, imported);
                }

                seed = imported;
            }
            else if (existing is not null)
            {
                LedgerIdentity.Check(existing, previous);
            }

            var ledger = new Generator(files).Generate(seed);
            var artifacts = Artifacts.Render(ledger);
            files.Parse<Ledger>(Encoding.UTF8.GetBytes(artifacts[CatalogFiles.LedgerPath]),
                CatalogFiles.LedgerPath, CatalogFiles.LedgerSchema);
            if (!verifying)
            {
                WriteArtifacts(argument ?? root, artifacts);
                output.WriteLine($"Generated {ledger.Services.Length} service rows.");
            }
            else
            {
                Verify(files, artifacts);
                output.WriteLine($"Verified schemas, lock hashes and all {artifacts.Count} generated files.");
            }

            return 0;
        }
        catch (Exception exception) when (exception is IOException or JsonException or InvalidDataException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static void CheckBootstrapFingerprint(Ledger imported)
    {
        var lines = new StringBuilder();
        foreach (var row in imported.Services.OrderBy(row => row.Enum.Ordinal))
        {
            if (row.ServiceId.AsSpan().ContainsAny('\t', '\r', '\n') || row.CliName.AsSpan().ContainsAny('\t', '\r', '\n'))
            {
                throw new InvalidDataException("Bootstrap identity fields cannot contain tabs or line endings.");
            }

            lines.Append(CultureInfo.InvariantCulture, $"{row.ServiceId}\t{row.Enum.Name}\t{row.Enum.Ordinal}\t{row.CliName}\n");
        }

        if (CatalogFiles.Sha256(Encoding.UTF8.GetBytes(lines.ToString())) != BootstrapFingerprint)
        {
            throw new InvalidDataException("Bootstrap identity fingerprint does not match the approved Client import.");
        }
    }

    private static void CheckBootstrap(Ledger ledger, Ledger imported)
    {
        LedgerIdentity.Check(ledger, imported);
        var identities = imported.Services.Select(row => row.ServiceId).ToHashSet(StringComparer.Ordinal);
        var extra = ledger.Services.Where(row => !identities.Contains(row.ServiceId)).OrderBy(row => row.Enum.Ordinal)
            .Select(row => $"Unexpected bootstrap service '{row.ServiceId}'.").ToArray();
        if (extra.Length > 0)
        {
            throw new InvalidDataException(string.Join('\n', extra));
        }
    }

    private static void Verify(CatalogFiles files, Dictionary<string, string> artifacts)
    {
        var temporary = Directory.CreateTempSubdirectory("service-ledger-verify-");
        try
        {
            WriteArtifacts(temporary.FullName, artifacts);
            var differences = artifacts.Keys
                .Where(path => !files.Exists(path)
                    || !files.Read(path).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(temporary.FullName, path))))
                .Select(path => $"Generated output differs: {path}.");
            var report = string.Join("\n", differences);
            if (report.Length > 0)
            {
                throw new InvalidDataException(report);
            }
        }
        finally
        {
            temporary.Delete(recursive: true);
        }
    }

    private static void WriteArtifacts(string directory, Dictionary<string, string> artifacts)
    {
        Directory.CreateDirectory(Path.Combine(directory, CatalogFiles.GeneratedDirectory));
        foreach (var (path, contents) in artifacts)
        {
            File.WriteAllText(Path.Combine(directory, path), contents);
        }
    }
}
