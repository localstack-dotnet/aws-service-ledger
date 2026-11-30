using System.Text;
using System.Text.Json;

namespace ServiceLedger;

internal static class Program
{
    internal static int Main(string[] args) =>
        Run(Directory.GetCurrentDirectory(), args, Console.Out, Console.Error);

    internal static int Run(string root, string[] args, TextWriter output, TextWriter error)
    {
        if (args is not ([("generate" or "verify")] or [("generate" or "verify"), _]))
        {
            error.WriteLine("Usage: ServiceLedger generate [output-directory] | verify [previous-ledger]");
            return 2;
        }

        try
        {
            var files = new CatalogFiles(root);
            var existing = files.Exists(CatalogFiles.LedgerPath)
                ? files.Parse<Ledger>(CatalogFiles.LedgerPath, CatalogFiles.LedgerSchema)
                : null;
            if (existing is not null)
            {
                LedgerIdentity.Check(existing);
            }

            var ledger = new Generator(files).Generate(existing);
            var artifacts = Artifacts.Render(ledger);
            files.Parse<Ledger>(Encoding.UTF8.GetBytes(artifacts[CatalogFiles.LedgerPath]),
                CatalogFiles.LedgerPath, CatalogFiles.LedgerSchema);
            var argument = args.Length == 2 ? Path.GetFullPath(args[1], root) : null;
            if (args[0] == "generate")
            {
                WriteArtifacts(argument ?? root, artifacts);
                output.WriteLine($"Generated {ledger.Services.Length} service rows.");
            }
            else
            {
                Verify(files, artifacts, ledger, argument);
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

    private static void Verify(
        CatalogFiles files, Dictionary<string, string> artifacts, Ledger ledger, string? previousPath)
    {
        if (previousPath is not null)
        {
            var previous = files.Parse<Ledger>(previousPath, CatalogFiles.LedgerSchema);
            LedgerIdentity.Check(ledger, previous);
        }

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
        Directory.CreateDirectory(Path.Combine(directory, "generated"));
        foreach (var (path, contents) in artifacts)
        {
            File.WriteAllText(Path.Combine(directory, path), contents);
        }
    }
}
