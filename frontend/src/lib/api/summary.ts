import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";
import type { DailyKind } from "./daily-reports";
import type { ByJenis, Jenis, Mode, Month, MonthStatus } from "./types";

export type MonthRow = {
  bulan: Month;
  masuk: number;
  keluar: number;
  sisa: number;
  penyesuaian: number;
  saldo: number;
  tabunganAmanKumulatif: number;
  expectedTabungan: number;
  tabunganSesuaiTarget: number;
  sisaCicilanKeDepan: number;
  status: MonthStatus;
  byJenis: ByJenis;
  selisihRealisasiRencana: { masuk: number; keluar: number; sisa: number } | null;
  mutasiTabungan: number;
  tabungan: number;
  mutasiJoinPlan: number;
  joinPlan: number;
  totalAset: number;
};

export type SummaryResponse = {
  mode: Mode;
  currentMonth: Month;
  rangeStart: Month;
  rangeEnd: Month;
  bufferMinimum: number;
  rows: MonthRow[];
};

export type PlatformSummary = {
  platformId: string;
  name: string;
  jenis: Jenis;
  isActive: boolean;
  dailyLink?: DailyKind | null;
  months: Record<Month, { rencana: number; realisasi: number; selisih: number }>;
};

export const MODE_LABEL: Record<Mode, string> = { proyeksi: "Proyeksi", rencana: "Rencana", realisasi: "Realisasi" };
export const MODE_HINT: Record<Mode, string> = {
  proyeksi: "Bulan lalu memakai transaksi, bulan ini memakai yang lebih besar antara transaksi dan rencana, bulan depan memakai rencana.",
  rencana: "Semua angka dari rencana, tanpa memperhitungkan transaksi.",
  realisasi: "Semua angka dari transaksi yang sudah dicatat.",
};

function search(params: Record<string, string | undefined>): string {
  const sp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) if (v) sp.set(k, v);
  const s = sp.toString();
  return s ? `?${s}` : "";
}

export function useSummary(mode: Mode, from?: Month, to?: Month, enabled = true) {
  return useQuery({
    enabled,
    queryKey: queryKeys.summary(mode, from, to),
    queryFn: () => apiFetch<SummaryResponse>(`/api/summary${search({ mode, from, to })}`),
  });
}

export function useSummaryPlatforms(from?: Month, to?: Month) {
  return useQuery({
    queryKey: queryKeys.summaryPlatforms(from, to),
    queryFn: () => apiFetch<PlatformSummary[]>(`/api/summary/platforms${search({ from, to })}`),
  });
}
