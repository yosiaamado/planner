using Planner.Domain.Common;

namespace Planner.Application.Common;

public static class QueryParsing
{
    public static DomainException Invalid(string field, string message) =>
        new(ErrorCodes.ValidationFailed, message, new Dictionary<string, object?>
        {
            ["errors"] = new Dictionary<string, string[]> { [field] = [message] },
        });

    public static TEnum? ParseEnum<TEnum>(string? value, string field)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(SnakeCase.From(candidate.ToString()), value.Trim(), StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        throw Invalid(field, $"Nilai {field} tidak dikenal.");
    }

    public static string NormalizeName(string name) => name.Trim().ToLowerInvariant();
}
