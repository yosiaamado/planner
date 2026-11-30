import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { ByJenis, Jenis, LoanStatus, LoanTipe, Month, MonthStatus } from "./types";

type Platforms = { platformCairId?: string; platformCicilanId?: string };
type Timing = { tenorBulan: number; bulanCair: Month; bulanCicilanPertama: Month };

export type ScenarioLoan =
  | ({ tipe: "institusi"; nama: string; pokok: number; cair: number; cicilan: number } & Timing & Platforms)
  | ({ tipe: "institusi"; nama: string; pokok: number; scale: { refPokok: number; refCair: number; refCicilan: number } } & Timing & Platforms)
  | ({ tipe: "pribadi"; nama: string; cair: number; bulanCair: Month; totalKembali: number; jadwalKembali: { bulan: Month; nominal: number }[] } & Platforms);

export type ScenarioInput = {
  nama?: string;
  excludeLoanIds: string[];
  includeLoanIds: string[];
  excludePlatformIds: string[];
  overrides: { platformId: string; bulan: Month; nominal: number }[];
  extraIncome: { label: string; bulan: Month; nominal: number }[];
  extraExpense: { label: string; bulan: Month; nominal: number }[];
  loans: ScenarioLoan[];
};

export type ScenarioResult = {
  months: {
    bulan: Month;
    masuk: number;
    keluar: number;
    saldo: number;
    status: MonthStatus;
    byJenis: ByJenis;
    lines: { label: string; jenis: Jenis; nominal: number; source: "platform" | "scenario" }[];
  }[];
  saldoTerendah: { bulan: Month; saldo: number };
  bulanMinus: number;
  bulanDiBawahBuffer: number;
  totalBiayaUtang: number;
  biayaPerPinjaman: { nama: string; biaya: number }[];
  cicilan: { nama: string; cicilanPerBulan: number; persenGaji: number }[];
  saldoAkhir: { bulan: Month; saldo: number };
  loans: { nama: string; pokok: number; cair: number; cicilan: number }[];
};

export type MinimalPrincipalResult =
  | { found: true; pokok: number; cair: number; cicilan: number; saldoTerendah: { bulan: Month; saldo: number }; checked: number }
  | { found: false; pokok: null; cair: null; cicilan: null; saldoTerendah: null; checked: number };

export type BreakEvenResult = { breakEvenMonths: number | null; costA: number; costB: number; cheaper: "a" | "b" | "sama" };

export type SavedScenario = {
  id: string;
  nama: string;
  input: ScenarioInput;
  hasilRingkas: {
    saldoTerendah: { bulan: Month; saldo: number };
    bulanMinus: number;
    bulanDiBawahBuffer: number;
    totalBiayaUtang: number;
    saldoAkhir: { bulan: Month; saldo: number };
  };
  createdAt: string;
  updatedAt: string;
};

export type LoanOption = { id: string; nama: string; tipe: LoanTipe; status: LoanStatus; cair: number };

export const MAX_SCENARIOS = 4;

export function useRunSimulation() {
  return useMutation({
    mutationFn: (scenarios: ScenarioInput[]) => apiFetch<{ results: ScenarioResult[] }>("/api/simulations/run", { method: "POST", json: { scenarios } }),
  });
}

export function useMinimalPrincipal() {
  return useMutation({
    mutationFn: (body: { scenario: ScenarioInput; loanIndex: number; step: number; maxPokok: number }) =>
      apiFetch<MinimalPrincipalResult>("/api/simulations/minimal-principal", { method: "POST", json: body }),
  });
}

export function useBreakEven() {
  return useMutation({
    mutationFn: (body: { a: { cair: number; cicilan: number }; b: { cair: number; cicilan: number }; tenorBulan: number }) =>
      apiFetch<BreakEvenResult>("/api/simulations/break-even", { method: "POST", json: body }),
  });
}

export function useApplyScenario() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: { scenario: ScenarioInput; loanIndexes: number[]; cancelExcludedLoans: boolean }) =>
      apiFetch<{ createdLoanIds: string[]; cancelledLoanIds: string[] }>("/api/simulations/apply", { method: "POST", json: body }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export function useScenarios() {
  return useQuery({ queryKey: queryKeys.scenarios, queryFn: () => apiFetch<SavedScenario[]>("/api/scenarios") });
}

export function useSaveScenario() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: { nama: string; input: ScenarioInput }) => apiFetch<SavedScenario>("/api/scenarios", { method: "POST", json: body }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.scenarios }),
  });
}

export function useDeleteScenario() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/scenarios/${id}`, { method: "DELETE" }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.scenarios }),
  });
}

// Same key and endpoint as the loans screen, so both share one cache entry.
export function useLoanOptions() {
  return useQuery({
    queryKey: queryKeys.loans,
    queryFn: () => apiFetch<{ items: LoanOption[] }>("/api/loans"),
    select: (d) => d.items,
  });
}
