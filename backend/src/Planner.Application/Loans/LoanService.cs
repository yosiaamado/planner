using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Platforms;
using Planner.Domain.Bills;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.Loans;

namespace Planner.Application.Loans;

public sealed class LoanService(
    IAppDbContext db,
    IAppClock clock,
    ICurrentUser currentUser,
    LoanPlanSync planSync,
    LoanAutoStatus autoStatus,
    MonthBoundsGuard bounds) : IApplicationService, ILoanProvisioning
{
    private const int RateDecimals = 7;

    private static readonly Dictionary<LoanStatus, LoanStatus[]> Transitions = new()
    {
        [LoanStatus.Rencana] = [LoanStatus.Aktif, LoanStatus.Batal],
        [LoanStatus.Aktif] = [LoanStatus.Rencana, LoanStatus.Batal],
        [LoanStatus.Batal] = [LoanStatus.Rencana],
        [LoanStatus.Lunas] = [],
    };

    public async Task<LoanListResponse> ListAsync(CancellationToken ct)
    {
        var loans = await db.Loans.AsNoTracking().OrderBy(l => l.BulanCair).ThenBy(l => l.Nama).ThenBy(l => l.Id).ToListAsync(ct);
        var items = await BuildAsync(loans, ct);
        var biaya = items.Where(l => l.Status is LoanStatus.Aktif or LoanStatus.Lunas).Sum(l => l.Metrics.BiayaPinjaman);
        return new LoanListResponse(items, new LoanTotalsDto(biaya));
    }

    public async Task<LoanDto> GetAsync(Guid id, CancellationToken ct) =>
        (await BuildAsync([await FindAsync(id, ct)], ct))[0];

    public async Task<LoanDto> CreateAsync(CreateLoanRequest request, CancellationToken ct)
    {
        var loan = await CreateEntityAsync(request, ct);
        await InTransactionAsync(async () =>
        {
            db.Loans.Add(loan);
            await planSync.SyncAsync(loan, ct);
            await db.SaveChangesAsync(ct);
            await autoStatus.ReevaluateLoanAsync(loan, ct);
        }, ct);
        return (await BuildAsync([loan], ct))[0];
    }

    public async Task<LoanDto> UpdateAsync(Guid id, UpdateLoanRequest request, CancellationToken ct)
    {
        var loan = await FindAsync(id, ct);
        await CheckMonthsAsync(request, ct);
        var cicilan = await ValidatePlatformsAsync(request.PlatformCairId!.Value, request.PlatformCicilanId!.Value, loan, ct);
        cicilan.SetJatuhTempo(request.TanggalJatuhTempo);
        Fill(loan, request);
        loan.UpdatedAt = clock.Now;
        await InTransactionAsync(async () =>
        {
            await planSync.SyncAsync(loan, ct);
            await db.SaveChangesAsync(ct);
            await autoStatus.ReevaluateLoanAsync(loan, ct);
        }, ct);
        return (await BuildAsync([loan], ct))[0];
    }

    public async Task<LoanDto> ChangeStatusAsync(Guid id, LoanStatus target, CancellationToken ct)
    {
        var loan = await FindAsync(id, ct);
        EnsureTransition(loan.Status, target);
        if (target == LoanStatus.Aktif)
        {
            (await db.RequireAsync(loan.PlatformCairId, ct)).EnsureActive();
            (await db.RequireAsync(loan.PlatformCicilanId, ct)).EnsureActive();
        }

        loan.Status = target;
        loan.UpdatedAt = clock.Now;
        await InTransactionAsync(async () =>
        {
            await planSync.SyncAsync(loan, ct);
            await db.SaveChangesAsync(ct);
            await autoStatus.ReevaluateLoanAsync(loan, ct);
        }, ct);
        return (await BuildAsync([loan], ct))[0];
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var loan = await FindAsync(id, ct);
        await InTransactionAsync(async () =>
        {
            db.Loans.Remove(loan);
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    public async Task<Guid> CreateActiveAsync(ResolvedLoan loan, CancellationToken ct)
    {
        var request = new CreateLoanRequest(
            loan.Nama, loan.Tipe, loan.Pokok, loan.Cair, loan.BulanCair, loan.Cicilan,
            loan.TenorBulan, loan.BulanCicilanPertama, loan.TotalKembali, loan.JadwalKembali?.ToList(),
            loan.PlatformCairId, loan.PlatformCicilanId, loan.Catatan, LoanStatus.Aktif);
        return (await CreateAsync(request, ct)).Id;
    }

    public async Task CancelAsync(IReadOnlyCollection<Guid> loanIds, CancellationToken ct)
    {
        await InTransactionAsync(async () =>
        {
            foreach (var id in loanIds.Distinct())
            {
                var loan = await FindAsync(id, ct);
                if (loan.Status == LoanStatus.Batal)
                {
                    continue;
                }

                EnsureTransition(loan.Status, LoanStatus.Batal);
                loan.Status = LoanStatus.Batal;
                loan.UpdatedAt = clock.Now;
                await planSync.SyncAsync(loan, ct);
            }

            await db.SaveChangesAsync(ct);
        }, ct);
    }

    private async Task<Loan> FindAsync(Guid id, CancellationToken ct) =>
        await db.Loans.FirstOrDefaultAsync(l => l.Id == id, ct) ?? throw new NotFoundException("Pinjaman tidak ditemukan.");

    private async Task CheckMonthsAsync(ILoanBody body, CancellationToken ct)
    {
        var check = (await bounds.BeginAsync(ct)).Month("bulanCair", body.BulanCair).Month("bulanCicilanPertama", body.BulanCicilanPertama);
        if (body.BulanCicilanPertama is { } first && body.TenorBulan is { } tenor and > 0)
        {
            check.Month("tenorBulan", first.AddMonths(tenor - 1));
        }

        var schedule = body.JadwalKembali ?? [];
        for (var i = 0; i < schedule.Count; i++)
        {
            check.Month($"jadwalKembali[{i}].bulan", schedule[i].Bulan);
        }

        check.ThrowIfInvalid();
    }

    private async Task<Loan> CreateEntityAsync(CreateLoanRequest request, CancellationToken ct)
    {
        await CheckMonthsAsync(request, ct);
        var cicilan = await ValidatePlatformsAsync(request.PlatformCairId!.Value, request.PlatformCicilanId!.Value, null, ct);
        cicilan.SetJatuhTempo(request.TanggalJatuhTempo);
        var now = clock.Now;
        var loan = new Loan { UserId = currentUser.UserId, Status = request.Status!.Value, CreatedAt = now, UpdatedAt = now };
        Fill(loan, request);
        return loan;
    }

    private async Task<Platform> ValidatePlatformsAsync(Guid cairId, Guid cicilanId, Loan? existing, CancellationToken ct)
    {
        var cair = await db.RequireAsync(cairId, ct);
        var cicilan = await db.RequireAsync(cicilanId, ct);
        if (cair.Jenis != Jenis.PemasukanTambahan)
        {
            throw new DomainException(ErrorCodes.PlatformJenisMismatch, "Platform cair harus berjenis pemasukan tambahan.");
        }

        if (cicilan.Jenis != Jenis.CicilanUtang)
        {
            throw new DomainException(ErrorCodes.PlatformJenisMismatch, "Platform cicilan harus berjenis cicilan utang.");
        }

        if (existing is null || existing.PlatformCairId != cairId)
        {
            cair.EnsureActive();
        }

        if (existing is null || existing.PlatformCicilanId != cicilanId)
        {
            cicilan.EnsureActive();
        }

        return cicilan;
    }

    private static void Fill(Loan loan, ILoanBody body)
    {
        var institusi = body.Tipe == LoanTipe.Institusi;
        loan.Nama = body.Nama!.Trim();
        loan.Tipe = body.Tipe!.Value;
        loan.Cair = body.Cair!.Value;
        loan.BulanCair = body.BulanCair!.Value;
        loan.PlatformCairId = body.PlatformCairId!.Value;
        loan.PlatformCicilanId = body.PlatformCicilanId!.Value;
        loan.Catatan = string.IsNullOrWhiteSpace(body.Catatan) ? null : body.Catatan.Trim();
        loan.Pokok = institusi ? body.Pokok : null;
        loan.Cicilan = institusi ? body.Cicilan : null;
        loan.TenorBulan = institusi ? body.TenorBulan : null;
        loan.BulanCicilanPertama = institusi ? body.BulanCicilanPertama : null;
        loan.TotalKembali = institusi ? null : body.TotalKembali;
        loan.JadwalKembali = institusi ? null : body.JadwalKembali!.OrderBy(r => r.Bulan).ToList();
    }

    private static void EnsureTransition(LoanStatus from, LoanStatus to)
    {
        if (!Transitions[from].Contains(to))
        {
            throw new DomainException(
                ErrorCodes.LoanStatusTransition,
                $"Status pinjaman tidak bisa diubah dari {Label(from)} ke {Label(to)}.",
                new Dictionary<string, object?> { ["from"] = Label(from), ["to"] = Label(to) });
        }
    }

    private static string Label(LoanStatus status) => SnakeCase.From(status.ToString());

    private async Task InTransactionAsync(Func<Task> work, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            await work();
            return;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await work();
        await tx.CommitAsync(ct);
    }

    private async Task<List<LoanDto>> BuildAsync(List<Loan> loans, CancellationToken ct)
    {
        var running = loans.Where(l => l.Status is LoanStatus.Aktif or LoanStatus.Lunas).ToList();
        var status = await BillStatusesAsync(running, ct);

        var result = new List<LoanDto>(loans.Count);
        foreach (var loan in loans)
        {
            var spec = LoanSpecs.From(loan);
            var costs = LoanMath.Costs(spec);
            var schedule = LoanMath.Schedule(spec);
            double? monthly = loan.Tipe == LoanTipe.Institusi && loan.Cicilan is { } cicilan && loan.TenorBulan is { } tenor
                ? LoanMath.MonthlyIrr(loan.Cair, cicilan, tenor)
                : null;
            var withStatus = loan.Status is LoanStatus.Aktif or LoanStatus.Lunas;
            result.Add(new LoanDto(
                loan.Id, loan.Nama, loan.Tipe, loan.Status,
                loan.Tipe == LoanTipe.Pribadi ? loan.Cair : loan.Pokok,
                loan.Cair, loan.BulanCair, loan.Cicilan, loan.TenorBulan, loan.BulanCicilanPertama, loan.TotalKembali,
                loan.JadwalKembali, loan.PlatformCairId, loan.PlatformCicilanId, loan.Catatan,
                new LoanMetricsDto(
                    costs.TotalDibayar, costs.BiayaPinjaman, costs.PotonganAwal,
                    monthly is { } m ? Math.Round(m, RateDecimals) : null,
                    monthly is { } m2 ? Math.Round(LoanMath.AnnualFromMonthly(m2), RateDecimals) : null,
                    schedule[^1].Bulan),
                schedule.Select(r => new LoanScheduleRowDto(
                        r.Bulan, r.Nominal, r.SisaUtangSetelah,
                        withStatus ? status.GetValueOrDefault((loan.PlatformCicilanId, r.Bulan)) : null))
                    .ToList()));
        }

        return result;
    }

    private async Task<Dictionary<(Guid, YearMonth), BillStatus?>> BillStatusesAsync(List<Loan> running, CancellationToken ct)
    {
        var map = new Dictionary<(Guid, YearMonth), BillStatus?>();
        if (running.Count == 0)
        {
            return map;
        }

        var platformIds = running.Select(l => l.PlatformCicilanId).Distinct().ToList();
        var months = running.SelectMany(l => LoanMath.Schedule(LoanSpecs.From(l)).Select(r => r.Bulan)).ToList();
        var first = months.Min();
        var last = months.Max();

        var plans = await db.PlanItems.AsNoTracking()
            .Where(i => platformIds.Contains(i.PlatformId) && i.Bulan >= first && i.Bulan <= last)
            .GroupBy(i => new { i.PlatformId, i.Bulan }).Select(g => new { g.Key.PlatformId, g.Key.Bulan, Sum = g.Sum(i => i.Nominal) })
            .ToListAsync(ct);
        var actuals = (await db.Transactions.AsNoTracking()
                .Where(t => platformIds.Contains(t.PlatformId) && t.BulanAnggaran >= first && t.BulanAnggaran <= last)
                .GroupBy(t => new { t.PlatformId, t.BulanAnggaran }).Select(g => new { g.Key.PlatformId, g.Key.BulanAnggaran, Sum = g.Sum(t => t.Nominal) })
                .ToListAsync(ct))
            .ToDictionary(x => (x.PlatformId, x.BulanAnggaran), x => x.Sum);
        var adjusted = (await db.BillAdjustments.AsNoTracking()
                .Where(a => platformIds.Contains(a.PlatformId) && a.Bulan >= first && a.Bulan <= last && a.Tipe == BillAdjustment.TandaiLunas)
                .Select(a => new { a.PlatformId, a.Bulan }).ToListAsync(ct))
            .Select(a => (a.PlatformId, a.Bulan)).ToHashSet();

        foreach (var plan in plans)
        {
            var key = (plan.PlatformId, plan.Bulan);
            map[key] = BillStatusCalculator.Evaluate(plan.Sum, actuals.GetValueOrDefault(key), adjusted.Contains(key))?.Status;
        }

        return map;
    }
}
