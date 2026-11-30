using System.Net;

using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class SimulationApplyTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public SimulationApplyTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static object ScaledLoan(long pokok, Guid? cair, Guid? cicilan) => new
    {
        tipe = "institusi",
        nama = "Penawaran",
        pokok,
        scale = new { refPokok = ExampleData.Loan1Pokok, refCair = ExampleData.Loan1Cair, refCicilan = ExampleData.Loan1Cicilan },
        tenorBulan = 12,
        bulanCair = "2026-12",
        bulanCicilanPertama = "2027-01",
        platformCairId = cair,
        platformCicilanId = cicilan,
    };

    private static Task<HttpResponseMessage> ApplyAsync(BudgetSeedData s, object[] loans, int[] indexes, bool cancel) =>
        s.Client.PostAsync("/api/simulations/apply", new
        {
            scenario = new { excludeLoanIds = new[] { s.Loan1Id }, loans },
            loanIndexes = indexes,
            cancelExcludedLoans = cancel,
        });

    private async Task<(long Loans, long PlanItems, string Status)> SnapshotAsync(Guid loan1Id)
    {
        var rows = await _factory.QueryAsync(
            "select (select count(*) from loans) l, (select count(*) from plan_items) p, (select status from loans where id = @id) s",
            ("id", loan1Id));
        return ((long)rows[0]["l"]!, (long)rows[0]["p"]!, (string)rows[0]["s"]!);
    }

    [Fact]
    public async Task Apply_CreatesActiveLoanAndPlans()
    {
        var s = await BudgetSeedData.CreateAsync(_factory);
        var cair = s.PlatformIds["Pinjaman cair"];
        var cicilan = s.PlatformIds["Pinjaman Bank H"];

        var response = await ApplyAsync(s, [ScaledLoan(20_000_000, cair, cicilan)], [0], cancel: true);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        var createdId = body.GetProperty("createdLoanIds")[0].GetGuid();
        body.GetProperty("cancelledLoanIds").EnumerateArray().Select(e => e.GetGuid()).Should().Equal(s.Loan1Id);

        var loan = await (await s.Client.GetAsync($"/api/loans/{createdId}")).ReadJsonAsync();
        loan.GetProperty("status").GetString().Should().Be("aktif");
        var expected = ExampleData.ScenarioCase(20_000_000);
        loan.GetProperty("cair").GetInt64().Should().Be(expected.Cair);
        loan.GetProperty("cicilan").GetInt64().Should().Be(expected.Cicilan);
        loan.GetProperty("pokok").GetInt64().Should().Be(20_000_000);
        (await (await s.Client.GetAsync($"/api/loans/{s.Loan1Id}")).ReadJsonAsync()).GetProperty("status").GetString().Should().Be("batal");

        var rows = (await (await s.Client.GetAsync("/api/summary?mode=rencana")).ReadJsonAsync()).GetProperty("rows");
        rows[1].GetProperty("saldo").GetInt64().Should().Be(expected.LowestSaldo);
    }

    [Fact]
    public async Task Apply_WithoutCancel_LeavesExcludedLoanActive()
    {
        var s = await BudgetSeedData.CreateAsync(_factory);

        var response = await ApplyAsync(
            s, [ScaledLoan(10_000_000, s.PlatformIds["Pinjaman cair"], s.PlatformIds["Pinjaman Bank H"])], [0], cancel: false);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.ReadJsonAsync()).GetProperty("cancelledLoanIds").GetArrayLength().Should().Be(0);
        (await SnapshotAsync(s.Loan1Id)).Status.Should().Be("aktif");
    }

    [Fact]
    public async Task Apply_MissingPlatforms_422_NothingWritten()
    {
        var s = await BudgetSeedData.CreateAsync(_factory);
        var before = await SnapshotAsync(s.Loan1Id);

        var response = await ApplyAsync(s, [ScaledLoan(20_000_000, null, null)], [0], cancel: true);

        await response.AssertProblemAsync((HttpStatusCode)422, "APPLY_PLATFORM_REQUIRED");
        (await SnapshotAsync(s.Loan1Id)).Should().Be(before);
    }

    [Fact]
    public async Task Apply_FailureMidway_RollsBackCancelAndEarlierCreates()
    {
        var s = await BudgetSeedData.CreateAsync(_factory);
        var cair = s.PlatformIds["Pinjaman cair"];
        var cicilan = s.PlatformIds["Pinjaman Bank H"];
        var before = await SnapshotAsync(s.Loan1Id);

        var response = await ApplyAsync(
            s, [ScaledLoan(20_000_000, cair, cicilan), ScaledLoan(10_000_000, cair, s.PlatformIds["Kos"])], [0, 1], cancel: true);

        await response.AssertProblemAsync((HttpStatusCode)422, "PLATFORM_JENIS_MISMATCH");
        (await SnapshotAsync(s.Loan1Id)).Should().Be(before);
    }

    [Fact]
    public async Task Apply_UnknownPlatform_404_NothingWritten()
    {
        var s = await BudgetSeedData.CreateAsync(_factory);
        var before = await SnapshotAsync(s.Loan1Id);

        var response = await ApplyAsync(s, [ScaledLoan(20_000_000, Guid.NewGuid(), s.PlatformIds["Pinjaman Bank H"])], [0], cancel: true);

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await SnapshotAsync(s.Loan1Id)).Should().Be(before);
    }

    [Fact]
    public async Task Apply_InvalidIndexes_400()
    {
        var s = await BudgetSeedData.CreateAsync(_factory);
        var loan = ScaledLoan(20_000_000, s.PlatformIds["Pinjaman cair"], s.PlatformIds["Pinjaman Bank H"]);

        foreach (var indexes in new[] { new[] { 1 }, new[] { -1 }, new[] { 0, 0 }, Array.Empty<int>() })
        {
            var response = await ApplyAsync(s, [loan], indexes, cancel: false);

            await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
            (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("loanIndexes", out _).Should().BeTrue();
        }
    }

    [Fact]
    public async Task Apply_OtherUsersExcludedLoan_404_AndUnauthenticated_401()
    {
        var other = await BudgetSeedData.CreateAsync(_factory);
        var mine = await BudgetSeedData.CreateAsync(_factory);

        var response = await mine.Client.PostAsync("/api/simulations/apply", new
        {
            scenario = new { excludeLoanIds = new[] { other.Loan1Id }, loans = new[] { ScaledLoan(1_000_000, null, null) } },
            loanIndexes = new[] { 0 },
            cancelExcludedLoans = true,
        });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await _factory.CreateClient().PostAsync("/api/simulations/apply", null)).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }
}
