using System.Text;
using System.Text.Json;

namespace ServiceLedger;

internal static class Program
{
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
            if (previous is not null)
            {
                LedgerIdentity.Check(previous);
            }

            if (existing is not null)
            {
                LedgerIdentity.Check(existing, previous);
            }

            var ledger = new Generator(files).Generate(verifying ? previous : existing);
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
