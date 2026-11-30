using Microsoft.Extensions.DependencyInjection;
using Planner.Application.Abstractions;
using Planner.Application.Calculation;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Infrastructure.Persistence;

namespace Planner.IntegrationTests;

public sealed class CashflowInputLoaderTests : IClassFixture<ApiFixture>
{
    private static readonly YearMonth Dec = new(2026, 12);
    private readonly ApiFactory _factory;

    public CashflowInputLoaderTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    [Fact]
    public async Task Load_ReturnsOnlyOwnData_IncludesArchived_SumsDuplicates_SkipsBeforeStart()
    {
        var (userId, _) = await _factory.CreateUserAsync();
        var (otherId, _) = await _factory.CreateUserAsync();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mine = (paylater: NewPlatform(userId, "Paylater A", Jenis.CicilanUtang, true), kartu: NewPlatform(userId, "Kartu Kredit B", Jenis.CicilanUtang, false));
        var theirs = NewPlatform(otherId, "Punya orang", Jenis.CicilanUtang, true);
        db.Platforms.AddRange(mine.paylater, mine.kartu, theirs);
        db.Settings.Add(new UserSettings
        {
            UserId = userId, SaldoAwal = 900_000, TanggalSaldoAwal = new DateOnly(2026, 11, 30), BulanMulaiRencana = Dec,
            TargetTabunganPerBulan = 2_000_000, BufferMinimum = 400_000,
        });
        db.PlanItems.AddRange(
            new PlanItem { UserId = userId, PlatformId = mine.paylater.Id, Bulan = Dec, Nominal = 2_450_000 },
            new PlanItem { UserId = userId, PlatformId = mine.kartu.Id, Bulan = Dec, Nominal = 1_000_000 },
            new PlanItem { UserId = otherId, PlatformId = theirs.Id, Bulan = Dec, Nominal = 999 });
        db.Transactions.AddRange(
            NewTransaction(userId, mine.paylater.Id, Dec, 1_000_000),
            NewTransaction(userId, mine.paylater.Id, Dec, 1_000_000),
            NewTransaction(userId, mine.paylater.Id, new YearMonth(2026, 11), 777),
            NewTransaction(otherId, theirs.Id, Dec, 555));
        db.BillAdjustments.Add(new BillAdjustment { UserId = userId, PlatformId = mine.paylater.Id, Bulan = Dec, CreatedAt = TestClock.Start });
        await db.SaveChangesAsync();

        var runAs = scope.ServiceProvider.GetRequiredService<IUserContextOverride>();
        using var _ = runAs.RunAs(userId);
        var loader = scope.ServiceProvider.GetRequiredService<CashflowInputLoader>();
        var (input, platforms) = await loader.LoadAsync(CashflowMode.Proyeksi, new YearMonth(2028, 1), CancellationToken.None);

        input.Mode.Should().Be(CashflowMode.Proyeksi);
        input.RequestedEnd.Should().Be(new YearMonth(2028, 1));
        input.CurrentMonth.Should().Be(Dec);
        input.SaldoAwal.Should().Be(900_000);
        input.BufferMinimum.Should().Be(400_000);
        platforms.Select(p => p.Name).Should().BeEquivalentTo("Paylater A", "Kartu Kredit B");
        platforms.Single(p => p.Name == "Kartu Kredit B").IsActive.Should().BeFalse();
        input.Platforms.Select(p => p.Id).Should().BeEquivalentTo([mine.paylater.Id, mine.kartu.Id]);
        input.Plans.Select(p => (p.PlatformId, p.Nominal)).Should().BeEquivalentTo(
            [(mine.paylater.Id, 2_450_000L), (mine.kartu.Id, 1_000_000L)]);
        input.Actuals.Should().Equal(new MonthAmount(mine.paylater.Id, Dec, 2_000_000));
        input.PaidAdjustments.Should().BeEquivalentTo([(mine.paylater.Id, Dec)]);

        var dec = CashflowEngine.Compute(input).Months[0];
        dec.Keluar.Should().Be(2_000_000 + 1_000_000);
    }

    [Fact]
    public async Task Load_WithoutSettings_UsesDefaults()
    {
        var (userId, _) = await _factory.CreateUserAsync();
        using var scope = _factory.Services.CreateScope();
        var runAs = scope.ServiceProvider.GetRequiredService<IUserContextOverride>();
        using var _ = runAs.RunAs(userId);
        var loader = scope.ServiceProvider.GetRequiredService<CashflowInputLoader>();

        var (input, platforms) = await loader.LoadAsync(CashflowMode.Rencana, null, CancellationToken.None);

        platforms.Should().BeEmpty();
        input.StartMonth.Should().Be(Dec);
        input.SaldoAwal.Should().Be(0);
        input.TargetTabungan.Should().Be(UserSettings.DefaultTargetTabungan);
        input.BufferMinimum.Should().Be(UserSettings.DefaultBufferMinimum);
    }

    private static Platform NewPlatform(Guid userId, string name, Jenis jenis, bool active) => new()
    {
        UserId = userId,
        Name = name,
        NameNormalized = name.ToLowerInvariant(),
        Jenis = jenis,
        IsActive = active,
        CreatedAt = TestClock.Start,
        UpdatedAt = TestClock.Start,
    };

    private static Transaction NewTransaction(Guid userId, Guid platformId, YearMonth bulan, long nominal) => new()
    {
        UserId = userId,
        PlatformId = platformId,
        Tanggal = bulan.FirstDay,
        BulanAnggaran = bulan,
        Nominal = nominal,
        CreatedAt = TestClock.Start,
        UpdatedAt = TestClock.Start,
    };
}
