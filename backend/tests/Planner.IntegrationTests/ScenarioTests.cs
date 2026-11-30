using System.Net;

using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class ScenarioTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public ScenarioTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static object Offer(Guid loan1, long pokok) => new
    {
        nama = "Tawaran 22 jt",
        excludeLoanIds = new[] { loan1 },
        loans = new[]
        {
            new
            {
                tipe = "institusi",
                nama = "Penawaran",
                pokok,
                scale = new { refPokok = ExampleData.Loan1Pokok, refCair = ExampleData.Loan1Cair, refCicilan = ExampleData.Loan1Cicilan },
                tenorBulan = 12,
                bulanCair = "2026-12",
                bulanCicilanPertama = "2027-01",
            },
        },
    };

    [Fact]
    public async Task Scenario_SaveStoresHasilRingkas()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/scenarios", new { nama = "Opsi A", input = Offer(seed.Loan1Id, ExampleData.Loan1Pokok) });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("nama").GetString().Should().Be("Opsi A");
        var hasil = body.GetProperty("hasilRingkas");
        hasil.GetProperty("saldoTerendah").GetProperty("saldo").GetInt64().Should().Be(ExampleData.ScenarioCase(ExampleData.Loan1Pokok).LowestSaldo);
        hasil.GetProperty("saldoTerendah").GetProperty("bulan").GetString().Should().Be("2027-01");
        hasil.GetProperty("bulanMinus").GetInt32().Should().Be(1);
        hasil.GetProperty("bulanDiBawahBuffer").GetInt32().Should().Be(0);
        hasil.GetProperty("totalBiayaUtang").GetInt64().Should().Be(ExampleData.Loan1Biaya);
        hasil.GetProperty("saldoAkhir").GetProperty("saldo").GetInt64().Should().Be(ExampleData.ScenarioCase(ExampleData.Loan1Pokok).SaldoAkhir);
        body.GetProperty("input").GetProperty("loans")[0].GetProperty("pokok").GetInt64().Should().Be(ExampleData.Loan1Pokok);
        body.GetProperty("input").GetProperty("loans")[0].GetProperty("bulanCair").GetString().Should().Be("2026-12");
    }

    [Fact]
    public async Task Scenario_ListUpdateDelete_RoundTrip()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var created = await (await seed.Client.PostAsync("/api/scenarios", new { nama = "Opsi A", input = Offer(seed.Loan1Id, ExampleData.Loan1Pokok) })).ReadJsonAsync();
        var id = created.GetProperty("id").GetGuid();

        _factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var updated = await seed.Client.PutAsync($"/api/scenarios/{id}", new { nama = "Opsi B", input = Offer(seed.Loan1Id, 20_000_000) });
        var list = await (await seed.Client.GetAsync("/api/scenarios")).ReadJsonAsync();

        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await updated.ReadJsonAsync()).GetProperty("hasilRingkas").GetProperty("saldoTerendah").GetProperty("saldo").GetInt64().Should().Be(ExampleData.ScenarioCase(20_000_000).LowestSaldo);
        list.GetArrayLength().Should().Be(1);
        list[0].GetProperty("nama").GetString().Should().Be("Opsi B");
        list[0].GetProperty("updatedAt").GetDateTimeOffset().Should().BeAfter(list[0].GetProperty("createdAt").GetDateTimeOffset());

        (await seed.Client.DeleteAsync($"/api/scenarios/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await (await seed.Client.GetAsync("/api/scenarios")).ReadJsonAsync()).GetArrayLength().Should().Be(0);
        await (await seed.Client.DeleteAsync($"/api/scenarios/{id}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Scenario_OtherUser_CannotSeeUpdateOrDelete()
    {
        var owner = await BudgetSeedData.CreateAsync(_factory);
        var created = await (await owner.Client.PostAsync("/api/scenarios", new { nama = "Rahasia", input = Offer(owner.Loan1Id, ExampleData.Loan1Pokok) })).ReadJsonAsync();
        var id = created.GetProperty("id").GetGuid();
        var other = await BudgetSeedData.CreateAsync(_factory);

        (await (await other.Client.GetAsync("/api/scenarios")).ReadJsonAsync()).GetArrayLength().Should().Be(0);
        await (await other.Client.PutAsync($"/api/scenarios/{id}", new { nama = "x", input = Offer(other.Loan1Id, ExampleData.Loan1Pokok) }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await other.Client.DeleteAsync($"/api/scenarios/{id}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await (await owner.Client.GetAsync("/api/scenarios")).ReadJsonAsync()).GetArrayLength().Should().Be(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Scenario_BlankNama_400(string nama)
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/scenarios", new { nama, input = Offer(seed.Loan1Id, ExampleData.Loan1Pokok) });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("nama", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Scenario_NamaTooLong_And_MissingInput_400()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var tooLong = await seed.Client.PostAsync("/api/scenarios", new { nama = new string('x', 81), input = Offer(seed.Loan1Id, ExampleData.Loan1Pokok) });
        var noInput = await seed.Client.PostAsync("/api/scenarios", new { nama = "ok" });

        await tooLong.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await noInput.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await noInput.ReadJsonAsync()).GetProperty("errors").TryGetProperty("input", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Scenario_InvalidInput_400_NothingStored()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/scenarios", new { nama = "x", input = new { excludeLoanIds = new[] { seed.Loan2Id } } });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await (await seed.Client.GetAsync("/api/scenarios")).ReadJsonAsync()).GetArrayLength().Should().Be(0);
    }
}
