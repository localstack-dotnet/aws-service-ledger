namespace ServiceLedger;

internal sealed record SourceLock(string LedgerRelease, Dictionary<string, SourcePin> Sources);

internal sealed record SourcePin(
    string Ref, string? Integrity, string? ImageReference, string? GeneratedAt, string? SourceRevision,
    string? CapturedAt, string SnapshotSha256);

internal sealed record Snapshot<T>(
    string Source, string Ref, string? Integrity, string CapturedAt, VendorSnapshot? Vendor,
    T[] Entries, Dictionary<string, string>? Removed);

internal sealed record Client(string ServiceId, string SdkPackage, string? SmithySlug, string? SmithyServiceShape);

internal sealed record Botocore(string Directory, string ServiceId, string EndpointPrefix);

internal sealed record VendorEntry(
    string Key, string[]? MinimumPlans, string? ConfigKey, string[]? CborSdkServiceIds, string[]? TargetPrefixes,
    bool? IncludeInStatus = null);

internal sealed record Aliases(
    Dictionary<string, NameDecision> CliName,
    Dictionary<string, NameDecision> EnumName,
    Dictionary<string, Dictionary<string, VendorDecision>> VendorKeys,
    Dictionary<string, Dictionary<string, Decision>> IgnoredVendorKeys,
    Dictionary<string, Decision> ExcludedServices);

internal sealed record Decision(string Reason, string Pr);

internal sealed record NameDecision(string Value, string Reason, string Pr);

internal sealed record VendorDecision(string[] ServiceIds, string Reason, string Pr);

internal sealed record Ledger(
    string SchemaVersion, string SourcesLockSha256, SortedDictionary<string, VendorSnapshot> Vendors, Service[] Services);

internal sealed record VendorSnapshot(
    string Product, string SourceKind, string Version, string? ImageReference,
    string? SourceUrl, string? GitTag, string? GitCommit, string? ContentSha256, string? GeneratedAt,
    string CapturedAt, bool MembershipSource);

internal sealed record Service(
    string ServiceId, EnumMember Enum, string CliName, string? BotocoreName, string? SmithySlug,
    string? SdkPackage, Lifecycle Lifecycle, SortedDictionary<string, Listing> Listings, string[]? Aliases, string AddedIn);

internal sealed record EnumMember(string Name, int Ordinal);

internal enum LifecycleState
{
    Active,
    RemovedFromAwsSdk,
}

internal sealed record Lifecycle(LifecycleState State, Removal? RemovedAt = null, string? Note = null);

internal sealed record Removal(string AwsSdkNetTag, string LastPackageVersion);

internal enum ListingVia
{
    Rule,
    Alias,
}

internal sealed record Listing(string[] Keys, ListingVia Via, string? AliasId, string[]? MinimumPlans, string? ConfigKey);
