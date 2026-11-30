using System.Text.Json.Serialization;

namespace Planner.Application.Common;

public sealed record Page<T>(
    IReadOnlyList<T> Items,
    [property: JsonPropertyName("page")] int PageNumber,
    int PageSize,
    long Total);
