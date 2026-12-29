import type { ScenarioInput, ScenarioResult } from "@/lib/api/simulation";
import type { Month } from "@/lib/api/types";

type ResultMonth = ScenarioResult["months"][number];

export const DEFAULT_BUFFER = 1_500_000;
export const ADVICE_MONTHS = 12;
export const ADVICE_STEP = 100_000;
export const ADVICE_MAX = 100_000_000;
const SLIP_ROUNDING = 10_000;

/** Unplanned spending as one extra expense per month. */
export function slipLines(months: Month[], perMonth: number): ScenarioInput["extraExpense"] {
  return perMonth > 0 ? months.map((bulan) => ({ label: "Kelepasan", bulan, nominal: perMonth })) : [];
}

/**
 * The most that can slip every month without the balance going below zero in the first `ADVICE_MONTHS` months.
 * `included` is the monthly slip the balances already carry.
 */
export function safeSlip(months: ResultMonth[], included: number): number {
  const most = Math.min(...months.slice(0, ADVICE_MONTHS).map((m, i) => m.saldo / (i + 1) + included));
  return Math.max(0, Math.floor(most / SLIP_ROUNDING) * SLIP_ROUNDING);
}

export type IncomeRisk = { sumber: { bulan: Month; nominal: number }[]; bulan: Month; saldo: number };

/** The first month that would go below zero if extra income still to come (THR, a bonus) never arrives. */
export function extraIncomeRisk(months: ResultMonth[], loan: { bulanCair: Month; cair: number } | null): IncomeRisk | null {
  const sumber: IncomeRisk["sumber"] = [];
  let missing = 0;
  for (const m of months) {
    const advised = loan?.bulanCair === m.bulan ? loan.cair : 0;
    const pending = m.byJenis.pemasukan_tambahan - m.terbayar.pemasukan_tambahan - advised;
    if (pending > 0) {
      sumber.push({ bulan: m.bulan, nominal: pending });
      missing += pending;
    }
    if (missing > 0 && m.saldo >= 0 && m.saldo - missing < 0) return { sumber, bulan: m.bulan, saldo: m.saldo - missing };
  }
  return null;
}
