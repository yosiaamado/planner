using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Infrastructure.Persistence;

namespace Planner.IntegrationTests;

public sealed class PlatformArchiveTests : IClassFixture<ApiFixture>
{
    private static readonly DateTimeOffset Today = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7));
    private readonly ApiFactory _factory;

    public PlatformArchiveTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(Today);
    }

    private sealed record Seeded(TestClient Client, Guid UserId, Guid Platform);

    private async Task<Seeded> SeedAsync()
    {
        _factory.Clock.Set(Today);
        var client = await _factory.LoggedInClientAsync();
        (await client.PutAsync("/api/settings", new
        {
            saldoAwal = 5_000_000, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "2026-11", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0,
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        var platform = await client.CreatePlatformAsync("Langganan", "pengeluaran_rutin");
        return new Seeded(client, await client.UserIdAsync(), platform);
    }

    private static Task<HttpResponseMessage> ArchiveAsync(TestClient client, Guid id) => client.PostAsync($"/api/platforms/{id}/archive");

    private Task<List<string>> PlanMonthsAsync(Guid userId, Guid platformId) =>
        _factory.WithDbAsync(userId, async db =>
            (await db.PlanItems.AsNoTracking().Where(i => i.PlatformId == platformId).OrderBy(i => i.Bulan).ToListAsync())
                .Select(i => i.Bulan.ToString()).ToList());

    private static async Task<JsonElement> GridAsync(TestClient client) =>
        await (await client.GetAsync("/api/plans/grid?from=2026-11&to=2027-02")).ReadJsonAsync();

    private static async Task SeedPlansAsync(Seeded s)
    {
        await s.Client.PutCellAsync(s.Platform, "2026-11", 100_000);
        await s.Client.PutCellAsync(s.Platform, "2026-12", 100_000);
        await s.Client.PutCellAsync(s.Platform, "2027-01", 100_000);
    }

    [Fact]
    public async Task Archive_DeletesCurrentAndFutureWithoutRealisasi()
    {
        var s = await SeedAsync();
        await SeedPlansAsync(s);

        (await ArchiveAsync(s.Client, s.Platform)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await PlanMonthsAsync(s.UserId, s.Platform)).Should().Equal("2026-11");
    }

    [Fact]
    public async Task Archive_CurrentMonthWithOnlyPlanCheck_RemovesPlanAndCheck()
    {
        var s = await SeedAsync();
        await SeedPlansAsync(s);
        (await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Platform, bulan = "2026-12" })).StatusCode
            .Should().Be(HttpStatusCode.Created);
        await _factory.WithDbAsync(s.UserId, async db =>
        {
            db.Transactions.RemoveRange(await db.Transactions.Where(t => t.PlatformId == s.Platform).ToListAsync());
            await db.SaveChangesAsync();
            return 0;
        });

        (await ArchiveAsync(s.Client, s.Platform)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await PlanMonthsAsync(s.UserId, s.Platform)).Should().Equal("2026-11");
        (await _factory.WithDbAsync(s.UserId, db => db.PlanChecks.CountAsync(c => c.PlatformId == s.Platform && c.Bulan == YearMonth.Parse("2026-12"))))
            .Should().Be(0);
    }

    [Fact]
    public async Task Archive_KeepsMonthWithRealisasi()
    {
        var s = await SeedAsync();
        await SeedPlansAsync(s);
        (await s.Client.PostTransactionAsync(s.Platform, "2026-12-05", 40_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        (await ArchiveAsync(s.Client, s.Platform)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await PlanMonthsAsync(s.UserId, s.Platform)).Should().Equal("2026-11", "2026-12");
    }

    [Fact]
    public async Task Archive_RejectsWhenLoanItemsAhead()
    {
        var s = await SeedAsync();
        await SeedPlansAsync(s);
        var cair = await s.Client.CreatePlatformAsync("Cair", "pemasukan_tambahan");
        await _factory.InsertLoanWithPlanItemAsync(s.UserId, cair, s.Platform, new YearMonth(2027, 2), 500_000);

        await (await ArchiveAsync(s.Client, s.Platform)).AssertProblemAsync(HttpStatusCode.Conflict, "PLATFORM_IN_USE");

        (await PlanMonthsAsync(s.UserId, s.Platform)).Should().Equal("2026-11", "2026-12", "2027-01", "2027-02");
        var list = await (await s.Client.GetAsync("/api/platforms?includeArchived=true")).ReadJsonAsync();
        list.EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == s.Platform).GetProperty("isActive").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Archive_ReachesOnlyOwnPlatform()
    {
        var s = await SeedAsync();
        var other = await _factory.LoggedInClientAsync();
        await (await ArchiveAsync(other, s.Platform)).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Grid_HidesArchivedRows()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Platform, "2026-12", 100_000);
        (await s.Client.PostTransactionAsync(s.Platform, "2026-12-05", 40_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        var before = await GridAsync(s.Client);

        (await ArchiveAsync(s.Client, s.Platform)).StatusCode.Should().Be(HttpStatusCode.OK);

        var after = await GridAsync(s.Client);
        after.GetProperty("groups").EnumerateArray()
            .SelectMany(g => g.GetProperty("platforms").EnumerateArray())
            .Should().NotContain(p => p.GetProperty("platformId").GetGuid() == s.Platform);
        (await PlanMonthsAsync(s.UserId, s.Platform)).Should().Equal("2026-12");
        KeluarDecember(after).Should().Be(KeluarDecember(before)).And.BeGreaterThan(0);
    }

    private static long KeluarDecember(JsonElement grid) =>
        grid.GetProperty("summary").EnumerateArray().Single(r => r.GetProperty("bulan").GetString() == "2026-12")
            .GetProperty("keluar").GetInt64();

    [Fact]
    public async Task Unarchive_DoesNotRestorePlans()
    {
        var s = await SeedAsync();
        await SeedPlansAsync(s);
        (await ArchiveAsync(s.Client, s.Platform)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await s.Client.PostAsync($"/api/platforms/{s.Platform}/unarchive")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await PlanMonthsAsync(s.UserId, s.Platform)).Should().Equal("2026-11");
    }

    [Fact]
    public async Task CleanupSql_RemovesLegacyArchivedPlans()
    {
        var s = await SeedAsync();
        var activeOwner = await _factory.LoggedInClientAsync();
        var activePlatform = await activeOwner.CreatePlatformAsync("Aktif", "pengeluaran_rutin");
        var activeUser = await activeOwner.UserIdAsync();
        var cair = await s.Client.CreatePlatformAsync("Cair", "pemasukan_tambahan");

        var jakarta = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jakarta"));
        var current = new YearMonth(jakarta.Year, jakarta.Month);
        var months = new[] { current.AddMonths(-1), current, current.AddMonths(1) };
        var loanMonth = current.AddMonths(2);

        await _factory.InsertLoanWithPlanItemAsync(s.UserId, cair, s.Platform, loanMonth, 500_000);
        await _factory.WithDbAsync(s.UserId, async db =>
        {
            foreach (var m in months)
            {
                db.PlanItems.Add(new PlanItem { UserId = s.UserId, PlatformId = s.Platform, Bulan = m, Nominal = 100_000 });
            }

            db.Transactions.Add(new Transaction
            {
                UserId = s.UserId, PlatformId = s.Platform, Tanggal = new DateOnly(current.Year, current.Month, 1), BulanAnggaran = current,
                Nominal = 40_000, CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
            });
            db.PlanChecks.Add(new PlanCheck { UserId = s.UserId, PlatformId = s.Platform, Bulan = current.AddMonths(1), CreatedAt = TestClock.Start });
            db.PlanChecks.Add(new PlanCheck { UserId = s.UserId, PlatformId = null, Bulan = current.AddMonths(1), CreatedAt = TestClock.Start });
            (await db.Platforms.SingleAsync(p => p.Id == s.Platform)).IsActive = false;
            await db.SaveChangesAsync();
            return 0;
        });
        await _factory.WithDbAsync(activeUser, async db =>
        {
            db.PlanItems.Add(new PlanItem { UserId = activeUser, PlatformId = activePlatform, Bulan = current, Nominal = 100_000 });
            db.PlanItems.Add(new PlanItem { UserId = activeUser, PlatformId = activePlatform, Bulan = current.AddMonths(1), Nominal = 100_000 });
            db.PlanChecks.Add(new PlanCheck { UserId = activeUser, PlatformId = activePlatform, Bulan = current.AddMonths(1), CreatedAt = TestClock.Start });
            await db.SaveChangesAsync();
            return 0;
        });

        await _factory.WithDbAsync(s.UserId, db => db.Database.ExecuteSqlRawAsync(ArchivedPlanCleanupSql.Sql));

        (await PlanMonthsAsync(s.UserId, s.Platform)).Should().Equal(
            months[0].ToString(), months[1].ToString(), loanMonth.ToString());
        (await PlanMonthsAsync(activeUser, activePlatform)).Should().Equal(current.ToString(), current.AddMonths(1).ToString());
        var ownChecks = await _factory.WithDbAsync(s.UserId, db => db.PlanChecks.AsNoTracking().Select(c => c.PlatformId).ToListAsync());
        ownChecks.Should().ContainSingle().Which.Should().BeNull();
        (await _factory.WithDbAsync(activeUser, db => db.PlanChecks.AsNoTracking().CountAsync())).Should().Be(1);
    }
}
