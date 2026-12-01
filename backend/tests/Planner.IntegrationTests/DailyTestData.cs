using System.Net;
using System.Text.Json;

namespace Planner.IntegrationTests;

internal static class DailyTestData
{
    public static readonly DateTimeOffset Dec10 = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7));

    public static async Task<Guid> CategoryIdAsync(this TestClient client, string name, string kind = "expense")
    {
        var body = await (await client.GetAsync($"/api/daily/categories?kind={kind}&includeArchived=true")).ReadJsonAsync();
        return body.EnumerateArray().Single(c => c.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();
    }

    public static Task<HttpResponseMessage> PostEntryAsync(this TestClient client, string tanggal, long nominal, Guid categoryId, string? catatan = null) =>
        client.PostAsync("/api/daily/entries", new { tanggal, nominal, categoryId, catatan });

    public static async Task<Guid> AddEntryAsync(this TestClient client, string tanggal, long nominal, Guid categoryId, string? catatan = null)
    {
        var response = await client.PostEntryAsync(tanggal, nominal, categoryId, catatan);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.ReadJsonAsync()).GetProperty("id").GetGuid();
    }

    public static async Task<long> RealisasiAsync(this TestClient client, string platform, string bulan)
    {
        var body = await (await client.GetAsync($"/api/summary/platforms?from={bulan}&to={bulan}")).ReadJsonAsync();
        var row = body.EnumerateArray().SingleOrDefault(p => p.GetProperty("name").GetString() == platform);
        return row.ValueKind == JsonValueKind.Undefined || !row.GetProperty("months").TryGetProperty(bulan, out var cell)
            ? 0
            : cell.GetProperty("realisasi").GetInt64();
    }

    public static async Task<JsonElement> OverviewAsync(this TestClient client, string? bulan = null)
    {
        var response = await client.GetAsync(bulan is null ? "/api/daily/overview" : $"/api/daily/overview?bulan={bulan}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.ReadJsonAsync();
    }

    public static Task<HttpResponseMessage> PutLinksAsync(this TestClient client, Guid expense, Guid income) =>
        client.PutAsync("/api/daily/links", new { expensePlatformId = expense, incomePlatformId = income });

    public static JsonElement Category(this JsonElement overview, string name) =>
        overview.GetProperty("perCategory").EnumerateArray().Single(c => c.GetProperty("name").GetString() == name);
}
