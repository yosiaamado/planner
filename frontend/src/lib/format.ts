export { formatMonth, formatMonthShort } from "./month";

function group(n: number): string {
  return String(n).replace(/\B(?=(\d{3})+(?!\d))/g, ".");
}

export function formatRupiah(n: number): string {
  const abs = Math.abs(Math.round(n));
  return `${n < 0 && abs !== 0 ? "-" : ""}Rp${group(abs)}`;
}

function trimmed(scaled: number, unit: string): string {
  const int = Math.floor(scaled / 100);
  const frac = scaled % 100;
  const fracStr = frac === 0 ? "" : "," + String(frac).padStart(2, "0").replace(/0$/, "");
  return `${int}${fracStr} ${unit}`;
}

export function formatRupiahShort(n: number): string {
  const abs = Math.abs(Math.round(n));
  const sign = n < 0 && abs !== 0 ? "-" : "";
  const miliar = Math.round(abs / 1e7);
  const juta = Math.round(abs / 1e4);
  const ribu = Math.round(abs / 1e3);
  if (miliar >= 100) return sign + trimmed(miliar, "M");
  if (juta >= 100) return sign + trimmed(juta, "jt");
  if (abs >= 1e3) return `${sign}${ribu} rb`;
  return `${sign}Rp${abs}`;
}

export function formatClock(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return "";
  return new Intl.DateTimeFormat("id-ID", { timeZone: "Asia/Jakarta", day: "numeric", month: "short", hour: "2-digit", minute: "2-digit", hour12: false }).format(d);
}

export function formatPercent(fraction: number, digits = 2): string {
  return `${(fraction * 100).toFixed(digits).replace(".", ",")}%`;
}
