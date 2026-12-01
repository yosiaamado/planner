import type { DateStr, Month } from "./api/types";

export const MONTH_NAMES_ID = ["Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember"] as const;
export const WEEKDAYS_ID = ["Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min"] as const;
const SHORT = ["Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des"];

function parts(m: Month): [number, number] {
  const [y, mo] = m.split("-").map(Number);
  return [y, mo];
}

export function formatMonth(m: Month): string {
  const [y, mo] = parts(m);
  return `${MONTH_NAMES_ID[mo - 1]} ${y}`;
}

export function formatMonthShort(m: Month): string {
  const [y, mo] = parts(m);
  return `${SHORT[mo - 1]} ${y}`;
}

export function monthLabelShort(m: Month): string {
  return SHORT[parts(m)[1] - 1];
}

export function addMonths(m: Month, n: number): Month {
  const [y, mo] = parts(m);
  const idx = y * 12 + (mo - 1) + n;
  return `${Math.floor(idx / 12)}-${String((idx % 12) + 1).padStart(2, "0")}`;
}

export function monthOf(d: DateStr): Month {
  return d.slice(0, 7);
}

export function todayJakarta(now: Date = new Date()): DateStr {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Jakarta", year: "numeric", month: "2-digit", day: "2-digit" }).format(now);
}

export function formatDateShort(d: DateStr): string {
  const [y, mo, day] = d.split("-").map(Number);
  return `${day} ${SHORT[mo - 1]} ${y}`;
}

export function compareMonth(a: Month, b: Month): number {
  return a < b ? -1 : a > b ? 1 : 0;
}

export function monthsBetween(a: Month, b: Month): number {
  const [ya, ma] = parts(a);
  const [yb, mb] = parts(b);
  return Math.abs(yb * 12 + mb - (ya * 12 + ma)) + 1;
}

export function daysInMonth(m: Month): number {
  const [y, mo] = parts(m);
  return new Date(Date.UTC(y, mo, 0)).getUTCDate();
}

export function monthBounds(bulanMulaiRencana: Month): { min: Month; max: Month } {
  return { min: addMonths(bulanMulaiRencana, -120), max: addMonths(bulanMulaiRencana, 240) };
}

export function clampMonth(m: Month, min?: Month, max?: Month): Month {
  if (min && m < min) return min;
  if (max && m > max) return max;
  return m;
}

export function addDays(d: DateStr, n: number): DateStr {
  const [y, mo, day] = d.split("-").map(Number);
  return new Date(Date.UTC(y, mo - 1, day + n)).toISOString().slice(0, 10);
}

export function weekdayMondayFirst(d: DateStr): number {
  const [y, mo, day] = d.split("-").map(Number);
  return (new Date(Date.UTC(y, mo - 1, day)).getUTCDay() + 6) % 7;
}
