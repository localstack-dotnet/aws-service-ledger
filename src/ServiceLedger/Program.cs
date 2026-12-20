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
        var staging = args is ["stage-release", _, _, _];
        var health = args is ["health-check", var source, _]
            && (source == Generator.FlociSource.Id || source == Generator.LocalStackCurrentSource.Id);
        var drift = args is ["drift", _];
        var selecting = args is ["select-baseline", ..];
        if (!staging && !health && !drift && !selecting
            && args is not (["refresh"] or [("generate" or "verify")] or [("generate" or "verify"), _]))
        {
            error.WriteLine("Usage: ServiceLedger refresh | generate [output-directory] | verify [previous-ledger] "
                + "| stage-release <tag> <previous-ledger> <new-directory> "
                + $"| health-check <{Generator.FlociSource.Id}|{Generator.LocalStackCurrentSource.Id}> <response-file> "
                + "| drift <previous-directory> "
                + "| select-baseline [tag...]");
            return 2;
        }

        try
        {
            var files = new CatalogFiles(root);
            if (selecting)
            {
                var lockData = files.Parse<SourceLock>(CatalogFiles.LockPath, CatalogFiles.LockSchema);
                output.WriteLine(SelectBaseline(lockData.LedgerRelease, args.AsSpan(1)) ?? "none");
                return 0;
            }
            if (health)
            {
                HealthCheck.Compare(files, args[1], files.Read(args[2]));
                output.WriteLine($"Checked {args[1]} health keys against the locked snapshot.");
                return 0;
            }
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
            var verifying = staging || drift || args[0] == "verify";
            var argument = args switch
            {
                ["drift", var directory] => Path.GetFullPath(Path.Combine(directory, CatalogFiles.LedgerPath), root),
                ["stage-release", _, var baseline, _] => Path.GetFullPath(baseline, root),
                [_, var path] => Path.GetFullPath(path, root),
                _ => null,
            };
            if (verifying && argument is not null)
            {
                if (argument == Path.GetFullPath(CatalogFiles.LedgerPath, root))
                {
                    throw new InvalidDataException("Baseline ledger cannot be the working-tree ledger.");
                }
                if (Directory.Exists(argument))
                {
                    throw new InvalidDataException("Baseline ledger path must be a file, not a directory.");
                }
            }
            var previous = verifying && argument is not null
                ? files.Parse<Ledger>(argument, CatalogFiles.LedgerSchema)
                : null;
            var lockBytes = files.Read(CatalogFiles.LockPath);
            var sourceLock = files.Parse<SourceLock>(lockBytes, CatalogFiles.LockPath, CatalogFiles.LockSchema);
            if (staging && (!Version.TryParse(sourceLock.LedgerRelease, out var version)
                || version.ToString() != sourceLock.LedgerRelease || args[1] != $"v{version}"))
            {
                throw new InvalidDataException("Release tag must match the stable ledgerRelease in the source lock.");
            }
            var bootstrap = sourceLock.LedgerRelease == "1.0.0";
            if (previous is not null)
            {
                if (!bootstrap && previous.SourcesLockSha256 == CatalogFiles.Sha256(lockBytes))
                {
                    throw new InvalidDataException("Baseline ledger cannot match the current source lock.");
                }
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
                if (drift)
                {
                    Drift.Report(files, args[1], previous!, sourceLock, ledger, output);
                }
                if (staging)
                {
                    StageRelease(artifacts, Path.GetFullPath(args[3], root));
                }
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

    internal static string? SelectBaseline(string ledgerRelease, ReadOnlySpan<string> tags)
    {
        if (!TryParseStableVersion(ledgerRelease, out var current))
        {
            throw new InvalidDataException("Source lock ledgerRelease must be a stable major.minor.patch version.");
        }

        string? selected = null;
        (int Major, int Minor, int Patch) best = default;
        foreach (var tag in tags)
        {
            if (tag.Length > 1 && tag[0] == 'v'
                && TryParseStableVersion(tag.AsSpan(1), out var candidate)
                && candidate.CompareTo(current) < 0
                && (selected is null || candidate.CompareTo(best) > 0))
            {
                selected = tag;
                best = candidate;
            }
        }

        return selected;
    }

    private static bool TryParseStableVersion(ReadOnlySpan<char> value, out (int Major, int Minor, int Patch) version)
    {
        version = default;
        var firstDot = value.IndexOf('.');
        if (firstDot <= 0)
        {
            return false;
        }

        var rest = value[(firstDot + 1)..];
        var secondDot = rest.IndexOf('.');
        if (secondDot <= 0)
        {
            return false;
        }

        var majorPart = value[..firstDot];
        var minorPart = rest[..secondDot];
        var patchPart = rest[(secondDot + 1)..];
        if (TryParseVersionPart(majorPart, out var major)
            && TryParseVersionPart(minorPart, out var minor)
            && TryParseVersionPart(patchPart, out var patch))
        {
            version = (major, minor, patch);
            return true;
        }

        return false;
    }

    private static bool TryParseVersionPart(ReadOnlySpan<char> part, out int value)
    {
        if (part.IsEmpty || (part.Length > 1 && part[0] == '0'))
        {
            value = 0;
            return false;
        }

        return int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out value);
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

    private static void StageRelease(Dictionary<string, string> artifacts, string directory)
    {
        if (Path.Exists(directory))
        {
            throw new InvalidDataException("Release destination already exists.");
        }

        // Stage the verified bytes, not a second read from the working tree.
        var pending = Path.TrimEndingDirectorySeparator(directory) + $".{Guid.NewGuid():N}";
        Directory.CreateDirectory(pending);
        try
        {
            var sums = new StringBuilder();
            foreach (var (path, contents) in artifacts.OrderBy(pair => Path.GetFileName(pair.Key), StringComparer.Ordinal))
            {
                var name = Path.GetFileName(path);
                var bytes = Encoding.UTF8.GetBytes(contents);
                File.WriteAllBytes(Path.Combine(pending, name), bytes);
                sums.Append(CatalogFiles.Sha256(bytes)).Append("  ").Append(name).Append('\n');
            }
            File.WriteAllText(Path.Combine(pending, "SHA256SUMS"), sums.ToString());
            Directory.Move(pending, directory);
        }
        finally
        {
            if (Directory.Exists(pending))
            {
                Directory.Delete(pending, recursive: true);
            }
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
