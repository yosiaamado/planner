using Planner.Application.DailyReports;
using Planner.Domain.Common;

namespace Planner.Api.Endpoints;

public sealed class DailyReportEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/api/daily/platform-month",
                async (Guid? platformId, YearMonth? bulan, PlatformMonthService service, CancellationToken ct) =>
                    Results.Ok(await service.GetAsync(platformId, bulan, ct)))
            .WithTags("Daily");
}
