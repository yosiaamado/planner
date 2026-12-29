using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Planner.Api.Endpoints;
using Planner.Application.Loans;
using Planner.Domain.Common;
using Planner.Domain.Entities;

using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class LoanTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public LoanTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private sealed record Setup(TestClient Client, Guid Cair, Guid Cicilan);

    private async Task<Setup> NewSetupAsync(TestClient? client = null)
    {
        client ??= await _factory.LoggedInClientAsync();
        return new Setup(
            client,
            await client.CreatePlatformAsync("Pinjaman Bank H (cair)", "pemasukan_tambahan"),
            await client.CreatePlatformAsync("Pinjaman Bank H", "cicilan_utang"));
    }

    private static object Loan1(Setup s, string status = "aktif", int tenor = 12, string first = "2027-01", string cair = "2026-12") => new
    {
        tipe = "institusi", nama = "Pinjaman Bank H", pokok = ExampleData.Loan1Pokok, cair = ExampleData.Loan1Cair, bulanCair = cair, cicilan = ExampleData.Loan1Cicilan,
        tenorBulan = tenor, bulanCicilanPertama = first, platformCairId = s.Cair, platformCicilanId = s.Cicilan, status,
    };

    private static async Task<Guid> CreateAsync(Setup s, object body)
    {
        var response = await s.Client.PostAsync("/api/loans", body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.ReadJsonAsync()).GetProperty("id").GetGuid();
    }

    private static async Task<Dictionary<string, long>> CellsAsync(TestClient client, Guid platformId, string from = "2026-11", string to = "2028-06")
    {
        var grid = await (await client.GetAsync($"/api/plans/grid?from={from}&to={to}")).ReadJsonAsync();
        var platform = grid.GetProperty("groups").EnumerateArray().SelectMany(g => g.GetProperty("platforms").EnumerateArray())
            .SingleOrDefault(p => p.GetProperty("platformId").GetGuid() == platformId);
        return platform.ValueKind == JsonValueKind.Undefined
            ? []
            : platform.GetProperty("cells").EnumerateObject().ToDictionary(c => c.Name, c => c.Value.GetProperty("nominal").GetInt64());
    }

    [Fact]
    public async Task Loan1_Metrics()
    {
        var s = await NewSetupAsync();

        var response = await s.Client.PostAsync("/api/loans", Loan1(s));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var loan = await response.ReadJsonAsync();
        response.Headers.Location!.ToString().Should().EndWith(loan.GetProperty("id").GetString());
        loan.GetProperty("status").GetString().Should().Be("aktif");
        loan.GetProperty("pokok").GetInt64().Should().Be(ExampleData.Loan1Pokok);
        var metrics = loan.GetProperty("metrics");
        metrics.GetProperty("totalDibayar").GetInt64().Should().Be(ExampleData.Loan1TotalDibayar);
        metrics.GetProperty("biayaPinjaman").GetInt64().Should().Be(ExampleData.Loan1Biaya);
        metrics.GetProperty("potonganAwal").GetInt64().Should().Be(ExampleData.Loan1Potongan);
        metrics.GetProperty("bungaEfektifBulanan").GetDouble().Should().BeApproximately(ExampleData.Loan1IrrMonthly, 1e-6);
        metrics.GetProperty("bungaEfektifTahunan").GetDouble().Should().BeApproximately(ExampleData.Loan1IrrAnnual, 1e-6);
        metrics.GetProperty("bulanTerakhir").GetString().Should().Be("2027-12");
        var schedule = loan.GetProperty("schedule");
        schedule.GetArrayLength().Should().Be(12);
        schedule[0].GetProperty("bulan").GetString().Should().Be("2027-01");
        schedule[0].GetProperty("nominal").GetInt64().Should().Be(ExampleData.Loan1Cicilan);
        schedule[0].GetProperty("sisaUtangSetelah").GetInt64().Should().Be(ExampleData.Loan1SisaSetelahPertama);
        schedule[0].GetProperty("billStatus").GetString().Should().Be("belum_bayar");

        (await CellsAsync(s.Client, s.Cair)).Should().Equal(new Dictionary<string, long> { ["2026-12"] = ExampleData.Loan1Cair });
        var cicilan = await CellsAsync(s.Client, s.Cicilan);
        cicilan.Should().HaveCount(12);
        cicilan.Values.Should().AllBeEquivalentTo(ExampleData.Loan1Cicilan);
        (await (await s.Client.GetAsync("/api/loans")).ReadJsonAsync()).GetProperty("totals").GetProperty("biayaUtangAktif").GetInt64().Should().Be(ExampleData.Loan1Biaya);
    }

    [Fact]
    public async Task Rencana_HasNoPlanItems_NullBillStatus_NotInTotals()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s, "rencana"));

        var loan = await (await s.Client.GetAsync($"/api/loans/{id}")).ReadJsonAsync();

        loan.GetProperty("schedule")[0].GetProperty("billStatus").ValueKind.Should().Be(JsonValueKind.Null);
        (await CellsAsync(s.Client, s.Cicilan)).Should().BeEmpty();
        (await (await s.Client.GetAsync("/api/loans")).ReadJsonAsync()).GetProperty("totals").GetProperty("biayaUtangAktif").GetInt64().Should().Be(0);
    }

    [Fact]
    public async Task ActivateLoan2_GeneratesPlans_TotalsBiayaIncludeLoan2()
    {
        var s = await NewSetupAsync();
        await CreateAsync(s, Loan1(s));
        var cair2 = await s.Client.CreatePlatformAsync("Pinjam ke teman", "pemasukan_tambahan");
        var bayar2 = await s.Client.CreatePlatformAsync("Bayar ke teman", "cicilan_utang");
        var loan2 = await CreateAsync(s, new
        {
            tipe = "pribadi", nama = "Pinjam ke teman", cair = ExampleData.Loan2Cair, bulanCair = "2026-12", totalKembali = ExampleData.Loan2TotalKembali,
            jadwalKembali = new[] { new { bulan = "2027-02", nominal = ExampleData.Loan2TotalKembali } },
            platformCairId = cair2, platformCicilanId = bayar2, status = "rencana",
        });
        (await CellsAsync(s.Client, cair2)).Should().BeEmpty();

        var response = await s.Client.PostAsync($"/api/loans/{loan2}/status", new { status = "aktif" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("pokok").GetInt64().Should().Be(ExampleData.Loan2Cair);
        body.GetProperty("metrics").GetProperty("biayaPinjaman").GetInt64().Should().Be(ExampleData.Loan2Biaya);
        body.GetProperty("metrics").GetProperty("bungaEfektifBulanan").ValueKind.Should().Be(JsonValueKind.Null);
        (await CellsAsync(s.Client, cair2)).Should().Equal(new Dictionary<string, long> { ["2026-12"] = ExampleData.Loan2Cair });
        (await CellsAsync(s.Client, bayar2)).Should().Equal(new Dictionary<string, long> { ["2027-02"] = ExampleData.Loan2TotalKembali });
        (await (await s.Client.GetAsync("/api/loans")).ReadJsonAsync()).GetProperty("totals").GetProperty("biayaUtangAktif").GetInt64().Should().Be(ExampleData.TotalBiayaWithLoan2);
    }

    [Fact]
    public async Task Update_Tenor10_RegeneratesPlans()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s));
        var body = Loan1(s, tenor: 10);

        var response = await s.Client.PutAsync($"/api/loans/{id}", body);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var cells = await CellsAsync(s.Client, s.Cicilan);
        cells.Keys.Should().Equal(Enumerable.Range(1, 10).Select(m => $"2027-{m:D2}"));
        (await response.ReadJsonAsync()).GetProperty("metrics").GetProperty("bulanTerakhir").GetString().Should().Be("2027-10");
    }

    [Fact]
    public async Task Update_OfRencanaLoan_CreatesNoPlanItems_AndTypeSwitchClearsOtherFields()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s, "rencana"));

        var response = await s.Client.PutAsync($"/api/loans/{id}", new
        {
            tipe = "pribadi", nama = "Jadi pribadi", cair = 1_000_000, bulanCair = "2026-12", totalKembali = 1_200_000,
            jadwalKembali = new[] { new { bulan = "2027-03", nominal = 700_000 }, new { bulan = "2027-02", nominal = 500_000 } },
            platformCairId = s.Cair, platformCicilanId = s.Cicilan,
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var loan = await response.ReadJsonAsync();
        loan.GetProperty("tipe").GetString().Should().Be("pribadi");
        loan.GetProperty("cicilan").ValueKind.Should().Be(JsonValueKind.Null);
        loan.GetProperty("tenorBulan").ValueKind.Should().Be(JsonValueKind.Null);
        loan.GetProperty("jadwalKembali")[0].GetProperty("bulan").GetString().Should().Be("2027-02");
        (await CellsAsync(s.Client, s.Cicilan)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("delete")]
    [InlineData("batal")]
    [InlineData("rencana")]
    [InlineData("edit")]
    public async Task DeleteOrCancel_RemovesGeneratedPlans_KeepsManualItemInSameCell(string action)
    {
        var s = await NewSetupAsync();
        await s.Client.PutCellAsync(s.Cicilan, "2027-01", 100_000);
        var id = await CreateAsync(s, Loan1(s));
        (await CellsAsync(s.Client, s.Cicilan))["2027-01"].Should().Be(ExampleData.Loan1Cicilan + 100_000);

        HttpResponseMessage response = action switch
        {
            "delete" => await s.Client.DeleteAsync($"/api/loans/{id}"),
            "edit" => await s.Client.PutAsync($"/api/loans/{id}", Loan1(s, tenor: 3)),
            _ => await s.Client.PostAsync($"/api/loans/{id}/status", new { status = action }),
        };

        response.IsSuccessStatusCode.Should().BeTrue();
        var cells = await CellsAsync(s.Client, s.Cicilan);
        if (action == "edit")
        {
            cells.Should().Equal(new Dictionary<string, long> { ["2027-01"] = ExampleData.Loan1Cicilan + 100_000, ["2027-02"] = ExampleData.Loan1Cicilan, ["2027-03"] = ExampleData.Loan1Cicilan });
        }
        else
        {
            cells.Should().Equal(new Dictionary<string, long> { ["2027-01"] = 100_000 });
            (await CellsAsync(s.Client, s.Cair)).Should().BeEmpty();
        }
    }

    [Fact]
    public async Task Delete_KeepsOtherLoansItemsOnSameCicilanPlatform()
    {
        var s = await NewSetupAsync();
        var first = await CreateAsync(s, Loan1(s, tenor: 2));
        await CreateAsync(s, Loan1(s, tenor: 2));

        (await s.Client.DeleteAsync($"/api/loans/{first}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await CellsAsync(s.Client, s.Cicilan)).Should().Equal(new Dictionary<string, long> { ["2027-01"] = ExampleData.Loan1Cicilan, ["2027-02"] = ExampleData.Loan1Cicilan });
    }

    [Fact]
    public async Task AutoLunas_AllInstalmentsPaid_ThenRevertsOnDelete()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s, tenor: 2, first: "2026-12"));
        async Task<string> StatusAsync() => (await (await s.Client.GetAsync($"/api/loans/{id}")).ReadJsonAsync()).GetProperty("status").GetString()!;

        var first = await (await s.Client.PostTransactionAsync(s.Cicilan, "2026-12-02", ExampleData.Loan1Cicilan)).ReadJsonAsync();
        (await StatusAsync()).Should().Be("aktif");
        var second = await (await s.Client.PostTransactionAsync(s.Cicilan, "2027-01-02", ExampleData.Loan1Cicilan, bulanAnggaran: "2027-01")).ReadJsonAsync();

        (await StatusAsync()).Should().Be("lunas");
        (await CellsAsync(s.Client, s.Cicilan)).Should().HaveCount(2);

        var txId = second.GetProperty("transaction").GetProperty("id").GetGuid();
        (await s.Client.DeleteAsync($"/api/transactions/{txId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await StatusAsync()).Should().Be("aktif");
        first.GetProperty("bill").GetProperty("status").GetString().Should().Be("lunas");
    }

    [Fact]
    public async Task AutoLunas_ViaMarkPaid_AndEditingTransactionAmountReverts()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s, tenor: 1, first: "2026-12"));
        async Task<string> StatusAsync() => (await (await s.Client.GetAsync($"/api/loans/{id}")).ReadJsonAsync()).GetProperty("status").GetString()!;

        var marked = await (await s.Client.PostAsync("/api/bills/mark-paid", new { platformId = s.Cicilan, bulan = "2026-12" })).ReadJsonAsync();
        (await StatusAsync()).Should().Be("lunas");
        await s.Client.DeleteAsync($"/api/bills/mark-paid/{marked.GetProperty("manualLunas").GetProperty("id").GetGuid()}");
        (await StatusAsync()).Should().Be("aktif");

        var tx = await (await s.Client.PostTransactionAsync(s.Cicilan, "2026-12-02", ExampleData.Loan1Cicilan)).ReadJsonAsync();
        (await StatusAsync()).Should().Be("lunas");
        var txId = tx.GetProperty("transaction").GetProperty("id").GetGuid();
        await s.Client.PutAsync($"/api/transactions/{txId}", new { tanggal = "2026-12-02", platformId = s.Cicilan, nominal = 1_000_000, bulanAnggaran = "2026-12" });
        (await StatusAsync()).Should().Be("aktif");
    }

    [Fact]
    public async Task Create_AktifWhoseInstalmentsAreAlreadyPaid_BecomesLunasImmediately()
    {
        var s = await NewSetupAsync();
        await s.Client.PutCellAsync(s.Cicilan, "2026-12", 0);
        await s.Client.PostTransactionAsync(s.Cicilan, "2026-12-02", ExampleData.Loan1Cicilan);

        var id = await CreateAsync(s, Loan1(s, tenor: 1, first: "2026-12"));

        (await (await s.Client.GetAsync($"/api/loans/{id}")).ReadJsonAsync()).GetProperty("status").GetString().Should().Be("lunas");
    }

    [Fact]
    public async Task Status_TransitionTable()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s, "rencana"));
        async Task<HttpResponseMessage> Move(string status) => await s.Client.PostAsync($"/api/loans/{id}/status", new { status });

        (await Move("aktif")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Move("rencana")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Move("batal")).StatusCode.Should().Be(HttpStatusCode.OK);
        var invalid = await Move("aktif");
        await invalid.AssertProblemAsync(HttpStatusCode.Conflict, "LOAN_STATUS_TRANSITION");
        var body = await invalid.ReadJsonAsync();
        body.GetProperty("from").GetString().Should().Be("batal");
        body.GetProperty("to").GetString().Should().Be("aktif");
        (await Move("lunas")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Move("rencana")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Move("rencana")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        await (await s.Client.PostAsync($"/api/loans/{id}/status", new { })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Status_ActivatingOnArchivedPlatform_422()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s, "rencana"));
        await s.Client.PostAsync($"/api/platforms/{s.Cicilan}/archive");

        await (await s.Client.PostAsync($"/api/loans/{id}/status", new { status = "aktif" })).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_ARCHIVED");
    }

    [Fact]
    public async Task Create_Validation_400FieldErrors()
    {
        var s = await NewSetupAsync();

        async Task<JsonElement> Errors(object body)
        {
            var response = await s.Client.PostAsync("/api/loans", body);
            await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
            return (await response.ReadJsonAsync()).GetProperty("errors");
        }

        (await Errors(new { tipe = "institusi", nama = "x", pokok = 100, cair = 200, bulanCair = "2026-12", cicilan = 10, tenorBulan = 121, bulanCicilanPertama = "2026-11", platformCairId = s.Cair, platformCicilanId = s.Cicilan, status = "aktif" }))
            .EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("cair", "tenorBulan", "bulanCicilanPertama");
        (await Errors(new { tipe = "pribadi", nama = "x", cair = 100, bulanCair = "2026-12", totalKembali = 50, jadwalKembali = new[] { new { bulan = "2026-11", nominal = 20 }, new { bulan = "2026-11", nominal = 20 } }, platformCairId = s.Cair, platformCicilanId = s.Cicilan, status = "aktif" }))
            .TryGetProperty("totalKembali", out _).Should().BeTrue();
        (await Errors(new { tipe = "pribadi", nama = "x", cair = 100, bulanCair = "2026-12", totalKembali = 150, jadwalKembali = new[] { new { bulan = "2027-01", nominal = 100 } }, platformCairId = s.Cair, platformCicilanId = s.Cicilan, status = "aktif" }))
            .TryGetProperty("jadwalKembali", out _).Should().BeTrue();
        (await Errors(new { tipe = "institusi", nama = "x", pokok = 100, cair = 90, bulanCair = "2026-12", cicilan = 10, tenorBulan = 12, bulanCicilanPertama = "2027-01", platformCairId = s.Cair, platformCicilanId = s.Cicilan, status = "lunas" }))
            .TryGetProperty("status", out _).Should().BeTrue();
        (await Errors(new { })).EnumerateObject().Select(p => p.Name).Should().Contain(["nama", "tipe", "cair", "bulanCair", "platformCairId", "platformCicilanId", "status"]);
    }

    [Fact]
    public async Task Create_PlatformRules_404_422()
    {
        var s = await NewSetupAsync();
        var other = await _factory.LoggedInClientAsync();
        var foreign = await other.CreatePlatformAsync("Asing", "pemasukan_tambahan");
        var kos = await s.Client.CreatePlatformAsync("Kos", "pengeluaran_rutin");

        await (await s.Client.PostAsync("/api/loans", Loan1(s with { Cair = foreign }))).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await s.Client.PostAsync("/api/loans", Loan1(s with { Cicilan = kos }))).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_JENIS_MISMATCH");
        await (await s.Client.PostAsync("/api/loans", Loan1(s with { Cair = s.Cicilan, Cicilan = s.Cair }))).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_JENIS_MISMATCH");
        await s.Client.PostAsync($"/api/platforms/{s.Cair}/archive");
        await (await s.Client.PostAsync("/api/loans", Loan1(s))).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_ARCHIVED");
    }

    [Fact]
    public async Task OtherUsersLoan_Get_Put_Status_Delete_404_AndListEmpty()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s));
        var other = await NewSetupAsync();

        (await other.Client.GetAsync($"/api/loans/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await other.Client.PutAsync($"/api/loans/{id}", Loan1(other))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await other.Client.PostAsync($"/api/loans/{id}/status", new { status = "batal" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await other.Client.DeleteAsync($"/api/loans/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await (await other.Client.GetAsync("/api/loans")).ReadJsonAsync()).GetProperty("items").GetArrayLength().Should().Be(0);
        (await (await s.Client.GetAsync($"/api/loans/{id}")).ReadJsonAsync()).GetProperty("status").GetString().Should().Be("aktif");
        (await CellsAsync(s.Client, s.Cicilan)).Should().HaveCount(12);
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        await (await _factory.CreateClient().GetAsync("/api/loans")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Provisioning_CreateActive_And_Cancel_JoinOneTransaction()
    {
        var s = await NewSetupAsync();
        var existing = await CreateAsync(s, Loan1(s));

        var created = await s.Client.PostAsync("/api/test/provision", new { cancelIds = new[] { existing }, cair = s.Cair, cicilan = s.Cicilan });

        created.StatusCode.Should().Be(HttpStatusCode.OK);
        var newId = (await created.ReadJsonAsync()).GetProperty("id").GetGuid();
        (await (await s.Client.GetAsync($"/api/loans/{existing}")).ReadJsonAsync()).GetProperty("status").GetString().Should().Be("batal");
        (await (await s.Client.GetAsync($"/api/loans/{newId}")).ReadJsonAsync()).GetProperty("status").GetString().Should().Be("aktif");
        (await CellsAsync(s.Client, s.Cicilan)).Should().HaveCount(2).And.ContainValue(1_000_000);

        var failing = await s.Client.PostAsync("/api/test/provision", new { cancelIds = new[] { newId }, cair = s.Cair, cicilan = s.Cair });
        failing.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await (await s.Client.GetAsync($"/api/loans/{newId}")).ReadJsonAsync()).GetProperty("status").GetString().Should().Be("aktif");
        var unknown = await s.Client.PostAsync("/api/test/provision", new { cancelIds = new[] { Guid.NewGuid() }, cair = s.Cair, cicilan = s.Cicilan });
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DueDay_IsKeptOnTheInstalmentPlatform_AndOnlyChangesWhenSent()
    {
        var s = await NewSetupAsync();
        async Task<int?> DueAsync()
        {
            var platforms = await (await s.Client.GetAsync("/api/platforms")).ReadJsonAsync();
            var due = platforms.EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == s.Cicilan).GetProperty("tanggalJatuhTempo");
            return due.ValueKind == System.Text.Json.JsonValueKind.Null ? null : due.GetInt32();
        }

        object Body(int? due) => new
        {
            tipe = "pribadi", nama = "Teman", cair = 100, bulanCair = "2026-12", totalKembali = 100,
            jadwalKembali = new[] { new { bulan = "2027-01", nominal = 100 } }, platformCairId = s.Cair, platformCicilanId = s.Cicilan, status = "aktif", tanggalJatuhTempo = due,
        };

        var id = await CreateAsync(s, Body(5));
        (await DueAsync()).Should().Be(5);
        (await s.Client.PutAsync($"/api/loans/{id}", Body(null))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await DueAsync()).Should().Be(5);
        (await s.Client.PutAsync($"/api/platforms/{s.Cicilan}", new { name = "Cicilan X", jenis = "cicilan_utang" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await DueAsync()).Should().Be(5);
        await (await s.Client.PutAsync($"/api/loans/{id}", Body(32))).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await s.Client.PutAsync($"/api/loans/{id}", Body(0))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await DueAsync()).Should().BeNull();
    }

    [Theory]
    [InlineData("2207-01", "2207-02", "bulanCair")]
    [InlineData("2026-12", "2207-01", "bulanCicilanPertama")]
    public async Task Create_MonthFarOutsideWindow_400_AndDashboardStaysUp(string cair, string first, string field)
    {
        var s = await NewSetupAsync();

        var response = await s.Client.PostAsync("/api/loans", Loan1(s, first: first, cair: cair));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _).Should().BeTrue();
        (await s.Client.GetAsync("/api/dashboard")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await (await s.Client.GetAsync("/api/loans")).ReadJsonAsync()).GetProperty("items").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Create_TenorReachingPastWindow_400OnTenorBulan()
    {
        var s = await NewSetupAsync();

        var response = await s.Client.PostAsync("/api/loans", Loan1(s, tenor: 120, first: "2046-06"));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("tenorBulan", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Create_PribadiRepaymentFarOutside_400()
    {
        var s = await NewSetupAsync();

        var response = await s.Client.PostAsync("/api/loans", new
        {
            tipe = "pribadi", nama = "x", cair = 1_000_000, bulanCair = "2026-12", totalKembali = 1_200_000,
            jadwalKembali = new[] { new { bulan = "2207-01", nominal = 1_200_000 } },
            platformCairId = s.Cair, platformCicilanId = s.Cicilan, status = "aktif",
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").EnumerateObject().Select(e => e.Name).Should().Contain("jadwalKembali[0].bulan");
    }

    [Fact]
    public async Task Update_MonthFarOutsideWindow_400_LoanUntouched()
    {
        var s = await NewSetupAsync();
        var id = await CreateAsync(s, Loan1(s));

        var response = await s.Client.PutAsync($"/api/loans/{id}", Loan1(s, first: "2207-01"));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await CellsAsync(s.Client, s.Cicilan)).Should().HaveCount(12);
    }
}

public sealed record ProvisionProbe(Guid[] CancelIds, Guid Cair, Guid Cicilan);

// Exercises ILoanProvisioning the way BE-4's scenario "apply" will: cancel + create inside one transaction.
public sealed class ProvisioningProbeModule : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapPost(
            "/api/test/provision",
            async (ProvisionProbe probe, Planner.Application.Abstractions.IAppDbContext db, ILoanProvisioning provisioning, CancellationToken ct) =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await provisioning.CancelAsync(probe.CancelIds, ct);
                var id = await provisioning.CreateActiveAsync(
                    new ResolvedLoan(
                        "Dari skenario", LoanTipe.Institusi, 1_000_000, 1_000_000, new YearMonth(2026, 12), 1_000_000, 2,
                        new YearMonth(2027, 1), null, null, probe.Cair, probe.Cicilan),
                    ct);
                await tx.CommitAsync(ct);
                return Results.Ok(new { id });
            });
}
