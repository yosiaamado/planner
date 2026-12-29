import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { describeError, ApiError } from "./errors";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { ByJenis, Jenis, Month, MonthStatus, RencanaStatus } from "./types";
import { formatMonth } from "../month";
import type { DailyKind } from "./daily-reports";

export type PlanCell = {
  nominal: number;
  manualNominal: number;
  loanNominal: number;
  loanIds: string[];
  locked: boolean;
};

export type PlanCellStatus = {
  rencana: number;
  realisasi: number;
  sisa: number;
  lebih: number;
  status: RencanaStatus;
  checked: boolean;
  ditandaiLunas: boolean;
  checkable: boolean;
  check: { autoId: string | null; autoNominal: number | null } | null;
};

export type PlanPlatformRow = {
  platformId: string;
  name: string;
  isActive: boolean;
  total: number;
  dailyLink?: DailyKind | null;
  cells: Record<Month, PlanCell>;
  status: Record<Month, PlanCellStatus>;
};
export type PlanGroup = { jenis: Jenis; platforms: PlanPlatformRow[] };

export type PlanMonthRow = {
  bulan: Month;
  masuk: number;
  keluar: number;
  sisa: number;
  saldo: number;
  tabunganAmanKumulatif: number;
  expectedTabungan: number;
  tabunganSesuaiTarget: number;
  sisaCicilanKeDepan: number;
  status: MonthStatus;
  byJenis: ByJenis;
  selisihRealisasiRencana: { masuk: number; keluar: number; sisa: number } | null;
  realisasiSisa: number | null;
  mutasiTabungan: number;
  tabungan: number;
  mutasiJoinPlan: number | null;
  joinPlan: number | null;
  totalAset: number;
  /** Shift that ties the plan to the real balance in a month with a balance adjustment; 0 otherwise. */
  penyesuaian: number;
};

type NullSummary = { masuk: null; keluar: null; sisa: null; saldo: null; status: null; realisasiSisa: null; mutasiTabungan: null; tabungan: null; mutasiJoinPlan: null; joinPlan: null; totalAset: null; penyesuaian: null };
export type PlanSummaryRow = PlanMonthRow | ({ bulan: Month } & NullSummary);

export type PlanTabunganRow = { total: number; cells: Record<Month, { nominal: number }>; status: Record<Month, PlanCellStatus> };

export type PlanGrid = { months: Month[]; groups: PlanGroup[]; tabungan: PlanTabunganRow; summary: PlanSummaryRow[] };

export function usePlanGrid(from: Month, to: Month, enabled = true) {
  return useQuery({
    enabled,
    queryKey: queryKeys.plans(from, to),
    queryFn: () => apiFetch<PlanGrid>(`/api/plans/grid?from=${from}&to=${to}`),
  });
}

function useAfterPlanWrite() {
  const qc = useQueryClient();
  return () => invalidateMoney(qc);
}

export function useSetCell() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: (body: { platformId: string; bulan: Month; nominal: number; catatan?: string }) =>
      apiFetch<PlanCell>("/api/plans/cell", { method: "PUT", json: body }),
    onSuccess: after,
  });
}

export function useFillPlan() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: (body: { platformId: string; from: Month; to: Month; nominal: number; onlyEmpty: boolean }) =>
      apiFetch<{ updated: number; skipped: number }>("/api/plans/fill", { method: "POST", json: body }),
    onSuccess: after,
  });
}

export function useCopyMonth() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: (body: { sourceMonth: Month; targetMonth: Month; overwrite: boolean }) =>
      apiFetch<{ copied: number; skipped: number }>("/api/plans/copy-month", { method: "POST", json: body }),
    onSuccess: after,
  });
}

export function useCheckPlan() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: (body: { platformId: string; bulan: Month }) => apiFetch<PlanCellStatus>("/api/plans/checks", { method: "POST", json: body }),
    onSuccess: after,
  });
}

export function useUncheckPlan() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: ({ platformId, bulan }: { platformId: string; bulan: Month }) =>
      apiFetch<void>(`/api/plans/checks?platformId=${encodeURIComponent(platformId)}&bulan=${bulan}`, { method: "DELETE" }),
    onSuccess: after,
  });
}

export function useSetSavingsPlan() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: (body: { bulan: Month; nominal: number }) => apiFetch<{ bulan: Month; nominal: number }>("/api/savings/plan", { method: "PUT", json: body }),
    onSuccess: after,
  });
}

export function useFillSavingsPlan() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: (body: { from: Month; to: Month; nominal: number; onlyEmpty: boolean }) =>
      apiFetch<{ updated: number; skipped: number }>("/api/savings/plan/fill", { method: "POST", json: body }),
    onSuccess: after,
  });
}

export function useCheckSavingsPlan() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: (body: { bulan: Month }) => apiFetch<PlanCellStatus>("/api/savings/plan-checks", { method: "POST", json: body }),
    onSuccess: after,
  });
}

export function useUncheckSavingsPlan() {
  const after = useAfterPlanWrite();
  return useMutation({
    mutationFn: ({ bulan }: { bulan: Month }) => apiFetch<void>(`/api/savings/plan-checks?bulan=${bulan}`, { method: "DELETE" }),
    onSuccess: after,
  });
}

export function describePlanError(e: unknown): string {
  if (e instanceof ApiError && e.code === "PLAN_LOCKED_BY_LOAN") {
    const months = Array.isArray(e.extra.months) ? (e.extra.months as string[]).map(formatMonth).join(", ") : "";
    return `Dikunci oleh pinjaman${months ? `: ${months}` : ""}. Ubah lewat halaman Pinjaman.`;
  }
  if (e instanceof ApiError && e.code === "PLATFORM_ARCHIVED") return "Platform ini diarsipkan, jadi rencananya tidak bisa diubah.";
  return describeError(e);
}
