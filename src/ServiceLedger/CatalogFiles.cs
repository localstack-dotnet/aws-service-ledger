using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Json.Schema;

namespace ServiceLedger;

internal sealed class CatalogFiles(string root)
{
    private const string SchemaMajor = "1";
    private const string SnapshotsDirectory = "snapshots";
    private const string GeneratedCatalog = $"{GeneratedDirectory}/service-catalog";
    internal const string SchemaVersion = $"{SchemaMajor}.0";
    internal const string LedgerSchema = $"ledger.v{SchemaMajor}.schema.json";
    internal const string LedgerPath = "ledger.json";
    internal const string LockPath = "sources/sources.lock.json";
    internal const string LockSchema = "sources-lock.schema.json";
    internal const string SnapshotSchema = "snapshot.schema.json";
    internal const string AliasesPath = "aliases.json";
    internal const string GeneratedDirectory = "generated";
    internal const string CatalogMarkdownPath = $"{GeneratedCatalog}.md";
    internal const string CatalogJsonPath = $"{GeneratedCatalog}.json";

    internal static JsonNamingPolicy WireNaming { get; } = JsonNamingPolicy.CamelCase;

    private static readonly JsonSerializerOptions Serialization = new()
    {
        PropertyNamingPolicy = WireNaming,
        WriteIndented = true,
        NewLine = "\n",
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter<LifecycleState>(WireNaming, allowIntegerValues: false),
            new JsonStringEnumConverter<ListingVia>(WireNaming, allowIntegerValues: false),
        },
    };

    // For inputs authenticated by hash whose shape may predate the current schema: rejects duplicate
    // members and wrong value types without validating against a schema. Callers check presence.
    private static readonly JsonSerializerOptions StrictSerialization = new(Serialization)
    {
        AllowDuplicateProperties = false,
    };

    private readonly Dictionary<string, JsonSchema> schemas = new(StringComparer.Ordinal);

    internal static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Serialization) + "\n";

    internal static string SnapshotPath(string source) => $"{SnapshotsDirectory}/{source}.json";

    internal byte[] Read(string file) => File.ReadAllBytes(Path.Combine(root, file));

    internal void Write(string file, string contents) => File.WriteAllText(Path.Combine(root, file), contents);

    internal bool Exists(string file) => File.Exists(Path.Combine(root, file));

    internal T Parse<T>(byte[] bytes, string file, string schemaName)
    {
        var node = JsonNode.Parse(bytes);
        var options = new EvaluationOptions { OutputFormat = OutputFormat.List, RequireFormatValidation = true };
        options.SchemaRegistry.Register(Schema(LedgerSchema));
        var result = Schema(schemaName).Evaluate(node, options);
        if (!result.IsValid)
        {
            var violations = result.Details
                .Where(item => !item.IsValid && item.Errors is not null)
                .Where(item => !item.EvaluationPath.ToString().Contains("/if/", StringComparison.Ordinal))
                .SelectMany(item => item.Errors!.Keys.Select(keyword =>
                    $"{item.InstanceLocation}:{(keyword.Length == 0 ? "false" : keyword)}"))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal);
            throw new InvalidDataException($"{file} violates {schemaName}: {string.Join(", ", violations)}.");
        }

        return node.Deserialize<T>(Serialization)
            ?? throw new InvalidDataException($"{file} must contain a JSON object.");
    }

    internal T Parse<T>(string file, string schemaName) => Parse<T>(Read(file), file, schemaName);

    internal static T? DeserializeStrict<T>(byte[] bytes) => JsonSerializer.Deserialize<T>(bytes, StrictSerialization);

    private JsonSchema Schema(string name)
    {
        if (!schemas.TryGetValue(name, out var schema))
        {
            schema = JsonSchema.FromFile(Path.Combine(root, "schema", name));
            schemas.Add(name, schema);
        }

        return schema;
    }

    internal void CheckSnapshotPins(Dictionary<string, SourcePin> pins)
    {
        var unlocked = Directory.EnumerateFiles(Path.Combine(root, SnapshotsDirectory), "*.json")
            .Where(file => !pins.ContainsKey(Path.GetFileNameWithoutExtension(file)))
            .Select(file => $"Snapshot missing from {LockPath}: {SnapshotsDirectory}/{Path.GetFileName(file)}.")
            .Order(StringComparer.Ordinal).ToArray();
        if (unlocked.Length > 0)
        {
            throw new InvalidDataException(string.Join("\n", unlocked));
        }
    }

    internal Snapshot<T> LoadSnapshot<T>(string source, SourcePin pin)
    {
        var file = SnapshotPath(source);
        var bytes = Read(file);
        if (Sha256(bytes) != pin.SnapshotSha256)
        {
            throw new InvalidDataException($"{file} SHA-256 does not match {LockPath}.");
        }

        var snapshot = Parse<Snapshot<T>>(bytes, file, SnapshotSchema);
        if (snapshot.Source != source || snapshot.Ref != pin.Ref || snapshot.Integrity != pin.Integrity)
        {
            throw new InvalidDataException($"{file} identity does not match {LockPath}.");
        }

        if (pin.CapturedAt is not null && pin.CapturedAt != snapshot.CapturedAt)
        {
            throw new InvalidDataException($"{file} capturedAt does not match {LockPath}.");
        }

        return snapshot;
    }
}
