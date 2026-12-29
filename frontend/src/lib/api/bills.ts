import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { ApiError, describeError } from "./errors";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { BillStatus, Jenis, Month } from "./types";

export type BillItem = {
  platformId: string;
  platformName: string;
  jenis: Jenis;
  bulan: Month;
  rencana: number;
  realisasi: number;
  sisa: number;
  lebih: number;
  status: BillStatus;
  manualLunas: { id: string; catatan: string | null; createdAt: string } | null;
};

export const BILL_STATUS_LABEL: Record<BillStatus, string> = {
  belum_bayar: "Belum bayar",
  sebagian: "Sebagian",
  lunas: "Lunas",
  lebih_bayar: "Lebih bayar",
  tanpa_rencana: "Tanpa rencana",
};

export type BillsResponse = {
  bulan: Month;
  items: BillItem[];
  summary: { totalBills: number; paidCount: number; monthStatus: "lunas" | "belum_lunas" };
};

export function useBills(bulan: Month, enabled = true) {
  return useQuery({
    queryKey: queryKeys.bills(bulan),
    queryFn: () => apiFetch<BillsResponse>(`/api/bills?bulan=${bulan}`),
    enabled,
  });
}

export function useMarkPaid() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: { platformId: string; bulan: Month; catatan?: string }) =>
      apiFetch<BillItem>("/api/bills/mark-paid", { method: "POST", json: body }),
    onSettled: () => invalidateMoney(qc),
  });
}

export function useUnmarkPaid() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (adjustmentId: string) => apiFetch<void>(`/api/bills/mark-paid/${adjustmentId}`, { method: "DELETE" }),
    onSettled: () => invalidateMoney(qc),
  });
}

export function describeBillError(e: unknown): string {
  if (e instanceof ApiError) {
    if (e.code === "ADJUSTMENT_EXISTS") return "Tagihan ini sudah ditandai lunas. Data sudah diperbarui.";
    if (e.code === "NO_BILL") return "Tidak ada rencana tagihan untuk platform ini di bulan tersebut, jadi tidak ada yang bisa ditandai lunas.";
    if (e.code === "ADJUSTMENT_FUTURE_MONTH") return "Tagihan bulan yang belum berjalan belum bisa ditandai lunas.";
    if (e.code === "PLATFORM_JENIS_MISMATCH") return "Hanya biaya tetap, pengeluaran rutin, dan cicilan utang yang punya tagihan.";
    if (e.code === "NOT_FOUND") return "Tagihan ini sudah tidak ada. Data sudah diperbarui.";
  }
  return describeError(e);
}
