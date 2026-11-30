using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Platforms;

public static class PlatformGuards
{
    public static async Task<Platform> RequireAsync(this IAppDbContext db, Guid platformId, CancellationToken ct) =>
        await db.Platforms.FirstOrDefaultAsync(p => p.Id == platformId, ct)
        ?? throw new NotFoundException("Platform tidak ditemukan.");

    public static void EnsureActive(this Platform platform)
    {
        if (!platform.IsActive)
        {
            throw new DomainException(ErrorCodes.PlatformArchived, $"Platform {platform.Name} sudah diarsipkan.");
        }
    }
}
