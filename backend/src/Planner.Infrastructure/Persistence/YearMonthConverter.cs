using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Planner.Domain.Common;

namespace Planner.Infrastructure.Persistence;

public sealed class YearMonthConverter()
    : ValueConverter<YearMonth, DateOnly>(v => v.FirstDay, d => YearMonth.From(d));

// Npgsql refuses timestamptz values with a non-zero offset, so every write is normalised to UTC.
public sealed class UtcDateTimeOffsetConverter()
    : ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v);
