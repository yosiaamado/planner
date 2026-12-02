import { addDays, addMonths, monthOf } from "./month";
import type { DateStr } from "./api/types";

const REMINDER_DAYS = 3;

function onDay(month: string, day: number): DateStr {
  return `${month}-${String(day).padStart(2, "0")}`;
}

export function balanceCheckWindow(today: DateStr, tanggalBatasGaji: number): { start: DateStr; end: DateStr } | null {
  const month = monthOf(today);
  for (const m of [month, addMonths(month, 1)]) {
    const end = onDay(m, tanggalBatasGaji);
    const start = addDays(end, -REMINDER_DAYS);
    if (start <= today && today <= end) return { start, end };
  }
  return null;
}

export function shouldRemindBalanceCheck(today: DateStr, tanggalBatasGaji: number, penyesuaianTerakhir: DateStr | null): boolean {
  const w = balanceCheckWindow(today, tanggalBatasGaji);
  return w !== null && (penyesuaianTerakhir === null || penyesuaianTerakhir < w.start);
}
