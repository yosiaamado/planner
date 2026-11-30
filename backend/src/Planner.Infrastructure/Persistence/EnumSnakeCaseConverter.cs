using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Planner.Domain.Common;

namespace Planner.Infrastructure.Persistence;

public sealed class EnumSnakeCaseConverter<TEnum>()
    : ValueConverter<TEnum, string>(v => ToDb(v), s => FromDb(s))
    where TEnum : struct, Enum
{
    private static readonly Dictionary<string, TEnum> Reverse =
        Enum.GetValues<TEnum>().ToDictionary(v => SnakeCase.From(v.ToString()));

    private static string ToDb(TEnum value) => SnakeCase.From(value.ToString());

    private static TEnum FromDb(string value) => Reverse[value];
}
