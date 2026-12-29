using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Loans;
using Planner.Application.Platforms;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Daily;

public sealed class DailyLinkService(IAppDbContext db, IAppClock clock, DailyLinkResolver resolver, ILoanAutoStatus autoStatus, BudgetCycle cycle)
    : IApplicationService
{
    public async Task<DailyLinksDto> GetAsync(CancellationToken ct) => ToDto(await resolver.GetAsync(ct));

    public async Task<PutDailyLinksResponse> PutAsync(PutDailyLinksRequest request, CancellationToken ct)
    {
        var expense = await db.RequireAsync(request.ExpensePlatformId!.Value, ct);
        var income = await db.RequireAsync(request.IncomePlatformId!.Value, ct);
        if (expense.Jenis != Jenis.PengeluaranRutin)
        {
            throw Mismatch(expense, "pengeluaran rutin");
        }

        if (income.Jenis is not (Jenis.PemasukanTambahan or Jenis.Pemasukan))
        {
            throw Mismatch(income, "pemasukan");
        }

        var (persistedExpense, persistedIncome) = await resolver.GetPersistedAsync(ct);
        if (persistedExpense != expense.Id)
        {
            expense.EnsureActive();
        }

        if (persistedIncome != income.Id)
        {
            income.EnsureActive();
        }

        var settings = await db.Settings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new UserSettings { UserId = expense.UserId, TanggalSaldoAwal = clock.Today, BulanMulaiRencana = await cycle.CurrentMonthAsync(ct) };
            db.Settings.Add(settings);
        }

        await using var dbTx = await db.Database.BeginTransactionAsync(ct);
        settings.DailyExpensePlatformId = expense.Id;
        settings.DailyIncomePlatformId = income.Id;
        var affected = new HashSet<Guid> { expense.Id, income.Id };
        var movedExpense = await MoveAsync(DailyKind.Expense, expense.Id, affected, ct);
        var movedIncome = await MoveAsync(DailyKind.Income, income.Id, affected, ct);
        foreach (var previous in new[] { persistedExpense, persistedIncome }.OfType<Guid>())
        {
            affected.Add(previous);
        }

        await db.SaveChangesAsync(ct);
        foreach (var platformId in affected)
        {
            await autoStatus.ReevaluateForPlatformAsync(platformId, ct);
        }

        await dbTx.CommitAsync(ct);
        return new PutDailyLinksResponse(
            new DailyLinksDto(Ref(expense), Ref(income)),
            new MovedEntriesDto(movedExpense, movedIncome));
    }

    private async Task<int> MoveAsync(DailyKind kind, Guid platformId, HashSet<Guid> affected, CancellationToken ct)
    {
        var stray = await (from t in db.Transactions
                           join c in db.DailyCategories on t.DailyCategoryId equals (Guid?)c.Id
                           where c.Kind == kind && t.PlatformId != platformId
                           select t).ToListAsync(ct);
        var now = clock.Now;
        foreach (var transaction in stray)
        {
            affected.Add(transaction.PlatformId);
            transaction.PlatformId = platformId;
            transaction.UpdatedAt = now;
        }

        return stray.Count;
    }

    private static DomainException Mismatch(Platform platform, string expected) =>
        new(ErrorCodes.PlatformJenisMismatch, $"Platform {platform.Name} bukan jenis {expected}.");

    private static DailyLinkRefDto Ref(Platform p) => new(p.Id, p.Name, p.Jenis, true);

    private static DailyLinksDto ToDto(DailyLinksResult r) => new(Map(r.Expense), Map(r.Income));

    private static DailyLinkRefDto? Map(DailyLinkInfo? i) => i is null ? null : new DailyLinkRefDto(i.PlatformId, i.Name, i.Jenis, i.Persisted);
}
