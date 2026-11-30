using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Planner.Application.Abstractions;

namespace Planner.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        foreach (var type in assembly.GetTypes()
                     .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IApplicationService).IsAssignableFrom(t)))
        {
            services.AddScoped(type);
            foreach (var contract in type.GetInterfaces().Where(i => i != typeof(IApplicationService)))
            {
                services.AddScoped(contract, sp => sp.GetRequiredService(type));
            }
        }

        return services;
    }
}
