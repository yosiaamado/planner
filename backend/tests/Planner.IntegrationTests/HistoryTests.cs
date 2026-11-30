using System.Net;
using System.Text.Json;

using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class HistoryTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public HistoryTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    [Fact]
    public async Task ReturnsAllLegacyMonths_FirstMonthMatchesExpected()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var expected = ExampleData.Expected.GetProperty("legacy");

        var body = await (await seed.Client.GetAsync("/api/history")).ReadJsonAsync();

        var months = body.GetProperty("months").EnumerateArray().ToList();
        months.Should().HaveCount(expected.GetArrayLength());
        months.Select(m => m.GetProperty("bulan").GetString()).Should().BeInAscendingOrder(StringComparer.Ordinal);
        var first = expected[0];
        months[0].GetProperty("bulan").GetString().Should().Be(first.GetProperty("bulan").GetString());
        months[^1].GetProperty("bulan").GetString().Should().Be(expected[expected.GetArrayLength() - 1].GetProperty("bulan").GetString());
        months[0].GetProperty("totalCicilan").GetInt64().Should().Be(first.GetProperty("totalCicilan").GetInt64());
        months[0].GetProperty("status").GetString().Should().Be("lunas");
        months[0].GetProperty("pendapatanBersih").GetInt64().Should().Be(first.GetProperty("pendapatanBersih").GetInt64());
        months[0].GetProperty("pendapatanRumus").ValueKind.Should().Be(JsonValueKind.Null);
        months[0].GetProperty("needs").ValueKind.Should().Be(JsonValueKind.Null);
        months[0].GetProperty("items").GetArrayLength().Should().Be(first.GetProperty("items").GetArrayLength());
        foreach (var m in months)
        {
            m.GetProperty("items").EnumerateArray().Sum(i => i.GetProperty("nominal").GetInt64())
                .Should().Be(m.GetProperty("totalCicilan").GetInt64(), m.GetProperty("bulan").GetString());
        }
    }

    [Fact]
    public async Task Items_IncludeInactivePlatformsByCanonicalName_AndKeepFormula()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var expected = ExampleData.Expected.GetProperty("legacy");

        var months = (await (await seed.Client.GetAsync("/api/history")).ReadJsonAsync()).GetProperty("months");

        var first = months[0].GetProperty("items").EnumerateArray().Select(i => i.GetProperty("platformName").GetString()).ToList();
        first.Should().Contain("Pinjol J").And.Contain("Paylater A");
        foreach (var month in expected.EnumerateArray())
        {
            var actual = months.EnumerateArray().Single(m => m.GetProperty("bulan").GetString() == month.GetProperty("bulan").GetString());
            var actualItems = actual.GetProperty("items").EnumerateArray()
                .Select(i => (i.GetProperty("platformName").GetString()!, i.GetProperty("nominal").GetInt64())).ToList();
            actualItems.Should().BeEquivalentTo(month.GetProperty("items").EnumerateArray()
                .Select(i => (i.GetProperty("platform").GetString()!, i.GetProperty("nominal").GetInt64())).ToList());
        }

        var withFormula = expected.EnumerateArray().First(m => m.GetProperty("pendapatanRumus").ValueKind == JsonValueKind.String);
        months.EnumerateArray().Should().Contain(m => m.GetProperty("pendapatanRumus").GetString() == withFormula.GetProperty("pendapatanRumus").GetString());
    }

    [Fact]
    public async Task History_IsPerUser_AndNeverAffectsSummary()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var other = await _factory.LoggedInClientAsync();

        (await (await other.GetAsync("/api/history")).ReadJsonAsync()).GetProperty("months").GetArrayLength().Should().Be(0);
        var rows = (await (await seed.Client.GetAsync("/api/summary?mode=rencana")).ReadJsonAsync()).GetProperty("rows");
        rows[0].GetProperty("saldo").GetInt64().Should().Be(ExampleData.Dec2026.Saldo);
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        var response = await _factory.CreateClient().GetAsync("/api/history");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }
}
