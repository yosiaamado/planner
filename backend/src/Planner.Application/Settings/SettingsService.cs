using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Savings;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.LivingCost;

namespace Planner.Application.Settings;

public sealed class SettingsService(IAppDbContext db, IAppClock clock, ICurrentUser currentUser) : IApplicationService
{
    public async Task<SettingsDto> GetAsync(CancellationToken ct)
    {
        var settings = await db.Settings.FirstOrDefaultAsync(ct);
        return ToDto(settings ?? Defaults(currentUser.UserId));
    }

    public async Task<SettingsDto> UpdateAsync(UpdateSettingsRequest request, CancellationToken ct)
    {
        var start = request.BulanMulaiRencana!.Value;
        var current = PaydayPeriod.MonthOf(clock.Today, request.TanggalBatasGaji!.Value);
        if (!MonthBounds.IsAllowed(start, current))
        {
            throw QueryParsing.Invalid(
                "bulanMulaiRencana",
                $"Bulan mulai rencana harus antara {MonthBounds.Min(current)} dan {MonthBounds.Max(current)}.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var settings = await db.Settings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = Defaults(currentUser.UserId);
            db.Settings.Add(settings);
        }

        if (request.SaldoAwalTabungan is { } saldoAwalTabungan && saldoAwalTabungan < settings.SaldoAwalTabungan)
        {
            await db.LockSavingsAsync(ct);
            await EnsureSavingsStayNonNegativeAsync(saldoAwalTabungan, ct);
        }

        settings.SaldoAwal = request.SaldoAwal!.Value;
        settings.SaldoAwalTabungan = request.SaldoAwalTabungan ?? settings.SaldoAwalTabungan;
        settings.TanggalSaldoAwal = request.TanggalSaldoAwal!.Value;
        settings.BulanMulaiRencana = start;
        settings.GajiDefault = request.GajiDefault!.Value;
        settings.TanggalBatasGaji = request.TanggalBatasGaji!.Value;
        settings.TargetTabunganPerBulan = request.TargetTabunganPerBulan!.Value;
        settings.BufferMinimum = request.BufferMinimum!.Value;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(settings);
    }

    private async Task EnsureSavingsStayNonNegativeAsync(long saldoAwalTabungan, CancellationToken ct)
    {
        var entries = SavingsLedger.Order(await db.SavingsEntries.AsNoTracking().ToListAsync(ct));
        if (SavingsLedger.FirstNegative(saldoAwalTabungan, entries) is { } date)
        {
            throw new DomainException(
                ErrorCodes.SavingsBalanceNegative,
                $"Saldo awal tabungan terlalu kecil: saldo tabungan akan minus pada {SavingsLedger.ShortDate(date)}.",
                SavingsLedger.TanggalExtension(date));
        }
    }

    private UserSettings Defaults(Guid userId) => new()
    {
        UserId = userId,
        TanggalSaldoAwal = clock.Today,
        BulanMulaiRencana = PaydayPeriod.MonthOf(clock.Today, UserSettings.DefaultTanggalBatasGaji),
    };

    private static SettingsDto ToDto(UserSettings s) => new(
        s.SaldoAwal, s.TanggalSaldoAwal, s.BulanMulaiRencana, s.GajiDefault, s.TanggalBatasGaji,
        s.TargetTabunganPerBulan, s.BufferMinimum, s.Timezone, s.MataUang, s.SaldoAwalTabungan);
}
