import type { Mode, Month } from "./types";

export function csvUrl(from?: Month, to?: Month): string {
  const sp = new URLSearchParams();
  if (from) sp.set("from", from);
  if (to) sp.set("to", to);
  const s = sp.toString();
  return `/api/export/transactions.csv${s ? `?${s}` : ""}`;
}

export function balanceAdjustmentsCsvUrl(from?: Month, to?: Month): string {
  const sp = new URLSearchParams();
  if (from) sp.set("from", from);
  if (to) sp.set("to", to);
  const s = sp.toString();
  return `/api/export/balance-adjustments.csv${s ? `?${s}` : ""}`;
}

export function workbookUrl(mode: Mode): string {
  return `/api/export/workbook.xlsx?mode=${mode}`;
}

export const BACKUP_URL = "/api/export/backup.json";
