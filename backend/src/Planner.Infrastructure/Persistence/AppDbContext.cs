using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser? currentUser = null)
    : DbContext(options), IAppDbContext, IUserContextOverride
{
    private Guid? _overrideUserId;

    public DbSet<User> Users => Set<User>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<LoginFailure> LoginFailures => Set<LoginFailure>();

    public DbSet<UserSettings> Settings => Set<UserSettings>();

    public DbSet<Platform> Platforms => Set<Platform>();

    public DbSet<PlanItem> PlanItems => Set<PlanItem>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<BillAdjustment> BillAdjustments => Set<BillAdjustment>();

    public DbSet<BalanceAdjustment> BalanceAdjustments => Set<BalanceAdjustment>();

    public DbSet<SavingsEntry> SavingsEntries => Set<SavingsEntry>();

    public DbSet<SavingsPlan> SavingsPlans => Set<SavingsPlan>();

    public DbSet<PlanCheck> PlanChecks => Set<PlanCheck>();

    public DbSet<Loan> Loans => Set<Loan>();

    public DbSet<Scenario> Scenarios => Set<Scenario>();

    public DbSet<LegacyMonth> LegacyMonths => Set<LegacyMonth>();

    public DbSet<LegacyItem> LegacyItems => Set<LegacyItem>();

    public DbSet<DailyCategory> DailyCategories => Set<DailyCategory>();

    public DbSet<DailyCategoryBudget> DailyCategoryBudgets => Set<DailyCategoryBudget>();

    public DbSet<JoinPlan> JoinPlans => Set<JoinPlan>();

    public DbSet<JoinPlanMember> JoinPlanMembers => Set<JoinPlanMember>();

    public DbSet<JoinPlanInvite> JoinPlanInvites => Set<JoinPlanInvite>();

    public DbSet<JoinPlanInvitedEmail> JoinPlanInvitedEmails => Set<JoinPlanInvitedEmail>();

    public DbSet<JoinPlanEntry> JoinPlanEntries => Set<JoinPlanEntry>();

    public DbSet<Notification> Notifications => Set<Notification>();

    // Guid.Empty matches no row, so a context without a user fails closed instead of returning everything.
    private Guid CurrentUserId =>
        _overrideUserId ?? (currentUser is { IsAuthenticated: true } ? currentUser.UserId : Guid.Empty);

    public IDisposable RunAs(Guid userId)
    {
        var previous = _overrideUserId;
        _overrideUserId = userId;
        return new Restore(this, previous);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<YearMonth>().HaveConversion<YearMonthConverter>();
        configurationBuilder.Properties<Jenis>().HaveConversion<EnumSnakeCaseConverter<Jenis>>().HaveMaxLength(32);
        configurationBuilder.Properties<LoanTipe>().HaveConversion<EnumSnakeCaseConverter<LoanTipe>>().HaveMaxLength(32);
        configurationBuilder.Properties<LoanStatus>().HaveConversion<EnumSnakeCaseConverter<LoanStatus>>().HaveMaxLength(32);
        configurationBuilder.Properties<DailyKind>().HaveConversion<EnumSnakeCaseConverter<DailyKind>>().HaveMaxLength(16);
        configurationBuilder.Properties<SavingsTipe>().HaveConversion<EnumSnakeCaseConverter<SavingsTipe>>().HaveMaxLength(10);
        configurationBuilder.Properties<NotificationTipe>().HaveConversion<EnumSnakeCaseConverter<NotificationTipe>>().HaveMaxLength(24);
        configurationBuilder.Properties<JoinPlanPeran>().HaveConversion<EnumSnakeCaseConverter<JoinPlanPeran>>().HaveMaxLength(16);
        configurationBuilder.Properties<JoinPlanMemberStatus>().HaveConversion<EnumSnakeCaseConverter<JoinPlanMemberStatus>>().HaveMaxLength(20);
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        modelBuilder.Entity<Session>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<UserSettings>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<Platform>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<PlanItem>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<Transaction>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<BillAdjustment>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<BalanceAdjustment>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<SavingsEntry>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<SavingsPlan>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<PlanCheck>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<Loan>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<Scenario>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<LegacyMonth>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<LegacyItem>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<DailyCategory>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<DailyCategoryBudget>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<JoinPlanEntry>().HasQueryFilter(e => e.UserId == CurrentUserId);
        modelBuilder.Entity<Notification>().HasQueryFilter(e => e.UserId == CurrentUserId);
    }

    DatabaseFacade IAppDbContext.Database => Database;

    public Task LockSavingsAsync(CancellationToken ct)
    {
        var key = $"savings:{CurrentUserId}";
        return Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    public Task LockJoinPlanAsync(Guid planId, CancellationToken ct)
    {
        var key = $"joinplan:{planId}";
        return Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    private sealed class Restore(AppDbContext context, Guid? previous) : IDisposable
    {
        public void Dispose() => context._overrideUserId = previous;
    }
}
