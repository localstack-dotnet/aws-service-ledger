using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Json.Schema;

namespace ServiceLedger;

internal sealed class CatalogFiles(string root)
{
    internal const string LedgerSchema = "ledger.v1.schema.json";
    internal const string LedgerPath = "ledger.json";

    private static readonly JsonSerializerOptions Serialization = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly Dictionary<string, JsonSchema> schemas = new(StringComparer.Ordinal);

    internal static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Serialization) + "\n";

    internal byte[] Read(string file) => File.ReadAllBytes(Path.Combine(root, file));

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
        var unlocked = Directory.EnumerateFiles(Path.Combine(root, "snapshots"), "*.json")
            .Where(file => !pins.ContainsKey(Path.GetFileNameWithoutExtension(file)))
            .Select(file => $"Snapshot missing from sources/sources.lock.json: snapshots/{Path.GetFileName(file)}.")
            .Order(StringComparer.Ordinal).ToArray();
        if (unlocked.Length > 0)
        {
            throw new InvalidDataException(string.Join("\n", unlocked));
        }
    }

    internal Snapshot<T> LoadSnapshot<T>(string source, SourcePin pin)
    {
        var file = $"snapshots/{source}.json";
        var bytes = Read(file);
        if (Sha256(bytes) != pin.SnapshotSha256)
        {
            throw new InvalidDataException($"{file} SHA-256 does not match sources/sources.lock.json.");
        }

        var snapshot = Parse<Snapshot<T>>(bytes, file, "snapshot.schema.json");
        if (snapshot.Source != source || snapshot.Ref != pin.Ref || snapshot.Integrity != pin.Integrity)
        {
            throw new InvalidDataException($"{file} identity does not match sources/sources.lock.json.");
        }

        return snapshot;
    }
}
