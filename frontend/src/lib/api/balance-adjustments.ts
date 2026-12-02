import { useMutation, useQuery, useQueryClient, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { DateStr, Month } from "./types";

export type BalanceAdjustment = {
  id: string;
  tanggal: DateStr;
  bulanAnggaran: Month;
  saldoNyata: number;
  saldoTercatat: number;
  selisih: number;
  catatan: string | null;
  createdAt: string;
  tercatatSaatIni: number;
  perluDitinjau: boolean;
};

export type BalanceAdjustmentPreview = {
  tanggal: DateStr;
  bulanAnggaran: Month;
  saldoTercatat: number;
  saldoNyata: number | null;
  selisih: number | null;
  tanggalTerakhir: DateStr | null;
};

export type BalanceAdjustmentInput = { tanggal: DateStr; saldoNyata: number; catatan?: string | null };

export function useBalanceAdjustments() {
  return useQuery({ queryKey: queryKeys.balanceAdjustments, queryFn: () => apiFetch<BalanceAdjustment[]>("/api/balance-adjustments") });
}

export function useBalanceAdjustmentPreview(tanggal: DateStr | null) {
  return useQuery({
    queryKey: queryKeys.balanceAdjustmentPreview(tanggal),
    queryFn: () => apiFetch<BalanceAdjustmentPreview>(`/api/balance-adjustments/preview?tanggal=${tanggal}`),
    enabled: tanggal !== null,
    retry: false,
  });
}

export function useCreateBalanceAdjustment() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: BalanceAdjustmentInput) => apiFetch<BalanceAdjustment>("/api/balance-adjustments", { method: "POST", json: body }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export function useDeleteBalanceAdjustment() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/balance-adjustments/${id}`, { method: "DELETE" }),
    onSuccess: () => invalidateMoney(qc),
  });
}

// Plain promise (not a mutation) so an "Urungkan" toast still works after the sheet has unmounted.
export async function deleteBalanceAdjustment(qc: QueryClient, id: string) {
  await apiFetch<void>(`/api/balance-adjustments/${id}`, { method: "DELETE" });
  await invalidateMoney(qc);
}
