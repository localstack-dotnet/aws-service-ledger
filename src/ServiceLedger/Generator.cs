using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ServiceLedger;

internal sealed class Generator(CatalogFiles files)
{
    private const string GitHubArchive = "https://codeload.github.com/{0}/tar.gz/{1}";
    private const string GitHubRaw = "https://raw.githubusercontent.com/{0}/{1}/{2}";
    private const string FlociRepository = "floci-io/floci";
    private const string FlociJavaRoot = "src/main/java/io/floci/aws/";
    private const string LocalStackProduct = "LocalStack for AWS";
    private const string FlociProduct = "Floci";
    internal static readonly VendorDefinition AwsSdkNetSource = new("aws-sdk-net", Product: "AWS SDK for .NET", Repository: "aws/aws-sdk-net",
        FetchTemplate: GitHubArchive, EntryPath: @"^sdk/src/Services/([^/]+)/Generated/Amazon[^/]+Config\.cs$",
        AuxiliaryPath: @"^generator/ServiceModels/([^/]+)/smithy\.json$");
    internal static readonly VendorDefinition BotocoreSource = new("botocore", Product: "Botocore", Repository: "boto/botocore",
        FetchTemplate: GitHubArchive, EntryPath: @"^botocore/data/([^/]+)/([^/]+)/service-2\.json$");
    internal static readonly VendorDefinition FlociSource = new("floci", "registry-source", FlociProduct,
        FlociRepository, GitHubRaw, FlociJavaRoot + "core/common/ResolvedServiceCatalog.java",
        FlociJavaRoot + "services/swf/model/SwfConstants.java", MembershipSource: true, UsesRegistryJoin: true,
        MatchesIntegrity: static (identity, pin) => identity.GitCommit == pin.Integrity && identity.GitTag == pin.Ref);
    internal static readonly VendorDefinition FlociMatrixSource = new("floci-matrix", Product: FlociProduct,
        Repository: FlociRepository, FetchTemplate: GitHubRaw, EntryPath: "docs/services/index.md");
    internal static readonly VendorDefinition LocalStackCurrentSource = new("localstack-current", "coverage-index", LocalStackProduct,
        FetchTemplate: "https://docs.localstack.cloud/api-coverage/v1/index.json", MembershipSource: true,
        MatchesIntegrity: static (identity, pin) => $"sha256:{identity.ContentSha256}" == pin.Integrity);
    internal static readonly VendorDefinition LocalStackLegacySource = new("localstack-legacy", "health-snapshot", LocalStackProduct,
        RequiresVersionTag: true, MatchesIntegrity: static (_, pin) => pin.Integrity is null);

    internal const string VersionTagPattern =
        """^(?:[A-Za-z0-9._/-]+(?::[0-9]+/[A-Za-z0-9._/-]+)?:)?v?[0-9]+\.[0-9]+\.[0-9]+(?:[-._][A-Za-z0-9][A-Za-z0-9_.-]*)?(?![\s\S])""";

    private static readonly VendorDefinition[] Sources =
        [AwsSdkNetSource, BotocoreSource, FlociSource, FlociMatrixSource, LocalStackCurrentSource, LocalStackLegacySource];
    private static readonly VendorDefinition[] Vendors = Sources.Where(source => source.SourceKind is not null).ToArray();

    private readonly SortedSet<string> unused = new(StringComparer.Ordinal);

    internal static IEnumerable<string> VendorIds => Vendors.Select(vendor => vendor.Id);

    internal static IEnumerable<string> SourceLiterals =>
        Sources.SelectMany(source => new[] { source.Id, source.SourceKind }).OfType<string>();

    internal static IEnumerable<VendorDefinition> GitTagSources =>
        Sources.Where(source => source.Repository is not null && source != FlociMatrixSource);

    internal Ledger Generate(Ledger? previous)
    {
        var lockedBytes = files.Read(CatalogFiles.LockPath);
        var sourceLock = files.Parse<SourceLock>(lockedBytes, CatalogFiles.LockPath, CatalogFiles.LockSchema);
        var pins = sourceLock.Sources;
        foreach (var vendor in Vendors)
        {
            if (!vendor.RequiresVersionTag)
            {
                continue;
            }

            var pin = pins[vendor.Id];
            CheckVersionTag(vendor.Id, pin);
        }

        var aliases = files.Parse<Aliases>(CatalogFiles.AliasesPath, "aliases.schema.json");
        TrackAliases(aliases);

        files.CheckSnapshotPins(pins);
        var sdk = files.LoadSnapshot<Client>(AwsSdkNetSource.Id, pins[AwsSdkNetSource.Id]);
        var botocore = files.LoadSnapshot<Botocore>(BotocoreSource.Id, pins[BotocoreSource.Id]).Entries;
        files.LoadSnapshot<System.Text.Json.JsonElement>(FlociMatrixSource.Id, pins[FlociMatrixSource.Id]);
        var clients = new Dictionary<string, Client>(StringComparer.Ordinal);
        foreach (var client in sdk.Entries)
        {
            if (!clients.TryAdd(client.ServiceId, client))
            {
                throw new InvalidDataException($"{CatalogFiles.SnapshotPath(AwsSdkNetSource.Id)} contains duplicate serviceId '{client.ServiceId}'.");
            }
        }

        var rows = previous?.Services.ToDictionary(row => row.ServiceId, StringComparer.Ordinal)
            ?? new Dictionary<string, Service>(StringComparer.Ordinal);

        var vendors = new SortedDictionary<string, VendorSnapshot>(StringComparer.Ordinal);
        var listings = new Dictionary<string, SortedDictionary<string, List<ResolvedKey>>>(StringComparer.Ordinal);
        var admitted = new HashSet<string>(rows.Keys, StringComparer.Ordinal);
        foreach (var vendor in Vendors)
        {
            var pin = pins[vendor.Id];
            var snapshot = files.LoadSnapshot<VendorEntry>(vendor.Id, pin);
            var identity = snapshot.Vendor!;
            if (identity.CapturedAt != snapshot.CapturedAt || identity.MembershipSource != vendor.MembershipSource
                || identity.SourceKind != vendor.SourceKind || identity.Version != pin.Ref || !vendor.MatchesIntegrity!(identity, pin)
                || identity.ImageReference != pin.ImageReference || identity.GeneratedAt != pin.GeneratedAt)
            {
                throw new InvalidDataException($"{CatalogFiles.SnapshotPath(vendor.Id)} has inconsistent vendor provenance.");
            }

            vendors.Add(vendor.Id, identity);
            ResolveListings(vendor, snapshot.Entries, clients, botocore,
                aliases, listings, admitted, admitNewServices: sourceLock.LedgerRelease != "1.0.0");
        }

        var services = new List<Service>();
        var ordinal = rows.Count == 0 ? -1 : rows.Values.Max(row => row.Enum.Ordinal);
        foreach (var id in admitted.Order(StringComparer.OrdinalIgnoreCase).ThenBy(id => id, StringComparer.Ordinal))
        {
            rows.TryGetValue(id, out var row);
            clients.TryGetValue(id, out var client);
            listings.TryGetValue(id, out var matched);
            var decisions = new SortedSet<string>(StringComparer.Ordinal);
            var serviceListings = MakeListings(matched, decisions);
            var member = row?.Enum;
            if (aliases.EnumName.TryGetValue(id, out var name))
            {
                if (member is not null && member.Name != name.Value)
                {
                    throw new InvalidDataException($"enumName/{id} changes the frozen enum name '{member.Name}'.");
                }

                Use($"enumName/{id}", decisions);
            }

            member ??= new EnumMember(name?.Value ?? EnumName(id), checked(++ordinal));
            services.Add(client is null
                ? Remove(row!, sdk, serviceListings, decisions)
                : Activate(id, row, client, member, botocore, aliases, serviceListings, decisions, sourceLock.LedgerRelease));
        }

        if (unused.Count > 0)
        {
            throw new InvalidDataException($"Unused aliases: {string.Join(", ", unused)}.");
        }

        var ledger = new Ledger(CatalogFiles.SchemaVersion, CatalogFiles.Sha256(lockedBytes), vendors,
            services.OrderBy(row => row.Enum.Ordinal).ToArray());
        LedgerIdentity.Check(ledger);
        return ledger;
    }

    private void TrackAliases(Aliases aliases)
    {
        unused.UnionWith(aliases.CliName.Keys.Select(id => $"cliName/{id}"));
        unused.UnionWith(aliases.EnumName.Keys.Select(id => $"enumName/{id}"));
        unused.UnionWith(aliases.ExcludedServices.Keys.Select(id => $"excludedServices/{id}"));
        unused.UnionWith(aliases.VendorKeys.SelectMany(vendor =>
            vendor.Value.Keys.Select(key => $"vendorKeys/{vendor.Key}/{key}")));
        unused.UnionWith(aliases.IgnoredVendorKeys.SelectMany(vendor =>
            vendor.Value.Keys.Select(key => $"ignoredVendorKeys/{vendor.Key}/{key}")));
    }

    private void ResolveListings(
        VendorDefinition definition, VendorEntry[] entries, Dictionary<string, Client> clients,
        Botocore[] botocore, Aliases aliases,
        Dictionary<string, SortedDictionary<string, List<ResolvedKey>>> listings, HashSet<string> admitted,
        bool admitNewServices)
    {
        var vendor = definition.Id;
        foreach (var entry in entries.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var ignored = $"ignoredVendorKeys/{vendor}/{entry.Key}";
            if (unused.Remove(ignored))
            {
                continue;
            }

            var decision = aliases.VendorKeys.GetValueOrDefault(vendor)?.GetValueOrDefault(entry.Key);
            var aliasId = decision is null ? null : $"vendorKeys/{vendor}/{entry.Key}";
            var matches = decision?.ServiceIds ?? Join(definition.UsesRegistryJoin, entry, clients.Values, botocore);
            if (decision is null && matches.Length != 1)
            {
                var detail = matches.Length == 0 ? "no match" : $"ambiguous ({string.Join(", ", matches)})";
                throw new InvalidDataException($"Vendor key '{vendor}/{entry.Key}' has {detail}. "
                    + $"Decide vendorKeys/{vendor}/{entry.Key} or ignoredVendorKeys/{vendor}/{entry.Key}.");
            }

            if (aliasId is not null)
            {
                unused.Remove(aliasId);
            }

            foreach (var id in matches)
            {
                if (!admitted.Contains(id))
                {
                    if (!clients.ContainsKey(id))
                    {
                        throw new InvalidDataException($"'{vendor}/{entry.Key}' matches '{id}' without an SDK client "
                            + $"or ledger row. Decide ignoredVendorKeys/{vendor}/{entry.Key}.");
                    }

                    if (!definition.MembershipSource || aliases.ExcludedServices.ContainsKey(id))
                    {
                        if (definition.MembershipSource)
                        {
                            unused.Remove($"excludedServices/{id}");
                        }

                        continue;
                    }

                    if (!admitNewServices)
                    {
                        continue;
                    }
                }

                admitted.Add(id);
                if (!listings.TryGetValue(id, out var byVendor))
                {
                    byVendor = new SortedDictionary<string, List<ResolvedKey>>(StringComparer.Ordinal);
                    listings.Add(id, byVendor);
                }

                if (!byVendor.TryGetValue(vendor, out var keys))
                {
                    keys = [];
                    byVendor.Add(vendor, keys);
                }

                keys.Add(new ResolvedKey(entry, aliasId));
            }
        }
    }

    private static string[] Join(bool usesRegistryJoin, VendorEntry entry, IEnumerable<Client> clients, Botocore[] botocore)
    {
        if (usesRegistryJoin)
        {
            if (entry.CborSdkServiceIds is { Length: > 0 })
            {
                return Ordered(entry.CborSdkServiceIds);
            }

            if (entry.TargetPrefixes is { Length: > 0 })
            {
                var targets = Ordered(clients.Where(client =>
                    entry.TargetPrefixes.Contains(client.SmithyServiceShape, StringComparer.Ordinal))
                    .Select(client => client.ServiceId));
                if (targets.Length > 0)
                {
                    return targets;
                }
            }
        }

        return Ordered(botocore.Where(item =>
                item.Directory == entry.Key || (usesRegistryJoin && item.EndpointPrefix == entry.Key))
            .Select(item => item.ServiceId));
    }

    private void Use(string id, SortedSet<string> decisions)
    {
        unused.Remove(id);
        decisions.Add(id);
    }

    private Service Activate(
        string id, Service? row, Client client, EnumMember member, Botocore[] botocore, Aliases aliases,
        SortedDictionary<string, Listing> listings, SortedSet<string> decisions, string release)
    {
        var names = Ordered(botocore.Where(item => item.ServiceId == id).Select(item => item.Directory));
        var cli = names.Length == 1 ? names[0] : null;
        var botocoreName = cli;
        if (aliases.CliName.TryGetValue(id, out var decision))
        {
            cli = decision.Value;
            if (names.Contains(cli, StringComparer.Ordinal))
            {
                botocoreName = cli;
            }

            Use($"cliName/{id}", decisions);
        }

        if (cli is null)
        {
            var detail = names.Length == 0 ? "no match" : $"ambiguous ({string.Join(", ", names)})";
            throw new InvalidDataException($"{BotocoreSource.Product} join for '{id}' has {detail}. Decide cliName/{id}.");
        }

        return new Service(id, member, cli, botocoreName, client.SmithySlug, client.SdkPackage,
             new Lifecycle(LifecycleState.Active), listings, AliasIds(decisions), row?.AddedIn ?? release);
    }

    private static Service Remove(
        Service row, Snapshot<Client> sdk, SortedDictionary<string, Listing> listings, SortedSet<string> decisions)
    {
        var lifecycle = row.Lifecycle;
        if (lifecycle.State == LifecycleState.Active)
        {
            var lastVersion = sdk.Removed?.GetValueOrDefault(row.ServiceId)
                ?? throw new InvalidDataException($"Missing last AWS SDK package version for '{row.ServiceId}'.");
            lifecycle = new Lifecycle(LifecycleState.RemovedFromAwsSdk, new Removal(sdk.Ref, lastVersion));
        }

        return row with { Lifecycle = lifecycle, Listings = listings, Aliases = AliasIds(decisions) };
    }

    private static string[]? AliasIds(SortedSet<string> decisions) =>
        decisions.Count == 0 ? null : decisions.ToArray();

    private static SortedDictionary<string, Listing> MakeListings(
        SortedDictionary<string, List<ResolvedKey>>? matched, SortedSet<string> decisions)
    {
        var listings = new SortedDictionary<string, Listing>(StringComparer.Ordinal);
        if (matched is null)
        {
            return listings;
        }

        foreach (var (vendor, keys) in matched)
        {
            var aliases = Ordered(keys.Select(match => match.AliasId).OfType<string>());
            decisions.UnionWith(aliases);
            var plans = keys.SelectMany(match => match.Entry.MinimumPlans ?? [])
                .Distinct(StringComparer.Ordinal).ToArray();
            var config = Ordered(keys.Where(match => match.Entry.ConfigKey != match.Entry.Key)
                .Select(match => match.Entry.ConfigKey).OfType<string>());
            if (config.Length > 1)
            {
                throw new InvalidDataException($"Conflicting configuration keys for '{vendor}': {string.Join(", ", config)}.");
            }

            listings.Add(vendor, new Listing(Ordered(keys.Select(match => match.Entry.Key)),
                aliases.Length == 0 ? ListingVia.Rule : ListingVia.Alias, aliases.Length == 1 ? aliases[0] : null,
                plans.Length == 0 ? null : plans, config.SingleOrDefault()));
        }

        return listings;
    }

    private static string[] Ordered(IEnumerable<string> values) =>
        values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    internal static void CheckVersionTag(string source, SourcePin pin)
    {
        if (!Regex.IsMatch(pin.Ref, VersionTagPattern, RegexOptions.CultureInvariant))
        {
            throw new InvalidDataException($"{CatalogFiles.LockPath} has an invalid version tag for '{source}'.");
        }

        if (pin.ImageReference is { } image && Tag(image) != Tag(pin.Ref))
        {
            throw new InvalidDataException($"{CatalogFiles.LockPath} image tag does not match the ref for '{source}'.");
        }

        static string Tag(string reference) => reference[(reference.LastIndexOf(':') + 1)..];
    }

    private static string EnumName(string id)
    {
        var name = new StringBuilder();
        foreach (var token in id.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries))
        {
            name.Append(char.ToUpper(token[0], CultureInfo.InvariantCulture));
            name.Append(token.All(c => !char.IsLower(c)) ? token[1..].ToLowerInvariant() : token[1..]);
        }

        return name.ToString();
    }

    internal sealed record VendorDefinition(
        string Id, string? SourceKind = null, string? Product = null, string? Repository = null,
        string? FetchTemplate = null, string? EntryPath = null, string? AuxiliaryPath = null,
        bool MembershipSource = false, bool UsesRegistryJoin = false, bool RequiresVersionTag = false,
        Func<VendorSnapshot, SourcePin, bool>? MatchesIntegrity = null)
    {
        private string TagApiRoot => $"https://api.github.com/repos/{Repository}/git/";

        internal string TagUrl(string tag) => $"{TagApiRoot}ref/tags/{Uri.EscapeDataString(tag)}";

        internal string TagObjectUrl(string commit) => $"{TagApiRoot}tags/{commit}";

        internal string FetchUrl(string? commit = null, string? path = null) =>
            string.Format(CultureInfo.InvariantCulture, FetchTemplate!, Repository, commit, path ?? EntryPath);
    }

    private sealed record ResolvedKey(VendorEntry Entry, string? AliasId);
}
