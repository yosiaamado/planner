using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Infrastructure.Persistence;

namespace Planner.IntegrationTests;

public sealed class SchemaTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public SchemaTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static Platform NewPlatform(Guid userId, string name, Jenis jenis) => new()
    {
        UserId = userId, Name = name, NameNormalized = name.ToLowerInvariant(), Jenis = jenis, Aliases = ["a", "b"],
        CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
    };

    private async Task<(AppDbContext Db, IDisposable Scope, Guid UserId)> OpenAsync()
    {
        var (userId, _) = await _factory.CreateUserAsync();
        var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var run = scope.ServiceProvider.GetRequiredService<IUserContextOverride>().RunAs(userId);
        return (db, new Composite(scope, run), userId);
    }

    [Fact]
    public async Task AllEntities_RoundTrip_IncludingJsonbMonthsAndEnums()
    {
        var (db, scope, userId) = await OpenAsync();
        using var _ = scope;
        var cair = NewPlatform(userId, "Pinjam", Jenis.PemasukanTambahan);
        var cicilan = NewPlatform(userId, "Bayar", Jenis.CicilanUtang);
        var loan = new Loan
        {
            UserId = userId, Nama = "Ke teman", Tipe = LoanTipe.Pribadi, Status = LoanStatus.Aktif, Cair = 3_000_000,
            BulanCair = new YearMonth(2026, 12), TotalKembali = 4_000_000,
            JadwalKembali = [new LoanRepayment(new YearMonth(2027, 2), 4_000_000)],
            PlatformCairId = cair.Id, PlatformCicilanId = cicilan.Id, CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
        };
        var month = new LegacyMonth { UserId = userId, Bulan = new YearMonth(2024, 9), Status = "lunas", TotalCicilan = 2_100_000 };
        month.Items.Add(new LegacyItem { UserId = userId, PlatformId = cicilan.Id, Nominal = 2_100_000 });
        db.AddRange(
            cair, cicilan, loan, month,
            new PlanItem { UserId = userId, PlatformId = cicilan.Id, Bulan = new YearMonth(2027, 2), Nominal = 4_000_000, LoanId = loan.Id },
            new Transaction { UserId = userId, Tanggal = new DateOnly(2026, 12, 28), BulanAnggaran = new YearMonth(2027, 1), PlatformId = cicilan.Id, Nominal = 1, CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start },
            new BillAdjustment { UserId = userId, PlatformId = cicilan.Id, Bulan = new YearMonth(2026, 12), CreatedAt = TestClock.Start },
            new Scenario { UserId = userId, Nama = "Tanpa THR", Input = """{"excludePlatformIds":[]}""", HasilRingkas = """{"bulanMinus":4}""", CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var loaded = await db.Loans.SingleAsync();
        loaded.Tipe.Should().Be(LoanTipe.Pribadi);
        loaded.Status.Should().Be(LoanStatus.Aktif);
        loaded.BulanCair.Should().Be(new YearMonth(2026, 12));
        loaded.BulanCicilanPertama.Should().BeNull();
        loaded.JadwalKembali.Should().Equal(new LoanRepayment(new YearMonth(2027, 2), 4_000_000));
        (await db.Platforms.SingleAsync(p => p.Name == "Pinjam")).Aliases.Should().Equal("a", "b");
        (await db.Platforms.SingleAsync(p => p.Name == "Pinjam")).Jenis.Should().Be(Jenis.PemasukanTambahan);
        (await db.Scenarios.SingleAsync()).HasilRingkas.Should().Contain("bulanMinus");
        (await db.LegacyMonths.Include(m => m.Items).SingleAsync()).Items.Should().ContainSingle();

        var stored = (await _factory.QueryAsync(
            "select jenis, bulan_cair from platforms p, loans l where p.id = l.platform_cair_id and l.id = @id", ("id", loan.Id))).Single();
        stored["jenis"].Should().Be("pemasukan_tambahan");
        stored["bulan_cair"].Should().Be(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public async Task PlanItems_ManualAndLoanCoexist_ButDuplicatesAreRejected_AndLoanDeleteCascadesOnlyItsItems()
    {
        var (db, scope, userId) = await OpenAsync();
        using var _ = scope;
        var cair = NewPlatform(userId, "Pinjam", Jenis.PemasukanTambahan);
        var cicilan = NewPlatform(userId, "Bayar", Jenis.CicilanUtang);
        var loan = new Loan
        {
            UserId = userId, Nama = "L", Tipe = LoanTipe.Institusi, Status = LoanStatus.Aktif, Pokok = 10, Cair = 9,
            BulanCair = new YearMonth(2026, 12), PlatformCairId = cair.Id, PlatformCicilanId = cicilan.Id,
            CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
        };
        var jan = new YearMonth(2027, 1);
        db.AddRange(
            cair, cicilan, loan,
            new PlanItem { UserId = userId, PlatformId = cicilan.Id, Bulan = jan, Nominal = 100_000 },
            new PlanItem { UserId = userId, PlatformId = cicilan.Id, Bulan = jan, Nominal = 2_250_000, LoanId = loan.Id });
        await db.SaveChangesAsync();

        db.PlanItems.Add(new PlanItem { UserId = userId, PlatformId = cicilan.Id, Bulan = jan, Nominal = 5 });
        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
        db.ChangeTracker.Clear();

        db.PlanItems.Add(new PlanItem { UserId = userId, PlatformId = cicilan.Id, Bulan = jan, Nominal = 7, LoanId = loan.Id });
        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
        db.ChangeTracker.Clear();

        db.PlanItems.Add(new PlanItem { UserId = userId, PlatformId = cair.Id, Bulan = jan, Nominal = 0 });
        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
        db.ChangeTracker.Clear();

        await db.Loans.Where(l => l.Id == loan.Id).ExecuteDeleteAsync();

        (await db.PlanItems.Select(p => p.Nominal).ToListAsync()).Should().Equal(100_000L);
    }

    [Fact]
    public async Task Platform_NameUniquePerUser_ButNotAcrossUsers()
    {
        var (db, scope, userId) = await OpenAsync();
        using var _ = scope;
        db.Platforms.Add(NewPlatform(userId, "Paylater A", Jenis.CicilanUtang));
        await db.SaveChangesAsync();

        db.Platforms.Add(NewPlatform(userId, "Paylater A", Jenis.CicilanUtang));
        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();

        var (otherDb, otherScope, otherUserId) = await OpenAsync();
        using var __ = otherScope;
        otherDb.Platforms.Add(NewPlatform(otherUserId, "Paylater A", Jenis.CicilanUtang));
        await otherDb.SaveChangesAsync();
    }

    private sealed class Composite(params IDisposable[] items) : IDisposable
    {
        public void Dispose()
        {
            foreach (var item in items.Reverse())
            {
                item.Dispose();
            }
        }
    }
}
