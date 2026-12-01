import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { invalidateMoney, queryKeys, type TransactionFilters } from "./query-keys";
import type { BillItem } from "./bills";
import type { DateStr, Jenis, Month, Page } from "./types";

export type Transaction = {
  id: string;
  tanggal: DateStr;
  bulanAnggaran: Month;
  platformId: string;
  platformName: string;
  jenis: Jenis;
  nominal: number;
  keterangan: string | null;
  createdAt: string;
  updatedAt: string;
  dailyCategoryId?: string | null;
  dailyCategoryName?: string | null;
  dailyKind?: "expense" | "income" | null;
};

export type TransactionInput = {
  tanggal: DateStr;
  platformId: string;
  nominal: number;
  keterangan?: string | null;
  bulanAnggaran?: Month;
};
export type TransactionResult = { transaction: Transaction; bill: BillItem | null };

export function useSaveTransaction(editId?: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: TransactionInput) =>
      editId
        ? apiFetch<TransactionResult>(`/api/transactions/${editId}`, { method: "PUT", json: body })
        : apiFetch<TransactionResult>("/api/transactions", { method: "POST", json: body }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export const TRANSACTION_PAGE_SIZE = 50;

export function useTransactions(filters: TransactionFilters) {
  const params = new URLSearchParams();
  if (filters.bulan) params.set("bulan", filters.bulan);
  if (filters.platformId) params.set("platformId", filters.platformId);
  if (filters.jenis) params.set("jenis", filters.jenis);
  if (filters.q) params.set("q", filters.q);
  params.set("page", String(filters.page ?? 1));
  params.set("pageSize", String(filters.pageSize ?? TRANSACTION_PAGE_SIZE));
  return useQuery({
    queryKey: queryKeys.transactions(filters),
    queryFn: () => apiFetch<Page<Transaction>>(`/api/transactions?${params}`),
    placeholderData: keepPreviousData,
  });
}

export function useDeleteTransaction() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/transactions/${id}`, { method: "DELETE" }),
    onSuccess: () => invalidateMoney(qc),
  });
}
