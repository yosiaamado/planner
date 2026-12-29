import type { ScenarioInput, ScenarioLoan } from "@/lib/api/simulation";
import type { Month } from "@/lib/api/types";
import { addMonths } from "@/lib/month";

export type LineDraft = { id: string; label: string; bulan: Month; nominal: number | null };
export type OverrideDraft = { id: string; platformId: string; bulan: Month; nominal: number | null };
export type LoanKind = "none" | "institusi" | "skala" | "pribadi";

export type Draft = {
  id: string;
  nama: string;
  kind: LoanKind;
  pokok: number | null;
  cair: number | null;
  cicilan: number | null;
  tenor: number | null;
  bulanCair: Month;
  bulanCicilanPertama: Month;
  refPokok: number | null;
  refCair: number | null;
  refCicilan: number | null;
  totalKembali: number | null;
  bulanKembali: Month;
  step: number | null;
  maxPokok: number | null;
  excludeLoanIds: string[];
  includeLoanIds: string[];
  tanpaThr: boolean;
  extraIncome: LineDraft[];
  extraExpense: LineDraft[];
  overrides: OverrideDraft[];
};

export const MAX_NOMINAL = 1_000_000_000_000;

let seq = 0;
export function uid(): string {
  seq += 1;
  return `d${seq}`;
}

export function scenarioName(index: number): string {
  return `Skenario ${String.fromCharCode(65 + index)}`;
}

export function newDraft(index: number, currentMonth: Month): Draft {
  return {
    // The first draft renders during SSR, so its id must not depend on a module counter.
    id: index === 0 ? "d0" : uid(),
    nama: scenarioName(index),
    kind: "none",
    pokok: null,
    cair: null,
    cicilan: null,
    tenor: 12,
    bulanCair: currentMonth,
    bulanCicilanPertama: addMonths(currentMonth, 1),
    refPokok: null,
    refCair: null,
    refCicilan: null,
    totalKembali: null,
    bulanKembali: addMonths(currentMonth, 2),
    step: 500_000,
    maxPokok: 100_000_000,
    excludeLoanIds: [],
    includeLoanIds: [],
    tanpaThr: false,
    extraIncome: [],
    extraExpense: [],
    overrides: [],
  };
}

export type Offer = { id: string; nama: string; cair: number; total: number; monthly: { cicilan: number; tenor: number } | null };

/** The loan in a draft as an offer to compare, or `null` while its amounts are incomplete. The principal is not needed for this. */
export function draftOffer(d: Draft): Offer | null {
  const base = { id: d.id, nama: d.nama.trim() || "Tanpa nama" };
  if (d.kind === "none") return null;
  if (d.kind === "pribadi") {
    return positive(d.cair) && positive(d.totalKembali) && d.totalKembali >= d.cair ? { ...base, cair: d.cair, total: d.totalKembali, monthly: null } : null;
  }
  if (!d.tenor || d.tenor > 120) return null;
  let { cair, cicilan } = d;
  if (d.kind === "skala") {
    if (!positive(d.pokok) || !positive(d.refPokok) || !positive(d.refCair) || !positive(d.refCicilan)) return null;
    cair = Math.round((d.pokok * d.refCair) / d.refPokok);
    cicilan = Math.round((d.pokok * d.refCicilan) / d.refPokok);
  }
  if (!positive(cair) || !positive(cicilan)) return null;
  return { ...base, cair, total: cicilan * d.tenor, monthly: { cicilan, tenor: d.tenor } };
}

export type BuildResult = { ok: true; input: ScenarioInput } | { ok: false; error: string };

type BuildOptions = { thrPlatformId?: string; pokokFallback?: number };

function positive(n: number | null): n is number {
  return n !== null && n > 0 && n <= MAX_NOMINAL;
}

function lines(rows: LineDraft[], what: string): { error: string } | { rows: { label: string; bulan: Month; nominal: number }[] } {
  const out: { label: string; bulan: Month; nominal: number }[] = [];
  for (const r of rows) {
    if (!r.label.trim() || !positive(r.nominal)) return { error: `Lengkapi nama dan nominal ${what}, atau hapus barisnya.` };
    out.push({ label: r.label.trim(), bulan: r.bulan, nominal: r.nominal });
  }
  return { rows: out };
}

function loanOf(d: Draft, opts: BuildOptions): ScenarioLoan | { error: string } | null {
  const nama = `Pinjaman ${d.nama.trim()}`;
  if (d.kind === "none") return null;
  if (d.kind === "pribadi") {
    if (!positive(d.cair) || !positive(d.totalKembali)) return { error: "Isi jumlah diterima dan total dikembalikan pinjaman pribadi." };
    if (d.totalKembali < d.cair) return { error: "Total dikembalikan tidak boleh lebih kecil dari jumlah diterima." };
    if (d.bulanKembali < d.bulanCair) return { error: "Bulan kembali tidak boleh sebelum bulan cair." };
    return { tipe: "pribadi", nama, cair: d.cair, bulanCair: d.bulanCair, totalKembali: d.totalKembali, jadwalKembali: [{ bulan: d.bulanKembali, nominal: d.totalKembali }] };
  }
  const pokok = d.pokok ?? opts.pokokFallback ?? null;
  if (!positive(pokok)) return { error: "Isi pokok pinjaman." };
  if (d.tenor === null || !Number.isInteger(d.tenor) || d.tenor < 1 || d.tenor > 120) return { error: "Tenor harus antara 1 dan 120 bulan." };
  if (d.bulanCicilanPertama < d.bulanCair) return { error: "Cicilan pertama tidak boleh sebelum bulan cair." };
  const timing = { tenorBulan: d.tenor, bulanCair: d.bulanCair, bulanCicilanPertama: d.bulanCicilanPertama };
  if (d.kind === "skala") {
    if (!positive(d.refPokok) || !positive(d.refCair) || !positive(d.refCicilan)) return { error: "Isi pokok, uang cair, dan cicilan penawaran acuan." };
    return { tipe: "institusi", nama, pokok, scale: { refPokok: d.refPokok, refCair: d.refCair, refCicilan: d.refCicilan }, ...timing };
  }
  if (!positive(d.cair) || !positive(d.cicilan)) return { error: "Isi uang cair dan cicilan per bulan." };
  if (d.cair > pokok) return { error: "Uang cair tidak boleh lebih besar dari pokok." };
  return { tipe: "institusi", nama, pokok, cair: d.cair, cicilan: d.cicilan, ...timing };
}

export function draftToInput(d: Draft, opts: BuildOptions = {}): BuildResult {
  if (!d.nama.trim()) return { ok: false, error: "Beri nama skenario." };
  const loan = loanOf(d, opts);
  if (loan && "error" in loan) return { ok: false, error: loan.error };

  const income = lines(d.extraIncome, "pemasukan sekali");
  if ("error" in income) return { ok: false, error: income.error };
  const expense = lines(d.extraExpense, "pengeluaran sekali");
  if ("error" in expense) return { ok: false, error: expense.error };

  const seen = new Set<string>();
  const overrides: ScenarioInput["overrides"] = [];
  for (const o of d.overrides) {
    if (!o.platformId || o.nominal === null || o.nominal < 0 || o.nominal > MAX_NOMINAL) return { ok: false, error: "Lengkapi platform dan nominal penyesuaian, atau hapus barisnya." };
    const key = `${o.platformId}|${o.bulan}`;
    if (seen.has(key)) return { ok: false, error: "Satu platform hanya bisa disesuaikan sekali per bulan." };
    seen.add(key);
    overrides.push({ platformId: o.platformId, bulan: o.bulan, nominal: o.nominal });
  }

  return {
    ok: true,
    input: {
      nama: d.nama.trim(),
      excludeLoanIds: d.excludeLoanIds,
      includeLoanIds: d.includeLoanIds,
      excludePlatformIds: d.tanpaThr && opts.thrPlatformId ? [opts.thrPlatformId] : [],
      overrides,
      extraIncome: income.rows,
      extraExpense: expense.rows,
      loans: loan ? [loan] : [],
    },
  };
}

export function inputToDraft(input: ScenarioInput, nama: string, index: number, currentMonth: Month, thrPlatformId?: string): Draft {
  const d = { ...newDraft(index, currentMonth), nama };
  d.excludeLoanIds = input.excludeLoanIds;
  d.includeLoanIds = input.includeLoanIds;
  d.tanpaThr = !!thrPlatformId && input.excludePlatformIds.includes(thrPlatformId);
  d.extraIncome = input.extraIncome.map((r) => ({ id: uid(), ...r }));
  d.extraExpense = input.extraExpense.map((r) => ({ id: uid(), ...r }));
  d.overrides = input.overrides.map((r) => ({ id: uid(), ...r }));
  const loan = input.loans[0];
  if (!loan) return d;
  d.bulanCair = loan.bulanCair;
  if (loan.tipe === "pribadi") {
    d.kind = "pribadi";
    d.cair = loan.cair;
    d.totalKembali = loan.totalKembali;
    d.bulanKembali = loan.jadwalKembali[loan.jadwalKembali.length - 1]?.bulan ?? d.bulanKembali;
    return d;
  }
  d.pokok = loan.pokok;
  d.tenor = loan.tenorBulan;
  d.bulanCicilanPertama = loan.bulanCicilanPertama;
  // Saved scenarios come back with every loan field, so the ones that do not apply are null rather than missing.
  if ("scale" in loan && loan.scale) {
    d.kind = "skala";
    d.refPokok = loan.scale.refPokok;
    d.refCair = loan.scale.refCair;
    d.refCicilan = loan.scale.refCicilan;
  } else if ("cicilan" in loan) {
    d.kind = "institusi";
    d.cair = loan.cair;
    d.cicilan = loan.cicilan;
  }
  return d;
}

/** True while nothing but the generated id differs from a fresh scenario. */
export function isUntouched(d: Draft, currentMonth: Month): boolean {
  return JSON.stringify({ ...d, id: "" }) === JSON.stringify({ ...newDraft(0, currentMonth), id: "" });
}

export function findThr<P extends { jenis: string; name: string }>(platforms: P[]): P | undefined {
  return platforms.find((p) => p.jenis === "pemasukan_tambahan" && /thr/i.test(p.name));
}
