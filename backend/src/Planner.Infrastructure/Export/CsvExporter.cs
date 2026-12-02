using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Export;
using Planner.Domain.Common;

namespace Planner.Infrastructure.Export;

public sealed class CsvExporter(IAppDbContext db, IAppClock clock)
{
    private const string BalanceAdjustmentHeader = "tanggal,bulan_anggaran,saldo_nyata,saldo_tercatat,selisih,catatan";
    private const string Header = "tanggal,bulan_anggaran,platform,jenis,nominal,keterangan";

    public async Task<ExportFile> ExportTransactionsAsync(YearMonth? from, YearMonth? to, CancellationToken ct)
    {
        var query = db.Transactions.AsNoTracking();
        if (from is { } f)
        {
            query = query.Where(t => t.BulanAnggaran >= f);
        }

        if (to is { } e)
        {
            query = query.Where(t => t.BulanAnggaran <= e);
        }

        var transactions = await query.OrderBy(t => t.Tanggal).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id).ToListAsync(ct);
        var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);

        var text = new StringBuilder(Header).Append("\r\n");
        foreach (var t in transactions)
        {
            var platform = platforms[t.PlatformId];
            text.Append(t.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(t.BulanAnggaran).Append(',')
                .Append(ExportText.CsvCell(platform.Name)).Append(',')
                .Append(SnakeCase.From(platform.Jenis.ToString())).Append(',')
                .Append(t.Nominal.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(ExportText.CsvCell(t.Keterangan)).Append("\r\n");
        }

        var content = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(text.ToString()))
            .ToArray();
        return new ExportFile(content, "text/csv; charset=utf-8", $"transaksi-{ExportText.DateStamp(clock.Today)}.csv");
    }

    public async Task<ExportFile> ExportBalanceAdjustmentsAsync(YearMonth? from, YearMonth? to, CancellationToken ct)
    {
        var query = db.BalanceAdjustments.AsNoTracking();
        if (from is { } f)
        {
            query = query.Where(a => a.BulanAnggaran >= f);
        }

        if (to is { } e)
        {
            query = query.Where(a => a.BulanAnggaran <= e);
        }

        var rows = await query.OrderBy(a => a.Tanggal).ThenBy(a => a.CreatedAt).ThenBy(a => a.Id).ToListAsync(ct);
        var text = new StringBuilder(BalanceAdjustmentHeader).Append("\r\n");
        foreach (var a in rows)
        {
            text.Append(a.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(a.BulanAnggaran).Append(',')
                .Append(a.SaldoNyata.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(a.SaldoTercatat.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(a.Selisih.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(ExportText.CsvCell(a.Catatan)).Append("\r\n");
        }

        var content = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(text.ToString()))
            .ToArray();
        return new ExportFile(content, "text/csv; charset=utf-8", $"penyesuaian-saldo-{ExportText.DateStamp(clock.Today)}.csv");
    }
}
