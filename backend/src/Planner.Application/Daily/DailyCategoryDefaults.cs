using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Daily;

public sealed class DailyCategoryDefaults(IAppDbContext db, IAppClock clock, ICurrentUser currentUser) : IApplicationService
{
    private static readonly (DailyKind Kind, string Name, string Icon, string Warna)[] Seed =
    [
        (DailyKind.Expense, "Makan", "utensils", "#F97316"),
        (DailyKind.Expense, "Transport", "bus", "#0EA5E9"),
        (DailyKind.Expense, "Belanja", "shopping-bag", "#A855F7"),
        (DailyKind.Expense, "Hiburan", "gamepad-2", "#EC4899"),
        (DailyKind.Expense, "Kesehatan", "heart-pulse", "#22C55E"),
        (DailyKind.Expense, "Lainnya", "circle-ellipsis", "#94A3B8"),
        (DailyKind.Income, "Pemasukan", "wallet", "#22C55E"),
        (DailyKind.Income, "Lainnya", "circle-ellipsis", "#94A3B8"),
    ];

    // Call before opening a transaction: a lost race fails the insert, which would abort an enclosing Postgres transaction.
    public async Task EnsureAsync(CancellationToken ct)
    {
        if (await db.DailyCategories.AnyAsync(ct))
        {
            return;
        }

        var rows = BuildSeed(currentUser.UserId, clock.Now);

        db.DailyCategories.AddRange(rows);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.DailyCategories.RemoveRange(rows);
            if (!await db.DailyCategories.AnyAsync(ct))
            {
                throw;
            }
        }
    }

    public static List<DailyCategory> BuildSeed(Guid userId, DateTimeOffset now)
    {
        var order = new Dictionary<DailyKind, int>();
        return Seed.Select(s => new DailyCategory
        {
            UserId = userId,
            Kind = s.Kind,
            Name = s.Name,
            NameNormalized = QueryParsing.NormalizeName(s.Name),
            Icon = s.Icon,
            Warna = s.Warna,
            SortOrder = order[s.Kind] = order.GetValueOrDefault(s.Kind) + 1,
            CreatedAt = now,
            UpdatedAt = now,
        }).ToList();
    }
}
