using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Abstractions;

public interface IApplicationService;

public interface IAppClock
{
    DateTimeOffset Now { get; }

    DateOnly Today { get; }

    YearMonth CurrentMonth { get; }
}

public interface ICurrentUser
{
    Guid UserId { get; }

    Guid SessionId { get; }

    bool IsAuthenticated { get; }
}

public interface IUserContextOverride
{
    IDisposable RunAs(Guid userId);
}

public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<Session> Sessions { get; }

    DbSet<LoginFailure> LoginFailures { get; }

    DbSet<UserSettings> Settings { get; }

    DbSet<Platform> Platforms { get; }

    DbSet<PlanItem> PlanItems { get; }

    DbSet<Transaction> Transactions { get; }

    DbSet<BillAdjustment> BillAdjustments { get; }

    DbSet<BalanceAdjustment> BalanceAdjustments { get; }

    DbSet<Loan> Loans { get; }

    DbSet<Scenario> Scenarios { get; }

    DbSet<LegacyMonth> LegacyMonths { get; }

    DbSet<LegacyItem> LegacyItems { get; }

    DbSet<DailyCategory> DailyCategories { get; }

    DbSet<DailyCategoryBudget> DailyCategoryBudgets { get; }

    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
