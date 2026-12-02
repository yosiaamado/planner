import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { DateStr, Month } from "./types";

export type SavingsTipe = "setor" | "tarik";

export type SavingsEntry = {
  id: string;
  tanggal: DateStr;
  bulanAnggaran: Month;
  tipe: SavingsTipe;
  nominal: number;
  keterangan: string | null;
  saldoSetelah: number;
  dariRencana: boolean;
  createdAt: string;
};

export type SavingsLedger = { saldoAwal: number; saldo: number; entries: SavingsEntry[] };

export type SavingsEntryInput = { tanggal: DateStr; tipe: SavingsTipe; nominal: number; keterangan?: string | null; bulanAnggaran?: Month };

export function useSavings() {
  return useQuery({ queryKey: queryKeys.savings, queryFn: () => apiFetch<SavingsLedger>("/api/savings") });
}

export function useCreateSavingsEntry() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: SavingsEntryInput) => apiFetch<SavingsEntry>("/api/savings/entries", { method: "POST", json: body }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export function useDeleteSavingsEntry() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/savings/entries/${id}`, { method: "DELETE" }),
    onSuccess: () => invalidateMoney(qc),
  });
}
