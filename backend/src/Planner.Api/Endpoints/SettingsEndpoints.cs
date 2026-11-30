using Planner.Api.Http;
using Planner.Application.Settings;

namespace Planner.Api.Endpoints;

public sealed class SettingsEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/settings").WithTags("Settings");

        group.MapGet("/", async (SettingsService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)));

        group.MapPut(
                "/",
                async (UpdateSettingsRequest request, SettingsService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(request, ct)))
            .WithValidation<UpdateSettingsRequest>();
    }
}
