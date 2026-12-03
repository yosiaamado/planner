using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Domain.Entities;

namespace Planner.Application.Notifications;

// The only code that sets another user's UserId on a Notification or reads notifications past the per-user filter.
public sealed class NotificationWriter(IAppDbContext db, IAppClock clock) : IApplicationService
{
    public const int MaxPerUser = 200;

    private readonly HashSet<Guid> _touched = [];

    public void Add(NotificationDraft draft)
    {
        db.Notifications.Add(new Notification
        {
            UserId = draft.UserId,
            Tipe = draft.Tipe,
            Judul = draft.Judul,
            Pesan = draft.Pesan,
            JoinPlanId = draft.JoinPlanId,
            CreatedAt = clock.Now,
        });
        _touched.Add(draft.UserId);
    }

    // One jp_undangan per (recipient, plan) for ever, read or not, so add/remove/add cannot flood or evict real notifications.
    public async Task AddUndanganOnceAsync(NotificationDraft draft, CancellationToken ct)
    {
        var exists = await db.Notifications.IgnoreQueryFilters().AnyAsync(
            n => n.UserId == draft.UserId && n.Tipe == NotificationTipe.JpUndangan && n.JoinPlanId == draft.JoinPlanId, ct);
        if (!exists)
        {
            Add(draft);
        }
    }

    // Call after SaveChanges and inside the event's transaction so a rollback also restores the trimmed rows.
    public async Task TrimAsync(CancellationToken ct)
    {
        var users = _touched.ToList();
        _touched.Clear();
        foreach (var userId in users)
        {
            var rows = db.Notifications.IgnoreQueryFilters().Where(n => n.UserId == userId);
            var excess = await rows.CountAsync(ct) - MaxPerUser;
            if (excess <= 0)
            {
                continue;
            }

            var doomed = await rows
                .OrderBy(n => n.ReadAt == null ? 1 : 0).ThenBy(n => n.CreatedAt).ThenBy(n => n.Id)
                .Select(n => n.Id).Take(excess).ToListAsync(ct);
            await db.Notifications.IgnoreQueryFilters().Where(n => doomed.Contains(n.Id)).ExecuteDeleteAsync(ct);
        }
    }
}
