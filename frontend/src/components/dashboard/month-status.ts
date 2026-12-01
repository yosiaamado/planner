import type { MonthStatus } from "@/lib/api/types";

export function statusOf(saldo: number, buffer: number): MonthStatus {
  return saldo < 0 ? "minus" : saldo < buffer ? "di_bawah_buffer" : "aman";
}

export function monthsBetween(from: string, to: string): number {
  const [y1, m1] = from.split("-").map(Number);
  const [y2, m2] = to.split("-").map(Number);
  return (y2 - y1) * 12 + (m2 - m1);
}
