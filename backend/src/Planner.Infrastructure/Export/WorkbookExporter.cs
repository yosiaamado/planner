using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Calculation;
using Planner.Application.Export;
using Planner.Application.Summary;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Export;

public sealed class WorkbookExporter(SummaryService summary, CashflowInputLoader loader, IAppClock clock, IAppDbContext db)
{
    private const string MoneyFormat = "#,##0";
    private const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public async Task<ExportFile> ExportAsync(string? mode, CancellationToken ct)
    {
        var summaryData = await summary.GetAsync(mode, null, null, ct);
        var (input, platforms) = await loader.LoadAsync(CashflowMode.Rencana, null, ct);
        var rencana = CashflowEngine.Compute(input);

        using var workbook = new XLWorkbook();
        WriteSummary(workbook.AddWorksheet("Summary"), summaryData);
        WriteRencana(workbook.AddWorksheet("Rencana"), rencana, platforms);
        var adjustments = await db.BalanceAdjustments.AsNoTracking()
            .OrderBy(a => a.Tanggal).ThenBy(a => a.CreatedAt).ThenBy(a => a.Id).ToListAsync(ct);
        WriteBalanceAdjustments(workbook.AddWorksheet("Penyesuaian Saldo"), adjustments);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new ExportFile(stream.ToArray(), ContentType, $"planner-{ExportText.DateStamp(clock.Today)}.xlsx");
    }

    private static void WriteSummary(IXLWorksheet sheet, SummaryResponse data)
    {
        string[] headers =
        [
            "Bulan", "Total Masuk", "Total Keluar", "Sisa Bulan Ini", "Total Saldo", "Status", "Tabungan Aman (Kumulatif)",
            "Tabungan Aman Bulan Ini", "Tabungan Sesuai Target", "Sisa Cicilan ke Depan", "Pemasukan", "Pemasukan Tambahan",
            "Biaya Tetap", "Pengeluaran Rutin", "Cicilan Utang", "Selisih Masuk", "Selisih Keluar", "Selisih Sisa",
        ];
        WriteHeader(sheet, headers);

        var row = 2;
        foreach (var r in data.Rows)
        {
            sheet.Cell(row, 1).Value = r.Bulan.ToString();
            Money(sheet, row, 2, r.Masuk);
            Money(sheet, row, 3, r.Keluar);
            Money(sheet, row, 4, r.Sisa);
            Money(sheet, row, 5, r.Saldo);
            sheet.Cell(row, 6).Value = r.Status switch
            {
                MonthStatus.Minus => "MINUS",
                MonthStatus.DiBawahBuffer => "Di bawah buffer",
                _ => "Aman",
            };
            Money(sheet, row, 7, r.TabunganAmanKumulatif);
            Money(sheet, row, 8, r.ExpectedTabungan);
            Money(sheet, row, 9, r.TabunganSesuaiTarget);
            Money(sheet, row, 10, r.SisaCicilanKeDepan);
            Money(sheet, row, 11, r.ByJenis["pemasukan"]);
            Money(sheet, row, 12, r.ByJenis["pemasukan_tambahan"]);
            Money(sheet, row, 13, r.ByJenis["biaya_tetap"]);
            Money(sheet, row, 14, r.ByJenis["pengeluaran_rutin"]);
            Money(sheet, row, 15, r.ByJenis["cicilan_utang"]);
            if (r.SelisihRealisasiRencana is { } s)
            {
                Money(sheet, row, 16, s.Masuk);
                Money(sheet, row, 17, s.Keluar);
                Money(sheet, row, 18, s.Sisa);
            }

            row++;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
    }

    private static void WriteRencana(IXLWorksheet sheet, CashflowResult rencana, IReadOnlyList<PlatformInfo> platforms)
    {
        var months = rencana.Months;
        WriteHeader(sheet, ["Jenis", "Platform", .. months.Select(m => m.Month.ToString()), "Total"]);

        var row = 2;
        foreach (var platform in platforms.OrderBy(p => (int)p.Jenis).ThenBy(p => p.SortOrder).ThenBy(p => p.Name, StringComparer.Ordinal))
        {
            var values = months.Select(m => m.ByPlatform.GetValueOrDefault(platform.Id)).ToList();
            if (!platform.IsActive && values.All(v => v == 0))
            {
                continue;
            }

            sheet.Cell(row, 1).Value = JenisLabel(platform.Jenis);
            sheet.Cell(row, 2).Value = ExportText.Neutralize(platform.Name);
            for (var i = 0; i < values.Count; i++)
            {
                Money(sheet, row, 3 + i, values[i]);
            }

            Money(sheet, row, 3 + values.Count, values.Sum());
            row++;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.SheetView.FreezeColumns(2);
        sheet.Columns().AdjustToContents();
    }

    private static void WriteBalanceAdjustments(IXLWorksheet sheet, IReadOnlyList<BalanceAdjustment> adjustments)
    {
        WriteHeader(sheet, ["Tanggal", "Bulan anggaran", "Saldo nyata", "Saldo tercatat", "Selisih", "Catatan"]);
        var row = 2;
        foreach (var a in adjustments)
        {
            sheet.Cell(row, 1).Value = a.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            sheet.Cell(row, 2).Value = a.BulanAnggaran.ToString();
            Money(sheet, row, 3, a.SaldoNyata);
            Money(sheet, row, 4, a.SaldoTercatat);
            Money(sheet, row, 5, a.Selisih);
            sheet.Cell(row, 6).Value = ExportText.Neutralize(a.Catatan ?? string.Empty);
            row++;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
    }

    private static string JenisLabel(Jenis jenis) => jenis switch
    {
        Jenis.Pemasukan => "Pemasukan",
        Jenis.PemasukanTambahan => "Pemasukan Tambahan",
        Jenis.BiayaTetap => "Biaya Tetap",
        Jenis.PengeluaranRutin => "Pengeluaran Rutin",
        _ => "Cicilan Utang",
    };

    private static void WriteHeader(IXLWorksheet sheet, string[] headers)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        sheet.Row(1).Style.Font.Bold = true;
    }

    private static void Money(IXLWorksheet sheet, int row, int column, long value)
    {
        var cell = sheet.Cell(row, column);
        cell.Value = value;
        cell.Style.NumberFormat.Format = MoneyFormat;
    }
}
