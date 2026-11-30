import { addMonths, monthOf } from "./month";
import type { DateStr, Jenis, Month } from "./api/types";

export function defaultBudgetMonth(tanggal: DateStr, jenis: Jenis, tanggalBatasGaji: number): Month {
  const month = monthOf(tanggal);
  const day = Number(tanggal.slice(8, 10));
  return jenis === "pemasukan" && day >= tanggalBatasGaji ? addMonths(month, 1) : month;
}
