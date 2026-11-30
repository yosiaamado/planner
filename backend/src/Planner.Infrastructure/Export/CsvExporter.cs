using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Export;
using Planner.Domain.Common;

namespace Planner.Infrastructure.Export;

public sealed class CsvExporter(IAppDbContext db, IAppClock clock)
{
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
}
