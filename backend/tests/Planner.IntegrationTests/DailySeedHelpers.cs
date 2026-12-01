using Microsoft.EntityFrameworkCore;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public static class DailySeedHelpers
{
    public static async Task SetDailyLinkAsync(this ApiFactory factory, Guid userId, DailyKind kind, Guid? platformId) =>
        await factory.WithDbAsync(userId, async db =>
        {
            var settings = await db.Settings.FirstOrDefaultAsync();
            if (settings is null)
            {
                settings = new UserSettings { UserId = userId, TanggalSaldoAwal = new DateOnly(2026, 11, 30), BulanMulaiRencana = new YearMonth(2026, 12) };
                db.Settings.Add(settings);
            }

            if (kind == DailyKind.Expense)
            {
                settings.DailyExpensePlatformId = platformId;
            }
            else
            {
                settings.DailyIncomePlatformId = platformId;
            }

            await db.SaveChangesAsync();
            return 0;
        });
}
