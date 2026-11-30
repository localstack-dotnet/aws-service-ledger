using System.Text;

namespace ServiceLedger;

internal static class Artifacts
{
    internal static Dictionary<string, string> Render(Ledger ledger) => new(StringComparer.Ordinal)
    {
        [CatalogFiles.LedgerPath] = CatalogFiles.Serialize(ledger),
        ["generated/service-catalog.md"] = Markdown(ledger),
        ["generated/service-catalog.json"] = CatalogFiles.Serialize(new
        {
            ledger.Vendors,
            Services = ledger.Services.Select(row => new
            {
                row.ServiceId,
                EnumName = row.Enum.Name,
                row.Enum.Ordinal,
                row.CliName,
                Lifecycle = row.Lifecycle.State,
                row.Listings,
            }),
        }),
    };

    private static string Markdown(Ledger ledger)
    {
        var text = new StringBuilder("# AWS service catalog\n\n"
            + "Generated from the pinned snapshots. A listing records a vendor key at that snapshot. "
            + "Consult the consuming project's functional tests for operation support.\n\n");
        foreach (var (vendor, identity) in ledger.Vendors)
        {
            var reference = identity.Version ?? identity.GitTag ?? identity.ImageReference ?? identity.SourceKind;
            var integrity = identity.GitCommit ?? identity.ContentSha256 ?? identity.ImageDigest;
            text.Append(System.Globalization.CultureInfo.InvariantCulture,
                $"- {vendor}: {Cell(reference)}, captured {identity.CapturedAt}");
            if (integrity is not null)
            {
                text.Append(System.Globalization.CultureInfo.InvariantCulture, $" (`{integrity}`)");
            }

            text.Append('\n');
        }

        text.Append('\n');
        AddTable(text, ledger.Vendors.Keys, ledger.Services.Where(row => row.Lifecycle.State == "active"));
        var removed = ledger.Services.Where(row => row.Lifecycle.State == "removedFromAwsSdk").ToArray();
        if (removed.Length > 0)
        {
            text.Append("\n## Removed from the AWS SDK\n\n");
            AddTable(text, ledger.Vendors.Keys, removed);
        }

        return text.ToString();
    }

    private static void AddTable(StringBuilder text, ICollection<string> vendors, IEnumerable<Service> rows)
    {
        text.Append("| Service ID | Enum | CLI name | Lifecycle | ");
        text.AppendJoin(" | ", vendors);
        text.Append(" |\n| --- | --- | --- | --- |");
        foreach (var _ in vendors)
        {
            text.Append(" --- |");
        }

        text.Append('\n');
        foreach (var row in rows)
        {
            text.Append(System.Globalization.CultureInfo.InvariantCulture,
                $"| {Cell(row.ServiceId)} | {row.Enum.Name} | {Cell(row.CliName)} | {row.Lifecycle.State} |");
            foreach (var vendor in vendors)
            {
                var listing = row.Listings.GetValueOrDefault(vendor);
                var label = listing is null ? "—" : string.Join(", ", listing.Keys);
                if (listing?.MinimumPlans is { Length: > 0 } plans)
                {
                    label += $" (minimum plans: {string.Join(", ", plans)})";
                }

                text.Append(System.Globalization.CultureInfo.InvariantCulture, $" {Cell(label)} |");
            }

            text.Append('\n');
        }
    }

    private static string Cell(string value) => value.Replace("|", "\\|", StringComparison.Ordinal)
        .ReplaceLineEndings(" ");
}
