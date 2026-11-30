import type { DateStr, Month } from "./api/types";

const NAMES = ["Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember"];
const SHORT = ["Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des"];

function parts(m: Month): [number, number] {
  const [y, mo] = m.split("-").map(Number);
  return [y, mo];
}

export function formatMonth(m: Month): string {
  const [y, mo] = parts(m);
  return `${NAMES[mo - 1]} ${y}`;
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
