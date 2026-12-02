using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;

namespace Planner.Application.JoinPlans;

public sealed class DisplayName(IAppDbContext db, ICurrentUser currentUser) : IApplicationService
{
    // Sets User.Name when it is still blank; the caller saves it in its own transaction.
    public async Task EnsureAsync(string? namaTampilan, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        if (user.Name.Trim().Length > 0)
        {
            return;
        }

        var name = namaTampilan?.Trim() ?? "";
        if (name.Length == 0)
        {
            throw QueryParsing.Invalid("namaTampilan", "Nama tampilan wajib diisi.");
        }

        if (name.Length > JoinPlanRules.MaxNamaTampilan)
        {
            throw QueryParsing.Invalid("namaTampilan", "Nama maksimal 100 karakter.");
        }

        if (TextSafety.ContainsHidden(name))
        {
            throw QueryParsing.Invalid("namaTampilan", "Nama berisi karakter tak terlihat.");
        }

        user.Name = name;
    }
}
