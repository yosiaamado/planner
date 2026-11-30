using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Loans;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using AppResolvedLoan = Planner.Application.Loans.ResolvedLoan;

namespace Planner.Application.Simulation;

public sealed record ApplySimulationResponse(IReadOnlyList<Guid> CreatedLoanIds, IReadOnlyList<Guid> CancelledLoanIds);

public sealed class SimulationApplyService(ScenarioRunner runner, ILoanProvisioning provisioning, IAppDbContext db) : IApplicationService
{
    public async Task<ApplySimulationResponse> ApplyAsync(ApplySimulationRequest request, CancellationToken ct)
    {
        var scenario = request.Scenario!;
        var indexes = request.LoanIndexes!;
        var context = await runner.PrepareAsync([scenario], _ => "scenario.", ct);
        var result = ScenarioRunner.Run(context, scenario);

        var toCreate = new List<AppResolvedLoan>();
        foreach (var index in indexes)
        {
            var dto = scenario.Loans![index];
            if (dto.PlatformCairId is not { } cairId || dto.PlatformCicilanId is not { } cicilanId)
            {
                throw new DomainException(
                    ErrorCodes.ApplyPlatformRequired,
                    $"Pinjaman \"{dto.Nama}\" belum punya platform cair dan platform cicilan.",
                    new Dictionary<string, object?> { ["loanIndex"] = index });
            }

            toCreate.Add(ToProvisioning(dto, result.Loans[index], cairId, cicilanId));
        }

        var cancelIds = request.CancelExcludedLoans == true ? (scenario.ExcludeLoanIds ?? []).Distinct().ToList() : [];

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (cancelIds.Count > 0)
        {
            await provisioning.CancelAsync(cancelIds, ct);
        }

        var created = new List<Guid>();
        foreach (var loan in toCreate)
        {
            created.Add(await provisioning.CreateActiveAsync(loan, ct));
        }

        await tx.CommitAsync(ct);
        return new ApplySimulationResponse(created, cancelIds);
    }

    private static AppResolvedLoan ToProvisioning(ScenarioLoanDto dto, Domain.Simulation.ResolvedLoan resolved, Guid cairId, Guid cicilanId) =>
        dto.Tipe == LoanTipe.Pribadi
            ? new AppResolvedLoan(
                resolved.Nama, LoanTipe.Pribadi, resolved.Cair, resolved.Cair, dto.BulanCair!.Value, null, null, null,
                dto.TotalKembali, dto.JadwalKembali!.Select(r => new LoanRepayment(r.Bulan!.Value, r.Nominal!.Value)).ToList(),
                cairId, cicilanId)
            : new AppResolvedLoan(
                resolved.Nama, LoanTipe.Institusi, resolved.Pokok, resolved.Cair, dto.BulanCair!.Value, resolved.Cicilan,
                dto.TenorBulan, dto.BulanCicilanPertama, null, null, cairId, cicilanId);
}
