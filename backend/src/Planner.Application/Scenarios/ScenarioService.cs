using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Simulation;
using Planner.Domain.Entities;

namespace Planner.Application.Scenarios;

public sealed class ScenarioService(IAppDbContext db, ScenarioRunner runner, IAppClock clock, ICurrentUser currentUser) : IApplicationService
{
    public async Task<IReadOnlyList<ScenarioDto>> ListAsync(CancellationToken ct)
    {
        var scenarios = await db.Scenarios.AsNoTracking().OrderByDescending(s => s.UpdatedAt).ThenBy(s => s.Id).ToListAsync(ct);
        return scenarios.Select(ToDto).ToList();
    }

    public async Task<ScenarioDto> CreateAsync(UpsertScenarioRequest request, CancellationToken ct)
    {
        var scenario = new Scenario { UserId = currentUser.UserId, CreatedAt = clock.Now };
        await ApplyAsync(scenario, request, ct);
        db.Scenarios.Add(scenario);
        await db.SaveChangesAsync(ct);
        return ToDto(scenario);
    }

    public async Task<ScenarioDto> UpdateAsync(Guid id, UpsertScenarioRequest request, CancellationToken ct)
    {
        var scenario = await db.Scenarios.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Skenario tidak ditemukan.");
        await ApplyAsync(scenario, request, ct);
        await db.SaveChangesAsync(ct);
        return ToDto(scenario);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var scenario = await db.Scenarios.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Skenario tidak ditemukan.");
        db.Scenarios.Remove(scenario);
        await db.SaveChangesAsync(ct);
    }

    private async Task ApplyAsync(Scenario scenario, UpsertScenarioRequest request, CancellationToken ct)
    {
        var input = request.Input!;
        var context = await runner.PrepareAsync([input], _ => "input.", ct);
        var result = ScenarioRunner.Run(context, input);
        var summary = new ScenarioSummaryDto(result.SaldoTerendah, result.BulanMinus, result.BulanDiBawahBuffer, result.TotalBiayaUtang, result.SaldoAkhir);

        scenario.Nama = request.Nama!.Trim();
        scenario.Input = JsonSerializer.Serialize(input, ScenarioJson.Options);
        scenario.HasilRingkas = JsonSerializer.Serialize(summary, ScenarioJson.Options);
        scenario.UpdatedAt = clock.Now;
    }

    private static ScenarioDto ToDto(Scenario s) => new(
        s.Id,
        s.Nama,
        JsonDocument.Parse(s.Input).RootElement.Clone(),
        JsonDocument.Parse(s.HasilRingkas).RootElement.Clone(),
        s.CreatedAt,
        s.UpdatedAt);
}
