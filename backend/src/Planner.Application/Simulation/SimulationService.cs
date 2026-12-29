using Planner.Application.Abstractions;
using Planner.Domain.Loans;

namespace Planner.Application.Simulation;

public sealed class SimulationService(ScenarioRunner runner) : IApplicationService
{
    public async Task<RunSimulationResponse> RunAsync(RunSimulationRequest request, CancellationToken ct)
    {
        var scenarios = request.Scenarios!;
        var context = await runner.PrepareAsync(scenarios, i => $"scenarios[{i}].", ct);
        return new RunSimulationResponse(scenarios.Select(s => ScenarioRunner.Run(context, s)).ToList());
    }

    public async Task<MinimalPrincipalResponse> MinimalPrincipalAsync(MinimalPrincipalRequest request, CancellationToken ct)
    {
        var context = await runner.PrepareAsync([request.Scenario!], _ => "scenario.", ct);
        return ScenarioRunner.FindMinimalPrincipal(context, request.Scenario!, request.LoanIndex!.Value, request.Step!.Value, request.MaxPokok!.Value, request.Buffer);
    }

    public static BreakEvenResponse BreakEven(BreakEvenRequest request)
    {
        var result = LoanMath.BreakEven(
            request.A!.Cair!.Value,
            request.A.Cicilan!.Value,
            request.B!.Cair!.Value,
            request.B.Cicilan!.Value,
            request.TenorBulan!.Value);
        return new BreakEvenResponse(result.BreakEvenMonths, result.CostA, result.CostB, result.Cheaper);
    }
}
