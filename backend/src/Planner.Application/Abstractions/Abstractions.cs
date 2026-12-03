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

    DbSet<SavingsEntry> SavingsEntries { get; }

    DbSet<SavingsPlan> SavingsPlans { get; }

    DbSet<PlanCheck> PlanChecks { get; }

    DbSet<Loan> Loans { get; }

    DbSet<Scenario> Scenarios { get; }

    DbSet<LegacyMonth> LegacyMonths { get; }

    DbSet<LegacyItem> LegacyItems { get; }

    DbSet<DailyCategory> DailyCategories { get; }

    DbSet<DailyCategoryBudget> DailyCategoryBudgets { get; }

    DbSet<JoinPlan> JoinPlans { get; }

    DbSet<JoinPlanMember> JoinPlanMembers { get; }

    DbSet<JoinPlanInvite> JoinPlanInvites { get; }

    DbSet<JoinPlanInvitedEmail> JoinPlanInvitedEmails { get; }

    DbSet<JoinPlanEntry> JoinPlanEntries { get; }

    DbSet<Notification> Notifications { get; }

    DatabaseFacade Database { get; }

    // Serialises concurrent savings-balance changes of the current user; must run inside a DB transaction.
    Task LockSavingsAsync(CancellationToken ct);

    // Serialises every mutation of one Join Plan across all members; must run inside a DB transaction.
    Task LockJoinPlanAsync(Guid planId, CancellationToken ct);

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
