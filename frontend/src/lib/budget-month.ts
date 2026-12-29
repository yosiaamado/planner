import { addDays, addMonths, monthLabelShort, monthOf } from "./month";
import type { DateStr, Month } from "./api/types";

/** Budget months start on payday (`tanggalBatasGaji`), so late December already counts as January. Mirrors PaydayPeriod.MonthOf. */
export function budgetMonthOf(tanggal: DateStr, tanggalBatasGaji: number): Month {
  const month = monthOf(tanggal);
  return Number(tanggal.slice(8, 10)) >= tanggalBatasGaji ? addMonths(month, 1) : month;
}

export function budgetPeriod(bulan: Month, tanggalBatasGaji: number): { mulai: DateStr; selesai: DateStr } {
  const day = String(tanggalBatasGaji).padStart(2, "0");
  return { mulai: `${addMonths(bulan, -1)}-${day}`, selesai: addDays(`${bulan}-${day}`, -1) };
}

function dayAndMonth(d: DateStr): string {
  return `${Number(d.slice(8, 10))} ${monthLabelShort(monthOf(d))}`;
}

export function formatBudgetPeriod(bulan: Month, tanggalBatasGaji: number): string {
  const { mulai, selesai } = budgetPeriod(bulan, tanggalBatasGaji);
  return `${dayAndMonth(mulai)} – ${dayAndMonth(selesai)}`;
}
