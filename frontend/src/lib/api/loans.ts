import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { BillStatus, LoanStatus, LoanTipe, Month } from "./types";

export type LoanMetrics = {
  totalDibayar: number;
  biayaPinjaman: number;
  potonganAwal: number | null;
  bungaEfektifBulanan: number | null;
  bungaEfektifTahunan: number | null;
  bulanTerakhir: Month;
};

export type LoanScheduleRow = { bulan: Month; nominal: number; sisaUtangSetelah: number; billStatus: BillStatus | null };

export type Loan = {
  id: string;
  nama: string;
  tipe: LoanTipe;
  status: LoanStatus;
  pokok: number | null;
  cair: number;
  bulanCair: Month;
  cicilan: number | null;
  tenorBulan: number | null;
  bulanCicilanPertama: Month | null;
  totalKembali: number | null;
  jadwalKembali: { bulan: Month; nominal: number }[] | null;
  platformCairId: string;
  platformCicilanId: string;
  catatan: string | null;
  metrics: LoanMetrics;
  schedule: LoanScheduleRow[];
};

type Common = {
  nama: string;
  cair: number;
  bulanCair: Month;
  platformCairId: string;
  platformCicilanId: string;
  catatan?: string | null;
  /** Saved on the instalment platform: 1–31 sets it, 0 removes it. */
  tanggalJatuhTempo?: number;
  status?: "rencana" | "aktif";
};
export type LoanInstitusiInput = Common & { tipe: "institusi"; pokok: number; cicilan: number; tenorBulan: number; bulanCicilanPertama: Month };
export type LoanPribadiInput = Common & { tipe: "pribadi"; totalKembali: number; jadwalKembali: { bulan: Month; nominal: number }[] };
export type LoanInput = LoanInstitusiInput | LoanPribadiInput;

export const LOAN_STATUS_LABEL: Record<LoanStatus, string> = { rencana: "Rencana", aktif: "Aktif", lunas: "Lunas", batal: "Batal" };
export const LOAN_TIPE_LABEL: Record<LoanTipe, string> = { institusi: "Institusi", pribadi: "Pribadi" };

export function useLoans() {
  return useQuery({
    queryKey: queryKeys.loans,
    queryFn: () => apiFetch<{ items: Loan[]; totals: { biayaUtangAktif: number } }>("/api/loans"),
  });
}

export function useLoan(id: string) {
  return useQuery({ queryKey: queryKeys.loan(id), queryFn: () => apiFetch<Loan>(`/api/loans/${id}`) });
}

export function useSaveLoan(editId?: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: LoanInput) =>
      editId ? apiFetch<Loan>(`/api/loans/${editId}`, { method: "PUT", json: body }) : apiFetch<Loan>("/api/loans", { method: "POST", json: body }),
    onSuccess: () => Promise.all([invalidateMoney(qc), qc.invalidateQueries({ queryKey: ["platforms"] })]),
  });
}

export function useLoanStatus(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (status: LoanStatus) => apiFetch<Loan>(`/api/loans/${id}/status`, { method: "POST", json: { status } }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export function useDeleteLoan() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/loans/${id}`, { method: "DELETE" }),
    onSuccess: () => invalidateMoney(qc),
  });
}
