using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Planner.Application.Abstractions;
using Planner.Application.Auth;
using Planner.Infrastructure.Persistence;
using Planner.Infrastructure.Security;
using Planner.Infrastructure.Time;

namespace Planner.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Resolved lazily: integration tests inject the container's connection string after the builder has been created.
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("ConnectionStrings:Default belum diatur.");
            }

            options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IUserContextOverride>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<Export.CsvExporter>();
        services.AddScoped<Export.WorkbookExporter>();
        services.AddScoped<Export.BackupExporter>();
        services.AddScoped<Seeding.SeedImporter>();
        services.AddSingleton<IAppClock, AppClock>();
        services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
        return services;
    }
}
