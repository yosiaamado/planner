import { http, HttpResponse } from "msw";

function file(body: string, type: string, name: string) {
  return new HttpResponse(body, { headers: { "Content-Type": type, "Content-Disposition": `attachment; filename="${name}"` } });
}

export const exportHandlers = [
  http.get("*/api/export/transactions.csv", () =>
    file("﻿tanggal,bulan_anggaran,platform,jenis,nominal,keterangan\r\n", "text/csv; charset=utf-8", "transaksi-20261201.csv"),
  ),
  http.get("*/api/export/workbook.xlsx", () => file("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "planner-20261201.xlsx")),
  http.get("*/api/export/backup.json", () => file("{}", "application/json", "backup-planner-20261201.json")),
];
