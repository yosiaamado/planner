using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Infrastructure.Persistence;

namespace Planner.IntegrationTests;

public sealed class UserScopingTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public UserScopingTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    [Fact]
    public async Task SecondUser_CannotReadOrRevokeFirstUsersData()
    {
        var first = await _factory.LoggedInClientAsync();
        var second = await _factory.LoggedInClientAsync();
        await first.PutAsync("/api/settings", new
        {
            saldoAwal = 777_000,
            tanggalSaldoAwal = "2026-11-30",
            bulanMulaiRencana = "2026-12",
            gajiDefault = 9_000_000,
            tanggalBatasGaji = 20,
            targetTabunganPerBulan = 1,
            bufferMinimum = 2,
        });
        var firstSessionId = (await (await first.GetAsync("/api/sessions")).ReadJsonAsync())[0].GetProperty("id").GetGuid();

        var secondSettings = await (await second.GetAsync("/api/settings")).ReadJsonAsync();
        secondSettings.GetProperty("saldoAwal").GetInt64().Should().Be(0);
        secondSettings.GetProperty("tanggalBatasGaji").GetInt32().Should().Be(25);

        var secondSessions = await (await second.GetAsync("/api/sessions")).ReadJsonAsync();
        secondSessions.EnumerateArray().Select(s => s.GetProperty("id").GetGuid()).Should().NotContain(firstSessionId);

        (await second.DeleteAsync($"/api/sessions/{firstSessionId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await first.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        await second.PutAsync("/api/settings", new
        {
            saldoAwal = 1,
            tanggalSaldoAwal = "2026-11-30",
            bulanMulaiRencana = "2026-12",
            gajiDefault = 1,
            tanggalBatasGaji = 1,
            targetTabunganPerBulan = 1,
            bufferMinimum = 1,
        });
        (await (await first.GetAsync("/api/settings")).ReadJsonAsync()).GetProperty("saldoAwal").GetInt64().Should().Be(777_000);

        var me = await (await second.GetAsync("/api/auth/me")).ReadJsonAsync();
        me.GetProperty("sessionId").GetGuid().Should().NotBe(firstSessionId);
    }

    [Fact]
    public async Task LogoutAll_DoesNotTouchOtherUsersSessions()
    {
        var first = await _factory.LoggedInClientAsync();
        var second = await _factory.LoggedInClientAsync();

        await first.PostAsync("/api/auth/logout-all");

        (await second.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DbContext_WithoutUserContext_FailsClosed_AndRunAsScopesToOneUser()
    {
        var (firstId, _) = await _factory.CreateUserAsync();
        var (secondId, _) = await _factory.CreateUserAsync();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (id, saldo) in new[] { (firstId, 111L), (secondId, 222L) })
        {
            db.Settings.Add(new UserSettings { UserId = id, SaldoAwal = saldo, TanggalSaldoAwal = new DateOnly(2026, 11, 30), BulanMulaiRencana = new YearMonth(2026, 12) });
        }

        await db.SaveChangesAsync();

        (await db.Settings.CountAsync()).Should().Be(0);

        var runAs = scope.ServiceProvider.GetRequiredService<IUserContextOverride>();
        using (runAs.RunAs(firstId))
        {
            (await db.Settings.Select(s => s.SaldoAwal).ToListAsync()).Should().Equal(111L);
            using (runAs.RunAs(secondId))
            {
                (await db.Settings.Select(s => s.SaldoAwal).ToListAsync()).Should().Equal(222L);
            }

            (await db.Settings.Select(s => s.SaldoAwal).ToListAsync()).Should().Equal(111L);
        }

        (await db.Settings.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task PlanChecksAndSavings_AreUserScoped()
    {
        var first = await _factory.LoggedInClientAsync();
        var second = await _factory.LoggedInClientAsync();
        var platform = await first.CreatePlatformAsync("Kredivo", "cicilan_utang");
        await first.PutCellAsync(platform, "2026-12", 1_000_000);
        (await first.PostAsync("/api/plans/checks", new { platformId = platform, bulan = "2026-12" })).StatusCode.Should().Be(HttpStatusCode.Created);
        var entry = await (await first.PostAsync("/api/savings/entries", new { tanggal = "2026-12-01", tipe = "setor", nominal = 500_000 })).ReadJsonAsync();
        var entryId = entry.GetProperty("id").GetGuid();

        (await second.DeleteAsync($"/api/plans/checks?platformId={platform}&bulan=2026-12")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await second.PostAsync("/api/plans/checks", new { platformId = platform, bulan = "2026-12" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await second.DeleteAsync($"/api/savings/entries/{entryId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var ledger = await (await second.GetAsync("/api/savings")).ReadJsonAsync();
        ledger.GetProperty("entries").GetArrayLength().Should().Be(0);
        ledger.GetProperty("saldo").GetInt64().Should().Be(0);
        var grid = await (await second.GetAsync("/api/plans/grid?from=2026-12&to=2026-12")).ReadJsonAsync();
        grid.GetProperty("groups").EnumerateArray().SelectMany(g => g.GetProperty("platforms").EnumerateArray()).Should().BeEmpty();
        (await first.GetAsync("/api/savings")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await (await first.GetAsync("/api/savings")).ReadJsonAsync()).GetProperty("entries").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task LivingCost_IgnoresOtherUsersDailyTransactions()
    {
        var first = await _factory.LoggedInClientAsync();
        var second = await _factory.LoggedInClientAsync();
        (await first.PutAsync("/api/settings", new
        {
            saldoAwal = 0, tanggalSaldoAwal = "2026-12-01", bulanMulaiRencana = "2026-12", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0,
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        var daily = await first.CreatePlatformAsync("Biaya hidup", "pengeluaran_rutin");
        var firstId = await first.UserIdAsync();
        await _factory.WithDbAsync(firstId, async db =>
        {
            (await db.Settings.SingleAsync()).DailyExpensePlatformId = daily;
            await db.SaveChangesAsync();
            return 0;
        });
        (await first.PostTransactionAsync(daily, "2026-12-01", 40_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var other = await (await second.GetAsync("/api/living-cost")).ReadJsonAsync();

        other.GetProperty("dailyPlatformId").ValueKind.Should().Be(JsonValueKind.Null);
        var own = await (await first.GetAsync("/api/living-cost")).ReadJsonAsync();
        own.GetProperty("pacing").GetProperty("terpakai").GetInt64().Should().Be(40_000);
    }
}
