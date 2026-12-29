using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Bills;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Notifications;

public sealed class NotificationService(IAppDbContext db, IAppClock clock, BillService bills) : IApplicationService
{
    private const int DefaultLimit = 30;
    private const int MaxLimit = 50;

    public async Task<NotificationListDto> ListAsync(int? limit, CancellationToken ct)
    {
        var take = limit ?? DefaultLimit;
        if (take is < 1 or > MaxLimit)
        {
            throw QueryParsing.Invalid("limit", "Limit harus antara 1 dan 50.");
        }

        var rows = await db.Notifications.AsNoTracking()
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(take)
            .ToListAsync(ct);
        var items = rows.Select(n => new NotificationDto(
                n.Id, SnakeCase.From(n.Tipe.ToString()), n.Judul, n.Pesan, LinkOf(n), n.ReadAt is not null, JakartaTime.ToLocal(n.CreatedAt)))
            .ToList();
        return new NotificationListDto(items, await UnreadAsync(ct), await bills.GetOverdueAsync(ct));
    }

    // Late bills are read live instead of stored: the reminder appears on its own and leaves once the bill is paid.
    public async Task<UnreadCountDto> UnreadCountAsync(CancellationToken ct) =>
        new(await UnreadAsync(ct), (await bills.GetOverdueAsync(ct)).Count);

    public async Task MarkReadAsync(Guid id, CancellationToken ct)
    {
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct) ?? throw new NotFoundException();
        if (notification.ReadAt is null)
        {
            notification.ReadAt = clock.Now;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task ReadAllAsync(CancellationToken ct)
    {
        var now = clock.Now;
        await db.Notifications.Where(n => n.ReadAt == null).ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
    }

    private Task<int> UnreadAsync(CancellationToken ct) => db.Notifications.AsNoTracking().CountAsync(n => n.ReadAt == null, ct);

    private static string? LinkOf(Notification n) => n.Tipe switch
    {
        // An invited email is unverified, so the invite code must never travel through a notification.
        NotificationTipe.JpUndangan => null,
        NotificationTipe.JpDihapus => "/join-plan",
        _ => n.JoinPlanId is { } id ? $"/join-plan/{id}" : "/join-plan",
    };
}
