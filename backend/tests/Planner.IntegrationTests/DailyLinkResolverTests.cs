using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Daily;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Infrastructure.Persistence;

namespace Planner.IntegrationTests;

public sealed class DailyLinkResolverTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyLinkResolverTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private sealed class FakeUser(Guid userId) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public Guid SessionId => Guid.Empty;

        public bool IsAuthenticated => true;
    }

    private async Task<T> RunAsync<T>(Guid userId, Func<AppDbContext, DailyLinkResolver, DailyCategoryDefaults, Task<T>> action) =>
        await _factory.WithDbAsync(userId, db => action(db, new DailyLinkResolver(db, _factory.Clock, new BudgetCycle(db, _factory.Clock)), new DailyCategoryDefaults(db, _factory.Clock, new FakeUser(userId))));

    private async Task<Guid> AddPlatformAsync(Guid userId, string name, Jenis jenis, int sortOrder, bool active = true)
    {
        var platform = new Platform
        {
            UserId = userId, Name = name, NameNormalized = name.ToLowerInvariant(), Jenis = jenis, SortOrder = sortOrder, IsActive = active,
            CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
        };
        await _factory.WithDbAsync(userId, async db =>
        {
            db.Platforms.Add(platform);
            await db.SaveChangesAsync();
            return 0;
        });
        return platform.Id;
    }

    [Fact]
    public async Task NoStoredLink_AutoPicksBiayaHidupAndPemasukanLain_NotPersisted()
    {
        var data = await BudgetSeedData.CreateAsync(_factory);

        var links = await RunAsync(data.UserId, (_, resolver, _) => resolver.GetAsync(CancellationToken.None));

        links.Expense.Should().Be(new DailyLinkInfo(data.PlatformIds["Biaya hidup"], "Biaya hidup", Jenis.PengeluaranRutin, false));
        links.Income.Should().Be(new DailyLinkInfo(data.PlatformIds["Pemasukan lain"], "Pemasukan lain", Jenis.PemasukanTambahan, false));
        var row = (await _factory.QueryAsync(
            "select daily_expense_platform_id e, daily_income_platform_id i from settings where user_id = @u", ("u", data.UserId))).Single();
        row["e"].Should().BeNull();
        row["i"].Should().BeNull();
        (await RunAsync(data.UserId, (_, resolver, _) => resolver.GetPersistedAsync(CancellationToken.None))).Should().Be((null, null));
    }

    [Fact]
    public async Task NoCandidate_ResolveForWrite_Throws_DAILY_PLATFORM_NOT_SET()
    {
        var (userId, _) = await _factory.CreateUserAsync();
        await AddPlatformAsync(userId, "Paylater A", Jenis.CicilanUtang, 1);
        await AddPlatformAsync(userId, "Biaya hidup", Jenis.PengeluaranRutin, 2, active: false);

        foreach (var kind in new[] { DailyKind.Expense, DailyKind.Income })
        {
            var act = () => RunAsync(userId, (_, resolver, _) => resolver.ResolveForWriteAsync(kind, CancellationToken.None));
            var thrown = (await act.Should().ThrowAsync<DomainException>()).Which;
            thrown.Code.Should().Be(ErrorCodes.DailyPlatformNotSet);
            thrown.Extensions["kind"].Should().Be(kind == DailyKind.Expense ? "expense" : "income");
        }

        (await RunAsync(userId, (_, resolver, _) => resolver.GetAsync(CancellationToken.None))).Should().Be(new DailyLinksResult(null, null));
    }

    [Fact]
    public async Task ResolveForWrite_PersistsAutoPickOnTrackedSettings_OnlyWhenCallerSaves_AndStoredLinkWins()
    {
        var data = await BudgetSeedData.CreateAsync(_factory);
        var other = await AddPlatformAsync(data.UserId, "Kebutuhan sehari", Jenis.PengeluaranRutin, 1);

        await RunAsync(data.UserId, async (db, resolver, _) =>
        {
            var picked = await resolver.ResolveForWriteAsync(DailyKind.Expense, CancellationToken.None);
            picked.Id.Should().Be(data.PlatformIds["Biaya hidup"]);
            return 0;
        });
        (await RunAsync(data.UserId, (_, resolver, _) => resolver.GetPersistedAsync(CancellationToken.None))).Should().Be((null, null));

        await RunAsync(data.UserId, async (db, resolver, _) =>
        {
            await resolver.ResolveForWriteAsync(DailyKind.Expense, CancellationToken.None);
            await db.SaveChangesAsync();
            return 0;
        });
        (await RunAsync(data.UserId, (_, resolver, _) => resolver.GetPersistedAsync(CancellationToken.None)))
            .Should().Be((data.PlatformIds["Biaya hidup"], null));

        await _factory.WithDbAsync(data.UserId, async db =>
        {
            (await db.Settings.SingleAsync()).DailyExpensePlatformId = other;
            await db.SaveChangesAsync();
            return 0;
        });
        var links = await RunAsync(data.UserId, (_, resolver, _) => resolver.GetAsync(CancellationToken.None));
        links.Expense.Should().Be(new DailyLinkInfo(other, "Kebutuhan sehari", Jenis.PengeluaranRutin, true));
        links.Income!.Persisted.Should().BeFalse();
        (await RunAsync(data.UserId, (_, resolver, _) => resolver.ResolveForWriteAsync(DailyKind.Expense, CancellationToken.None))).Id.Should().Be(other);
    }

    [Fact]
    public async Task AutoPick_FallsBackToFirstBySortOrder_IncomeThenPemasukan_AndWriteCreatesSettingsRow()
    {
        var (userId, _) = await _factory.CreateUserAsync();
        await AddPlatformAsync(userId, "Zeta", Jenis.PengeluaranRutin, 2);
        var first = await AddPlatformAsync(userId, "Kos", Jenis.PengeluaranRutin, 1);
        await AddPlatformAsync(userId, "Lama", Jenis.PengeluaranRutin, 0, active: false);
        var gaji = await AddPlatformAsync(userId, "Gaji", Jenis.Pemasukan, 1);

        var links = await RunAsync(userId, (_, resolver, _) => resolver.GetAsync(CancellationToken.None));
        links.Expense!.PlatformId.Should().Be(first);
        links.Income!.PlatformId.Should().Be(gaji);

        var tambahan = await AddPlatformAsync(userId, "THR", Jenis.PemasukanTambahan, 5);
        (await RunAsync(userId, (_, resolver, _) => resolver.GetAsync(CancellationToken.None))).Income!.PlatformId.Should().Be(tambahan);

        await RunAsync(userId, async (db, resolver, _) =>
        {
            (await db.Settings.CountAsync()).Should().Be(0);
            await resolver.ResolveForWriteAsync(DailyKind.Income, CancellationToken.None);
            await db.SaveChangesAsync();
            return 0;
        });
        (await RunAsync(userId, (_, resolver, _) => resolver.GetPersistedAsync(CancellationToken.None))).Should().Be((null, tambahan));
    }

    [Fact]
    public async Task EnsureDefaults_Twice_InsertsSixExpenseTwoIncomeOnce()
    {
        var (userId, _) = await _factory.CreateUserAsync();

        await RunAsync(userId, async (_, _, defaults) =>
        {
            await defaults.EnsureAsync(CancellationToken.None);
            await defaults.EnsureAsync(CancellationToken.None);
            return 0;
        });
        await RunAsync(userId, async (_, _, defaults) =>
        {
            await defaults.EnsureAsync(CancellationToken.None);
            return 0;
        });

        var rows = await _factory.QueryAsync(
            "select kind, name, icon, warna, sort_order, is_archived from daily_categories where user_id = @u order by kind, sort_order", ("u", userId));
        rows.Should().HaveCount(8);
        rows.Where(r => (string)r["kind"]! == "expense").Select(r => (string)r["name"]!)
            .Should().Equal("Makan", "Transport", "Belanja", "Hiburan", "Kesehatan", "Lainnya");
        rows.Where(r => (string)r["kind"]! == "income").Select(r => (string)r["name"]!).Should().Equal("Pemasukan", "Lainnya");
        rows.Select(r => (int)r["sort_order"]!).Should().Equal(1, 2, 3, 4, 5, 6, 1, 2);
        rows[0]["icon"].Should().Be("utensils");
        rows[0]["warna"].Should().Be("#F97316");
        rows.Should().OnlyContain(r => (bool)r["is_archived"]! == false);
    }

    [Fact]
    public async Task EnsureDefaults_ArchivedOnly_NotReseeded()
    {
        var (userId, _) = await _factory.CreateUserAsync();
        await RunAsync(userId, (_, _, defaults) => defaults.EnsureAsync(CancellationToken.None).ContinueWith(_ => 0));
        await _factory.QueryAsync("update daily_categories set is_archived = true where user_id = @u returning id", ("u", userId));

        await RunAsync(userId, (_, _, defaults) => defaults.EnsureAsync(CancellationToken.None).ContinueWith(_ => 0));

        var rows = await _factory.QueryAsync("select is_archived from daily_categories where user_id = @u", ("u", userId));
        rows.Should().HaveCount(8).And.OnlyContain(r => (bool)r["is_archived"]! == true);
    }

    [Fact]
    public async Task EnsureDefaults_ConcurrentCalls_InsertOnceWithoutThrowing()
    {
        var (userId, _) = await _factory.CreateUserAsync();

        var calls = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
            RunAsync(userId, async (_, _, defaults) =>
            {
                await defaults.EnsureAsync(CancellationToken.None);
                return 0;
            })));
        await Task.WhenAll(calls);

        (await _factory.QueryAsync("select count(*) c from daily_categories where user_id = @u", ("u", userId))).Single()["c"].Should().Be(8L);
    }

    [Fact]
    public async Task EnsureDefaults_DoesNotTouchOtherUsers()
    {
        var (userA, _) = await _factory.CreateUserAsync();
        var (userB, _) = await _factory.CreateUserAsync();
        await RunAsync(userA, (_, _, defaults) => defaults.EnsureAsync(CancellationToken.None).ContinueWith(_ => 0));
        await RunAsync(userB, (_, _, defaults) => defaults.EnsureAsync(CancellationToken.None).ContinueWith(_ => 0));

        (await _factory.QueryAsync("select count(*) c from daily_categories where user_id = @u", ("u", userB))).Single()["c"].Should().Be(8L);
    }
}
