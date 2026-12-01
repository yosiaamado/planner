using System.Net;

namespace Planner.IntegrationTests;

public sealed class DailyBudgetTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyBudgetTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private async Task<(TestClient Client, Guid Makan, Guid Transport)> SetupAsync()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        return (seed.Client, await seed.Client.CategoryIdAsync("Makan"), await seed.Client.CategoryIdAsync("Transport"));
    }

    private static async Task<Dictionary<Guid, long>> ItemsAsync(TestClient client, string bulan)
    {
        var body = await (await client.GetAsync($"/api/daily/budgets?bulan={bulan}")).ReadJsonAsync();
        body.GetProperty("bulan").GetString().Should().Be(bulan);
        return body.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("categoryId").GetGuid(), i => i.GetProperty("nominal").GetInt64());
    }

    [Fact]
    public async Task Put_UpsertsRows_AndReturnsExplicitRowsOfMonth()
    {
        var (client, makan, transport) = await SetupAsync();

        var first = await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = 1_200_000L }, new { categoryId = transport, nominal = 300_000L } } });
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        (await first.ReadJsonAsync()).GetProperty("items").GetArrayLength().Should().Be(2);

        await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = 1_500_000L } } });

        (await ItemsAsync(client, "2026-12")).Should().Equal(new Dictionary<Guid, long> { [makan] = 1_500_000, [transport] = 300_000 });
        (await ItemsAsync(client, "2027-01")).Should().BeEmpty();
    }

    [Fact]
    public async Task PutZero_DeletesRow()
    {
        var (client, makan, transport) = await SetupAsync();
        await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = 100L }, new { categoryId = transport, nominal = 200L } } });

        await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = 0L } } });

        (await ItemsAsync(client, "2026-12")).Should().Equal(new Dictionary<Guid, long> { [transport] = 200 });
    }

    [Fact]
    public async Task IncomeCategory_400_UnknownCategory_404_InvalidBody_400()
    {
        var (client, makan, _) = await SetupAsync();
        var income = await client.CategoryIdAsync("Pemasukan", "income");

        await (await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = income, nominal = 5L } } }))
            .AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = Guid.NewGuid(), nominal = 5L } } }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        foreach (var body in new object[]
                 {
                     new { bulan = "2026-12", items = Array.Empty<object>() },
                     new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = -1L } } },
                     new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = 1L }, new { categoryId = makan, nominal = 2L } } },
                     new { bulan = "2090-01", items = new[] { new { categoryId = makan, nominal = 1L } } },
                 })
        {
            await (await client.PutAsync("/api/daily/budgets", body)).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        }

        await (await client.GetAsync("/api/daily/budgets")).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await client.GetAsync("/api/daily/budgets?bulan=2900-01")).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Copy_SkipsExisting_UnlessOverwrite_AndSkipsArchived()
    {
        var (client, makan, transport) = await SetupAsync();
        var hiburan = await client.CategoryIdAsync("Hiburan");
        await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = 1_200_000L }, new { categoryId = transport, nominal = 300_000L }, new { categoryId = hiburan, nominal = 50_000L } } });
        await client.PutAsync("/api/daily/budgets", new { bulan = "2027-01", items = new[] { new { categoryId = makan, nominal = 999L } } });
        await client.PostAsync($"/api/daily/categories/{hiburan}/archive");

        var plain = await (await client.PostAsync("/api/daily/budgets/copy", new { sourceMonth = "2026-12", targetMonth = "2027-01", overwrite = false })).ReadJsonAsync();
        plain.GetProperty("copied").GetInt32().Should().Be(1);
        plain.GetProperty("skipped").GetInt32().Should().Be(2);
        (await ItemsAsync(client, "2027-01")).Should().Equal(new Dictionary<Guid, long> { [makan] = 999, [transport] = 300_000 });

        var overwrite = await (await client.PostAsync("/api/daily/budgets/copy", new { sourceMonth = "2026-12", targetMonth = "2027-01", overwrite = true })).ReadJsonAsync();
        overwrite.GetProperty("copied").GetInt32().Should().Be(2);
        overwrite.GetProperty("skipped").GetInt32().Should().Be(1);
        (await ItemsAsync(client, "2027-01"))[makan].Should().Be(1_200_000);

        await (await client.PostAsync("/api/daily/budgets/copy", new { sourceMonth = "2026-12", targetMonth = "2026-12", overwrite = false }))
            .AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }
}
