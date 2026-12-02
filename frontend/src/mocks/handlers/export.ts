import { http, HttpResponse } from "msw";

function file(body: string, type: string, name: string) {
  return new HttpResponse(body, { headers: { "Content-Type": type, "Content-Disposition": `attachment; filename="${name}"` } });
}

export const SAMPLE_AI_MARKDOWN = `# Konteks keuangan untuk AI — Debt Planner
> Dibuat 1 Desember 2026 · mata uang Rupiah (bilangan bulat) · bulan berjalan: Desember 2026

## Pengaturan
- Saldo awal: Rp900.000 (per 30 November 2026)
`;

export const exportHandlers = [
  http.get("*/api/export/ai-context.md", () => file(SAMPLE_AI_MARKDOWN, "text/markdown; charset=utf-8", "planner-ai-20261201.md")),
  http.get("*/api/export/transactions.csv", () =>
    file("﻿tanggal,bulan_anggaran,platform,jenis,nominal,keterangan\r\n", "text/csv; charset=utf-8", "transaksi-20261201.csv"),
  ),
  http.get("*/api/export/balance-adjustments.csv", () =>
    file("﻿tanggal,bulan_anggaran,saldo_nyata,saldo_tercatat,selisih,catatan\r\n", "text/csv; charset=utf-8", "penyesuaian-saldo-20261201.csv"),
  ),
  http.get("*/api/export/workbook.xlsx", () => file("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "planner-20261201.xlsx")),
  http.get("*/api/export/backup.json", () => file("{}", "application/json", "backup-planner-20261201.json")),
];
