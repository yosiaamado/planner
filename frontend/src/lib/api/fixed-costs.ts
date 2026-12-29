import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { Month } from "./types";

export type FixedCost = {
  platformId: string;
  name: string;
  /** This month's amount; 0 when it has not started or has stopped. */
  nominal: number;
  /** The amount it settles on later when that differs from now; 0 means it stops. */
  berikutnya: { bulan: Month; nominal: number } | null;
  tanggalJatuhTempo: number | null;
};

export type FixedCosts = { bulanIni: Month; bulanTerakhir: Month; items: FixedCost[] };

export type FixedCostInput = {
  name: string;
  /** Sent together with mulai; left out on an edit, the planned months stay as they are. */
  nominal?: number;
  mulai?: Month;
  /** 1–31 sets the due day, 0 removes it, left out keeps the current one. */
  tanggalJatuhTempo?: number;
};

/** Creating from the platform form also sends what a platform can carry. */
export type NewFixedCostInput = FixedCostInput & { aliases?: string[]; warna?: string | null; catatan?: string | null };

export function useFixedCosts(enabled = true) {
  return useQuery({ enabled, queryKey: queryKeys.fixedCosts, queryFn: () => apiFetch<FixedCosts>("/api/fixed-costs") });
}

export function useSaveFixedCost(editId?: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: NewFixedCostInput) =>
      editId ? apiFetch<FixedCost>(`/api/fixed-costs/${editId}`, { method: "PUT", json: body }) : apiFetch<FixedCost>("/api/fixed-costs", { method: "POST", json: body }),
    onSuccess: () => Promise.all([invalidateMoney(qc), qc.invalidateQueries({ queryKey: ["platforms"] })]),
  });
}
