using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Planner.Infrastructure.Persistence;

// Lets `dotnet ef` build the model without running the API host (which would migrate on startup).
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        builder.UseNpgsql("Host=localhost;Database=planner_design").UseSnakeCaseNamingConvention();
        return new AppDbContext(builder.Options);
    }
}
