namespace ServiceLedger;

internal static class LedgerIdentity
{
    internal static void Check(Ledger current, Ledger? previous = null)
    {
        var errors = new List<string>();
        AddDuplicates(current.Services.Select(row => row.ServiceId), "serviceId", errors);
        AddDuplicates(current.Services.Select(row => row.Enum.Name), "enum.name", errors);
        AddDuplicates(current.Services.Select(row => row.Enum.Ordinal), "enum.ordinal", errors);
        if (errors.Count == 0 && previous is not null)
        {
            var currentRows = current.Services.ToDictionary(row => row.ServiceId, StringComparer.Ordinal);
            foreach (var row in previous.Services.OrderBy(row => row.Enum.Ordinal))
            {
                if (!currentRows.TryGetValue(row.ServiceId, out var match))
                {
                    errors.Add($"Missing released service '{row.ServiceId}'.");
                }
                else if (match.Enum != row.Enum)
                {
                    errors.Add($"Changed released enum identity for '{row.ServiceId}' "
                        + $"from {row.Enum.Name}={row.Enum.Ordinal} to {match.Enum.Name}={match.Enum.Ordinal}.");
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidDataException(string.Join("\n", errors));
        }
    }

    private static void AddDuplicates<T>(IEnumerable<T> values, string field, List<string> errors)
    {
        errors.AddRange(values.GroupBy(value => value)
            .Where(group => group.Count() > 1)
            .Select(group => FormattableString.Invariant($"Duplicate {field} '{group.Key}'."))
            .Order(StringComparer.Ordinal));
    }
}
