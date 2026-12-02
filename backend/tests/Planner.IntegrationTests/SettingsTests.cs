using System.Net;
using System.Text.Json;

namespace Planner.IntegrationTests;

public sealed class SettingsTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public SettingsTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static object ValidBody() => new
    {
        saldoAwal = 900_000,
        tanggalSaldoAwal = "2026-11-30",
        bulanMulaiRencana = "2026-12",
        gajiDefault = 9_100_000,
        tanggalBatasGaji = 25,
        targetTabunganPerBulan = 2_000_000,
        bufferMinimum = 400_000,
    };

    [Fact]
    public async Task Get_WithoutRow_ReturnsDefaults_AndDoesNotPersist()
    {
        var client = await _factory.LoggedInClientAsync();

        var response = await client.GetAsync("/api/settings");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("saldoAwal").GetInt64().Should().Be(0);
        body.GetProperty("gajiDefault").GetInt64().Should().Be(0);
        body.GetProperty("targetTabunganPerBulan").GetInt64().Should().Be(3_000_000);
        body.GetProperty("bufferMinimum").GetInt64().Should().Be(500_000);
        body.GetProperty("tanggalBatasGaji").GetInt32().Should().Be(25);
        body.GetProperty("bulanMulaiRencana").GetString().Should().Be("2026-12");
        body.GetProperty("tanggalSaldoAwal").GetString().Should().Be("2026-12-01");
        body.GetProperty("timezone").GetString().Should().Be("Asia/Jakarta");
        body.GetProperty("mataUang").GetString().Should().Be("IDR");
        var userId = (await (await client.GetAsync("/api/auth/me")).ReadJsonAsync()).GetProperty("user").GetProperty("id").GetGuid();
        (await _factory.QueryAsync("select count(*) as n from settings where user_id = @id", ("id", userId))).Single()["n"].Should().Be(0L);
    }

    [Fact]
    public async Task Put_Valid_RoundTrips()
    {
        var client = await _factory.LoggedInClientAsync();

        var put = await client.PutAsync("/api/settings", ValidBody());

        put.StatusCode.Should().Be(HttpStatusCode.OK);
        var expected = """
            {"saldoAwal":900000,"tanggalSaldoAwal":"2026-11-30","bulanMulaiRencana":"2026-12","gajiDefault":9100000,
             "tanggalBatasGaji":25,"targetTabunganPerBulan":2000000,"bufferMinimum":400000,"timezone":"Asia/Jakarta","mataUang":"IDR","saldoAwalTabungan":0}
            """;
        var putBody = await put.ReadJsonAsync();
        JsonSerializer.Serialize(putBody).Should().Be(JsonSerializer.Serialize(JsonDocument.Parse(expected).RootElement));
        var get = await (await client.GetAsync("/api/settings")).ReadJsonAsync();
        JsonSerializer.Serialize(get).Should().Be(JsonSerializer.Serialize(putBody));
    }

    [Fact]
    public async Task Put_Twice_UpdatesSameRow_NegativeSaldoAllowed_ReadOnlyFieldsIgnored()
    {
        var client = await _factory.LoggedInClientAsync();
        await client.PutAsync("/api/settings", ValidBody());

        var response = await client.PutAsync("/api/settings", new
        {
            saldoAwal = -250_000,
            tanggalSaldoAwal = "2026-11-30",
            bulanMulaiRencana = "2027-01",
            gajiDefault = 0,
            tanggalBatasGaji = 28,
            targetTabunganPerBulan = 0,
            bufferMinimum = 0,
            timezone = "UTC",
            mataUang = "USD",
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("saldoAwal").GetInt64().Should().Be(-250_000);
        body.GetProperty("bulanMulaiRencana").GetString().Should().Be("2027-01");
        body.GetProperty("timezone").GetString().Should().Be("Asia/Jakarta");
        body.GetProperty("mataUang").GetString().Should().Be("IDR");
    }

    [Theory]
    [InlineData(29)]
    [InlineData(0)]
    public async Task Put_TanggalBatasGajiOutOfRange_400_FieldError(int day)
    {
        var client = await _factory.LoggedInClientAsync();

        var response = await client.PutAsync("/api/settings", new
        {
            saldoAwal = 0,
            tanggalSaldoAwal = "2026-11-30",
            bulanMulaiRencana = "2026-12",
            gajiDefault = 0,
            tanggalBatasGaji = day,
            targetTabunganPerBulan = 0,
            bufferMinimum = 0,
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        errors.GetProperty("tanggalBatasGaji")[0].GetString().Should().Be("Tanggal batas gaji harus antara 1 dan 28.");
    }

    [Fact]
    public async Task Put_MissingAndOutOfRangeAmounts_400_FieldErrors()
    {
        var client = await _factory.LoggedInClientAsync();

        var response = await client.PutAsync("/api/settings", new
        {
            saldoAwal = 0,
            tanggalSaldoAwal = "2026-11-30",
            bulanMulaiRencana = "2026-12",
            tanggalBatasGaji = 25,
            targetTabunganPerBulan = -1,
            bufferMinimum = 1_000_000_000_001,
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        errors.TryGetProperty("gajiDefault", out _).Should().BeTrue();
        errors.TryGetProperty("targetTabunganPerBulan", out _).Should().BeTrue();
        errors.TryGetProperty("bufferMinimum", out _).Should().BeTrue();
    }

    [Theory]
    [InlineData("2026-13")]
    [InlineData("2026-1")]
    [InlineData("Desember 2026")]
    public async Task Put_BadMonthFormat_400(string bulan)
    {
        var client = await _factory.LoggedInClientAsync();

        var response = await client.PutAsync("/api/settings", new
        {
            saldoAwal = 0,
            tanggalSaldoAwal = "2026-11-30",
            bulanMulaiRencana = bulan,
            gajiDefault = 0,
            tanggalBatasGaji = 25,
            targetTabunganPerBulan = 0,
            bufferMinimum = 0,
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Put_InvalidDate_400()
    {
        var client = await _factory.LoggedInClientAsync();

        var response = await client.PutAsync("/api/settings", new
        {
            saldoAwal = 0,
            tanggalSaldoAwal = "2026-02-30",
            bulanMulaiRencana = "2026-12",
            gajiDefault = 0,
            tanggalBatasGaji = 25,
            targetTabunganPerBulan = 0,
            bufferMinimum = 0,
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Unauthenticated_Put_401()
    {
        var response = await _factory.CreateClient().PutAsync("/api/settings", ValidBody());

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Put_StartMonthOutsideAllowedWindow_400()
    {
        var client = await _factory.LoggedInClientAsync();
        var body = new
        {
            saldoAwal = 0, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "1900-01", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0,
        };

        var response = await client.PutAsync("/api/settings", body);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("bulanMulaiRencana", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Put_MovingStartMonthPastExistingData_IsAllowed_AndReadsStayUp()
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        await client.PutCellAsync(kos, "2026-12", 1_000_000);
        var cicilan = await client.CreatePlatformAsync("Cicilan", "cicilan_utang");
        await client.PutCellAsync(cicilan, "2046-12", 1_000_000);

        foreach (var start in new[] { "2016-12", "2046-12" })
        {
            var put = await client.PutAsync("/api/settings", new
            {
                saldoAwal = 0, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = start, gajiDefault = 0,
                tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0,
            });

            put.StatusCode.Should().Be(HttpStatusCode.OK);
            foreach (var path in new[] { "/api/dashboard", "/api/summary", "/api/summary?mode=rencana", "/api/plans/grid", "/api/export/workbook.xlsx" })
            {
                (await client.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.OK, $"{path} with start {start}");
            }
        }
    }

    [Fact]
    public async Task SaldoAwalTabungan_DefaultAndUpdate()
    {
        var client = await _factory.LoggedInClientAsync();
        (await (await client.GetAsync("/api/settings")).ReadJsonAsync()).GetProperty("saldoAwalTabungan").GetInt64().Should().Be(0);

        var body = new
        {
            saldoAwal = 900_000, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "2026-12", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0, saldoAwalTabungan = 2_000_000,
        };
        (await client.PutAsync("/api/settings", body)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await (await client.GetAsync("/api/settings")).ReadJsonAsync()).GetProperty("saldoAwalTabungan").GetInt64().Should().Be(2_000_000);

        (await client.PutAsync("/api/settings", ValidBody())).StatusCode.Should().Be(HttpStatusCode.OK);
        (await (await client.GetAsync("/api/settings")).ReadJsonAsync()).GetProperty("saldoAwalTabungan").GetInt64().Should().Be(2_000_000);

        (await client.PostAsync("/api/savings/entries", new { tanggal = "2026-12-01", tipe = "tarik", nominal = 1_500_000 }))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        var tooLow = await client.PutAsync("/api/settings", body with { saldoAwalTabungan = 1_000_000 });
        await tooLow.AssertProblemAsync(HttpStatusCode.Conflict, "SAVINGS_BALANCE_NEGATIVE");
        (await tooLow.ReadJsonAsync()).GetProperty("detail").GetString()
            .Should().Be("Saldo awal tabungan terlalu kecil: saldo tabungan akan minus pada 1 Des 2026.");

        var invalid = await client.PutAsync("/api/settings", body with { saldoAwalTabungan = -1 });
        await invalid.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }
}
