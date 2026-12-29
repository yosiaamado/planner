using Planner.Domain.Common;

namespace Planner.Domain.Calculation;

public sealed record PlatformRef(Guid Id, string Name, Jenis Jenis, bool IsVirtual = false);

public sealed record MonthAmount(Guid PlatformId, YearMonth Month, long Nominal);

public sealed record BalanceAdjustmentAmount(YearMonth Month, long Nominal);

public sealed record SavingsPlanAmount(YearMonth Month, long Nominal);

public sealed record SavingsActualAmount(YearMonth Month, long Setor, long Tarik);

public sealed record JoinPlanActualAmount(YearMonth Month, long Setor, long Tarik);

/// <summary>Balances a month must end on, whatever the plan adds up to.</summary>
public sealed record BalanceAnchor(long Saldo, long Tabungan);

public sealed record CashflowInput(
    YearMonth StartMonth,
    YearMonth CurrentMonth,
    YearMonth? RequestedEnd,
    long SaldoAwal,
    long BufferMinimum,
    long TargetTabungan,
    CashflowMode Mode,
    IReadOnlyList<PlatformRef> Platforms,
    IReadOnlyList<MonthAmount> Plans,
    IReadOnlyList<MonthAmount> Actuals,
    IReadOnlySet<(Guid PlatformId, YearMonth Month)> PaidAdjustments,
    IReadOnlyList<BalanceAdjustmentAmount>? BalanceAdjustments = null,
    long SaldoAwalTabungan = 0,
    IReadOnlyList<SavingsPlanAmount>? SavingsPlans = null,
    IReadOnlyList<SavingsActualAmount>? SavingsActuals = null,
    IReadOnlySet<YearMonth>? SavingsPaid = null,
    long JoinPlanAwal = 0,
    IReadOnlyList<JoinPlanActualAmount>? JoinPlanActuals = null,
    IReadOnlyDictionary<YearMonth, BalanceAnchor>? PlanAnchors = null,
    Guid? DailyExpenseId = null);
