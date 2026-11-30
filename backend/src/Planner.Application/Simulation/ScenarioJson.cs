using System.Text.Json;
using System.Text.Json.Serialization;
using Planner.Domain.Common;

namespace Planner.Application.Simulation;

// Scenarios are persisted as jsonb text; this mirrors the API serializer settings so stored input matches the wire shape.
public static class ScenarioJson
{
    public static readonly JsonSerializerOptions Options = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
        options.Converters.Add(new YearMonthStringConverter());
        return options;
    }

    private sealed class YearMonthStringConverter : JsonConverter<YearMonth>
    {
        public override YearMonth Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.String && YearMonth.TryParse(reader.GetString(), out var month)
                ? month
                : throw new JsonException("Format bulan harus YYYY-MM.");

        public override void Write(Utf8JsonWriter writer, YearMonth value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}
